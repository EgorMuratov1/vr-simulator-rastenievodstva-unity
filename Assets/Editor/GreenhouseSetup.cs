using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Сборка теплицы по утверждённому плану:
///  • садовый павильон со скошенными углами, стеклянным фонарём и входом со стороны дорожки;
///  • четыре грядки по плану теплицы;
///  • стол с инструментами по диагонали справа, бочка рядом;
///  • магазин на задней стене, щит над столом на передней;
///  • игрок (XR Origin) в центре комнаты.
///
/// Меню: «VR Симулятор» → «8. Теплица (комната и планировка)».
/// Повторный запуск пересобирает комнату и переставляет предметы.
/// </summary>
public static class GreenhouseSetup
{
    const string PavilionPath = "Assets/Models/GreenhouseDecor/GardenPavilion/GardenPavilion.prefab";

    // ---- грядки ----
    const float BedLength = 1.15f;
    const float BedWidth = 0.55f;
    const float BedTop = 0.425f;
    const float SlotSpacing = 0.475f;
    static readonly (Vector3 position, float yaw)[] BedLayout =
    {
        (new Vector3(-0.74f, 0f, 1.79f), 0f),
        (new Vector3(-1.66f, 0f, 0.56f), -90f),
        (new Vector3(-1.77f, 0f, -0.91f), -90f),
        (new Vector3(-0.17f, 0f, -1.24f), 180f)
    };

    // ---- стол ----
    static readonly Vector3 TablePosition = new Vector3(0.42f, 0f, 1.18f);
    const float TableYaw = 40f;
    const float TableTop = 0.95f;

    // ---- прочее ----
    static readonly Vector3 BarrelPosition = new Vector3(1.05f, 0f, 0.30f);
    static readonly Vector3 ShopPosition = new Vector3(0f, 1.73f, -2.08f);
    static readonly Vector3 BoardPosition = new Vector3(0.42f, 1.88f, 2.10f);

    public static void Apply()
    {
        int group = Undo.GetCurrentGroup();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Собрать теплицу");

        BuildRoom();
        LowerGround();
        MoveOrigin();
        PlaceBeds();
        PlaceTable();
        PlaceTools();
        PlaceBarrel();
        PlaceShop();
        PlaceInfoBoard();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Undo.CollapseUndoOperations(group);

        Debug.Log("[Теплица] Готово: садовый павильон, грядки, стол справа, " +
                  "магазин на задней стене, щит на передней. Сохраните сцену (Ctrl+S).");
    }

    public static void CheckDistances()
    {
        var origin = Object.FindFirstObjectByType<XROrigin>();
        Vector3 player = origin != null ? origin.transform.position : Vector3.zero;
        player.y = 1.0f;

        foreach (var bed in Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None))
        {
            foreach (var slot in bed.Slots)
            {
                if (slot == null) continue;
                float d = Vector3.Distance(player, slot.position);
                Debug.Log($"[Теплица] {bed.name}/{slot.name}: {d:0.00} м");
            }
        }
    }

    // ------------------------------------------------------------ комната

    static void BuildRoom()
    {
        var pavilion = AssetDatabase.LoadAssetAtPath<GameObject>(PavilionPath);
        if (pavilion == null) throw new System.InvalidOperationException("Не найден префаб павильона: " + PavilionPath);

        var old = GameObject.Find("Теплица");
        if (old != null) Undo.DestroyObjectImmediate(old);

        var root = new GameObject("Теплица");
        Undo.RegisterCreatedObjectUndo(root, "Теплица");
        var t = root.transform;

        PrefabUtility.InstantiatePrefab(pavilion, t);

        // свет внутри: солнце проходит сквозь стекло, но у задней стены темно
        var lampGo = new GameObject("Свет теплицы");
        lampGo.transform.SetParent(t, false);
        lampGo.transform.localPosition = new Vector3(0f, 2.55f, 0f);
        var lamp = lampGo.AddComponent<Light>();
        lampGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        lamp.type = LightType.Spot;
        lamp.spotAngle = 148f;
        lamp.innerSpotAngle = 112f;
        lamp.renderMode = LightRenderMode.ForcePixel;
        lamp.range = 8f;
        lamp.intensity = 1.1f;
        lamp.color = new Color(1f, 0.96f, 0.88f);
        lamp.shadows = LightShadows.Soft;
        lamp.shadowCustomResolution = 2048;
        lamp.shadowStrength = 0.85f;
        lamp.shadowBias = 0.025f;
        lamp.shadowNormalBias = 0.22f;
        var shade = new GameObject("Pendant", typeof(MeshFilter), typeof(MeshRenderer));
        shade.transform.SetParent(lampGo.transform, false);
        shade.transform.localRotation = Quaternion.Inverse(lampGo.transform.localRotation);
        shade.transform.localPosition = Vector3.back * 0.07f;
        ApplyDecor(shade.transform, "Pendant");
    }

    // ------------------------------------------------------------ игрок

    static void MoveOrigin()
    {
        var origin = Object.FindFirstObjectByType<XROrigin>();
        if (origin == null)
        {
            Debug.LogWarning("[Теплица] XR Origin не найден — игрок остался на месте.");
            return;
        }

        Undo.RecordObject(origin.transform, "Поставить игрока в центр");
        origin.transform.position = Vector3.zero;
        origin.transform.rotation = Quaternion.identity;

        var camera = origin.GetComponentInChildren<Camera>();
        if (camera != null)
        {
            Undo.RecordObject(camera.transform, "Камера игрока");
            var offset = camera.transform.parent;
            if (offset != null) offset.localPosition = new Vector3(0f, offset.localPosition.y, 0f);
        }
    }

    static void LowerGround()
    {
        var ground = GameObject.Find("Земля");
        if (ground == null) return;

        Undo.RecordObject(ground.transform, "Опустить землю");
        var p = ground.transform.position;
        ground.transform.position = new Vector3(p.x, -0.05f, p.z);
    }

    // ------------------------------------------------------------ грядки

    static void PlaceBeds()
    {
        var beds = Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None);
        System.Array.Sort(beds, (a, b) => string.CompareOrdinal(a.name, b.name));

        if (beds.Length == 0)
        {
            Debug.LogWarning("[Теплица] В сцене нет грядок (PlantBed). Сначала выполните «3. Только собрать сцену».");
            return;
        }

        for (int i = 0; i < beds.Length && i < BedLayout.Length; i++)
        {
            RebuildBed(beds[i], BedLayout[i].position, BedLayout[i].yaw);
        }
    }

    /// <summary>Перестроить все грядки под их текущий тип. Растения и позиции сохраняются.</summary>
    public static void RestyleBeds()
    {
        foreach (var bed in Object.FindObjectsByType<PlantBed>(FindObjectsSortMode.None))
        {
            RebuildBed(bed, bed.transform.position, bed.transform.eulerAngles.y);
            EditorUtility.SetDirty(bed);
        }
    }

    struct BedLook
    {
        public string Name;
        public Color Frame, Soil, Accent;
    }

    static BedLook LookFor(BedType type)
    {
        switch (type)
        {
            case BedType.Greenhouse:
                return new BedLook
                {
                    Name = "Грядка_Теплица", Frame = new Color(0.78f, 0.80f, 0.80f),
                    Soil = new Color(0.22f, 0.15f, 0.10f), Accent = new Color(0.25f, 0.65f, 0.42f)
                };
            case BedType.Bush:
                return new BedLook
                {
                    Name = "Грядка_Кустовая", Frame = new Color(0.30f, 0.17f, 0.09f),
                    Soil = new Color(0.28f, 0.18f, 0.11f), Accent = new Color(0.54f, 0.31f, 0.63f)
                };
            case BedType.Tropical:
                return new BedLook
                {
                    Name = "Грядка_Тропическая", Frame = new Color(0.55f, 0.72f, 0.30f),
                    Soil = new Color(0.62f, 0.50f, 0.32f), Accent = new Color(0.90f, 0.36f, 0.23f)
                };
            default:
                return new BedLook
                {
                    Name = "Грядка_Открытая", Frame = new Color(0.42f, 0.26f, 0.13f),
                    Soil = new Color(0.33f, 0.22f, 0.12f), Accent = new Color(0.72f, 0.52f, 0.23f)
                };
        }
    }

    static void RebuildBed(PlantBed bed, Vector3 position, float yaw)
    {
        var t = bed.transform;
        Undo.RegisterFullObjectHierarchyUndo(t.gameObject, "Грядка");

        // убираем старые борта и почву, слоты и растения оставляем
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            var child = t.GetChild(i);
            if (child.name.StartsWith("Слот")) continue;
            if (child.GetComponent<Plant>() != null) continue;
            Undo.DestroyObjectImmediate(child.gameObject);
        }

        t.position = position;
        t.rotation = Quaternion.Euler(0f, yaw, 0f);
        t.localScale = Vector3.one;

        BedLook look = LookFor(bed.Bed);
        Material frame = Mat(look.Name + "_Рама", look.Frame);
        Material soil = Mat(look.Name + "_Почва", look.Soil);
        Material accent = Mat(look.Name + "_Метка", look.Accent);

        // Верх почвы расположен на высоте 42,5 см.
        Box(t, "Тумба", new Vector3(0f, 0.18f, 0f), new Vector3(1.0f, 0.36f, 0.5f), frame, false);
        Box(t, "Борт", new Vector3(0f, 0.3875f, 0f), new Vector3(BedLength + 0.04f, 0.055f, BedWidth + 0.04f), frame, false);

        var soilGo = Box(t, "Почва", new Vector3(0f, BedTop - 0.005f, 0f),
            new Vector3(BedLength - 0.13f, 0.01f, BedWidth - 0.05f), soil, true);
        bed.SetSoil(soilGo.GetComponent<Renderer>());

        // цветная метка на торце: тип грядки виден издалека
        if (bed.Bed == BedType.Open)
            Box(t, "Метка", new Vector3(BedLength / 2f + 0.03f, 0.46f, 0f), new Vector3(0.02f, 0.07f, 0.2f), accent, false);
        AddBedExtras(t, bed.Bed);

        var trigger = t.GetComponent<BoxCollider>();
        if (trigger != null)
        {
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.4f, 0f);
            trigger.size = new Vector3(BedLength + 0.04f, 0.25f, BedWidth + 0.04f);
        }

        ApplyDecor(t.Find("Тумба"), "BedBoards");
        t.Find("Борт").GetComponent<Renderer>().enabled = false;
        // Bake the stationary board and trim meshes. The planting trigger stays independent.
        foreach (Transform part in t)
        {
            if (!part.TryGetComponent<MeshFilter>(out var mesh) || mesh.sharedMesh == null ||
                !part.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled ||
                part.GetComponent<Collider>() != null) continue;
            part.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
        }
        EnsureSlots(bed, t);
    }

    /// <summary>Конструкции, по которым грядку видно издалека: плетёный бортик с клубникой, стекло или резной лист.</summary>
    static void AddBedExtras(Transform t, BedType type)
    {
        switch (type)
        {
            case BedType.Bush:
                AddBedDetail(t, "BerryBasketTrim", "BerryTrim");
                AddBedDetail(t, "StrawberryPlaque", "StrawberryPaint").localPosition = new Vector3(0f, 0.27f, -0.289f);
                break;

            case BedType.Greenhouse:
                AddBedDetail(t, "GlassCornerPosts", "Workshop");
                AddBedDetail(t, "BedGlass", "PaleGlass");
                break;

            case BedType.Tropical:
                AddBedDetail(t, "MonsteraCrest", "CarvedOlive");
                break;
        }
    }

    static Transform AddBedDetail(Transform parent, string meshName, string materialName)
    {
        const string folder = "Assets/Models/GreenhouseDecor/";
        var detail = new GameObject(meshName, typeof(MeshFilter), typeof(MeshRenderer));
        detail.transform.SetParent(parent, false);
        detail.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + meshName + ".asset");
        detail.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(folder + materialName + ".mat");
        return detail.transform;
    }

    static void EnsureSlots(PlantBed bed, Transform t)
    {
        while (bed.Slots.Count < 3)
        {
            var go = new GameObject("Слот " + (bed.Slots.Count + 1));
            Undo.RegisterCreatedObjectUndo(go, "Слот");
            go.transform.SetParent(t, false);
            bed.Slots.Add(go.transform);
        }

        for (int i = 0; i < bed.Slots.Count && i < 3; i++)
        {
            var slot = bed.Slots[i];
            if (slot == null) continue;
            slot.localPosition = new Vector3((i - 1) * SlotSpacing, BedTop, 0f);
        }

        EditorUtility.SetDirty(bed);
    }

    // ------------------------------------------------------------ стол

    static void PlaceTable()
    {
        var table = GameObject.Find("Стол с инвентарём");
        if (table == null)
        {
            Debug.LogWarning("[Теплица] Не найден «Стол с инвентарём» — создайте сцену заново или поставьте стол вручную.");
            return;
        }

        Undo.RegisterFullObjectHierarchyUndo(table, "Стол");
        table.transform.position = TablePosition;
        table.transform.rotation = Quaternion.Euler(0f, TableYaw, 0f);
        table.transform.localScale = Vector3.one;

        var top = table.transform.Find("Столешница");
        if (top != null)
        {
            top.localPosition = new Vector3(0f, TableTop - 0.03f, 0f);
            top.localScale = new Vector3(1.2f, 0.06f, 0.5f);
        }

        var leg = table.transform.Find("Опора");
        if (leg != null)
        {
            leg.localPosition = new Vector3(0f, (TableTop - 0.06f) / 2f, 0f);
            leg.localScale = new Vector3(0.35f, TableTop - 0.06f, 0.3f);
        }

        foreach (Transform part in table.transform)
        {
            if (part.name.StartsWith("Столешница")) ApplyDecor(part, "BenchTop");
            else if (part.name.StartsWith("Опора")) ApplyDecor(part, "BenchFrame");
        }

        // пакетики семян вдоль дальнего края
        float seedY = TableTop + 0.06f;
        int seedIndex = 0;
        foreach (var child in table.transform.GetComponentsInChildren<Transform>())
        {
            if (child == table.transform || !child.name.StartsWith("Семена")) continue;
            var packet = child.GetComponent<SeedPacket>();
            float height = packet != null && SeedPacket.LoadPrefab(packet.CropName) != null ? TableTop + 0.003f : seedY;
            child.localPosition = new Vector3(-0.42f + seedIndex * 0.18f, height, -0.12f);
            child.localRotation = Quaternion.identity;
            seedIndex++;
        }

        var can = table.transform.Find("Лейка");
        if (can != null)
        {
            can.localPosition = new Vector3(0.36f, TableTop + 0.175f, 0.02f);
            can.localRotation = Quaternion.identity;
        }
    }

    static void PlaceTools()
    {
        var table = GameObject.Find("Стол с инвентарём");
        if (table == null) return;

        var tools = System.Array.FindAll(Object.FindObjectsByType<CareTool>(FindObjectsSortMode.None),
            tool => !tool.RefillSack);
        System.Array.Sort(tools, (a, b) => string.CompareOrdinal(a.name, b.name));

        for (int i = 0; i < tools.Length; i++)
        {
            var t = tools[i].transform;
            Undo.SetTransformParent(t, table.transform, "Инструмент на стол");
            t.localPosition = new Vector3(-0.32f + i * 0.32f, TableTop + 0.12f, 0.14f);
            t.localRotation = Quaternion.Euler(0f, 0f, (i - 1) * 10f);
        }

        const string sackName = "Запас удобрения";
        var sack = table.transform.Find(sackName);
        if (sack == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Удобрение.prefab");
            sack = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, table.transform)).transform;
            Undo.RegisterCreatedObjectUndo(sack.gameObject, sackName);
            sack.name = sackName;
        }
        var stock = sack.GetComponent<CareTool>();
        stock.RefillSack = true;
        stock.Uses = -1;
        var shell = sack.Find("KraftSack");
        var mesh = shell.GetComponent<MeshFilter>();
        var renderer = shell.GetComponent<MeshRenderer>();
        Undo.RecordObject(mesh, sackName);
        Undo.RecordObject(renderer, sackName);
        mesh.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Models/GardenTools/ReserveSack.asset");
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/GardenTools/FertilizerReserve.mat");
        PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        var grab = sack.GetComponent<XRGrabInteractable>();
        GrabSetup.AnyGrabPoint(grab);
        PrefabUtility.RecordPrefabInstancePropertyModifications(grab);
        sack.localScale = Vector3.one * 1.65f;
        sack.localRotation = Quaternion.identity;
        sack.localPosition = new Vector3(.135f, TableTop + .173f, -.14f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(stock);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sack);
        PrefabUtility.RecordPrefabInstancePropertyModifications(sack.gameObject);
    }

    // ------------------------------------------------------------ прочее

    static void PlaceBarrel()
    {
        var barrel = GameObject.Find("Бочка с водой");
        if (barrel == null)
        {
            Debug.LogWarning("[Теплица] Не найдена «Бочка с водой» — выполните «4. Ядро роста».");
            return;
        }

        Undo.RecordObject(barrel.transform, "Бочка");
        barrel.transform.position = new Vector3(BarrelPosition.x, 0.45f, BarrelPosition.z);
        barrel.transform.rotation = Quaternion.identity;
        barrel.transform.localScale = new Vector3(0.4f, 0.45f, 0.4f);
    }

    static void PlaceShop()
    {
        var shop = GameObject.Find("Магазин");
        if (shop == null)
        {
            shop = new GameObject("Магазин");
            Undo.RegisterCreatedObjectUndo(shop, "Магазин");
            shop.AddComponent<ShopBoard>();
            Debug.Log("[Теплица] Магазин создан заново.");
        }

        Undo.RecordObject(shop.transform, "Магазин");
        ShopSetup.EnsureModel(shop);
        shop.transform.position = ShopPosition;
        shop.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
    }

    static void PlaceInfoBoard()
    {
        var board = GameObject.Find("Информационный щит");
        if (board == null) return;

        Undo.RecordObject(board.transform, "Щит");
        board.transform.position = BoardPosition;
        board.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
    }

    // ------------------------------------------------------------ утилиты

    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material,
        bool keepCollider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    internal static void ApplyDecor(Transform part, string meshName)
    {
        const string folder = "Assets/Models/GreenhouseDecor/";
        part.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + meshName + ".asset");
        part.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(folder + "Workshop.mat");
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

        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
