using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Heights are above the tracking floor. The player's camera, hands and locomotion stay tracked.
internal sealed class GardenWorkHeight
{
    const string ModeKey = "Garden.Comfort.Seated";
    const float TableHeight = .95f;
    internal const float Min = .45f, Max = 1.25f;
    readonly Scene scene;
    readonly Dictionary<Transform, float> destinations = new Dictionary<Transform, float>();
    readonly Dictionary<Transform, Transform> bedSupports = new Dictionary<Transform, Transform>();
    readonly Dictionary<Rigidbody, float> bodies = new Dictionary<Rigidbody, float>();
    float appliedHeight = TableHeight;

    internal bool Applied { get; private set; }
    internal bool Seated { get; private set; }
    internal float Height { get; private set; }
    string HeightKey => Seated ? "Garden.Comfort.SeatedHeight" : "Garden.Comfort.StandingHeight";
    float DefaultHeight => Seated ? .70f : .90f;

    internal GardenWorkHeight(Scene scene)
    {
        this.scene = scene;
        ReadProfile(PlayerPrefs.GetInt(ModeKey, 0) == 1);
    }

    void ReadProfile(bool seated)
    {
        Seated = seated;
        Height = Mathf.Clamp(PlayerPrefs.GetFloat(HeightKey, DefaultHeight), Min, Max);
    }

    internal void Select(bool seated)
    {
        ReadProfile(seated);
        Apply();
        PlayerPrefs.SetInt(ModeKey, seated ? 1 : 0);
        PlayerPrefs.Save();
    }

    internal void SetHeight(float value)
    {
        Height = Mathf.Clamp(value, Min, Max);
        Apply();
        PlayerPrefs.SetFloat(HeightKey, Height);
        PlayerPrefs.Save();
    }

    internal static bool TryMeasure(Camera eye, XRNode hand, out float metres)
    {
        metres = 0f;
        var rig = eye != null ? eye.GetComponentInParent<XROrigin>() : null;
        var device = InputDevices.GetDeviceAtXRNode(hand);
        if (rig == null || rig.CameraFloorOffsetObject == null || !device.isValid ||
            !device.TryGetFeatureValue(CommonUsages.trackingState, out var tracking) ||
            (tracking & InputTrackingState.Position) == 0 ||
            !device.TryGetFeatureValue(CommonUsages.devicePosition, out var grip)) return false;
        Vector3 worldGrip = rig.CameraFloorOffsetObject.transform.TransformPoint(grip);
        metres = rig.Origin.transform.InverseTransformPoint(worldGrip).y;
        return metres >= Min && metres <= Max;
    }

    internal void Apply()
    {
        destinations.Clear();
        foreach (var bed in Object.FindObjectsByType<PlantBed>(FindObjectsInactive.Exclude))
        {
            if (bed.gameObject.scene != scene || bed.Slots.Count == 0 || bed.Slots[0] == null) continue;
            Transform root = bed.transform;
            float delta = Height - bed.Slots[0].position.y;
            destinations[root] = delta;
            if (!bedSupports.ContainsKey(root))
                bedSupports.Add(root, CreateBase(bed));
        }
        float shift = Height - appliedHeight;
        foreach (var root in scene.GetRootGameObjects())
        {
            switch (root.name)
            {
                case "Стол с инвентарём":
                case "Подставка для ручной корзинки":
                case "Бочка с водой":
                case "Магазин":
                    destinations[root.transform] = shift;
                    break;
            }
        }
        if (destinations.Count == 0) return;

        // A dropped tool, a basket on its stand or a fruit on the scales can be outside
        // the station hierarchy. Capture their positions before moving any colliders.
        Physics.SyncTransforms();
        bodies.Clear();
        foreach (var body in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Exclude))
        {
            if (body.gameObject.scene != scene) continue;
            if (body.TryGetComponent<XRGrabInteractable>(out var grab) && grab.isSelected) continue;
            if (TryStation(body.transform, out float lift) ||
                (grab != null && TrySupportBelow(body, out lift)))
                bodies[body] = body.position.y + lift;
        }
        foreach (var station in destinations)
            station.Key.position += Vector3.up * station.Value;
        foreach (var entry in bodies)
        {
            Vector3 position = entry.Key.transform.position;
            position.y = entry.Value;
            entry.Key.position = position;
        }
        foreach (var entry in bedSupports)
        {
            var support = entry.Value;
            float lift = Mathf.Max(0f, entry.Key.position.y);
            support.gameObject.SetActive(lift > .005f);
            var scale = support.localScale;
            scale.y = Mathf.Max(.005f, lift);
            support.localScale = scale;
            var pos = support.localPosition;
            pos.y = -lift * .5f;
            support.localPosition = pos;
        }
        Physics.SyncTransforms();
        appliedHeight = Height;
        Applied = true;
    }

    bool TryStation(Transform part, out float delta)
    {
        for (; part != null; part = part.parent)
            if (destinations.TryGetValue(part, out delta)) return true;
        delta = 0f;
        return false;
    }

    bool TrySupportBelow(Rigidbody body, out float delta)
    {
        delta = 0f;
        float nearest = float.PositiveInfinity;
        bool supported = false;
        foreach (var hit in Physics.RaycastAll(body.worldCenterOfMass + Vector3.up * .02f,
                     Vector3.down, .45f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.rigidbody == body || hit.distance >= nearest) continue;
            nearest = hit.distance;
            supported = TryStation(hit.collider.transform, out delta);
        }
        return supported;
    }

    static Transform CreateBase(PlantBed bed)
    {
        var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pedestal.name = "Основание регулируемой грядки";
        pedestal.transform.SetParent(bed.transform, false);
        var box = bed.GetComponent<BoxCollider>();
        pedestal.transform.localPosition = new Vector3(box.center.x, 0f, box.center.z);
        pedestal.transform.localScale = new Vector3(box.size.x * .82f, .01f, box.size.z * .82f);
        var boards = bed.transform.Find("Тумба") ?? bed.transform.Find("Борт");
        if (boards != null && boards.TryGetComponent<Renderer>(out var finish))
            pedestal.GetComponent<Renderer>().sharedMaterial = finish.sharedMaterial;
        pedestal.SetActive(false);
        return pedestal.transform;
    }
}
