using UnityEngine;

/// <summary>
/// Пакетик с семенами: поднесите его к грядке, чтобы посадить растение.
/// Название должно совпадать с CropCatalog. Купленные в магазине (Consumable) расходуются при посадке.
/// Над пакетиком написано название культуры и тир; надпись всегда повёрнута к игроку.
/// </summary>
public class SeedPacket : MonoBehaviour
{
    public string CropName = "Огурец";
    public bool Consumable;

    const float LabelHeight = 0.1f;
    const float TitleCharSize = 0.0031f;

    static Font _font;
    static Sprite _star;
    Transform _label;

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

    void Start()
    {
        BuildLabels();
    }

    void LateUpdate()
    {
        if (_label == null) return;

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

            if (Application.isPlaying) Destroy(child);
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

        AddText(_label, font, CropName, 64, TitleCharSize, 0f);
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

    static void AddText(Transform parent, Font font, string text, int fontSize, float charSize, float y)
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
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
    }

    static Font LabelFont()
    {
        if (_font != null) return _font;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return _font;
    }
}
