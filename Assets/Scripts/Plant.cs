using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Растение в VR-симуляторе растениеводства.
/// 20 уровней роста. На рубежах 4/8/12/16/20 рост встаёт, пока игрок не выполнит
/// назначенные действия ухода. Растёт только при наличии воды.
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
    [Tooltip("Масштаб модели при полном росте: 0,5 — помидор около 0,6 м")]
    public float MaxSize = 0.5f;

    public CropInfo Crop { get; private set; }
    public PlantStats Stats { get; private set; }
    public int SlotIndex { get; set; }
    public int Level { get; private set; }
    public float Water { get; private set; }
    public Stage CurrentStage { get; private set; } = Stage.Seed;
    public bool NeedsCare => _pending.Count > 0;
    public bool NeedsPruning => _pending.Contains(CareAction.Prune);
    public IReadOnlyList<CareAction> PendingCare => _pending;
    public bool IsRipe => Level >= MaxLevel && !NeedsCare;
    public float Progress => _progress;

    /// <summary>Текущий масштаб модели растения (0..MaxSize).</summary>
    public float VisualScale => _visual != null ? _visual.localScale.y : 0f;

    /// <summary>Высота модели при масштабе 1, в юнитах.</summary>
    public float ModelHeight => _model != null ? _model.Height : 0.5f;

    readonly List<CareAction> _pending = new List<CareAction>();
    int _prunedParts;
    int _pulledPlants;
    bool _pullTargetsBuilt;
    public int PullsRemaining
    {
        get
        {
            int remaining = 0;
            for (int i = 0; i < GardenPullTarget.Count; i++)
                if ((_pulledPlants & (1 << i)) == 0) remaining++;
            return remaining;
        }
    }

    public bool NeedsAction(CareAction action) => _pending.Contains(action);
    public int CutsRemaining => PruningTarget.Remaining(_prunedParts);
    float _progress;
    readonly HashSet<int> _picked = new HashSet<int>();
    public bool HarvestFinished { get; private set; }

    public bool CanPick(int slot) => IsRipe && !HarvestFinished && !_picked.Contains(slot);

    public void RecordPick(int slot)
    {
        if (!CanPick(slot) || !_picked.Add(slot)) return;
        _model?.HideGourdStalk(slot);
        GardenManager.Instance?.RecordHarvest(1);
        if (Yield().Fruits == 0)
        {
            HarvestFinished = true;
            Destroy(gameObject, Crop.Name == "Малина" ? 1.2f : Crop.Name == "Помидор" ? .30f : 0f);
        }
        GameSaver.RequestSave();
    }

    Transform _visual;
    CropModel _model;
    PlantCard _card;

    void Awake()
    {
        var capsule = GetComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.3f, 0f);
        capsule.height = 0.6f;
        capsule.radius = 0.18f;
        capsule.isTrigger = false;
        // Remain visible to the tool, water and pointer raycasts without generating solver contacts.
        capsule.excludeLayers = ~0;
        capsule.layerOverridePriority = 100;

        _visual = new GameObject("Visual").transform;
        _visual.SetParent(transform, false);
    }

    public void Setup(CropInfo crop)
    {
        Crop = crop;
        Stats = PlantStats.Create(crop.Tier);
        Water = StartWater;
        HarvestInput.EnsureExists();
        BuildModel();
        ApplyVisual();
        EnsureCard();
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
        bool skippedOldPruning = crop.Name == "Морковь" && _pending.Remove(CareAction.Prune);
        if (crop.Name == "Малина" && _pending.Remove(CareAction.Prune))
            _pending.Add(Level == 16 ? CareAction.Tie : CareAction.Spray);
        _pullTargetsBuilt = false;
        // Old radishes could be saved halfway through the generic pruning milestone.
        if (crop.Name == "Редис" && _pending.Remove(CareAction.Prune))
            _pending.Add(Level == 8 ? CareAction.Thin : CareAction.Water);
        _pulledPlants = (save.hasCarrotHandCare || crop.Name == "Редис") ? save.pulledPlants & ((1 << GardenPullTarget.Count) - 1) : 0;
        if (crop.Name == "Морковь" && !save.hasCarrotHandCare && (NeedsCare || skippedOldPruning))
        {
            // Only migrate unfinished milestones. Keep care that was already completed.
            if (Level == 8) _pending.Insert(0, CareAction.Thin);
            if (Level == 12 && _pending.Remove(CareAction.Spray)) _pending.Insert(0, CareAction.Weed);
            if (Level == 16 && _pending.Remove(CareAction.Spray))
                _pending.Add(CareAction.Water);
        }
        _prunedParts = NeedsPruning ? save.prunedParts & PruningTarget.AllParts : 0;

        var rolls = new List<StatRoll>();
        foreach (var roll in save.rolls)
        {
            rolls.Add(new StatRoll { Kind = (StatKind)roll.kind, Value = roll.value, Procs = roll.procs });
        }

        var pool = new List<StatKind>();
        foreach (int kind in save.pool) pool.Add((StatKind)kind);

        Stats = new PlantStats();
        Stats.Restore(save.startedWith4, save.maxStats, rolls, pool);
        if (skippedOldPruning)
        {
            // Grant the usual milestone reward if all the remaining care was already done.
            if (!NeedsCare) Stats.RollMilestone(crop.Tier);
            GameSaver.RequestSave();
        }
        if (save.pickedSlots != null)
            foreach (int slot in save.pickedSlots)
                if (slot >= 0 && slot < Stats.FruitCount(crop)) _picked.Add(slot);

        HarvestInput.EnsureExists();
        RefreshStage();
        BuildModel();
        ApplyVisual();
        EnsureCard();
    }

    public PlantSave ToSave()
    {
        var save = new PlantSave
        {
            slot = SlotIndex,
            pickedSlots = new List<int>(_picked),
            crop = Crop.Name,
            level = Level,
            progress = _progress,
            prunedParts = _prunedParts,
            hasCarrotHandCare = Crop.Name == "Морковь",
            pulledPlants = _pulledPlants,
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
    }

    void EnsureCard()
    {
        if (_card == null) _card = PlantCard.Attach(this);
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
        if (action == CareAction.Prune && CutsRemaining != 0) return false;
        if ((action == CareAction.Thin || action == CareAction.Weed) && PullsRemaining != 0) return false;
        if (action == CareAction.Tie) return false;
        return FinishCare(action);
    }

    internal bool SecureCane()
    {
        return !HarvestFinished && Crop.Name == "Малина" && Level == 16 && FinishCare(CareAction.Tie);
    }

    bool FinishCare(CareAction action)
    {
        if (!_pending.Remove(action)) return false;

        if (!NeedsCare)
        {
            Debug.Log(Crop.Name + " ур. " + Level + ": " + Stats.RollMilestone(Crop.Tier));
        }

        GameSaver.RequestSave();
        return true;
    }

    public bool CanPull(CareAction action, int part)
    {
        return !HarvestFinished && (action == CareAction.Thin || action == CareAction.Weed) &&
            _pending.Contains(action) && part >= 0 && part < GardenPullTarget.Count &&
            (_pulledPlants & (1 << part)) == 0;
    }

    public bool RecordPull(CareAction action, int part)
    {
        if (!CanPull(action, part)) return false;
        _pulledPlants |= 1 << part;
        if (PullsRemaining == 0) ApplyCare(action);
        else GameSaver.RequestSave();
        return true;
    }

    public bool RecordCut(int part)
    {
        if (HarvestFinished || !NeedsPruning || part < 0 || part >= PruningTarget.PartCount) return false;
        int bit = 1 << part;
        if ((_prunedParts & bit) != 0) return false;
        _prunedParts |= bit;
        if (CutsRemaining == 0) ApplyCare(CareAction.Prune);
        else GameSaver.RequestSave();
        return true;
    }

    public HarvestYield Yield()
    {
        return new HarvestYield(Mathf.Max(0, Stats.FruitCount(Crop) - _picked.Count), Stats.PricePerFruit(Crop, Level));
    }

    /// <summary>Собрать урожай: плоды падают в корзинку на столе, растение исчезает.</summary>
    public void Harvest()
    {
        if (HarvestFinished) return;
        HarvestFinished = true;
        var result = Yield();
        if (result.Fruits > 0) GreenhouseAudio.Play("Pick", transform.position, .55f);
        var basket = FruitBasket.Find();

        for (int i = 0; i < result.Fruits; i++)
        {
            if (basket != null) basket.Store(Crop, result.PricePerFruit);
            else Fruit.Spawn(Crop, result.PricePerFruit, transform.position
                + new Vector3((i - (result.Fruits - 1) * 0.5f) * 0.08f, 0.8f, 0f));
        }

        GardenManager.Instance?.RecordHarvest(result.Fruits);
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
        _prunedParts = 0;
        _pulledPlants = 0;
        _pullTargetsBuilt = false;
        _pending.Clear();
        _pending.AddRange(CropCatalog.CareForMilestone(index, Crop));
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

    static readonly List<Transform> _pointers = new List<Transform>(2);
    static float _pointersRefresh = -1f;
    static int _aimFrame = -1;
    static Plant _pointed;

    public static List<Transform> Pointers()
    {
        if (Time.unscaledTime < _pointersRefresh && _pointers.Count > 0 && _pointers[0] != null) return _pointers;
        if (_pointers.Count == 0 && Time.unscaledTime < _pointersRefresh) return _pointers;
        _pointersRefresh = Time.unscaledTime + 1f;
        _pointers.Clear();
        var right = HarvestInput.AimOrigin(HarvestInput.FindPointer(InteractorHandedness.Right));
        var left = HarvestInput.AimOrigin(HarvestInput.FindPointer(InteractorHandedness.Left));
        if (right != null) _pointers.Add(right);
        if (left != null) _pointers.Add(left);
        return _pointers;
    }

    // One target per frame, even when several crops and both controller rays are close together.
    public bool PointedAt()
    {
        if (_aimFrame == Time.frameCount) return _pointed == this;
        _aimFrame = Time.frameCount;
        _pointed = null;
        var eye = Camera.main;
        if (eye == null) return false;
        if (eye.stereoEnabled || UnityEngine.XR.XRSettings.isDeviceActive)
        {
            var pointers = Pointers();
            foreach (var pointer in pointers)
            {
                if (pointer == null) continue;
                _pointed = PlantOn(new Ray(pointer.position, pointer.forward));
                if (_pointed != null) break;
            }
            if (pointers.Count == 0) _pointed = PlantOn(new Ray(eye.transform.position, eye.transform.forward));
        }
        else
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Ray ray = mouse != null ? eye.ScreenPointToRay(mouse.position.ReadValue()) :
                eye.ViewportPointToRay(new Vector3(.5f, .5f));
            _pointed = PlantOn(ray);
        }
        return _pointed == this;
    }

    static Plant PlantOn(Ray ray)
    {
        return Physics.Raycast(ray, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)
            ? hit.collider.GetComponentInParent<Plant>() : null;
    }

    // ---------- внешний вид ----------

    void BuildModel()
    {
        if (Crop == null || _visual == null || _model != null) return;
        if (Crop.Name == "Помидор") MaxSize = 0.6f;
        if (Crop.GourdAsset != null)
        {
            var bed = GetComponentInParent<PlantBed>();
            if (bed != null)
            {
                var slot = bed.transform.InverseTransformPoint(transform.position);
                slot.x = Mathf.Clamp(slot.x, -.32f, .32f);
                _visual.position = bed.transform.TransformPoint(slot);
            }
            var capsule = GetComponent<CapsuleCollider>();
            capsule.center = _visual.localPosition + Vector3.up * .15f;
            capsule.height = .30f;
            capsule.radius = .15f;
        }
        _model = CropModel.Build(_visual, Crop);
    }

    void ApplyVisual()
    {
        if (_visual == null) return;

        float growth = Level / (float)MaxLevel;
        // These staged assets are authored at their final physical size for each level.
        float scale = Crop.Name == "Редис" || Crop.Name == "Малина" || Crop.GourdAsset != null ? 1f : Mathf.Lerp(0.3f, MaxSize, growth);
        _visual.localScale = new Vector3(scale, scale, scale);

        if (_model != null)
        {
            float health = Mathf.Clamp01(Water * 2f) * 0.5f + growth * 0.5f;
            if (HarvestFinished || _model.HandHarvestReady) return;
            bool usesYieldModel = Crop.Name == "Помидор" || Crop.Name == "Малина" || Crop.PulledByTops || Crop.GourdAsset != null;
            _model.Apply(CurrentStage, health, usesYieldModel ? Stats.FruitCount(Crop) : int.MaxValue);
            if (Crop.Name == "Малина") _model.PrepareCaneTie(this);
            _model.UpdatePruning(this, NeedsPruning, _prunedParts);
            if (!_pullTargetsBuilt && Crop.PulledByTops)
            {
                _pullTargetsBuilt = true;
                var action = NeedsAction(CareAction.Thin) ? CareAction.Thin : CareAction.Weed;
                for (int i = 0; i < GardenPullTarget.Count; i++)
                    if (CanPull(action, i))
                        GardenPullTarget.Create(this, action, i, _model.RootCarePosition(action, i));
            }
            if (IsRipe) _model.PrepareHandHarvest(this, Stats.FruitCount(Crop));
        }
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
