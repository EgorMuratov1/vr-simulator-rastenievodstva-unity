using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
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

    bool playing, rehearsal, switching;
    float menuHeld;
    SaveSelection selector;
    readonly List<GameObject> hiddenRoots = new List<GameObject>();
    public string PhotoAlbum => rehearsal ? "rehearsal" : "slot_" + ClampedSlot;

    int ClampedSlot => Mathf.Clamp(Slot, 1, SlotCount);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.path != "Assets/Scenes/GardeningSimulator.unity" || _instance != null) return;

        var go = new GameObject("Сохранения");
        _instance = go.AddComponent<GameSaver>();
    }

    void Awake()
    {
        _instance = this;
    }

    void Start()
    {
        var cameraRoot = Camera.main != null ? Camera.main.transform.root.gameObject : null;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            // Keep head tracking, input and the ground beneath the player's feet during selection.
            if (!root.activeSelf || root == gameObject || root == cameraRoot || root.name == "Земля" ||
                root.GetComponentInChildren<XRInteractionManager>(true) != null ||
                root.GetComponent<UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager>() != null) continue;
            hiddenRoots.Add(root);
            root.SetActive(false);
        }
        selector = gameObject.AddComponent<SaveSelection>();
        selector.Open(Begin);
    }

    void Begin(int choice)
    {
        if (switching || playing) return;
        bool demo = choice == SlotCount + 1;
        SaveData data;
        try
        {
            if (demo)
            {
                var preset = Resources.Load<TextAsset>("DefenseRehearsal");
                if (preset == null) throw new InvalidDataException("Нет файла репетиции.");
                data = JsonUtility.FromJson<SaveData>(preset.text);
                if (data == null) throw new InvalidDataException("Пустая репетиция.");
            }
            else
            {
                data = SaveFile.Read(choice);
                if (File.Exists(SaveFile.PathFor(choice)) && (data == null || data.savedAtTicks <= 0 ||
                    data.savedAtTicks > DateTime.MaxValue.Ticks)) throw new InvalidDataException("Некорректное время сохранения.");
            }
        }
        catch (Exception error)
        {
            Debug.LogWarning("Не удалось открыть сохранение: " + error.Message);
            selector.ShowError("Не удалось прочитать сохранение. Выбери другой слот.");
            return;
        }

        switching = true;
        rehearsal = demo;
        if (!demo) Slot = choice;
        selector.Close();
        foreach (var root in hiddenRoots) if (root != null) root.SetActive(true);
        hiddenRoots.Clear();
        StartCoroutine(EnterGame(data));
    }

    IEnumerator EnterGame(SaveData data)
    {
        yield return null; // Let the beds, shop and tools complete their Start callbacks.
        try
        {
            if (data != null) Restore(data, rehearsal ? 0f :
                (float)(DateTime.UtcNow - new DateTime(data.savedAtTicks, DateTimeKind.Utc)).TotalSeconds);
            FindAnyObjectByType<GardenPhotoLine>()?.OpenAlbum(PhotoAlbum);
            FindAnyObjectByType<GardenPhotoAlbum>()?.OpenAlbum(PhotoAlbum);
            if (rehearsal)
                foreach (var can in WaterStream.Active) can.EmptyForRehearsal();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            SceneManager.LoadScene(gameObject.scene.buildIndex);
            yield break;
        }
        _dirty = false;
        _nextAutosave = Time.unscaledTime + AutosaveInterval;
        switching = false;
        playing = true;
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void Update()
    {
        if (!playing || switching) return;
        var leftHand = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        bool menuDown = leftHand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.menuButton, out bool menu) && menu;
        // Some PC runtimes reserve Menu for their overlay. Holding the left stick also returns to slots.
        menuDown |= leftHand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool stick) && stick;
        menuHeld = menuDown ? menuHeld + Time.unscaledDeltaTime : 0f;
        if ((Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame) || menuHeld >= 1.25f)
        {
            Save();
            playing = false;
            switching = true;
            SceneManager.LoadScene(gameObject.scene.buildIndex);
            return;
        }
        if (rehearsal) return;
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
        if (_instance == null || !_instance.playing || _instance.rehearsal) return;

        _instance._dirty = true;
        _instance._nextRequested = Time.unscaledTime + 1f;
    }

    void Save()
    {
        if (!playing || rehearsal) return;
        _dirty = false;

        var data = new SaveData
        {
            savedAtTicks = DateTime.UtcNow.Ticks,
            coins = GardenManager.Instance != null ? GardenManager.Instance.Coins : 0,
            hasHarvestTotals = true,
            collected = GardenManager.Instance != null ? GardenManager.Instance.Collected : 0,
            sold = GardenManager.Instance != null ? GardenManager.Instance.Sold : 0,
            crystals = GardenManager.Instance != null ? GardenManager.Instance.Crystals : 0,
            shop = ShopBoard.Instance != null ? ShopBoard.Instance.ToSave() : new ShopSave(),
        };

        var packet = CareTool.FertilizerPacket;
        if (packet != null && packet.Uses >= 0)
        {
            data.hasFertilizerAmount = true;
            data.fertilizerAmount = packet.FertilizerAmount;
            data.partialFeedDose = packet.PartialFeedDose;
        }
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

    void Restore(SaveData data, float elapsed)
    {
        data.MigrateHarvestTotals();
        if (GardenManager.Instance != null) GardenManager.Instance.Restore(data.coins, data.crystals, data.collected, data.sold);
        if (ShopBoard.Instance != null) ShopBoard.Instance.Restore(data.shop);
        if (data.hasFertilizerAmount && CareTool.FertilizerPacket != null)
            CareTool.FertilizerPacket.RestoreFertilizer(data.fertilizerAmount, data.partialFeedDose);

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

        Debug.Log("Сохранение загружено (" + PhotoAlbum + "). Прошло " + Mathf.RoundToInt(elapsed) + " с.");
    }

    static List<PlantBed> SortedBeds()
    {
        var beds = new List<PlantBed>(UnityEngine.Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None));
        beds.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        return beds;
    }
}
