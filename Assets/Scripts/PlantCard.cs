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
    bool _visible;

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

        var bg = NewRect(_root, "Фон", 0f, 0f, Width, height);
        bg.anchorMin = Vector2.zero;
        bg.anchorMax = Vector2.one;
        bg.offsetMin = Vector2.zero;
        bg.offsetMax = Vector2.zero;
        MakeImage(bg, Round(16), new Color(0.075f, 0.16f, 0.135f, 0.96f), true);

        // заголовок и тип грядки
        _title = MakeText(NewRect(_root, "Название", Pad, 6f, Width - Pad * 2f, 36f), "", 27, Color.white,
            TextAnchor.MiddleLeft, FontStyle.Bold);
        _cat = MakeText(NewRect(_root, "Тип", Pad, 44f, 210f, 24f), "", 14, new Color(0.72f, 0.86f, 0.78f),
            TextAnchor.MiddleLeft);

        var iconRect = NewRect(_root, "Значок", Width - Pad - 26f, 40f, 26f, 26f);
        _iconBg = MakeImage(iconRect, Round(6), new Color(1f, 1f, 1f, 0.14f), true);
        var iconInner = NewRect(iconRect, "Символ", 4f, 4f, 18f, 18f);
        _iconImage = MakeImage(iconInner, Star(), new Color(0.96f, 0.76f, 0.29f));

        // плашка: уровень слева, цена справа
        var band = NewRect(_root, "Плашка", Pad, 76f, Width - Pad * 2f, 34f);
        MakeImage(band, Round(7), new Color(1f, 1f, 1f, 0.13f), true);

        _level = MakeText(NewRect(band, "Уровень", 10f, 0f, 160f, 34f), "", 22, Color.white, TextAnchor.MiddleLeft);
        _price = MakeText(NewRect(band, "Цена", 160f, 0f, 312f - 160f - 10f, 34f), "", 22, Color.white,
            TextAnchor.MiddleRight);

        var bar = NewRect(_root, "Полоса", Pad + 1f, 116f, Width - Pad * 2f - 2f, 4f);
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
            var star = NewRect(_root, "Звезда " + (i + 1), Pad + i * 27f, 130f, 23f, 23f);
            _stars.Add(MakeImage(star, Star(), Color.gray));
        }

        // статы
        for (int i = 0; i < statCount; i++)
        {
            float y = 164f + i * 34f;
            var row = NewRect(_root, "Стат " + (i + 1), Pad, y, Width - Pad * 2f, 30f);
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
        _status = MakeText(NewRect(_root, "Статус", Pad, statusY, Width - Pad * 2f, 22f), "", 15,
            Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        _hint = MakeText(NewRect(_root, "Подсказка", Pad, statusY + 20f, Width - Pad * 2f, 18f), "", 12,
            new Color(1f, 1f, 1f, 0.62f), TextAnchor.MiddleLeft);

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
        if (cam == null)
        {
            SetVisible(false);
            return;
        }

        bool visible = Vector3.Distance(cam.transform.position, _plant.transform.position) < NearDistance
                       || _plant.PointedAt();

        SetVisible(visible);
        if (!visible) return;

        float lift = LiftFor(_plant);
        if (Mathf.Abs(_root.localPosition.y - lift) > 0.01f)
        {
            _root.localPosition = new Vector3(0f, lift, 0f);
        }

        _root.rotation = Quaternion.LookRotation(_root.position - cam.transform.position);

        if (Time.unscaledTime >= _nextRefresh)
        {
            _nextRefresh = Time.unscaledTime + RefreshInterval;
            Refresh();
        }
    }

    void SetVisible(bool visible)
    {
        if (_visible == visible) return;
        _visible = visible;
        _canvas.enabled = visible;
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
            _hint.text = "рост стоит на рубеже " + _plant.Level;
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
        foreach (var action in _plant.PendingCare) names.Add(CropCatalog.CareName(action));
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
