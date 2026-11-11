using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Основное действие на кнопку A/X: направьте луч контроллера и нажмите.
/// Попал в растение — сбор урожая. Попал в кнопку магазина — покупка.
/// </summary>
public class HarvestInput : MonoBehaviour
{
    static HarvestInput _instance;

    bool _wasPressed;

    public static void EnsureExists()
    {
        if (_instance != null) return;

        var go = new GameObject("Ввод: сбор и магазин");
        _instance = go.AddComponent<HarvestInput>();
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    void Update()
    {
        bool pressed = IsPrimaryPressed(XRNode.LeftHand) || IsPrimaryPressed(XRNode.RightHand);
        bool justPressed = pressed && !_wasPressed;
        _wasPressed = pressed;
        if (!justPressed) return;

        foreach (var pointer in Plant.Pointers())
        {
            if (pointer == null) continue;

            if (Physics.Raycast(pointer.position, pointer.forward, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                var plant = hit.collider.GetComponentInParent<Plant>();
                if (plant != null)
                {
                    plant.Harvest();
                    return;
                }

                var shopButton = hit.collider.GetComponent<ShopButton>();
                if (shopButton != null)
                {
                    shopButton.Press();
                    return;
                }
            }
        }
    }

    static bool IsPrimaryPressed(XRNode node)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        return device.isValid && device.TryGetFeatureValue(CommonUsages.primaryButton, out bool value) && value;
    }
}
