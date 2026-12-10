using UnityEngine;
using UnityEngine.UI;

// Shared by the hand menu, save selector and crop cards. Surfaces and line drawings share one atlas.
internal static class GardenUi
{
    internal enum Art
    {
        Frame, Jade, Tile, Pill, Greenhouse, Coin, Gem, Basket, Scales,
        Close, Next, Reset, Leaf, Sun, Moon, Snow, Rain, Play, Exit, Seeds, Horizon, Star
    }

    internal static readonly Color Ink = new Color32(246, 250, 246, 255);
    internal static readonly Color Secondary = new Color32(206, 225, 222, 255);
    internal static readonly Color Mint = new Color32(161, 238, 199, 255);
    internal static readonly Color Honey = new Color32(255, 207, 135, 255);
    internal static readonly Color Lilac = new Color32(209, 195, 255, 255);
    internal static readonly Color Sky = new Color32(162, 215, 242, 255);
    internal static readonly Color Dark = new Color32(25, 49, 51, 255);

    static readonly Sprite[] sprites = new Sprite[(int)Art.Star + 1];
    static Font font;
    static readonly Vector2 TopLeft = new Vector2(0, 1);

    internal static Sprite SpriteFor(Art art)
    {
        if (sprites[(int)art] == null)
        {
            foreach (var sprite in Resources.LoadAll<Sprite>("GardenPanelAtlas"))
                if (System.Enum.TryParse(sprite.name, out Art key)) sprites[(int)key] = sprite;
        }
        return sprites[(int)art];
    }

    internal static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = TopLeft;
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    internal static RectTransform Center(RectTransform parent, string name, float w, float h)
    {
        var rect = Rect(parent, name, 0, 0, w, h);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
        rect.anchoredPosition = Vector2.zero;
        return rect;
    }

    internal static float CornerExtent(Art art)
    {
        switch (art)
        {
            case Art.Frame: return 34f;
            case Art.Jade: return 26f;
            default: return 20f;
        }
    }

    internal static Image Paint(RectTransform rect, Art art, Color tint, float corners = -1f)
    {
        Image image;
        if ((int)art <= (int)Art.Pill)
        {
            var surface = rect.gameObject.AddComponent<GardenRoundedSurface>();
            surface.Configure(art, corners);
            image = surface;
        }
        else
        {
            image = rect.gameObject.AddComponent<Image>();
            image.sprite = SpriteFor(art);
        }
        image.color = tint;
        image.raycastTarget = false;
        return image;
    }

    internal static Image Picture(Transform parent, string name, float x, float y, float w, float h,
        Art art, Color tint, float corners = -1f)
        => Paint(Rect(parent, name, x, y, w, h), art, tint, corners);

    internal static Text Label(Transform parent, string name, float x, float y, float w, float h,
        string value, int size, Color tint, TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
    {
        var label = Rect(parent, name, x, y, w, h).gameObject.AddComponent<Text>();
        Style(label, size, tint, align, bold);
        label.text = value;
        return label;
    }

    internal static void Style(Text label, int size, Color tint, TextAnchor align, bool bold)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.font = font;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.color = tint;
        label.alignment = align;
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
    }

    internal static Color Alpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);

    // Time-based easing gives the same feedback at desktop and headset refresh rates.
    internal static float Ease(float t) => t * t * (3f - 2f * t);
    internal static float Blend => 1f - Mathf.Exp(-19f * Time.unscaledDeltaTime);
}
