using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Карточка растения: панель над грядкой с названием, уровнем, ценой, рядом,
/// статами (с числом проков) и статусом. Появляется, когда игрок ближе 1,5 м
/// или смотрит на растение лучом. Все спрайты рисуются кодом, текстур нет.
/// </summary>
public class PlantCard : MonoBehaviour
{
    const float Width = 340f;
    const float Pad = 14f;
    const float Scale = 0.0009f;          // 340 px → 30,6 см
    const float BottomAbovePlant = 0.25f; // минимальный зазор над землёй, плюс высота модели
    const float NearDistance = 1.5f;
    const float RefreshInterval = 0.25f;

    static Font _font;
    static readonly Dictionary<int, Sprite> _rounds = new Dictionary<int, Sprite>();
    static Sprite _star, _lock, _drop;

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
    GameObject _details;
    Image _marker;
    RectTransform _badge;
    enum Hint { None, Water, Feed, Prune, Spray, Thin, Weed, Harvest }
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
        if (_canvas != null) Destroy(_canvas.gameObject);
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

        int statCount = plant.Stats != null ? plant.Stats.Rolls.Count : 0;
        float height = 166f + statCount * 34f + 54f;

        var canvasGo = new GameObject("Карточка", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);

        _root = (RectTransform)canvasGo.transform;
        _root.sizeDelta = new Vector2(Width, height);
        _root.pivot = new Vector2(0.5f, 0f);
        _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0f);
        _root.localPosition = new Vector3(0f, LiftFor(plant), 0f);
        _root.localRotation = Quaternion.identity;
        _root.localScale = Vector3.one * Scale;

        _canvas = canvasGo.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.WorldSpace;
        _canvas.sortingOrder = 5;

        var panel = NewRect(_root, "Подробности", 0f, 0f, Width, height);
        _details = panel.gameObject;
        var bg = NewRect(panel, "Фон", 0f, 0f, Width, height);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        MakeImage(bg, Round(16), new Color(0.075f, 0.16f, 0.135f, 0.96f), true);

        // заголовок и тип грядки
        _title = MakeText(NewRect(panel, "Название", Pad, 6f, Width - Pad * 2f, 36f), "", 27, Color.white,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        _cat = MakeText(NewRect(panel, "Тип", Pad, 44f, 210f, 24f), "", 14, new Color(0.72f, 0.86f, 0.78f),
            TextAnchor.MiddleLeft);

        var iconRect = NewRect(panel, "Значок", Width - Pad - 26f, 40f, 26f, 26f);
        _iconBg = MakeImage(iconRect, Round(6), new Color(1f, 1f, 1f, 0.14f), true);
        var iconInner = NewRect(iconRect, "Символ", 4f, 4f, 18f, 18f);
        _iconImage = MakeImage(iconInner, Star(), new Color(0.96f, 0.76f, 0.29f));

        // плашка: уровень слева, цена справа
        var band = NewRect(panel, "Плашка", Pad, 76f, Width - Pad * 2f, 34f);
        MakeImage(band, Round(7), new Color(1f, 1f, 1f, 0.13f), true);

        _level = MakeText(NewRect(band, "Уровень", 10f, 0f, 160f, 34f), "", 22, Color.white, TextAnchor.MiddleLeft);
        _price = MakeText(NewRect(band, "Цена", 160f, 0f, 312f - 160f - 10f, 34f), "", 22, Color.white,
            TextAnchor.MiddleRight);

        var bar = NewRect(panel, "Полоса", Pad + 1f, 116f, Width - Pad * 2f - 2f, 4f);
        MakeImage(bar, Round(2), new Color(0f, 0f, 0f, 0.35f), true);
        var fillRect = NewRect(bar, "Заполнение", 0f, 0f, Width - Pad * 2f - 2f, 4f);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        _barFill = MakeImage(fillRect, Round(2), new Color(0.29f, 0.87f, 0.5f), true);
        _barFill.type = Image.Type.Filled;
        _barFill.fillMethod = Image.FillMethod.Horizontal;

        // звёзды ряда
        for (int i = 0; i < 5; i++)
        {
            var star = NewRect(panel, "Звезда " + (i + 1), Pad + i * 27f, 130f, 23f, 23f);
            _stars.Add(MakeImage(star, Star(), Color.gray));
        }

        // статы
        for (int i = 0; i < statCount; i++)
        {
            float y = 164f + i * 34f;
            var row = NewRect(panel, "Стат " + (i + 1), Pad, y, Width - Pad * 2f, 30f);
            MakeImage(row, Round(6), new Color(1f, 1f, 1f, 0.075f), true);

            var name = MakeText(NewRect(row, "Имя", 10f, 0f, 168f, 30f), "", 14, Color.white, TextAnchor.MiddleLeft);
            var value = MakeText(NewRect(row, "Значение", 178f, 0f, 104f, 30f), "", 14, Color.white,
                TextAnchor.MiddleRight, FontStyle.Bold);

            var chip = NewRect(row, "Проки", 282f, 4f, 20f, 22f);
            MakeImage(chip, Round(5), new Color(0.96f, 0.76f, 0.29f), true);
            var chipText = MakeText(NewRect(chip, "Число", 0f, 0f, 20f, 22f), "", 10,
                new Color(0.05f, 0.12f, 0.07f), TextAnchor.MiddleCenter, FontStyle.Bold);

            _statNames.Add(name);
            _statValues.Add(value);
            _statProcs.Add(chip.gameObject);
            _statProcTexts.Add(chipText);
        }

        float statusY = 164f + statCount * 34f + 6f;
        _status = MakeText(NewRect(panel, "Статус", Pad, statusY, Width - Pad * 2f, 22f), "", 15,
            Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        _hint = MakeText(NewRect(panel, "Подсказка", Pad, statusY + 20f, Width - Pad * 2f, 18f), "", 12,
            new Color(1f, 1f, 1f, 0.62f), TextAnchor.MiddleLeft);

        _badge = NewRect(_root, "Действие издалека", 0f, 0f, 64f, 64f);
        _badge.anchorMin = _badge.anchorMax = new Vector2(.5f, 0f);
        _badge.pivot = new Vector2(.5f, 0f);
        _badge.anchoredPosition = Vector2.zero;
        MakeImage(_badge, Round(16), new Color(.075f, .16f, .135f, .98f), true);
        _marker = MakeImage(NewRect(_badge, "Действие", 4f, 4f, 56f, 56f), null, Color.white);
        _details.SetActive(false);
        _badge.gameObject.SetActive(false);
        _shownHint = Hint.None;
        _canvas.enabled = false;
        Refresh();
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
        if (cam == null || _plant.HarvestFinished)
        {
            _canvas.enabled = false;
            return;
        }

        float distance = Vector3.Distance(cam.transform.position, _plant.transform.position);
        bool detailed = distance < NearDistance || _plant.PointedAt();
        Hint hint = detailed ? Hint.None : ActionFor(_plant);
        bool showBadge = hint != Hint.None;
        _canvas.enabled = detailed || showBadge;
        if (!_canvas.enabled) return;

        if (_details.activeSelf != detailed)
        {
            _details.SetActive(detailed);
            if (detailed) _nextRefresh = -1f;
        }
        if (_badge.gameObject.activeSelf != showBadge) _badge.gameObject.SetActive(showBadge);
        if (showBadge)
        {
            if (hint != _shownHint)
            {
                _shownHint = hint;
                _marker.sprite = HintSprite(hint);
                _marker.color = HintColor(hint);
            }
            // Keep the symbol readable across the room while leaving space between adjacent plants.
            float sizeMetres = Mathf.Clamp(distance * .038f, .095f, .20f);
            _badge.localScale = Vector3.one * (sizeMetres / (64f * Scale));
        }

        float lift = LiftFor(_plant);
        if (Mathf.Abs(_root.localPosition.y - lift) > 0.01f)
        {
            _root.localPosition = new Vector3(0f, lift, 0f);
        }

        _root.rotation = Quaternion.LookRotation(_root.position - cam.transform.position);

        if (detailed && Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
        }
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

        _level.text = "<size=12>УР</size>  " + _plant.Level + " / " + Plant.MaxLevel;
        _price.text = result.PricePerFruit + "<size=12> мон.</size>";

        float progress = Mathf.Clamp01(_plant.Progress);
        if (_plant.IsRipe) progress = 1f;
        _barFill.fillAmount = progress;

        for (int i = 0; i < _stars.Count; i++)
        {
            _stars[i].color = i < crop.Tier
                ? new Color(0.96f, 0.76f, 0.29f)
                : new Color(0.44f, 0.46f, 0.5f);
        }

        bool care = _plant.NeedsCare;
        bool dry = !care && _plant.Water <= 0f && !_plant.IsRipe;

        _iconBg.color = care ? new Color(0.91f, 0.64f, 0.24f, 0.22f)
                      : dry ? new Color(0.5f, 0.78f, 1f, 0.2f)
                      : new Color(1f, 1f, 1f, 0.14f);
        _iconImage.sprite = care ? Lock() : dry ? Drop() : Star();
        _iconImage.color = care ? new Color(0.96f, 0.72f, 0.3f)
                         : dry ? new Color(0.55f, 0.8f, 1f)
                         : new Color(0.96f, 0.76f, 0.29f);

        int index = 0;
        if (stats != null)
        {
            foreach (var roll in stats.Rolls)
            {
                if (index >= _statNames.Count) break;

                _statNames[index].text = "•  " + PlantStats.Name(roll.Kind);
                _statValues[index].text = PlantStats.ValueText(roll.Kind, roll.Value);

                bool showProcs = roll.Procs > 0;
                _statProcs[index].SetActive(showProcs);
                if (showProcs) _statProcTexts[index].text = "×" + roll.Procs;

                _statValues[index].rectTransform.sizeDelta =
                    new Vector2(showProcs ? 94f : 124f, 30f);
                _statValues[index].rectTransform.anchoredPosition =
                    new Vector2(178f, 0f);

                index++;
            }
        }

        if (_plant.IsRipe)
        {
            _status.text = "Готово";
            _status.color = new Color(0.49f, 0.95f, 0.6f);
            _hint.text = "Сжать рукоять — сорвать плод · A/X — собрать всё";
        }
        else if (care)
        {
            _status.text = "Нужно: " + CareList();
            _status.color = new Color(1f, 0.75f, 0.36f);
            if (_plant.NeedsAction(CareAction.Thin))
                _hint.text = "Потяните вверх маленький всход с двумя листками";
            else if (_plant.NeedsAction(CareAction.Weed))
                _hint.text = "Потяните вверх широколистный сорняк";
            else _hint.text = _plant.NeedsPruning
                ? "Срежьте у светлого кольца" : "рост стоит на рубеже " + _plant.Level;
        }
        else if (_plant.Water <= 0f)
        {
            _status.text = "Нет воды";
            _status.color = new Color(0.5f, 0.78f, 1f);
            _hint.text = "полейте из лейки";
        }
        else
        {
            float seconds = (1f - _plant.Progress) * crop.SecondsPerLevel;
            _status.text = "До ур. " + (_plant.Level + 1) + ": " + Mathf.CeilToInt(seconds) + " с";
            _status.color = new Color(0.85f, 0.9f, 0.94f);
            _hint.text = "вода " + Mathf.RoundToInt(_plant.Water / _plant.MaxWater * 100f) + "%";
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
            case BedType.Greenhouse: return "Теплица";
            case BedType.Bush: return "Ягодная грядка";
            default: return "Тропическая грядка";
        }
    }

    // ------------------------------------------------------------- разметка

    static RectTransform NewRect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static Image MakeImage(RectTransform rt, Sprite sprite, Color color, bool sliced = false)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        if (sliced) img.type = UnityEngine.UI.Image.Type.Sliced;
        return img;
    }

    static Text MakeText(RectTransform rt, string text, int size, Color color, TextAnchor anchor,
        FontStyle style = FontStyle.Normal)
    {
        var component = rt.gameObject.AddComponent<Text>();
        component.font = CardFont();
        component.text = text;
        component.fontSize = size;
        component.color = color;
        component.alignment = anchor;
        component.fontStyle = style;
        component.supportRichText = true;
        component.raycastTarget = false;
        component.horizontalOverflow = HorizontalWrapMode.Overflow;
        component.verticalOverflow = VerticalWrapMode.Overflow;
        return component;
    }

    static Font CardFont()
    {
        if (_font != null) return _font;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }

    // ------------------------------------------------------------- спрайты

    /// <summary>Белый закруглённый прямоугольник с рамкой 9-slice под указанный радиус.</summary>
    static Sprite Round(int radius)
    {
        Sprite cached;
        if (_rounds.TryGetValue(radius, out cached)) return cached;

        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        var pixels = new Color32[size * size];
        float r = radius;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, r, size - r);
                float cy = Mathf.Clamp(y + 0.5f, r, size - r);
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float a = Mathf.Clamp01(r - d + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        sprite.name = "Углы " + radius;
        _rounds[radius] = sprite;
        return sprite;
    }

    static Sprite Star()
    {
        if (_star != null) return _star;

        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? 30f : 13f;
            points[i] = new Vector2(32f + Mathf.Cos(angle) * radius, 32f + Mathf.Sin(angle) * radius);
        }

        _star = Icon("Звезда", InPolygon(points));
        return _star;
    }

    static Sprite Lock()
    {
        if (_lock != null) return _lock;

        _lock = Icon("Замок", delegate(float x, float y)
        {
            if (x > 16f && x < 48f && y > 6f && y < 40f) return true;

            float dx = x - 32f;
            float dy = y - 40f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return y > 36f && Mathf.Abs(d - 11f) < 3.4f && Mathf.Abs(dx) < 13f;
        });
        return _lock;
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
