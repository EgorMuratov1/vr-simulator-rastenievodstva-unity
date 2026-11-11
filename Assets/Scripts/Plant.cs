using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Растение в VR-симуляторе растениеводства.
/// 20 уровней роста. На рубежах 4/8/12/16/20 рост встаёт, пока игрок не выполнит
/// два действия ухода из цикла культуры. Растёт только при наличии воды.
/// Собирается в любой момент: направьте луч контроллера и нажмите A/X (см. HarvestInput).
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
public class Plant : MonoBehaviour
{
    public enum Stage { Seed, Sprout, Bush, Bloom, Unripe, Ripe }

    public const int MaxLevel = 20;
    const int MilestoneStep = 4;

    [Header("Параметры")]
    public float MaxWater = 1f;
    public float StartWater = 0.3f;
    public float WaterDrainPerSecond = 0.004f;
    public float MaxSize = 1.0f;

    [Header("Цвет")]
    public Color DryColor = new Color(0.45f, 0.32f, 0.12f);
    public Color RipeColor = new Color(0.28f, 0.80f, 0.22f);

    public CropInfo Crop { get; private set; }
    public PlantStats Stats { get; private set; }
    public int SlotIndex { get; set; }
    public int Level { get; private set; }
    public float Water { get; private set; }
    public Stage CurrentStage { get; private set; } = Stage.Seed;
    public bool NeedsCare => _pending.Count > 0;
    public IReadOnlyList<CareAction> PendingCare => _pending;
    public bool IsRipe => Level >= MaxLevel && !NeedsCare;

    readonly List<CareAction> _pending = new List<CareAction>();
    float _progress;

    Transform _visual;
    Material _leafMaterial;
    TextMesh _label;

    void Awake()
    {
        var capsule = GetComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.5f, 0f);
        capsule.height = 1f;
        capsule.radius = 0.22f;
        capsule.isTrigger = false;

        BuildVisual();
        BuildLabel();
        ApplyVisual();
    }

    public void Setup(CropInfo crop)
    {
        Crop = crop;
        Stats = PlantStats.Create(crop.Tier);
        Water = StartWater;
        HarvestInput.EnsureExists();
        ApplyVisual();
        UpdateLabel();
    }

    /// <summary>Восстановить состояние из сохранения (вместо Setup).</summary>
    public void Restore(CropInfo crop, PlantSave save)
    {
        Crop = crop;
        Level = save.level;
        _progress = save.progress;
        Water = save.water;

        _pending.Clear();
        foreach (int action in save.pendingCare) _pending.Add((CareAction)action);

        var rolls = new List<StatRoll>();
        foreach (var roll in save.rolls)
        {
            rolls.Add(new StatRoll { Kind = (StatKind)roll.kind, Value = roll.value, Procs = roll.procs });
        }

        var pool = new List<StatKind>();
        foreach (int kind in save.pool) pool.Add((StatKind)kind);

        Stats = new PlantStats();
        Stats.Restore(save.startedWith4, save.maxStats, rolls, pool);

        HarvestInput.EnsureExists();
        RefreshStage();
        ApplyVisual();
        UpdateLabel();
    }

    public PlantSave ToSave()
    {
        var save = new PlantSave
        {
            slot = SlotIndex,
            crop = Crop.Name,
            level = Level,
            progress = _progress,
            water = Water,
            startedWith4 = Stats.StartedWith4,
            maxStats = Stats.MaxStats,
        };

        foreach (var action in _pending) save.pendingCare.Add((int)action);
        foreach (var roll in Stats.Rolls)
        {
            save.rolls.Add(new RollSave { kind = (int)roll.Kind, value = roll.Value, procs = roll.Procs });
        }
        foreach (var kind in Stats.Pool) save.pool.Add((int)kind);

        return save;
    }

    void Update()
    {
        if (Crop == null) return;

        Advance(Time.deltaTime);
        RefreshStage();
        ApplyVisual();
        UpdateLabel();
    }

    /// <summary>
    /// Прошло seconds секунд: вода уходит, растение растёт, пока есть вода и нет рубежа без ухода.
    /// Используется и в обычной игре (каждый кадр), и для догона при загрузке сохранения.
    /// </summary>
    public void Advance(float seconds)
    {
        if (Crop == null) return;

        while (seconds > 0f)
        {
            if (Water <= 0f || NeedsCare || Level >= MaxLevel)
            {
                DrainWater(seconds);
                break;
            }

            float timeToEmpty = Water / WaterDrainPerSecond;
            float timeToLevel = (1f - _progress) * Crop.SecondsPerLevel;
            float step = Mathf.Min(seconds, Mathf.Min(timeToEmpty, timeToLevel));

            DrainWater(step);
            _progress += step / Crop.SecondsPerLevel;
            seconds -= step;

            if (_progress >= 0.9999f)
            {
                _progress = 0f;
                Level++;
                if (Level % MilestoneStep == 0) StartMilestone();
            }
        }
    }

    /// <summary>Добавить воду растению (0..MaxWater).</summary>
    public void AddWater(float amount)
    {
        Water = Mathf.Min(MaxWater, Water + amount);
    }

    /// <summary>Выполнить действие ухода. Возвращает false, если оно сейчас не нужно.</summary>
    public bool ApplyCare(CareAction action)
    {
        if (!_pending.Remove(action)) return false;

        if (!NeedsCare)
        {
            Debug.Log(Crop.Name + " ур. " + Level + ": " + Stats.RollMilestone(Crop.Tier));
        }

        GameSaver.RequestSave();
        return true;
    }

    public HarvestYield Yield()
    {
        return new HarvestYield(Stats.FruitCount(Crop), Stats.PricePerFruit(Crop, Level));
    }

    /// <summary>Собрать урожай: монеты и плоды уходят в GardenManager, растение исчезает.</summary>
    public void Harvest()
    {
        var result = Yield();
        if (GardenManager.Instance != null) GardenManager.Instance.Sell(result.Total, result.Fruits);
        GameSaver.RequestSave();
        Destroy(gameObject);
    }

    void DrainWater(float seconds)
    {
        Water = Mathf.Max(0f, Water - WaterDrainPerSecond * seconds);
    }

    void StartMilestone()
    {
        _progress = 0f;
        int index = Level / MilestoneStep - 1;
        _pending.Clear();
        _pending.AddRange(CropCatalog.CareForMilestone(index));
    }

    void RefreshStage()
    {
        CurrentStage = Level < 4 ? Stage.Seed
                     : Level < 8 ? Stage.Sprout
                     : Level < 12 ? Stage.Bush
                     : Level < 16 ? Stage.Bloom
                     : Level < MaxLevel ? Stage.Unripe
                     : Stage.Ripe;
    }

    // ---------- указатели (контроллеры) ----------

    static readonly List<Transform> _pointers = new List<Transform>();
    static float _pointersRefresh;

    /// <summary>Трансформы интеракторов, от которых пускаются лучи.</summary>
    public static List<Transform> Pointers()
    {
        if (Time.unscaledTime >= _pointersRefresh)
        {
            _pointersRefresh = Time.unscaledTime + 2f;
            _pointers.Clear();
            foreach (var interactor in Object.FindObjectsByType<XRBaseInteractor>(FindObjectsSortMode.None))
            {
                _pointers.Add(interactor.transform);
            }
        }
        return _pointers;
    }

    bool PointedAt()
    {
        foreach (var pointer in Pointers())
        {
            if (pointer == null) continue;

            if (Physics.Raycast(pointer.position, pointer.forward, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
                && hit.collider.GetComponentInParent<Plant>() == this)
            {
                return true;
            }
        }
        return false;
    }

    // ---------- подпись ----------

    void BuildLabel()
    {
        var go = new GameObject("Подпись");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.05f, 0f);

        _label = go.AddComponent<TextMesh>();
        _label.characterSize = 0.02f;
        _label.fontSize = 64;
        _label.anchor = TextAnchor.MiddleCenter;
        _label.alignment = TextAlignment.Center;
        _label.color = Color.white;
    }

    void UpdateLabel()
    {
        if (_label == null || Crop == null) return;

        var cam = Camera.main;
        if (cam == null) return;

        bool near = Vector3.Distance(cam.transform.position, transform.position) < 1.5f || PointedAt();
        if (_label.gameObject.activeSelf != near) _label.gameObject.SetActive(near);
        if (!near) return;

        _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - cam.transform.position);

        var result = Yield();
        string header = Crop.Name + " · ур. " + Level + "/" + MaxLevel
            + "\n" + StatusLine()
            + "\nПлодов: " + result.Fruits + " · " + result.PricePerFruit + " мон."
            + "\nA / X — собрать";
        string stats = Stats.Describe();
        _label.text = stats.Length > 0 ? header + "\n" + stats : header;
    }

    string StatusLine()
    {
        if (IsRipe) return "Готово к сбору";
        if (NeedsCare) return "Сделать: " + CareList();
        if (Water <= 0f) return "Нет воды";

        float seconds = (1f - _progress) * Crop.SecondsPerLevel;
        return "До ур. " + (Level + 1) + ": " + Mathf.CeilToInt(seconds) + " с";
    }

    string CareList()
    {
        var names = new List<string>();
        foreach (var action in _pending) names.Add(CropCatalog.CareName(action));
        return string.Join(" + ", names);
    }

    // ---------- внешний вид ----------

    void BuildVisual()
    {
        _visual = new GameObject("Visual").transform;
        _visual.SetParent(transform, false);

        _leafMaterial = CreateMaterial(RipeColor);

        var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stem.name = "Stem";
        RemoveCollider(stem);
        stem.transform.SetParent(_visual, false);
        stem.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        stem.transform.localScale = new Vector3(0.05f, 0.5f, 0.05f);
        stem.GetComponent<Renderer>().sharedMaterial = CreateMaterial(new Color(0.34f, 0.52f, 0.14f));

        for (int i = 0; i < 4; i++)
        {
            var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            leaf.name = "Leaf" + i;
            RemoveCollider(leaf);
            leaf.transform.SetParent(_visual, false);
            float angle = i * 90f * Mathf.Deg2Rad;
            leaf.transform.localPosition = new Vector3(
                Mathf.Cos(angle) * 0.17f,
                0.55f + i * 0.09f,
                Mathf.Sin(angle) * 0.17f);
            leaf.transform.localScale = new Vector3(0.28f, 0.16f, 0.28f);
            leaf.GetComponent<Renderer>().sharedMaterial = _leafMaterial;
        }
    }

    void ApplyVisual()
    {
        if (_visual == null) return;

        float growth = Level / (float)MaxLevel;
        float scale = Mathf.Lerp(0.25f, MaxSize, growth);
        _visual.localScale = new Vector3(scale, scale, scale);

        if (_leafMaterial != null)
        {
            float health = Mathf.Clamp01(Water * 2f) * 0.5f + growth * 0.5f;
            SetColor(_leafMaterial, Color.Lerp(DryColor, RipeColor, Mathf.Clamp01(health)));
        }
    }

    static void RemoveCollider(GameObject go)
    {
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
    }

    static Material CreateMaterial(Color color)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader);
        SetColor(mat, color);
        return mat;
    }

    static void SetColor(Material mat, Color color)
    {
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
    }

    /// <summary>Создать новое растение в указанной точке. Затем вызвать Setup или Restore.</summary>
    public static Plant Create(Vector3 position, Transform parent)
    {
        var go = new GameObject("Растение");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.AddComponent<CapsuleCollider>();
        return go.AddComponent<Plant>();
    }
}
