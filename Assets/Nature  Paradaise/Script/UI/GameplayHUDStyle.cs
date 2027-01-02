using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared typography and painted surfaces for gameplay HUD and runtime menus.</summary>
public static class GameplayHUDStyle
{
    // Visual rules shared by HUD, inventory and every runtime modal.
    public static readonly Color Modal = GameLook.Glass;
    public static readonly Color Card = GameLook.Tile;
    public static readonly Color TextColor = GameLook.Cream;
    public static readonly Color Muted = GameLook.Faint;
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
            bool screen = canvas.renderMode != RenderMode.WorldSpace;
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>(true))
            {
                // Signs in the world keep their own letters.
                if (screen && text.font != GameLook.Font) text.font = GameLook.Font;
                Typography(text, text.enableAutoSizing ? text.fontSizeMax : text.fontSize);
            }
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
    public static readonly Color Panel = new(.085f, .070f, .068f, .62f);
    public static readonly Color Slot = new(1f, .95f, .90f, .09f);
    public static readonly Color Accent = GameLook.Orange;

    // ---- Main HUD palette: the same dark panels and cream letters as the menus ----
    public static readonly Color HudPaper = GameLook.Glass;
    public static readonly Color HudPaperDeep = GameLook.Tile;
    public static readonly Color HudRim = GameLook.Hover;
    public static readonly Color HudInk = GameLook.Cream;
    public static readonly Color HudInkSoft = GameLook.Faint;
    public static readonly Color HudGold = GameLook.Gold;
    public static readonly Color HudSelected = GameLook.Bright;
    public static readonly Color HudShadow = new(.18f, .10f, .08f, .28f);
    public static readonly Color HudSoftShadow = new(.10f, .08f, .06f, .16f);
    // Dark translucent glass used for the status and gold bars (concept art).
    public static readonly Color HudGlass = new(.085f, .070f, .068f, .58f);
    // Soft sage highlight for the selected hotbar slot.
    public static readonly Color HudSlotSelected = GameLook.Bright;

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
        text.font = GameLook.Font; text.text = value; text.fontSize = size;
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
