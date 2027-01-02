using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The pause menu: a wheel of eight icons over a blurred world, with the name of the chosen one in the hub. Each page
/// (animals, farm, quests, settings, leaving) opens in its place, dark see-through lines of which the chosen one is white;
/// the icons are ConnectIcons/jeda_*.png. Pages are in GameplayPauseMenu.Pages.cs, settings in GameplayPauseMenu.Settings.cs.
/// </summary>
[DefaultExecutionOrder(-10000)]
public sealed partial class GameplayPauseMenu : MonoBehaviour
{
    [SerializeField] PauseMenuTheme theme;
    [SerializeField] KeyCode editorDebugKey = KeyCode.F7;
    [SerializeField] bool allowEscapeInEditor;
    public static bool IsOpen { get; private set; }
    static int transitionFrame = -1;
    public static bool BlocksGameplayInput => IsOpen || TestingDebugMenu.IsOpen || SoilScannerUI.Instance != null || Time.frameCount == transitionFrame;

    const int HomePage = 0, AnimalPage = 1, FarmPage = 2, QuestPage = 3, SettingsPage = 4, LeavePage = 5;

    Canvas canvas;
    HUDManager hud;
    static readonly System.Globalization.CultureInfo Indonesian = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
    RectTransform sheet;
    PlayerController player;
    TimeManager clock;
    float previousScale;
    bool open;
    int page, homeRow;
    Action back;
    RectTransform menuLauncher;
    TMP_Text launcherText;
    string notice;

    /// <summary>Width of the "F7 Menu" word, so the gold can keep its distance.</summary>
    public float LauncherLabelWidth => launcherText != null ? launcherText.preferredWidth : 0f;
    public void SetModalContextVisible(bool visible) { if (menuLauncher != null) menuLauncher.gameObject.SetActive(!visible); }
    static GameplayUISettings Options => GameplayUISettings.Current;
    static bool Phone => Application.isMobilePlatform;

    void Start()
    {
        if (theme == null) theme = Resources.Load<PauseMenuTheme>("UI/PauseMenuTheme");
        if (theme != null) { editorDebugKey = theme.editorPauseKey; allowEscapeInEditor = theme.allowEscapeInEditor; }
        // Plain lettering at the end of the gold row; the invisible touch area around it is larger than the word.
        menuLauncher = GameplayHUDStyle.Rect("Menu Button", transform.parent, Vector2.one, Vector2.one);
        menuLauncher.gameObject.SetActive(DataDrivenModal.Active == null);
        const float unit = 1.1489f, edge = 32f;
        menuLauncher.pivot = new Vector2(1f, .5f); menuLauncher.anchoredPosition = new Vector2(-(edge - 14f), -112.3f) * unit;
        var touch = GameplayHUDStyle.Surface(menuLauncher, Color.clear, 14);
        touch.raycastTarget = true;
        var launcher = menuLauncher.gameObject.AddComponent<Button>();
        launcher.targetGraphic = touch; launcher.transition = Selectable.Transition.None;
        launcher.onClick.AddListener(Toggle);
        launcherText = GameplayHUDStyle.Text("Text", menuLauncher, Phone ? "Menu" : MenuKeyLabel() + "<space=.76em>Menu", 22, new(.05f, .05f), new(.95f, .95f));
        HUDManager.PlaceLine(launcherText, menuLauncher, 18.4f, 0f, true, 200f);
        launcherText.rectTransform.anchorMin = launcherText.rectTransform.anchorMax = new Vector2(1f, .5f);
        launcherText.rectTransform.anchoredPosition = new Vector2(-14f, -6.3f) * unit;
        menuLauncher.sizeDelta = new Vector2(launcherText.preferredWidth + 28f * unit, 34f * unit);
    }

    string MenuKeyLabel()
    {
#if UNITY_EDITOR
        return editorDebugKey.ToString();
#else
        return "ESC";
#endif
    }

    bool HasInputFocus()
    {
#if UNITY_EDITOR
        var focus = UnityEditor.EditorWindow.focusedWindow;
        return UnityEditor.EditorApplication.isPlaying && focus != null && focus.GetType().Name == "GameView";
#else
        return Application.isFocused;
#endif
    }

    void Update()
    {
        // The save picker lies on top of this menu and has the keys to itself.
        if (!HasInputFocus() || GameplayInput.ConsumedThisFrame || MarketplaceUI.IsOpen || SaveSlotMenu.IsOpen) return;
        if (!open && AnimalController.CurrentCareAction != null && Input.GetKeyDown(KeyCode.Escape)) return;
        bool escape = Input.GetKeyDown(KeyCode.Escape);
        if (open)
        {
            if (escape || Input.GetKeyDown(KeyCode.JoystickButton1)) { GoBack(); return; }
#if UNITY_EDITOR
            if (Input.GetKeyDown(editorDebugKey)) { Close(); return; }
#endif
            if (page == SettingsPage) TurnTabs();
            // The mouse may have cleared the selection; the arrow keys pick it up again.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && sheet != null &&
                (Mathf.Abs(Input.GetAxisRaw("Vertical")) > .5f || Input.GetKeyDown(KeyCode.Return))) SelectFirst();
            return;
        }
#if UNITY_EDITOR
        bool pressed = Input.GetKeyDown(editorDebugKey) || (allowEscapeInEditor && escape);
#else
        bool pressed = escape;
#endif
        if (pressed && !InventoryUI.ConsumedCloseInputThisFrame && !WorldInteractionPrompt.IsSuppressedExcept(AnimalController.CurrentCareAction)) Toggle();
    }

    void Toggle()
    {
        if (open) { Close(); return; }
        if (IsOpen || WorldInteractionPrompt.IsSuppressedExcept(AnimalController.CurrentCareAction)) return;
        open = true; IsOpen = true; transitionFrame = Time.frameCount;
        previousScale = Time.timeScale; Time.timeScale = 0;
        clock = TimeManager.Instance; clock?.AcquirePause(this);
        player = FindFirstObjectByType<PlayerController>(); player?.AcquireMovementLock(this);
        WorldInteractionPrompt.AcquireSuppression(this);
        // These can also be changed in the main menu: what the game uses now is what the menu shows.
        Options.quality = QualitySettings.GetQualityLevel();
        Options.master = GameAudio.MasterVolume; Options.music = GameAudio.AmbientVolume; Options.effects = GameAudio.MainVolume;
        if (EventSystem.current == null) new GameObject("EventSystem_Pause", typeof(EventSystem), typeof(StandaloneInputModule));
        EnsureCanvas(); Blur();
        homeRow = 0; notice = null;
        hud = FindFirstObjectByType<HUDManager>(); hud?.SetPauseVisible(true);
        ShowPage(HomePage);
    }

    public void Close()
    {
        if (!open) return;
        open = false; IsOpen = false; transitionFrame = Time.frameCount;
        Options.SaveOnly();
        if (hud != null) hud.SetPauseVisible(false);
        if (canvas != null) canvas.gameObject.SetActive(false);
        DropView();
        Time.timeScale = previousScale; clock?.ReleasePause(this); player?.ReleaseMovementLock(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        EventSystem.current?.SetSelectedGameObject(null);
    }
    void OnDisable() => Close();
    void OnDestroy() { Close(); if (canvas != null) Destroy(canvas.gameObject); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState() { IsOpen = false; transitionFrame = -1; round = null; looked = false; }

    void GoBack() { if (back != null) back(); else Close(); }

    // ---------- The sheet ----------

    static readonly Color Cream = new(1f, .925f, .865f, 1f), Faint = new(.80f, .745f, .70f, 1f);
    static readonly Color Dark = new(.055f, .045f, .045f, .60f), Bright = new(.975f, .965f, .955f, .90f);
    static readonly Color Brown = new(.25f, .15f, .07f, 1f), BrownSoft = new(.48f, .40f, .31f, 1f);
    static readonly Color IconOn = new(.89f, .62f, .37f, 1f), IconOff = new(.84f, .79f, .75f, 1f);
    static readonly Color Clear = new(1f, 1f, 1f, 0f);

    static TMP_FontAsset round;
    static bool looked;
    /// <summary>The round letters of this menu (Fredoka One, OFL); anything they lack comes from the letters of the other panels.</summary>
    static TMP_FontAsset Letters => GameLook.Font;

    RenderTexture view;
    RawImage backdrop;

    void EnsureCanvas()
    {
        if (canvas == null)
        {
            canvas = ConnectStyle.Canvas(null, "Pause Overlay", 450);
            SceneManager.MoveGameObjectToScene(canvas.gameObject, gameObject.scene);
            backdrop = GameplayHUDStyle.Rect("Blurred World", canvas.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            backdrop.raycastTarget = false;
            var shade = GameplayHUDStyle.Rect("Shade", canvas.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            shade.color = new Color(.07f, .05f, .045f, .68f); shade.raycastTarget = true;
        }
        canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080) / (Options.uiSize == 0 ? .9f : Options.uiSize == 2 ? 1.1f : 1f);
        canvas.gameObject.SetActive(true);
    }

    /// <summary>One soft picture of the world behind the menu. Taken once: the world stands still meanwhile.</summary>
    void Blur()
    {
        DropView();
        view = MenuStage.World(); backdrop.enabled = view != null; backdrop.texture = view;
    }
    void DropView() { if (view != null) RenderTexture.ReleaseTemporary(view); view = null; if (backdrop != null) backdrop.texture = null; }

    /// <summary>An empty area in the middle of the screen; on a narrow or low screen it shrinks until it fits.</summary>
    RectTransform Sheet(string name, float w, float h)
    {
        if (sheet != null) { sheet.gameObject.SetActive(false); Destroy(sheet.gameObject); }
        float high = canvas.GetComponent<CanvasScaler>().referenceResolution.y, perPixel = high / Mathf.Max(1, Screen.height);
        float wide = Screen.width * perPixel, notch = Mathf.Max(Screen.safeArea.xMin, Screen.width - Screen.safeArea.xMax) * perPixel;
        sheet = GameplayHUDStyle.Rect(name, canvas.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        sheet.sizeDelta = new Vector2(w, h);
        sheet.localScale = Vector3.one * Mathf.Min(1f, (high - 60f) / h, (wide - 60f - notch * 2f) / w);
        return sheet;
    }

    /// <summary>Opens a page: 0 the board, 1 animals, 2 farm, 3 quests, 4 settings.</summary>
    void ShowPage(int next)
    {
        page = next;
        back = next == HomePage ? null : () => ShowPage(HomePage);
        if (page == HomePage) Home(); else if (page == AnimalPage) Animals(); else if (page == FarmPage) Farm(); else if (page == QuestPage) Quests(); else Settings();
    }

    void SelectFirst() { foreach (var row in sheet.GetComponentsInChildren<PauseMenuRow>()) { row.Select(); return; } }

    TMP_Text Label(Transform parent, string text, float size, float x, float y, float w, float h, Color? color = null, bool bold = false,
        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        float scale = Options.textSize == 0 ? .92f : Options.textSize == 2 ? 1.12f : 1f;
        var label = ConnectStyle.Label("Text", parent, text, size * scale, x, y, w, h, color ?? Brown, false, false, align);
        // The round letters are heavy by themselves.
        if (Letters != null) label.font = Letters;
        else if (bold) { label.fontStyle = FontStyles.Bold; label.characterSpacing = -2f; }
        return label;
    }

    TMP_Text Paragraph(Transform parent, string text, float size, float x, float y, float w, float h, Color? color = null)
    {
        var label = Label(parent, text, size, x, y, w, h, color ?? BrownSoft, false, TextAlignmentOptions.TopLeft);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.lineSpacing = 8f;
        return label;
    }

    static Graphic Icon(Transform parent, string file, Color color, float x, float y, float size) =>
        ConnectStyle.Icon(parent, file, MainMenuIcon.Kind.Leaf, color, x, y, size);

    /// <summary>A dark see-through line that turns white when it is chosen.</summary>
    PauseMenuRow Row(Transform parent, string name, float x, float y, float w, float h, Action<bool> lit, Action click, float radius = 14)
    {
        var rect = ConnectStyle.Px(name, parent, x, y, w, h);
        var fill = ConnectStyle.Fill(rect, Dark, radius); fill.raycastTarget = true;
        var row = rect.gameObject.AddComponent<PauseMenuRow>();
        row.targetGraphic = fill; row.transition = Selectable.Transition.None;
        row.Tint(fill, Dark, Bright);
        row.Lit = lit;
        if (click != null) row.onClick.AddListener(() => click());
        return row;
    }

    /// <summary>White card for what is explained or shown beside the list.</summary>
    static RectTransform Card(string name, Transform parent, float x, float y, float w, float h, float radius = 24)
    {
        var card = ConnectStyle.Px(name, parent, x, y, w, h);
        ConnectStyle.Fill(card, Bright, radius);
        return card;
    }

    /// <summary>White strip under the list: what is chosen on the left, what it does beside it.</summary>
    void InfoStrip(RectTransform p, float x, float y, float w, float h, float names)
    {
        var info = Card("Info", p, x, y, w, h, 22);
        infoTitle = Label(info, "", 27, 32, 0, names - 48, h, Brown, true);
        ConnectStyle.Fill(ConnectStyle.Px("Rule", info, names, 20, 3, h - 40), new Color(.89f, .62f, .37f, .75f), 1.5f);
        infoText = Paragraph(info, "", 22, names + 28, 0, w - names - 56, h);
        infoText.alignment = TextAlignmentOptions.MidlineLeft; infoText.lineSpacing = 0f;
    }

    sealed class Pill { public Button button; public MainMenuRoundedImage fill; public TMP_Text label; public Graphic icon; }

    /// <summary>A dark pill button, or a white one when it is the main thing to press.</summary>
    Pill MakePill(Transform parent, string name, float x, float y, float w, float h, string text, string icon, bool white, Action click)
    {
        var rect = ConnectStyle.Px(name, parent, x, y, w, h);
        var pill = new Pill { fill = ConnectStyle.Fill(rect, Color.white, h * .5f) };
        pill.fill.raycastTarget = true;
        pill.button = rect.gameObject.AddComponent<Button>(); pill.button.targetGraphic = pill.fill;
        var colors = pill.button.colors;
        colors.normalColor = white ? Bright : new Color(.055f, .045f, .045f, .66f);
        colors.highlightedColor = colors.selectedColor = white ? Color.white : new Color(.36f, .29f, .24f, .85f);
        colors.pressedColor = white ? new Color(.86f, .82f, .77f) : new Color(.20f, .16f, .13f, .9f);
        colors.disabledColor = new Color(.2f, .2f, .2f, .3f); colors.fadeDuration = .08f;
        pill.button.colors = colors;
        Color ink = white ? Brown : Cream;
        float left = 0;
        pill.label = Label(rect, text, 22, 0, 0, w, h, ink, true, TextAlignmentOptions.Center);
        if (icon != null)
        {
            const float size = 30; float words = Mathf.Min(w - size - 36, pill.label.GetPreferredValues(text).x + 4);
            left = (w - size - 10 - words) * .5f;
            pill.icon = Icon(rect, icon, white ? IconOn : Cream, left, (h - size) * .5f, size);
            pill.label.rectTransform.sizeDelta = new Vector2(words + 6, h); pill.label.rectTransform.anchoredPosition = new Vector2(left + size + 10, 0);
            pill.label.alignment = TextAlignmentOptions.MidlineLeft;
        }
        if (click != null) pill.button.onClick.AddListener(() => click());
        return pill;
    }

    /// <summary>On a white card the see-through dark would look switched off: a full brown instead.</summary>
    static Pill Solid(Pill pill, bool quiet = false)
    {
        var colors = pill.button.colors;
        colors.normalColor = quiet ? new Color(.56f, .47f, .39f) : new Color(.36f, .23f, .13f);
        colors.highlightedColor = colors.selectedColor = new Color(.84f, .55f, .29f); colors.pressedColor = new Color(.70f, .43f, .20f);
        colors.disabledColor = new Color(.5f, .45f, .4f, .35f);
        pill.button.colors = colors;
        return pill;
    }

    /// <summary>A scrolling list with a thin white bar; no bar when everything fits.</summary>
    RectTransform List(RectTransform p, string name, float x, float y, float w, float h, float needed)
    {
        var content = ConnectStyle.Scroll(name, p, x, y, w, h, out var scroll);
        content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(h, needed));
        Dress(scroll, needed > h);
        return content;
    }
    static void Dress(ScrollRect scroll, bool needed)
    {
        var bar = scroll.verticalScrollbar;
        bar.GetComponent<Image>().color = new Color(0f, 0f, 0f, .22f); bar.targetGraphic.color = new Color(1f, .96f, .92f, .95f);
        if (needed) return;
        scroll.verticalScrollbar = null; bar.gameObject.SetActive(false);
    }

    /// <summary>Title with its icon at the top and "Kembali" at the bottom: the frame of every page behind the board.</summary>
    RectTransform PageSheet(string title, string icon)
    {
        var p = Sheet(title, 1500, 900);
        if (icon != null) { Icon(p, icon, IconOn, 4, 8, 58); Label(p, title, 42, 80, 8, 900, 58, Cream, true); }
        Footer(p, 0, 838, "Kembali", GoBack);
        return p;
    }

    void Footer(RectTransform p, float x, float y, string text, Action go)
    {
        if (!Phone) { KeyCap(p, "Esc", x, y + 9, 62); x += 76; }
        MakePill(p, "Back", x, y, 180, 56, text, null, false, go);
    }

    // ---------- The board ----------

    void Home()
    {
        bool guest = CoopSession.IsGuest;
        var lines = new List<(string icon, string text, Action go)>
        {
            ("jeda_lanjut", "Lanjutkan", Close),
            ("jeda_simpan", "Simpan", () => Save(() => { notice = "Game tersimpan"; ShowPage(HomePage); })),
            guest ? ("jeda_muat", "Pulang", (Action)GoHome) : ("jeda_muat", "Muat", Load),
            ("jeda_hewan", "Hewan", () => ShowPage(AnimalPage)),
            ("jeda_kebun", "Kebun", () => ShowPage(FarmPage)),
            ("jeda_misi", "Misi", () => ShowPage(QuestPage)),
            ("jeda_atur", "Pengaturan", () => ShowPage(SettingsPage)),
            ("jeda_keluar", "Keluar", Leave),
        };
        const float middle = 400, far = 292, size = 138, hub = 296;
        var p = Sheet("Pause Wheel", middle * 2, 870);
        // The hub: the name of what is chosen, the day and the money. Pressing it opens what is chosen.
        var centre = ConnectStyle.Px("Hub", p, middle - hub * .5f, middle - hub * .5f, hub, hub);
        var plate = ConnectStyle.Fill(centre, Dark, hub * .5f); plate.raycastTarget = true;
        var open = centre.gameObject.AddComponent<Button>(); open.targetGraphic = plate; open.transition = Selectable.Transition.None;
        open.navigation = new Navigation { mode = Navigation.Mode.None }; open.onClick.AddListener(() => lines[homeRow].go());
        var name = Label(centre, "", 37, 20, 82, hub - 40, 56, Cream, true, TextAlignmentOptions.Center);
        if (clock != null)
        {
            GameScheduleData.Date(clock.day, out _, out _, out int date);
            Label(centre, $"Hari {date} · {clock.hour:00}:{clock.minute:00}", 20, 20, 142, hub - 40, 30, Faint, false, TextAlignmentOptions.Center);
        }
        if (ScoreManager.Instance != null)
        {
            var money = Label(centre, ScoreManager.Instance.points.ToString("N0", Indonesian) + " G", 20, 0, 174, 200, 32, Cream, true);
            float wide = money.GetPreferredValues(money.text).x, from = (hub - wide - 34) * .5f;
            money.rectTransform.anchoredPosition = new Vector2(from + 34, money.rectTransform.anchoredPosition.y);
            var coin = ConnectStyle.Px("Coin", centre, from, 177, 26, 26).gameObject.AddComponent<Image>();
            coin.sprite = GameplayHUDStyle.CozyIcon("Coin"); coin.preserveAspect = true; coin.raycastTarget = false;
        }
        // Clockwise from the top.
        var ring = new PauseMenuRow[lines.Count];
        for (int i = 0; i < lines.Count; i++)
        {
            var (icon, text, go) = lines[i]; int index = i;
            Vector2 way = Around(i, lines.Count);
            var row = Row(p, text, middle + way.x * far - size * .5f, middle - way.y * far - size * .5f, size, size, on => { if (!on) return; homeRow = index; name.text = text; }, () => { homeRow = index; go(); }, size * .5f);
            row.Grow = .1f;
            row.Turn = side => { int next = Beside(index, lines.Count, side); if (next != index) ring[next].Select(); };
            // A finger cannot rest on an icon to read its name first, so there the name is written in it.
            float picture = Phone ? 62 : 74;
            row.Tint(Icon(row.transform, icon, IconOff, (size - picture) * .5f, Phone ? 22 : (size - picture) * .5f, picture), IconOff, IconOn);
            if (Phone) row.Tint(Label(row.transform, text, 17, 10, 86, size - 20, 26, Cream, true, TextAlignmentOptions.Center), Cream, Brown);
            ring[i] = row;
        }
        if (!string.IsNullOrEmpty(notice)) { var card = Card("Notice", p, middle - 230, 804, 460, 52, 26); Label(card, notice, 21, 20, 0, 420, 52, Brown, true, TextAlignmentOptions.Center); }
        else if (!Phone) Keys(p, middle);
        notice = null;
        ring[Mathf.Clamp(homeRow, 0, ring.Length - 1)].Select();
    }

    static Vector2 Around(int i, int count) { float a = i * 2f * Mathf.PI / count; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); }

    /// <summary>The neighbour on the ring that lies in the direction pressed; the same one when neither does.</summary>
    static int Beside(int from, int count, MoveDirection side)
    {
        Vector2 want = side switch { MoveDirection.Left => Vector2.left, MoveDirection.Right => Vector2.right, MoveDirection.Up => Vector2.up, MoveDirection.Down => Vector2.down, _ => Vector2.zero };
        int best = from; float most = .01f;
        foreach (int step in new[] { 1, count - 1 })
        {
            int next = (from + step) % count; float gain = Vector2.Dot(Around(next, count) - Around(from, count), want);
            if (gain > most + .001f) { most = gain; best = next; }
        }
        return best;
    }

    // Which keys work. Phones have none.
    void Keys(RectTransform p, float middle)
    {
        var keys = new[] { ("W A S D", "Putar", 104f), ("Enter", "Buka", 84f), ("Esc", "Lanjut", 60f) };
        float x = middle - 236;
        foreach (var (key, text, room) in keys)
        {
            KeyCap(p, key, x, 812, room);
            var word = Label(p, text, 20, x + room + 10, 812, 150, 38, Cream, true);
            x += room + 10 + word.GetPreferredValues(text).x + 24;
        }
    }

    RectTransform KeyCap(Transform parent, string key, float x, float y, float w, float h = 38)
    {
        var cap = ConnectStyle.Px("Key " + key, parent, x, y, w, h);
        ConnectStyle.Fill(cap, new Color(.74f, .69f, .64f), 9);
        var top = ConnectStyle.Stretch("Top", cap); top.offsetMin = new Vector2(0, 3);
        ConnectStyle.Fill(top, new Color(.99f, .97f, .95f), 9);
        Label(cap, key, 19, 4, -1, w - 8, h - 2, Brown, true, TextAlignmentOptions.Center);
        return cap;
    }

    // ---------- Saving and leaving ----------

    static bool Busy => SaveManager.Instance == null || SaveManager.Instance.IsLoading || SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning;

    static string Wait => SaveManager.Instance == null ? "Tempat ini belum bisa menyimpan game." : "Tunggu sebentar, game sedang memuat.";

    void Save(Action after)
    {
        if (Busy) { notice = Wait; ShowPage(HomePage); return; }
        SaveSlotMenu.Show(SaveSlotMenuMode.Save, slot =>
        {
            if (this == null || !open) return;
            if (SaveManager.Instance != null && SaveManager.Instance.SaveToSlot(slot)) { after(); return; }
            notice = "Belum tersimpan, coba lagi.";
            ShowPage(HomePage);
        });
    }

    void Load()
    {
        if (Busy) { notice = Wait; ShowPage(HomePage); return; }
        SaveSlotMenu.Show(SaveSlotMenuMode.Load, slot => { if (this == null) return; Close(); SaveManager.Instance?.LoadFromSlot(slot); });
    }

    void GoHome() { Close(); CoopSession.GoHome(); }

    void Leave() => AskLeave(false);
    // Also the last warning: nothing is left from the wheel by a single press.
    void AskLeave(bool saved)
    {
        page = LeavePage; back = () => ShowPage(HomePage);
        bool canSave = SaveManager.Instance != null && !saved;
        var p = Sheet("Leave", 600, canSave ? 440 : 366);
        var card = ConnectStyle.Stretch("Card", p); ConnectStyle.Fill(card, Bright, 34);
        Icon(p, "jeda_keluar", IconOn, 264, 28, 72);
        Label(p, "Mau keluar?", 33, 40, 104, 520, 48, Brown, true, TextAlignmentOptions.Center);
        Label(p, saved ? "Game sudah tersimpan." : "Yang belum disimpan akan hilang.", 21, 40, 152, 520, 34, saved ? IconOn : BrownSoft, false, TextAlignmentOptions.Center);
        float y = 210;
        if (canSave) { Solid(MakePill(p, "Save", 50, y, 500, 60, "Simpan dulu", "jeda_simpan", false, () => Save(() => AskLeave(true)))); y += 74; }
        Solid(MakePill(p, "Main Menu", 50, y, 243, 60, "Menu Utama", null, false, ReturnToMainMenu), true);
        Solid(MakePill(p, "Quit", 307, y, 243, 60, "Tutup Game", null, false, Quit), true);
        var stay = MakePill(p, "Stay", 50, y + 72, 500, 54, "Batal", null, true, GoBack);
        var colors = stay.button.colors; colors.normalColor = new Color(.25f, .15f, .07f, .08f); colors.highlightedColor = colors.selectedColor = new Color(.89f, .62f, .37f, .45f); stay.button.colors = colors;
        stay.button.Select();
    }

    void ReturnToMainMenu()
    {
        if (!Application.CanStreamedLevelBeLoaded("MainMenu")) { notice = "Menu utama belum tersedia."; ShowPage(HomePage); return; }
        Close(); SceneManager.LoadSceneAsync("MainMenu", LoadSceneMode.Single);
    }

    void Quit()
    {
        Close();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
