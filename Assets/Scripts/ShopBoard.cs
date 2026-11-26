using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Магазин: семена 1★–2★ за монеты (5 штук каждого вида в реальную неделю)
/// и мешочки монет за кристаллы. Купленные семена — пакетики, которые можно посадить.
/// </summary>
public class ShopBoard : MonoBehaviour
{
    public const int WeeklySeedLimit = 5;
    public const int ExtractorPrice = 500;

    public static ShopBoard Instance { get; private set; }

    [Tooltip("Показать тестовую кнопку +500 кристаллов (только для проверки)")]
    public bool TestMode;

    struct Bag
    {
        public readonly string Name;
        public readonly int Crystals;
        public readonly int Coins;

        public Bag(string name, int crystals, int coins)
        {
            Name = name;
            Crystals = crystals;
            Coins = coins;
        }
    }

    static readonly Bag[] Bags =
    {
        new Bag("Маленький", 60, 1000),
        new Bag("Средний", 250, 5000),
        new Bag("Большой", 900, 20000),
    };

    static Material _packetMaterial;

    int _week = -1;
    bool _extractorOwned;
    readonly Dictionary<string, int> _bought = new Dictionary<string, int>();
    readonly List<ShopButton> _buttons = new List<ShopButton>();
    float _nextRefresh;

    public static int SeedPrice(int tier)
    {
        return tier == 1 ? 8 : 20;
    }

    static readonly string[] SeedOffers = { "Помидор", "Огурец", "Баклажан", "Редис", "Морковь", "Репчатый лук", "Капуста белокочанная", "Картофель" };

    public static bool Sells(CropInfo crop)
    {
        return crop != null && Array.IndexOf(SeedOffers, crop.Name) >= 0;
    }

    // Centre of the collection shelf's top, in shop coordinates.
    static readonly Vector3 ShelfTop = new Vector3(-0.70f, -0.73f, -0.18f);
    public Vector3 SpawnPoint => transform.TransformPoint(ShelfTop + Vector3.up * 0.01f);

    Vector3 FreeShelfPosition(Vector3 packetSize)
    {
        // Include packets bought or restored earlier in this same frame.
        Physics.SyncTransforms();
        var clearance = packetSize * 0.5f + Vector3.one * 0.001f;
        for (int layer = 0; ; layer++)
        {
            for (int slot = 0; slot < 6; slot++)
            {
                var offset = new Vector3((slot % 3 - 1) * 0.115f,
                    clearance.y + 0.001f + layer * (packetSize.y + 0.005f),
                    (slot / 3 - 0.5f) * 0.15f);
                var position = transform.TransformPoint(ShelfTop + offset);
                if (!Physics.CheckBox(position, clearance, transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    return position;
            }
        }
    }

    void Awake()
    {
        Instance = this;
        HarvestInput.EnsureExists();
        BuildBoard();
        ApplyExtractor();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (Time.unscaledTime < _nextRefresh) return;
        _nextRefresh = Time.unscaledTime + 0.25f;

        foreach (var button in _buttons)
        {
            button.Label.text = button.Text();
        }
    }

    public SeedPacket SpawnPacket(string cropName, bool consumable, Transform outlet = null)
    {
        var prefab = SeedPacket.LoadPrefab(cropName);
        if (prefab != null)
        {
            var size = prefab.GetComponent<BoxCollider>().size;
            var position = outlet != null ? outlet.position : FreeShelfPosition(size);
            var packet = Instantiate(prefab, position, outlet != null ? outlet.rotation : transform.rotation);
            packet.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            packet.name = "Пакетик: " + cropName;
            packet.Consumable = consumable;
            return packet;
        }

        var packetSize = new Vector3(0.08f, 0.12f, 0.02f);

        // корень с единичным масштабом, чтобы подпись над пакетиком поворачивалась без искажений
        var go = new GameObject("Пакетик: " + cropName);
        go.transform.SetPositionAndRotation(outlet != null ? outlet.position : FreeShelfPosition(packetSize),
            outlet != null ? outlet.rotation : transform.rotation);

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Корпус";
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = packetSize;
        body.GetComponent<Renderer>().sharedMaterial = PacketMaterial();
        UnityEngine.Object.Destroy(body.GetComponent<Collider>());

        var box = go.AddComponent<BoxCollider>();
        box.size = packetSize;

        var rb = go.AddComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.mass = 0.1f;
        rb.angularDamping = 4f;

        go.AddComponent<XRGrabInteractable>();

        var seed = go.AddComponent<SeedPacket>();
        seed.CropName = cropName;
        seed.Consumable = consumable;
        return seed;
    }

    public ShopSave ToSave()
    {
        EnsureWeek();

        var save = new ShopSave { week = _week, extractorOwned = _extractorOwned };
        foreach (var pair in _bought)
        {
            save.bought.Add(new CountSave { name = pair.Key, count = pair.Value });
        }

        foreach (var seed in UnityEngine.Object.FindObjectsByType<SeedPacket>(FindObjectsSortMode.None))
        {
            if (seed.Consumable) save.packets.Add(seed.CropName);
        }

        var extractor = FindExtractor();
        var scale = UnityEngine.Object.FindAnyObjectByType<SaleCrate>();
        var carry = CarryBasket.Instance;
        FruitBasket.Find()?.SaveWaiting(save.fruits);
        foreach (var fruit in UnityEngine.Object.FindObjectsByType<Fruit>(FindObjectsSortMode.None))
        {
            if (fruit.Used) continue;
            if (carry != null && carry.Contains(fruit) && !fruit.GetComponent<XRGrabInteractable>().isSelected)
            {
                save.carryBasket.Add(carry.SaveFruit(fruit));
                continue;
            }
            if (extractor != null && extractor.IsInHopper(fruit)) continue;
            if (scale != null && scale.IsOnPan(fruit)) save.scalePan.Add(scale.SaveFruit(fruit));
            else save.fruits.Add(new FruitSave { crop = fruit.CropName, price = fruit.Price });
        }

        if (extractor != null)
        {
            extractor.SaveHopper(save.hopper);
            // Keep the original save scale: 360 degrees represents a complete batch.
            save.extractorTurn = extractor.TurnDegrees / SeedExtractor.TurnsPerBatch;
            save.extractorCrushed = extractor.Crushed;
            save.extractorQueue.AddRange(extractor.OutputQueue);
            foreach (var pair in extractor.Stock)
            {
                if (pair.Value > 0) save.extractorStock.Add(new CountSave { name = pair.Key, count = pair.Value });
            }
        }

        return save;
    }

    public void Restore(ShopSave save)
    {
        if (save == null) return;

        _week = save.week;
        _bought.Clear();
        foreach (var entry in save.bought) _bought[entry.name] = entry.count;
        foreach (var cropName in save.packets) SpawnPacket(cropName, true);

        _extractorOwned = save.extractorOwned;
        ApplyExtractor();

        // плоды, которые были в корзинке или в руке, возвращаются в корзинку
        var basket = FruitBasket.Find();
        var scale = UnityEngine.Object.FindAnyObjectByType<SaleCrate>();
        if (save.carryBasket != null)
        {
            foreach (var item in save.carryBasket)
            {
                var crop = CropCatalog.Find(item.crop);
                if (crop == null) continue;
                if (CarryBasket.Instance != null) CarryBasket.Instance.RestoreFruit(crop, item);
                else if (basket != null) basket.Store(crop, item.price);
                else Fruit.Spawn(crop, item.price, SpawnPoint);
            }
        }
        if (save.scalePan != null)
        {
            foreach (var item in save.scalePan)
            {
                var crop = CropCatalog.Find(item.crop);
                if (crop == null) continue;
                if (scale != null) scale.RestoreFruit(crop, item.price, item.position, item.rotation);
                else if (basket != null) basket.Store(crop, item.price);
                else Fruit.Spawn(crop, item.price, SpawnPoint);
            }
        }
        foreach (var fruit in save.fruits)
        {
            var crop = CropCatalog.Find(fruit.crop);
            if (crop == null) continue;

            if (basket != null) basket.Store(crop, fruit.price);
            else Fruit.Spawn(crop, fruit.price, SpawnPoint);
        }

        var extractor = FindExtractor();
        if (extractor != null)
        {
            extractor.ClearStock();
            foreach (var entry in save.extractorStock) extractor.LoadStock(entry.name, entry.count);
            extractor.RestoreBatch(save.extractorTurn, save.extractorCrushed, save.extractorOutputCrop, save.extractorPacketsWaiting, save.extractorQueue);
            extractor.RestoreHopper(save.hopper);
        }
    }

    void BuyExtractor()
    {
        if (_extractorOwned) return;

        if (GardenManager.Instance == null || !GardenManager.Instance.TrySpendCoins(ExtractorPrice))
        {
            Debug.Log("Не хватает монет на экстрактор");
            return;
        }

        GreenhouseAudio.Play("Coins", transform.Find("UpgradeStand").position, .48f);
        _extractorOwned = true;
        ApplyExtractor();
        GameSaver.RequestSave();
    }

    void ApplyExtractor()
    {
        var extractor = FindExtractor();
        if (extractor != null) extractor.gameObject.SetActive(_extractorOwned);
    }

    static SeedExtractor FindExtractor()
    {
        return UnityEngine.Object.FindAnyObjectByType<SeedExtractor>(FindObjectsInactive.Include);
    }

    void BuySeed(CropInfo crop)
    {
        EnsureWeek();

        if (GetBought(crop.Name) >= WeeklySeedLimit)
        {
            Debug.Log("Лимит на эту неделю исчерпан: " + crop.Name);
            return;
        }

        if (GardenManager.Instance == null || !GardenManager.Instance.TrySpendCoins(SeedPrice(crop.Tier)))
        {
            Debug.Log("Не хватает монет на " + crop.Name);
            return;
        }

        _bought[crop.Name] = GetBought(crop.Name) + 1;
        SpawnPacket(crop.Name, true);
        GreenhouseAudio.Play("Coins", transform.position, .48f);
        GameSaver.RequestSave();
    }

    void BuyBag(Bag bag)
    {
        if (GardenManager.Instance == null || !GardenManager.Instance.TrySpendCrystals(bag.Crystals))
        {
            Debug.Log("Не хватает кристаллов на мешочек «" + bag.Name + "»");
            return;
        }

        GardenManager.Instance.AddCoins(bag.Coins);
        GreenhouseAudio.Play("Coins", transform.Find("UpgradeStand").position, .48f);
        GameSaver.RequestSave();
    }

    void EnsureWeek()
    {
        int week = CurrentWeek();
        if (week == _week) return;

        _week = week;
        _bought.Clear();
    }

    int GetBought(string cropName)
    {
        int count;
        return _bought.TryGetValue(cropName, out count) ? count : 0;
    }

    int Remaining(string cropName)
    {
        EnsureWeek();
        return WeeklySeedLimit - GetBought(cropName);
    }

    static int CurrentWeek()
    {
        return (GardenClock.Now.Date - new DateTime(2000, 1, 3)).Days / 7;
    }

    // ---------- доска ----------

    void BuildBoard()
    {
        var stand = FindStand("ShopStand", Vector3.zero);
        stand.Find("PrintedPrices").gameObject.SetActive(false);
        for (int i = 0; i < SeedOffers.Length; i++)
        {
            var crop = CropCatalog.Find(SeedOffers[i]);
            var key = BindKey(stand, i, () => BuySeed(crop));
            var price = BoardText(key.transform, "Цена", new Vector3(0.05f, 0f, -0.006f), 0.010f);
            price.text = SeedPrice(crop.Tier).ToString();
            key.Label = BoardText(key.transform, "Остаток", new Vector3(0.05f, -0.057f, -0.006f), 0.0032f);
            key.Text = () => Remaining(crop.Name) + "/" + WeeklySeedLimit;
            _buttons.Add(key);
        }

        var upgrades = FindStand("UpgradeStand", Vector3.left * 1.4f);
        upgrades.Find("PrintedCaptions").gameObject.SetActive(false);
        int slot = 0;
        void AddUpgrade(Action action, Func<string> caption)
        {
            var key = BindKey(upgrades, slot++, action);
            key.Label = BoardText(key.transform, "Подпись", new Vector3(0f, 0f, -0.006f), 0.0045f);
            key.Text = caption;
            _buttons.Add(key);
        }
        foreach (var bag in Bags)
            AddUpgrade(() => BuyBag(bag), () => "Мешок: " + bag.Name + "\n" + bag.Crystals + " крист. → " + bag.Coins + " мон.");
        AddUpgrade(BuyExtractor, () => _extractorOwned ? "Экстрактор куплен" : "Экстрактор\n" + ExtractorPrice + " мон.");
        if (TestMode)
            AddUpgrade(() =>
            {
                if (GardenManager.Instance == null) return;
                GardenManager.Instance.AddCrystals(500);
                GameSaver.RequestSave();
            }, () => "Тест: +500 кристаллов");
    }

    Transform FindStand(string standName, Vector3 offset)
    {
        var existing = transform.Find(standName);
        if (existing != null) return existing;
        var prefab = Resources.Load<GameObject>("Shop/" + standName);
        var stand = Instantiate(prefab, transform, false);
        stand.name = standName;
        stand.transform.localPosition = offset;
        return stand.transform;
    }

    static ShopButton BindKey(Transform stand, int index, Action action)
    {
        var go = stand.Find("Key" + index).gameObject;
        go.SetActive(true);
        go.AddComponent<BoxCollider>().size = new Vector3(0.378f, 0.189f, 0.015f);
        var button = go.AddComponent<ShopButton>();
        button.OnPress = action;
        return button;
    }

    static TextMesh BoardText(Transform parent, string name, Vector3 position, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        var label = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.font = font;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        label.fontSize = 64;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = new Color(0.24f, 0.13f, 0.06f);
        return label;
    }

    static Material PacketMaterial()
    {
        if (_packetMaterial == null) _packetMaterial = MakeMaterial(new Color(0.9f, 0.8f, 0.4f));
        return _packetMaterial;
    }

    static Material MakeMaterial(Color color)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        var mat = new Material(shader);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        return mat;
    }
}

