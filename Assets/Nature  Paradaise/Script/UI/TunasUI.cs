using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Parts of the shipping bin and mailbox screens, placed by shares of the parent, in the one look of the game (<see cref="GameLook"/>).
/// </summary>
public static class TunasUI
{
    // Wood and metal, sampled from the Tunas albedo.
    public static readonly Color Walnut = GameLook.Sunk;
    public static readonly Color WalnutDark = GameLook.Solid;
    public static readonly Color Oak = GameLook.Glass;
    public static readonly Color OakLight = GameLook.Tile;
    public static readonly Color Teal = GameLook.Press;
    public static readonly Color TealLight = GameLook.Action;
    public static readonly Color Brass = GameLook.Orange;
    // Paper and ink.
    public static readonly Color Paper = GameLook.Cream;
    public static readonly Color PaperShade = GameLook.Tile;
    public static readonly Color PaperLine = GameLook.Rule;
    public static readonly Color Ink = GameLook.Cream;
    public static readonly Color InkSoft = GameLook.Faint;
    public static readonly Color StampRed = GameLook.Orange;
    public static readonly Color Sage = GameLook.Good;
    public static readonly Color Shadow = new(.08f, .04f, .02f, .35f);

    static TMP_FontAsset serif;
    public static TMP_FontAsset Serif => serif != null ? serif : serif = Resources.Load<TMP_FontAsset>("UI/Fonts/Fraunces SDF") ?? TMP_Settings.defaultFontAsset;

    /// <summary>Overlay canvas with a warm dim, a safe area and an EventSystem if the scene has none.</summary>
    public static RectTransform Canvas(GameObject owner, int order, out RectTransform safe)
    {
        var canvas = owner.AddComponent<UnityEngine.Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = order; HudCover.Put(owner);
        var scaler = owner.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        owner.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null) new GameObject("EventSystem_Tunas", typeof(EventSystem), typeof(StandaloneInputModule));
        var root = (RectTransform)owner.transform;
        var dim = Rect("Dim", root, 0, 0, 1, 1).gameObject.AddComponent<Image>();
        dim.color = new Color(.06f, .05f, .05f, .42f);
        safe = Rect("Safe Area", root, 0, 0, 1, 1);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        return root;
    }

    public static RectTransform Rect(string name, Transform parent, float x1, float y1, float x2, float y2) =>
        GameplayHUDStyle.Rect(name, parent, new Vector2(x1, y1), new Vector2(x2, y2));

    public static MainMenuRoundedImage Fill(RectTransform rect, Color color, float radius = 10f)
    {
        var image = rect.gameObject.AddComponent<MainMenuRoundedImage>();
        image.color = color;
        image.radius = radius;
        image.borderWidth = 0f;
        image.borderColor = Color.clear;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>Soft drop shadow behind a rect, offset down-right like light from the top-left.</summary>
    public static void DropShadow(RectTransform rect, float radius = 14f, float offset = 7f)
    {
        var shadow = Rect(rect.name + " Shadow", rect.parent, 0, 0, 0, 0);
        shadow.anchorMin = rect.anchorMin; shadow.anchorMax = rect.anchorMax;
        shadow.offsetMin = rect.offsetMin + new Vector2(offset * .6f, -offset);
        shadow.offsetMax = rect.offsetMax + new Vector2(offset * .6f, -offset);
        shadow.localRotation = rect.localRotation;
        shadow.SetSiblingIndex(rect.GetSiblingIndex());
        Fill(shadow, Shadow, radius);
    }

    /// <summary>A walnut board: dark rim, oak face with plank lines, brass rivets in the corners.</summary>
    public static RectTransform Board(string name, Transform parent, float x1, float y1, float x2, float y2, int planks = 5)
    {
        var rect = Rect(name, parent, x1, y1, x2, y2);
        Fill(rect, GameLook.Glass, 26f).raycastTarget = true;
        return Rect("Face", rect, 0, 0, 1, 1);
    }

    /// <summary>Brass rivet placed in pixels from an anchor corner.</summary>
    public static void Rivet(RectTransform parent, float x, float y, Vector2 anchor, float size = 13f)
    {
        var rivet = Rect("Rivet", parent, anchor.x, anchor.y, anchor.x, anchor.y);
        rivet.sizeDelta = new Vector2(size, size);
        rivet.anchoredPosition = new Vector2(x, y);
        Fill(rivet, new Color(.42f, .27f, .10f, 1f), size * .5f);
        var shine = Rect("Shine", rivet, .2f, .3f, .8f, .9f);
        Fill(shine, Brass, size * .3f);
    }

    /// <summary>Vertical teal strap with brass edges, like the bands on the chest.</summary>
    public static void Strap(Transform parent, float x, float width = .035f)
    {
        var strap = Rect("Strap", parent, x - width * .5f, 0, x + width * .5f, 1);
        Fill(strap, Teal, 3f);
        var line = Rect("Edge", strap, .12f, 0, .2f, 1);
        Fill(line, new Color(Brass.r, Brass.g, Brass.b, .7f), 0f);
    }

    /// <summary>Cream paper, tilted by a degree or two, with faint ruled lines when asked.</summary>
    public static RectTransform PaperSheet(string name, Transform parent, float x1, float y1, float x2, float y2, float tilt = 0f, int ruled = 0)
    {
        var rect = Rect(name, parent, x1, y1, x2, y2);
        Fill(rect, GameLook.Glass, 26f).raycastTarget = true;
        for (int i = 1; i <= ruled; i++)
        {
            float y = 1f - i / (float)(ruled + 1);
            var line = Rect("Rule", rect, .05f, y, .95f, y);
            line.offsetMin = new Vector2(0, -.6f); line.offsetMax = new Vector2(0, .6f);
            Fill(line, PaperLine, 0f);
        }
        return rect;
    }

    /// <summary>Outline drawn as a coloured fill with a background-coloured fill inset on top (rounded images fade their own border with the fill).</summary>
    public static void Ring(RectTransform rect, Color line, Color background, float width, float radius, float inset)
    {
        var outer = Rect("Ring", rect, 0, 0, 1, 1);
        outer.offsetMin = new Vector2(inset, inset); outer.offsetMax = new Vector2(-inset, -inset);
        Fill(outer, line, radius);
        var inner = Rect("Inside", outer, 0, 0, 1, 1);
        inner.offsetMin = new Vector2(width, width); inner.offsetMax = new Vector2(-width, -width);
        Fill(inner, background, Mathf.Max(0f, radius - width));
    }

    public static TMP_Text Label(Transform parent, string value, float size, float x1, float y1, float x2, float y2,
        Color? color = null, bool serifFont = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        var text = GameplayHUDStyle.Text("Label", parent, value, size, new Vector2(x1, y1), new Vector2(x2, y2));
        // One clear sans (Noto Sans) like the Nature Connect panels; former serif headings use its bold weight.
        text.font = ConnectStyle.Sans;
        if (serifFont) { text.fontStyle = FontStyles.Bold; }
        text.color = color ?? Ink;
        text.alignment = align;
        text.richText = true;
        return text;
    }

    /// <summary>Round ink stamp ("DIKIRIM 06.00"), tilted, for receipts and letters.</summary>
    public static RectTransform Stamp(Transform parent, string line1, string line2, float cx, float cy, float size, float tilt, Color? color = null)
    {
        var c = color ?? StampRed;
        var rect = Rect("Stamp", parent, cx, cy, cx, cy);
        rect.sizeDelta = new Vector2(size, size);
        rect.localRotation = Quaternion.Euler(0, 0, tilt);
        Ring(rect, c, GameLook.Solid, 3.5f, size * .5f, 0f);
        var inner = Rect("Inner", rect, .1f, .1f, .9f, .9f);
        Ring(inner, c, GameLook.Solid, 1.5f, size * .4f, 0f);
        Label(rect, line1, size * .15f, .1f, .5f, .9f, .74f, c, true, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        Label(rect, line2, size * .2f, .1f, .24f, .9f, .52f, c, true, TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
        return rect;
    }

    public static Image Icon(Transform parent, Sprite sprite, float x1, float y1, float x2, float y2)
    {
        var image = Rect("Icon", parent, x1, y1, x2, y2).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        return image;
    }

    public enum Tone { Teal, Brass, Paper, Wood }

    /// <summary>Chunky button with a darker lip underneath so it looks pressable.</summary>
    public static Button Button(Transform parent, string label, float x1, float y1, float x2, float y2, UnityAction action, Tone tone = Tone.Teal, float fontSize = 24f)
    {
        Color face = tone is Tone.Brass or Tone.Teal ? GameLook.Action : GameLook.Tile;
        Color lip = tone is Tone.Brass or Tone.Teal ? new Color(.50f, .29f, .13f) : GameLook.Sunk;
        Color ink = tone is Tone.Brass or Tone.Teal ? Color.white : GameLook.Cream;

        var rect = Rect(label + " Button", parent, x1, y1, x2, y2);
        Fill(rect, lip, 16f);
        var top = Rect("Face", rect, 0, 0, 1, 1);
        top.offsetMin = new Vector2(0, 2);
        var image = Fill(top, face, 16f);
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(.86f, .86f, .86f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color(.82f, .82f, .82f);
        colors.disabledColor = new Color(.62f, .62f, .62f, .55f);
        colors.colorMultiplier = 1.16f;
        colors.fadeDuration = .06f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        rect.gameObject.AddComponent<MainMenuButtonAudio>();
        if (action != null) button.onClick.AddListener(action);
        var text = Label(top, label, fontSize, .04f, .04f, .96f, .96f, ink, true, TextAlignmentOptions.Center);
        text.fontStyle = FontStyles.Bold;
        return button;
    }

    public static string Gold(int amount) => amount.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("id-ID")) + " G";
}
