using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Встроенная модель руки поверх XR-контроллера.
/// Управление остаётся контроллерами, модель контроллера скрывается.
/// Указательный палец сгибается по курку, большой и остальные пальцы по кнопке захвата.
/// </summary>
[DefaultExecutionOrder(1000)]
public class ControllerHandVisual : MonoBehaviour
{
    [Tooltip("Смещение руки относительно контроллера (в локальных координатах контроллера).")]
    public Vector3 PositionOffset = new Vector3(0f, -0.005f, -0.05f);

    [Tooltip("Поворот руки относительно контроллера (градусы Эйлера).")]
    public Vector3 EulerOffset = new Vector3(0f, 0f, 0f);

    [Tooltip("Масштаб модели руки.")]
    public float Scale = 1f;

    [Tooltip("Скрывать модель контроллера, чтобы была видна только рука.")]
    public bool HideControllerModel = true;

    [Tooltip("Имя объекта модели контроллера, который нужно скрыть.")]
    public string ControllerModelName = "UniversalController";

    [Tooltip("Скорость сгибания пальцев.")]
    public float CurlSpeed = 8f;

    class Finger
    {
        public string Name;
        public bool UsesTrigger;
        public bool UsesTouch;
        public float[] Angles;
        public float[] Rest;
        public Transform[] Joints;
        public Quaternion[] Bind;
        public float Curl;
    }

    readonly List<Finger> fingers = new List<Finger>();
    InputDevice device;
    bool isLeft;

    void Awake()
    {
        Apply();

        isLeft = transform.parent != null && transform.parent.name.Contains("Left");
        var prefix = isLeft ? "L_" : "R_";
        var all = GetComponentsInChildren<Transform>(true);

        AddFinger(all, prefix, "Thumb", new[] { "Metacarpal", "Proximal", "Distal" }, new[] { 15f, 22f, 18f }, false, true);
        fingers[0].Rest = new[] { -15f, -20f, -10f };
        AddFinger(all, prefix, "Index", new[] { "Proximal", "Intermediate", "Distal" }, new[] { 60f, 70f, 40f }, true, false);
        AddFinger(all, prefix, "Middle", new[] { "Proximal", "Intermediate", "Distal" }, new[] { 60f, 70f, 40f }, false, false);
        AddFinger(all, prefix, "Ring", new[] { "Proximal", "Intermediate", "Distal" }, new[] { 60f, 70f, 40f }, false, false);
        AddFinger(all, prefix, "Little", new[] { "Proximal", "Intermediate", "Distal" }, new[] { 60f, 70f, 40f }, false, false);
    }

    void AddFinger(Transform[] all, string prefix, string name, string[] jointNames, float[] angles, bool usesTrigger, bool usesTouch)
    {
        var joints = new List<Transform>();
        var jointAngles = new List<float>();
        for (int j = 0; j < jointNames.Length; j++)
        {
            var bone = System.Array.Find(all, t => t.name == prefix + name + jointNames[j]);
            if (bone != null)
            {
                joints.Add(bone);
                jointAngles.Add(angles[j]);
            }
        }

        var finger = new Finger
        {
            Name = name,
            UsesTrigger = usesTrigger,
            UsesTouch = usesTouch,
            Joints = joints.ToArray(),
            Angles = jointAngles.ToArray(),
        };
        finger.Rest = new float[finger.Joints.Length];
        finger.Bind = new Quaternion[finger.Joints.Length];
        for (int j = 0; j < finger.Joints.Length; j++)
            finger.Bind[j] = finger.Joints[j].localRotation;

        fingers.Add(finger);
    }

    void Update()
    {
        if (!device.isValid)
            device = InputDevices.GetDeviceAtXRNode(isLeft ? XRNode.LeftHand : XRNode.RightHand);

        float grip = 0f;
        float trigger = 0f;
        float touch = 0f;
        if (device.isValid)
        {
            device.TryGetFeatureValue(CommonUsages.grip, out grip);
            device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
            device.TryGetFeatureValue(CommonUsages.primaryTouch, out bool primary);
            device.TryGetFeatureValue(CommonUsages.secondaryTouch, out bool secondary);
            device.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out bool stick);
            touch = primary || secondary || stick ? 1f : 0f;
        }

        foreach (var finger in fingers)
        {
            float target = finger.UsesTouch ? touch : finger.UsesTrigger ? trigger : grip;
            finger.Curl = Mathf.MoveTowards(finger.Curl, target, Time.deltaTime * CurlSpeed);

            for (int j = 0; j < finger.Joints.Length; j++)
                finger.Joints[j].localRotation = finger.Bind[j] * Quaternion.Euler(Mathf.Lerp(finger.Rest[j], finger.Angles[j], finger.Curl), 0f, 0f);
        }
    }

    void OnValidate()
    {
        if (Application.isPlaying)
            Apply();
    }

    public void Apply()
    {
        transform.localPosition = PositionOffset;
        transform.localRotation = Quaternion.Euler(EulerOffset);
        transform.localScale = Vector3.one * Scale;

        if (!HideControllerModel)
            return;

        var model = FindDeep(transform.parent, ControllerModelName);
        if (model != null && model.gameObject.activeSelf)
            model.gameObject.SetActive(false);
    }

    static Transform FindDeep(Transform root, string objectName)
    {
        if (root == null)
            return null;

        if (root.name == objectName)
            return root;

        foreach (Transform child in root)
        {
            var found = FindDeep(child, objectName);
            if (found != null)
                return found;
        }

        return null;
    }
}
