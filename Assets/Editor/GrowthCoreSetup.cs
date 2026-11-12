using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Расставляет в сцене бочку с водой, инструменты ухода и типы грядок.</summary>
public static class GrowthCoreSetup
{
    static readonly BedType[] BedTypes = { BedType.Open, BedType.Greenhouse, BedType.Bush };

    static readonly Color BarrelColor = new Color(0.25f, 0.45f, 0.75f);
    static readonly Color FeedColor = new Color(0.45f, 0.7f, 0.25f);
    static readonly Color PruneColor = new Color(0.65f, 0.65f, 0.7f);
    static readonly Color SprayColor = new Color(0.2f, 0.6f, 0.7f);

    [MenuItem("VR Симулятор/4. Ядро роста (бочка, инструменты, грядки)")]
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
        CreateTool("Инструмент: удобрение", CareAction.Feed, 10, FeedColor, origin + new Vector3(1.0f, 0.5f, 0.0f));
        CreateTool("Инструмент: секатор", CareAction.Prune, -1, PruneColor, origin + new Vector3(1.0f, 0.5f, 0.3f));
        CreateTool("Инструмент: опрыскиватель", CareAction.Spray, 10, SprayColor, origin + new Vector3(1.0f, 0.5f, 0.6f));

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
            Paint(existing, BarrelColor);
            return;
        }

        var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        barrel.name = "Бочка с водой";
        barrel.transform.position = position;
        barrel.transform.localScale = new Vector3(0.5f, 0.6f, 0.5f);
        Object.DestroyImmediate(barrel.GetComponent<Collider>());
        var trigger = barrel.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        barrel.AddComponent<WaterBarrel>();
        Paint(barrel, BarrelColor);
        Undo.RegisterCreatedObjectUndo(barrel, "Создать бочку с водой");
    }

    static void CreateTool(string name, CareAction action, int uses, Color color, Vector3 position)
    {
        var existing = GameObject.Find(name);
        if (existing != null)
        {
            var body = existing.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.useGravity = false;
                body.isKinematic = true;
            }
            Paint(existing, color);
            return;
        }

        var tool = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tool.name = name;
        tool.transform.position = position;
        tool.transform.localScale = new Vector3(0.08f, 0.2f, 0.08f);

        var rb = tool.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.mass = 0.3f;

        GrabSetup.AnyGrabPoint(tool.AddComponent<XRGrabInteractable>());
        var care = tool.AddComponent<CareTool>();
        care.Action = action;
        care.Uses = uses;

        Paint(tool, color);
        Undo.RegisterCreatedObjectUndo(tool, "Создать инструмент ухода");
    }

    static void Paint(GameObject go, Color color)
    {
        var renderer = go.GetComponent<Renderer>();
        if (renderer == null) return;

        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
        {
            AssetDatabase.CreateFolder("Assets", "Materials");
        }

        string path = "Assets/Materials/Ядро_" + go.name.Replace(":", "").Replace(" ", "_") + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        renderer.sharedMaterial = mat;
        EditorUtility.SetDirty(renderer);
    }
}
