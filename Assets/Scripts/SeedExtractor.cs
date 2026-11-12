using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Экстрактор: 3 плода одной культуры → 1 семя той же культуры (расходник, как пакетик из магазина).
/// Плоды опускаются в приёмник (триггер). Семя появляется на выходном лотке.
/// Над экстрактором написано, сколько плодов каждой культуры уже загружено. Круток не даёт.
/// </summary>
public class SeedExtractor : MonoBehaviour
{
    public const int FruitsPerSeed = 3;

    const float CounterHeight = 0.55f;
    const float CounterCharSize = 0.003f;

    public Transform Outlet;

    readonly Dictionary<string, int> _stock = new Dictionary<string, int>();

    static Font _font;
    TextMesh _counter;
    Transform _counterTransform;

    public IEnumerable<KeyValuePair<string, int>> Stock => _stock;

    void Awake()
    {
        BuildCounter();
        UpdateCounter();
    }

    void LateUpdate()
    {
        if (_counterTransform == null) return;

        var cam = Camera.main;
        if (cam == null) return;

        _counterTransform.rotation = Quaternion.LookRotation(_counterTransform.position - cam.transform.position);
    }

    public void ClearStock()
    {
        _stock.Clear();
        UpdateCounter();
    }

    public void LoadStock(string cropName, int count)
    {
        _stock[cropName] = count;
        UpdateCounter();
    }

    void OnTriggerEnter(Collider other)
    {
        var fruit = other.GetComponentInParent<Fruit>();
        if (fruit == null || fruit.Used) return;

        fruit.Used = true;
        string crop = fruit.CropName;
        int count;
        _stock.TryGetValue(crop, out count);
        count++;
        Destroy(fruit.gameObject);

        if (count >= FruitsPerSeed)
        {
            count -= FruitsPerSeed;
            SpawnSeed(crop);
        }

        _stock[crop] = count;
        UpdateCounter();
        GameSaver.RequestSave();
    }

    void SpawnSeed(string cropName)
    {
        if (ShopBoard.Instance == null || Outlet == null) return;

        var packet = ShopBoard.Instance.SpawnPacket(cropName, true);
        packet.transform.SetPositionAndRotation(Outlet.position, Outlet.rotation);
    }

    void BuildCounter()
    {
        if (_counter != null) return;

        var go = new GameObject("Счётчик");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, CounterHeight, 0f);
        _counterTransform = go.transform;

        _counter = go.AddComponent<TextMesh>();
        _counter.font = CounterFont();
        _counter.fontSize = 64;
        _counter.characterSize = CounterCharSize;
        _counter.anchor = TextAnchor.MiddleCenter;
        _counter.alignment = TextAlignment.Center;
        _counter.color = Color.white;
        go.GetComponent<MeshRenderer>().sharedMaterial = _counter.font.material;
    }

    void UpdateCounter()
    {
        if (_counter == null) return;

        var lines = new List<string>();
        foreach (var pair in _stock)
        {
            if (pair.Value <= 0) continue;
            lines.Add(pair.Key + "  " + pair.Value + "/" + FruitsPerSeed);
        }

        _counter.text = lines.Count > 0 ? string.Join("\n", lines) : "пусто";
    }

    static Font CounterFont()
    {
        if (_font != null) return _font;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }
}
