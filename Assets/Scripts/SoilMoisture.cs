using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A single transparent mesh per bed multiplies the existing soil colour underneath each stem.
internal sealed class SoilMoisture
{
    const float Radius = .225f;
    readonly Mesh mesh;
    readonly MeshRenderer renderer;
    readonly Color32[] colours;
    readonly byte[] levels;

    public SoilMoisture(Renderer soil, List<Transform> slots)
    {
        var surface = new GameObject("Влажность почвы");
        surface.transform.SetParent(soil.transform, false);
        renderer = surface.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("SoilMoisture");
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;

        var bounds = soil.localBounds;
        float rx = Radius / soil.transform.TransformVector(Vector3.right).magnitude;
        float rz = Radius / soil.transform.TransformVector(Vector3.forward).magnitude;
        var vertices = new Vector3[slots.Count * 4];
        var uv = new Vector2[vertices.Length];
        var triangles = new List<int>(slots.Count * 6);
        levels = new byte[slots.Count];
        colours = new Color32[vertices.Length];
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] == null) continue;
            Vector3 centre = soil.transform.InverseTransformPoint(slots[i].position);
            float left = Mathf.Max(bounds.min.x, centre.x - rx);
            float right = Mathf.Min(bounds.max.x, centre.x + rx);
            float back = Mathf.Max(bounds.min.z, centre.z - rz);
            float front = Mathf.Min(bounds.max.z, centre.z + rz);
            if (left >= right || back >= front) continue;
            int start = 4 * i;
            for (int corner = 0; corner < 4; corner++)
            {
                float x = corner < 2 ? left : right;
                float z = corner == 1 || corner == 2 ? front : back;
                vertices[start + corner] = new Vector3(x, bounds.max.y, z);
                uv[start + corner] = new Vector2((x - centre.x) / rx, (z - centre.z) / rz);
            }
            triangles.AddRange(new[] { start, start+1, start+2, start, start+2, start+3 });
        }
        mesh = new Mesh { name = "Участки полива" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.colors32 = colours;
        mesh.SetTriangles(triangles, 0);
        surface.AddComponent<MeshFilter>().sharedMesh = mesh;
    }

    public void Refresh(List<Plant> plants)
    {
        System.Array.Clear(levels, 0, levels.Length);
        foreach (var plant in plants)
        {
            if (plant == null || plant.HarvestFinished || plant.MaxWater <= 0f) continue;
            levels[plant.SlotIndex] = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(plant.Water / plant.MaxWater));
        }

        bool changed = false;
        bool visible = false;
        for (int i = 0; i < levels.Length; i++)
        {
            byte level = levels[i];
            visible |= level > 0;
            int start = 4 * i;
            if (colours[start].a == level) continue;
            for (int j = start; j < start + 4; j++) colours[j].a = level;
            changed = true;
        }
        if (changed) mesh.colors32 = colours;
        if (renderer.enabled != visible) renderer.enabled = visible;
    }

    public void Dispose() => Object.Destroy(mesh);
}

