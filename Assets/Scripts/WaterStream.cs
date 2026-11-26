using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class WaterStream : MonoBehaviour
{
    public float Capacity = 10f;
    public float PourPerSecond = 0.35f;
    public float Water { get; private set; }
    public Transform Can { get; private set; }
    internal static readonly List<WaterStream> Active = new List<WaterStream>();

    readonly TextMesh[] labels = new TextMesh[2];
    const int HoleCount = 9;
    static readonly Vector3 SprayAxis = new Vector3(0.66f, 0.751265f, 0f).normalized;
    static readonly Vector3 FaceCenter = new Vector3(0.087f, -0.090f, 0f) + SprayAxis * 0.239f;
    RimSpill spray;
    AudioSource pourSound;
    readonly Vector3[] previousHole = new Vector3[HoleCount];
    readonly bool[] emitting = new bool[HoleCount];
    readonly Vector3[] holes = new Vector3[HoleCount];
    readonly Vector3[] sprayDirections = new Vector3[HoleCount];
    CanWaterSurface surface;
    RimSpill overflow;
    XRGrabInteractable grab;
    readonly float[] outletSpeeds = new float[HoleCount];
    bool spilling;
    float incoming;
    int displayed = -1;
    Camera viewer;
    readonly Renderer[] labelRenderers = new Renderer[2];

    void Awake()
    {
        Can = transform.parent;
        pourSound = GreenhouseAudio.Loop(Can, "Pour", FaceCenter);
        grab = Can.GetComponent<XRGrabInteractable>();
        Water = Capacity;
        var oldMarker = GetComponent<Collider>();
        if (oldMarker != null) oldMarker.enabled = false;
        overflow = new RimSpill(Can);
        spray = new RimSpill(Can, "Струйки из рассекателя");
        surface = new CanWaterSurface(Can);
        surface.Refresh(Capacity > 0f ? 1f : 0f);
        Vector3 inPlane = new Vector3(SprayAxis.y, -SprayAxis.x, 0f);
        for (int i = 0; i < HoleCount; i++)
        {
            float angle = (i - 1) * Mathf.PI / 4f + Mathf.PI / 8f;
            Vector3 radial = i == 0 ? Vector3.zero :
                inPlane * Mathf.Cos(angle) - Vector3.forward * Mathf.Sin(angle);
            holes[i] = FaceCenter + 0.041f * radial;
            sprayDirections[i] = (SprayAxis + 0.12f * radial).normalized;
        }
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (int i = 0; i < labels.Length; i++)
        {
            float side = i == 0 ? 1f : -1f;
            var go = new GameObject("Заполнение лейки");
            go.transform.SetParent(Can, false);
            go.transform.localPosition = new Vector3(0f, -0.045f, side * 0.123f);
            go.transform.localRotation = Quaternion.Euler(0f, i == 0 ? 180f : 0f, 0f);
            var label = go.AddComponent<TextMesh>();
            label.font = font;
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 64;
            label.characterSize = 0.0038f;
            label.color = Color.white;
            labels[i] = label;
            labelRenderers[i] = label.GetComponent<MeshRenderer>();
        }
        UpdatePercent();
    }

    void OnDestroy() { surface?.Dispose(); overflow?.Dispose(); spray?.Dispose(); }

    void OnEnable() => Active.Add(this);
    void OnDisable()
    {
        GreenhouseAudio.Silence(pourSound);
        Active.Remove(this);
        spilling = false;
        incoming = 0f;
        overflow?.Clear();
        spray?.Clear();
        System.Array.Clear(emitting, 0, emitting.Length);
    }

    internal bool IntersectOpening(Vector3 origin, out Vector3 point)
    {
        point = default;
        Vector3 up = Can.up;
        if (up.y < 0.5f) return false;
        Vector3 opening = Can.TransformPoint(Vector3.up * CanWaterSurface.OpeningHeight);
        float drop = Vector3.Dot(origin - opening, up) / up.y;
        if (drop <= 0f || drop > 2f) return false;
        point = origin + Vector3.down * drop;
        Vector3 local = Can.InverseTransformPoint(point);
        return local.x * local.x + local.z * local.z <= 0.065f * 0.065f;
    }

    internal void EmptyForRehearsal()
    {
        Water = 0f;
        incoming = 0f;
        UpdatePercent();
    }

    public void Refill(float amount)
    {
        incoming += Mathf.Max(0f, amount);
    }

    void UpdatePercent()
    {
        float fill = Capacity > 0f ? Mathf.Clamp01(Water / Capacity) : 0f;
        surface.Refresh(fill);
        int value = Water <= 0f ? 0 : Water >= Capacity ? 100 : Mathf.Clamp(Mathf.RoundToInt(100f * fill), 1, 99);
        if (value == displayed) return;
        displayed = value;
        string text = value + "%";
        foreach (var label in labels) label.text = text;
    }

    void LateUpdate()
    {
        if (viewer == null) viewer = Camera.main;
        if (viewer != null)
        {
            bool front = Vector3.Dot(viewer.transform.position - Can.position, Can.forward) >= 0f;
            labelRenderers[0].enabled = front;
            labelRenderers[1].enabled = !front;
        }

        // Resolve inflow and both outlets together so even a full can conserves incoming water.
        float dt = Time.deltaTime;
        float available = Water + incoming;
        incoming = 0f;
        float fill = Capacity > 0f ? Mathf.Clamp01(available / Capacity) : 0f;
        float speedSum = 0f;
        if (grab != null && grab.isSelected && available > 0f)
        {
            surface.Refresh(fill);
            float intakeDepth = surface.DepthAt(new Vector3(0.087f, -0.090f, 0f));
            float intakeWet = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.035f, 0.035f, intakeDepth));
            for (int i = 0; i < HoleCount; i++)
            {
                // Hydrostatic head at this opening, allowing a small wetting threshold at the rim.
                float head = Mathf.Max(0f, surface.DepthAt(holes[i]) - 0.001f);
                outletSpeeds[i] = intakeWet * Mathf.Sqrt(2f * Physics.gravity.magnitude * head);
                speedSum += outletSpeeds[i];
            }
        }
        float afterPour = Mathf.Max(0f, available - PourPerSecond * (speedSum / HoleCount) * dt);
        float amount = available - afterPour;
        available = afterPour;

        float overCapacity = Mathf.Max(0f, available - Capacity);
        Water = Mathf.Min(Capacity, available);
        float retained = Capacity * surface.RetainedFraction(out var lip, out var outward);
        float excess = Mathf.Max(0f, Water - retained);
        float fraction = excess / Mathf.Max(Capacity, 0.001f);
        if (!spilling) spilling = fraction > 0.0008f || (retained == 0f && excess > 0f);
        float spilled = overCapacity;
        if (spilling)
        {
            float after = retained + excess * Mathf.Exp(-4f * dt);
            if (fraction < 0.0002f) { after = retained; spilling = false; }
            after = Mathf.Min(Water, after);
            spilled += Water - after;
            Water = after;
        }
        float strength = Mathf.Clamp01(Mathf.Max(Mathf.Sqrt(fraction) * 2.5f,
            overCapacity / Mathf.Max(0.00001f, dt * Capacity * 0.25f)));
        float flow = (amount + spilled) / Mathf.Max(.00001f, dt);
        GreenhouseAudio.SetLevel(pourSound, .55f * Mathf.Sqrt(Mathf.Clamp01(flow)));
        overflow.Step(dt, lip, outward * (0.22f + strength * 0.40f) + Can.up * 0.12f,
            spilled, strength);
        UpdatePercent();

        spray.Begin(dt);
        for (int i = 0; i < HoleCount; i++)
        {
            float speed = outletSpeeds[i];
            if (amount <= 0f || speed <= 0f) { emitting[i] = false; continue; }
            Vector3 start = Can.TransformPoint(holes[i]);
            Vector3 velocity = Can.TransformDirection(sprayDirections[i]) * speed;
            spray.Emit(dt, emitting[i] ? previousHole[i] : start, start, velocity,
                amount * speed / speedSum, Mathf.Clamp01(speed), 0.48f);
            emitting[i] = true;
            previousHole[i] = start;
        }
        spray.Draw();
    }
}
