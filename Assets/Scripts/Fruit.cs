using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Плод урожая. Продаётся, опустив в ящик, или идёт в экстрактор.
/// Цена фиксируется в момент сбора.
/// </summary>
public class Fruit : MonoBehaviour
{
    public string CropName;
    public int Price;
    public bool Used;
    internal CarryBasket StoredIn { get; set; }

    void Awake()
    {
        // A hand may release a fruit slightly inside another collider.
        GetComponent<Rigidbody>().maxDepenetrationVelocity = .45f;
    }
    public MeshCollider Hull { get; internal set; }

    static Mesh RadishHull => Resources.Load<Mesh>("RadishStages/Meshes/HarvestHull");

    static Mesh RaspberryHull => Resources.Load<Mesh>("RaspberryStages/Meshes/HarvestHull");

    static GameObject GourdFruit(CropInfo crop)
    {
        var ripe = Resources.Load<GameObject>("GourdStages/Prefabs/" + crop.GourdAsset + "_Ripe");
        return ripe.transform.Find("Fruit1").gameObject;
    }

    static Mesh ContactMesh(CropInfo crop, GameObject visual)
    {
        if (crop.GourdAsset != null)
        {
            var mesh = visual.GetComponent<MeshFilter>().sharedMesh;
            return Resources.Load<Mesh>("GourdStages/Hulls/" + crop.GourdAsset + "_" + mesh.name);
        }
        switch (crop.Name)
        {
            case "Малина": return RaspberryHull;
            case "Редис": return RadishHull;
            default: return visual.GetComponent<MeshFilter>().sharedMesh;
        }
    }

    internal static MeshCollider AddHull(GameObject visual, CropInfo crop)
    {
        var hull = visual.AddComponent<MeshCollider>();
        hull.sharedMesh = ContactMesh(crop, visual);
        hull.convex = true;
        hull.contactOffset = 0.001f;
        return hull;
    }

    static readonly Vector3 Size = new Vector3(0.08f, 0.06f, 0.06f);

    static readonly Vector3 TomatoSize = new Vector3(0.1105f, 0.102f, 0.1105f);

    public static Vector3 SizeFor(CropInfo crop)
    {
        if (crop.GourdAsset != null) return ContactMesh(crop, GourdFruit(crop)).bounds.size;
        if (crop.Name == "Малина") return RaspberryHull.bounds.size;
        if (crop.Name == "Редис") return RadishHull.bounds.size;
        if (crop.Name == "Морковь")
        {
            var carrot = Resources.Load<GameObject>("CarrotStages/Harvest");
            return Vector3.Scale(carrot.GetComponent<MeshFilter>().sharedMesh.bounds.size, carrot.transform.localScale);
        }
        return crop.Name == "Помидор" ? TomatoSize : Size;
    }

    public static Fruit Spawn(CropInfo crop, int price, Vector3 position, Quaternion? rotation = null, Vector3? size = null)
    {
        var go = new GameObject("Плод: " + crop.Name);
        go.transform.SetPositionAndRotation(position, rotation ?? Quaternion.identity);

        var visual = CreateVisual(crop, go.transform, size ?? SizeFor(crop));
        var hull = AddHull(visual, crop);

        var rb = go.AddComponent<Rigidbody>();
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.mass = 0.1f;
        rb.angularDamping = 4f;

        var grab = go.AddComponent<FruitGrab>();
        grab.colliders.Clear();
        grab.colliders.Add(hull);

        var fruit = go.AddComponent<Fruit>();
        fruit.Hull = hull;
        fruit.CropName = crop.Name;
        fruit.Price = price;
        return fruit;
    }

    public static GameObject CreateVisual(CropInfo crop, Transform parent, Vector3 size)
    {
        GameObject body;
        if (crop.GourdAsset != null)
            body = Instantiate(GourdFruit(crop));
        else if (crop.Name == "Малина")
            body = Instantiate(Resources.Load<GameObject>("RaspberryStages/Harvest"));
        else if (crop.Name == "Редис")
            body = Instantiate(Resources.Load<GameObject>("RadishStages/Ripe"));
        else if (crop.Name == "Морковь")
            body = Instantiate(Resources.Load<GameObject>("CarrotStages/Harvest"));
        else if (crop.Name == "Помидор")
        {
            var ripe = Resources.Load<GameObject>("TomatoStages/Ripe");
            body = Object.Instantiate(ripe.transform.Find("Fruit1").gameObject);
        }
        else
        {
            body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var primitiveCollider = body.GetComponent<Collider>();
            primitiveCollider.enabled = false;
            Object.Destroy(primitiveCollider);
            body.GetComponent<Renderer>().sharedMaterial = CropModel.FruitMaterial(crop.Name);
        }
        body.name = "Тело";
        body.transform.SetParent(parent, false);
        body.transform.localPosition = Vector3.zero;
        var bounds = ContactMesh(crop, body).bounds;
        var meshSize = bounds.size;
        body.transform.localScale = new Vector3(size.x / meshSize.x, size.y / meshSize.y, size.z / meshSize.z);

        body.transform.localPosition = -(body.transform.localRotation * Vector3.Scale(bounds.center, body.transform.localScale));

        return body;
    }
}
