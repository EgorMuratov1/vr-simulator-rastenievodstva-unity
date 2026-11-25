using UnityEngine;
using UnityEngine.Rendering;

/// <summary>A short animated ribbon follows a measured stream path in world space.</summary>
public sealed class WaterJet
{
    readonly LineRenderer line;
    readonly float phase;

    public WaterJet(Transform parent, float width, float phase = 0f)
    {
        this.phase = phase;
        var go = new GameObject("Струя воды");
        go.transform.SetParent(parent, false);
        line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = Resources.Load<Material>("WaterEffects/Stream");
        line.useWorldSpace = true;
        line.startWidth = width;
        line.endWidth = width * 0.64f;
        line.numCapVertices = 2;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
    }

    public void Hide() => line.enabled = false;

    public void Draw(Vector3[] path, int count)
    {
        line.enabled = true;
        line.positionCount = count;
        for (int i = 0; i < count; i++)
        {
            float u = i / (count - 1f);
            float wave = Time.time * 21f - u * 16f + phase;
            float amplitude = 0.0025f * Mathf.Sin(Mathf.PI * u);
            line.SetPosition(i, path[i] + amplitude * new Vector3(Mathf.Sin(wave), 0f, Mathf.Cos(wave)));
        }
    }

    // Ignore the vessel emitting the stream (and the receiving can's oversized grab collider).
    public static bool FirstHit(Vector3 start, Vector3 end, Transform emitter, Transform receiver,
        RaycastHit[] hits, out RaycastHit closest)
    {
        closest = default;
        Vector3 delta = end - start;
        float distance = delta.magnitude;
        if (distance < 0.0001f) return false;
        int count = Physics.RaycastNonAlloc(start, delta / distance, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            Transform target = hits[i].collider.transform;
            if (target.IsChildOf(emitter) || (receiver != null && target.IsChildOf(receiver))) continue;
            if (hits[i].distance >= best) continue;
            best = hits[i].distance;
            closest = hits[i];
        }
        return best < float.PositiveInfinity;
    }
}
