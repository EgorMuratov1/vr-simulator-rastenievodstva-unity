using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>A/X uses the pressing controller's ray for the shop and harvesting.</summary>
public class HarvestInput : MonoBehaviour
{
    static HarvestInput _instance;
    bool _leftPressed, _rightPressed;
    XRBaseInputInteractor _leftRay, _rightRay;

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
        CheckHand(XRNode.LeftHand, InteractorHandedness.Left, ref _leftPressed, ref _leftRay);
        CheckHand(XRNode.RightHand, InteractorHandedness.Right, ref _rightPressed, ref _rightRay);
    }

    void CheckHand(XRNode node, InteractorHandedness hand, ref bool wasPressed, ref XRBaseInputInteractor pointer)
    {
        var device = InputDevices.GetDeviceAtXRNode(node);
        bool pressed = device.isValid && device.TryGetFeatureValue(CommonUsages.primaryButton, out bool down) && down;
        bool justPressed = pressed && !wasPressed;
        wasPressed = pressed;
        if (!justPressed || EnvironmentDebugMenu.BlocksWorldInput) return;

        var origin = AimOrigin(pointer);
        if (origin == null)
        {
            pointer = FindPointer(hand);
            origin = AimOrigin(pointer);
        }
        if (origin == null || !Physics.Raycast(origin.position, origin.forward, out var hit, 4f, ~0,
            QueryTriggerInteraction.Ignore)) return;

        var button = hit.collider.GetComponentInParent<ShopButton>();
        if (button != null) button.Press();
        else hit.collider.GetComponentInParent<Plant>()?.Harvest();
    }

    internal static XRBaseInputInteractor FindPointer(InteractorHandedness hand)
    {
        XRRayInteractor fallback = null;
        foreach (var pointer in FindObjectsByType<XRBaseInputInteractor>(FindObjectsInactive.Exclude))
        {
            if (pointer.handedness != hand || AimOrigin(pointer) == null) continue;
            if (pointer is NearFarInteractor) return pointer;
            if (pointer is XRRayInteractor ray) fallback = ray;
        }
        return fallback;
    }

    internal static Transform AimOrigin(XRBaseInputInteractor pointer)
    {
        if (pointer == null || !pointer.isActiveAndEnabled) return null;
        if (pointer is NearFarInteractor nearFar && nearFar.enableFarCasting)
            return nearFar.farInteractionCaster?.effectiveCastOrigin;
        if (pointer is XRRayInteractor ray && ray.lineType == XRRayInteractor.LineType.StraightLine)
            return ray.rayOriginTransform != null ? ray.rayOriginTransform : ray.transform;
        return null;
    }
}

