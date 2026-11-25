using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static class TomatoBushBuilder
{
    const string Folder = "Assets/TomatoBush/";

    [InitializeOnLoadMethod]
    static void ImportOnFirstOpen()
    {
        EditorApplication.delayCall += () =>
        {
            if (!System.IO.File.Exists(Folder + "TomatoBush.prefab"))
                CreatePrefab();
        };
    }

    [MenuItem("Tools/Tomato Bush/Create Prefab")]
    public static void CreatePrefab()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline;
        string shaderName = pipeline == null ? "Standard" :
            pipeline.GetType().Name.Contains("HDRenderPipeline") ? "HDRP/Lit" : "Universal Render Pipeline/Lit";
        var shader = Shader.Find(shaderName);
        if (!shader) { Debug.LogError("Missing shader " + shaderName); return; }

        string materialPath = Folder + "Tomato.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, materialPath); }
        mat.shader = shader;
        mat.enableInstancing = true;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Palette.png");
        foreach (string key in new[] { "_MainTex", "_BaseMap", "_BaseColorMap" })
            if (mat.HasProperty(key)) mat.SetTexture(key, texture);
        foreach (string key in new[] { "_Glossiness", "_Smoothness" })
            if (mat.HasProperty(key)) mat.SetFloat(key, .22f);
        if (mat.HasProperty("_SmoothnessTextureChannel"))
        {
            mat.SetFloat("_SmoothnessTextureChannel", 1f);
            mat.SetFloat("_GlossMapScale", 1f);
            mat.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
        }
        EditorUtility.SetDirty(mat);
        var bush = new GameObject("Tomato Bush");
        try
        {
            var group = bush.AddComponent<LODGroup>();
            var lods = new LOD[3];
            float[] thresholds = { .32f, .13f, .025f };
            for (int i = 0; i < lods.Length; i++)
            {
                string path = Folder + "BushLOD" + i + ".obj";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                importer.globalScale = 1;
                importer.useFileScale = false;
                importer.importNormals = ModelImporterNormals.Calculate;
                importer.normalSmoothingAngle = 75;
                importer.SaveAndReimport();
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var mesh = source.GetComponentInChildren<MeshFilter>().sharedMesh;
                var child = new GameObject("LOD" + i);
                child.transform.SetParent(bush.transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                lods[i] = new LOD(thresholds[i], new Renderer[] { renderer });
            }
            group.SetLODs(lods);
            group.RecalculateBounds();
            Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(bush, Folder + "TomatoBush.prefab");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(bush); }
    }
}

