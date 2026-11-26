using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRDevice = UnityEngine.XR.InputDevices;

// A world-space menu also visible in the Game window. Keyboard selection does not need a headset.
public sealed class SaveSelection : MonoBehaviour
{
    const int DemoIndex = GameSaver.SlotCount;
    const int ExitIndex = DemoIndex + 1;
    const int Count = ExitIndex + 1;
    const float RowTop = 139f, RowStep = 62f, RowHeight = 54f;
    readonly Image[] rows = new Image[Count];
    readonly Color wood = new Color(.33f, .21f, .13f);
    readonly Color selected = new Color(.44f, .34f, .13f);
    readonly Color cream = new Color(1f, .94f, .79f);
    readonly Color demo = new Color(.18f, .33f, .23f);
    RectTransform panel;
    Canvas canvas;
    Text hint;
    Font font;
    Camera viewer;
    Action<int> choose;
    bool held, hadTracking;
    Vector3 forward;

    public void Open(Action<int> onChoice)
    {
        choose = onChoice;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var board = new GameObject("Выбор сохранения", typeof(RectTransform), typeof(Canvas), typeof(Image));
        panel = (RectTransform)board.transform;
        panel.sizeDelta = new Vector2(720, 500);
        panel.localScale = Vector3.one * .0014f;
        canvas = board.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var scaler = board.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(720, 500);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        scaler.dynamicPixelsPerUnit = 1f;
        board.GetComponent<Image>().color = new Color(.14f, .105f, .075f);
        Label(panel, "Выбери сохранение", 39, 201, 62);
        for (int i = 0; i < Count; i++)
        {
            var row = new GameObject("Выбор " + (i + 1), typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)row.transform;
            rect.SetParent(panel, false);
            rect.sizeDelta = new Vector2(652, RowHeight);
            rect.anchoredPosition = new Vector2(0, RowTop - i * RowStep);
            bool rehearsal = i == DemoIndex;
            rows[i] = row.GetComponent<Image>();
            rows[i].color = rehearsal ? demo : wood;
            string caption = i == ExitIndex ? "Выход из игры" : rehearsal ? "4   Демо показ · с начала" : (i + 1) + "   " + SlotLabel(i + 1);
            Label(rect, caption, 25, 0, RowHeight);
        }
        hint = Label(panel, "ПК: мышь, 1–4 или Esc для выхода    ·    VR: взгляд и A/X\nВернуться сюда: F2 или удерживай меню левого контроллера", 18, -187, 76);
        held = ConfirmDown();
    }

    static string SlotLabel(int slot)
    {
        string path = SaveFile.PathFor(slot);
        if (!File.Exists(path)) return "Пустой слот · новая игра";
        var date = GardenClock.InMoscow(new DateTimeOffset(File.GetLastWriteTimeUtc(path)));
        return "Продолжить · " + date.ToString("dd.MM.yyyy HH:mm") + " МСК";
    }

    Text Label(RectTransform parent, string caption, int size, float y, float height)
    {
        var go = new GameObject("Надпись", typeof(RectTransform), typeof(Text));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(685, height);
        rect.anchoredPosition = new Vector2(0, y);
        var text = go.GetComponent<Text>();
        text.font = font;
        text.fontSize = size;
        text.color = cream;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.text = caption;
        return text;
    }

    public void ShowError(string message) => hint.text = message;

    static bool ConfirmDown()
    {
        return Button(XRNode.LeftHand) || Button(XRNode.RightHand);
    }

    static bool Button(XRNode hand) => XRDevice.GetDeviceAtXRNode(hand)
        .TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool down) && down;

    void LateUpdate()
    {
        if (choose == null) return;
        var keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.escapeKey.wasPressedThisFrame) { Quit(); return; }
            if (keys.digit1Key.wasPressedThisFrame) { choose(1); return; }
            if (keys.digit2Key.wasPressedThisFrame) { choose(2); return; }
            if (keys.digit3Key.wasPressedThisFrame) { choose(3); return; }
            if (keys.digit4Key.wasPressedThisFrame) { choose(4); return; }
        }
        if (viewer == null) viewer = Camera.main;
        var mouse = Mouse.current;
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;
        bool stereo = viewer != null && viewer.stereoEnabled;
        Vector2 point = default;
        bool hit;
        if (!stereo)
        {
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                panel.localScale = Vector3.one;
            }
            hit = mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                panel, mouse.position.ReadValue(), null, out point);
        }
        else
        {
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                panel.sizeDelta = new Vector2(720, 500);
                panel.localScale = Vector3.one * .0014f;
                forward = Vector3.zero;
            }
            var eye = viewer.transform;
            bool tracked = XRDevice.GetDeviceAtXRNode(XRNode.Head)
                .TryGetFeatureValue(UnityEngine.XR.CommonUsages.isTracked, out bool tracking) && tracking;
            if (forward == Vector3.zero || (tracked && !hadTracking))
            {
                forward = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
                if (forward == Vector3.zero) forward = Vector3.forward;
            }
            hadTracking = tracked;
            panel.SetPositionAndRotation(eye.position + forward * 1.3f, Quaternion.LookRotation(forward));
            var gaze = new Ray(eye.position, eye.forward);
            Ray ray = mouse != null && (!tracked || click) ? viewer.ScreenPointToRay(mouse.position.ReadValue()) : gaze;
            hit = new Plane(forward, panel.position).Raycast(ray, out float distance);
            if (hit) point = panel.InverseTransformPoint(ray.GetPoint(distance));
        }
        int focus = -1;
        if (hit)
        {
            int row = Mathf.RoundToInt((RowTop - point.y) / RowStep);
            if (row >= 0 && row < Count && Mathf.Abs(point.x) <= 326 && Mathf.Abs(point.y - RowTop + row * RowStep) <= RowHeight * .5f)
                focus = row;
        }
        for (int i = 0; i < Count; i++) rows[i].color = i == focus ? selected : i == DemoIndex ? demo : wood;
        bool down = ConfirmDown();
        bool confirm = click || (down && !held);
        held = down;
        if (!confirm || focus < 0) return;
        if (focus == ExitIndex) Quit();
        else choose(focus + 1);
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Close()
    {
        choose = null;
        panel.gameObject.SetActive(false);
        Destroy(panel.gameObject);
        Destroy(this);
    }
}
