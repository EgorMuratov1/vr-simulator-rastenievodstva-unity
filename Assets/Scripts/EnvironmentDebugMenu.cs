using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Art = GardenUi.Art;
using XRDevices = UnityEngine.XR.InputDevices;

[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class EnvironmentDebugMenu : MonoBehaviour
{
    enum Control
    {
        None, Follow, Time, Season, Weather, Reset, Close, EarlierMinute, LaterMinute,
        OverviewTab, SeedTab, PreviousSeeds, NextSeeds, Seed1, Seed2, Seed3, Seed4, Seed5, Seed6,
        ComfortTab, Sitting, Standing, Measure, Lower, Higher
    }
    const int SeedsPerPage = 6;
    const float Width = 888f, Height = 554f, TrackStart = 20f, TrackEnd = 432f;
    static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
    static EnvironmentDebugMenu openMenu;
    static int dismissedFrame = -1;
    internal static bool BlocksWorldInput => openMenu != null || Time.frameCount == dismissedFrame;

    GardenClock clock;
    GardenManager garden;
    Camera eye;
    XRBaseInputInteractor rightRay, leftRay;
    float nextPointerSearch;
    Canvas canvas;
    CanvasGroup opacity;
    RectTransform board, overview, seedPage, cursor, leftCursor, knob, fill, switchKnob;
    readonly Text[] seedNames = new Text[SeedsPerPage], seedDetails = new Text[SeedsPerPage];
    readonly RawImage[] seedPictures = new RawImage[SeedsPerPage];
    Text pageLabel, seedFeedback;
    int seedPageIndex;
    Control currentTab;
    GardenWorkHeight workHeight;
    RectTransform comfortPage;
    Text heightValue, heightMessage;
    bool measuring, waitForRelease, leftSelect, leftDragging;
    Image modeTrack, phaseIcon, weatherIcon;
    Text timeText, dateText, phaseText, sliderTimeText, seasonText, weatherText, weatherSource, hint;
    readonly Text[] amounts = new Text[4];
    readonly long[] shownAmounts = new long[4];
    readonly Image[] highlights = new Image[(int)Control.Higher + 1];
    readonly float[] press = new float[(int)Control.Higher + 1];
    Control hover, leftHover;
    bool stereo, previousMenu, previousSelect, dragging, closing;
    float visibility, switchPosition, sliderPosition;
    float pointerTimeTarget, filteredPointerTime;
    long shownMinute = -1;
    int shownSeason = -1, shownWeather = -1;

    void Awake()
    {
        clock = GetComponent<GardenClock>();
        garden = GetComponent<GardenManager>();
        workHeight = new GardenWorkHeight(gameObject.scene);
    }

    void Update()
    {
        if (!workHeight.Applied && XRSettings.isDeviceActive) workHeight.Apply();
        var device = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
        var keyboard = Keyboard.current;
        bool menu = Read(device, UnityEngine.XR.CommonUsages.menuButton) ||
            Read(device, UnityEngine.XR.CommonUsages.primary2DAxisClick);
        bool toggle = (menu && !previousMenu) || (keyboard != null && keyboard.f3Key.wasPressedThisFrame);
        previousMenu = menu;
        if (toggle)
        {
            if (openMenu == this && !closing) Close();
            else Open();
        }
        if (openMenu != this) return;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        visibility = Mathf.MoveTowards(visibility, closing ? 0f : 1f, Time.unscaledDeltaTime / .19f);
        float eased = GardenUi.Ease(visibility);
        opacity.alpha = eased;
        board.localScale = Vector3.one * Mathf.Lerp(.976f, 1f, eased);
        board.anchoredPosition = new Vector2(0, -9f * (1f - eased));
        if (closing && visibility == 0f) { FinishClose(); return; }

        if (stereo && Time.unscaledTime >= nextPointerSearch)
        {
            if (HarvestInput.AimOrigin(rightRay) == null) rightRay = HarvestInput.FindPointer(InteractorHandedness.Right);
            if (HarvestInput.AimOrigin(leftRay) == null) leftRay = HarvestInput.FindPointer(InteractorHandedness.Left);
            nextPointerSearch = Time.unscaledTime + 1f;
        }
        bool select = stereo ? Read(device, UnityEngine.XR.CommonUsages.primaryButton) :
            Mouse.current != null && Mouse.current.leftButton.isPressed;
        bool leftDown = stereo && Read(XRDevices.GetDeviceAtXRNode(XRNode.LeftHand), UnityEngine.XR.CommonUsages.primaryButton);
        if (measuring)
        {
            CaptureHeight(select, leftDown);
            previousSelect = select;
            leftSelect = leftDown;
        }
        else
        {
            hover = HandlePointer(rightRay, cursor, select, ref previousSelect, false);
            leftHover = stereo && !measuring ? HandlePointer(leftRay, leftCursor, leftDown, ref leftSelect, true) : Control.None;
        }
        Refresh(false);
        AnimateControls();
    }

    Control HandlePointer(XRBaseInputInteractor pointer, RectTransform dot, bool select, ref bool held, bool left)
    {
        bool pressed = select && !held;
        held = select;
        bool ownsDrag = dragging && left == leftDragging;
        if (ownsDrag && !select)
        {
            SetNormalizedTime(pointerTimeTarget);
            dragging = false;
        }
        Control target = Control.None;
        bool inside = false;
        if (!closing && TryPointer(pointer, left, out var point))
        {
            inside = board.rect.Contains(point);
            if (inside)
            {
                dot.anchoredPosition = point;
                target = Hit(point);
                if (pressed && (!dragging || ownsDrag))
                {
                    if (target == Control.Time) leftDragging = left;
                    Activate(target);
                }
            }
            if (dragging && left == leftDragging && select) ScrubTime(point, pressed);
        }
        bool visible = stereo && inside;
        if (dot.gameObject.activeSelf != visible) dot.gameObject.SetActive(visible);
        return target;
    }

    static bool Read(UnityEngine.XR.InputDevice device, InputFeatureUsage<bool> usage)
        => device.isValid && device.TryGetFeatureValue(usage, out bool value) && value;

    void Open()
    {
        eye = Camera.main;
        if (eye == null) return;
        bool first = openMenu != this;
        stereo = eye.stereoEnabled || XRSettings.isDeviceActive;
        if (stereo && !workHeight.Applied) workHeight.Apply();
        if (canvas == null) Build();
        canvas.gameObject.SetActive(true);
        canvas.renderMode = stereo ? RenderMode.WorldSpace : RenderMode.ScreenSpaceOverlay;
        canvas.worldCamera = stereo ? eye : null;
        canvas.sortingOrder = 500;
        var root = (RectTransform)canvas.transform;
        if (stereo)
        {
            root.sizeDelta = new Vector2(Width, Height);
            root.localScale = Vector3.one * .00114f;
            Vector3 facing = eye.transform.forward;
            root.SetPositionAndRotation(eye.transform.position + facing * 1.18f,
                Quaternion.LookRotation(facing, eye.transform.up));
            rightRay = HarvestInput.FindPointer(InteractorHandedness.Right);
            leftRay = HarvestInput.FindPointer(InteractorHandedness.Left);
            nextPointerSearch = Time.unscaledTime + 1f;
        }
        else root.localScale = Vector3.one;
        hint.text = stereo ? "A / X — выбрать     ·     правый стик — закрыть" : "Мышь — выбрать     ·     F3 / Esc — закрыть";
        previousSelect = stereo ? Read(XRDevices.GetDeviceAtXRNode(XRNode.RightHand), UnityEngine.XR.CommonUsages.primaryButton) :
            Mouse.current != null && Mouse.current.leftButton.isPressed;
        leftSelect = stereo && Read(XRDevices.GetDeviceAtXRNode(XRNode.LeftHand), UnityEngine.XR.CommonUsages.primaryButton);
        if (first) visibility = 0f;
        closing = dragging = false;
        hover = leftHover = Control.None;
        openMenu = this;
        opacity.alpha = GardenUi.Ease(visibility);
        cursor.gameObject.SetActive(false);
        leftCursor.gameObject.SetActive(false);
        Refresh(true);
    }

    void Close()
    {
        CancelMeasurement();
        closing = true;
        dragging = false;
    }

    void FinishClose()
    {
        dragging = closing = false;
        CancelMeasurement();
        if (openMenu == this) { openMenu = null; dismissedFrame = Time.frameCount; }
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    void OnDisable() => FinishClose();

    bool TryPointer(XRBaseInputInteractor pointer, bool left, out Vector2 point)
    {
        point = default;
        if (!stereo)
            return Mouse.current != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                board, Mouse.current.position.ReadValue(), null, out point);
        var origin = HarvestInput.AimOrigin(pointer);
        if (origin == null)
        {
            if (left || HarvestInput.AimOrigin(leftRay) != null) return false;
            origin = eye.transform;
        }
        var ray = new Ray(origin.position, origin.forward);
        if (!new Plane(board.forward, board.position).Raycast(ray, out float distance)) return false;
        point = board.InverseTransformPoint(ray.GetPoint(distance));
        return true;
    }

    Control Hit(Vector2 point)
    {
        Vector3 world = board.TransformPoint(point);
        // The minute buttons sit inside the track row and take priority over it.
        for (int i = highlights.Length - 1; i > 0; i--)
        {
            if (!highlights[i].isActiveAndEnabled) continue;
            var rect = highlights[i].rectTransform;
            if (rect.rect.Contains(rect.InverseTransformPoint(world))) return (Control)i;
        }
        return Control.None;
    }

    void Activate(Control control)
    {
        if (control == Control.None) return;
        press[(int)control] = 1f;
        if (control >= Control.Seed1 && control <= Control.Seed6)
        {
            int index = seedPageIndex * SeedsPerPage + (int)control - (int)Control.Seed1;
            if (index >= CropCatalog.All.Length || ShopBoard.Instance == null) return;
            var packet = ShopBoard.Instance.SpawnPacket(CropCatalog.All[index].Name, true);
            seedFeedback.text = "На полке магазина: " + packet.CropName;
            GreenhouseAudio.Play("Paper", packet.transform.position, .25f);
            GameSaver.RequestSave();
            return;
        }
        switch (control)
        {
            case Control.OverviewTab:
            case Control.SeedTab:
            case Control.ComfortTab: SelectTab(control); break;
            case Control.Sitting:
            case Control.Standing:
                if (!CanChangeHeight()) break;
                workHeight.Select(control == Control.Sitting);
                ShowHeight("Высоту можно изменить независимо для каждого режима.");
                break;
            case Control.Measure:
                if (!stereo) { ShowHeight("Для замера нужен VR-контроллер. На ПК используй кнопки ниже."); break; }
                if (!CanChangeHeight()) break;
                measuring = waitForRelease = true;
                ShowHeight("Держи руку на уровне почвы. Отпусти кнопку и нажми A или X этой рукой.");
                break;
            case Control.Lower:
            case Control.Higher:
                if (!CanChangeHeight()) break;
                workHeight.SetHeight(workHeight.Height + (control == Control.Higher ? .05f : -.05f));
                ShowHeight("Настройка сохранена.");
                break;
            case Control.PreviousSeeds: SetSeedPage(seedPageIndex - 1); break;
            case Control.NextSeeds: SetSeedPage(seedPageIndex + 1); break;
            case Control.Follow: clock.SetFollowRealTime(!clock.FollowRealTime); break;
            case Control.Time: dragging = true; break;
            case Control.EarlierMinute: clock.SetMinuteOfDay(clock.MinuteOfDay - 1); break;
            case Control.LaterMinute: clock.SetMinuteOfDay(clock.MinuteOfDay + 1); break;
            case Control.Season: clock.NextSeason(); break;
            case Control.Weather: clock.NextWeather(); break;
            case Control.Reset: clock.RestoreMoscow(); break;
            case Control.Close: Close(); break;
        }
    }

    void ScrubTime(Vector2 point, bool pressed)
    {
        var row = highlights[(int)Control.Time].rectTransform;
        float x = row.InverseTransformPoint(board.TransformPoint(point)).x;
        pointerTimeTarget = Mathf.InverseLerp(TrackStart, TrackEnd, x);
        if (pressed || pointerTimeTarget <= 0f || pointerTimeTarget >= 1f)
            filteredPointerTime = pointerTimeTarget;
        else
            filteredPointerTime = Mathf.Lerp(filteredPointerTime, pointerTimeTarget,
                1f - Mathf.Exp(-36f * Time.unscaledDeltaTime));
        SetNormalizedTime(filteredPointerTime);
    }

    void SetNormalizedTime(float position)
        => clock.SetMinuteOfDay(Mathf.RoundToInt(position * GardenClock.LastMinuteOfDay));

    void Refresh(bool first)
    {
        var time = clock.DisplayTime;
        long minute = time.Ticks / System.TimeSpan.TicksPerMinute;
        if (first || shownMinute != minute)
        {
            timeText.text = time.ToString("HH:mm", CultureInfo.InvariantCulture);
            sliderTimeText.text = timeText.text;
        }
        if (first || shownMinute / 1440 != minute / 1440)
        {
            string date = time.ToString("dddd, d MMMM", Russian);
            dateText.text = char.ToUpper(date[0], Russian) + date.Substring(1);
        }
        if (first || shownMinute / 60 != minute / 60 || shownSeason != (int)clock.Season)
        {
            shownSeason = (int)clock.Season;
            string phase = GardenClock.Phase(time.Hour);
            seasonText.text = GardenSeasons.Label(clock.Season);
            phaseText.text = seasonText.text + "   ·   " + phase + "   ·   МСК";
            Art icon = phase == "Ночь" ? Art.Moon : phase == "День" ? Art.Sun : Art.Horizon;
            phaseIcon.sprite = GardenUi.SpriteFor(icon);
        }
        shownMinute = minute;
        if (first || shownWeather != (int)clock.Weather)
        {
            shownWeather = (int)clock.Weather;
            weatherText.text = GardenPrecipitation.Label(clock.Weather);
            weatherIcon.sprite = GardenUi.SpriteFor(clock.Weather == GardenWeather.Snow ? Art.Snow :
                clock.Weather == GardenWeather.Rain ? Art.Rain : Art.Sun);
        }
        if (weatherSource.text != clock.WeatherCaption) weatherSource.text = clock.WeatherCaption;
        ShowAmount(0, garden.Coins, first);
        ShowAmount(1, garden.Crystals, first);
        ShowAmount(2, garden.Collected, first);
        ShowAmount(3, garden.Sold, first);
        if (first)
        {
            switchPosition = clock.FollowRealTime ? 1f : 0f;
            sliderPosition = clock.MinuteOfDay / (float)GardenClock.LastMinuteOfDay;
        }
    }

    void ShowAmount(int index, long value, bool first)
    {
        if (!first && shownAmounts[index] == value) return;
        shownAmounts[index] = value;
        amounts[index].text = value.ToString("N0", Russian);
        if (!first) amounts[index].color = GardenUi.Mint;
    }

    void AnimateControls()
    {
        float blend = GardenUi.Blend;
        for (int i = 1; i < highlights.Length; i++)
        {
            press[i] = Mathf.MoveTowards(press[i], 0f, Time.unscaledDeltaTime * 3.8f);
            bool selectedTab = i == (int)currentTab || i == (int)(workHeight.Seated ? Control.Sitting : Control.Standing);
            float alpha = (selectedTab ? .23f : 0f) + (i == (int)hover || i == (int)leftHover ? .14f : 0f) + .27f * press[i];
            var layer = highlights[i];
            layer.color = GardenUi.Alpha(GardenUi.Mint, Mathf.Lerp(layer.color.a, alpha, blend));
        }
        foreach (var amount in amounts)
            if (amount.color != GardenUi.Ink) amount.color = Color.Lerp(amount.color, GardenUi.Ink, blend);

        switchPosition = Mathf.Lerp(switchPosition, clock.FollowRealTime ? 1f : 0f, blend);
        modeTrack.color = Color.Lerp(new Color32(92,112,118,255), GardenUi.Mint, switchPosition);
        switchKnob.anchoredPosition = new Vector2(Mathf.Lerp(4, 30, switchPosition), -4f);
        float target = dragging ? filteredPointerTime : clock.MinuteOfDay / (float)GardenClock.LastMinuteOfDay;
        sliderPosition = Mathf.Lerp(sliderPosition, target, 1f - Mathf.Exp(-44f * Time.unscaledDeltaTime));
        float width = (TrackEnd - TrackStart) * sliderPosition;
        fill.sizeDelta = new Vector2(width, 6);
        knob.anchoredPosition = new Vector2(TrackStart + width - 10, -43f);
    }

    void Build()
    {
        var root = new GameObject("Меню отладки", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 3f;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1000, 616);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        board = GardenUi.Center((RectTransform)root.transform, "Отладка", Width, Height);
        GardenUi.Paint(board, Art.Frame, Color.white);
        opacity = board.gameObject.AddComponent<CanvasGroup>();

        var crest = GardenUi.Picture(board, "Эмблема", 28, 22, 52, 52, Art.Pill, GardenUi.Alpha(GardenUi.Mint, .16f));
        GardenUi.Picture(crest.transform, "Теплица", 9, 9, 34, 34, Art.Greenhouse, GardenUi.Mint);
        GardenUi.Label(board, "Заголовок", 94, 20, 224, 55, "Настройки", 34, GardenUi.Ink, bold:true);
        LabeledButton(board, Control.OverviewTab, 311, 24, 172, 48, "Окружение");
        LabeledButton(board, Control.SeedTab, 492, 24, 133, 48, "Семена");
        LabeledButton(board, Control.ComfortTab, 634, 24, 158, 48, "Высота");
        var close = Button(board, Control.Close, 810, 22, 50, 50);
        GardenUi.Picture(close, "Крестик", 11, 11, 28, 28, Art.Close, GardenUi.Ink);

        overview = GardenUi.Rect(board, "Вкладка окружения", 0, 0, Width, Height);
        var clockCard = GardenUi.Picture(overview, "Московское время", 28, 90, 340, 170, Art.Jade, Color.white).rectTransform;
        dateText = GardenUi.Label(clockCard, "Дата", 20, 13, 305, 32, "", 20, GardenUi.Secondary);
        timeText = GardenUi.Label(clockCard, "Время", 17, 43, 233, 81, "", 65, GardenUi.Ink, bold:true);
        phaseIcon = GardenUi.Picture(clockCard, "Фаза суток", 252, 50, 68, 68, Art.Sun, GardenUi.Honey);
        phaseText = GardenUi.Label(clockCard, "Сезон и время суток", 21, 127, 299, 29, "", 19, GardenUi.Secondary);

        Metric(0, 28, 272, "Монеты", Art.Coin, GardenUi.Honey);
        Metric(1, 204, 272, "Кристаллы", Art.Gem, GardenUi.Lilac);
        Metric(2, 28, 385, "Собрано", Art.Basket, GardenUi.Mint);
        Metric(3, 204, 385, "Продано", Art.Scales, GardenUi.Sky);

        var env = GardenUi.Picture(overview, "Настройки окружения", 384, 90, 476, 396, Art.Tile, Color.white).rectTransform;
        GardenUi.Label(env, "Раздел", 20, 12, 432, 40, "Окружение", 29, GardenUi.Ink, bold:true);
        var mode = Button(env, Control.Follow, 12, 60, 452, 56);
        GardenUi.Label(mode, "Режим времени", 14, 3, 340, 50, "Следовать реальному времени", 21, GardenUi.Ink);
        modeTrack = GardenUi.Picture(mode, "Переключатель", 380, 11, 60, 34, Art.Pill, GardenUi.Mint);
        switchKnob = GardenUi.Picture(modeTrack.transform, "Положение", 4, 4, 26, 26, Art.Pill, GardenUi.Ink).rectTransform;
        var timeRow = Button(env, Control.Time, 12, 124, 452, 101);
        GardenUi.Label(timeRow, "Параметр", 14, 2, 198, 40, "Время", 21, GardenUi.Ink);
        var earlier = Button(timeRow, Control.EarlierMinute, 253, 2, 44, 38);
        GardenUi.Label(earlier, "На минуту раньше", 0, 0, 44, 38, "−", 25, GardenUi.Ink, TextAnchor.MiddleCenter);
        sliderTimeText = GardenUi.Label(timeRow, "Выбранное время", 299, 2, 93, 38, "", 23, GardenUi.Mint, TextAnchor.MiddleCenter, true);
        var later = Button(timeRow, Control.LaterMinute, 395, 2, 44, 38);
        GardenUi.Label(later, "На минуту позже", 0, 0, 44, 38, "+", 25, GardenUi.Ink, TextAnchor.MiddleCenter);
        GardenUi.Picture(timeRow, "Шкала", TrackStart, 50, TrackEnd - TrackStart, 6, Art.Pill, GardenUi.Alpha(GardenUi.Ink, .28f));
        fill = GardenUi.Picture(timeRow, "Заполнение", TrackStart, 50, 1, 6, Art.Pill, GardenUi.Mint).rectTransform;
        knob = GardenUi.Picture(timeRow, "Бегунок", TrackStart - 10, 43, 20, 20, Art.Pill, GardenUi.Ink).rectTransform;
        for (int i = 0; i < 5; i++)
        {
            int tick = Mathf.Min(i * 6 * 60, GardenClock.LastMinuteOfDay);
            float x = Mathf.Lerp(TrackStart, TrackEnd, tick / (float)GardenClock.LastMinuteOfDay);
            string label = (tick / 60).ToString("00") + ":" + (tick % 60).ToString("00");
            GardenUi.Label(timeRow, "Деление", Mathf.Clamp(x - 29, 6, 388), 67, 58, 25, label, 15,
                GardenUi.Secondary, TextAnchor.MiddleCenter);
        }
        var season = Button(env, Control.Season, 12, 238, 220, 92);
        seasonText = Cycle(season, "Сезон", Art.Leaf, GardenUi.Mint, out _);
        var weather = Button(env, Control.Weather, 244, 238, 220, 92);
        weatherText = Cycle(weather, "Погода", Art.Sun, GardenUi.Sky, out weatherIcon);
        weatherSource = GardenUi.Label(env, "Источник погоды", 19, 339, 438, 42, "", 18, GardenUi.Secondary);

        hint = GardenUi.Label(board, "Управление", 29, 503, 548, 37, "", 17, GardenUi.Secondary);
        var reset = Button(overview, Control.Reset, 715, 498, 145, 44);
        GardenUi.Picture(reset, "Сброс", 13, 9, 26, 26, Art.Reset, GardenUi.Mint);
        GardenUi.Label(reset, "Команда", 47, 1, 92, 42, "Сбросить", 18, GardenUi.Ink);
        BuildSeeds();
        BuildComfort();
        cursor = MakeCursor("Правая рука", GardenUi.Ink);
        leftCursor = MakeCursor("Левая рука", GardenUi.Mint);
        SelectTab(Control.OverviewTab);
    }

    RectTransform MakeCursor(string name, Color tint)
    {
        var dot = GardenUi.Center(board, name, 14, 14);
        GardenUi.Paint(dot, Art.Pill, GardenUi.Dark);
        GardenUi.Picture(dot, "Точка", 3, 3, 8, 8, Art.Pill, tint);
        dot.gameObject.SetActive(false);
        return dot;
    }

    void SelectTab(Control tab)
    {
        if (dragging) SetNormalizedTime(pointerTimeTarget);
        dragging = false;
        currentTab = tab;
        overview.gameObject.SetActive(tab == Control.OverviewTab);
        seedPage.gameObject.SetActive(tab == Control.SeedTab);
        comfortPage.gameObject.SetActive(tab == Control.ComfortTab);
        if (tab == Control.SeedTab) SetSeedPage(seedPageIndex);
        if (tab == Control.ComfortTab) ShowHeight("Выбери положение, затем задай удобную высоту почвы.");
    }

    void BuildComfort()
    {
        comfortPage = GardenUi.Picture(board, "Высота", 28, 90, 832, 396, Art.Tile, Color.white).rectTransform;
        GardenUi.Label(comfortPage, "Заголовок", 22, 12, 760, 44, "Положение игрока", 29, GardenUi.Ink, bold:true);
        LabeledButton(comfortPage, Control.Sitting, 22, 69, 235, 62, "Сидя");
        LabeledButton(comfortPage, Control.Standing, 269, 69, 235, 62, "Стоя");
        heightValue = GardenUi.Label(comfortPage, "Высота почвы", 22, 144, 788, 41, "", 25, GardenUi.Ink, bold:true);
        LabeledButton(comfortPage, Control.Measure, 22, 202, 384, 58, "Калибровать по руке");
        LabeledButton(comfortPage, Control.Lower, 420, 202, 183, 58, "Ниже на 5 см");
        LabeledButton(comfortPage, Control.Higher, 617, 202, 191, 58, "Выше на 5 см");
        heightMessage = GardenUi.Label(comfortPage, "Подсказка", 22, 278, 784, 92, "", 22, GardenUi.Secondary);
    }

    void LabeledButton(Transform parent, Control control, int x, int y, int w, int h, string label)
    {
        var rect = Button(parent, control, x, y, w, h);
        GardenUi.Label(rect, "Подпись", 0, 0, w, h, label, 21, GardenUi.Ink, TextAnchor.MiddleCenter, true);
    }

    void ShowHeight(string message)
    {
        heightValue.text = (workHeight.Seated ? "Сидя" : "Стоя") + "   ·   Высота почвы " +
            Mathf.RoundToInt(workHeight.Height * 100f) + " см";
        heightMessage.text = message;
    }

    bool CanChangeHeight()
    {
        foreach (var item in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(FindObjectsInactive.Exclude))
            if (item.isSelected) { ShowHeight("Положи предмет из руки и повтори настройку."); return false; }
        return true;
    }

    void CaptureHeight(bool rightDown, bool leftDown)
    {
        if (waitForRelease)
        {
            waitForRelease = rightDown || leftDown;
            return;
        }
        if (!rightDown && !leftDown) return;
        var hand = rightDown ? XRNode.RightHand : XRNode.LeftHand;
        if (!GardenWorkHeight.TryMeasure(eye, hand, out float metres))
        {
            ShowHeight("Шлем должен видеть контроллер на высоте от 45 до 125 см. Отпусти кнопку и повтори.");
            waitForRelease = true;
            return;
        }
        measuring = false;
        if (!CanChangeHeight()) return;
        workHeight.SetHeight(metres);
        ShowHeight("Калибровка сохранена.");
    }

    void CancelMeasurement()
    {
        if (!measuring) return;
        measuring = false;
        ShowHeight("Калибровка отменена.");
    }

    void BuildSeeds()
    {
        seedPage = GardenUi.Picture(board, "Каталог семян", 28, 90, 832, 396, Art.Tile, Color.white).rectTransform;
        GardenUi.Label(seedPage, "Заголовок", 20, 12, 550, 44, "Выдать семена", 29, GardenUi.Ink, bold:true);
        GardenUi.Label(seedPage, "Инструкция", 20, 57, 788, 33,
            "Выбери культуру. Пакет семян появится на полке магазина.", 19, GardenUi.Secondary);
        var prev = Button(seedPage, Control.PreviousSeeds, 618, 12, 50, 42);
        GardenUi.Label(prev, "Назад", 0, 0, 50, 42, "‹", 29, GardenUi.Ink, TextAnchor.MiddleCenter);
        pageLabel = GardenUi.Label(seedPage, "Страница", 670, 13, 87, 40, "", 18, GardenUi.Secondary, TextAnchor.MiddleCenter);
        var next = Button(seedPage, Control.NextSeeds, 760, 12, 50, 42);
        GardenUi.Label(next, "Далее", 0, 0, 50, 42, "›", 29, GardenUi.Ink, TextAnchor.MiddleCenter);
        for (int i = 0; i < SeedsPerPage; i++)
        {
            var key = Button(seedPage, (Control)((int)Control.Seed1 + i), 18 + i % 3 * 269, 105 + i / 3 * 111, 257, 99);
            var icon = GardenUi.Rect(key, "Пакетик", 13, 17, 47, 64).gameObject.AddComponent<RawImage>();
            icon.uvRect = new Rect(.015f, .012f, .72f, .975f);
            icon.raycastTarget = false;
            seedPictures[i] = icon;
            seedNames[i] = GardenUi.Label(key, "Культура", 71, 5, 177, 56, "", 20, GardenUi.Ink, bold:true);
            seedDetails[i] = GardenUi.Label(key, "Грядка", 71, 60, 178, 33, "", 16, GardenUi.Secondary);
        }
        seedFeedback = GardenUi.Label(seedPage, "Выдано", 21, 336, 790, 43, "", 20, GardenUi.Mint);
    }

    void SetSeedPage(int page)
    {
        int last = (CropCatalog.All.Length - 1) / SeedsPerPage;
        seedPageIndex = Mathf.Clamp(page, 0, last);
        pageLabel.text = (seedPageIndex + 1) + " / " + (last + 1);
        SetButtonVisible(Control.PreviousSeeds, seedPageIndex > 0);
        SetButtonVisible(Control.NextSeeds, seedPageIndex < last);
        for (int i = 0; i < SeedsPerPage; i++)
        {
            int index = seedPageIndex * SeedsPerPage + i;
            SetButtonVisible((Control)((int)Control.Seed1 + i), index < CropCatalog.All.Length);
            if (index >= CropCatalog.All.Length) continue;
            var crop = CropCatalog.All[index];
            seedNames[i].text = crop.Name;
            string bed = crop.Bed == BedType.Open ? "Открытая" : crop.Bed == BedType.Greenhouse ? "Тепличная" :
                crop.Bed == BedType.Bush ? "Ягодная" : "Тропическая";
            seedDetails[i].text = bed + " · " + crop.Tier + "★";
            var prefab = SeedPacket.LoadPrefab(crop.Name);
            var mesh = prefab != null ? prefab.GetComponentInChildren<MeshRenderer>() : null;
            seedPictures[i].texture = mesh != null && mesh.sharedMaterial != null ? mesh.sharedMaterial.mainTexture : null;
            seedPictures[i].enabled = seedPictures[i].texture != null;
        }
    }

    void SetButtonVisible(Control control, bool visible)
    {
        highlights[(int)control].transform.parent.gameObject.SetActive(visible);
    }

    RectTransform Button(Transform parent, Control action, float x, float y, float w, float h)
    {
        bool capsule = action == Control.Close || action == Control.Reset ||
            action == Control.EarlierMinute || action == Control.LaterMinute;
        float corners = capsule ? -1f : 17f;
        var row = GardenUi.Picture(parent, action.ToString(), x, y, w, h, Art.Pill,
            GardenUi.Alpha(new Color32(145, 182, 181, 255), .16f), corners).rectTransform;
        highlights[(int)action] = GardenUi.Picture(row, "Отклик", 0, 0, w, h,
            Art.Pill, GardenUi.Alpha(GardenUi.Mint, 0), corners);
        return row;
    }

    static Text Cycle(RectTransform row, string label, Art art, Color tint, out Image icon)
    {
        icon = GardenUi.Picture(row, "Символ", 14, 13, 24, 24, art, tint);
        GardenUi.Label(row, "Параметр", 46, 8, 158, 33, label, 18, GardenUi.Secondary);
        GardenUi.Picture(row, "Далее", 175, 45, 28, 28, Art.Next, tint);
        return GardenUi.Label(row, "Выбор", 16, 39, 158, 41, "", 27, GardenUi.Ink, bold:true);
    }

    void Metric(int index, int x, int y, string name, Art art, Color tint)
    {
        var tile = GardenUi.Picture(overview, name, x, y, 164, 101, Art.Tile, Color.white).rectTransform;
        GardenUi.Picture(tile, "Символ", 13, 13, 26, 26, art, tint);
        GardenUi.Label(tile, "Подпись", 45, 10, 114, 31, name, 18, GardenUi.Secondary);
        var value = GardenUi.Label(tile, "Количество", 14, 40, 139, 52, "", 38, GardenUi.Ink, bold:true);
        value.resizeTextForBestFit = true;
        value.resizeTextMinSize = 12;
        value.resizeTextMaxSize = 38;
        amounts[index] = value;
    }
}
