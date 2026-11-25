using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Сохранения: 3 слота, автосохранение и догон роста растений после запуска.</summary>
public class GameSaver : MonoBehaviour
{
    public const int SlotCount = 3;

    [Tooltip("Номер слота сохранения: 1–3")]
    public int Slot = 1;

    [Tooltip("Как часто сохранять автоматически, секунд")]
    public float AutosaveInterval = 30f;

    static GameSaver _instance;
    float _nextAutosave;
    float _nextRequested;
    bool _dirty;

    int ClampedSlot => Mathf.Clamp(Slot, 1, SlotCount);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("Сохранения");
        _instance = go.AddComponent<GameSaver>();
    }

    void Awake()
    {
        _instance = this;
    }

    void Start()
    {
        Load();
        _nextAutosave = Time.unscaledTime + AutosaveInterval;
    }

    void Update()
    {
        if (_dirty && Time.unscaledTime >= _nextRequested)
        {
            Save();
        }
        else if (Time.unscaledTime >= _nextAutosave)
        {
            Save();
            _nextAutosave = Time.unscaledTime + AutosaveInterval;
        }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    void OnApplicationQuit()
    {
        Save();
    }

    /// <summary>Запросить сохранение после важного действия (посадка, уход, сбор).</summary>
    public static void RequestSave()
    {
        if (_instance == null) return;

        _instance._dirty = true;
        _instance._nextRequested = Time.unscaledTime + 1f;
    }

    void Save()
    {
        _dirty = false;

        var data = new SaveData
        {
            savedAtTicks = DateTime.UtcNow.Ticks,
            coins = GardenManager.Instance != null ? GardenManager.Instance.Coins : 0,
            harvested = GardenManager.Instance != null ? GardenManager.Instance.Harvested : 0,
            crystals = GardenManager.Instance != null ? GardenManager.Instance.Crystals : 0,
            shop = ShopBoard.Instance != null ? ShopBoard.Instance.ToSave() : new ShopSave(),
        };

        foreach (var bed in SortedBeds())
        {
            var bedSave = new BedSave { name = bed.name };
            foreach (var plant in bed.Plants)
            {
                if (plant != null && plant.Crop != null && !plant.HarvestFinished) bedSave.plants.Add(plant.ToSave());
            }
            data.beds.Add(bedSave);
        }

        SaveFile.Write(ClampedSlot, data);
    }

    void Load()
    {
        var data = SaveFile.Read(ClampedSlot);
        if (data == null) return;

        float elapsed = (float)(DateTime.UtcNow - new DateTime(data.savedAtTicks, DateTimeKind.Utc)).TotalSeconds;
        if (GardenManager.Instance != null) GardenManager.Instance.Restore(data.coins, data.harvested, data.crystals);
        if (ShopBoard.Instance != null) ShopBoard.Instance.Restore(data.shop);

        var beds = SortedBeds();
        foreach (var bedSave in data.beds)
        {
            var bed = beds.Find(b => b.name == bedSave.name);
            if (bed == null) continue;

            foreach (var save in bedSave.plants)
            {
                var crop = CropCatalog.Find(save.crop);
                if (crop == null) continue;

                var plant = bed.RestorePlant(crop, save.slot);
                if (plant == null) continue;

                plant.Restore(crop, save);
                plant.Advance(Mathf.Max(0f, elapsed));
            }
        }

        Debug.Log("Сохранение загружено (слот " + ClampedSlot + "). Прошло " + Mathf.RoundToInt(elapsed) + " с.");
    }

    static List<PlantBed> SortedBeds()
    {
        var beds = new List<PlantBed>(UnityEngine.Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None));
        beds.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return beds;
    }
}
