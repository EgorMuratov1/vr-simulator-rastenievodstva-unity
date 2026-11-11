using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Возвращает управление контроллерами (стартовый XR Origin) и показывает на них встроенные модели рук из XR Hands.
/// </summary>
public static class ControllerHandsSetup
{
    const string ScenePath = "Assets/Scenes/GardeningSimulator.unity";
    const string StarterRigPath = "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    const string LeftHandPath = "Assets/Samples/XR Hands/1.10.0/HandVisualizer/Models/LeftHand.fbx";
    const string RightHandPath = "Assets/Samples/XR Hands/1.10.0/HandVisualizer/Models/RightHand.fbx";
    const string HandsFolder = "Assets/Models/Hands";
    const string MaterialPath = "Assets/Models/Hands/HandSkin.mat";
    const string HandObjectName = "Controller Hand Visual";
    const string ControllerModelName = "UniversalController";

    [MenuItem("VR Симулятор/3. Руки вместо контроллеров", false, 102)]
    public static void Setup()
    {
        AssetDatabase.Refresh();

        var starterRig = AssetDatabase.LoadAssetAtPath<GameObject>(StarterRigPath);
        var leftPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeftHandPath);
        var rightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RightHandPath);
        if (starterRig == null || leftPrefab == null || rightPrefab == null)
        {
            Debug.LogError("[Руки] Не найдены стартовый риг или модели рук. Проверьте импорт Starter Assets и XR Hands.");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "GardeningSimulator")
        {
            if (scene.IsValid() && scene.isDirty)
                EditorSceneManager.SaveScene(scene);

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        ReplaceRigWithStarter(starterRig);

        var material = LoadOrCreateMaterial();
        var controllers = FindControllers();
        if (controllers.Length == 0)
        {
            Debug.LogError("[Руки] Контроллеры не найдены в сцене. Проверьте, что стартовый риг добавился.");
            return;
        }

        foreach (var controller in controllers)
        {
            var existing = controller.Find(HandObjectName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing.gameObject);

            bool isLeft = controller.name.ToLowerInvariant().Contains("left");
            var hand = (GameObject)Object.Instantiate(isLeft ? leftPrefab : rightPrefab, controller);
            hand.name = HandObjectName;

            foreach (var renderer in hand.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            var visual = hand.AddComponent<ControllerHandVisual>();
            visual.PositionOffset = new Vector3(0f, -0.005f, -0.05f);
            visual.EulerOffset = isLeft ? new Vector3(0f, 0f, 90f) : new Vector3(0f, 0f, -90f);
            visual.Scale = 1f;
            visual.HideControllerModel = true;
            visual.ControllerModelName = ControllerModelName;

            hand.transform.localPosition = visual.PositionOffset;
            hand.transform.localRotation = Quaternion.Euler(visual.EulerOffset);
            hand.transform.localScale = Vector3.one * visual.Scale;

            Undo.RegisterCreatedObjectUndo(hand, "Добавить руку на контроллер");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        Debug.Log("[Руки] Готово: контроллеры управляют, руки показаны на них. Нажмите Play.");
    }

    static void ReplaceRigWithStarter(GameObject starterRig)
    {
        var origin = Object.FindAnyObjectByType<XROrigin>();
        if (origin == null)
        {
            Debug.LogWarning("[Руки] XR Origin в сцене не найден, добавляю стартовый риг как новый.");
            var added = (GameObject)PrefabUtility.InstantiatePrefab(starterRig);
            Undo.RegisterCreatedObjectUndo(added, "Добавить XR Origin");
            return;
        }

        var oldRig = PrefabUtility.GetNearestPrefabInstanceRoot(origin.gameObject);
        if (oldRig.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Left Controller"))
            return;

        var position = oldRig.transform.position;
        var rotation = oldRig.transform.rotation;

        Undo.DestroyObjectImmediate(oldRig);

        var rig = (GameObject)PrefabUtility.InstantiatePrefab(starterRig);
        rig.transform.SetPositionAndRotation(position, rotation);
        Undo.RegisterCreatedObjectUndo(rig, "Добавить XR Origin с контроллерами");
    }

    static Transform[] FindControllers()
    {
        return Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t => (t.name == "Left Controller" || t.name == "Right Controller") && FindDeep(t, ControllerModelName) != null)
            .ToArray();
    }

    static Transform FindDeep(Transform root, string objectName)
    {
        if (root.name == objectName)
            return root;

        foreach (Transform child in root)
        {
            var found = FindDeep(child, objectName);
            if (found != null)
                return found;
        }

        return null;
    }

    static Material LoadOrCreateMaterial()
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material != null)
            return material;

        if (!AssetDatabase.IsValidFolder(HandsFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Models"))
                AssetDatabase.CreateFolder("Assets", "Models");
            AssetDatabase.CreateFolder("Assets/Models", "Hands");
        }

        var created = new Material(Shader.Find("Standard")) { name = "HandSkin" };
        created.color = new Color(0.80f, 0.63f, 0.52f);
        created.SetFloat("_Glossiness", 0.15f);
        created.SetFloat("_Metallic", 0f);

        AssetDatabase.CreateAsset(created, MaterialPath);
        AssetDatabase.SaveAssets();

        return created;
    }
}
