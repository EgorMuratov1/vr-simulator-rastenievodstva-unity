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

    [SerializeField] Renderer _soilRenderer;

    readonly List<Plant> _plants = new List<Plant>();
    readonly HashSet<SeedPacket> _seedsInRange = new HashSet<SeedPacket>();
    SoilMoisture _moisture;
    CarrotFurrow _carrots;

    public IReadOnlyList<Plant> Plants => _plants;
    public int PlantedCount => _plants.Count;

    public void SetSoil(Renderer soilRenderer) => _soilRenderer = soilRenderer;

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void Start()
    {
        // Older scenes only named the soil object, without storing a renderer reference.
        if (_soilRenderer == null) _soilRenderer = transform.Find("Почва")?.GetComponent<Renderer>();
        if (_soilRenderer != null) _moisture = new SoilMoisture(_soilRenderer, Slots);
        if (Bed == BedType.Open) _carrots = new CarrotFurrow(this);
    }

    void OnDestroy() => _moisture?.Dispose();

    void LateUpdate()
    {
        // убираем сорванные растения из списка
        for (int i = _plants.Count - 1; i >= 0; i--)
        {
            if (_plants[i] == null) _plants.RemoveAt(i);
        }
        _carrots?.Update();
        _moisture?.Refresh(_plants);
    }

    void OnTriggerEnter(Collider other)
    {
        var seed = other.GetComponentInParent<SeedPacket>();
        if (seed != null)
        {
            if (_seedsInRange.Add(seed)) PlantSeed(seed);
            return;
        }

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

        if (crop.Name == "Морковь") return; // The held packet sows along the guided furrow.
        int index = GetFreeSlotIndex();
        if (index < 0) return;

        var plant = RestorePlant(crop, index);
        plant.Setup(crop);
        GreenhouseAudio.Play("Paper", plant.transform.position, .40f);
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

    public bool TryCareAt(CareAction action, Vector3 point)
    {
        var target = NearestPlant(point);
        return target != null && target.ApplyCare(action);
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
            if (IsSlotFree(i)) return i;
        return -1;
    }

    internal bool IsSlotFree(int index)
    {
        if (Slots[index] == null) return false;
        foreach (var plant in _plants)
            if (plant != null && (plant.SlotIndex == index ||
                Vector3.Distance(plant.transform.position, Slots[index].position) < .25f)) return false;
        return true;
    }

    // A droplet belongs to the plant it hits, or to the slot underneath its soil impact.
    public void WaterAt(RaycastHit hit, float amount)
    {
        if (amount <= 0f) return;
        Plant target;
        if (_soilRenderer != null && hit.collider.transform == _soilRenderer.transform)
        {
            if (Vector3.Dot(hit.normal, _soilRenderer.transform.up) < .5f) return;
            int slot = ClosestSlot(hit.point);
            target = null;
            foreach (var plant in _plants)
            {
                if (plant != null && plant.SlotIndex == slot) { target = plant; break; }
            }
        }
        else target = hit.collider.GetComponentInParent<Plant>();

        if (target == null || target.HarvestFinished) return;
        target.AddWater(amount);
        target.ApplyCare(CareAction.Water);
    }

    int ClosestSlot(Vector3 point)
    {
        int slot = -1;
        float best = float.PositiveInfinity;
        for (int i = 0; i < Slots.Count; i++)
        {
            if (Slots[i] == null) continue;
            float distance = (point - Slots[i].position).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            slot = i;
        }
        return slot;
    }
}
