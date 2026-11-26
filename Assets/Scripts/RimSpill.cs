using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Each packet owns the water removed from the can until it hits a surface.
public sealed class RimSpill
{
    struct Packet
    {
        public Vector3 position, velocity;
        public float age, width, amount, clearTime;
    }

    readonly List<Packet> drops = new List<Packet>(160);
    readonly List<Vector3> vertices = new List<Vector3>(960);
    readonly List<int> indices = new List<int>(3840);
    readonly RaycastHit[] hits = new RaycastHit[16];
    readonly Mesh mesh;
    readonly MeshRenderer renderer;
    readonly Transform can;
    Vector3 lastLip;
    bool pouring;
    static readonly int[] Faces = { 0,2,3, 0,3,4, 0,4,5, 0,5,2, 1,3,2, 1,4,3, 1,5,4, 1,2,5 };

    public RimSpill(Transform can, string label = "Перелив через край")
    {
        this.can = can;
        var go = new GameObject(label);
        go.transform.SetParent(can, false);
        mesh = new Mesh { name = "Падающая вода" };
        mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("WaterEffects/Stream");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
    }

    public void Step(float dt, Vector3 lip, Vector3 velocity, float amount, float strength)
    {
        if (dt <= 0f) return;
        Begin(dt);
        Emit(dt, pouring ? lastLip : lip, lip, velocity, amount, strength, 1f);
        pouring = amount > 0f;
        lastLip = lip;
        Draw();
    }

    public void Begin(float dt)
    {
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            Packet drop = drops[i];
            if (Advance(ref drop, dt)) drops[i] = drop;
            else drops.RemoveAt(i);
        }
    }

    public void Emit(float dt, Vector3 previous, Vector3 lip, Vector3 velocity, float amount, float strength, float widthScale)
    {
        if (amount > 0f)
        {
            int count = Mathf.Clamp(Mathf.CeilToInt(dt * Mathf.Lerp(42f, 115f, strength)), 1, 32);
            for (int i = 0; i < count; i++)
            {
                float u = (i + 0.5f) / count;
                var drop = new Packet {
                    position = Vector3.Lerp(previous, lip, u),
                    velocity = velocity, amount = amount / count,
                    width = widthScale * Mathf.Lerp(0.0025f, 0.008f, strength)
                };
                if (Advance(ref drop, dt * (1f - u))) drops.Add(drop);
            }
        }
    }

    bool Advance(ref Packet p, float dt)
    {
        Vector3 next = p.position + p.velocity * dt + Physics.gravity * (0.5f * dt * dt);
        // Skip repeated casts on short, unobstructed stretches of the same flight.
        if (p.clearTime < dt)
        {
            float horizon = Mathf.Max(dt, 0.045f);
            Vector3 ahead = p.position + p.velocity * horizon + Physics.gravity * (0.5f * horizon * horizon);
            p.clearTime = WaterJet.FirstHit(p.position, ahead, can, null, hits, out _) ? 0f : horizon;
        }
        if (p.clearTime < dt && WaterJet.FirstHit(p.position, next, can, null, hits, out var hit))
        {
            var bed = hit.collider.GetComponentInParent<PlantBed>();
            if (bed != null) bed.WaterAt(hit, p.amount);
            return false;
        }
        p.clearTime -= dt;
        p.position = next;
        p.velocity += Physics.gravity * dt;
        p.age += dt;
        return p.age < 1.2f;
    }

    public void Draw()
    {
        renderer.enabled = drops.Count > 0;
        if (!renderer.enabled) return;
        vertices.Clear();
        indices.Clear();
        Matrix4x4 local = can.worldToLocalMatrix;
        foreach (var p in drops)
        {
            Vector3 axis = p.velocity.normalized;
            Vector3 right = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(axis, right);
            Vector3 length = axis * (p.width + Mathf.Min(.022f, p.velocity.magnitude * .005f));
            int first = vertices.Count;
            vertices.Add(local.MultiplyPoint3x4(p.position + length));
            vertices.Add(local.MultiplyPoint3x4(p.position - length));
            vertices.Add(local.MultiplyPoint3x4(p.position + right * p.width));
            vertices.Add(local.MultiplyPoint3x4(p.position + up * p.width));
            vertices.Add(local.MultiplyPoint3x4(p.position - right * p.width));
            vertices.Add(local.MultiplyPoint3x4(p.position - up * p.width));
            foreach (int index in Faces) indices.Add(first + index);
        }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
    }

    public void Clear() { drops.Clear(); pouring = false; renderer.enabled = false; }
    public void Dispose() => Object.Destroy(mesh);
}
