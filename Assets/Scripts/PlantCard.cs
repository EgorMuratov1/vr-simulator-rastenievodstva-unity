using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Art = GardenUi.Art;

/// <summary>Подробности выбранного растения и компактный знак нужного ухода.</summary>
public class PlantCard : MonoBehaviour
{
    const float Width = 384f;
    const float Scale = .00094f;
    const float BottomAbovePlant = .095f;
    const float RefreshInterval = .25f;
    const float FullDistance = 1.5f, HideDistance = 2f;
    const float CardWidthMetres = .44f;
    const float ReorientMove = .30f, ReorientAngle = 18f, TurnSpeed = 50f;


    CanvasGroup _fade, _range;
    float _visibility;
    bool _cardOnRight, _sideChosen, _hasBearing;
    Vector3 _lastViewerPosition;
    Quaternion _targetBearing;
    static Sprite _drop;

    Plant _plant;
    Canvas _canvas;
    RectTransform _root;
    Image _barFill;
    Image _iconBg, _iconImage;
    Text _title, _cat, _level, _price, _status, _hint;

    readonly List<Image> _stars = new List<Image>();
    readonly List<Text> _statNames = new List<Text>();
    readonly List<Text> _statValues = new List<Text>();
    readonly List<GameObject> _statProcs = new List<GameObject>();
    readonly List<Text> _statProcTexts = new List<Text>();

    float _nextRefresh = -1f;
    RectTransform _detailRect;
    GameObject _details;
    Image _marker;
    RectTransform _badge;
    enum Hint { None, Water, Feed, Prune, Spray, Thin, Weed, Tie, Harvest }
    Hint _shownHint;
    static readonly Sprite[] hintSprites = new Sprite[(int)Hint.Harvest + 1];

    public static PlantCard Attach(Plant plant)
    {
        var card = plant.gameObject.AddComponent<PlantCard>();
        card.Build(plant);
        return card;
    }

    /// <summary>Пересобрать подпись (например, после восстановления из сохранения).</summary>
    public void Rebuild()
    {
        if (_canvas != null)
        {
            _canvas.gameObject.SetActive(false);
            Destroy(_canvas.gameObject);
        }
        _canvas = null;
        _stars.Clear();
        _statNames.Clear();
        _statValues.Clear();
        _statProcs.Clear();
        _statProcTexts.Clear();
        Build(_plant);
    }

    // ------------------------------------------------------------- сборка

    void Build(Plant plant)
    {
        _plant = plant;
        if (plant == null || plant.Crop == null || plant.Stats == null) return;
        int stats = plant.Stats.Rolls.Count;
        float statusY = 171f + stats * 31f;
        float height = statusY + 92f;
        _root = (RectTransform)new GameObject("Карточка", typeof(RectTransform)).transform;
        _root.SetParent(transform, false);
        _root.sizeDelta = new Vector2(Width, height);
        _root.anchorMin = _root.anchorMax = _root.pivot = new Vector2(.5f, 0);
        _root.localPosition = new Vector3(0, LiftFor(plant), 0);
        _root.localScale = Vector3.one * Scale;
        _canvas = _root.gameObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 5;
        _range = _root.gameObject.AddComponent<CanvasGroup>();
        _hasBearing = _sideChosen = false;
        _root.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;

        var panel = GardenUi.Picture(_root, "Подробности", 0, 0, Width, height, Art.Frame, Color.white).rectTransform;
        _detailRect = panel;
        panel.pivot = Vector2.one * .5f;
        _details = panel.gameObject;
        _fade = panel.gameObject.AddComponent<CanvasGroup>();
        _visibility = 0f;
        _title = GardenUi.Label(panel, "Название", 17, 7, 293, 42, "", 30, GardenUi.Ink, bold:true);
        _cat = GardenUi.Label(panel, "Грядка", 18, 46, 295, 27, "", 18, GardenUi.Secondary);
        _iconBg = GardenUi.Picture(panel, "Уход", Width - 62, 16, 44, 44, Art.Pill, GardenUi.Alpha(GardenUi.Mint, .15f));
        _iconImage = GardenUi.Picture(_iconBg.transform, "Символ", 6, 6, 32, 32, Art.Leaf, GardenUi.Mint);

        var band = GardenUi.Picture(panel, "Уровень и цена", 14, 81, Width - 28, 40, Art.Tile, Color.white).rectTransform;
        _level = GardenUi.Label(band, "Уровень", 12, 0, 153, 40, "", 19, GardenUi.Ink, bold:true);
        _price = GardenUi.Label(band, "Цена за плод", 167, 0, 174, 40, "", 19, GardenUi.Honey, TextAnchor.MiddleRight);
        var track = GardenUi.Picture(panel, "Рост", 18, 128, Width - 36, 5, Art.Pill, GardenUi.Alpha(GardenUi.Secondary, .27f));
        _barFill = GardenUi.Picture(track.transform, "Прогресс", 0, 0, Width - 36, 5, Art.Pill, GardenUi.Mint);
        GardenUi.Label(panel, "Редкость", 17, 138, 105, 28, "Редкость", 17, GardenUi.Secondary);
        for (int i = 0; i < 5; i++)
        {
            var star = GardenUi.Rect(panel, "Звезда", 120 + 23 * i, 143, 17, 17);
            _stars.Add(Symbol(star, GardenUi.SpriteFor(Art.Star)));
        }

        for (int i = 0; i < stats; i++)
        {
            var row = GardenUi.Rect(panel, "Характеристика", 17, 169f + i * 31f, Width - 34, 30f);
            GardenUi.Picture(row, "Линия", 0, 29, Width - 34, 1, Art.Pill, GardenUi.Alpha(GardenUi.Secondary, .16f));
            _statNames.Add(GardenUi.Label(row, "Название", 0, 0, 170, 29, "", 18, GardenUi.Secondary));
            _statValues.Add(GardenUi.Label(row, "Значение", 170, 0, 128, 29, "", 18, GardenUi.Ink, TextAnchor.MiddleRight, true));
            var chip = GardenUi.Picture(row, "Усиления", 307, 3, 41, 24, Art.Pill, GardenUi.Alpha(GardenUi.Honey, .17f));
            _statProcs.Add(chip.gameObject);
            _statProcTexts.Add(GardenUi.Label(chip.transform, "Количество", 0, 0, 41, 24, "", 15, GardenUi.Honey, TextAnchor.MiddleCenter));
        }

        _status = GardenUi.Label(panel, "Состояние", 17, statusY + 4, Width - 34, 36, "", 19, GardenUi.Ink, bold:true);
        _status.resizeTextForBestFit = true;
        _status.resizeTextMinSize = 15;
        _status.resizeTextMaxSize = 19;
        _hint = GardenUi.Label(panel, "Действие", 17, statusY + 39, Width - 34, 44, "", 16, GardenUi.Secondary,
            TextAnchor.UpperLeft);
        _badge = GardenUi.Rect(_root, "Действие издалека", 0, 0, 64, 64);
        _badge.anchorMin = _badge.anchorMax = _badge.pivot = new Vector2(.5f, 0);
        _badge.anchoredPosition = Vector2.zero;
        _badge.localScale = Vector3.one * (.085f / (64f * Scale));
        GardenUi.Paint(_badge, Art.Frame, Color.white);
        _marker = Symbol(GardenUi.Rect(_badge, "Действие", 8, 8, 48, 48), null);
        _details.SetActive(false);
        _badge.gameObject.SetActive(false);
        _shownHint = Hint.None;
        _canvas.enabled = false;
        Refresh();
    }

    static Image Symbol(RectTransform rect, Sprite sprite)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    // ------------------------------------------------------------- данные

    static float LiftFor(Plant plant)
    {
        return BottomAbovePlant + plant.ModelHeight * plant.VisualScale;
    }

    void Update()
    {
        if (_canvas == null || _plant == null || _plant.Crop == null) return;
        var cam = Camera.main;
        if (cam == null || _plant.HarvestFinished || EnvironmentDebugMenu.BlocksWorldInput)
        {
            HideCard();
            return;
        }

        float plantHeight = _plant.ModelHeight * _plant.VisualScale;
        Vector3 cropCenter = transform.TransformPoint(Vector3.up * Mathf.Max(.09f, plantHeight * .65f));
        Vector3 viewer = cam.transform.position;
        float distance = Vector3.Distance(viewer, cropCenter);
        if (distance >= HideDistance)
        {
            HideCard();
            return;
        }
        _range.alpha = 1f - GardenUi.Ease(Mathf.InverseLerp(FullDistance, HideDistance, distance));
        bool pointed = _plant.PointedAt();
        if (pointed && !_sideChosen)
        {
            _cardOnRight = cam.WorldToViewportPoint(cropCenter).x <= .55f;
            _sideChosen = true;
        }

        _visibility = Mathf.MoveTowards(_visibility, pointed ? 1f : 0f, Time.unscaledDeltaTime / .14f);
        bool showDetails = _visibility > 0;
        Hint hint = showDetails ? Hint.None : ActionFor(_plant);
        bool showBadge = hint != Hint.None;
        _canvas.enabled = showDetails || showBadge;
        if (_details.activeSelf != showDetails)
        {
            _details.SetActive(showDetails);
            if (showDetails) _nextRefresh = -1f;
        }
        if (_badge.gameObject.activeSelf != showBadge) _badge.gameObject.SetActive(showBadge);
        if (!_canvas.enabled) return;

        float lift = LiftFor(_plant);
        if (Mathf.Abs(_root.localPosition.y - lift) > .01f) _root.localPosition = new Vector3(0, lift, 0);
        UpdateBearing(viewer, cropCenter);
        if (showDetails)
        {
            _fade.alpha = GardenUi.Ease(_visibility);
            PlaceDetails(cropCenter, plantHeight);
        }
        else if (hint != _shownHint)
        {
            _shownHint = hint;
            _marker.sprite = HintSprite(hint);
            _marker.color = HintColor(hint);
        }

        if (pointed && Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            if (_statNames.Count != _plant.Stats.Rolls.Count) Rebuild();
            else Refresh();
        }
    }

    void HideCard()
    {
        _visibility = 0f;
        _hasBearing = _sideChosen = false;
        _canvas.enabled = false;
        if (_details.activeSelf) _details.SetActive(false);
        if (_badge.gameObject.activeSelf) _badge.gameObject.SetActive(false);
    }

    // Only a change of viewing position can turn the card. Head rotation and roll
    // leave its pose in the bed untouched. A player walking around it gets a gradual turn.
    void UpdateBearing(Vector3 viewer, Vector3 cropCenter)
    {
        if (!_hasBearing || (viewer - _lastViewerPosition).sqrMagnitude >= ReorientMove * ReorientMove)
        {
            Vector3 direction = cropCenter - viewer;
            Vector3 across = Vector3.ProjectOnPlane(direction, Vector3.up);
            if (across.sqrMagnitude < .0001f)
                across = _hasBearing ? Vector3.ProjectOnPlane(_root.forward, Vector3.up) : Vector3.forward;
            float pitch = Mathf.Clamp(Mathf.Atan2(-direction.y, across.magnitude) * Mathf.Rad2Deg, -15f, 18f);
            Quaternion facing = Quaternion.LookRotation(across, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
            if (!_hasBearing || Quaternion.Angle(facing, _targetBearing) >= ReorientAngle)
            {
                _targetBearing = facing;
                _lastViewerPosition = viewer;
            }
        }
        _root.rotation = _hasBearing ? Quaternion.RotateTowards(_root.rotation, _targetBearing,
            TurnSpeed * Time.unscaledDeltaTime) : _targetBearing;
        _hasBearing = true;
    }

    void PlaceDetails(Vector3 cropCenter, float plantHeight)
    {
        float halfHeight = CardWidthMetres * .5f * _detailRect.rect.height / Width;
        float gap = Mathf.Clamp(plantHeight * .22f, .07f, .17f);
        float side = (_cardOnRight ? 1f : -1f) * (gap + CardWidthMetres * .5f);
        Vector3 front = Vector3.ProjectOnPlane(_root.forward, Vector3.up).normalized;
        Vector3 anchor = cropCenter + _root.right * side - front * .07f;
        anchor.y = Mathf.Max(cropCenter.y + .09f, transform.position.y + halfHeight + .035f);
        _detailRect.position = anchor;
        float scale = CardWidthMetres / (Width * _root.lossyScale.x);
        _detailRect.localScale = Vector3.one * (scale * Mathf.Lerp(.972f, 1f, _fade.alpha));
    }

    static Hint ActionFor(Plant plant)
    {
        if (plant.IsRipe) return Hint.Harvest;
        if (plant.NeedsCare)
        {
            switch (plant.PendingCare[0])
            {
                case CareAction.Water: return Hint.Water;
                case CareAction.Prune: return Hint.Prune;
                case CareAction.Feed: return Hint.Feed;
                case CareAction.Spray: return Hint.Spray;
                case CareAction.Tie: return Hint.Tie;
                case CareAction.Thin: return Hint.Thin;
                case CareAction.Weed: return Hint.Weed;
            }
        }
        return plant.Water <= 0f ? Hint.Water : Hint.None;
    }

    static Color HintColor(Hint hint)
    {
        switch (hint)
        {
            case Hint.Water: return new Color(.46f, .84f, 1f);
            case Hint.Feed: return new Color(.94f, .80f, .49f);
            case Hint.Prune: return new Color(1f, .70f, .49f);
            case Hint.Tie: return GardenUi.Honey;
            case Hint.Thin: return new Color(.85f, .94f, .54f);
            case Hint.Weed: return new Color(.43f, .86f, .67f);
            case Hint.Spray: return new Color(.69f, .91f, .57f);
            default: return new Color(1f, .55f, .45f);
        }
    }

    static Sprite HintSprite(Hint hint)
    {
        int index = (int)hint;
        if (hintSprites[index] != null) return hintSprites[index];
        Sprite sprite;
        switch (hint)
        {
            case Hint.Water:
                sprite = Drop();
                break;
            case Hint.Prune:
                // Two open handles, pivot and tapered blades.
                var blades = InPolygon(new Vector2[] {
                    new Vector2(26, 23), new Vector2(47, 57), new Vector2(45, 44),
                    new Vector2(35, 29), new Vector2(38, 24), new Vector2(35, 20),
                    new Vector2(30, 27), new Vector2(19, 43), new Vector2(16, 55),
                    new Vector2(33, 33), new Vector2(30, 22) });
                sprite = Icon("Секатор", (x,y) => blades(x,y) ||
                    HandleRing(x-21f,y-18f) || HandleRing(x-41f,y-18f));
                break;
            case Hint.Feed:
                var bag = InPolygon(new Vector2[] {
                    new Vector2(13,9), new Vector2(51,9), new Vector2(50,24), new Vector2(40,42),
                    new Vector2(24,42), new Vector2(14,24) });
                sprite = Icon("Подкормка", (x,y) =>
                    (bag(x,y) && (x-32)*(x-32)+(y-25)*(y-25)>22) ||
                    (y>=46 && y<=54 && Mathf.Abs(x-32)<(y-42)*.65f+4));
                break;
            case Hint.Tie:
                sprite = Icon("Подвязка", (x,y) => HandleRing(x-27,y-35) || HandleRing(x-39,y-35) ||
                    (y > 11 && y < 32 && Mathf.Abs(x-(32f+(31f-y)*.34f)) < 2.4f));
                break;
            case Hint.Thin:
            case Hint.Weed:
                bool thin = hint == Hint.Thin;
                var shoot = InPolygon(thin ? new Vector2[] {
                    new Vector2(29,12), new Vector2(29,31), new Vector2(15,38), new Vector2(10,49),
                    new Vector2(24,44), new Vector2(32,36), new Vector2(40,49), new Vector2(53,53),
                    new Vector2(46,40), new Vector2(35,31), new Vector2(35,12) } : new Vector2[] {
                    new Vector2(31,8), new Vector2(27,23), new Vector2(12,28), new Vector2(8,42),
                    new Vector2(25,37), new Vector2(21,49), new Vector2(30,56), new Vector2(36,43),
                    new Vector2(48,49), new Vector2(54,41), new Vector2(45,29), new Vector2(35,23) });
                sprite = Icon(thin ? "Прореживание" : "Прополка", shoot);
                break;
            case Hint.Spray:
                var bottle = InPolygon(new Vector2[] {
                    new Vector2(19,8), new Vector2(44,8), new Vector2(43,26),
                    new Vector2(36,36), new Vector2(36,42), new Vector2(29,42),
                    new Vector2(29,36), new Vector2(21,29) });
                var head = InPolygon(new Vector2[] {
                    new Vector2(13,52), new Vector2(35,54), new Vector2(44,48),
                    new Vector2(43,44), new Vector2(29,44), new Vector2(22,37),
                    new Vector2(18,36), new Vector2(21,46), new Vector2(13,46) });
                sprite = Icon("Опрыскиватель", (x,y) => bottle(x,y) || head(x,y));
                break;
            default:
                var leaf = InPolygon(new Vector2[] {
                    new Vector2(32,42), new Vector2(36,54), new Vector2(49,57),
                    new Vector2(45,49), new Vector2(38,44) });
                sprite = Icon("Спелый плод", (x,y) => leaf(x,y) ||
                    ((x-30)*(x-30)/350f + (y-26)*(y-26)/290f < 1f) ||
                    (y>=40 && y<=52 && Mathf.Abs(x-(33-(y-40)*.40f))<2.4f));
                break;
        }
        hintSprites[index] = sprite;
        return sprite;
    }

    static bool HandleRing(float x, float y)
    {
        float radius = x*x/65f + y*y/95f;
        return radius <= 1f && radius >= .26f;
    }

    void Refresh()
    {
        if (_plant == null || _plant.Crop == null || _level == null) return;

        var crop = _plant.Crop;
        var stats = _plant.Stats;
        var result = _plant.Yield();

        _title.text = crop.Name;
        _cat.text = BedName(crop.Bed);

        _level.text = "Ур. " + _plant.Level + " / " + Plant.MaxLevel;
        _price.text = result.PricePerFruit + " мон. / плод";

        float progress = Mathf.Clamp01(_plant.Progress);
        if (_plant.IsRipe) progress = 1f;
        _barFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (Width - 36f) * progress);

        for (int i = 0; i < _stars.Count; i++)
        {
            _stars[i].color = i < crop.Tier
                ? GardenUi.Honey : GardenUi.Alpha(GardenUi.Secondary, .25f);
        }

        bool care = _plant.NeedsCare;
        Hint action = ActionFor(_plant);
        Color accent = action == Hint.None ? GardenUi.Mint : HintColor(action);
        _iconBg.color = GardenUi.Alpha(accent, .17f);
        _iconImage.sprite = action == Hint.None ? GardenUi.SpriteFor(Art.Leaf) : HintSprite(action);
        _iconImage.color = accent;

        int index = 0;
        if (stats != null)
        {
            foreach (var roll in stats.Rolls)
            {
                if (index >= _statNames.Count) break;

                _statNames[index].text = PlantStats.Name(roll.Kind);
                _statValues[index].text = PlantStats.ValueText(roll.Kind, roll.Value);

                bool showProcs = roll.Procs > 0;
                _statProcs[index].SetActive(showProcs);
                if (showProcs) _statProcTexts[index].text = "×" + roll.Procs;

                _statValues[index].rectTransform.sizeDelta = new Vector2(showProcs ? 127f : 176f, 29f);
                index++;
            }
        }

        if (_plant.IsRipe)
        {
            _status.text = "Урожай созрел";
            _status.color = GardenUi.Mint;
            _hint.text = crop.PulledByTops ? "Потяните за ботву. A/X — собрать всё."
                : crop.Name == "Малина" ? "Слегка потяните ягоду к себе. A/X — собрать всё."
                : "Сорвите плод рукой. A/X — собрать всё.";
        }
        else if (care)
        {
            _status.text = CareList();
            _status.color = GardenUi.Honey;
            if (_plant.NeedsAction(CareAction.Tie))
                _hint.text = "Зажмите петлю и подведите её к бирюзовому кольцу.";
            else if (_plant.NeedsAction(CareAction.Thin))
                _hint.text = "Потяните вверх маленький всход с двумя листками";
            else if (_plant.NeedsAction(CareAction.Weed))
                _hint.text = "Потяните вверх широколистный сорняк";
            else _hint.text = _plant.NeedsPruning
                ? "Срежьте у светлого кольца" : "Для следующего уровня выполните уход.";
        }
        else if (_plant.Water <= 0f)
        {
            _status.text = "Нет воды";
            _status.color = GardenUi.Sky;
            _hint.text = "Полейте из лейки.";
        }
        else
        {
            float seconds = (1f - _plant.Progress) * crop.SecondsPerLevel;
            _status.text = "До ур. " + (_plant.Level + 1) + ": " + Mathf.CeilToInt(seconds) + " с";
            _status.color = new Color(0.85f, 0.9f, 0.94f);
            _hint.text = "Запас воды " + Mathf.RoundToInt(_plant.Water / _plant.MaxWater * 100f) + "%";
        }
    }

    string CareList()
    {
        var names = new List<string>();
        foreach (var action in _plant.PendingCare)
        {
            var name = CropCatalog.CareName(action);
            if (action == CareAction.Prune) name += " (" + _plant.CutsRemaining + ")";
            if (action == CareAction.Thin || action == CareAction.Weed) name += " (" + _plant.PullsRemaining + ")";
            names.Add(name);
        }
        return string.Join(" + ", names);
    }

    static string BedName(BedType bed)
    {
        switch (bed)
        {
            case BedType.Open: return "Открытая грядка";
            case BedType.Greenhouse: return "Тепличная грядка";
            case BedType.Bush: return "Ягодная грядка";
            default: return "Тропическая грядка";
        }
    }

    static Sprite Drop()
    {
        if (_drop != null) return _drop;

        _drop = Icon("Капля", delegate(float x, float y)
        {
            float dx = x - 32f;
            float dy = y - 24f;
            if (dx * dx + dy * dy < 13f * 13f) return true;

            return y > 22f && y < 58f && Mathf.Abs(x - 32f) < (58f - y) * 0.62f;
        });
        return _drop;
    }

    static Sprite Icon(string name, Func<float, float, bool> inside, int size = 64)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        var pixels = new Color32[size * size];
        const int samples = 3;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < samples; sy++)
                {
                    for (int sx = 0; sx < samples; sx++)
                    {
                        float fx = x + (sx + 0.5f) / samples;
                        float fy = y + (sy + 0.5f) / samples;
                        if (inside(fx, fy)) hits++;
                    }
                }

                pixels[y * size + x] = new Color32(255, 255, 255,
                    (byte)Mathf.RoundToInt(255f * hits / (samples * samples)));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = name;
        return sprite;
    }

    static Func<float, float, bool> InPolygon(Vector2[] polygon)
    {
        return delegate(float x, float y)
        {
            var p = new Vector2(x, y);
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                if ((polygon[i].y > p.y) != (polygon[j].y > p.y) &&
                    p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) /
                          (polygon[j].y - polygon[i].y) + polygon[i].x)
                {
                    inside = !inside;
                }
            }
            return inside;
        };
    }
}
