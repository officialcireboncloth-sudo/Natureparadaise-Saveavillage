using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>The soil station: every batch as a tile in the colour of its soil, and one card to choose a fertilizer and put it in.</summary>
[DefaultExecutionOrder(-9400)]
public sealed class SoilScannerUI : MonoBehaviour
{
    public static SoilScannerUI Instance { get; private set; }
    public SoilScannerMachine Machine { get; private set; }
    /// <summary>The number of the first field of the chosen batch.</summary>
    public int SelectedFieldNumber => Head != null ? Head.FieldNumber : 0;
    public int SelectedBatch { get; private set; }
    public ItemSO SelectedTerra { get; private set; }
    /// <summary>While the bag goes into the machine: the screen is away and the farm is seen.</summary>
    public bool IsFeeding { get; private set; }

    // Green grows, yellow is half used, orange wants fertilizer, red is dead, blue is resting.
    public static readonly Color Green = new(.43f, .71f, .29f), Yellow = new(.92f, .69f, .13f), Orange = new(.94f, .51f, .17f), Dead = new(.70f, .25f, .21f), Rest = new(.36f, .62f, .82f);
    public static Color Tone(float part) => part <= 0f ? Dead : part * FieldSoilState.MaximumFertility >= 49.5f ? Green : part * FieldSoilState.MaximumFertility >= 29.5f ? Yellow : Orange;
    static Color Tone(FieldSoilSnapshot s) => s.IsRestoring ? Rest : Tone(s.Fertility / (float)FieldSoilState.MaximumFertility);

    sealed class Patch { public FieldArea head; public List<FieldArea> parts; public RectTransform rect; public MainMenuRoundedImage edge, fill; public SoilGauge dial; public TMP_Text big, small, word; public Color tone; public Vector2 middle; public float size, shown = -1f; }
    sealed class Choice { public ItemSO item; public RectTransform rect; public MainMenuRoundedImage edge, fill, tag; public Image picture; public TMP_Text count; }
    readonly List<FieldArea> heads = new(); readonly Dictionary<int, List<FieldArea>> parts = new(); readonly List<Patch> patches = new(); readonly List<Choice> choices = new();
    Inventory bag; PlayerController player; TimeManager clock; Canvas canvas; RectTransform map, medicine, resting;
    TMP_Text title, size, state, percent, kind, itemName, itemText, result, said, restText, restDays, summary; MainMenuRoundedImage pill; SoilGauge gauge; Button use; Image restPicture; MenuStage.Meter restBar;
    float priorScale, shown = -1f, later; Color tone = Green; bool priorCursor, closing, dirty; CursorLockMode priorLock; int known;
    FieldArea Head => heads.FirstOrDefault(f => f != null && f.BatchNumber == SelectedBatch);

    public static bool Show(SoilScannerMachine machine, Inventory source)
    {
        if (Instance != null || machine == null || source == null) return false;
        var actor = source.GetComponent<PlayerController>(); if (actor == null) return false;
        var ui = new GameObject("Soil Station UI", typeof(RectTransform)).AddComponent<SoilScannerUI>();
        Instance = ui; ui.Machine = machine; ui.bag = source; ui.player = actor; ui.clock = TimeManager.Instance;
        ui.priorScale = Time.timeScale; ui.priorCursor = Cursor.visible; ui.priorLock = Cursor.lockState;
        ui.player.AcquireMovementLock(ui); ui.clock?.AcquirePause(ui); WorldInteractionPrompt.AcquireSuppression(ui);
        Time.timeScale = 0; Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
        try { ui.Build(); ui.Bind(); ui.bag.OnInventoryChanged += ui.MarkDirty; ui.Refresh(); GameplayInput.ConsumeCurrentFrame(); return true; }
        catch { ui.Close(); throw; }
    }

    void MarkDirty() => dirty = true;
    void SoilChanged(FieldArea _) => dirty = true;

    void Update()
    {
        if (closing) return;
        if (Machine == null || !Machine.isActiveAndEnabled || bag == null || player == null || LoadingScreen.IsVisible) { Close(); return; }
        if (IsFeeding)
        {
            // Whoever has seen it often enough can hurry it along.
            if (Focused() && !GameplayInput.ConsumedThisFrame && (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return))) Time.timeScale = 4f;
            return;
        }
        if (known != Count()) { Bind(); dirty = true; }
        if (dirty) Refresh();
        Paint();
        if (GameplayInput.ConsumedThisFrame || !Focused()) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        Vector2 way = Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) ? Vector2.left : Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) ? Vector2.right
            : Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) ? Vector2.up : Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) ? Vector2.down : Vector2.zero;
        if (way != Vector2.zero) Step(way);
        else if (Input.GetKeyDown(KeyCode.Q)) Turn(-1);
        else if (Input.GetKeyDown(KeyCode.E)) Turn(1);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) TryUseSelected();
    }

    static bool Focused()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorWindow.focusedWindow != null && UnityEditor.EditorWindow.focusedWindow.GetType().Name == "GameView";
#else
        return Application.isFocused;
#endif
    }
    static void Consume() { EventSystem.current?.SetSelectedGameObject(null); GameplayInput.ConsumeCurrentFrame(); }
    static int Count() { int n = 0; foreach (var f in FieldArea.ActiveAreas) if (f != null && f.UsesFieldSoil) n++; return n; }

    // ---------- Choosing ----------

    /// <summary>To the nearest batch on that side of the picture.</summary>
    void Step(Vector2 way)
    {
        var from = patches.FirstOrDefault(p => p.head.BatchNumber == SelectedBatch); if (from == null) return; Patch best = null; float least = float.MaxValue;
        foreach (var p in patches) { Vector2 d = p.middle - from.middle; float along = Vector2.Dot(d, way), off = Mathf.Abs(d.x * way.y - d.y * way.x); if (p == from || along < .03f) continue; float far = along + off * 1.6f; if (far < least) { least = far; best = p; } }
        if (best != null) SelectBatch(best.head.BatchNumber);
    }
    public bool SelectField(int number) => FieldArea.TryGetByNumber(number, out var field) && SelectBatch(field.BatchNumber);
    public bool SelectBatch(int number)
    {
        if (!heads.Any(f => f != null && f.BatchNumber == number)) return false;
        SelectedBatch = number; SelectedTerra = null; Refresh(); Consume(); return true;
    }
    public bool SelectTerra(ItemSO item)
    {
        if (item == null || choices.All(c => c.item != item)) return false;
        SelectedTerra = item; Refresh(); Consume(); return true;
    }
    void Turn(int step) { int at = choices.FindIndex(c => c.item == SelectedTerra); if (choices.Count > 0) SelectTerra(choices[(Mathf.Max(0, at) + step + choices.Count) % choices.Count].item); }

    static int After(ItemSO item, int percent) => item == null ? percent : item.soilRestorePercent <= 0 ? 100 : Mathf.Min(100, percent + item.soilRestorePercent);

    /// <summary>The smallest one in the bag that makes the soil whole; else the best one there is, else the one to buy.</summary>
    ItemSO Advice(int percent)
    {
        var have = choices.Where(c => bag.GetCount(c.item) > 0).ToList();
        return (have.FirstOrDefault(c => After(c.item, percent) >= 100) ?? have.LastOrDefault() ?? choices.FirstOrDefault(c => After(c.item, percent) >= 100) ?? choices.FirstOrDefault())?.item;
    }

    // ---------- Putting it in ----------

    public bool TryUseSelected()
    {
        if (closing || IsFeeding || Head == null) return false;
        var item = SelectedTerra; var before = Head.SoilSnapshot; bool ok = SoilScannerService.TryUse(Head.FieldNumber, bag, item, out var reason);
        Refresh(); Consume();
        if (!ok) { said.text = reason; return false; }
        var show = Machine.Show; if (show == null || !show.isActiveAndEnabled) return true;
        IsFeeding = true; canvas.enabled = false; Time.timeScale = 1f; Cursor.visible = false;
        show.StartCoroutine(show.Feed(player, this, (int)item.fertilizerLevel, before.Percent / 100f, Head.SoilSnapshot.TargetPercent / 100f, Fed));
        return true;
    }
    void Fed()
    {
        if (closing) return; IsFeeding = false; Time.timeScale = 0f; Cursor.visible = true; canvas.enabled = true; shown = Mathf.Max(0f, shown); Refresh(); Consume();
    }

    public void Close()
    {
        if (closing) return; closing = true; IsFeeding = false;
        if (bag != null) bag.OnInventoryChanged -= MarkDirty; Unbind();
        player?.ReleaseMovementLock(this); clock?.ReleasePause(this); WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale = priorScale; Cursor.visible = priorCursor; Cursor.lockState = priorLock; if (Instance == this) Instance = null;
        Consume(); gameObject.SetActive(false); Destroy(gameObject);
    }
    void OnDisable() { if (Instance == this) Close(); }
    void OnDestroy() { if (Instance == this) Close(); }

    // ---------- The screen ----------

    const float MapX = 30, MapY = 112, MapW = 1160, MapH = 800, CardX = 1226, CardW = 580;

    void Build()
    {
        var safe = MenuStage.Open(gameObject, 720); canvas = GetComponent<Canvas>(); var sheet = MenuStage.Sheet("Soil Station", safe, CardX + CardW + 30, 1000);
        summary = MenuStage.Title(sheet, "Stasiun Tanah", null, MainMenuIcon.Kind.Leaf, MapX, 30);

        // One tile for every batch. They know nothing of where the fields lie, so the farm may change its shape.
        map = ConnectStyle.Px("Batches", sheet, MapX, MapY - 6, MapW, MapH + 12);

        var card = MenuStage.Card(sheet, CardX, MapY - 6, CardW, MapH + 12);
        title = MenuStage.Words(card, "", 38, 34, 24, 300, 50, GameLook.Brown); size = MenuStage.Words(card, "", 20, 34, 72, 400, 30, GameLook.BrownSoft);
        var mark = ConnectStyle.Px("State", card, CardW - 224, 30, 190, 42); pill = ConnectStyle.Fill(mark, Green, 21); state = MenuStage.Words(mark, "", 20, 8, 0, 174, 42, Color.white, TextAlignmentOptions.Center);
        gauge = ConnectStyle.Px("Dial", card, CardW * .5f - 162, 112, 324, 324).gameObject.AddComponent<SoilGauge>(); gauge.raycastTarget = false;
        percent = MenuStage.Words(card, "", 70, CardW * .5f - 120, 212, 240, 84, GameLook.Brown, TextAlignmentOptions.Center); kind = MenuStage.Words(card, "", 20, CardW * .5f - 120, 292, 240, 30, GameLook.BrownSoft, TextAlignmentOptions.Center);

        // Five bags to choose from.
        medicine = ConnectStyle.Px("Fertilizers", card, 0, 404, CardW, 400); MenuStage.Words(medicine, "Pupuk tanah", 21, 34, 0, 300, 32, GameLook.Action);
        var all = Resources.LoadAll<ItemSO>("Items/Farming").Where(i => i.IsFertilizer && i.IsSoilRestorer).OrderBy(i => (int)i.fertilizerLevel).ToArray(); const float tile = 92, gap = 13; float left = (CardW - all.Length * (tile + gap) + gap) * .5f;
        for (int i = 0; i < all.Length; i++)
        {
            var item = all[i]; var c = new Choice { item = item, rect = ConnectStyle.Px(item.itemName, medicine, left + i * (tile + gap), 42, tile, tile) };
            c.edge = ConnectStyle.Fill(c.rect, GameLook.Action, 24); c.edge.raycastTarget = true; c.fill = ConnectStyle.Fill(ConnectStyle.Stretch("Fill", c.rect, 4), Color.white, 20);
            var button = c.rect.gameObject.AddComponent<Button>(); button.targetGraphic = c.edge; button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => SelectTerra(item)); c.rect.gameObject.AddComponent<MainMenuButtonAudio>();
            c.picture = MenuStage.Picture(c.rect, 14, 10, 64); MenuStage.Show(c.picture, MenuStage.Art(item));
            var tag = ConnectStyle.Px("Count", c.rect, tile - 36, tile - 30, 34, 26); c.tag = ConnectStyle.Fill(tag, GameLook.Brown, 13); c.count = MenuStage.Words(tag, "", 17, 0, 0, 34, 26, Color.white, TextAlignmentOptions.Center); choices.Add(c);
        }
        var about = ConnectStyle.Px("About", medicine, 30, 150, CardW - 60, 92); ConnectStyle.Fill(about, new Color(.25f, .15f, .07f, .07f), 20);
        itemName = MenuStage.Words(about, "", 22, 22, 12, 300, 34, GameLook.Brown); itemText = MenuStage.Words(about, "", 18, 22, 47, 300, 30, GameLook.BrownSoft); result = MenuStage.Words(about, "", 27, 316, 0, 184, 92, MenuStage.Enough, TextAlignmentOptions.MidlineRight);
        use = MenuStage.Press(medicine, "Masukkan pupuk", "Enter", 30, 260, CardW - 60, 70, true, () => TryUseSelected(), 26); said = MenuStage.Words(medicine, "", 18, 24, 338, CardW - 48, 30, MenuStage.Missing, TextAlignmentOptions.Center);

        // Or, while it rests: how long still.
        resting = ConnectStyle.Px("Resting", card, 0, 420, CardW, 380); var calm = ConnectStyle.Px("Panel", resting, 30, 0, CardW - 60, 300); ConnectStyle.Fill(calm, new Color(Rest.r, Rest.g, Rest.b, .16f), 24);
        restPicture = MenuStage.Picture(calm, 26, 26, 104); restDays = MenuStage.Words(calm, "", 34, 152, 30, 340, 46, GameLook.Brown); restText = MenuStage.Words(calm, "", 20, 152, 80, 344, 56, GameLook.BrownSoft, TextAlignmentOptions.TopLeft, true);
        restBar = MenuStage.MakeMeter(calm, 26, 160, CardW - 112, 20, Rest, true); MenuStage.Words(calm, "Batch ini istirahat dulu. Pohon boleh tetap di sini, tanaman lain menunggu sampai selesai.", 19, 26, 200, CardW - 112, 80, GameLook.BrownSoft, TextAlignmentOptions.TopLeft, true);

        if (MenuStage.Phone) MenuStage.Hints(safe, ("Esc", "Tutup", Close)); else MenuStage.Hints(safe, ("WASD", "Pilih batch", null), ("Q E", "Pilih pupuk", null), ("Esc", "Tutup", Close));
    }

    void Unbind() { foreach (var list in parts.Values) foreach (var f in list) if (f != null) f.SoilChanged -= SoilChanged; }

    void Bind()
    {
        Unbind(); SoilScannerService.GetBatches(heads, parts); known = Count(); foreach (var p in patches) Destroy(p.rect.gameObject); patches.Clear();
        foreach (var f in parts.Values.SelectMany(l => l)) f.SoilChanged += SoilChanged;
        // The one that needs help most is chosen first.
        if (Head == null && heads.Count > 0) SelectedBatch = heads.OrderBy(f => f.SoilSnapshot.IsRestoring).ThenBy(f => f.SoilSnapshot.Fertility).ThenBy(f => f.BatchNumber).First().BatchNumber;
        const float w = 276, h = 400, gap = 18; int across = Mathf.Max(4, Mathf.CeilToInt(heads.Count / 2f)); float fit = Mathf.Min(1f, (MapW + gap) / (across * (w + gap))); int at = 0;
        foreach (var head in heads)
        {
            int number = head.BatchNumber, column = at % across, line = at++ / across; var p = new Patch { head = head, parts = parts[number], tone = Tone(head.SoilSnapshot), middle = new Vector2(column * .25f, -line), size = fit };
            p.rect = ConnectStyle.Px("Batch " + number, map, 0, 0, w, h); p.rect.pivot = new Vector2(.5f, .5f); p.rect.anchoredPosition = new Vector2((column * (w + gap) + w * .5f) * fit, -(line * (h + 12) + h * .5f) * fit); p.rect.localScale = Vector3.one * fit;
            ConnectStyle.Fill(ConnectStyle.Px("Shadow", p.rect, -3, 5, w + 6, h + 4), new Color(0, 0, 0, .22f), 34); p.edge = ConnectStyle.Fill(ConnectStyle.Stretch("Edge", p.rect, -6), Color.clear, 36); p.fill = ConnectStyle.Fill(ConnectStyle.Stretch("Fill", p.rect), p.tone, 30); p.fill.raycastTarget = true;
            var button = p.rect.gameObject.AddComponent<Button>(); button.targetGraphic = p.fill; button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => SelectBatch(number)); p.rect.gameObject.AddComponent<MainMenuButtonAudio>();
            MenuStage.Words(p.rect, "Batch " + number, 30, 24, 18, 220, 42, Color.white); MenuStage.Words(p.rect, $"{p.parts.Sum(f => f.Columns * f.Rows)} petak", 18, 24, 56, 220, 26, new Color(1, 1, 1, .85f));
            p.dial = ConnectStyle.Px("Dial", p.rect, 33, 98, 210, 210).gameObject.AddComponent<SoilGauge>(); p.dial.raycastTarget = false; p.dial.plain = true; p.dial.thick = 20; p.dial.track = new Color(0, 0, 0, .16f);
            p.big = MenuStage.Words(p.rect, "", 46, 58, 158, 160, 58, Color.white, TextAlignmentOptions.Center); p.small = MenuStage.Words(p.rect, "", 18, 58, 212, 160, 26, new Color(1, 1, 1, .9f), TextAlignmentOptions.Center);
            var tag = ConnectStyle.Px("State", p.rect, 24, 326, w - 48, 50); ConnectStyle.Fill(tag, GameLook.Bright, 25); p.word = MenuStage.Words(tag, "", 22, 8, 0, w - 64, 50, GameLook.Brown, TextAlignmentOptions.Center); patches.Add(p);
        }
    }

    static string When(int inDays)
    {
        if (TimeManager.Instance == null) return ""; GameScheduleData.Date(TimeManager.Instance.day + inDays, out _, out int season, out int day); return $"{day} {GameScheduleData.SeasonName(season)}";
    }

    public void Refresh()
    {
        if (closing || title == null) return; dirty = false; if (known != Count()) Bind();
        foreach (var p in patches)
        {
            var s = p.head.SoilSnapshot; p.big.text = s.IsRestoring ? s.RemainingDays + " hari" : s.Percent + "%"; p.big.fontSize = p.big.fontSizeMax = s.IsRestoring ? 34 : 46; p.small.text = s.IsRestoring ? "jadi " + s.TargetPercent + "%" : "kesuburan"; p.word.text = s.IsRestoring ? "Dipulihkan" : s.IsDead || s.Condition != FieldSoilCondition.Poor ? s.ConditionName : "Perlu diobati";
        }
        var head = Head; int sick = heads.Count(f => !f.SoilSnapshot.IsRestoring && f.SoilSnapshot.Condition == FieldSoilCondition.Poor), calm = heads.Count(f => f.SoilSnapshot.IsRestoring);
        summary.text = heads.Count == 0 ? "belum ada ladang" : (sick > 0 ? $"{sick} batch perlu diobati" : "tidak ada yang perlu diobati") + (calm > 0 ? $", {calm} dipulihkan" : "");
        medicine.gameObject.SetActive(false); resting.gameObject.SetActive(false); if (head == null) { title.text = "Pilih batch"; return; }

        var soil = head.SoilSnapshot; var mine = parts[head.BatchNumber]; int plots = mine.Sum(f => f.Columns * f.Rows); title.text = "Batch " + head.BatchNumber; size.text = $"{plots:0} petak" + (soil.IsRestoring ? "" : $", panen sampai bintang {soil.MostStars}"); state.text = soil.IsRestoring ? "Dipulihkan" : soil.Condition == FieldSoilCondition.Poor && !soil.IsDead ? "Perlu diobati" : soil.ConditionName; kind.text = "kesuburan";
        if (soil.IsRestoring)
        {
            resting.gameObject.SetActive(true); later = soil.TargetPercent / 100f; MenuStage.Show(restPicture, MenuStage.Art(choices.FirstOrDefault(c => c.item.Id == soil.RestorationItemId)?.item)); restDays.text = soil.RemainingDays + " hari lagi"; restText.text = $"Jadi {soil.TargetPercent}% pada {When(soil.RemainingDays)}"; restBar.Set(1f - soil.RemainingDays / (float)Mathf.Max(1, soil.TotalDays)); return;
        }
        medicine.gameObject.SetActive(true); if (SelectedTerra == null) SelectedTerra = Advice(soil.Percent); bool full = soil.Percent >= 100; string reason = null; bool can = SelectedTerra != null && head.CanBeginSoilRestoration(out reason);
        foreach (var c in choices)
        {
            int have = bag.GetCount(c.item); bool on = c.item == SelectedTerra; c.edge.color = on ? GameLook.Action : Color.clear; c.fill.color = on ? new Color(1f, .93f, .83f) : new Color(.25f, .15f, .07f, .07f); c.rect.localScale = Vector3.one * (on ? 1.06f : 1f); c.picture.color = new Color(1, 1, 1, have > 0 ? 1f : .38f); c.tag.gameObject.SetActive(have > 0); c.count.text = have > 99 ? "99" : have.ToString();
        }
        var chosen = SelectedTerra; later = chosen != null && !full ? After(chosen, soil.Percent) / 100f : 0f; if (chosen == null) return; int owned = bag.GetCount(chosen);
        itemName.text = chosen.itemName; itemText.text = (chosen.soilRestorePercent is > 0 and < 100 ? $"+{chosen.soilRestorePercent}%" : "Sampai 100%") + $" dalam {chosen.soilRestorationDays} hari"; result.text = full ? "" : $"jadi {After(chosen, soil.Percent)}%";
        use.interactable = can && owned > 0; said.color = use.interactable ? GameLook.BrownSoft : full ? MenuStage.Enough : MenuStage.Missing; said.text = !can ? reason : owned < 1 ? "Pupuk ini belum ada di tas" : $"Selesai {When(chosen.soilRestorationDays)}, butuh 1 pupuk";
    }

    /// <summary>Colours and the dial glide to what they have to be.</summary>
    void Paint()
    {
        float go = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f), beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.4f);
        foreach (var p in patches)
        {
            if (p.head == null) continue; bool on = p.head.BatchNumber == SelectedBatch; var soil = p.head.SoilSnapshot; p.tone = Color.Lerp(p.tone, Tone(soil), go); p.fill.color = p.tone; p.edge.color = on ? Color.Lerp(Color.white, new Color(1f, .93f, .8f), beat) : Color.clear;
            float has = soil.Fertility / (float)FieldSoilState.MaximumFertility; p.shown = Mathf.Lerp(Mathf.Max(0f, p.shown), has, go); if (Mathf.Abs(has - p.shown) < .002f) p.shown = has; p.dial.Show(p.shown, soil.IsRestoring ? soil.TargetPercent / 100f : 0f, Color.white);
            p.rect.localScale = Vector3.Lerp(p.rect.localScale, Vector3.one * (p.size * (on ? 1.03f : .97f)), go);
        }
        var head = Head; if (head == null) return; var s = head.SoilSnapshot; float want = s.Fertility / (float)FieldSoilState.MaximumFertility; if (shown < 0f) { shown = 0f; tone = Tone(s); } shown = Mathf.Abs(want - shown) < .002f ? want : Mathf.Lerp(shown, want, go); tone = Color.Lerp(tone, Tone(s), go);
        percent.text = Mathf.RoundToInt(shown * 100f) + "%"; pill.color = tone; gauge.Show(shown, later, tone);
    }
}
