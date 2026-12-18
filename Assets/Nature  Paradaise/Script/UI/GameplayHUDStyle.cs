using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared typography and painted surfaces for gameplay HUD and runtime menus.</summary>
public static class GameplayHUDStyle
{
    // Visual rules shared by HUD, inventory and every runtime modal.
    public static readonly Color Modal = new(.10f, .16f, .19f, .97f);
    public static readonly Color Card = new(.20f, .28f, .30f, .94f);
    public static readonly Color TextColor = new(.95f, .94f, .89f, 1f);
    public static readonly Color Muted = new(.70f, .76f, .75f, 1f);
    public const float CornerRadius = 12f;
    static Sprite panelArtwork, paperArtwork, buttonArtwork;
    public static Sprite PanelArtwork => panelArtwork != null ? panelArtwork :
        panelArtwork = Resources.Load<Sprite>("UI/GameplaySkin/Panel_Forest");
    public static Sprite PaperArtwork => paperArtwork != null ? paperArtwork :
        paperArtwork = Resources.Load<Sprite>("UI/GameplaySkin/Panel_Paper");
    public static Sprite ButtonArtwork => buttonArtwork != null ? buttonArtwork :
        buttonArtwork = Resources.Load<Sprite>("UI/GameplaySkin/Button_Sage");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void InstallVisualRules()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= ApplyScene;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += ApplyScene;
    }

    static void ApplyScene(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects()) ApplyHierarchy(root);
    }

    public static void ApplyHierarchy(GameObject root)
    {
        foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
        {
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
                Typography(text, text.enableAutoSizing ? text.fontSizeMax : text.fontSize);
            foreach (var button in canvas.GetComponentsInChildren<Button>(true)) ButtonStates(button);
        }
    }

    public static void Typography(TMP_Text text, float size)
    {
        if (size <= 0) return;
        // Do not shrink long content to tiny text; scroll areas own full descriptions.
        if (text.enableAutoSizing) text.fontSizeMin = Mathf.Min(size, Mathf.Max(14, size * .85f));
        if (text.textWrappingMode == TextWrappingModes.NoWrap && text.overflowMode == TextOverflowModes.Overflow)
            text.overflowMode = TextOverflowModes.Ellipsis;
    }

    public static void ButtonStates(Button button)
    {
        if (button.targetGraphic is MainMenuRoundedImage surface && surface.sprite == null && surface.radius > 0f)
        {
            surface.sprite = ButtonArtwork;
            surface.type = Image.Type.Sliced;
            surface.pixelsPerUnitMultiplier = 2f;
        }
        var colors = button.colors;
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = .12f;
        button.colors = colors;
    }

    // Backdrops cover the viewport; safe-area padding belongs to content only.
    public static void FullScreenBackground(Image image)
    {
        if (image == null) return;
        var canvas = image.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        var rect = image.rectTransform;
        rect.SetParent(canvas.transform, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        image.type = Image.Type.Simple; image.preserveAspect = false;
        foreach (var effect in image.GetComponents<Shadow>()) effect.enabled = false;
        if (image is MainMenuRoundedImage rounded)
        { rounded.radius = 0; rounded.borderWidth = 0; rounded.SetVerticesDirty(); }
    }
    public static readonly Color Panel = new(.20f, .25f, .21f, .56f);
    public static readonly Color Slot = new(.28f, .33f, .28f, .46f);
    public static readonly Color Accent = new(.64f, .78f, .52f, 1f);

    // ---- Main HUD palette: warm cream paper, plum ink, walnut rim (like a painted wooden sign) ----
    public static readonly Color HudPaper = new(.985f, .945f, .86f, .97f);
    public static readonly Color HudPaperDeep = new(.94f, .87f, .74f, 1f);
    public static readonly Color HudRim = new(.52f, .33f, .24f, 1f);
    public static readonly Color HudInk = new(.37f, .15f, .22f, 1f);
    public static readonly Color HudInkSoft = new(.56f, .38f, .40f, 1f);
    public static readonly Color HudGold = new(.86f, .62f, .18f, 1f);
    public static readonly Color HudSelected = new(1f, .80f, .38f, 1f);
    public static readonly Color HudShadow = new(.18f, .10f, .08f, .28f);
    public static readonly Color HudSoftShadow = new(.10f, .08f, .06f, .16f);
    // Dark translucent glass used for the status and gold bars (concept art).
    public static readonly Color HudGlass = new(.12f, .16f, .13f, .55f);
    // Soft sage highlight for the selected hotbar slot.
    public static readonly Color HudSlotSelected = new(.62f, .78f, .58f, .75f);

    static readonly System.Collections.Generic.Dictionary<string, Sprite> cozyIcons = new();
    /// <summary>Painted cozy icon from Resources/UI/CozyIcons (e.g. "Heart", "Stamina", "Coin", "Hand").</summary>
    public static Sprite CozyIcon(string name)
    {
        if (cozyIcons.TryGetValue(name, out var s) && s != null) return s;
        s = Resources.Load<Sprite>("UI/CozyIcons/" + name) ?? Resources.Load<Sprite>("UI/CozyIcons/HUD10/" + name);
        cozyIcons[name] = s;
        return s;
    }

    /// <summary>Adds a preserve-aspect Image showing a cozy icon; returns null when the sprite is missing.</summary>
    public static Image CozyImage(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var sprite = CozyIcon(name);
        if (sprite == null) return null;
        var rect = Rect(name + " Icon", parent, min, max);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
        return image;
    }

    /// <summary>
    /// A hand-painted looking card: soft drop shadow, walnut rim and cream paper with a faint inner line.
    /// Returns the paper surface so callers can tint it; content goes inside the returned rect's parent.
    /// </summary>
    public static MainMenuRoundedImage HudCard(RectTransform rect, float radius = 16f, Color? paper = null, float rim = 2.5f)
    {
        // Clean look: no outline/rim, just a soft drop shadow under translucent cream paper.
        var shadow = Rect("Shadow", rect, Vector2.zero, Vector2.one);
        shadow.offsetMin = new Vector2(0f, -3f); shadow.offsetMax = new Vector2(0f, -1f);
        shadow.SetAsFirstSibling();
        var shade = Surface(shadow, HudSoftShadow, radius); shade.borderWidth = 0f;
        var paperRect = Rect("Paper", rect, Vector2.zero, Vector2.one);
        paperRect.SetSiblingIndex(1);
        var surface = Surface(paperRect, paper ?? HudPaper, radius);
        surface.borderWidth = 0f;
        return surface;
    }

    /// <summary>Plum text for cream HUD cards.</summary>
    public static TMP_Text HudText(string name, Transform parent, string value, float size, Vector2 min, Vector2 max, bool bold = false)
    {
        var text = Text(name, parent, value, size, min, max);
        text.color = HudInk;
        if (bold) text.fontStyle = FontStyles.Bold;
        return text;
    }

    public static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public static MainMenuRoundedImage Surface(RectTransform rect, Color color, float radius = CornerRadius,
        Sprite artwork = null)
    {
        var image = rect.gameObject.AddComponent<MainMenuRoundedImage>();
        image.color = color; image.radius = radius;
        // The pale master keeps the existing state tints and opacity meaningful across older menus.
        if (artwork == null && radius > 0f && (color == Modal || color == Card)) artwork = PaperArtwork;
        image.sprite = artwork;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 2f;
        image.borderColor = Color.clear;
        image.borderWidth = 0f;
        image.raycastTarget = false;
        return image;
    }

    public static TMP_Text Text(string name, Transform parent, string value, float size, Vector2 min, Vector2 max)
    {
        var rect = Rect(name, parent, min, max);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset; text.text = value; text.fontSize = size;
        text.color = TextColor; text.alignment = TextAlignmentOptions.MidlineLeft;
        text.raycastTarget = false;
        text.enableAutoSizing = true; text.fontSizeMin = Mathf.Min(size, Mathf.Max(14, size * .85f)); text.fontSizeMax = size;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    public static void Icon(Transform parent, MainMenuIcon.Kind kind, Color color, Vector2 min, Vector2 max)
    {
        var rect = Rect(kind + " Icon", parent, min, max);
        rect.gameObject.AddComponent<CanvasRenderer>();
        var icon = rect.gameObject.AddComponent<MainMenuIcon>(); icon.kind = kind;
        icon.color = color; icon.raycastTarget = false;
    }
}
