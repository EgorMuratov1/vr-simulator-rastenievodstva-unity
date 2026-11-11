using UnityEngine;

/// <summary>Лейка: маркер струи и запас воды. Запас конечный, пополняется у бочки.</summary>
public class WaterStream : MonoBehaviour
{
    public float Capacity = 10f;

    public float Water { get; private set; }

    void Awake()
    {
        Water = Capacity;
    }

    /// <summary>Забрать воду из лейки. Возвращает сколько реально забрано.</summary>
    public float Drain(float amount)
    {
        float taken = Mathf.Min(amount, Water);
        Water -= taken;
        return taken;
    }

    public void Refill(float amount)
    {
        Water = Mathf.Min(Capacity, Water + amount);
    }
}
