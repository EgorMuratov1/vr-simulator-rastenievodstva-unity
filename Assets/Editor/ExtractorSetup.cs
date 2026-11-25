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
        root.transform.localScale = Vector3.one * 1.25f;
        var surface = table.Find("Столешница (1)");
        if (surface != null)
        {
            root.transform.localRotation = surface.localRotation;
            root.transform.localPosition = surface.localPosition + surface.localRotation * new Vector3(-0.33f, 0.03f, 0f);
        }

        // приёмник: триггер над корпусом
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.4445f, 0f);
        trigger.size = new Vector3(0.2412f, 0.26f, 0.2412f);

        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Extractor/DrumMachine.prefab");
        PrefabUtility.InstantiatePrefab(model, root.transform);

        var outlet = new GameObject("Выход").transform;
        outlet.SetParent(root.transform, false);
        outlet.localPosition = new Vector3(0f, 0.0472f, -0.139f);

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

        var surface = table.Find("Столешница (1)");
        if (surface != null)
        {
            root.transform.localRotation = surface.localRotation;
            root.transform.localPosition = surface.localPosition + surface.localRotation * new Vector3(.268f, .03f, -.052f);
        }
        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, .385f, 0f);
        trigger.size = new Vector3(.392f, .29f, .258f);
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/MarketScale/MarketScale.prefab");
        PrefabUtility.InstantiatePrefab(model, root.transform);
        root.AddComponent<SaleCrate>();
    }

    static void RemoveChild(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child != null) Undo.DestroyObjectImmediate(child.gameObject);
    }

}
