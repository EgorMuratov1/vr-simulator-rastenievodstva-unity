using System.Collections.Generic;
using UnityEngine;

// Volume inside the octagonal paper liner, cut by the free surface of the grains.
internal sealed class FertilizerFill
{
    const float Bottom = -0.100f, Lip = 0.077f;
    static readonly Vector2[] Rim = {
        new Vector2(.0368f,-.020f), new Vector2(.046f,-.0136f), new Vector2(.046f,.013f),
        new Vector2(.03772f,.020f), new Vector2(-.0368f,.020f), new Vector2(-.046f,.013f),
        new Vector2(-.046f,-.0136f), new Vector2(-.0368f,-.020f)
    };

    // t <= 1 means the grain reaches the opening during this step. A larger t lets it
    // approach through the few millimetres of grab collider above the paper rim.
    public static bool AimedIntoMouth(Vector3 from, Vector3 to, out float t)
    {
        t = 0f;
        if (from.y < Lip || from.y <= to.y) return false;
        t = (from.y - Lip) / (from.y - to.y);
        var point = Vector3.LerpUnclamped(from, to, t);
        for (int i = 0; i < Rim.Length; i++)
        {
            var a = Rim[i];
            var edge = Rim[(i + 1) % Rim.Length] - a;
            if (edge.x * (point.z - a.y) < edge.y * (point.x - a.x)) return false;
        }
        return true;
    }
    readonly Vector3[][] faces = new Vector3[10][];
    readonly Vector3[] clipped = new Vector3[12];
    readonly List<Vector3> cut = new List<Vector3>(12), vertices = new List<Vector3>(80);
    readonly List<Vector2> uv = new List<Vector2>(80);
    readonly List<int> triangles = new List<int>(160);
    readonly Mesh mesh;
    readonly MeshFilter filter;
    Vector3 normal, axis, cross, center;
    float previousFill = -1, capacity;
    public float Head { get; private set; }
    public Vector3 Spout { get; private set; }

    public FertilizerFill(Transform contents)
    {
        contents.localPosition = Vector3.zero;
        contents.localScale = Vector3.one;
        filter = contents.GetComponent<MeshFilter>();
        mesh = new Mesh { name = "Насыпь удобрения" };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;
        contents.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("GardenTools/FertilizerFill");
        var bottom = new Vector3[8];
        var top = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            bottom[i] = new Vector3(Rim[i].x * .997f, Bottom + .00015f, Rim[i].y * .997f);
            top[i] = new Vector3(Rim[i].x * .997f, Lip, Rim[i].y * .997f);
        }
        for (int i = 0; i < 8; i++)
        {
            int j = (i + 1) % 8;
            faces[i] = new[] { bottom[i], top[i], top[j], bottom[j] };
        }
        faces[8] = bottom;
        System.Array.Reverse(top);
        faces[9] = top;
        normal = Vector3.up;
        capacity = Volume(Lip + .001f, false);
    }

    public void Refresh(Vector3 localUp, float fraction)
    {
        // Dry grains can sustain a modest slope before they slide.
        Vector3 next = Vector3.RotateTowards(localUp, Vector3.up,
            19f * Mathf.Deg2Rad * Vector3.Cross(localUp, Vector3.up).magnitude, 0f);
        if ((normal - next).sqrMagnitude < 0.000001f && Mathf.Abs(previousFill - fraction) < .00005f) return;
        normal = next;
        previousFill = fraction;
        float low = float.MaxValue, high = float.MinValue, sill = float.MaxValue;
        foreach (var v in faces[8]) { float h = Vector3.Dot(normal,v); low = Mathf.Min(low,h); high = Mathf.Max(high,h); }
        foreach (var v in faces[9])
        {
            float h = Vector3.Dot(normal,v);
            low = Mathf.Min(low,h); high = Mathf.Max(high,h); sill = Mathf.Min(sill,h);
        }
        Vector3 lip = Vector3.zero;
        float weights = 0f;
        foreach (var v in faces[9])
        {
            float w = Mathf.Clamp01(1f - (Vector3.Dot(normal,v) - sill) / .0025f);
            lip += v*w; weights += w;
        }
        Spout = lip / weights;
        float target = capacity * Mathf.Clamp01(fraction) * .92f;
        for (int i = 0; i < 12; i++)
        {
            float h = (low + high)*.5f;
            if (Volume(h,false) < target) low = h; else high = h;
        }
        float level = (low + high)*.5f;
        Head = fraction > 0 ? Mathf.Max(0f,level - sill) : 0f;
        vertices.Clear(); triangles.Clear(); uv.Clear(); cut.Clear();
        if (fraction > 0)
        {
            Volume(level,true);
            if (cut.Count >= 3)
            {
                center = Vector3.zero;
                foreach (var v in cut) center += v;
                center /= cut.Count;
                Basis(normal);
                cut.Sort(Compare);
                AddFace(cut,cut.Count,normal);
            }
        }
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0);
        mesh.RecalculateNormals();
    }

    // Signed tetrahedra measured from a point ON the cut: the cap contributes zero.
    float Volume(float h, bool draw)
    {
        float sixVolumes = 0;
        Vector3 origin = normal*h;
        foreach (var face in faces)
        {
            int n = 0;
            Vector3 a = face[face.Length-1];
            float da = Vector3.Dot(a,normal)-h;
            foreach (Vector3 b in face)
            {
                float db = Vector3.Dot(b,normal)-h;
                if ((da < 0) != (db < 0))
                {
                    Vector3 v = Vector3.LerpUnclamped(a,b,da/(da-db));
                    clipped[n++] = v;
                    if (draw && !cut.Contains(v)) cut.Add(v);
                }
                if (db < 0) clipped[n++] = b;
                a=b; da=db;
            }
            if (n < 3) continue;
            Vector3 area = Vector3.zero;
            for (int i=1; i<n-1; i++) area += Vector3.Cross(clipped[i]-clipped[0],clipped[i+1]-clipped[0]);
            sixVolumes += Vector3.Dot(clipped[0]-origin,area);
            if (draw) AddFace(clipped,n,area.normalized);
        }
        return sixVolumes/6f;
    }

    void Basis(Vector3 n)
    {
        axis = Vector3.Cross(Mathf.Abs(n.y)>.85f ? Vector3.right : Vector3.up,n).normalized;
        cross = Vector3.Cross(n,axis);
    }

    int Compare(Vector3 a, Vector3 b)
    {
        a-=center; b-=center;
        return Mathf.Atan2(Vector3.Dot(a,cross),Vector3.Dot(a,axis)).CompareTo(
            Mathf.Atan2(Vector3.Dot(b,cross),Vector3.Dot(b,axis)));
    }

    void AddFace(IList<Vector3> points,int count,Vector3 n)
    {
        Basis(n);
        int start = vertices.Count;
        for (int i=0; i<count; i++)
        {
            var v = points[i]; vertices.Add(v);
            uv.Add(new Vector2(Vector3.Dot(v,axis),Vector3.Dot(v,cross))*21f);
            if (i>=2) { triangles.Add(start); triangles.Add(start+i-1); triangles.Add(start+i); }
        }
    }

    public void Dispose() => Object.Destroy(mesh);
}
