using UnityEngine;

/// <summary>Ящик продажи: плод, опущенный в ящик, продаётся за свою цену.</summary>
public class SaleCrate : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var fruit = other.GetComponentInParent<Fruit>();
        if (fruit == null || fruit.Used) return;

        fruit.Used = true;
        if (GardenManager.Instance != null) GardenManager.Instance.Sell(fruit.Price, 1);
        GameSaver.RequestSave();
        Destroy(fruit.gameObject);
    }
}
