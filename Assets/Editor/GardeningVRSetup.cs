using System;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// Автоматическая настройка VR-проекта «VR симулятор растениеводства на Unity»:
///  • имя продукта, линейное цветовое пространство, Input System;
///  • XR Plug-in Management + OpenXR + Oculus (VR);
///  • импорт встроенных сэмплов XR Interaction Toolkit (Starter Assets, XR Device Simulator);
///  • сборка демо-сцены «GardeningSimulator».
///
/// Меню «VR Симулятор» открывает текущую сцену теплицы.
/// </summary>
public static class GardeningVRSetup
{
    const string ScenePath = "Assets/Scenes/GardeningSimulator.unity";
    const string ProductName = "VR симулятор растениеводства на Unity";

    [MenuItem("VR Симулятор/Сцена v0.2")]
    static void OpenGreenhouse()
    {
        if (SceneManager.GetActiveScene().path == ScenePath) return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
    }

    public static void SetupAll()
    {
        ConfigurePlayer();
        Step("XR Plug-in Management", ConfigureXR);
        Step("Импорт сэмплов XR Interaction Toolkit", ImportSamples);
        Step("Сборка сцены", CreateScene);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[VR Simulator] Готово.");
    }

    public static void SetupXROnly() { ConfigurePlayer(); ConfigureXR(); }

    public static void SetupSceneOnly() { CreateScene(); }

    public static void ValidateScene()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        int missingScripts = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var component in root.GetComponentsInChildren<Component>(true))
                if (component == null) missingScripts++;
        }

        var grabbables = UnityEngine.Object.FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None).Length;
        Debug.Log($"[VR Simulator] Проверка сцены: корневых объектов={scene.rootCount}, " +
                  $"отсутствующих скриптов={missingScripts}, XR Origin={(UnityEngine.Object.FindFirstObjectByType<XROrigin>() != null)}, " +
                  $"InteractionManager={(UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>() != null)}, " +
                  $"GardenManager={(UnityEngine.Object.FindFirstObjectByType<GardenManager>() != null)}, " +
                  $"Grabbable-объектов={grabbables}");
    }

    static void Step(string title, Action action)
    {
        try
        {
            Debug.Log("[VR Simulator] " + title + " ...");
            action();
            Debug.Log("[VR Simulator] OK: " + title);
        }
        catch (Exception e)
        {
            Debug.LogError("[VR Simulator] ОШИБКА в шаге «" + title + "»: " + e);
        }
    }

    // ---------------------------------------------------------------- Player

    static void ConfigurePlayer()
    {
        PlayerSettings.productName = ProductName;
        PlayerSettings.companyName = "Учебный VR-проект";
        PlayerSettings.colorSpace = ColorSpace.Linear;

        // Active Input Handling = Input System Package (new)
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (assets != null && assets.Length > 0)
        {
            var so = new SerializedObject(assets[0]);
            var prop = so.FindProperty("activeInputHandler");
            if (prop != null)
            {
                prop.intValue = 1; // 0 = Old, 1 = New, 2 = Both
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        try
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.study.vrgardening");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[VR Simulator] Android-настройки пропущены: " + e.Message);
        }

        Debug.Log("[VR Simulator] ProductName = " + ProductName);
    }

    // ------------------------------------------------------------------- XR

    static void ConfigureXR()
    {
        XRGeneralSettingsPerBuildTarget perTarget = null;
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out perTarget);

        if (perTarget == null)
        {
            Directory.CreateDirectory("Assets/XR/Settings");
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
        }

        foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            var settings = perTarget.SettingsForBuildTarget(group);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettings>();
                settings.name = group + " Settings";
                perTarget.SetSettingsForBuildTarget(group, settings);
                AssetDatabase.AddObjectToAsset(settings, perTarget);
            }

            var manager = settings.Manager;
            if (manager == null)
            {
                manager = ScriptableObject.CreateInstance<XRManagerSettings>();
                manager.name = group + " Providers";
                settings.Manager = manager;
                AssetDatabase.AddObjectToAsset(manager, perTarget);
            }

            settings.InitManagerOnStart = true;
            manager.automaticLoading = true;
            manager.automaticRunning = true;

            bool openxr = XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            if (group == BuildTargetGroup.Standalone)
                XRPackageMetadataStore.RemoveLoader(manager, "Unity.XR.Oculus.OculusLoader", group);
            else
                XRPackageMetadataStore.AssignLoader(manager, "Unity.XR.Oculus.OculusLoader", group);
            EditorUtility.SetDirty(manager);
            Debug.Log($"[VR Simulator] {group}: OpenXR={openxr}, загрузчиков={manager.activeLoaders.Count}");
        }

        EditorUtility.SetDirty(perTarget);
        AssetDatabase.SaveAssets();

        foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
        {
            var openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXr == null) continue;

            UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
            EnableProfile(openXr.GetFeature<OculusTouchControllerProfile>());
            if (group == BuildTargetGroup.Standalone)
            {
                EnableProfile(openXr.GetFeature<PicoControllerProfile>());
                EnableProfile(openXr.GetFeature<ValveIndexControllerProfile>());
            }

            EditorUtility.SetDirty(openXr);
        }

        AssetDatabase.SaveAssets();
    }

    static void EnableProfile(UnityEngine.XR.OpenXR.Features.OpenXRFeature profile)
    {
        if (profile == null) throw new InvalidOperationException("Не найден профиль контроллеров OpenXR.");
        profile.enabled = true;
        EditorUtility.SetDirty(profile);
    }

    // -------------------------------------------------------------- samples

    static void ImportSamples()
    {
        var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(XRGrabInteractable).Assembly);
        if (pkg == null)
        {
            Debug.LogWarning("[VR Simulator] Не удалось найти пакет XR Interaction Toolkit");
            return;
        }

        string samplesRoot = Path.Combine(pkg.resolvedPath, "Samples~");
        if (!Directory.Exists(samplesRoot))
        {
            Debug.LogWarning("[VR Simulator] Папка Samples~ не найдена: " + samplesRoot);
            return;
        }

        string destRoot = Path.Combine("Assets/Samples/XR Interaction Toolkit", pkg.version);
        string[] wanted = { "Starter Assets", "XR Device Simulator" };

        foreach (var sample in wanted)
        {
            string src = Path.Combine(samplesRoot, sample);
            if (!Directory.Exists(src))
            {
                Debug.LogWarning("[VR Simulator] Сэмпл не найден: " + sample);
                continue;
            }

            string dst = Path.Combine(destRoot, sample);
            if (Directory.Exists(dst)) continue;

            CopyDirectory(src, dst);
            Debug.Log("[VR Simulator] Импортирован сэмпл: " + sample);
        }

        AssetDatabase.Refresh();
    }

    static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var dir in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(source, destination));
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(file, file.Replace(source, destination), true);
    }

    // ---------------------------------------------------------------- scene

    static void CreateScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // небо и освещение
        var skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        if (skybox != null) RenderSettings.skybox = skybox;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.75f, 0.83f, 0.9f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 25f;
        RenderSettings.fogEndDistance = 70f;

        var sunGo = new GameObject("Солнце");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // земля
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Земля";
        ground.transform.localScale = new Vector3(5f, 1f, 5f);
        ground.GetComponent<Renderer>().sharedMaterial = GetMaterial("Grass", new Color(0.28f, 0.5f, 0.22f));

        // игрок (XR Origin)
        CreateXROrigin(new Vector3(0f, 0f, -3.6f));

        if (UnityEngine.Object.FindFirstObjectByType<XRInteractionManager>() == null)
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

        // грядки
        var garden = new GameObject("Огород");
        for (int i = 0; i < 4; i++)
            CreateBed(i + 1, new Vector3((i - 1.5f) * 2.4f, 0f, 2.6f), garden.transform);

        // стол с инвентарём
        CreateToolTable();

        // информационный щит
        var display = CreateInfoBoard();

        // менеджер
        var managerGo = new GameObject("Garden Manager");
        var gardenManager = managerGo.AddComponent<GardenManager>();
        gardenManager.Display = display;

        // сохранить
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("[VR Simulator] Сцена сохранена: " + ScenePath);
    }

    static void CreateXROrigin(Vector3 position)
    {
        GameObject prefab = null;
        foreach (var guid in AssetDatabase.FindAssets("XR Origin t:Prefab"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/Samples")) continue;

            var candidate = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (candidate == null || candidate.GetComponent<XROrigin>() == null) continue;

            bool looksLikeVr = path.IndexOf("XR Rig", StringComparison.OrdinalIgnoreCase) >= 0 ||
                               path.IndexOf("VR", StringComparison.OrdinalIgnoreCase) >= 0;
            if (looksLikeVr)
            {
                prefab = candidate;
                break;
            }
            prefab = prefab == null ? candidate : prefab;
        }

        if (prefab != null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "XR Origin (VR)";
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.identity;
            Debug.Log("[VR Simulator] XR Origin взят из сэмпла: " + AssetDatabase.GetAssetPath(prefab));
            return;
        }

        // резервный вариант — минимальный риг
        Debug.LogWarning("[VR Simulator] Префаб XR Origin (VR) не найден, создаю минимальный риг");
        var originGo = new GameObject("XR Origin (VR)");
        originGo.transform.position = position;
        var origin = originGo.AddComponent<XROrigin>();

        var offset = new GameObject("Camera Offset");
        offset.transform.SetParent(originGo.transform, false);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(offset.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();

        origin.Camera = cam;
        origin.CameraFloorOffsetObject = offset;
    }

    static void CreateBed(int number, Vector3 position, Transform parent)
    {
        var root = new GameObject("Грядка " + number);
        root.transform.SetParent(parent, false);
        root.transform.position = position;

        var trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.6f, 0f);
        trigger.size = new Vector3(1.7f, 1.2f, 3.1f);

        var bed = root.AddComponent<PlantBed>();

        var wood = GetMaterial("Wood", new Color(0.42f, 0.26f, 0.13f));
        var soil = GetMaterial("Soil", new Color(0.33f, 0.22f, 0.12f));

        AddBox(root.transform, "Борт левый", new Vector3(-0.78f, 0.15f, 0f), new Vector3(0.08f, 0.3f, 3.0f), wood);
        AddBox(root.transform, "Борт правый", new Vector3(0.78f, 0.15f, 0f), new Vector3(0.08f, 0.3f, 3.0f), wood);
        AddBox(root.transform, "Борт передний", new Vector3(0f, 0.15f, -1.46f), new Vector3(1.56f, 0.3f, 0.08f), wood);
        AddBox(root.transform, "Борт задний", new Vector3(0f, 0.15f, 1.46f), new Vector3(1.56f, 0.3f, 0.08f), wood);

        var soilGo = AddBox(root.transform, "Почва", new Vector3(0f, 0.14f, 0f), new Vector3(1.5f, 0.28f, 2.86f), soil);
        bed.SetSoil(soilGo.GetComponent<Renderer>());

        for (int i = -1; i <= 1; i++)
        {
            var slot = new GameObject("Слот " + (i + 2));
            slot.transform.SetParent(root.transform, false);
            slot.transform.localPosition = new Vector3(0f, 0.30f, i * 0.9f);
            bed.Slots.Add(slot.transform);
        }
    }

    static void CreateToolTable()
    {
        var root = new GameObject("Стол с инвентарём");
        root.transform.position = new Vector3(0f, 0f, -1.0f);

        var wood = GetMaterial("Wood", new Color(0.42f, 0.26f, 0.13f));
        AddBox(root.transform, "Столешница", new Vector3(0f, 0.8f, 0f), new Vector3(2.0f, 0.08f, 0.9f), wood, true);
        AddBox(root.transform, "Опора", new Vector3(0f, 0.4f, 0f), new Vector3(0.3f, 0.8f, 0.5f), wood, false);

        // пакетики с семенами
        string[] crops = { "Огурец", "Помидор", "Болгарский перец" };
        var seedMat = GetMaterial("SeedPacket", new Color(0.85f, 0.72f, 0.25f));
        for (int i = 0; i < crops.Length; i++)
        {
            var prefab = SeedPacket.LoadPrefab(crops[i]);
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, root.transform);
                model.name = "Семена: " + crops[i];
                model.transform.localPosition = new Vector3(-0.55f + i * 0.55f, 0.843f, 0f);
                continue;
            }

            var seed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            seed.name = "Семена: " + crops[i];
            seed.transform.SetParent(root.transform, false);
            seed.transform.localPosition = new Vector3(-0.55f + i * 0.55f, 0.9f, 0f);
            seed.transform.localScale = Vector3.one * 0.12f;
            seed.GetComponent<Renderer>().sharedMaterial = seedMat;

            var rb = seed.AddComponent<Rigidbody>();
            rb.mass = 0.15f;
            GrabSetup.AnyGrabPoint(seed.AddComponent<XRGrabInteractable>());

            var packet = seed.AddComponent<SeedPacket>();
            packet.CropName = crops[i];
        }

        CreateWateringCan(root.transform);
    }

    static void CreateWateringCan(Transform parent)
    {
        var metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/WateringCan/BrushedTin.mat");

        var can = new GameObject("Лейка");
        can.transform.SetParent(parent, false);
        can.transform.localPosition = new Vector3(0.72f, 0.95f, 0.25f);

        var rb = can.AddComponent<Rigidbody>();
        rb.mass = 0.8f;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        GameObject AddPart(string label, string meshName)
        {
            var part = new GameObject(label);
            part.transform.SetParent(can.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh =
                AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Models/WateringCan/{meshName}.asset");
            part.AddComponent<MeshRenderer>().sharedMaterial = metal;
            if (meshName != "Handle")
            {
                var hull = part.AddComponent<MeshCollider>();
                hull.convex = true;
                hull.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            }
            return part;
        }

        AddPart("Корпус", "Body");
        AddPart("Носик", "Spout");
        var handle = AddPart("Ручка", "Handle");
        var mount = Vector3.up * .061f;
        handle.transform.localRotation = Quaternion.Euler(56f, 0f, 0f);
        handle.transform.localPosition = mount - handle.transform.localRotation * mount;

        // Separate contact shapes leave room for the tap and the hand inside the arch.
        void HandleContact(float x, float y, float width, float height)
        {
            var box = handle.AddComponent<BoxCollider>();
            box.center = new Vector3(x, y, 0f);
            box.size = new Vector3(width, height, 0.032f);
        }
        HandleContact(0f, 0.198f, 0.094f, 0.028f);
        for (int side = -1; side <= 1; side += 2)
        {
            HandleContact(side * 0.062f, 0.171f, 0.038f, 0.052f);
            HandleContact(side * 0.088f, 0.108f, 0.028f, 0.089f);
        }
        var grab = can.AddComponent<XRGrabInteractable>();
        GrabSetup.AnyGrabPoint(grab);
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.limitLinearVelocity = true;
        grab.maxLinearVelocityDelta = 4f;
        grab.limitAngularVelocity = true;
        grab.maxAngularVelocityDelta = 12f;

        var water = new GameObject("Поток воды");
        water.transform.SetParent(can.transform, false);
        water.transform.localPosition = new Vector3(0.245f, 0.090f, 0f);
        var stream = water.AddComponent<SphereCollider>();
        stream.isTrigger = true;
        stream.radius = 0.16f;
        water.AddComponent<WaterStream>();
    }

    static TextMesh CreateInfoBoard()
    {
        var board = new GameObject("Информационный щит");
        board.transform.position = new Vector3(0f, 1.55f, 0.2f);
        board.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        var counter = new GameObject("Счётчик урожая");
        counter.transform.SetParent(board.transform, false);
        counter.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        var counterText = counter.AddComponent<TextMesh>();
        counterText.fontSize = 90;
        counterText.characterSize = 0.06f;
        counterText.anchor = TextAnchor.MiddleCenter;
        counterText.alignment = TextAlignment.Center;
        counterText.color = new Color(0.1f, 0.35f, 0.1f);
        counterText.text = "Монеты: 30\nКристаллы: 0\nСобрано: 0 · Продано: 0";
        SetupTextFont(counterText);

        var hint = new GameObject("Подсказка");
        hint.transform.SetParent(board.transform, false);
        hint.transform.localPosition = new Vector3(0f, -0.14f, 0f);
        var hintText = hint.AddComponent<TextMesh>();
        hintText.fontSize = 60;
        hintText.characterSize = 0.03f;
        hintText.anchor = TextAnchor.MiddleCenter;
        hintText.alignment = TextAlignment.Center;
        hintText.color = new Color(0.15f, 0.2f, 0.25f);
        hintText.text = "Возьмите семена -> поднесите к грядке -> полейте лейкой -> сорвите урожай";
        SetupTextFont(hintText);

        return counterText;
    }

    static void SetupTextFont(TextMesh mesh)
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null) return;

        mesh.font = font;
        var renderer = mesh.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.sharedMaterial = font.material;
    }

    // -------------------------------------------------------------- helpers

    static GameObject AddBox(Transform parent, string name, Vector3 localPosition, Vector3 scale, Material material, bool keepCollider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localScale = scale;
        if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    static Material GetMaterial(string name, Color color)
    {
        string path = "Assets/Materials/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        Directory.CreateDirectory("Assets/Materials");
        var shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = new Material(shader) { name = name, color = color };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }
}
