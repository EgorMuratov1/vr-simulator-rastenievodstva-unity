using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Простые модели удобрения и опрыскивателя (сплошные цвета) и замена кубов в сцене.</summary>
public static class ToolModelsSetup
{
    const string FertilizerName = "Инструмент: удобрение";
    const string SprayerName = "Инструмент: опрыскиватель";

    [MenuItem("VR Симулятор/6. Модели: удобрение и опрыскиватель")]
    public static void Apply()
    {
        var fertilizer = BuildFertilizer();
        var fertilizerPrefab = SavePrefab(fertilizer, "Assets/Models/Удобрение.prefab");
        ReplaceInScene(FertilizerName, fertilizerPrefab);

        var sprayer = BuildSprayer();
        var sprayerPrefab = SavePrefab(sprayer, "Assets/Models/Опрыскиватель.prefab");
        ReplaceInScene(SprayerName, sprayerPrefab);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Модели удобрения и опрыскивателя созданы и заменены в сцене.");
    }

    static GameObject BuildFertilizer()
    {
        var root = BuildRoot("Удобрение", new Vector3(0.09f, 0.16f, 0.06f), new Vector3(0f, 0.01f, 0f), CareAction.Feed, 10);

        AddPart(root, "Мешок", PrimitiveType.Cube, "Зелёный", new Color(0.3f, 0.6f, 0.25f),
            new Vector3(0.08f, 0.12f, 0.05f), Vector3.zero, Vector3.zero);
        AddPart(root, "Горловина", PrimitiveType.Cube, "Тёмно-зелёный", new Color(0.2f, 0.4f, 0.15f),
            new Vector3(0.084f, 0.02f, 0.054f), new Vector3(0f, 0.07f, 0f), Vector3.zero);
        AddPart(root, "Этикетка", PrimitiveType.Cube, "Белый", Color.white,
            new Vector3(0.06f, 0.05f, 0.002f), new Vector3(0f, 0f, -0.026f), Vector3.zero);

        return root;
    }

    static GameObject BuildSprayer()
    {
        var root = BuildRoot("Опрыскиватель", new Vector3(0.1f, 0.25f, 0.1f), Vector3.zero, CareAction.Spray, 10);

        AddPart(root, "Баллон", PrimitiveType.Cylinder, "Бирюзовый", new Color(0.2f, 0.6f, 0.7f),
            new Vector3(0.07f, 0.07f, 0.07f), Vector3.zero, Vector3.zero);
        AddPart(root, "Крышка", PrimitiveType.Cylinder, "Тёмно-серый", new Color(0.25f, 0.25f, 0.28f),
            new Vector3(0.03f, 0.01f, 0.03f), new Vector3(0f, 0.08f, 0f), Vector3.zero);
        AddPart(root, "Помпа", PrimitiveType.Cube, "Тёмно-серый", new Color(0.25f, 0.25f, 0.28f),
            new Vector3(0.03f, 0.02f, 0.05f), new Vector3(0f, 0.1f, 0f), Vector3.zero);
        AddPart(root, "Распылитель", PrimitiveType.Cylinder, "Тёмно-серый", new Color(0.25f, 0.25f, 0.28f),
            new Vector3(0.01f, 0.03f, 0.01f), new Vector3(0.05f, 0.1f, 0f), new Vector3(0f, 0f, 90f));

        return root;
    }

    static GameObject BuildRoot(string name, Vector3 boxSize, Vector3 boxCenter, CareAction action, int uses)
    {
        var root = new GameObject(name);

        var rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.mass = 0.3f;

        var box = root.AddComponent<BoxCollider>();
        box.size = boxSize;
        box.center = boxCenter;

        GrabSetup.AnyGrabPoint(root.AddComponent<XRGrabInteractable>());
        var care = root.AddComponent<CareTool>();
        care.Action = action;
        care.Uses = uses;

        return root;
    }

    static void AddPart(GameObject root, string name, PrimitiveType type, string materialKey, Color color,
        Vector3 scale, Vector3 position, Vector3 euler)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());

        part.transform.SetParent(root.transform, false);
        part.transform.localPosition = position;
        part.transform.localEulerAngles = euler;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = MaterialFor(materialKey, color);
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        EnsureFolder("Assets/Models");
        var asset = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return asset;
    }

    static void ReplaceInScene(string toolName, GameObject prefab)
    {
        var old = GameObject.Find(toolName);
        if (old == null)
        {
            Debug.LogWarning("В сцене не найден объект «" + toolName + "». Сначала выполните «4. Ядро роста».");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = toolName;
        instance.transform.SetParent(old.transform.parent, true);
        instance.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);

        Undo.RegisterCreatedObjectUndo(instance, "Заменить инструмент на модель");
        Undo.DestroyObjectImmediate(old);
    }

    static Material MaterialFor(string key, Color color)
    {
        EnsureFolder("Assets/Materials");

        string path = "Assets/Materials/Инструмент_" + key + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
}
