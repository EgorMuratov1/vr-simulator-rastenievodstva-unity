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

    static readonly Color[] TierColors =
    {
        new Color(0.6f, 0.85f, 0.4f),
        new Color(0.9f, 0.3f, 0.25f),
        new Color(0.95f, 0.6f, 0.2f),
        new Color(0.7f, 0.3f, 0.8f),
        new Color(0.2f, 0.6f, 0.9f),
    };

    static readonly Vector3 Size = new Vector3(0.08f, 0.06f, 0.06f);

    static Material[] _materials;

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
        body.GetComponent<Renderer>().sharedMaterial = MaterialFor(crop.Tier);

        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.1f;
        rb.angularDamping = 4f;

        go.AddComponent<XRGrabInteractable>();

        var fruit = go.AddComponent<Fruit>();
        fruit.CropName = crop.Name;
        fruit.Price = price;
        return fruit;
    }

    static Material MaterialFor(int tier)
    {
        if (_materials == null) _materials = new Material[TierColors.Length];

        int index = Mathf.Clamp(tier - 1, 0, TierColors.Length - 1);
        if (_materials[index] == null)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");

            _materials[index] = new Material(shader) { color = TierColors[index] };
        }

        return _materials[index];
    }
}
