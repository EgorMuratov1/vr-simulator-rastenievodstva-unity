using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Эталонные модели культур на полке у правой стены и материалы для них.
/// Пункт меню «14. Модели культур: эталон» создаёт ассеты материалов в
/// Assets/Resources/CropMaterials и ставит четыре модели: редис, морковь,
/// помидор и баклажан. Модели в игре строятся тем же кодом (CropModel).
/// </summary>
public static class CropModelsSetup
{
    const string RootName = "Витрина культур";
    const string MaterialsPath = "Assets/Resources/CropMaterials/";
    const string ModelsPath = "Assets/Resources/CropModels/";
    const string ConePath = ModelsPath + "Конус.asset";

    static readonly Vector3 RootPosition = new Vector3(1.98f, 1.0f, -0.55f);
    static readonly string[] Crops = { "Редис", "Морковь", "Помидор", "Баклажан" };

    [MenuItem("VR Симулятор/14. Модели культур: эталон")]
    public static void Apply()
    {
        EnsureAssets();

        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, RootName);
        root.transform.position = RootPosition;

        var wood = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "Витрина_дерево.mat");
        var cream = AssetDatabase.LoadAssetAtPath<Material>(MaterialsPath + "Подпись_крем.mat");

        AddBox(root.transform, "Полка", new Vector3(0f, 0.02f, 0f), new Vector3(0.24f, 0.04f, 1.24f), wood);
        AddBox(root.transform, "Кронштейн левый", new Vector3(0.12f, -0.06f, -0.5f),
            new Vector3(0.14f, 0.12f, 0.05f), wood, false);
        AddBox(root.transform, "Кронштейн правый", new Vector3(0.12f, -0.06f, 0.5f),
            new Vector3(0.14f, 0.12f, 0.05f), wood, false);

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        for (int i = 0; i < Crops.Length; i++)
        {
            var crop = CropCatalog.Find(Crops[i]);
            if (crop == null) continue;

            float z = -0.45f + i * 0.30f;

            var holder = new GameObject(Crops[i]);
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = new Vector3(0f, 0.04f, z);
            holder.transform.localScale = Vector3.one * 0.5f;

            var model = CropModel.Build(holder.transform, crop);
            model.Apply(Plant.Stage.Ripe, 1f);

            AddBox(root.transform, "Подпись " + Crops[i], new Vector3(-0.115f, 0.075f, z),
                new Vector3(0.01f, 0.06f, 0.22f), cream, false);
            AddLabel(root.transform, Crops[i], new Vector3(-0.122f, 0.075f, z), font);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Культуры] Витрина готова: редис, морковь, помидор, баклажан. " +
                  "Проверьте размеры и цвета, затем запустите Play — растения в грядках строятся так же.");
    }

    // ------------------------------------------------------------ ассеты

    static void EnsureAssets()
    {
        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/CropMaterials");
        EnsureFolder("Assets/Resources/CropModels");

        EnsureMaterial("Листва_тёмная", CropPalette.LeafDark, 0.10f);
        EnsureMaterial("Листва_светлая", CropPalette.LeafLight, 0.10f);
        EnsureMaterial("Стебель", CropPalette.Stem, 0.10f);
        EnsureMaterial("Опора_дерево", CropPalette.Wood, 0.10f);
        EnsureMaterial("Плод_незрелый", CropPalette.Unripe, 0.12f);
        EnsureMaterial("Соцветие", CropPalette.Gold, 0.10f);
        EnsureMaterial("Витрина_дерево", CropPalette.Wood, 0.10f);
        EnsureMaterial("Подпись_крем", Hex("F3E3C2"), 0.05f);

        foreach (var crop in CropCatalog.All)
        {
            float gloss = crop.Name == "Баклажан" ? 0.35f : 0.15f;
            EnsureMaterial("Плод_" + crop.Name, CropPalette.Fruit(crop.Name), gloss);
        }

        AssetDatabase.SaveAssets();

        if (AssetDatabase.LoadAssetAtPath<Mesh>(ConePath) == null)
        {
            var mesh = CropModel.CreateConeMesh();
            AssetDatabase.CreateAsset(mesh, ConePath);
            AssetDatabase.SaveAssets();
        }

        AssetDatabase.Refresh();
        CropModel.ClearCache();
    }

    static Material EnsureMaterial(string key, Color color, float smoothness, float metallic = 0f)
    {
        string path = MaterialsPath + key + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = CropModel.CreateMaterial(key, color, smoothness, metallic);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        string name = path.Substring(slash + 1);

        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    // ------------------------------------------------------------ объекты

    static void AddBox(Transform parent, string name, Vector3 position, Vector3 scale,
        Material material, bool keepCollider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;

        if (!keepCollider)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void AddLabel(Transform parent, string text, Vector3 position, Font font)
    {
        var go = new GameObject("Текст " + text);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

        var mesh = go.AddComponent<TextMesh>();
        mesh.text = text;
        mesh.font = font;
        mesh.fontSize = 64;
        mesh.characterSize = 0.018f;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = new Color(0.29f, 0.20f, 0.13f);

        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    static Color Hex(string hex)
    {
        return ColorUtility.TryParseHtmlString("#" + hex, out var color) ? color : Color.white;
    }
}
