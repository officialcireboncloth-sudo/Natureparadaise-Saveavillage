using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Nature Connect" look shared by the right-side dock and the online panels (Pasar, Teman, Chat, Profil):
/// warm cream paper, thin sand borders, leaf-green accents, a soft serif (Fraunces) for names and labels and
/// NotoSans for small details. Layout helpers work in pixels from the top-left corner of the parent.
/// Icons are the line PNGs in Resources/UI/ConnectIcons (white, tinted here), with a drawn fallback.
/// </summary>
public static class ConnectStyle
{
    public static readonly Color Paper = new(.970f, .953f, .908f, .99f);
    public static readonly Color Card = new(.995f, .987f, .962f, 1f);
    public static readonly Color Sunk = new(.948f, .930f, .878f, 1f);
    public static readonly Color Line = new(.880f, .850f, .780f, 1f);
    public static readonly Color LineSoft = new(.915f, .892f, .838f, 1f);
    public static readonly Color Green = new(.36f, .58f, .27f, 1f);
    public static readonly Color GreenDeep = new(.27f, .45f, .20f, 1f);
    public static readonly Color GreenTab = new(.67f, .84f, .55f, 1f);
    public static readonly Color GreenTabEdge = new(.55f, .74f, .43f, 1f);
    public static readonly Color GreenWash = new(.86f, .92f, .79f, 1f);
    public static readonly Color Sage = new(.89f, .92f, .82f, 1f);
    public static readonly Color Ink = new(.17f, .19f, .14f, 1f);
    public static readonly Color IconInk = new(.27f, .30f, .25f, 1f);
    public static readonly Color Muted = new(.42f, .42f, .37f, 1f);
    public static readonly Color PricePillColor = new(.935f, .918f, .780f, 1f);
    public static readonly Color Gold = new(.80f, .56f, .12f, 1f);
    public static readonly Color Red = new(.86f, .30f, .22f, 1f);
    public static readonly Color Online = new(.40f, .72f, .26f, 1f);
    public static readonly Color Offline = new(.62f, .62f, .59f, 1f);
    static readonly Color ShadowColor = new(.04f, .07f, .02f, .24f);

    static TMP_FontAsset sans;
    public static TMP_FontAsset Sans => sans != null ? sans : sans = Resources.Load<TMP_FontAsset>("UI/Fonts/NotoSans SDF") ?? TMP_Settings.defaultFontAsset;
    // One clear sans everywhere (the player found the decorative serif hard to read); headings use its bold weight.
    public static TMP_FontAsset Serif => Sans;

    // ---------- Layout ----------

    /// <summary>Rect at pixel (x, y) from the parent's top-left, w × h pixels.</summary>
    public static RectTransform Px(string name, Transform parent, float x, float y, float w, float h)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1));
        rect.pivot = new Vector2(0, 1);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }

    public static RectTransform Stretch(string name, Transform parent, float inset = 0)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, Vector2.zero, Vector2.one);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
        return rect;
    }

    public static MainMenuRoundedImage Fill(RectTransform rect, Color color, float radius)
    {
        var image = rect.gameObject.AddComponent<MainMenuRoundedImage>();
        image.color = color; image.radius = radius; image.borderWidth = 0; image.raycastTarget = false;
        return image;
    }

    /// <summary>A flat rounded box without an outline (the design has no borders; <paramref name="border"/> is kept for callers).</summary>
    public static MainMenuRoundedImage Box(RectTransform rect, Color fill, Color border, float radius, float borderWidth = 0f)
    {
        return Fill(rect, fill, radius);
    }

    /// <summary>Panel anchored to the top-right of the screen: soft shadow, sand border, cream paper.</summary>
    public static RectTransform Panel(string name, Transform parent, float w, float h, float right, float top)
    {
        var root = GameplayHUDStyle.Rect(name, parent, new Vector2(1, 1), new Vector2(1, 1));
        root.pivot = new Vector2(1, 1);
        root.sizeDelta = new Vector2(w, h);
        root.anchoredPosition = new Vector2(-right, -top);
        var shadow = Stretch("Shadow", root);
        shadow.offsetMin = new Vector2(-3, -9); shadow.offsetMax = new Vector2(3, -1);
        Fill(shadow, ShadowColor, 30);
        var body = Stretch("Body", root);
        Box(body, Paper, Line, 28, 2f).raycastTarget = true;
        return root;
    }

    // ---------- Text ----------

    public static TMP_Text Label(string name, Transform parent, string value, float size, float x, float y, float w, float h,
        Color? color = null, bool serif = false, bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        // Noto Sans needs ~1.4 em of line height; a shorter box would make TMP drop the line entirely.
        float minHeight = size * 1.4f;
        if (h < minHeight) { y -= (minHeight - h) * .5f; h = minHeight; }
        var rect = Px(name, parent, x, y, w, h);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = Sans;
        text.text = value; text.fontSize = size; text.color = color ?? Ink; text.alignment = align;
        text.raycastTarget = false; text.richText = true;
        text.enableAutoSizing = true; text.fontSizeMax = size; text.fontSizeMin = Mathf.Max(11, size * .72f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.margin = Vector4.zero;
        if (bold || serif) { text.fontStyle = FontStyles.Bold; text.characterSpacing = -3f; } // tighter faux-bold tracking
        return text;
    }

    // ---------- Icons ----------

    static readonly Dictionary<string, Sprite> sprites = new();

    public static Sprite Sprite(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (!sprites.TryGetValue(name, out var sprite) || sprite == null)
            sprites[name] = sprite = Resources.Load<Sprite>("UI/ConnectIcons/" + name);
        return sprite;
    }

    /// <summary>The line PNG named <paramref name="file"/> tinted <paramref name="color"/>, or the drawn fallback.</summary>
    public static Graphic Icon(Transform parent, string file, MainMenuIcon.Kind fallback, Color color, float x, float y, float size)
    {
        var rect = Px(file + " Icon", parent, x, y, size, size);
        var sprite = Sprite(file);
        Graphic graphic;
        if (sprite != null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true;
            graphic = image;
        }
        else
        {
            rect.gameObject.AddComponent<CanvasRenderer>();
            var icon = rect.gameObject.AddComponent<MainMenuIcon>();
            icon.kind = fallback;
            graphic = icon;
        }
        graphic.color = color;
        graphic.raycastTarget = false;
        return graphic;
    }

    /// <summary>Item art (painted illustration or icon) in a preserve-aspect image.</summary>
    public static Image ItemArt(Transform parent, string itemId, float x, float y, float size)
    {
        var image = Px("Item", parent, x, y, size, size).gameObject.AddComponent<Image>();
        image.raycastTarget = false; image.preserveAspect = true;
        SetItemArt(image, string.IsNullOrEmpty(itemId) ? null : ItemCatalog.Resolve(itemId));
        return image;
    }

    /// <summary>Painted illustration, else icon, else the shop thumbnail (explicit checks: unassigned sprites are fake-null).</summary>
    public static void SetItemArt(Image image, ItemSO item)
    {
        Sprite sprite = null;
        if (item != null)
        {
            if (item.inventoryIllustration != null) sprite = item.inventoryIllustration;
            else if (item.icon != null) sprite = item.icon;
            else sprite = ShopPresentation.Thumbnail(new ShopFrontProduct(item));
        }
        image.sprite = sprite;
        image.color = sprite != null ? Color.white : Color.clear;
    }

    // ---------- Controls ----------

    public enum Tone { Primary, Tab, Soft, Plain, Ghost }

    public sealed class ButtonParts
    {
        public Button button;
        public RectTransform rect;
        public MainMenuRoundedImage outer, fill;
        public TMP_Text label;
        public Graphic icon;
    }

    /// <summary>A rounded button; with both icon and text the pair is centred, icon first.</summary>
    public static ButtonParts Button(string name, Transform parent, float x, float y, float w, float h, string text, Tone tone,
        string iconFile = null, MainMenuIcon.Kind iconKind = MainMenuIcon.Kind.Chevron, float fontSize = 21, float radius = 14,
        float iconSize = 0, bool serif = true)
    {
        var parts = new ButtonParts { rect = Px(name, parent, x, y, w, h) };
        // No outline: the "outer" layer only shows as a 2 px ledge under the face, giving soft depth.
        parts.outer = Fill(parts.rect, Line, radius);
        parts.outer.raycastTarget = true;
        var inner = Stretch("Fill", parts.rect);
        inner.offsetMin = new Vector2(0, 2);
        parts.fill = Fill(inner, Card, radius);

        parts.button = parts.rect.gameObject.AddComponent<Button>();
        parts.button.targetGraphic = parts.fill;
        var colors = parts.button.colors;
        colors.normalColor = Color.white; colors.highlightedColor = new Color(.97f, .97f, .93f);
        colors.pressedColor = new Color(.88f, .88f, .82f); colors.disabledColor = new Color(1, 1, 1, .5f);
        colors.fadeDuration = .06f;
        parts.button.colors = colors;

        bool hasText = !string.IsNullOrEmpty(text);
        if (iconSize <= 0) iconSize = Mathf.Min(h * .56f, 28);
        if (hasText)
        {
            parts.label = Label("Label", parts.rect, text, fontSize, 0, 0, w, h, Ink, serif, false, TextAlignmentOptions.Center);
            parts.label.enableAutoSizing = false;
        }
        if (iconFile != null)
        {
            float textWidth = hasText ? Mathf.Min(w - iconSize - 24, parts.label.GetPreferredValues(text).x) : 0;
            float group = iconSize + (hasText ? 10 + textWidth : 0);
            float left = (w - group) * .5f;
            parts.icon = Icon(parts.rect, iconFile, iconKind, IconInk, left, (h - iconSize) * .5f, iconSize);
            if (hasText)
            {
                var r = parts.label.rectTransform;
                r.sizeDelta = new Vector2(Mathf.Min(w - left - iconSize - 8, textWidth * 1.12f + 6), h); // slack for bold
                r.anchoredPosition = new Vector2(left + iconSize + 10, 0);
                parts.label.alignment = TextAlignmentOptions.MidlineLeft;
            }
        }
        Paint(parts, tone);
        return parts;
    }

    public static void Paint(ButtonParts parts, Tone tone)
    {
        Color fill, border, ink, icon;
        switch (tone)
        {
            case Tone.Primary: fill = Green; border = GreenDeep; ink = Color.white; icon = Color.white; break;
            case Tone.Tab: fill = GreenTab; border = GreenTabEdge; ink = Ink; icon = Ink; break;
            case Tone.Soft: fill = GreenWash; border = new Color(.78f, .87f, .69f, 1f); ink = Ink; icon = GreenDeep; break;
            case Tone.Ghost: fill = new Color(1, 1, 1, 0); border = new Color(1, 1, 1, .002f); ink = Ink; icon = IconInk; break;
            default: fill = Card; border = Line; ink = Ink; icon = IconInk; break;
        }
        parts.outer.color = border; parts.fill.color = fill;
        if (parts.label != null) parts.label.color = ink;
        if (parts.icon != null) parts.icon.color = icon;
    }

    /// <summary>Single-line input on a rounded card, with an optional leading icon.</summary>
    public static TMP_InputField Input(string name, Transform parent, float x, float y, float w, float h, string placeholder,
        string iconFile = null, MainMenuIcon.Kind iconKind = MainMenuIcon.Kind.Search, float fontSize = 19)
    {
        var rect = Px(name, parent, x, y, w, h);
        var outer = Box(rect, Card, Line, 14);
        outer.raycastTarget = true;
        float left = 16;
        if (iconFile != null)
        {
            Icon(rect, iconFile, iconKind, IconInk, 16, (h - 24) * .5f, 24);
            left = 52;
        }
        var viewport = Stretch("Viewport", rect);
        viewport.offsetMin = new Vector2(left, 4); viewport.offsetMax = new Vector2(-12, -4);
        viewport.gameObject.AddComponent<RectMask2D>();

        var text = Label("Text", viewport, "", fontSize, 0, 0, 10, 10, Ink);
        Fit(text.rectTransform);
        text.enableAutoSizing = false; text.overflowMode = TextOverflowModes.Overflow; text.richText = false;
        var hint = Label("Placeholder", viewport, placeholder, fontSize, 0, 0, 10, 10, Muted);
        Fit(hint.rectTransform);
        hint.enableAutoSizing = false;

        var input = rect.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = viewport; input.textComponent = text; input.placeholder = hint;
        input.targetGraphic = outer; input.fontAsset = text.font; input.pointSize = fontSize;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.customCaretColor = true; input.caretColor = GreenDeep; input.selectionColor = new Color(.70f, .85f, .56f, .6f);
        return input;
    }

    static void Fit(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>Pill with a gold coin and a bold serif amount (prices, wallet balance).</summary>
    public static TMP_Text PricePill(Transform parent, float x, float y, float w, float h, string value, float fontSize = 18, Color? pill = null)
    {
        var rect = Px("Price", parent, x, y, w, h);
        Fill(rect, pill ?? PricePillColor, h * .5f);
        var coin = GameplayHUDStyle.CozyIcon("Coin");
        float c = h * .68f;
        float left = h * .24f;
        if (coin != null)
        {
            var image = Px("Coin", rect, left, (h - c) * .5f, c, c).gameObject.AddComponent<Image>();
            image.sprite = coin; image.preserveAspect = true; image.raycastTarget = false;
        }
        return Label("Value", rect, value, fontSize, left + c + 6, 0, w - left - c - 12, h, Ink, true);
    }

    /// <summary>Round portrait: the painted avatar_NN.png, or a coloured disc with the initial.</summary>
    public static void Avatar(Transform parent, int avatar, string name, float x, float y, float size)
    {
        var rect = Px("Avatar", parent, x, y, size, size);
        var sprite = Sprite($"avatar_{Mathf.Clamp(avatar, 0, 99):00}");
        if (sprite != null)
        {
            var mask = Stretch("Mask", rect);
            Fill(mask, Card, size * .5f);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var image = Stretch("Portrait", mask).gameObject.AddComponent<Image>();
            image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            return;
        }
        Color[] tones =
        {
            new(.55f, .73f, .44f), new(.86f, .62f, .38f), new(.48f, .66f, .78f), new(.80f, .52f, .58f),
            new(.70f, .60f, .84f), new(.88f, .76f, .40f),
        };
        Fill(rect, tones[Mathf.Abs(avatar) % tones.Length], size * .5f);
        string initial = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
        var label = Label("Initial", rect, initial, size * .46f, 0, 0, size, size, Color.white, true, false, TextAlignmentOptions.Center);
        label.enableAutoSizing = false;
    }

    /// <summary>Small round dot with a light ring (online status). Returns the coloured inner disc.</summary>
    public static Image Dot(Transform parent, float x, float y, float size, Color color)
    {
        var rect = Px("Dot", parent, x, y, size, size);
        Fill(rect, Card, size * .5f);
        var inner = Stretch("Inner", rect, size * .14f);
        return Fill(inner, color, size * .36f);
    }

    public static void Divider(Transform parent, float x, float y, float w, Color? color = null)
    {
        var rect = Px("Divider", parent, x, y, w, 1.5f);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color ?? Line; image.raycastTarget = false;
    }

    /// <summary>Section heading: icon, serif title and a hairline running to <paramref name="lineEnd"/>.</summary>
    public static TMP_Text Section(Transform parent, string file, MainMenuIcon.Kind kind, string title, float x, float y, float lineEnd, Color iconColor)
    {
        Icon(parent, file, kind, iconColor, x, y + 3, 26);
        var label = Label("Section " + title, parent, title, 23, x + 36, y, 400, 32, Ink, true);
        label.enableAutoSizing = false;
        float textWidth = label.GetPreferredValues(title).x;
        float start = x + 36 + textWidth + 14;
        if (lineEnd > start) Divider(parent, start, y + 17, lineEnd - start);
        return label;
    }

    /// <summary>Vertical scroll area with a slim rounded scrollbar; returns the content rect (top-anchored).</summary>
    public static RectTransform Scroll(string name, Transform parent, float x, float y, float w, float h, out ScrollRect scroll)
    {
        var root = Px(name, parent, x, y, w, h);
        var viewport = Px("Viewport", root, 0, 0, w - 16, h);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, 0);
        var content = Px("Content", viewport, 0, 0, w - 16, h);

        var bar = Px("Scrollbar", root, w - 8, 0, 8, h);
        Fill(bar, LineSoft, 4).raycastTarget = true;
        var area = Stretch("Sliding Area", bar);
        var handle = Stretch("Handle", area);
        var handleImage = Fill(handle, new Color(.76f, .73f, .65f, 1f), 4);
        handleImage.raycastTarget = true;
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle; scrollbar.targetGraphic = handleImage;

        scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport; scroll.content = content;
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        return content;
    }

    public static Canvas Canvas(Transform parent, string name, int order)
    {
        var obj = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        obj.transform.SetParent(parent, false);
        var canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order;
        var scaler = obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        // Height-based, so the panels keep the same size on wide phones and 16:10 screens alike.
        scaler.matchWidthOrHeight = 1f;
        return canvas;
    }
}
