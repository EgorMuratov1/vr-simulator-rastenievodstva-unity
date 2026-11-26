using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Пакетик с семенами: поднесите его к грядке, чтобы посадить растение.
/// Название должно совпадать с CropCatalog. Купленные в магазине (Consumable) расходуются при посадке.
/// Название и тир видны у одного пакетика, на который навели руку или который держат.
/// </summary>
public class SeedPacket : MonoBehaviour
{
    public string CropName = "Огурец";
    public bool Consumable;

    const float LabelHeight = 0.1f;
    const float TitleCharSize = 0.0031f;

    static Font _font;
    static Sprite _star, _plate;
    static readonly List<SeedPacket> ActivePackets = new List<SeedPacket>();
    static SeedPacket _focused;
    static int _focusFrame = -1;
    XRGrabInteractable _grab;
    Transform _label;

    internal static IReadOnlyList<SeedPacket> EnabledPackets => ActivePackets;
    internal bool HeldForSowing
    {
        get
        {
            if (_grab == null || !_grab.isSelected) return false;
            var holders = _grab.interactorsSelecting;
            for (int i = 0; i < holders.Count; i++)
                if (!(holders[i] is XRSocketInteractor)) return true;
            return false;
        }
    }

    public static SeedPacket LoadPrefab(string cropName)
    {
        string assetName;
        switch (cropName)
        {
            case "Помидор": assetName = "Tomato"; break;
            case "Морковь": assetName = "Carrot"; break;
            case "Баклажан": assetName = "Eggplant"; break;
            case "Редис": assetName = "Radish"; break;
            case "Картофель": assetName = "Potato"; break;
            case "Свёкла": assetName = "Beet"; break;
            case "Репчатый лук": assetName = "Onion"; break;
            case "Огурец": assetName = "Cucumber"; break;
            case "Кабачок": assetName = "Zucchini"; break;
            case "Капуста белокочанная": assetName = "Cabbage"; break;
            case "Клубника": assetName = "Strawberry"; break;
            case "Болгарский перец": assetName = "BellPepper"; break;
            case "Малина": assetName = "Raspberry"; break;
            case "Голубика": assetName = "Blueberry"; break;
            case "Виноград": assetName = "Grapes"; break;
            case "Ананас": assetName = "Pineapple"; break;
            case "Питахайя": assetName = "DragonFruit"; break;
            case "Манго": assetName = "Mango"; break;
            case "Гранат": assetName = "Pomegranate"; break;
            case "Инжир": assetName = "Fig"; break;
            case "Арбуз": assetName = "Watermelon"; break;
            case "Дыня": assetName = "Melon"; break;
            default: return null;
        }

        var asset = Resources.Load<GameObject>("SeedPackets/" + assetName);
        return asset != null ? asset.GetComponent<SeedPacket>() : null;
    }

    void OnEnable()
    {
        _grab = GetComponent<XRGrabInteractable>();
        ActivePackets.Add(this);
        // Пакетики, сохранённые в старых сценах, могут уже содержать видимую подпись.
        foreach (Transform child in transform)
            if (child.name == "Подпись" || child.name == "Надпись")
                child.gameObject.SetActive(false);
    }

    void OnDisable()
    {
        ActivePackets.Remove(this);
        if (_focused == this) SetFocus(null);
    }

    static void SetFocus(SeedPacket next)
    {
        if (_focused == next) return;
        if (_focused != null && _focused._label != null)
            _focused._label.gameObject.SetActive(false);
        _focused = next;
        if (next == null) return;
        if (next._label == null) next.BuildLabels();
        next._label.gameObject.SetActive(true);
    }

    static void UpdateFocus()
    {
        SeedPacket held = null;
        SeedPacket nearest = null;
        float bestDistance = float.PositiveInfinity;
        foreach (var packet in ActivePackets)
        {
            var grab = packet._grab;
            if (grab == null || !grab.isActiveAndEnabled) continue;
            foreach (var hand in grab.interactorsSelecting)
            {
                if (hand is XRSocketInteractor) continue;
                // При захвате двумя руками разных пакетиков сохраняем текущую подпись.
                if (held == null || packet == _focused) held = packet;
                break;
            }
            if (held != null) continue;
            foreach (var hand in grab.interactorsHovering)
            {
                if (hand is XRSocketInteractor) continue;
                float distance = (hand.transform.position - packet.transform.position).sqrMagnitude;
                if (distance < bestDistance || (distance == bestDistance && packet == _focused))
                {
                    bestDistance = distance;
                    nearest = packet;
                }
            }
        }
        SetFocus(held != null ? held : nearest);
    }

    void LateUpdate()
    {
        if (_focusFrame != Time.frameCount)
        {
            _focusFrame = Time.frameCount;
            UpdateFocus();
        }
        if (_focused != this) return;

        // всегда над пакетиком по мировой вертикали, даже если его перевернули
        _label.position = transform.position + Vector3.up * LabelHeight;

        var cam = Camera.main;
        if (cam == null) return;

        _label.rotation = Quaternion.LookRotation(_label.position - cam.transform.position);
    }

    /// <summary>Пересоздать надпись. Можно вызвать и в редакторе, и в игре.</summary>
    public void BuildLabels()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var child = transform.GetChild(i).gameObject;
            if (child.name != "Подпись" && child.name != "Надпись") continue;

            if (Application.isPlaying)
            {
                child.SetActive(false);
                Destroy(child);
            }
            else DestroyImmediate(child);
        }

        var font = LabelFont();
        var crop = CropCatalog.Find(CropName);

        // пакетик с единичным масштабом: надпись получает мировой масштаб 1
        float s = transform.lossyScale.x;
        var label = new GameObject("Подпись");
        label.transform.SetParent(transform, false);
        label.transform.localPosition = new Vector3(0f, LabelHeight / s, 0f);
        label.transform.localScale = Vector3.one / s;
        _label = label.transform;
        label.SetActive(!Application.isPlaying || _focused == this);

        var title = AddText(_label, font, CropName, 64, TitleCharSize, 0f);
        Bounds ink = title.localBounds;
        float halfWidth = Mathf.Max(.040f, ink.extents.x + Mathf.Abs(ink.center.x),
            crop != null ? .011f * crop.Tier : 0f);
        float bottom = Mathf.Min(ink.min.y, crop != null ? -.035f : 0f) - .004f;
        float top = Mathf.Max(.012f, ink.max.y) + .004f;
        if (_plate == null)
        {
            var white = Texture2D.whiteTexture;
            _plate = Sprite.Create(white, new Rect(0, 0, white.width, white.height),
                Vector2.one * .5f, white.width);
        }
        var plate = new GameObject("Фон подписи").AddComponent<SpriteRenderer>();
        plate.transform.SetParent(_label, false);
        plate.transform.localPosition = new Vector3(0f, (bottom + top) * .5f, .002f);
        plate.transform.localScale = new Vector3(2f * (halfWidth + .008f), top - bottom, 1f);
        plate.sprite = _plate;
        plate.color = new Color(.09f, .14f, .12f, 1f);
        if (crop != null) AddStars(_label, crop.Tier);
    }

    static void AddStars(Transform parent, int count)
    {
        const float spacing = 0.022f;
        const float y = -0.024f;
        float startX = -(count - 1) * spacing * 0.5f;

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Звезда");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(startX + i * spacing, y, 0f);

            var sprite = go.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = 2;
            sprite.sprite = StarSprite();
            sprite.color = new Color(0.96f, 0.76f, 0.29f);
        }
    }

    static Sprite StarSprite()
    {
        if (_star != null) return _star;

        const int size = 64;
        var points = new Vector2[10];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI / 2f + i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? 30f : 13f;
            points[i] = new Vector2(32f + Mathf.Cos(angle) * radius, 32f + Mathf.Sin(angle) * radius);
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = InPolygon(points, x + 0.5f, y + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;

        // 64 пикселя = 2 см в мире
        _star = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 3200f);
        _star.name = "Звезда";
        return _star;
    }

    static bool InPolygon(Vector2[] polygon, float x, float y)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
        {
            if ((polygon[i].y > y) != (polygon[j].y > y) &&
                x < (polygon[j].x - polygon[i].x) * (y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
            {
                inside = !inside;
            }
        }
        return inside;
    }

    static MeshRenderer AddText(Transform parent, Font font, string text, int fontSize, float charSize, float y)
    {
        var go = new GameObject("Текст");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, y, 0f);

        var mesh = go.AddComponent<TextMesh>();
        mesh.font = font;
        mesh.text = text;
        mesh.fontSize = fontSize;
        mesh.characterSize = charSize;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = new Color(0.98f, 0.97f, 0.9f);
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = font.material;
        renderer.sortingOrder = 2;
        return renderer;
    }

    static Font LabelFont()
    {
        if (_font != null) return _font;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }
}
