using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The parts the bag, the chests, the kitchen and the shops are made of: the blurred world behind, see-through tiles with one white tile,
/// round category buttons, one cream card for what is chosen and small keys in the corner. Sizes are pixels from the top left.
/// </summary>
public static class MenuStage
{
    public static bool Phone => Application.isMobilePlatform;
    static readonly Color Some = new(1f, .965f, .91f, .14f), None = new(1f, .965f, .91f, .055f), Over = new(1f, .965f, .91f, .27f);
    static readonly Color Shade = new(.07f, .05f, .045f, .70f);

    // ---------- Behind ----------

    /// <summary>Makes <paramref name="screen"/> a whole screen in this look and returns its safe area. Switch it off first when it is not to open at once.</summary>
    public static RectTransform Open(GameObject screen, int order)
    {
        var canvas = screen.GetComponent<Canvas>(); if (canvas == null) canvas = screen.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = order; HudCover.Put(screen);
        var scaler = screen.GetComponent<CanvasScaler>(); if (scaler == null) scaler = screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        if (screen.GetComponent<GraphicRaycaster>() == null) screen.AddComponent<GraphicRaycaster>();
        if (EventSystem.current == null) new GameObject("EventSystem_Menu", typeof(EventSystem), typeof(StandaloneInputModule));
        Behind(screen.transform);
        var safe = GameplayHUDStyle.Rect("Safe Area", screen.transform, Vector2.zero, Vector2.one); safe.gameObject.AddComponent<SafeAreaFitter>();
        return safe;
    }

    /// <summary>One soft picture of the world. Give it back with RenderTexture.ReleaseTemporary.</summary>
    public static RenderTexture World()
    {
        Camera eye = Camera.main;
        if (eye == null) return null;
        int w = Mathf.Max(64, Screen.width / 4), h = Mathf.Max(64, Screen.height / 4);
        RenderTexture sharp = RenderTexture.GetTemporary(w, h, 24), was = eye.targetTexture;
        eye.targetTexture = sharp; eye.Render(); eye.targetTexture = was;
        // Smaller and smaller, then back: every step smooths.
        RenderTexture now = sharp;
        foreach (int part in new[] { 2, 4, 8, 12, 8, 4, 2 })
        {
            RenderTexture next = RenderTexture.GetTemporary(Mathf.Max(8, w / part), Mathf.Max(8, h / part), 0);
            next.filterMode = now.filterMode = FilterMode.Bilinear;
            Graphics.Blit(now, next); RenderTexture.ReleaseTemporary(now); now = next;
        }
        return now;
    }

    /// <summary>The blurred, darkened world under everything else of <paramref name="canvas"/>; taken anew each time the screen opens.</summary>
    public static void Behind(Transform canvas, bool catches = true)
    {
        var shade = GameplayHUDStyle.Rect("Shade", canvas, Vector2.zero, Vector2.one); shade.SetAsFirstSibling();
        var dark = shade.gameObject.AddComponent<Image>(); dark.color = Shade; dark.raycastTarget = catches;
        var world = GameplayHUDStyle.Rect("Blurred World", canvas, Vector2.zero, Vector2.one); world.SetAsFirstSibling();
        world.gameObject.AddComponent<RawImage>().raycastTarget = false;
        world.gameObject.AddComponent<BlurredWorld>();
    }

    /// <summary>An area in the middle that shrinks until it fits the screen.</summary>
    public static RectTransform Sheet(string name, Transform safe, float w, float h)
    {
        var sheet = GameplayHUDStyle.Rect(name, safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        sheet.sizeDelta = new Vector2(w, h);
        sheet.gameObject.AddComponent<MenuSheet>();
        return sheet;
    }

    // ---------- Words ----------

    public static TMP_Text Words(Transform parent, string text, float size, float x, float y, float w, float h, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool lines = false)
    {
        var label = ConnectStyle.Label("Text", parent, text, size, x, y, w, h, color, false, false, align);
        if (lines) { label.textWrappingMode = TextWrappingModes.Normal; label.lineSpacing = 6f; }
        return label;
    }

    /// <summary>The name of the screen with its orange icon; the returned text is the small grey one behind it.</summary>
    public static TMP_Text Title(Transform sheet, string text, string file, MainMenuIcon.Kind icon, float x, float y)
    {
        var row = Row("Title", sheet, x, y, 900, 60, 16, TextAnchor.MiddleLeft);
        var picture = ConnectStyle.Icon(row, file, icon, GameLook.Orange, 0, 0, 48); Size(picture, 48, 48);
        Free(Words(row, text, 44, 0, 0, 10, 60, Color.white), 44);
        return Free(Words(row, "", 24, 0, 0, 10, 60, new Color(1f, .96f, .9f, .68f)), 24);
    }

    static TMP_Text Free(TMP_Text label, float size)
    {
        // Takes the room its words need.
        label.enableAutoSizing = false; label.fontSize = size; label.overflowMode = TextOverflowModes.Overflow; label.alignment = TextAlignmentOptions.Left;
        return label;
    }

    public static RectTransform Row(string name, Transform parent, float x, float y, float w, float h, float gap, TextAnchor side)
    {
        var row = ConnectStyle.Px(name, parent, x, y, w, h);
        Flow(row, gap, side);
        return row;
    }

    static HorizontalLayoutGroup Flow(RectTransform row, float gap, TextAnchor side)
    {
        var flow = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        flow.spacing = gap; flow.childAlignment = side; flow.childControlWidth = flow.childControlHeight = true;
        flow.childForceExpandWidth = flow.childForceExpandHeight = false;
        return flow;
    }

    public static void Size(Component part, float w, float h)
    {
        var size = part.GetComponent<LayoutElement>(); if (size == null) size = part.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.preferredWidth = w; size.minHeight = size.preferredHeight = h;
    }

    /// <summary>A coin and an amount; switch off the parent of the returned text when there is nothing to pay.</summary>
    public static TMP_Text Price(Transform parent, float x, float y, float w, float h, float size, Color color, TextAnchor side = TextAnchor.MiddleLeft)
    {
        var row = Row("Price", parent, x, y, w, h, 9, side);
        var coin = ConnectStyle.Px("Coin", row, 0, 0, size, size).gameObject.AddComponent<Image>();
        coin.sprite = GameplayHUDStyle.CozyIcon("Coin"); coin.preserveAspect = true; coin.raycastTarget = false; Size(coin, size * 1.1f, size * 1.1f);
        return Free(Words(row, "", size, 0, 0, 10, h, color), size);
    }

    /// <summary>Small keys with a word, in the bottom right corner. They are buttons too; on a phone only the words are there.</summary>
    public static RectTransform Hints(Transform safe, params (string key, string text, Action go)[] hints)
    {
        var row = GameplayHUDStyle.Rect("Hints", safe, new Vector2(1, 0), new Vector2(1, 0));
        row.pivot = new Vector2(1, 0); row.sizeDelta = new Vector2(1300, 46); row.anchoredPosition = new Vector2(-40, 26);
        Flow(row, Phone ? 14 : 26, TextAnchor.MiddleRight);
        foreach (var (key, text, go) in hints)
        {
            if (Phone && go == null) continue;
            var one = ConnectStyle.Px(text, row, 0, 0, 10, 46); var flow = Flow(one, 10, TextAnchor.MiddleCenter);
            Graphic face;
            if (Phone)
            {
                flow.padding = new RectOffset(24, 24, 8, 8);
                face = ConnectStyle.Fill(one, Over, 23);
            }
            else
            {
                face = one.gameObject.AddComponent<Image>(); face.color = Color.clear;
                var cap = ConnectStyle.Px("Key", one, 0, 0, 10, 34); ConnectStyle.Fill(cap, GameLook.Bright, 9);
                Flow(cap, 0, TextAnchor.MiddleCenter).padding = new RectOffset(11, 11, 4, 4);
                Free(Words(cap, key, 18, 0, 0, 10, 26, GameLook.Brown, TextAlignmentOptions.Center), 18);
            }
            Free(Words(one, text, 21, 0, 0, 10, 30, Color.white), 21);
            face.raycastTarget = go != null;
            if (go == null) continue;
            var button = one.gameObject.AddComponent<Button>(); button.targetGraphic = face; button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => go()); one.gameObject.AddComponent<MainMenuButtonAudio>();
        }
        return row;
    }

    // ---------- Tiles ----------

    public sealed class Tile
    {
        public RectTransform rect;
        public Button button;
        public MainMenuRoundedImage fill;
        public Image picture;
        public TMP_Text count, word;
        public bool captioned;
        RectTransform stars; Vector2 middle, corner;

        /// <summary>The stars of what lies here, in a row under its picture; the number goes to the upper corner meanwhile.</summary>
        public void Rate(int got)
        {
            float size = rect.sizeDelta.x, one = size * .135f;
            if (stars == null)
            {
                if (got <= 0) return;
                middle = picture.rectTransform.anchoredPosition; corner = count.rectTransform.anchoredPosition;
                stars = ConnectStyle.Px("Stars", rect, (size - one * 5f - 4f) * .5f, size * .815f, one * 5f + 4f, one);
            }
            MenuStage.Stars(stars, got, one, GameLook.Gold);
            picture.rectTransform.anchoredPosition = middle + (got > 0 ? Vector2.up * size * .05f : Vector2.zero);
            count.rectTransform.anchoredPosition = got > 0 ? new Vector2(corner.x, -size * .03f) : corner;
        }

        /// <summary>White when chosen, faint when empty, dim when it cannot be used here.</summary>
        public void Paint(Sprite sprite, string amount, string name, bool on, bool dim = false, bool over = false)
        {
            bool some = sprite != null || !string.IsNullOrEmpty(name);
            fill.color = on ? GameLook.Bright : over ? Over : some ? Some : None;
            rect.localScale = Vector3.one * (on ? 1.07f : 1f);
            picture.sprite = sprite; picture.enabled = sprite != null; picture.color = new Color(1, 1, 1, dim ? .32f : 1f);
            count.text = amount; count.color = on ? GameLook.Brown : new Color(1, 1, 1, dim ? .5f : 1f);
            word.text = sprite == null || captioned ? name : ""; word.color = on ? GameLook.Brown : new Color(GameLook.Cream.r, GameLook.Cream.g, GameLook.Cream.b, dim && captioned ? .65f : 1f);
        }
    }

    public static Tile MakeTile(string name, Transform parent, float x, float y, float size, Action click, bool caption = false)
    {
        var tile = new Tile { rect = ConnectStyle.Px(name, parent, x, y, size, size) };
        // Grows from its middle.
        tile.rect.pivot = new Vector2(.5f, .5f); tile.rect.anchoredPosition = new Vector2(x + size * .5f, -y - size * .5f);
        tile.fill = ConnectStyle.Fill(tile.rect, Some, size * .23f); tile.fill.raycastTarget = true;
        tile.button = tile.rect.gameObject.AddComponent<Button>(); tile.button.targetGraphic = tile.fill; tile.button.transition = Selectable.Transition.None;
        tile.button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (click != null) tile.button.onClick.AddListener(() => click());
        float inset = size * .16f;
        tile.picture = ConnectStyle.Px("Picture", tile.rect, inset, inset, size - inset * 2, size - inset * 2).gameObject.AddComponent<Image>();
        Middle(tile.picture); tile.picture.preserveAspect = true; tile.picture.raycastTarget = false;
        tile.word = Words(tile.rect, "", size * .15f, 7, 7, size - 14, size - 14, GameLook.Cream, TextAlignmentOptions.Center, true);
        tile.count = Words(tile.rect, "", size * .21f, 8, size * .68f, size - 17, size * .28f, Color.white, TextAlignmentOptions.MidlineRight);
        if (!caption) return tile;
        // Big tiles carry the name under the picture.
        float big = size * .6f; tile.captioned = true;
        tile.picture.rectTransform.sizeDelta = new Vector2(big, big); tile.picture.rectTransform.anchoredPosition = new Vector2(size * .5f, -size * .08f - big * .5f);
        var line = tile.word.rectTransform; line.anchoredPosition = new Vector2(8, -size * .7f); line.sizeDelta = new Vector2(size - 16, size * .27f);
        tile.word.fontSize = tile.word.fontSizeMax = Mathf.Min(23, size * .12f); tile.word.fontSizeMin = 12; tile.word.lineSpacing = 0;
        return tile;
    }

    /// <summary>A thin bar that fills up; <paramref name="bright"/> on the cream card.</summary>
    public sealed class Meter { public RectTransform root, fill; public void Set(float part) { fill.anchorMax = new Vector2(Mathf.Clamp01(part), 1); fill.gameObject.SetActive(part > .01f); } }
    public static Meter MakeMeter(Transform parent, float x, float y, float w, float h, Color color, bool bright = false)
    {
        var root = ConnectStyle.Px("Meter", parent, x, y, w, h); ConnectStyle.Fill(root, bright ? new Color(.25f, .15f, .07f, .14f) : new Color(0, 0, 0, .35f), h * .5f);
        var fill = GameplayHUDStyle.Rect("Fill", root, Vector2.zero, Vector2.one); ConnectStyle.Fill(fill, color, h * .5f);
        return new Meter { root = root, fill = fill };
    }

    /// <summary>A line of a list: white when chosen.</summary>
    public sealed class Line
    {
        public RectTransform rect; public Button button; public MainMenuRoundedImage fill; public TMP_Text title, note, side; public Image picture;
        public void Paint(bool on, bool dim = false)
        {
            fill.color = on ? GameLook.Bright : dim ? None : Some; rect.localScale = Vector3.one * (on ? 1.02f : 1f);
            title.color = on ? GameLook.Brown : new Color(1, 1, 1, dim ? .45f : 1f);
            note.color = on ? GameLook.BrownSoft : new Color(1f, .95f, .88f, dim ? .4f : .75f); side.color = on ? GameLook.Action : new Color(.96f, .76f, .38f, dim ? .4f : 1f);
            if (picture != null) picture.color = new Color(1, 1, 1, dim ? .4f : 1f);
        }
    }
    public static Line MakeLine(Transform parent, string name, float x, float y, float w, float h, Action click, bool picture = false)
    {
        var line = new Line { rect = ConnectStyle.Px(name, parent, x, y, w, h) };
        line.rect.pivot = new Vector2(.5f, .5f); line.rect.anchoredPosition = new Vector2(x + w * .5f, -y - h * .5f);
        line.fill = ConnectStyle.Fill(line.rect, Some, 22); line.fill.raycastTarget = click != null;
        if (click != null)
        {
            line.button = line.rect.gameObject.AddComponent<Button>(); line.button.targetGraphic = line.fill; line.button.transition = Selectable.Transition.None;
            line.button.navigation = new Navigation { mode = Navigation.Mode.None }; line.button.onClick.AddListener(() => click()); line.rect.gameObject.AddComponent<MainMenuButtonAudio>();
        }
        float left = 26; if (picture) { line.picture = Picture(line.rect, 18, h * .14f, h * .72f); left = h * .72f + 34; }
        line.title = Words(line.rect, "", Mathf.Min(27, h * .32f), left, h * .12f, w - left - 190, h * .42f, Color.white);
        line.note = Words(line.rect, "", Mathf.Min(19, h * .23f), left, h * .54f, w - left - 24, h * .34f, Color.white);
        line.side = Words(line.rect, "", Mathf.Min(21, h * .26f), w - 200, h * .12f, 176, h * .42f, Color.white, TextAlignmentOptions.MidlineRight);
        return line;
    }

    /// <summary>Less and more with the number between them, 186 wide.</summary>
    public static TMP_Text Stepper(Transform card, float x, float y, Action less, Action more, out Button minus, out Button plus)
    {
        minus = Press(card, "−", null, x, y, 54, 54, false, less, 30); plus = Press(card, "+", null, x + 132, y, 54, 54, false, more, 30);
        return Words(card, "1", 30, x + 58, y, 70, 54, GameLook.Brown, TextAlignmentOptions.Center);
    }

    public static readonly Color Enough = new(.30f, .50f, .20f), Missing = new(.76f, .27f, .19f);

    /// <summary>What something takes, as rows on the cream card: picture, name, have / need.</summary>
    public static void Needs(RectTransform list, IEnumerable<(Sprite picture, string name, string amount, bool enough)> needs, float high = 52f)
    {
        for (int i = list.childCount - 1; i >= 0; i--) { var old = list.GetChild(i).gameObject; old.SetActive(false); UnityEngine.Object.Destroy(old); }
        int n = 0; float w = list.sizeDelta.x;
        foreach (var (picture, name, amount, enough) in needs)
        {
            var row = ConnectStyle.Px("Need " + name, list, 0, n++ * (high + 6), w, high); ConnectStyle.Fill(row, new Color(.25f, .15f, .07f, .07f), 16);
            if (picture != null) Show(Picture(row, 10, 5, high - 10), picture);
            Words(row, name, 20, picture != null ? high + 12 : 18, 0, w - 200, high, GameLook.Brown);
            Words(row, amount, 21, w - 134, 0, 118, high, enough ? Enough : Missing, TextAlignmentOptions.MidlineRight);
        }
        list.sizeDelta = new Vector2(w, Mathf.Max(0, n * (high + 6) - 6));
    }

    /// <summary>A scrolling place on the cream card.</summary>
    public static RectTransform CardList(Transform card, float x, float y, float w, float h)
    {
        var content = ConnectStyle.Scroll("List", card, x, y, w, h, out var scroll); var bar = scroll.verticalScrollbar;
        bar.GetComponent<Image>().color = new Color(.25f, .15f, .07f, .08f); bar.targetGraphic.color = new Color(.25f, .15f, .07f, .35f); scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }

    /// <summary>A scrolling place on the blurred world.</summary>
    public static RectTransform GlassList(Transform parent, float x, float y, float w, float h)
    {
        var content = ConnectStyle.Scroll("List", parent, x, y, w, h, out var scroll); var bar = scroll.verticalScrollbar;
        bar.GetComponent<Image>().color = new Color(1, 1, 1, .08f); bar.targetGraphic.color = new Color(1f, .96f, .92f, .75f); scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }

    /// <summary>A see-through pill on the blurred world.</summary>
    public static Button GlassPill(Transform parent, string text, string key, float x, float y, float w, float h, Action click)
    {
        var button = Press(parent, text, key, x, y, w, h, false, click, 21); var colors = button.colors;
        colors.normalColor = colors.selectedColor = new Color(1f, .965f, .91f, .16f); colors.highlightedColor = new Color(1f, .965f, .91f, .30f); colors.pressedColor = new Color(1f, .965f, .91f, .42f); colors.disabledColor = new Color(1f, .965f, .91f, .06f);
        button.colors = colors; var words = button.GetComponentInChildren<TMP_Text>(); words.color = Color.white;
        return button;
    }

    /// <summary>A scrolling field of tiles. The edge leaves room for the chosen tile, which is a little bigger.</summary>
    public static RectTransform Field(string name, Transform parent, float x, float y, int across, int down, float size, float gap, out ScrollRect scroll)
    {
        float w = across * (size + gap) - gap, h = down * (size + gap) - gap;
        var content = ConnectStyle.Scroll(name, parent, x - Edge, y - Edge, w + Edge * 2 + 16, h + Edge * 2, out scroll);
        var bar = scroll.verticalScrollbar; bar.GetComponent<Image>().color = new Color(1, 1, 1, .08f); bar.targetGraphic.color = new Color(1f, .96f, .92f, .75f);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }
    public const float Edge = 10f;

    public static Vector2 Spot(int index, int across, float size, float gap) => new(Edge + index % across * (size + gap), Edge + index / across * (size + gap));

    public static void Tall(RectTransform content, int count, int across, float size, float gap) =>
        content.sizeDelta = new Vector2(content.sizeDelta.x, Edge * 2 + Mathf.Ceil(count / (float)across) * (size + gap) - gap);

    /// <summary>Scrolls only when the tile is out of sight.</summary>
    public static void Reveal(ScrollRect scroll, int index, int across, float size, float gap)
    {
        if (index < 0) return;
        var content = scroll.content; float top = Spot(index, across, size, gap).y - Edge, bottom = top + size + Edge * 2, seen = scroll.viewport.rect.height, at = content.anchoredPosition.y;
        if (top < at) at = top; else if (bottom > at + seen) at = bottom - seen; else return;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(at, 0, Mathf.Max(0, content.sizeDelta.y - seen)));
    }

    // ---------- Buttons ----------

    public sealed class Round
    {
        public Button button; public MainMenuRoundedImage fill; public Graphic icon;
        public void Paint(bool on) { fill.color = on ? GameLook.Bright : Some; icon.color = on ? GameLook.Action : GameLook.Cream; fill.rectTransform.localScale = Vector3.one * (on ? 1.08f : 1f); }
    }

    /// <summary>A round category button; <paramref name="x"/>, <paramref name="y"/> is its middle.</summary>
    public static Round MakeRound(Transform parent, string name, string file, MainMenuIcon.Kind icon, float x, float y, float size, Action click)
    {
        var rect = ConnectStyle.Px(name, parent, x, y, size, size); rect.pivot = new Vector2(.5f, .5f);
        var round = new Round { fill = ConnectStyle.Fill(rect, Some, size * .5f) }; round.fill.raycastTarget = true;
        round.icon = ConnectStyle.Icon(rect, file, icon, GameLook.Cream, size * .24f, size * .24f, size * .52f);
        round.button = rect.gameObject.AddComponent<Button>(); round.button.targetGraphic = round.fill; round.button.transition = Selectable.Transition.None;
        round.button.navigation = new Navigation { mode = Navigation.Mode.None };
        round.button.onClick.AddListener(() => click()); rect.gameObject.AddComponent<MainMenuButtonAudio>();
        return round;
    }

    /// <summary>A button on the cream card: orange for the main thing, soft brown for the rest.</summary>
    public static Button Press(Transform parent, string text, string key, float x, float y, float w, float h, bool main, Action click, float size = 24)
    {
        var rect = ConnectStyle.Px(text + " Button", parent, x, y, w, h);
        var fill = ConnectStyle.Fill(rect, Color.white, Mathf.Min(h * .5f, 24)); fill.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = fill; button.navigation = new Navigation { mode = Navigation.Mode.None };
        Dress(button, main);
        if (click != null) button.onClick.AddListener(() => click());
        rect.gameObject.AddComponent<MainMenuButtonAudio>();
        var words = Words(rect, text, size, 0, 0, w, h, main ? Color.white : GameLook.Brown, TextAlignmentOptions.Center);
        if (key != null && !Phone)
        {
            var cap = ConnectStyle.Px("Key", rect, 14, (h - 34) * .5f, Mathf.Max(34, 18 + key.Length * 11), 34); ConnectStyle.Fill(cap, GameLook.Bright, 9);
            Words(cap, key, 18, 0, 0, cap.sizeDelta.x, 34, GameLook.Brown, TextAlignmentOptions.Center);
            // In the middle of the button, but never under the key.
            float taken = 14 + cap.sizeDelta.x + 10;
            if ((w - words.GetPreferredValues(text).x) * .5f < taken) { words.rectTransform.anchoredPosition += new Vector2(taken, 0); words.rectTransform.sizeDelta -= new Vector2(taken + 12, 0); }
        }
        return button;
    }

    public static void Dress(Button button, bool main)
    {
        var colors = button.colors;
        colors.normalColor = colors.selectedColor = main ? GameLook.Action : new Color(.89f, .84f, .78f);
        colors.highlightedColor = main ? new Color(.86f, .55f, .28f) : new Color(.83f, .76f, .68f);
        colors.pressedColor = main ? new Color(.62f, .36f, .17f) : new Color(.76f, .68f, .59f);
        colors.disabledColor = main ? new Color(.72f, .65f, .58f) : new Color(.93f, .90f, .86f);
        colors.fadeDuration = .08f; colors.colorMultiplier = 1f;
        button.colors = colors;
    }

    // ---------- What is chosen ----------

    /// <summary>The one bright card of a screen.</summary>
    public static RectTransform Card(Transform parent, float x, float y, float w, float h)
    {
        var shadow = ConnectStyle.Px("Card Shadow", parent, x - 3, y + 6, w + 6, h + 4); ConnectStyle.Fill(shadow, new Color(0, 0, 0, .22f), 32);
        var card = ConnectStyle.Px("Card", parent, x, y, w, h); ConnectStyle.Fill(card, GameLook.Bright, 30).raycastTarget = true;
        return card;
    }

    public static Image Picture(Transform parent, float x, float y, float size)
    {
        var image = ConnectStyle.Px("Picture", parent, x, y, size, size).gameObject.AddComponent<Image>();
        Middle(image); image.preserveAspect = true; image.raycastTarget = false; image.enabled = false;
        return image;
    }

    /// <summary>A picture that is not square stays in the middle of its place.</summary>
    public static void Middle(Image image) { var r = image.rectTransform; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition += new Vector2(r.sizeDelta.x * .5f, -r.sizeDelta.y * .5f); }

    public static void Show(Image image, Sprite sprite) { image.sprite = sprite; image.enabled = sprite != null; }

    /// <summary>The same words for an item on every screen.</summary>
    public static void Describe(ItemStack stack, PlayerStatusSystem status, out string name, out string text)
    {
        var item = stack.item; int level = ToolProgression.ItemLevel(item, status);
        name = item.itemName + (level > 0 && !item.IsSprinkler ? $" Lv.{level}" : "");
        text = item.IsSprinkler ? ToolProgression.DescribeSprinkler(level) : level > 0 ? ToolProgression.Describe(item.equippedTool, level) : item.inventoryDescription;
        if (item.category == ItemCategory.Fish && stack.fishSizeCm > 0) text = $"Ukuran {stack.fishSizeCm:0.#} cm. " + text;
    }

    public static Sprite Art(ItemSO item) => item == null ? null : item.inventoryIllustration != null ? item.inventoryIllustration : item.icon;

    /// <summary>Five stars, <paramref name="got"/> of them full; nothing below zero.</summary>
    public static void Rate(RectTransform holder, int got, float size, Color color)
    {
        string now = "Stars " + got; if (holder.name == now) return; holder.name = now;
        for (int i = holder.childCount - 1; i >= 0; i--) { var old = holder.GetChild(i); old.SetParent(null, false); UnityEngine.Object.Destroy(old.gameObject); }
        if (got >= 0) GameLook.Rating(holder, got, 0, 0, size, color);
    }
    public static void Stars(RectTransform holder, int count, float size, Color color)
    {
        Rate(holder, count > 0 ? count : -1, size, color);
    }
}

/// <summary>Takes the blurred picture when the screen opens and gives it back when it closes.</summary>
[DisallowMultipleComponent]
public sealed class BlurredWorld : MonoBehaviour
{
    RenderTexture view;
    void OnEnable() { view = MenuStage.World(); var picture = GetComponent<RawImage>(); picture.texture = view; picture.enabled = view != null; }
    void OnDisable() { if (view != null) RenderTexture.ReleaseTemporary(view); view = null; GetComponent<RawImage>().texture = null; }
}

/// <summary>Keeps a sheet as big as it was drawn, or smaller when the screen has no room for it.</summary>
[DisallowMultipleComponent]
public sealed class MenuSheet : MonoBehaviour
{
    void OnEnable() => Fit();
    void LateUpdate() => Fit();
    void Fit()
    {
        var own = (RectTransform)transform; var room = ((RectTransform)own.parent).rect;
        if (room.width < 10f || room.height < 10f) return;
        float scale = Mathf.Min(1f, room.width / own.sizeDelta.x, room.height / own.sizeDelta.y);
        if (!Mathf.Approximately(scale, own.localScale.x)) own.localScale = Vector3.one * scale;
    }
}

/// <summary>Tells when the pointer comes over something.</summary>
public sealed class MenuHover : MonoBehaviour, IPointerEnterHandler
{
    public Action Over;
    public void OnPointerEnter(PointerEventData eventData) => Over?.Invoke();
}
