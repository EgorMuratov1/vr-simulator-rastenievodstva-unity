using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Грядка: принимает семена (пакетики), полив из лейки и инструменты ухода.
/// Культура растёт только на грядке своего типа.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PlantBed : MonoBehaviour
{
    [Header("Тип грядки")]
    public BedType Bed = BedType.Open;

    [Header("Точки посадки (заполняется автоматически при сборке сцены)")]
    public List<Transform> Slots = new List<Transform>();

    [Header("Почва и полив")]
    public Color DrySoil = new Color(0.33f, 0.22f, 0.12f);
    public Color WetSoil = new Color(0.14f, 0.09f, 0.05f);
    [Tooltip("Сколько воды за секунду струи уходит из лейки и попадает на грядку")]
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

        var tool = other.GetComponentInParent<CareTool>();
        if (tool != null) UseTool(tool);
    }

    void OnTriggerStay(Collider other)
    {
        var stream = other.GetComponentInParent<WaterStream>();
        if (stream == null) return;

        float taken = stream.Drain(WaterPerSecond * Time.deltaTime);
        if (taken > 0f) AddWater(taken);
    }

    void OnTriggerExit(Collider other)
    {
        var seed = other.GetComponentInParent<SeedPacket>();
        if (seed != null) _seedsInRange.Remove(seed);
    }

    public void PlantSeed(SeedPacket seed)
    {
        var crop = CropCatalog.Find(seed.CropName);
        if (crop == null)
        {
            Debug.LogWarning("Неизвестная культура: " + seed.CropName);
            return;
        }

        if (crop.Bed != Bed)
        {
            Debug.Log(crop.Name + " нельзя посадить на грядку типа " + Bed + ".");
            return;
        }

        int index = GetFreeSlotIndex();
        if (index < 0) return;

        var plant = RestorePlant(crop, index);
        plant.Setup(crop);
        GameSaver.RequestSave();

        if (seed.Consumable) Destroy(seed.gameObject);
    }

    /// <summary>Создать растение в слоте без инициализации: для загрузки сохранения (затем Restore).</summary>
    public Plant RestorePlant(CropInfo crop, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= Slots.Count || Slots[slotIndex] == null) return null;

        var plant = Plant.Create(Slots[slotIndex].position, transform);
        plant.name = "Растение (" + crop.Name + ")";
        plant.SlotIndex = slotIndex;
        _plants.Add(plant);
        return plant;
    }

    void UseTool(CareTool tool)
    {
        if (!tool.HasUses) return;

        var target = NearestPlant(tool.transform.position);
        if (target != null && target.ApplyCare(tool.Action)) tool.Consume();
    }

    Plant NearestPlant(Vector3 point)
    {
        Plant best = null;
        float bestDistance = float.MaxValue;
        foreach (var plant in _plants)
        {
            if (plant == null) continue;
            float distance = Vector3.Distance(plant.transform.position, point);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = plant;
            }
        }
        return best;
    }

    int GetFreeSlotIndex()
    {
        for (int i = 0; i < Slots.Count; i++)
        {
            if (Slots[i] == null) continue;

            bool busy = false;
            foreach (var p in _plants)
            {
                if (p != null && Vector3.Distance(p.transform.position, Slots[i].position) < 0.25f) { busy = true; break; }
            }
            if (!busy) return i;
        }
        return -1;
    }

    /// <summary>Полив: вода попадает на все растения грядки и выполняет действие «полив».</summary>
    public void AddWater(float amount)
    {
        _wetness = Mathf.Clamp01(_wetness + amount);
        foreach (var plant in _plants)
        {
            if (plant == null) continue;
            plant.AddWater(amount);
            plant.ApplyCare(CareAction.Water);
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
