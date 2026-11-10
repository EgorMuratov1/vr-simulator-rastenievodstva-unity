using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Растение в VR-симуляторе растениеводства.
/// Растёт только при поливе, проходит стадии: семя -> росток -> рост -> спелость.
/// Спелое растение можно сорвать рукой (XR-контроллером).
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
public class Plant : MonoBehaviour
{
    public enum Stage { Seed, Sprout, Growing, Ripe }

    [Header("Параметры роста")]
    [Tooltip("Сколько секунд растение растёт при постоянном поливе")]
    public float GrowthTime = 25f;
    public float MaxWater = 1f;
    public float WaterDrainPerSecond = 0.04f;
    public float MaxSize = 1.0f;

    [Header("Цвет")]
    public Color DryColor = new Color(0.45f, 0.32f, 0.12f);
    public Color RipeColor = new Color(0.28f, 0.80f, 0.22f);

    public Stage CurrentStage { get; private set; } = Stage.Seed;
    public float Water { get; private set; }
    public float Growth { get; private set; }
    public bool IsRipe => CurrentStage == Stage.Ripe;

    Transform _visual;
    Material _leafMaterial;
    Renderer[] _leafRenderers;
    XRGrabInteractable _grab;

    void Awake()
    {
        var capsule = GetComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 0.5f, 0f);
        capsule.height = 1f;
        capsule.radius = 0.22f;
        capsule.isTrigger = false;

        BuildVisual();
        ApplyVisual();
    }

    void Update()
    {
        if (Water <= 0f) return;

        Water = Mathf.Max(0f, Water - WaterDrainPerSecond * Time.deltaTime);
        Growth = Mathf.Clamp01(Growth + Time.deltaTime / Mathf.Max(1f, GrowthTime));
        RefreshStage();
        ApplyVisual();
    }

    /// <summary>Полить растение (0..1 за вызов).</summary>
    public void Water_(float amount)
    {
        Water = Mathf.Min(MaxWater, Water + amount);
        if (CurrentStage == Stage.Seed && Water > 0.05f)
        {
            CurrentStage = Stage.Sprout;
            Growth = Mathf.Max(Growth, 0.06f);
            ApplyVisual();
        }
    }

    void RefreshStage()
    {
        var stage = Growth < 0.05f ? Stage.Seed
                  : Growth < 0.35f ? Stage.Sprout
                  : Growth < 0.95f ? Stage.Growing
                  : Stage.Ripe;

        if (stage == CurrentStage) return;
        CurrentStage = stage;

        if (stage == Stage.Ripe) EnableHarvest();
    }

    void EnableHarvest()
    {
        if (_grab != null) return;

        var rb = GetComponent<Rigidbody>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.mass = 0.2f;
        }

        _grab = gameObject.AddComponent<XRGrabInteractable>();
        _grab.interactionManager = FindFirstObjectByType<XRInteractionManager>();
        _grab.selectEntered.AddListener(OnHarvested);
    }

    void OnHarvested(SelectEnterEventArgs args)
    {
        if (GardenManager.Instance != null) GardenManager.Instance.AddHarvest();
        Destroy(gameObject);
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

        var leaves = new List<Renderer>();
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
            var r = leaf.GetComponent<Renderer>();
            r.sharedMaterial = _leafMaterial;
            leaves.Add(r);
        }
        _leafRenderers = leaves.ToArray();
    }

    void ApplyVisual()
    {
        if (_visual == null) return;

        float scale = Mathf.Lerp(0.25f, MaxSize, Growth);
        _visual.localScale = new Vector3(scale, scale, scale);

        if (_leafMaterial != null)
        {
            float health = Mathf.Clamp01(Water * 2f) * 0.5f + Growth * 0.5f;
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

    /// <summary>Создать новое растение в указанной точке.</summary>
    public static Plant Create(Vector3 position, Transform parent)
    {
        var go = new GameObject("Растение");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.AddComponent<CapsuleCollider>();
        return go.AddComponent<Plant>();
    }
}
