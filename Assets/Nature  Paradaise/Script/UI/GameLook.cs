using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The one look of every menu, the same as the pause wheel: dark see-through panels, the chosen thing white with brown letters,
/// orange accents and round letters. The older style classes take their colours from here; change the look here only.
/// </summary>
public static class GameLook
{
    /// <summary>A panel over the game; <see cref="Solid"/> where something lies on top of another panel.</summary>
    public static readonly Color Glass = new(.085f, .070f, .068f, .88f), Solid = new(.115f, .096f, .092f, 1f);
    /// <summary>Tiles and lines on a panel: at rest, pressed in, under the pointer.</summary>
    public static readonly Color Tile = new(.200f, .172f, .162f, 1f), Sunk = new(.145f, .122f, .116f, 1f), Hover = new(.37f, .29f, .23f, 1f), Press = new(.29f, .22f, .17f, 1f);
    public static readonly Color Rule = new(1f, .93f, .87f, .14f);
    /// <summary>What is chosen, and the letters on it.</summary>
    public static readonly Color Bright = new(.975f, .965f, .955f, 1f), Brown = new(.25f, .15f, .07f, 1f), BrownSoft = new(.48f, .40f, .31f, 1f);
    public static readonly Color Cream = new(1f, .925f, .865f, 1f), Faint = new(.80f, .745f, .70f, 1f), Line = new(.84f, .79f, .75f, 1f);
    /// <summary>Accent for icons and letters; <see cref="Action"/> is the deeper one under white letters.</summary>
    public static readonly Color Orange = new(.93f, .67f, .42f, 1f), Action = new(.76f, .46f, .22f, 1f);
    public static readonly Color Gold = new(.96f, .76f, .38f, 1f), Red = new(.95f, .47f, .38f, 1f), Good = new(.62f, .82f, .46f, 1f);

    static TMP_FontAsset round, plain;
    static TMP_FontAsset Plain => plain != null ? plain : plain = Resources.Load<TMP_FontAsset>("UI/Fonts/NotoSans SDF") ?? TMP_Settings.defaultFontAsset;

    /// <summary>The round letters, made once from the font file; signs it lacks come from Noto Sans.</summary>
    public static TMP_FontAsset Font
    {
        get
        {
            if (round != null) return round;
            var source = Resources.Load<Font>("UI/Fonts/FredokaOne-Regular");
            if (source == null) return Plain;
            round = TMP_FontAsset.CreateFontAsset(source, 72, 8, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            if (round == null) return Plain;
            round.name = "Fredoka One (menu)";
            round.fallbackFontAssetTable = new List<TMP_FontAsset> { Plain };
            // It is heavy already: "bold" must not make it any thicker.
            round.boldStyle = 0f; round.boldSpacing = 0f;
            return round;
        }
    }

    static readonly Dictionary<ScriptableObject, ScriptableObject> themes = new();
    static readonly HashSet<string> surfaces = new() { "background", "panel", "card", "button", "slot", "headerPanel", "detailPanel", "transactionPanel", "productCard", "selectedProductCard",
        "categoryTab", "buyButton", "bitePanel", "notificationPanel", "logo", "leafIcon", "leafDecoration", "decoration" };

    /// <summary>A screen's theme with its icons, but the surfaces and colours of this look. Works on a copy; the file keeps what it has.</summary>
    public static T Theme<T>(T theme) where T : ScriptableObject
    {
        if (theme == null) return null;
        if (themes.TryGetValue(theme, out var made) && made != null) return (T)made;
        var copy = Object.Instantiate(theme); copy.hideFlags = HideFlags.HideAndDontSave;
        foreach (var field in copy.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (field.FieldType == typeof(Sprite)) { if (surfaces.Contains(field.Name)) field.SetValue(copy, null); }
            else if (field.FieldType == typeof(Color)) field.SetValue(copy, field.Name switch
            {
                "panel" or "panelColor" => Glass, "text" or "textColor" => Cream, "muted" => Faint, "border" or "selectedBorder" => Color.clear,
                "selected" or "selectedRow" => Hover, "row" => Tile, "accentColor" or "active" or "mountRow" => Action, _ => field.GetValue(copy)
            });
        }
        themes[theme] = copy;
        return copy;
    }

    /// <summary>A short row of stars from the top left corner of <paramref name="parent"/>; the letters have no star sign.</summary>
    public static void Stars(Transform parent, int count, float x, float y, float size, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            var star = ConnectStyle.Px("Star", parent, x + i * (size + 1f), y, size, size).gameObject.AddComponent<Image>();
            star.sprite = ConnectStyle.Sprite("ic_bintang_isi") ?? ConnectStyle.Sprite("ic_bintang"); star.color = color; star.preserveAspect = true; star.raycastTarget = false;
        }
    }

    /// <summary>A rating as in a shop: always five stars in a row, the ones not earned left empty.</summary>
    public static void Rating(Transform parent, int got, float x, float y, float size, Color color)
    {
        Stars(parent, 5, x, y, size, color);
        for (int i = 0; i < 5; i++)
        {
            var star = parent.GetChild(parent.childCount - 5 + i).GetComponent<Image>();
            if (i >= got) star.color = new Color(.16f, .13f, .12f, .55f);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { round = null; plain = null; themes.Clear(); }
}
