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

    public static bool Sells(CropInfo crop)
    {
        return crop.Tier <= 2;
    }

    public Vector3 SpawnPoint => transform.TransformPoint(new Vector3(0f, -0.45f, -0.3f));

    void Awake()
    {
        Instance = this;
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

    public SeedPacket SpawnPacket(string cropName, bool consumable)
    {
        var packetSize = new Vector3(0.08f, 0.12f, 0.02f);

        // корень с единичным масштабом, чтобы подпись над пакетиком поворачивалась без искажений
        var go = new GameObject("Пакетик: " + cropName);
        go.transform.position = SpawnPoint;

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Корпус";
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = packetSize;
        body.GetComponent<Renderer>().sharedMaterial = PacketMaterial();
        UnityEngine.Object.Destroy(body.GetComponent<Collider>());

        var box = go.AddComponent<BoxCollider>();
        box.size = packetSize;

        var rb = go.AddComponent<Rigidbody>();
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

        foreach (var fruit in UnityEngine.Object.FindObjectsByType<Fruit>(FindObjectsSortMode.None))
        {
            if (!fruit.Used) save.fruits.Add(new FruitSave { crop = fruit.CropName, price = fruit.Price });
        }

        var extractor = FindExtractor();
        if (extractor != null)
        {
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
        int index = 0;
        foreach (var fruit in save.fruits)
        {
            var crop = CropCatalog.Find(fruit.crop);
            if (crop == null) continue;

            Vector3 position = basket != null ? basket.RandomPointInside(index) : SpawnPoint;
            Fruit.Spawn(crop, fruit.price, position);
            index++;
        }

        var extractor = FindExtractor();
        if (extractor != null)
        {
            extractor.ClearStock();
            foreach (var entry in save.extractorStock) extractor.LoadStock(entry.name, entry.count);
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
        return (DateTime.UtcNow.Date - new DateTime(2000, 1, 3)).Days / 7;
    }

    // ---------- доска ----------

    void BuildBoard()
    {
        var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
        back.name = "Доска";
        back.transform.SetParent(transform, false);
        back.transform.localPosition = new Vector3(0f, 0.05f, 0.03f);
        back.transform.localScale = new Vector3(1.15f, 0.95f, 0.02f);
        UnityEngine.Object.Destroy(back.GetComponent<Collider>());
        back.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.12f, 0.12f, 0.14f));

        var rows = new int[3];
        foreach (var crop in CropCatalog.All)
        {
            if (!Sells(crop)) continue;

            int column = crop.Tier - 1;
            int row = rows[crop.Tier]++;
            var position = new Vector3(column == 0 ? -0.27f : 0.27f, 0.36f - row * 0.075f, 0f);

            var button = CreateButton(crop.Name, position, new Vector2(0.5f, 0.06f), () => BuySeed(crop));
            button.Text = () => crop.Name + " · " + SeedPrice(crop.Tier) + " мон. · " + Remaining(crop.Name) + "/" + WeeklySeedLimit;
        }

        for (int i = 0; i < Bags.Length; i++)
        {
            var bag = Bags[i];
            var position = new Vector3(-0.36f + i * 0.36f, -0.14f, 0f);

            var button = CreateButton("Мешок " + bag.Name, position, new Vector2(0.34f, 0.09f), () => BuyBag(bag));
            button.Text = () => "Мешок " + bag.Name + "\n" + bag.Crystals + " крист → " + bag.Coins + " мон";
        }

        var extractorButton = CreateButton("Экстрактор", new Vector3(0f, -0.27f, 0f), new Vector2(0.4f, 0.06f), BuyExtractor);
        extractorButton.Text = () => _extractorOwned ? "Экстрактор куплен" : "Экстрактор · " + ExtractorPrice + " мон.";

        if (TestMode)
        {
            CreateButton("Тест", new Vector3(0f, -0.36f, 0f), new Vector2(0.4f, 0.06f), () =>
            {
                if (GardenManager.Instance == null) return;
                GardenManager.Instance.AddCrystals(500);
                GameSaver.RequestSave();
            }).Text = () => "Тест: +500 кристаллов";
        }
    }

    ShopButton CreateButton(string name, Vector3 localPosition, Vector2 size, Action onPress)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Кнопка: " + name;
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPosition + new Vector3(0f, 0f, -0.02f);
        go.transform.localScale = new Vector3(size.x, size.y, 0.02f);
        go.GetComponent<Renderer>().sharedMaterial = MakeMaterial(new Color(0.25f, 0.45f, 0.3f));

        var labelObject = new GameObject("Надпись: " + name);
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = localPosition + new Vector3(0f, 0f, -0.035f);

        var label = labelObject.AddComponent<TextMesh>();
        label.characterSize = 0.0055f;
        label.fontSize = 64;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = Color.white;

        var button = go.AddComponent<ShopButton>();
        button.Label = label;
        button.OnPress = onPress;
        _buttons.Add(button);
        return button;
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
