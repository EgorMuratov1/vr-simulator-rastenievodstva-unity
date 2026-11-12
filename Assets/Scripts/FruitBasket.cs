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

    /// <summary>Точка внутри корзинки; index разводит плоды по высоте, чтобы они не появлялись друг в друге.</summary>
    public Vector3 RandomPointInside(int index = 0)
    {
        var local = new Vector3(
            Random.Range(-InnerX, InnerX) * 0.75f,
            0.08f + index * 0.04f,
            Random.Range(-InnerZ, InnerZ) * 0.75f);

        return transform.TransformPoint(local);
    }
}
