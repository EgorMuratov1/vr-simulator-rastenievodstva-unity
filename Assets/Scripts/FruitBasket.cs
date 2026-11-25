using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Глубокая корзинка для плодов. Плоды, которые игрок ещё не решил продать или отправить в экстрактор,
/// лежат здесь и сохраняются вместе с игрой. Сама корзинка ничего не продаёт.
/// </summary>
public class FruitBasket : MonoBehaviour
{
    public const float InnerX = 0.2f;
    public const float InnerZ = 0.1f;
    public const float FloorY = 0.03f;
    public const float TopY = 0.22f;

    public static FruitBasket Find()
    {
        return UnityEngine.Object.FindAnyObjectByType<FruitBasket>(FindObjectsInactive.Include);
    }

    public bool Contains(Vector3 worldPoint)
    {
        var local = transform.InverseTransformPoint(worldPoint);
        return Mathf.Abs(local.x) < InnerX
               && Mathf.Abs(local.z) < InnerZ
               && local.y > FloorY
               && local.y < TopY;
    }

    readonly Queue<FruitSave> waiting = new Queue<FruitSave>();
    float nextAttempt;

    public void Store(CropInfo crop, int price)
    {
        waiting.Enqueue(new FruitSave { crop = crop.Name, price = price });
        if (waiting.Count == 1) FillFreeSpots();
    }

    public void SaveWaiting(List<FruitSave> destination)
    {
        destination.AddRange(waiting);
    }

    void Update()
    {
        if (waiting.Count > 0 && Time.unscaledTime >= nextAttempt) FillFreeSpots();
    }

    void FillFreeSpots()
    {
        nextAttempt = Time.unscaledTime + 0.4f;
        while (waiting.Count > 0)
        {
            var item = waiting.Peek();
            var crop = CropCatalog.Find(item.crop);
            Physics.SyncTransforms();
            if (!TryPlace(Fruit.SizeFor(crop), out var position)) return;
            Fruit.Spawn(crop, item.price, position, transform.rotation);
            waiting.Dequeue();
        }
    }

    bool TryPlace(Vector3 size, out Vector3 position)
    {
        const float gap = 0.008f;
        var scale = transform.lossyScale;
        var width = InnerX * 2f * Mathf.Abs(scale.x);
        var depth = InnerZ * 2f * Mathf.Abs(scale.z);
        var height = (TopY - FloorY) * Mathf.Abs(scale.y);
        var pitch = size + Vector3.one * gap;
        int columns = Mathf.FloorToInt(width / pitch.x);
        int rows = Mathf.FloorToInt(depth / pitch.z);
        int layers = Mathf.FloorToInt(height / pitch.y);
        var bottom = transform.TransformPoint(Vector3.up * FloorY);
        var rotation = transform.rotation;

        for (int layer = 0; layer < layers; layer++)
        for (int row = 0; row < rows; row++)
        for (int col = 0; col < columns; col++)
        {
            var offset = new Vector3((col - (columns - 1) * 0.5f) * pitch.x,
                size.y * 0.5f + gap * 0.5f + layer * pitch.y,
                (row - (rows - 1) * 0.5f) * pitch.z);
            position = bottom + rotation * offset;
            if (Physics.CheckBox(position, size * 0.5f + Vector3.one * 0.001f,
                rotation, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (layer == 0) return true;

            if (HasSupport(position, size, size.y * 0.5f + (layer + 1) * gap)) return true;
        }
        position = default;
        return false;
    }

    bool HasSupport(Vector3 center, Vector3 size, float distance)
    {
        // A single point near the edge of another fruit is not a stable foundation.
        for (int x = -1; x <= 1; x += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            var point = center + transform.rotation * new Vector3(x * size.x * 0.34f, 0f, z * size.z * 0.34f);
            if (!Physics.Raycast(point, -transform.up, out var hit, distance, ~0, QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<Fruit>() == null) return false;
        }
        return true;
    }
}
