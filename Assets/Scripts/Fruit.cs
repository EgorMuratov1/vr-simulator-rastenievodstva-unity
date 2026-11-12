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

    static readonly Vector3 Size = new Vector3(0.08f, 0.06f, 0.06f);

    public static Fruit Spawn(CropInfo crop, int price, Vector3 position)
    {
        // овальный плод; физика — коробка, поэтому плод не катится
        var go = new GameObject("Плод: " + crop.Name);
        go.transform.position = position;

        var box = go.AddComponent<BoxCollider>();
        box.size = Size;

        var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        body.name = "Тело";
        body.transform.SetParent(go.transform, false);
        body.transform.localScale = Size;
        Object.Destroy(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = CropModel.FruitMaterial(crop.Name);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.1f;
        rb.angularDamping = 4f;

        go.AddComponent<XRGrabInteractable>();

        var fruit = go.AddComponent<Fruit>();
        fruit.CropName = crop.Name;
        fruit.Price = price;
        return fruit;
    }
}
