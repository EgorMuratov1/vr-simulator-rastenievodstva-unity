using System.Collections.Generic;
using UnityEngine;

// One gesture commits the available stretch of a row together with its packet.
internal sealed class CarrotFurrow
{
    const float GuideRadius = .46f;
    const float EndRadius = .045f;
    readonly PlantBed bed;
    readonly GameObject guide;
    readonly Transform strip;
    readonly Transform dot;
    readonly Transform[] ends = new Transform[2];
    readonly GameObject[] groups;
    SeedPacket packet;
    Vector3 a, b, previous;
    int first, last, direction;
    float progress;

    public CarrotFurrow(PlantBed bed)
    {
        this.bed = bed;
        guide = new GameObject("Бороздка для моркови");
        guide.transform.SetParent(bed.transform, true);
        var gold = Resources.Load<Material>("CropMaterials/Соцветие");
        dot = Marker(guide.transform, "Точка посева", gold, PrimitiveType.Cylinder);
        dot.localScale = new Vector3(.06f, .002f, .06f);
        strip = Marker(guide.transform, "Линия посева", gold);
        for (int i = 0; i < ends.Length; i++)
        {
            ends[i] = Marker(guide.transform, "Начало прохода", gold);
            ends[i].localScale = new Vector3(.041f, .004f, .041f);
        }
        groups = new GameObject[bed.Slots.Count];
        guide.SetActive(false);
    }

    public void Update()
    {
        if (guide.activeSelf)
        {
            if (packet == null || !packet.HeldForSowing || !RangeStillFree() ||
                DistanceToRow(packet.transform.position) > GuideRadius)
                Cancel();
        }
        if (!guide.activeSelf && !FindRow()) return;

        Vector3 point = packet.transform.position;
        Vector3 up = bed.transform.up;
        float height = Vector3.Dot(point - a, up);
        Vector3 projected = point - height * up;
        if (first == last)
        {
            if (height >= -.025f && height <= .14f && (projected - a).sqrMagnitude <= EndRadius * EndRadius)
                Sow(point);
            return;
        }
        Vector3 axis = (b - a).normalized;
        float length = Vector3.Distance(a, b);
        float along = Vector3.Dot(projected - a, axis);
        float sideways = (projected - a - along * axis).magnitude;
        if (height < -.025f || height > .25f || sideways > .09f ||
            along < -.09f || along > length + .09f ||
            (direction != 0 && Vector3.Distance(previous, point) > .22f))
        {
            if (direction != 0) ResetStroke();
            return;
        }
        previous = point;
        if (direction == 0)
        {
            if (Mathf.Abs(along) <= EndRadius) direction = 1;
            else if (Mathf.Abs(length - along) <= EndRadius) direction = -1;
            else return;
        }
        progress = Mathf.Max(progress, direction == 1 ? along : length - along);
        Vector3 start = direction == 1 ? a : b;
        for (int i = first; i <= last; i++)
            if (!groups[i].activeSelf && progress + EndRadius >= Vector3.Dot(bed.Slots[i].position - start, direction * axis))
                groups[i].SetActive(true);

        if (progress >= length - EndRadius) Sow(point);
    }

    void Sow(Vector3 point)
    {
        var used = packet;
        var crop = CropCatalog.Find("Морковь");
        for (int i = first; i <= last; i++) bed.RestorePlant(crop, i).Setup(crop);
        GreenhouseAudio.Play("Paper", point, .4f);
        Cancel();
        if (used.Consumable)
        {
            used.gameObject.SetActive(false);
            Object.Destroy(used.gameObject);
        }
        GameSaver.RequestSave();
    }

    bool FindRow()
    {
        int nearest = -1;
        float best = GuideRadius * GuideRadius;
        var packets = SeedPacket.EnabledPackets;
        for (int k = 0; k < packets.Count; k++)
        {
            var candidate = packets[k];
            if (candidate.CropName != "Морковь" || !candidate.HeldForSowing) continue;
            for (int i = 0; i < bed.Slots.Count; i++)
            {
                if (!bed.IsSlotFree(i)) continue;
                float d = (candidate.transform.position - bed.Slots[i].position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                packet = candidate;
                nearest = i;
            }
        }
        if (nearest < 0) return false;
        first = last = nearest;
        while (first > 0 && bed.IsSlotFree(first - 1)) first--;
        while (last + 1 < bed.Slots.Count && bed.IsSlotFree(last + 1)) last++;
        a = bed.Slots[first].position;
        b = bed.Slots[last].position;
        bool single = first == last;
        dot.gameObject.SetActive(single);
        strip.gameObject.SetActive(!single);
        foreach (var end in ends) end.gameObject.SetActive(!single);
        Vector3 lift = bed.transform.up * .003f;
        if (single)
        {
            dot.SetPositionAndRotation(a + lift, bed.transform.rotation);
        }
        else
        {
            strip.SetPositionAndRotation((a + b) * .5f + lift, Quaternion.LookRotation(b - a, bed.transform.up));
            strip.localScale = new Vector3(.012f, .002f, Vector3.Distance(a, b));
            ends[0].position = a + lift;
            ends[1].position = b + lift;
        }
        for (int i = first; i <= last; i++)
        {
            if (groups[i] == null) groups[i] = SeedGroup(guide.transform);
            groups[i].transform.position = bed.Slots[i].position + bed.transform.up * .004f;
            groups[i].SetActive(false);
        }
        guide.SetActive(true);
        return true;
    }

    float DistanceToRow(Vector3 point)
    {
        if (first == last) return Vector3.Distance(point, a);
        Vector3 axis = (b - a).normalized;
        return Vector3.Distance(point, a + axis * Mathf.Clamp(Vector3.Dot(point - a, axis), 0f, Vector3.Distance(b, a)));
    }

    bool RangeStillFree()
    {
        for (int i = first; i <= last; i++)
            if (!bed.IsSlotFree(i)) return false;
        return (first == 0 || !bed.IsSlotFree(first - 1)) &&
               (last == bed.Slots.Count - 1 || !bed.IsSlotFree(last + 1));
    }

    void ResetStroke()
    {
        direction = 0;
        progress = 0f;
        for (int i = first; i <= last; i++) groups[i].SetActive(false);
    }

    void Cancel()
    {
        ResetStroke();
        guide.SetActive(false);
        packet = null;
    }

    static Transform Marker(Transform parent, string name, Material material, PrimitiveType shape = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(shape);
        var collider = go.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go.transform;
    }

    static Mesh seedMesh;

    // Three slightly elongated grains share one small mesh and one draw per group.
    internal static GameObject SeedGroup(Transform parent)
    {
        if (seedMesh == null)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                int start = vertices.Count;
                var rotation = Quaternion.Euler(0f, i * 113f, 0f);
                var centre = rotation * new Vector3(.010f, .001f, 0f);
                vertices.Add(centre + Vector3.up * .006f);
                for (int j = 0; j < 6; j++)
                {
                    float angle = j * Mathf.PI / 3f;
                    vertices.Add(centre + rotation * new Vector3(Mathf.Sin(angle) * .004f, 0f, Mathf.Cos(angle) * .008f));
                    triangles.Add(start);
                    triangles.Add(start + 1 + j);
                    triangles.Add(start + 1 + (j + 1) % 6);
                }
            }
            seedMesh = new Mesh { name = "Группа семян моркови" };
            seedMesh.SetVertices(vertices);
            seedMesh.SetTriangles(triangles, 0);
            seedMesh.RecalculateNormals();
        }
        var group = new GameObject("Семена моркови", typeof(MeshFilter), typeof(MeshRenderer));
        group.transform.SetParent(parent, false);
        group.GetComponent<MeshFilter>().sharedMesh = seedMesh;
        group.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("CropMaterials/Подпись_крем");
        return group;
    }
}
