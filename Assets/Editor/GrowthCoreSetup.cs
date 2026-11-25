using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Расставляет в сцене бочку с водой, инструменты ухода и типы грядок.</summary>
public static class GrowthCoreSetup
{
    static readonly BedType[] BedTypes = { BedType.Open, BedType.Greenhouse, BedType.Bush, BedType.Tropical };


    public static void Apply()
    {
        var beds = Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None);
        System.Array.Sort(beds, (a, b) => string.CompareOrdinal(a.name, b.name));

        if (beds.Length == 0)
        {
            Debug.LogWarning("В сцене нет PlantBed. Сначала выполните «1. Настроить проект целиком».");
            return;
        }

        for (int i = 0; i < beds.Length; i++)
        {
            beds[i].Bed = i < BedTypes.Length ? BedTypes[i] : BedType.Open;
            EditorUtility.SetDirty(beds[i]);
        }
        GreenhouseSetup.RestyleBeds();

        Vector3 origin = beds[0].transform.position;

        CreateBarrel(origin + new Vector3(-1.3f, 0.3f, 0f));
        CreateTool("Инструмент: удобрение", "Удобрение", origin + new Vector3(1.0f, 0.5f, 0.0f));
        CreateTool("Инструмент: секатор", "Секатор", origin + new Vector3(1.0f, 0.5f, 0.3f));
        CreateTool("Инструмент: опрыскиватель", "Опрыскиватель", origin + new Vector3(1.0f, 0.5f, 0.6f));

        foreach (var stream in Object.FindObjectsByType<WaterStream>(FindObjectsSortMode.None))
        {
            var body = stream.GetComponentInParent<Rigidbody>();
            if (body == null) continue;
            body.useGravity = false;
            body.isKinematic = true;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Ядро роста: типы грядок назначены (" + beds.Length + " шт.), бочка и 3 инструмента созданы или обновлены. Передвиньте их на стол и к грядкам.");
    }

    static void CreateBarrel(Vector3 position)
    {
        var existing = GameObject.Find("Бочка с водой");
        if (existing != null)
        {
            ApplyBarrelModel(existing);
            return;
        }

        var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        barrel.name = "Бочка с водой";
        barrel.transform.position = position;
        barrel.transform.localScale = new Vector3(0.5f, 0.6f, 0.5f);
        Object.DestroyImmediate(barrel.GetComponent<Collider>());
        var trigger = barrel.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(1f, 2f, 1f);
        barrel.AddComponent<WaterBarrel>();
        ApplyBarrelModel(barrel);
        Undo.RegisterCreatedObjectUndo(barrel, "Создать бочку с водой");
    }

    static void ApplyBarrelModel(GameObject barrel)
    {
        const string folder = "Assets/Models/WaterBarrel/";
        barrel.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "WaterBarrel.asset");
        barrel.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(folder + "BarrelMetal.mat");
        var reservoir = barrel.GetComponent<WaterBarrel>();
        reservoir.EnsureHandle();
        reservoir.EnsureLid();
    }

    static void CreateTool(string name, string model, Vector3 position)
    {
        var existing = GameObject.Find(name);
        if (existing != null)
        {
            var body = existing.GetComponent<Rigidbody>();
            if (body != null) { body.useGravity = false; body.isKinematic = true; }
            return;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/" + model + ".prefab");
        var tool = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        tool.name = name;
        tool.transform.position = position;
        Undo.RegisterCreatedObjectUndo(tool, "Создать инструмент ухода");
    }
}
