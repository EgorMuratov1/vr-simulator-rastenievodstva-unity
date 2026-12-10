using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Art = GardenUi.Art;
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
    RectTransform panel;
    Canvas canvas;
    Text hint;
    Camera viewer;
    Action<int> choose;
    bool held, hadTracking;
    Vector3 forward;

    float entrance;
    CanvasGroup opacity;

    public void Open(Action<int> onChoice)
    {
        choose = onChoice;
        var root = new GameObject("Выбор сохранения", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var surface = (RectTransform)root.transform;
        surface.sizeDelta = new Vector2(720, 500);
        surface.localScale = Vector3.one * .0014f;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 3f;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(840, 560);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        panel = GardenUi.Center(surface, "Сохранения", 720, 500);
        GardenUi.Paint(panel, Art.Frame, Color.white);
        opacity = panel.gameObject.AddComponent<CanvasGroup>();
        opacity.alpha = 0f;
        var crest = GardenUi.Picture(panel, "Эмблема", 34, 20, 45, 45, Art.Pill, GardenUi.Alpha(GardenUi.Mint, .16f));
        GardenUi.Picture(crest.transform, "Теплица", 7, 7, 31, 31, Art.Greenhouse, GardenUi.Mint);
        GardenUi.Label(panel, "Заголовок", 94, 13, 578, 58, "Выбери сохранение", 34, GardenUi.Ink, bold:true);

        for (int i = 0; i < Count; i++)
        {
            bool rehearsal = i == DemoIndex;
            bool exit = i == ExitIndex;
            float y = 250f - RowTop + i * RowStep - RowHeight * .5f;
            var row = GardenUi.Picture(panel, "Выбор " + (i + 1), 34, y, 652, RowHeight,
                rehearsal ? Art.Jade : Art.Tile, Color.white).rectTransform;
            rows[i] = GardenUi.Picture(row, "Фокус", 0, 0, 652, RowHeight, Art.Pill, GardenUi.Alpha(GardenUi.Mint, 0),
                GardenUi.CornerExtent(rehearsal ? Art.Jade : Art.Tile));
            if (exit)
                GardenUi.Picture(row, "Выход", 15, 11, 32, 32, Art.Exit, GardenUi.Secondary);
            else
            {
                var key = GardenUi.Picture(row, "Номер", 14, 8, 39, 38, Art.Pill, GardenUi.Alpha(GardenUi.Mint, .14f));
                GardenUi.Label(key.transform, "Клавиша", 0, 0, 39, 38, (i + 1).ToString(), 20, GardenUi.Mint, TextAnchor.MiddleCenter, true);
            }
            string caption = exit ? "Выход из игры" : rehearsal ? "Демо показ" : "Сохранение " + (i + 1);
            GardenUi.Label(row, "Название", 69, 0, 245, RowHeight, caption, 23, GardenUi.Ink, bold:rehearsal);
            string state = exit ? "" : rehearsal ? "Начать с готовой теплицы" : SlotLabel(i + 1);
            GardenUi.Label(row, "Состояние", 301, 0, 302, RowHeight, state, 18, GardenUi.Secondary, TextAnchor.MiddleRight);
            GardenUi.Picture(row, "Далее", 612, 14, 25, 25, rehearsal ? Art.Play : Art.Next, GardenUi.Mint);
        }
        hint = GardenUi.Label(panel, "Управление", 36, 398, 648, 84,
            "ПК  ·  мышь или 1–4     VR  ·  взгляд и A/X\nВернуться к слотам — F2 или удерживай левый стик", 18, GardenUi.Secondary);
        held = ConfirmDown();
    }

    static string SlotLabel(int slot)
    {
        string path = SaveFile.PathFor(slot);
        if (!File.Exists(path)) return "Пустой слот";
        var date = GardenClock.InMoscow(new DateTimeOffset(File.GetLastWriteTimeUtc(path)));
        return date.ToString("dd.MM.yyyy HH:mm") + " МСК";
    }

    public void ShowError(string message)
    {
        hint.color = GardenUi.Honey;
        hint.text = message;
    }

    static bool ConfirmDown()
    {
        return Button(XRNode.LeftHand) || Button(XRNode.RightHand);
    }

    static bool Button(XRNode hand) => XRDevice.GetDeviceAtXRNode(hand)
        .TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool down) && down;

    void LateUpdate()
    {
        if (choose == null) return;
        entrance = Mathf.MoveTowards(entrance, 1f, Time.unscaledDeltaTime / .18f);
        float eased = GardenUi.Ease(entrance);
        opacity.alpha = eased;
        panel.localScale = Vector3.one * Mathf.Lerp(.976f, 1f, eased);
        var surface = (RectTransform)canvas.transform;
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
                surface.localScale = Vector3.one;
            }
            hit = mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                panel, mouse.position.ReadValue(), null, out point);
        }
        else
        {
            if (canvas.renderMode != RenderMode.WorldSpace)
            {
                canvas.renderMode = RenderMode.WorldSpace;
                surface.sizeDelta = new Vector2(720, 500);
                surface.localScale = Vector3.one * .0014f;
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
            surface.SetPositionAndRotation(eye.position + forward * 1.3f, Quaternion.LookRotation(forward));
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
        for (int i = 0; i < Count; i++)
            rows[i].color = GardenUi.Alpha(GardenUi.Mint, Mathf.Lerp(rows[i].color.a, i == focus ? .24f : 0f, GardenUi.Blend));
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
        canvas.gameObject.SetActive(false);
        Destroy(canvas.gameObject);
        Destroy(this);
    }
}
