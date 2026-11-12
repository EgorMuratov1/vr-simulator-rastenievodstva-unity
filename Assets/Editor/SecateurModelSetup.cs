using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Модель секатора из кубов (сплошные цвета). Собрана так же, как удобрение и опрыскиватель.</summary>
public static class SecateurModelSetup
{
    const string PrefabPath = "Assets/Models/Секатор.prefab";
    const string ToolName = "Инструмент: секатор";

    static readonly Color SteelColor = new Color(0.28f, 0.28f, 0.3f);
    static readonly Color SilverColor = new Color(0.75f, 0.75f, 0.78f);
    static readonly Color RubberColor = new Color(0.85f, 0.2f, 0.2f);

    [MenuItem("VR Симулятор/5. Секатор: модель и замена в сцене")]
    public static void Apply()
    {
        var prefab = BuildPrefab();
        ReplaceInScene(prefab);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Секатор: модель пересобрана и заменена в сцене.");
    }

    static GameObject BuildPrefab()
    {
        EnsureFolder("Assets/Models");

        var root = new GameObject("Секатор");

        var rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        rb.mass = 0.3f;

        var box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(0.05f, 0.3f, 0.04f);
        box.center = new Vector3(0f, -0.02f, 0f);

        GrabSetup.AnyGrabPoint(root.AddComponent<XRGrabInteractable>());
        var care = root.AddComponent<CareTool>();
        care.Action = CareAction.Prune;
        care.Uses = -1;

        // Голова: неподвижная губка, режущая кромка, гайка-шарнир, защёлка
        AddPart(root, "Лезвие", "Сталь", SteelColor, new Vector3(0.012f, 0.07f, 0.02f), new Vector3(0f, 0.07f, 0f), 0f);
        AddPart(root, "Режущая кромка", "Серебро", SilverColor, new Vector3(0.008f, 0.04f, 0.018f), new Vector3(0.004f, 0.105f, 0f), 0f);
        AddPart(root, "Гайка", "Серебро", SilverColor, new Vector3(0.024f, 0.024f, 0.026f), new Vector3(0f, 0.05f, 0f), 0f);
        AddPart(root, "Защёлка", "Серебро", SilverColor, new Vector3(0.024f, 0.012f, 0.012f), new Vector3(-0.022f, 0.085f, 0f), 0f);

        // Шейка, заходит и в голову, и в ручки
        AddPart(root, "Шейка", "Сталь", SteelColor, new Vector3(0.014f, 0.055f, 0.016f), new Vector3(0f, 0.02f, 0f), 0f);

        // Ручки: разводятся к концам
        AddPart(root, "Ручка левая", "Резина", RubberColor, new Vector3(0.02f, 0.17f, 0.024f), new Vector3(-0.012f, -0.075f, 0f), -5f);
        AddPart(root, "Ручка правая", "Резина", RubberColor, new Vector3(0.02f, 0.17f, 0.024f), new Vector3(0.012f, -0.075f, 0f), 5f);

        var asset = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return asset;
    }

    static void AddPart(GameObject root, string name, string materialKey, Color color,
        Vector3 size, Vector3 position, float zAngle)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());

        part.transform.SetParent(root.transform, false);
        part.transform.localPosition = position;
        part.transform.localEulerAngles = new Vector3(0f, 0f, zAngle);
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = MaterialFor(materialKey, color);
    }

    static void ReplaceInScene(GameObject prefab)
    {
        var old = GameObject.Find(ToolName);
        if (old == null)
        {
            Debug.LogWarning("В сцене не найден объект «" + ToolName + "». Сначала выполните «4. Ядро роста».");
            return;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        instance.name = ToolName;
        instance.transform.SetParent(old.transform.parent, true);
        instance.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);

        Undo.RegisterCreatedObjectUndo(instance, "Заменить секатор на модель");
        Undo.DestroyObjectImmediate(old);
    }

    static Material MaterialFor(string key, Color color)
    {
        EnsureFolder("Assets/Materials");

        string path = "Assets/Materials/Секатор_" + key + ".mat";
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
