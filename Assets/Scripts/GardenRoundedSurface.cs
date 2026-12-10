using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

// One quad per surface. Distances are in the same canvas units on both axes,
// so a wide track and a square thumb retain the same circular end geometry.
[AddComponentMenu("")]
public sealed class GardenRoundedSurface : Image
{
    [SerializeField] float cornerExtent;
    [SerializeField] bool circularEnds, rim;
    static Material sharedSurfaceMaterial;

    internal void Configure(GardenUi.Art art, float extent)
    {
        sprite = GardenUi.SpriteFor(art);
        circularEnds = art == GardenUi.Art.Pill && extent < 0f;
        rim = art != GardenUi.Art.Pill;
        cornerExtent = extent >= 0f ? extent : GardenUi.CornerExtent(art);
        if (sharedSurfaceMaterial == null)
            sharedSurfaceMaterial = Resources.Load<Material>("GardenPanelSurface");
        material = sharedSurfaceMaterial;
        EnableShapeChannels();
        SetVerticesDirty();
    }

    protected override void OnCanvasHierarchyChanged()
    {
        base.OnCanvasHierarchyChanged();
        EnableShapeChannels();
    }

    void EnableShapeChannels()
    {
        var owner = GetComponentInParent<Canvas>(true);
        if (owner == null) return;
        const AdditionalCanvasShaderChannels channels =
            AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        if ((owner.additionalShaderChannels & channels) != channels) owner.additionalShaderChannels |= channels;
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = GetPixelAdjustedRect();
        if (rect.width <= 0f || rect.height <= 0f || sprite == null) return;
        Vector2 half = rect.size * .5f;
        float limit = Mathf.Min(half.x, half.y);
        float radius = circularEnds ? limit : Mathf.Min(cornerExtent, limit);
        Vector4 style = new Vector4(radius, circularEnds ? 0f : 1f, rim ? 1f : 0f, 0f);
        Vector4 uv = DataUtility.GetOuterUV(sprite);
        var vertex = UIVertex.simpleVert;
        vertex.color = color;
        vertex.uv2 = style;
        for (int i = 0; i < 4; i++)
        {
            bool right = i >= 2, top = i == 1 || i == 2;
            vertex.position = new Vector3(right ? rect.xMax : rect.xMin, top ? rect.yMax : rect.yMin);
            vertex.uv1 = new Vector4(right ? half.x : -half.x, top ? half.y : -half.y, half.x, half.y);
            // The atlas supplies the glass colour only. The shader draws the outline at the final size.
            vertex.uv0 = new Vector2(Mathf.Lerp(uv.x, uv.z, right ? .61f : .39f),
                Mathf.Lerp(uv.y, uv.w, top ? .94f : .06f));
            mesh.AddVert(vertex);
        }
        mesh.AddTriangle(0, 1, 2);
        mesh.AddTriangle(2, 3, 0);
    }
}
