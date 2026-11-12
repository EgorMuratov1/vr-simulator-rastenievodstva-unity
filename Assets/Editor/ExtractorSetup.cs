using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Экстрактор и ящик продажи на столе. Экстрактор скрыт, пока его не купят в магазине (500 монет).
/// </summary>
public static class ExtractorSetup
{
    const string TableName = "Стол с инвентарём";
    const string ExtractorName = "Экстрактор";
    const string CrateName = "Ящик продажи";

    // позиции в системе координат стола; при необходимости двигайте объекты в редакторе
    static readonly Vector3 ExtractorPosition = new Vector3(-0.45f, 0.95f, -0.15f);
    static readonly Vector3 CratePosition = new Vector3(0.45f, 0.95f, -0.15f);

    [MenuItem("VR Симулятор/12. Экстрактор и ящик продажи")]
    public static void Apply()
    {
        var table = GameObject.Find(TableName);
        if (table == null)
        {
            Debug.LogWarning("[Экстрактор] Не найден «" + TableName + "». Сначала выполните «8. Теплица».");
            return;
        }

        RemoveChild(table.transform, ExtractorName);
        RemoveChild(table.transform, CrateName);

        var extractor = CreateExtractor(table.transform);
        CreateCrate(table.transform);

        // покупка открывает экстрактор, поэтому в редакторе он спрятан
        extractor.gameObject.SetActive(false);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("[Экстрактор] Экстрактор и ящик продажи расставлены на столе.");
    }

    static SeedExtractor CreateExtractor(Transform table)
    {
        var root = new GameObject(ExtractorName);
        Undo.RegisterCreatedObjectUndo(root, "Экстрактор");
        root.transform.SetParent(table, false);
        root.transform.localPosition = ExtractorPosition;

        // приёмник: триггер над корпусом
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.36f, 0f);
        trigger.size = new Vector3(0.18f, 0.12f, 0.18f);

        var metal = Mat("Экстрактор_Металл", new Color(0.55f, 0.62f, 0.66f));
        var dark = Mat("Экстрактор_Воронка", new Color(0.2f, 0.22f, 0.25f));
        AddBox(root.transform, "Корпус", new Vector3(0f, 0.15f, 0f), new Vector3(0.2f, 0.3f, 0.2f), metal);
        AddBox(root.transform, "Воронка", new Vector3(0f, 0.31f, 0f), new Vector3(0.22f, 0.02f, 0.22f), dark);

        var outlet = new GameObject("Выход").transform;
        outlet.SetParent(root.transform, false);
        outlet.localPosition = new Vector3(0.16f, 0.07f, 0f);

        var extractor = root.AddComponent<SeedExtractor>();
        extractor.Outlet = outlet;
        return extractor;
    }

    static void CreateCrate(Transform table)
    {
        var root = new GameObject(CrateName);
        Undo.RegisterCreatedObjectUndo(root, "Ящик продажи");
        root.transform.SetParent(table, false);
        root.transform.localPosition = CratePosition;

        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.12f, 0f);
        trigger.size = new Vector3(0.26f, 0.12f, 0.18f);

        var wood = Mat("Ящик_Дерево", new Color(0.42f, 0.26f, 0.13f));
        AddBox(root.transform, "Корпус", new Vector3(0f, 0.05f, 0f), new Vector3(0.28f, 0.1f, 0.2f), wood);

        root.AddComponent<SaleCrate>();
    }

    static void AddBox(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = material;
    }

    static void RemoveChild(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child != null) Undo.DestroyObjectImmediate(child.gameObject);
    }

    static Material Mat(string name, Color color)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");

            var shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
