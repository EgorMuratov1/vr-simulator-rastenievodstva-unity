using UnityEngine;

/// <summary>
/// Пакетик с семенами: поднесите его к грядке, чтобы посадить растение.
/// Название должно совпадать с CropCatalog. Купленные в магазине (Consumable) расходуются при посадке.
/// </summary>
public class SeedPacket : MonoBehaviour
{
    public string CropName = "Огурец";
    public bool Consumable;
}
