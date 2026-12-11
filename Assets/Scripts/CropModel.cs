using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Палитра проекта «тёплый лоу-поли» (см. ДИЗАЙН-КОД.md).
/// Единственный источник цветов для моделей культур.
/// </summary>
public static class CropPalette
{
    public static readonly Color Wood = Hex("C08B4F");
    public static readonly Color WoodDark = Hex("8A5A34");
    public static readonly Color Soil = Hex("6E4526");
    public static readonly Color LeafDark = Hex("4E9138");
    public static readonly Color LeafLight = Hex("6FBF4A");
    public static readonly Color Stem = Hex("3E6B3A");
    public static readonly Color Dry = Hex("73502F");
    public static readonly Color Gold = Hex("F5C24A");
    public static readonly Color Unripe = Hex("7FA84A");

    static readonly Dictionary<string, Color> FruitColors = new Dictionary<string, Color>
    {
        { "Редис", Hex("E0526B") },
        { "Морковь", Hex("E07B2E") },
        { "Картофель", Hex("C8A36B") },
        { "Свёкла", Hex("8E3A5C") },
        { "Репчатый лук", Hex("E3C77A") },
        { "Помидор", Hex("D8402C") },
        { "Огурец", Hex("4E9138") },
        { "Кабачок", Hex("7FA84A") },
        { "Баклажан", Hex("5B3A6E") },
        { "Капуста белокочанная", Hex("A8CF8E") },
        { "Клубника", Hex("D93A48") },
        { "Болгарский перец", Hex("D9482C") },
        { "Малина", Hex("C22E52") },
        { "Голубика", Hex("4A5FA8") },
        { "Виноград", Hex("6B4A8E") },
        { "Ананас", Hex("D9A02E") },
        { "Питахайя", Hex("D94A7A") },
        { "Манго", Hex("E8A020") },
        { "Гранат", Hex("B03030") },
        { "Инжир", Hex("7A4A6B") },
        { "Арбуз", Hex("3E8E4E") },
        { "Дыня", Hex("D9C46A") },
    };

    public static Color Fruit(string cropName)
    {
        return FruitColors.TryGetValue(cropName, out var color) ? color : Gold;
    }

    static Color Hex(string hex)
    {
        return ColorUtility.TryParseHtmlString("#" + hex, out var color) ? color : Color.magenta;
    }
}

/// <summary>
/// Простая модель культуры из примитивов: стебель, листья-диски и плоды.
/// Стиль — «тёплый лоу-поли»: сплошные заливки, матовые материалы, округлые формы.
///
/// Модель строится один раз при посадке и дальше только переключает стадии:
/// Seed — два первых листа, Sprout — половина листьев, дальше все листья,
/// Bloom — цветы, Unripe — зелёные мелкие плоды, Ripe — полноценные плоды.
/// </summary>
public class CropModel : MonoBehaviour
{
    struct LeafRef
    {
        public Renderer Renderer;
        public Color Base;
    }

    struct FruitRef
    {
        public Transform Root;
        public Renderer Renderer;
        public Vector3 Scale;
    }

    const float LeafThickness = 0.03f;
    public const string MaterialsFolder = "CropMaterials/";

    static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    static Mesh _cone;

    readonly List<LeafRef> _leaves = new List<LeafRef>();
    readonly List<FruitRef> _fruits = new List<FruitRef>();
    readonly List<GameObject> _flowers = new List<GameObject>();
    MaterialPropertyBlock _block;

    Material _leafDark, _leafLight, _stem, _wood, _fruitRipe, _unripe, _gold;
    bool _raspberry;
    RaspberryCaneTie _caneTie;
    bool _tomato;
    string _gourd;
    bool _carrot;
    bool _radish;
    Transform _pruningBase;
    static Mesh _pruningLeaf;
    GameObject _stageObject;
    Plant.Stage _stage;
    int _lastFruitCount = -1;
    public bool HandHarvestReady { get; private set; }
    float _lastHealth = -1f;

    /// <summary>Высота модели при масштабе 1, в юнитах. Нужна карточке растения.</summary>
    public float Height { get; private set; } = 1f;

    // ------------------------------------------------------------- сборка

    /// <summary>Создать модель культуры под указанным родителем (обычно под «Visual» растения).</summary>
    public static CropModel Build(Transform parent, CropInfo crop)
    {
        var go = new GameObject(crop.Name);
        go.transform.SetParent(parent, false);

        var model = go.AddComponent<CropModel>();
        model.BuildModel(crop);
        return model;
    }

    void BuildModel(CropInfo crop)
    {
        _leafDark = Load("Листва_тёмная", CropPalette.LeafDark, 0.10f);
        _leafLight = Load("Листва_светлая", CropPalette.LeafLight, 0.10f);
        _stem = Load("Стебель", CropPalette.Stem, 0.10f);
        _wood = Load("Опора_дерево", CropPalette.Wood, 0.10f);
        _unripe = Load("Плод_незрелый", CropPalette.Unripe, 0.12f);
        _gold = Load("Соцветие", CropPalette.Gold, 0.10f);

        _fruitRipe = FruitMaterial(crop.Name);

        _gourd = crop.GourdAsset;
        if (_gourd != null)
        {
            Height = .03f;
            return;
        }
        switch (crop.Name)
        {
            case "Редис":
                _radish = true;
                Height = .24f;
                break;
            case "Морковь":
                _carrot = true;
                Height = .36f;
                break;
            case "Помидор":
                Height = 1.02f;
                _tomato = true;
                ApplyVineFruitStage(Plant.Stage.Seed, crop.FruitBase);
                break;
            case "Малина":
                _raspberry = true;
                Height = .96f;
                break;
            case "Баклажан":
                Height = 1.00f;
                BuildEggplant();
                break;
            default:
                Height = 1.05f;
                BuildGeneric(crop);
                break;
        }
    }

    // ------------------------------------------------------------- стадии

    /// <summary>Показать стадию роста и здоровье (0 — сухое, 1 — зелёное).</summary>
    public void Apply(Plant.Stage stage, float health, int fruitCount = int.MaxValue)
    {
        if (_raspberry)
        {
            ApplyRaspberryStage(stage, fruitCount == int.MaxValue ? 4 : fruitCount, health);
            return;
        }
        if (_tomato || _gourd != null)
        {
            int defaultYield = _tomato ? 4 : 1;
            ApplyVineFruitStage(stage, fruitCount == int.MaxValue ? defaultYield : fruitCount);
            if (_gourd != null && Mathf.Abs(health - _lastHealth) > .025f)
            {
                _lastHealth = health;
                Tint(.74f + .26f * health);
            }
            return;
        }
        if (_carrot || _radish)
        {
            ApplyRootStage(stage, fruitCount == int.MaxValue ? 1 : fruitCount, health);
            return;
        }
        int leaves = LeafCount(stage);
        for (int i = 0; i < _leaves.Count; i++)
        {
            _leaves[i].Renderer.enabled = i < leaves;
        }

        bool growFruit = stage == Plant.Stage.Unripe || stage == Plant.Stage.Ripe;
        bool ripe = stage == Plant.Stage.Ripe;

        for (int i = 0; i < _fruits.Count; i++)
        {
            var fruit = _fruits[i];
            bool visible = growFruit && i < fruitCount;
            fruit.Root.gameObject.SetActive(visible);
            if (!visible) continue;

            fruit.Root.localScale = ripe ? fruit.Scale : fruit.Scale * 0.65f;
            fruit.Renderer.sharedMaterial = ripe ? _fruitRipe : _unripe;
        }

        bool bloom = stage == Plant.Stage.Bloom;
        for (int i = 0; i < _flowers.Count; i++)
        {
            _flowers[i].SetActive(bloom);
        }

        if (Mathf.Abs(health - _lastHealth) > 0.01f)
        {
            _lastHealth = health;
            Tint(health);
        }
    }

    int LeafCount(Plant.Stage stage)
    {
        int total = _leaves.Count;
        switch (stage)
        {
            case Plant.Stage.Seed: return Mathf.Min(2, total);
            case Plant.Stage.Sprout: return Mathf.Clamp(Mathf.RoundToInt(total * 0.55f), 2, total);
            default: return total;
        }
    }

    void Tint(float health)
    {
        if (_block == null) _block = new MaterialPropertyBlock();
        health = Mathf.Clamp01(health);
        for (int i = 0; i < _leaves.Count; i++)
        {
            var leaf = _leaves[i];
            if (leaf.Renderer == null) continue;

            var color = Color.Lerp(CropPalette.Dry, leaf.Base, health);
            _block.Clear();
            _block.SetColor("_Color", color);
            _block.SetColor("_BaseColor", color);
            leaf.Renderer.SetPropertyBlock(_block);
        }
    }

    // ------------------------------------------------------------- культуры

    void ApplyRootStage(Plant.Stage stage, int count, float health)
    {
        if (stage == Plant.Stage.Seed) count = 1;
        if (_stageObject == null || _stage != stage || _lastFruitCount != count)
        {
            if (_stageObject != null)
            {
                _stageObject.SetActive(false);
                Remove(_stageObject);
            }
            _stage = stage;
            _lastFruitCount = count;
            _lastHealth = -1f;
            _fruits.Clear();
            _leaves.Clear();
            _stageObject = new GameObject(_radish ? "Редис в лунке" : "Морковь в лунке");
            _stageObject.transform.SetParent(transform, false);
            var prefab = Resources.Load<GameObject>((_radish ? "RadishStages/" : "CarrotStages/") + stage);
            var bed = GetComponentInParent<PlantBed>();
            float centreX = bed != null ? transform.InverseTransformPoint(bed.transform.position).x : 0f;
            if (_radish)
            {
                var highest = stage == Plant.Stage.Seed ? prefab.transform : prefab.transform.GetChild(0);
                Height = highest.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
            }
            int columns = Mathf.Min(3, Mathf.CeilToInt(count / 3f));
            int rows = Mathf.CeilToInt((float)count / columns);
            float spacing = _radish ? .119f : .205f;
            for (int i = 0; i < count; i++)
            {
                var plant = Instantiate(prefab, _stageObject.transform, false).transform;
                float column = i % columns - (columns - 1) * .5f;
                // At the two ends of the bed, extend the nursery group towards the soil centre.
                if (Mathf.Abs(centreX) > .2f) column += Mathf.Sign(centreX) * (columns - 1) * .5f;
                plant.localPosition = new Vector3(column * spacing, 0f, (i / columns - (rows - 1) * .5f) * spacing);
                plant.localRotation = Quaternion.Euler(0f, i * 137.5f, 0f);
                if (stage == Plant.Stage.Seed)
                {
                    if (_carrot) plant.localScale = Vector3.one / .6f;
                }
                else
                {
                    var tops = plant.GetChild(0).GetComponent<Renderer>();
                    _leaves.Add(new LeafRef { Renderer = tops, Base = Color.white });
                    if (stage == Plant.Stage.Ripe) RegisterFruit(plant, plant.localScale);
                }
            }
        }
        if (Mathf.Abs(health - _lastHealth) > .02f)
        {
            _lastHealth = health;
            // The atlas already contains the leaf colours. Keep the tint subtle in dry soil.
            Tint(.70f + .30f * health);
        }
    }

    internal Vector3 RootCarePosition(CareAction action, int index)
    {
        var row = _stageObject.transform;
        var neighbour = row.GetChild(index == 0 ? 0 : row.childCount - 1);
        float gap = _radish ? .052f : action == CareAction.Thin ? .034f : .080f;
        return neighbour.position + transform.forward * (index == 0 ? -gap : gap);
    }

    public void UpdatePruning(Plant plant, bool needed, int cutMask)
    {
        if (!needed)
        {
            if (_pruningBase != null)
            {
                _pruningBase.gameObject.SetActive(false);
                Remove(_pruningBase.gameObject);
                _pruningBase = null;
            }
            return;
        }
        if (_pruningBase != null) return;
        _pruningBase = new GameObject("Части для обрезки").transform;
        _pruningBase.SetParent(transform, false);

        bool rosette = plant.Crop.Name == "Редис" || plant.Crop.Name == "Морковь";
        float baseHeight = _carrot ? .014f : .18f;
        for (int i = 0; i < PruningTarget.PartCount; i++)
        {
            float height = rosette ? baseHeight + .01f * i : .22f + .22f * i;
            var anchor = new Vector3(0f, height, 0f);
            if (_tomato)
            {
                // Centerline of the curved tomato stem at the three branch heights.
                anchor.x = i == 0 ? .039f : i == 1 ? .018f : .010f;
                anchor.z = i == 0 ? .021f : i == 1 ? .020f : -.024f;
            }
            if (_gourd != null)
            {
                var node = i == 0 ? new Vector3(.11f,.022f,.12f) : i == 1
                    ? new Vector3(-.02f,.020f,.10f) : new Vector3(-.16f,.018f,.036f);
                if (_gourd == "Melon") node.x = -node.x;
                anchor = node * (_stage == Plant.Stage.Bush ? .52f : _stage == Plant.Stage.Bloom ? .76f : .91f);
            }
            float yaw = i == 0 ? -64f : i == 1 ? 70f : 8f;
            var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            var axis = (side + Vector3.up * (i == 2 ? .85f : .26f)).normalized;
            var joint = new GameObject("Место среза").transform;
            joint.SetParent(_pruningBase, false);
            joint.localPosition = anchor;
            if (_gourd != null) joint.localScale = Vector3.one * .52f;
            joint.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            const float stub = .105f;
            Part(joint, "Основание", PrimitiveType.Cylinder, Vector3.up * (stub * .5f),
                new Vector3(.024f, stub * .5f, .024f), Quaternion.identity, _stem);
            Part(joint, "Светлое кольцо", PrimitiveType.Cylinder, Vector3.up * (stub - .007f),
                new Vector3(.033f, .007f, .033f), Quaternion.identity, _leafLight);
            if ((cutMask & (1 << i)) != 0) continue;

            var piece = new GameObject(i == 0 ? "Лишняя ветка" : i == 1 ? "Старый лист" : "Боковой побег").transform;
            piece.SetParent(joint, false);
            piece.localPosition = Vector3.up * stub;
            float length = i == 0 ? .23f : i == 1 ? .16f : .19f;
            float stemLength = i == 1 ? .043f : length * .78f;
            Part(piece, "Черешок", PrimitiveType.Cylinder, Vector3.up * (stemLength * .5f),
                new Vector3(.016f, stemLength * .5f, .016f), Quaternion.identity, _stem);
            if (i == 0)
            {
                PruningLeaf(piece, length * .25f, .105f, 52f, _leafDark);
                PruningLeaf(piece, length * .53f, .095f, -48f, _leafLight);
            }
            if (i == 2) PruningLeaf(piece, length * .57f, .062f, 31f, _leafLight);
            PruningLeaf(piece, stemLength, length - stemLength, i == 1 ? -12f : 4f, _leafLight);
            piece.gameObject.AddComponent<PruningTarget>().Bind(plant, i, length);
        }
    }

    static void PruningLeaf(Transform parent, float start, float length, float angle, Material material)
    {
        if (_pruningLeaf == null)
        {
            // Tapered leaf with a raised midrib and a shallow underside.
            _pruningLeaf = new Mesh { name = "Лист для обрезки" };
            _pruningLeaf.vertices = new[] { Vector3.zero, new Vector3(-.24f,.38f,0f),
                new Vector3(-.17f,.72f,0f), Vector3.up, new Vector3(.19f,.68f,0f),
                new Vector3(.26f,.34f,0f), new Vector3(0f,.45f,.09f), new Vector3(0f,.45f,-.045f) };
            var triangles = new int[36];
            for (int i = 0; i < 6; i++)
            {
                int next = (i + 1) % 6;
                int t = i * 6;
                triangles[t] = 6; triangles[t+1] = next; triangles[t+2] = i;
                triangles[t+3] = 7; triangles[t+4] = i; triangles[t+5] = next;
            }
            _pruningLeaf.triangles = triangles;
            _pruningLeaf.RecalculateNormals();
            _pruningLeaf.RecalculateBounds();
        }
        var leaf = new GameObject("Листовая пластинка", typeof(MeshFilter), typeof(MeshRenderer));
        leaf.transform.SetParent(parent, false);
        leaf.transform.localPosition = Vector3.up * start;
        leaf.transform.localRotation = Quaternion.Euler(0f, 18f, angle);
        leaf.transform.localScale = Vector3.one * length;
        leaf.GetComponent<MeshFilter>().sharedMesh = _pruningLeaf;
        leaf.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    void ApplyRaspberryStage(Plant.Stage stage, int count, float health)
    {
        if (_stageObject == null || _stage != stage)
        {
            if (_stageObject != null)
            {
                _stageObject.SetActive(false);
                Remove(_stageObject);
            }
            _stage = stage;
            _caneTie = null;
            _lastHealth = -1f;
            _lastFruitCount = -1;
            _leaves.Clear();
            _fruits.Clear();
            _stageObject = Instantiate(Resources.Load<GameObject>("RaspberryStages/" + stage), transform, false);
            var fixedCanes = _stageObject.transform;
            var cane = fixedCanes.Find("Cane");
            var canopy = cane != null ? cane : fixedCanes;
            Height = canopy.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
            _leaves.Add(new LeafRef { Renderer = fixedCanes.GetComponent<Renderer>(), Base = Color.white });
            if (cane != null) _leaves.Add(new LeafRef { Renderer = cane.GetComponent<Renderer>(), Base = Color.white });
            if (stage == Plant.Stage.Unripe || stage == Plant.Stage.Ripe)
            {
                for (int i = 1; ; i++)
                {
                    string name = "Spur" + i;
                    var spur = fixedCanes.Find(name) ?? cane.Find(name);
                    if (spur == null) break;
                    var fruit = spur.Find("Berry");
                    RegisterFruit(fruit, fruit.localScale);
                }
            }
        }
        if (_lastFruitCount != count)
        {
            for (int i = 0; i < _fruits.Count; i++)
                _fruits[i].Root.parent.gameObject.SetActive(i < count);
            _lastFruitCount = count;
        }
        if (Mathf.Abs(health - _lastHealth) > .025f)
        {
            _lastHealth = health;
            Tint(.74f + .26f * health);
        }
    }

    public void PrepareCaneTie(Plant plant)
    {
        if (_raspberry && _stage == Plant.Stage.Unripe && _caneTie == null)
            _caneTie = RaspberryCaneTie.Attach(plant, _stageObject.transform);
    }

    void ApplyVineFruitStage(Plant.Stage stage, int count)
    {
        if (_stageObject == null || stage != _stage)
        {
            if (_stageObject != null)
            {
                _stageObject.SetActive(false);
                Remove(_stageObject);
            }
            _fruits.Clear();
            _stage = stage;
            string asset = _tomato ? "TomatoStages/" + stage : "GourdStages/Prefabs/" + _gourd + "_" + stage;
            _stageObject = Instantiate(Resources.Load<GameObject>(asset), transform, false);
            if (_gourd != null)
            {
                var foliage = _stageObject.transform.Find("Foliage");
                Height = foliage.GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
                _leaves.Clear();
                _leaves.Add(new LeafRef { Renderer = foliage.GetComponent<Renderer>(), Base = Color.white });
                _lastHealth = -1f;
            }
            for (int i = 1; i <= 6; i++)
            {
                var fruit = _stageObject.transform.Find("Fruit" + i);
                if (fruit == null) break;
                RegisterFruit(fruit, fruit.localScale);
            }
            _lastFruitCount = -1;
        }
        if (count == _lastFruitCount) return;
        _lastFruitCount = count;
        for (int i = 0; i < _fruits.Count; i++)
        {
            _fruits[i].Root.gameObject.SetActive(i < count);
            string stalk = _tomato ? "Pedicel" : "Stalk";
            _stageObject.transform.Find(stalk + (i + 1)).gameObject.SetActive(i < count);
        }
    }

    public void HideGourdStalk(int slot)
    {
        if (_gourd != null && _stageObject != null)
            _stageObject.transform.Find("Stalk" + (slot + 1))?.gameObject.SetActive(false);
    }

    public void PrepareHandHarvest(Plant plant, int count)
    {
        if (HandHarvestReady || _fruits.Count == 0) return;
        HandHarvestReady = true;
        int sockets = _fruits.Count;

        for (int slot = 0; slot < count; slot++)
        {
            if (!plant.CanPick(slot))
            {
                HideGourdStalk(slot);
                continue;
            }
            Transform source = _fruits[slot % sockets].Root;
            Vector3 position = source.position;
            if (count > sockets)
            {
                // Distribute the crop around its stem, keeping the first authored socket height.
                float angle = slot * (360f / count) * Mathf.Deg2Rad;
                float radius = Mathf.Max(0.14f, count * 0.027f);
                position = transform.TransformPoint(new Vector3(Mathf.Cos(angle) * radius,
                    source.localPosition.y, Mathf.Sin(angle) * radius));
            }
            var pedicel = _tomato ? _stageObject.transform.Find("Pedicel" + (slot + 1)) : null;
            PickableFruit.Attach(plant, slot, source, position, pedicel);
        }
        foreach (var fruit in _fruits) fruit.Root.gameObject.SetActive(false);
    }

    /// <summary>Баклажан: широкие листья и два глянцевых фиолетовых плода.</summary>
    void BuildEggplant()
    {
        Part(transform, "Стебель", PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f),
            new Vector3(0.07f, 0.45f, 0.07f), Quaternion.identity, _stem);

        float[] heights = { 0.30f, 0.50f, 0.68f, 0.84f };
        float[] length = { 0.34f, 0.32f, 0.28f, 0.24f };
        float[] width = { 0.20f, 0.19f, 0.17f, 0.14f };
        float[] radius = { 0.15f, 0.14f, 0.12f, 0.09f };

        for (int tier = 0; tier < 4; tier++)
        {
            for (int i = 0; i < 2; i++)
            {
                float angle = tier * 47f + i * 180f;
                Vector3 pos = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad) * radius[tier],
                                          heights[tier],
                                          Mathf.Sin(angle * Mathf.Deg2Rad) * radius[tier]);
                Leaf(pos, angle, 14f + (i % 2) * 8f, length[tier], width[tier], (tier + i) % 2 == 0);
            }
        }

        FruitSphere(new Vector3(0.13f, 0.38f, 0.02f), new Vector3(0.12f, 0.20f, 0.12f),
            Quaternion.Euler(6f, 0f, 8f), true);
        FruitSphere(new Vector3(-0.12f, 0.52f, 0.05f), new Vector3(0.11f, 0.18f, 0.11f),
            Quaternion.Euler(-4f, 0f, -7f), true);

        Flower(new Vector3(0.06f, 0.78f, 0.05f), 0.065f);
        Flower(new Vector3(-0.05f, 0.86f, -0.04f), 0.055f);
    }

    /// <summary>Общая модель для остальных культур: куст и плоды цвета культуры.</summary>
    void BuildGeneric(CropInfo crop)
    {
        float height = crop.Tier >= 4 ? 0.95f : 0.85f;
        Part(transform, "Стебель", PrimitiveType.Cylinder, new Vector3(0f, height * 0.5f, 0f),
            new Vector3(0.05f, height * 0.5f, 0.05f), Quaternion.identity, _stem);

        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f + (crop.Tier % 2) * 22f;
            float y = 0.26f + (i % 3) * 0.16f;
            float length = 0.26f - (i % 3) * 0.02f;
            float width = 0.15f - (i % 2) * 0.02f;
            Vector3 pos = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad) * 0.14f, y,
                                      Mathf.Sin(angle * Mathf.Deg2Rad) * 0.14f);
            Leaf(pos, angle, 20f + (i % 3) * 6f, length, width, i % 2 == 0);
        }

        if (crop.Tier >= 4)
        {
            FruitSphere(new Vector3(0.10f, 0.45f, 0.02f), new Vector3(0.24f, 0.22f, 0.24f),
                Quaternion.identity, true);
        }
        else
        {
            FruitSphere(new Vector3(0.12f, 0.38f, 0.03f), new Vector3(0.12f, 0.11f, 0.12f), Quaternion.identity, true);
            FruitSphere(new Vector3(-0.11f, 0.50f, 0.05f), new Vector3(0.11f, 0.10f, 0.11f), Quaternion.identity, true);
            FruitSphere(new Vector3(0.03f, 0.60f, -0.10f), new Vector3(0.10f, 0.10f, 0.10f), Quaternion.identity, true);
        }

        Flower(new Vector3(0.05f, 0.74f, 0.06f), 0.06f);
        Flower(new Vector3(-0.04f, 0.82f, -0.05f), 0.05f);
    }

    // ------------------------------------------------------------- детали

    void Leaf(Vector3 position, float yaw, float tilt, float length, float width, bool light)
    {
        var rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, tilt);
        var leaf = Part(transform, "Лист", PrimitiveType.Sphere, position,
            new Vector3(length, LeafThickness, width), rotation,
            light ? _leafLight : _leafDark);

        _leaves.Add(new LeafRef
        {
            Renderer = leaf.GetComponent<Renderer>(),
            Base = light ? CropPalette.LeafLight : CropPalette.LeafDark,
        });
    }

    void FruitSphere(Vector3 position, Vector3 scale, Quaternion rotation, bool calyx)
    {
        var fruit = Part(transform, "Плод", PrimitiveType.Sphere, position, scale, rotation, _fruitRipe);

        if (calyx)
        {
            Part(fruit, "Чашечка", PrimitiveType.Sphere, new Vector3(0f, 0.55f, 0f),
                new Vector3(0.78f, 0.12f, 0.78f), Quaternion.identity, _stem);
        }

        _fruits.Add(new FruitRef
        {
            Root = fruit,
            Renderer = fruit.GetComponent<Renderer>(),
            Scale = scale,
        });
    }

    void RegisterFruit(Transform root, Vector3 scale)
    {
        _fruits.Add(new FruitRef
        {
            Root = root,
            Renderer = root.GetComponent<Renderer>(),
            Scale = scale,
        });
    }

    void Flower(Vector3 position, float size)
    {
        var flower = Part(transform, "Цветок", PrimitiveType.Sphere, position,
            new Vector3(size, 0.025f, size), Quaternion.identity, _gold);
        _flowers.Add(flower.gameObject);
    }

    Transform Part(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale,
        Quaternion rotation, Material material)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;

        var collider = go.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Remove(collider);
        }

        var t = go.transform;
        t.SetParent(parent, false);
        t.localPosition = position;
        t.localRotation = rotation;
        t.localScale = scale;

        go.GetComponent<Renderer>().sharedMaterial = material;
        return t;
    }

    static void Remove(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    // ------------------------------------------------------------- материалы

    static Material Load(string key, Color color, float smoothness, float metallic = 0f)
    {
        if (Materials.TryGetValue(key, out var cached) && cached != null) return cached;

        var material = Resources.Load<Material>(MaterialsFolder + key);
        if (material == null) material = CreateMaterial(key, color, smoothness, metallic);

        Materials[key] = material;
        return material;
    }

    /// <summary>Общий материал плода культуры (цвет из палитры).</summary>
    public static Material FruitMaterial(string cropName)
    {
        float gloss = cropName == "Баклажан" ? 0.35f : 0.15f;
        return Load("Плод_" + cropName, CropPalette.Fruit(cropName), gloss);
    }

    /// <summary>Создать материал по правилам дизайн-кода.</summary>
    public static Material CreateMaterial(string name, Color color, float smoothness, float metallic)
    {
        var shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        var material = new Material(shader) { name = name };
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        return material;
    }

    /// <summary>Сбросить кеши: нужно редактору после создания ассетов.</summary>
    public static void ClearCache()
    {
        Materials.Clear();
        _cone = null;
    }

    // ------------------------------------------------------------- конус

    public static Mesh ConeMesh()
    {
        if (_cone != null) return _cone;

        _cone = Resources.Load<Mesh>("CropModels/Конус");
        if (_cone == null) _cone = CreateConeMesh();
        return _cone;
    }

    /// <summary>Низкополигональный конус: основание −1, вершина +1 (как у цилиндра).</summary>
    public static Mesh CreateConeMesh()
    {
        const int segments = 10;

        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var uvs = new List<Vector2>();

        var tip = new Vector3(0f, 1f, 0f);
        var baseCenter = new Vector3(0f, -1f, 0f);

        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;

            var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, -1f, Mathf.Sin(a0) * 0.5f);
            var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, -1f, Mathf.Sin(a1) * 0.5f);

            int side = vertices.Count;
            vertices.Add(tip);
            vertices.Add(p1);
            vertices.Add(p0);
            uvs.Add(new Vector2(0.5f, 1f));
            uvs.Add(new Vector2(1f, 0f));
            uvs.Add(new Vector2(0f, 0f));
            triangles.Add(side);
            triangles.Add(side + 1);
            triangles.Add(side + 2);

            int bottom = vertices.Count;
            vertices.Add(baseCenter);
            vertices.Add(p0);
            vertices.Add(p1);
            uvs.Add(new Vector2(0.5f, 0.5f));
            uvs.Add(new Vector2(0f, 0f));
            uvs.Add(new Vector2(1f, 0f));
            triangles.Add(bottom);
            triangles.Add(bottom + 1);
            triangles.Add(bottom + 2);
        }

        var mesh = new Mesh { name = "Конус" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
