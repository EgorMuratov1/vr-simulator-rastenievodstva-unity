using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using XRDevices = UnityEngine.XR.InputDevices;

[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class EnvironmentDebugMenu : MonoBehaviour
{
    enum Control { None, Follow, Hour, Season, Weather, Reset, Close }
    const float TrackLeft = -244f, TrackRight = 244f;
    static readonly Color Panel = new Color32(34, 48, 39, 255);
    static readonly Color Row = new Color32(55, 73, 59, 255);
    static readonly Color Accent = new Color32(247, 199, 107, 255);
    static EnvironmentDebugMenu openMenu;
    static int dismissedFrame = -1;
    internal static bool BlocksWorldInput => openMenu != null || Time.frameCount == dismissedFrame;

    GardenClock clock;
    Camera eye;
    Canvas canvas;
    RectTransform board, cursor, trackKnob, trackFill, switchKnob;
    Text hourLabel, seasonLabel, weatherLabel, followLabel;
    Text hint;
    int displayedHour = -1;
    bool displayedFollow;
    GardenSeasons.Season displayedSeason;
    GardenWeather displayedWeather;
    Font font;
    XRBaseInputInteractor rightRay;
    bool previousMenu, previousSelect, dragging, stereo;

    void Awake() => clock = GetComponent<GardenClock>();

    void Update()
    {
        var device = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool menu = Read(device, UnityEngine.XR.CommonUsages.menuButton)
            || Read(device, UnityEngine.XR.CommonUsages.primary2DAxisClick);
        var keyboard = Keyboard.current;
        bool toggle = (menu && !previousMenu) || (keyboard != null && keyboard.f3Key.wasPressedThisFrame);
        previousMenu = menu;
        if (toggle)
        {
            if (openMenu == this) Close();
            else Open();
            return;
        }
        if (openMenu != this) return;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) { Close(); return; }
        var mouse = Mouse.current;
        bool select = stereo ? Read(device, UnityEngine.XR.CommonUsages.primaryButton)
            : mouse != null && mouse.leftButton.isPressed;
        bool pressed = select && !previousSelect;
        previousSelect = select;
        if (!select) dragging = false;

        if (TryPointer(out var point))
        {
            bool inside = board.rect.Contains(point);
            cursor.gameObject.SetActive(stereo && inside);
            cursor.anchoredPosition = point;
            if (pressed && inside) Activate(Hit(point), point.x);
            if (dragging && select) SetHour(point.x);
        }
        else cursor.gameObject.SetActive(false);
        if (openMenu == this) RefreshLabels();
    }

    static bool Read(UnityEngine.XR.InputDevice device, InputFeatureUsage<bool> usage)
        => device.isValid && device.TryGetFeatureValue(usage, out bool value) && value;

    void Open()
    {
        eye = Camera.main;
        if (eye == null) return;
        stereo = eye.stereoEnabled || XRSettings.isDeviceActive;
        if (canvas == null) Build();
        canvas.renderMode = stereo ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = stereo ? eye : null;
        canvas.gameObject.SetActive(true);
        if (stereo)
        {
            var rect = (RectTransform)canvas.transform;
            rect.sizeDelta = board.sizeDelta;
            rect.localScale = Vector3.one * .00128f;
            Vector3 facing = eye.transform.forward;
            rect.SetPositionAndRotation(eye.transform.position + facing * .95f,
                Quaternion.LookRotation(facing, eye.transform.up));
            rightRay = HarvestInput.FindPointer(InteractorHandedness.Right);
        }
        else
        {
            canvas.sortingOrder = 500;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(930f, 610f);
            scaler.matchWidthOrHeight = .5f;
        }
        hint.text = stereo ? "Наведи правую руку и нажми A" : "Выбор мышью   ·   F3 — закрыть";
        previousSelect = stereo ? Read(XRDevices.GetDeviceAtXRNode(XRNode.RightHand), UnityEngine.XR.CommonUsages.primaryButton)
            : Mouse.current != null && Mouse.current.leftButton.isPressed;
        openMenu = this;
        cursor.gameObject.SetActive(false);
        RefreshLabels();
    }

    void Close()
    {
        dragging = false;
        if (openMenu == this)
        {
            openMenu = null;
            dismissedFrame = Time.frameCount;
        }
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    void OnDisable() => Close();

    bool TryPointer(out Vector2 point)
    {
        point = default;
        if (!stereo)
            return Mouse.current != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                board, Mouse.current.position.ReadValue(), null, out point);
        var origin = HarvestInput.AimOrigin(rightRay);
        if (origin == null) origin = eye.transform;
        var ray = new Ray(origin.position, origin.forward);
        var plane = new Plane(board.forward, board.position);
        if (!plane.Raycast(ray, out float distance)) return false;
        point = board.InverseTransformPoint(ray.GetPoint(distance));
        return true;
    }

    static Control Hit(Vector2 point)
    {
        if (Mathf.Abs(point.x) > 270f) return Control.None;
        if (point.y >= 161f && point.x >= 201f) return Control.Close;
        if (Mathf.Abs(point.y - 118f) <= 24f) return Control.Follow;
        if (point.y >= 7f && point.y <= 84f) return Control.Hour;
        if (Mathf.Abs(point.y + 26f) <= 24f) return Control.Season;
        if (Mathf.Abs(point.y + 82f) <= 24f) return Control.Weather;
        if (Mathf.Abs(point.y + 151f) <= 22f) return Control.Reset;
        return Control.None;
    }

    void Activate(Control control, float x)
    {
        switch (control)
        {
            case Control.Follow: clock.SetFollowRealTime(!clock.FollowRealTime); break;
            case Control.Hour: dragging = true; SetHour(x); break;
            case Control.Season: clock.NextSeason(); break;
            case Control.Weather: clock.NextWeather(); break;
            case Control.Reset: clock.RestoreMoscow(); break;
            case Control.Close: Close(); break;
        }
    }

    void SetHour(float x) => clock.SetHour(Mathf.RoundToInt(Mathf.InverseLerp(TrackLeft, TrackRight, x) * 23f));

    void RefreshLabels()
    {
        int hour = clock.Hour;
        if (hour == displayedHour && displayedFollow == clock.FollowRealTime
            && displayedSeason == clock.Season && displayedWeather == clock.Weather) return;
        displayedHour = hour;
        displayedFollow = clock.FollowRealTime;
        displayedSeason = clock.Season;
        displayedWeather = clock.Weather;
        hourLabel.text = hour.ToString("00") + ":00";
        followLabel.text = clock.FollowRealTime ? "Вкл" : "Выкл";
        switchKnob.anchoredPosition = new Vector2(clock.FollowRealTime ? 244f : 218f, 118f);
        seasonLabel.text = GardenSeasons.Label(clock.Season) + "   ›";
        weatherLabel.text = GardenPrecipitation.Label(clock.Weather) + "   ›";
        float x = Mathf.Lerp(TrackLeft, TrackRight, hour / 23f);
        trackKnob.anchoredPosition = new Vector2(x, 26);
        trackFill.anchoredPosition = new Vector2((TrackLeft + x) * .5f, 26);
        trackFill.sizeDelta = new Vector2(x - TrackLeft, 5);
    }

    void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var root = new GameObject("Меню окружения", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        board = Box(root.transform, "Панель", 0, 0, 584, 436, Panel);
        Label("Окружение", -86, 180, 330, 44, 30);
        Box(board, "Закрыть", 237, 181, 63, 35, Row);
        Label("×", 237, 181, 63, 36, 27, TextAnchor.MiddleCenter);

        Box(board, "Реальное время", 0, 118, 540, 48, Row);
        Label("Следовать реальному времени", -72, 118, 348, 42, 21);
        followLabel = Label("", 161, 118, 64, 40, 19, TextAnchor.MiddleRight);
        Box(board, "Переключатель", 231, 118, 53, 14, Panel);
        switchKnob = Box(board, "Бегунок режима", 244, 118, 18, 22, Accent);

        Box(board, "Время", 0, 46, 540, 77, Row);
        Label("Час суток", -105, 61, 280, 34, 21);
        hourLabel = Label("", 190, 61, 112, 34, 22, TextAnchor.MiddleRight);
        Box(board, "Шкала 0–23", 0, 26, TrackRight - TrackLeft, 5, Panel);
        trackFill = Box(board, "Выбранный час", 0, 26, 1, 5, Accent);
        trackKnob = Box(board, "Бегунок часа", 0, 26, 13, 20, Accent);

        seasonLabel = CycleRow("Время года", -26);
        weatherLabel = CycleRow("Погода", -82);
        Box(board, "Сброс", 0, -151, 540, 44, Row);
        Label("Вернуть настройки Москвы", 0, -151, 500, 42, 20, TextAnchor.MiddleCenter);
        hint = Label("", 0, -194, 535, 27, 16, TextAnchor.MiddleCenter);
        cursor = Box(board, "Указатель", 0, 0, 9, 9, Color.white);
    }

    Text CycleRow(string title, float y)
    {
        Box(board, title, 0, y, 540, 48, Row);
        Label(title, -125, y, 240, 42, 21);
        return Label("", 128, y, 239, 42, 22, TextAnchor.MiddleRight);
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var rect = Rect(parent, name, x, y, w, h);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    Text Label(string value, float x, float y, float w, float h, int size,
        TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var rect = Rect(board, value.Length > 0 ? value : "Значение", x, y, w, h);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = alignment;
        label.color = Color.white;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }
}
