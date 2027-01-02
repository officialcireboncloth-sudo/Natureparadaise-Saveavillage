using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Gives the blacksmith and the lumber store the look of the other shops while playing. The parts from the scene keep their bindings and only get new places.</summary>
public static class UpgradeShopStage
{
    const float Left = 30f, Top = 190f, Wide = 800f, CardX = Left + Wide + 66f, CardW = 540f, CardH = 700f, Cell = 256f, Gap = 16f;

    static RectTransform Put(Component part, Transform parent, float x, float y, float w, float h)
    {
        if (part == null) return null;
        var r = (RectTransform)part.transform; r.SetParent(parent, false); r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, -y); r.gameObject.SetActive(true);
        return r;
    }

    static void Write(TMP_Text text, Transform parent, float size, float x, float y, float w, float h, Color color, TextAlignmentOptions align, bool lines = false)
    {
        if (text == null) return;
        Put(text, parent, x, y, w, h); text.font = GameLook.Font; text.fontStyle = FontStyles.Normal; text.color = color; text.alignment = align; text.raycastTarget = false;
        text.enableAutoSizing = true; text.fontSize = text.fontSizeMax = size; text.fontSizeMin = Mathf.Max(11, size * .68f);
        text.textWrappingMode = lines ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; text.overflowMode = TextOverflowModes.Ellipsis;
    }

    static void Face(Button button, Transform parent, float x, float y, float w, float h, float size, Color ink, float radius)
    {
        if (button == null) return;
        Put(button, parent, x, y, w, h); Smooth(button, radius); button.transform.localScale = Vector3.one;
        var label = button.GetComponentInChildren<TMP_Text>(true); if (label == null) return;
        Write(label, button.transform, size, 0, 0, 10, 10, ink, TextAlignmentOptions.Center);
        label.rectTransform.anchorMin = Vector2.zero; label.rectTransform.anchorMax = Vector2.one; label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
    }

    static void Smooth(Button button, float radius)
    {
        var face = button.GetComponent<Image>(); if (face == null) return;
        foreach (var shadow in button.GetComponents<Shadow>()) shadow.enabled = false;
        if (face is MainMenuRoundedImage own) { own.radius = radius; own.borderWidth = 0; own.sprite = null; own.color = Color.white; own.SetVerticesDirty(); }
        else { face.sprite = ShopPresentation.RoundSprite; face.type = Image.Type.Sliced; face.pixelsPerUnitMultiplier = 46f / Mathf.Max(1, radius); face.color = Color.white; }
        button.targetGraphic = face; face.raycastTarget = true;
    }

    /// <summary>White with brown letters when chosen.</summary>
    public static void Mark(Button button, bool on)
    {
        if (button == null) return;
        var colors = button.colors; colors.normalColor = colors.selectedColor = Color.white; colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f); colors.pressedColor = new Color(.85f, .85f, .85f); colors.disabledColor = new Color(1, 1, 1, .4f); button.colors = colors;
        var face = button.GetComponent<Image>(); face.color = on ? GameLook.Bright : ShopPresentation.Quiet; if (face is MainMenuRoundedImage own) { own.borderWidth = 0; own.SetVerticesDirty(); }
        var label = button.GetComponentInChildren<TMP_Text>(true); if (label != null) label.color = on ? GameLook.Brown : GameLook.Cream;
    }

    public static void Build(UpgradeShopFront f)
    {
        bool smith = f.kind == UpgradeShopKind.Blacksmith;
        var safe = f.uiRoot.GetComponentInChildren<SafeAreaFitter>(true)?.transform ?? f.uiRoot.transform; var canvas = f.uiRoot.GetComponentInChildren<Canvas>(true).transform;
        var old = new List<Transform>(); foreach (Transform child in safe) old.Add(child);
        HudCover.Put(f.uiRoot); MenuStage.Behind(canvas);
        var sheet = MenuStage.Sheet("Upgrade Shop", safe, CardX + CardW + Left, 1010);
        GameplayHUDStyle.Icon(ConnectStyle.Px("Shop Icon", sheet, Left, 40, 48, 48), smith ? MainMenuIcon.Kind.Settings : MainMenuIcon.Kind.Home, GameLook.Orange, Vector2.zero, Vector2.one);
        Write(f.heading, sheet, 42, Left + 66, 34, 620, 60, Color.white, TextAlignmentOptions.MidlineLeft);
        var coin = ConnectStyle.Px("Coin", sheet, CardX + CardW - 36, 46, 36, 36).gameObject.AddComponent<Image>(); coin.sprite = GameplayHUDStyle.CozyIcon("Coin"); coin.preserveAspect = true; coin.raycastTarget = false;
        Write(f.gold, sheet, 32, CardX, 38, CardW - 46, 52, Color.white, TextAlignmentOptions.MidlineRight);
        float x = Left;
        foreach (var (tab, text) in smith ? new[] { (f.upgradeTab, "Tingkatkan alat"), (f.materialsTab, "Beli bahan") } : new[] { (f.upgradeTab, "Rumah"), (f.structureBuild, "Bangun"), (f.structureUpgrade, "Tingkatkan bangunan") })
        {
            if (tab == null) continue; float w = text.Length * 12.5f + 52f;
            Face(tab, sheet, x, 112, w, 52, 22, GameLook.Cream, 24); var label = tab.GetComponentInChildren<TMP_Text>(true); if (label != null) label.text = text; Mark(tab, tab == f.upgradeTab); x += w + 12;
        }
        var card = MenuStage.Card(sheet, CardX, Top, CardW, CardH);
        for (int i = 0; i < f.cards.Count; i++)
        {
            Face(f.cards[i], sheet, Left + i % 3 * (Cell + Gap), Top + i / 3 * (Cell + Gap), Cell, Cell, 22, GameLook.Cream, 40);
            var r = (RectTransform)f.cards[i].transform; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition += new Vector2(Cell * .5f, -Cell * .5f);
            if (i < f.cardImages.Count) { Put(f.cardImages[i], r, 53, 24, 150, 150); MenuStage.Middle(f.cardImages[i]); f.cardImages[i].preserveAspect = true; }
            if (i < f.cardLabels.Count) Write(f.cardLabels[i], r, 23, 12, 188, Cell - 24, 48, GameLook.Cream, TextAlignmentOptions.Center);
        }
        if (smith) { Put(f.hero, card, 30, 22, 140, 140); MenuStage.Middle(f.hero); }
        else
        {
            if (f.hero != null) f.hero.gameObject.SetActive(false);
            for (int i = 0; i < 5; i++) f.ladder.Add(MenuStage.MakeLine(sheet, "House " + i, Left, Top + i * 122, Wide, 108, null));
        }
        if (f.hero != null) { f.hero.preserveAspect = true; f.hero.raycastTarget = false; }
        float from = smith ? 188 : 30;
        Write(f.selectionTitle, card, 29, from, 28, CardW - from - 26, 46, GameLook.Brown, TextAlignmentOptions.MidlineLeft);
        Write(f.comparison, card, 23, from, 78, CardW - from - 26, 36, GameLook.Action, TextAlignmentOptions.MidlineLeft);
        Write(f.timing, card, 18, from, 116, CardW - from - 26, 48, GameLook.BrownSoft, TextAlignmentOptions.MidlineLeft, true);
        Write(f.benefits, card, 19, 30, 180, CardW - 60, 180, GameLook.BrownSoft, TextAlignmentOptions.TopLeft, true);
        Write(f.requirements, card, 20, 30, 372, CardW - 60, 186, GameLook.Brown, TextAlignmentOptions.TopLeft, true);
        Face(f.confirm, card, 30, 572, CardW - 60, 66, 25, Color.white, 24); if (f.confirm != null) MenuStage.Dress(f.confirm, true);
        Write(f.balance, card, 18, 24, 646, CardW - 48, 30, GameLook.BrownSoft, TextAlignmentOptions.Center);
        Write(f.feedback, sheet, 22, Left, Top + CardH + 18, Wide, 44, GameLook.Orange, TextAlignmentOptions.MidlineLeft);
        foreach (var child in old) if (child != null && child.parent == safe && (f.background == null || child != f.background.transform)) child.gameObject.SetActive(false);
        if (f.merchantPortrait != null) f.merchantPortrait.gameObject.SetActive(false);
        if (smith) MenuStage.Hints(safe, ("A D", "Pilih alat", null), ("Enter", "Tingkatkan", f.Confirm), ("Esc", "Tutup", f.Close));
        else MenuStage.Hints(safe, ("Enter", "Tingkatkan", f.Confirm), ("Esc", "Tutup", f.Close));
    }
}
