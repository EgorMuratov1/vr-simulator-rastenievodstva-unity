using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Slices the inside of the metal can with a gravity-level plane at the current volume.
public sealed class CanWaterSurface
{
    public const float OpeningHeight = 0.080f;
    public const float OpeningRadius = 0.068f;
    const float FullFraction = 0.97f;
    const int Sides = 32;
    static readonly float[] Heights = { -0.149f, 0.048f, 0.069f, OpeningHeight };
    static readonly float[] Radii = { 0.116f, 0.099f, 0.066f, OpeningRadius };
    const int Layers = 32;
    readonly float[] sampleY = new float[Layers];
    readonly float[] sampleRadius = new float[Layers];
    readonly Vector3[,] rings = new Vector3[Heights.Length, Sides];
    readonly List<Vector3> perimeter = new List<Vector3>(Sides * 3);
    readonly List<int> triangles = new List<int>(Sides * 9);
    readonly List<Vector3> normals = new List<Vector3>(Sides * 3);
    readonly Mesh mesh;
    readonly MeshRenderer renderer;
    readonly Transform vessel;
    Vector3 center, axisU, axisV, previousNormal;
    float previousFill = -1f;
    float weight;
    float planeHeight;

    public float DepthAt(Vector3 localPoint) =>
        previousFill > 0f ? planeHeight - Vector3.Dot(previousNormal, localPoint) : 0f;

    public CanWaterSurface(Transform vessel)
    {
        this.vessel = vessel;
        var surface = new GameObject("Вода внутри лейки");
        surface.transform.SetParent(vessel, false);
        mesh = new Mesh { name = "Поверхность воды" };
        mesh.MarkDynamic();
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer = surface.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("WaterEffects/Stream");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        for (int j = 0; j < Heights.Length; j++)
            for (int i = 0; i < Sides; i++)
            {
                float a = 2f * Mathf.PI * i / Sides;
                rings[j, i] = new Vector3(Radii[j] * Mathf.Cos(a), Heights[j], Radii[j] * Mathf.Sin(a));
            }
        for (int i = 0; i < Layers; i++)
        {
            float y = Mathf.Lerp(Heights[0], OpeningHeight, (i + 0.5f) / Layers);
            int j = y < Heights[1] ? 0 : y < Heights[2] ? 1 : 2;
            float r = Mathf.Lerp(Radii[j], Radii[j + 1], Mathf.InverseLerp(Heights[j], Heights[j + 1], y));
            sampleY[i] = y;
            sampleRadius[i] = r;
            weight += r * r;
        }
    }

    float VolumeBelow(float height, Vector3 up, float horizontal)
    {
        float sum = 0f;
        for (int i = 0; i < Layers; i++)
        {
            float r = sampleRadius[i];
            float x = (height - sampleY[i] * up.y) / (r * horizontal);
            if (x >= 1f) sum += r * r;
            else if (x > -1f)
                sum += r * r * (Mathf.Acos(-x) + x * Mathf.Sqrt(1f - x * x)) / Mathf.PI;
        }
        return sum / weight;
    }

    // The horizontal water plane at the lowest lip determines the volume the can can retain.
    public float RetainedFraction(out Vector3 lip, out Vector3 outward)
    {
        var up = vessel.InverseTransformDirection(Vector3.up).normalized;
        var downhill = new Vector3(-up.x, 0f, -up.z);
        float horizontal = downhill.magnitude;
        downhill = horizontal > 0.0001f ? downhill / horizontal : Vector3.forward;
        var localLip = Vector3.up * OpeningHeight + downhill * OpeningRadius;
        lip = vessel.TransformPoint(localLip);
        outward = vessel.TransformDirection(downhill);
        if (horizontal < 0.0001f) return up.y > 0f ? 1f : 0f;
        return Mathf.Clamp01(VolumeBelow(Vector3.Dot(up, localLip), up, horizontal) / FullFraction);
    }

    public void Refresh(float fill)
    {
        var up = vessel.InverseTransformDirection(Vector3.up).normalized;
        renderer.enabled = fill > 0f;
        if (fill <= 0f) { previousFill = -1f; return; }
        if (Mathf.Abs(previousFill - fill) < 0.0003f && (up - previousNormal).sqrMagnitude < 0.000016f) return;
        previousFill = fill;
        previousNormal = up;
        float horizontal = Mathf.Sqrt(up.x * up.x + up.z * up.z);
        float target = Mathf.Clamp(fill * FullFraction, 0.0002f, FullFraction);
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (int j = 0; j < Heights.Length; j++)
        {
            low = Mathf.Min(low, up.y * Heights[j] - horizontal * Radii[j]);
            high = Mathf.Max(high, up.y * Heights[j] + horizontal * Radii[j]);
        }
        float height;
        if (horizontal < 0.025f)
        {
            // Interpolate inside each equal-height slice to avoid visible steps while upright.
            float mass = weight * (up.y > 0f ? target : 1f - target);
            int i = 0;
            while (i < Layers - 1 && mass > sampleRadius[i] * sampleRadius[i])
            { mass -= sampleRadius[i] * sampleRadius[i]; i++; }
            height = up.y * Mathf.Lerp(Heights[0], OpeningHeight, (i + mass / (sampleRadius[i] * sampleRadius[i])) / Layers);
        }
        else
        {
            for (int pass = 0; pass < 13; pass++)
            {
                float mid = (low + high) * 0.5f;
                if (VolumeBelow(mid, up, horizontal) < target) low = mid; else high = mid;
            }
            height = (low + high) * 0.5f;
        }
        height = Mathf.Min(height, up.y * OpeningHeight - horizontal * OpeningRadius);
        planeHeight = height;
        perimeter.Clear();
        for (int j = 0; j < Heights.Length; j++)
            for (int i = 0; i < Sides; i++)
            {
                Vector3 a = rings[j, i];
                Intersect(a, rings[j, (i + 1) % Sides], up, height);
                if (j > 0) Intersect(a, rings[j - 1, i], up, height);
            }
        mesh.Clear();
        if (perimeter.Count < 3) return;
        center = Vector3.zero;
        foreach (var point in perimeter) center += point;
        center /= perimeter.Count;
        axisU = Vector3.Cross(up, Mathf.Abs(up.y) < 0.8f ? Vector3.up : Vector3.right).normalized;
        axisV = Vector3.Cross(up, axisU);
        perimeter.Sort(CompareAngle);
        triangles.Clear();
        normals.Clear();
        for (int i = 0; i < perimeter.Count; i++)
        {
            normals.Add(up);
            if (i >= 2) { triangles.Add(0); triangles.Add(i - 1); triangles.Add(i); }
        }
        mesh.SetVertices(perimeter);
        mesh.SetNormals(normals);
        mesh.SetTriangles(triangles, 0);
    }

    int CompareAngle(Vector3 a, Vector3 b)
    {
        a -= center; b -= center;
        return Mathf.Atan2(Vector3.Dot(a, axisV), Vector3.Dot(a, axisU)).CompareTo(
            Mathf.Atan2(Vector3.Dot(b, axisV), Vector3.Dot(b, axisU)));
    }

    void Intersect(Vector3 a, Vector3 b, Vector3 normal, float height)
    {
        float da = Vector3.Dot(a, normal) - height, db = Vector3.Dot(b, normal) - height;
        if ((da > 0f) != (db > 0f)) perimeter.Add(Vector3.LerpUnclamped(a, b, da / (da - db)));
    }

    public void Dispose() => Object.Destroy(mesh);
}
