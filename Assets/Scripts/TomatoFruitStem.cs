using UnityEngine;

// The ripe prefabs have a separate, curved pedicel for each fruit.
// Deform only that mesh. The end by the main stalk stays anchored.
public sealed class TomatoFruitStem : MonoBehaviour
{
    Mesh mesh;
    Vector3[] rest, bent;
    float[] weights;
    Vector3 lastOffset, releaseOffset;
    float elapsed;

    public void Hold(Vector3 fruitPosition)
    {
        enabled = false;
        if (mesh != null) return;
        mesh = GetComponent<MeshFilter>().mesh;
        mesh.MarkDynamic();
        rest = mesh.vertices;
        bent = new Vector3[rest.Length];
        weights = new float[rest.Length];
        Vector3 outward = transform.InverseTransformPoint(fruitPosition);
        outward.y = 0f;
        outward.Normalize();
        float near = float.PositiveInfinity, far = float.NegativeInfinity;
        for (int i = 0; i < rest.Length; i++)
        {
            weights[i] = Vector3.Dot(rest[i], outward);
            near = Mathf.Min(near, weights[i]);
            far = Mathf.Max(far, weights[i]);
        }
        for (int i = 0; i < weights.Length; i++)
            weights[i] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .88f, Mathf.InverseLerp(near, far, weights[i])));
        Bend(Vector3.zero);
    }

    public void Follow(Vector3 worldOffset)
    {
        Bend(transform.InverseTransformVector(worldOffset));
    }

    void Bend(Vector3 offset)
    {
        for (int i = 0; i < rest.Length; i++) bent[i] = rest[i] + offset * weights[i];
        mesh.vertices = bent;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        lastOffset = offset;
    }

    public void Release()
    {
        releaseOffset = lastOffset;
        elapsed = 0f;
        enabled = releaseOffset.sqrMagnitude > 0f;
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed < .30f)
            Bend(releaseOffset * (Mathf.Exp(-16f * elapsed) * Mathf.Cos(30f * elapsed)));
        else
        {
            Bend(Vector3.zero);
            enabled = false;
        }
    }

    void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
