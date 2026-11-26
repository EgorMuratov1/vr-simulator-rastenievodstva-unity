using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[DefaultExecutionOrder(-20)]
[RequireComponent(typeof(BoxCollider))]
public class WaterBarrel : MonoBehaviour
{
    public float RefillPerSecond = 2f;

    // Local coordinates of the raised tap on the authored barrel mesh.
    static readonly Vector3 Valve = new Vector3(-0.307f / 0.4f, 0.050f / 0.45f, 0f);
    static readonly Vector3 Outlet = new Vector3(-0.519f / 0.4f, -0.051f / 0.45f, 0f);
    readonly RaycastHit[] hits = new RaycastHit[24];
    readonly Vector3[] path = new Vector3[12];
    Transform handle, lid;
    bool lidOpen;
    WaterJet jet;
    AudioSource tapSound;
    bool open;

    public Transform EnsureHandle()
    {
        var existing = transform.Find("Вентиль");
        if (existing != null) return existing;
        var child = new GameObject("Вентиль").transform;
        child.SetParent(transform, false);
        child.localPosition = Valve;
        child.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("WaterEffects/ValveHandle");
        child.gameObject.AddComponent<MeshRenderer>().sharedMaterial = GetComponent<MeshRenderer>().sharedMaterial;
        return child;
    }

    public Transform EnsureLid()
    {
        var existing = transform.Find("Крышка");
        if (existing != null) return existing;
        var child = new GameObject("Крышка").transform;
        child.SetParent(transform, false);
        child.localPosition = new Vector3(0.5375f, 0.399f / 0.45f, 0f);
        child.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("WaterEffects/BarrelLid");
        child.gameObject.AddComponent<MeshRenderer>().sharedMaterial = GetComponent<MeshRenderer>().sharedMaterial;
        return child;
    }

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        lid = EnsureLid();
        var lidBox = lid.gameObject.AddComponent<BoxCollider>();
        lidBox.center = new Vector3(-0.215f / 0.4f, 0.075f, 0f);
        lidBox.size = new Vector3(1.12f, 0.19f, 1.12f);
        var lidGrab = lid.gameObject.AddComponent<XRSimpleInteractable>();
        lidGrab.selectEntered.AddListener(ToggleLid);
        handle = EnsureHandle();
        var hitBox = handle.gameObject.AddComponent<BoxCollider>();
        hitBox.size = new Vector3(0.23f, 0.18f, 0.26f);
        var valve = handle.gameObject.AddComponent<XRSimpleInteractable>();
        valve.selectEntered.AddListener(Toggle);
        tapSound = GreenhouseAudio.Loop(transform, "Tap", Outlet);
        jet = new WaterJet(transform, 0.013f);
    }

    void ToggleLid(SelectEnterEventArgs args) => lidOpen = !lidOpen;

    void Toggle(SelectEnterEventArgs args) => open = !open;

    void OnDisable()
    {
        GreenhouseAudio.Silence(tapSound);
        open = false;
        jet?.Hide();
    }

    void LateUpdate()
    {
        lid.localRotation = Quaternion.RotateTowards(lid.localRotation,
            Quaternion.Euler(0f, 0f, lidOpen ? -103f : 0f), 180f * Time.deltaTime);
        handle.localRotation = Quaternion.RotateTowards(handle.localRotation,
            Quaternion.Euler(0f, open ? 90f : 0f, 0f), 360f * Time.deltaTime);
        GreenhouseAudio.SetLevel(tapSound, open ? .48f : 0f);
        if (!open) { jet.Hide(); return; }

        Vector3 origin = transform.TransformPoint(Outlet);
        Vector3 end = origin + Vector3.down * 2f;
        WaterStream receiver = null;
        foreach (var can in WaterStream.Active)
        {
            if (!can.IntersectOpening(origin, out Vector3 point) || point.y <= end.y) continue;
            receiver = can;
            end = point;
        }
        if (WaterJet.FirstHit(origin, end, transform, receiver != null ? receiver.Can : null, hits, out var hit))
            end = hit.point;
        else if (receiver != null)
            receiver.Refill(RefillPerSecond * Time.deltaTime);

        for (int i = 0; i < path.Length; i++) path[i] = Vector3.Lerp(origin, end, i / (path.Length - 1f));
        jet.Draw(path, path.Length);
    }
}
