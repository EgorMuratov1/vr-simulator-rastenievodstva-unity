using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.XR;
using UnityEngine.Scripting;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

#if UNITY_EDITOR
[UnityEditor.XR.OpenXR.Features.OpenXRFeature(
    UiName = "PICO Controllers",
    BuildTargetGroups = new[] { UnityEditor.BuildTargetGroup.Standalone, UnityEditor.BuildTargetGroup.Android },
    Company = "Greenhouse",
    Desc = "PICO Neo3, PICO 4 and PICO 4 Ultra controller bindings for OpenXR runtimes.",
    OpenxrExtensionStrings = "XR_BD_controller_interaction XR_BD_ultra_controller_interaction",
    Version = "1.0.0",
    Category = UnityEditor.XR.OpenXR.Features.FeatureCategory.Interaction,
    FeatureId = "greenhouse.openxr.input.pico")]
#endif
[Preserve]
public sealed class PicoControllerProfile : OpenXRInteractionFeature
{
    // PICO shares this control layout with Touch while keeping its own OpenXR bindings.
    [Preserve, InputControlLayout(displayName = "PICO Controller (OpenXR)", commonUsages = new[] { "LeftHand", "RightHand" })]
    public class PicoController : OculusTouchControllerProfile.OculusTouchController { }

    protected override void RegisterDeviceLayout()
    {
        InputSystem.RegisterLayout<PicoController>(matches: new InputDeviceMatcher()
            .WithInterface(XRUtilities.InterfaceMatchAnyVersion)
            .WithProduct("^PICO (Neo3|4|4 Ultra) Controller OpenXR$"));
    }

    protected override void UnregisterDeviceLayout() => InputSystem.RemoveLayout(nameof(PicoController));
    protected override string GetDeviceLayoutName() => nameof(PicoController);

    protected override void RegisterActionMapsWithRuntime()
    {
        if (OpenXRRuntime.IsExtensionEnabled("XR_BD_controller_interaction"))
        {
            RegisterController("pico_neo3_controller", "PICO Neo3 Controller OpenXR", hasRightMenu: true);
            RegisterController("pico4_controller", "PICO 4 Controller OpenXR");
        }
        if (OpenXRRuntime.IsExtensionEnabled("XR_BD_ultra_controller_interaction"))
            RegisterController("pico_ultra_controller_bd", "PICO 4 Ultra Controller OpenXR");
    }

    void RegisterController(string controller, string label, bool hasRightMenu = false)
    {
        string profile = "/interaction_profiles/bytedance/" + controller;
        const InputDeviceCharacteristics handheld = InputDeviceCharacteristics.HeldInHand |
            InputDeviceCharacteristics.TrackedDevice | InputDeviceCharacteristics.Controller;

        ActionBinding Bind(string path, string hand = null) => new ActionBinding
        {
            interactionProfileName = profile,
            interactionPath = path,
            userPaths = hand == null ? null : new List<string> { hand }
        };

        ActionConfig Action(string name, string title, ActionType type, string usage, params ActionBinding[] bindings) => new ActionConfig
        {
            name = name,
            localizedName = title,
            type = type,
            usages = new List<string> { usage },
            bindings = new List<ActionBinding>(bindings)
        };

        AddActionMap(new ActionMapConfig
        {
            name = controller,
            localizedName = label,
            desiredInteractionProfile = profile,
            manufacturer = "PICO",
            serialNumber = "",
            deviceInfos = new List<DeviceConfig>
            {
                new DeviceConfig { userPath = UserPaths.leftHand, characteristics = handheld | InputDeviceCharacteristics.Left },
                new DeviceConfig { userPath = UserPaths.rightHand, characteristics = handheld | InputDeviceCharacteristics.Right }
            },
            actions = new List<ActionConfig>
            {
                Action("devicePose", "Grip Pose", ActionType.Pose, "Device", Bind("/input/grip/pose")),
                Action("pointer", "Aim Pose", ActionType.Pose, "Pointer", Bind("/input/aim/pose")),
                Action("grip", "Grip", ActionType.Axis1D, "Grip", Bind("/input/squeeze/value")),
                Action("gripPressed", "Grip Press", ActionType.Binary, "GripButton", Bind("/input/squeeze/click")),
                Action("trigger", "Trigger", ActionType.Axis1D, "Trigger", Bind("/input/trigger/value")),
                Action("triggerPressed", "Trigger Press", ActionType.Binary, "TriggerButton", Bind("/input/trigger/click")),
                Action("triggerTouched", "Trigger Touch", ActionType.Binary, "TriggerTouch", Bind("/input/trigger/touch")),
                Action("thumbstick", "Thumbstick", ActionType.Axis2D, "Primary2DAxis", Bind("/input/thumbstick")),
                Action("thumbstickClicked", "Thumbstick Press", ActionType.Binary, "Primary2DAxisClick", Bind("/input/thumbstick/click")),
                Action("thumbstickTouched", "Thumbstick Touch", ActionType.Binary, "Primary2DAxisTouch", Bind("/input/thumbstick/touch")),
                Action("primaryButton", "X / A", ActionType.Binary, "PrimaryButton",
                    Bind("/input/x/click", UserPaths.leftHand), Bind("/input/a/click", UserPaths.rightHand)),
                Action("secondaryButton", "Y / B", ActionType.Binary, "SecondaryButton",
                    Bind("/input/y/click", UserPaths.leftHand), Bind("/input/b/click", UserPaths.rightHand)),
                Action("primaryTouched", "X / A Touch", ActionType.Binary, "PrimaryTouch",
                    Bind("/input/x/touch", UserPaths.leftHand), Bind("/input/a/touch", UserPaths.rightHand)),
                Action("secondaryTouched", "Y / B Touch", ActionType.Binary, "SecondaryTouch",
                    Bind("/input/y/touch", UserPaths.leftHand), Bind("/input/b/touch", UserPaths.rightHand)),
                Action("menu", "Menu", ActionType.Binary, "MenuButton", Bind("/input/menu/click", hasRightMenu ? null : UserPaths.leftHand)),
                Action("haptic", "Haptics", ActionType.Vibrate, "Haptic", Bind("/output/haptic"))
            }
        });
    }
}
