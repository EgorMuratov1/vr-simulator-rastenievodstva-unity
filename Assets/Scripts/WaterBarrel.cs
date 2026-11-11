using UnityEngine;

/// <summary>Бочка с водой: поднесённая лейка (WaterStream) пополняется.</summary>
[RequireComponent(typeof(Collider))]
public class WaterBarrel : MonoBehaviour
{
    public float RefillPerSecond = 2f;

    void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerStay(Collider other)
    {
        var stream = other.GetComponentInParent<WaterStream>();
        if (stream != null) stream.Refill(RefillPerSecond * Time.deltaTime);
    }
}
