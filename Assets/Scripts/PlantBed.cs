using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Грядка: принимает семена (пакетики) и воду (лейка), растит растения в слотах.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PlantBed : MonoBehaviour
{
    [Header("Точки посадки (заполняется автоматически при сборке сцены)")]
    public List<Transform> Slots = new List<Transform>();

    [Header("Почва")]
    public Color DrySoil = new Color(0.33f, 0.22f, 0.12f);
    public Color WetSoil = new Color(0.14f, 0.09f, 0.05f);
    public float WaterPerSecond = 0.35f;

    readonly List<Plant> _plants = new List<Plant>();
    readonly HashSet<SeedPacket> _seedsInRange = new HashSet<SeedPacket>();
    Renderer _soilRenderer;
    Material _soilMaterial;
    float _wetness;

    public IReadOnlyList<Plant> Plants => _plants;
    public int PlantedCount => _plants.Count;

    public void SetSoil(Renderer soilRenderer)
    {
        _soilRenderer = soilRenderer;
        if (soilRenderer != null) _soilMaterial = soilRenderer.material;
    }

    void Awake()
    {
        var box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    void Update()
    {
        _wetness = Mathf.MoveTowards(_wetness, 0f, Time.deltaTime * 0.04f);
        UpdateSoilColor();

        // убираем сорванные растения из списка
        for (int i = _plants.Count - 1; i >= 0; i--)
        {
            if (_plants[i] == null) _plants.RemoveAt(i);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        var seed = other.GetComponentInParent<SeedPacket>();
        if (seed != null)
        {
            if (_seedsInRange.Add(seed)) PlantSeed(seed);
            return;
        }

        if (HasWater(other)) AddWater(WaterPerSecond * 0.5f);
    }

    void OnTriggerStay(Collider other)
    {
        if (HasWater(other)) AddWater(WaterPerSecond * Time.deltaTime);
    }

    void OnTriggerExit(Collider other)
    {
        var seed = other.GetComponentInParent<SeedPacket>();
        if (seed != null) _seedsInRange.Remove(seed);
    }

    static bool HasWater(Collider other) => other.GetComponentInParent<WaterStream>() != null;

    public void PlantSeed(SeedPacket seed)
    {
        Transform slot = GetFreeSlot();
        if (slot == null) return;

        var plant = Plant.Create(slot.position, transform);
        plant.name = "Растение (" + seed.CropName + ")";
        plant.GrowthTime = seed.GrowthTime;
        _plants.Add(plant);
    }

    Transform GetFreeSlot()
    {
        foreach (var slot in Slots)
        {
            if (slot == null) continue;
            bool busy = false;
            foreach (var p in _plants)
            {
                if (p != null && Vector3.Distance(p.transform.position, slot.position) < 0.25f) { busy = true; break; }
            }
            if (!busy) return slot;
        }
        return null;
    }

    public void AddWater(float amount)
    {
        _wetness = Mathf.Clamp01(_wetness + amount);
        foreach (var p in _plants)
        {
            if (p != null) p.Water_(amount * 4f);
        }
        UpdateSoilColor();
    }

    void UpdateSoilColor()
    {
        if (_soilMaterial == null) return;
        var c = Color.Lerp(DrySoil, WetSoil, _wetness);
        if (_soilMaterial.HasProperty("_Color")) _soilMaterial.SetColor("_Color", c);
        if (_soilMaterial.HasProperty("_BaseColor")) _soilMaterial.SetColor("_BaseColor", c);
    }
}
