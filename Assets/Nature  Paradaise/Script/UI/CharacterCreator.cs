using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>The character screen of a new game: who you are, names, build, hair, head, face, clothes. Mouse, keyboard and touch.</summary>
[DefaultExecutionOrder(-9600)]
public sealed class CharacterCreator : MonoBehaviour
{
    public static CharacterCreator Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public static CharacterParts Parts(bool female) => CharacterParts.Of(female);

    public CharacterLook Look { get; private set; } = new();
    public int Step { get; private set; }
    public static readonly string[] Steps = { "Profil", "Tubuh", "Rambut", "Wajah", "Pakaian" };
    static readonly string[][] Parts_ = { Array.Empty<string>(), new[] { "Ukuran", "Bentuk" }, new[] { "Model", "Warna" }, new[] { "Kepala", "Mata", "Alis" }, new[] { "Atasan", "Bawahan", "Sepatu", "Tas" } };
    /// <summary>The open half of a step that has several.</summary>
    public int Part { get; private set; }
    public static int PartsOf(int step) => Mathf.Max(1, Parts_[step].Length);

    static readonly string[] Skins = { "#E0AE8E", "#D69C78", "#CC8F66", "#B97A52", "#A06542", "#835033", "#663C28", "#4A2B1F" };
    static readonly string[] Hairs = { "#1E1A1B", "#33241F", "#5A3826", "#8A5A30", "#B98345", "#D9B070", "#8C3F26", "#8F8A88", "#2F5573", "#8A4F72" };
    static readonly string[] Cloths = { "#EDE6D6", "#2B2D33", "#3D5C8A", "#7FA3C4", "#3F6B45", "#9DB17C", "#A8443A", "#D79A32", "#B59A72", "#6B4A34", "#8A6AA0", "#D88FA0" };

    Action<CharacterLook> onDone; RectTransform sheet, page; float top; TMP_Text chosen, ask, notice, nextLabel; readonly List<Button> pills = new(); readonly List<Row> rows = new(); int row; float previousScale; bool closed;
    TMP_InputField[] fields = Array.Empty<TMP_InputField>();
    sealed class Row { public Action<int> move; public Func<int, bool> climb; public Action paint; public MainMenuRoundedImage fill; }

    /// <param name="from">The look to start from: null for a new person.</param>
    public static void Show(Action<CharacterLook> done, CharacterLook from = null)
    {
        if (IsOpen || done == null) return;
        var screen = new GameObject("Character Creator", typeof(RectTransform)).AddComponent<CharacterCreator>(); Instance = screen; screen.onDone = done; if (from != null && from.made) screen.Look = from.Copy(); else First(screen.Look);
        // Opened while playing: the world waits.
        screen.player = FindFirstObjectByType<PlayerController>(); if (screen.player != null) { screen.player.AcquireMovementLock(screen); WorldInteractionPrompt.AcquireSuppression(screen); TimeManager.Instance?.AcquirePause(screen); }
        screen.previousScale = Time.timeScale; GameplayInput.ConsumeCurrentFrame(); EventSystem.current?.SetSelectedGameObject(null); screen.Build();
    }

    // ---------- The figure ----------

    GameObject stage; Transform figure; Camera eye; RenderTexture film; CharacterParts parts; CharacterOutfit worn; PlayerController player; Light lamp; Light sun; float turn = 12; int near; Vector3 seenAt = new(0, .84f, 0); float seenAway = 4.6f; Transform foot;
    static readonly Vector3 Far = new(0, -3000, 0);

    void Figure()
    {
        parts = Parts(Look.female); if (stage != null) { stage.SetActive(false); Destroy(stage); }
        stage = new GameObject("Character Stage"); stage.transform.position = Far; worn = null; figure = null;
        if (parts == null || parts.figure == null) return;
        figure = Instantiate(parts.figure, stage.transform).transform; figure.localPosition = Vector3.zero;
        var animator = figure.GetComponentInChildren<Animator>(); if (animator == null) animator = figure.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = parts.moves; animator.applyRootMotion = false; animator.updateMode = AnimatorUpdateMode.UnscaledTime; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var body = figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).OrderByDescending(s => s.sharedMesh.vertexCount).First();
        foreach (var other in figure.GetComponentsInChildren<Renderer>(true)) other.enabled = false;
        worn = parts.Wear(body); worn.whilePaused = true;
        // As tall as a person, whatever the file's own size is: the head joint sits at 85% of the height.
        head = body.bones.FirstOrDefault(b => b != null && b.name == "mixamorig:Head"); foot = body.bones.FirstOrDefault(b => b != null && b.name == "mixamorig:LeftFoot"); hips = body.bones.FirstOrDefault(b => b != null && b.name == "mixamorig:Hips"); leftHand = body.bones.FirstOrDefault(b => b != null && b.name == "mixamorig:LeftHand"); rightHand = body.bones.FirstOrDefault(b => b != null && b.name == "mixamorig:RightHand"); figure.localScale = Vector3.one; float at = head != null ? head.position.y - Far.y : 1; fit = Vector3.one * (1.75f * .85f / Mathf.Max(.01f, at)); Redress();
    }
    Transform head, hips, leftHand, rightHand; Vector3 fit = Vector3.one;

    void Redress() { if (worn == null) return; worn.Dress(Look); figure.localScale = fit * Look.Scale; }

    // The figure stands in the same daylight at any hour, wherever the screen is opened.
    void Before(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) { if (camera != eye) return; sun = RenderSettings.sun; if (sun != null && sun.enabled) sun.enabled = false; else sun = null; lamp.enabled = true; fogged = RenderSettings.fog; RenderSettings.fog = false; }
    void After(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) { if (camera != eye) return; lamp.enabled = false; if (sun != null) sun.enabled = true; RenderSettings.fog = fogged; }
    bool fogged, turned; float front;

    void LateUpdate()
    {
        if (eye == null) return;
        if (figure != null) figure.localRotation = Quaternion.Euler(0, 180 + turn, 0);
        if (leftHand != null && rightHand != null) PlayerHeldTools.Relax(figure, leftHand, rightHand);
        // The whole figure, the head, or the shoes. The head joint sits at 85% of the height; hair stands a little above that.
        float tall = (head != null ? (head.position.y - Far.y) / .85f : 1.65f) + .04f;
        var goal = near == 1 && head != null ? head.position - Far + Vector3.up * .07f : near == 2 && foot != null ? new Vector3(0, .17f, 0) : new Vector3(0, tall * .5f, 0); float away = near == 1 ? 1.5f : near == 2 ? 1.5f : 4.6f * Mathf.Max(.95f, tall / 1.68f), k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 7);
        if (near != 1 && hips != null && foot != null) { goal.x = hips.position.x - Far.x; goal.z = hips.position.z - Far.z; }
        seenAt = Vector3.Lerp(seenAt, goal, k); seenAway = Mathf.Lerp(seenAway, away, k); eye.transform.position = Far + seenAt + new Vector3(0, near == 2 ? .30f : .05f, -seenAway); eye.transform.LookAt(Far + seenAt);
    }

    // ---------- Keys ----------

    void Update()
    {
        if (closed || GameplayInput.ConsumedThisFrame) return;
#if UNITY_EDITOR
        var focus = UnityEditor.EditorWindow.focusedWindow; if (focus == null || focus.GetType().Name != "GameView") return;
#else
        if (!Application.isFocused) return;
#endif
        if (Input.GetKeyDown(KeyCode.Escape)) { Back(); return; }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { Next(); return; }
        if (fields.Any(f => f != null && f.isFocused)) { if (Input.GetKeyDown(KeyCode.Tab)) fields[(Array.FindIndex(fields, f => f.isFocused) + 1) % fields.Length].ActivateInputField(); return; }
        if (Input.GetKeyDown(KeyCode.Q)) Go(Step - 1); if (Input.GetKeyDown(KeyCode.E)) Go(Step + 1);
        if (Input.GetKeyDown(KeyCode.Tab)) Open((Part + 1) % PartsOf(Step));
        if (Input.GetKeyDown(KeyCode.DownArrow)) Climb(1); if (Input.GetKeyDown(KeyCode.UpArrow)) Climb(-1);
        if (Input.GetKeyDown(KeyCode.RightArrow)) Move(1); if (Input.GetKeyDown(KeyCode.LeftArrow)) Move(-1);
    }
    void Climb(int by) { if (row < rows.Count && rows[row].climb != null && rows[row].climb(by)) Changed(); else Choose(row + by); }
    void Choose(int n) { if (rows.Count == 0) return; row = (n + rows.Count) % rows.Count; Paint(); }
    public void Move(int by) { if (row < rows.Count) { rows[row].move(by); Changed(); } }
    void Changed() { Redress(); Paint(); }
    void Paint() { for (int i = 0; i < rows.Count; i++) { if (rows[i].fill != null) rows[i].fill.color = new Color(1f, .965f, .91f, i == row ? .24f : .12f); rows[i].paint(); } }

    public void Next()
    {
        if (Step == 0 && string.IsNullOrWhiteSpace(Look.playerName)) { Say("Isi dulu namamu."); return; }
        if (Step == 0 && string.IsNullOrWhiteSpace(Look.farmName)) { Say("Isi dulu nama kebunmu."); return; }
        if (Part < PartsOf(Step) - 1) { Open(Part + 1); return; }
        if (Step < Steps.Length - 1) { Go(Step + 1); return; }
        if (string.IsNullOrWhiteSpace(Look.playerName) || string.IsNullOrWhiteSpace(Look.farmName)) { Go(0); Say("Nama dan nama kebun belum diisi."); return; }
        Look.playerName = Look.playerName.Trim(); Look.farmName = Look.farmName.Trim(); Look.made = true; var done = onDone; Close(); done(Look);
    }
    public void Back() { if (Part > 0) Open(Part - 1); else if (Step > 0) Go(Step - 1, PartsOf(Step - 1) - 1); else Close(); GameplayInput.ConsumeCurrentFrame(); }
    void Say(string text) { notice.text = text; }

    public void Shuffle()
    {
        float Any(float most) => Mathf.Round(Random.Range(-most, most) * 5) / 5f; Color One(string[] from) => Hex(from[Random.Range(0, from.Length)]); Color Maybe() => Random.value < .65f ? Color.clear : One(Cloths); int Of(CharacterSlot slot) => parts == null ? 0 : Random.Range(0, Mathf.Max(1, parts.Options(slot).Length));
        Look.weight = Any(.8f); Look.height = Any(1); Look.shoulders = Any(.6f); Look.hips = Any(.6f); Look.muscle = Any(.6f); Look.chest = Any(.5f); Look.seat = Any(.5f); Look.chestLift = Look.seatLift = 0; Look.headShape = Random.Range(0, CharacterLook.HeadShapes.Length);
        Look.hair = 1 + Of(CharacterSlot.Hair); Look.eyes = Of(CharacterSlot.Eyes); Look.brows = Of(CharacterSlot.Brows); Look.top = Of(CharacterSlot.Top); Look.bottom = Of(CharacterSlot.Bottom); Look.shoes = 1 + Of(CharacterSlot.Shoes); Look.bag = Random.Range(0, 1 + (parts == null ? 0 : parts.Options(CharacterSlot.Bag).Length));
        Look.skinColor = One(Skins); Look.hairColor = One(Hairs); Look.topColor = Maybe(); Look.bottomColor = Maybe(); Look.shoesColor = Look.bagColor = Color.clear; Changed();
    }

    public void Close()
    {
        if (closed) return; closed = true; if (Instance == this) Instance = null; GameplayInput.ConsumeCurrentFrame(); Release();
        gameObject.SetActive(false); Destroy(gameObject);
    }
    void Release() { if (player == null) return; player.ReleaseMovementLock(this); WorldInteractionPrompt.ReleaseSuppression(this); TimeManager.Instance?.ReleasePause(this); player = null; }
    void OnDestroy() { Release(); UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= Before; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= After; if (lamp != null) Destroy(lamp.gameObject); if (Instance == this) Instance = null; if (stage != null) Destroy(stage); if (eye != null) Destroy(eye.gameObject); if (film != null) { film.Release(); Destroy(film); } }

    // ---------- Drawing ----------

    const float Left = 800, Wide = 960;
    static Color Hex(string text) { ColorUtility.TryParseHtmlString(text, out var c); return c; }

    void Build()
    {
        var safe = MenuStage.Open(gameObject, 720); sheet = MenuStage.Sheet("Character", safe, 1800, 1000);
        film = new RenderTexture(1080, 1260, 24) { antiAliasing = 4 }; eye = new GameObject("Character Camera").AddComponent<Camera>(); eye.targetTexture = film; eye.fieldOfView = 27; eye.nearClipPlane = .05f; eye.farClipPlane = 40; eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.44f, .58f, .56f);
        lamp = new GameObject("Character Light").AddComponent<Light>(); lamp.type = LightType.Directional; lamp.color = new Color(1f, .97f, .92f); lamp.intensity = 1.15f; lamp.shadows = LightShadows.Soft; lamp.transform.rotation = Quaternion.Euler(38, 28, 0); lamp.enabled = false; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += Before; UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += After;
        var frame = ConnectStyle.Px("Figure", sheet, 30, 110, 720, 840); ConnectStyle.Fill(frame, Color.white, 34).raycastTarget = true; frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var view = ConnectStyle.Px("View", frame, 0, 0, 720, 840).gameObject.AddComponent<RawImage>(); view.texture = film; view.raycastTarget = true; view.gameObject.AddComponent<CreatorTurn>().Turned = by => turn -= by * .4f;
        MenuStage.Words(frame, "geser untuk memutar", 19, 0, 806, 720, 30, new Color(1, 1, 1, .8f), TextAlignmentOptions.Center);

        for (int i = 0; i < Steps.Length; i++) { int at = i; pills.Add(MenuStage.GlassPill(sheet, Steps[i], null, 30 + i * 348, 24, 336, 56, () => Go(at))); }
        ask = MenuStage.Words(sheet, "", 40, Left, 108, 420, 60, Color.white); chosen = MenuStage.Words(sheet, "", 26, Left + 420, 108, Wide - 420, 60, GameLook.Gold, TextAlignmentOptions.Right); notice = MenuStage.Words(sheet, "", 22, Left, 842, Wide, 34, GameLook.Gold);
        MenuStage.GlassPill(sheet, "Kembali", null, Left, 886, 210, 64, Back); MenuStage.GlassPill(sheet, "Acak", null, Left + 230, 886, 210, 64, Shuffle);
        var next = MenuStage.Press(sheet, "Lanjut", null, Left + 640, 886, 320, 64, true, Next, 28); nextLabel = next.GetComponentInChildren<TMP_Text>();
        MenuStage.Hints(safe, ("Q E", "Langkah", null), ("Tab", "Bagian", null), ("Panah", "Pilih", null));
        Figure(); Go(0);
    }

    public void Open(int part) => Go(Step, part);
    public void Go(int step, int part = 0)
    {
        if (step < 0 || step >= Steps.Length) return;
        Step = step; var halves = Parts_[step]; Part = Mathf.Clamp(part, 0, PartsOf(step) - 1); row = 0; rows.Clear(); top = 0; fields = Array.Empty<TMP_InputField>(); if (page != null) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
        page = ConnectStyle.Px("Page", sheet, Left, 184, Wide, 650); ask.text = Steps[step]; notice.text = ""; chosen.text = ""; near = step is 2 or 3 ? 1 : step == 4 && Part == 2 ? 2 : 0; bool behind = step == 4 && Part == 3; if (behind != turned) { if (behind) { front = turn; turn = 150; } else turn = front; turned = behind; } nextLabel.text = step == Steps.Length - 1 && Part == PartsOf(step) - 1 ? "Jadi!" : "Lanjut";
        for (int i = 0; i < pills.Count; i++) Lit(pills[i], i == step);
        if (halves.Length > 1)
        {
            float w = (Wide - (halves.Length - 1) * 12f) / halves.Length; for (int i = 0; i < halves.Length; i++) { int at = i; Lit(MenuStage.GlassPill(page, halves[i], null, i * (w + 12), 0, w, 50, () => Open(at)), i == Part, GameLook.Orange, Color.white); }
            top = 66;
        }
        switch (step * 10 + Part)
        {
            case 0:
                Who(); fields = new[] { Field("Namamu", "Tulis namamu", 282, Look.playerName, s => Look.playerName = s), Field("Nama kebun", "Tulis nama kebunmu", 430, Look.farmName, s => Look.farmName = s) };
                break;
            case 10:
                Presets(); Bar("Berat", "kurus", "gendut", 1, () => Look.weight, v => Look.weight = v); Bar("Tinggi", "pendek", "tinggi", 2, () => Look.height, v => Look.height = v); Bar("Otot", "biasa", "berotot", 3, () => Look.muscle, v => Look.muscle = v);
                Colors("Warna kulit", Skins, 4, () => Look.skinColor, c => Look.skinColor = c);
                break;
            case 11:
                Bar("Bahu", "kecil", "lebar", 0, () => Look.shoulders, v => Look.shoulders = v); Bar("Pinggul", "kecil", "besar", 1, () => Look.hips, v => Look.hips = v);
                Bar("Dada", "kecil", "besar", 2, () => Look.chest, v => Look.chest = v); Bar("Posisi dada", "turun", "naik", 3, () => Look.chestLift, v => Look.chestLift = v);
                Bar("Bokong", "kecil", "besar", 4, () => Look.seat, v => Look.seat = v); Bar("Posisi bokong", "turun", "naik", 5, () => Look.seatLift, v => Look.seatLift = v);
                break;
            case 20: Grid(new[] { ("Botak", "Botak") }.Concat(Pictures(CharacterSlot.Hair)).ToArray(), 6, () => Look.hair, n => Look.hair = n); Colors("Warna rambut", Hairs, 0, () => Look.hairColor, c => Look.hairColor = c); break;
            case 21: Colors("Warna rambut", Hairs, 0, () => Look.hairColor, c => Look.hairColor = c); Free(1, () => Look.hairColor, c => Look.hairColor = c); break;
            case 30: Grid(CharacterLook.HeadShapes.Select((n, i) => (n, "Kepala" + i)).ToArray(), 4, () => Look.headShape, n => Look.headShape = n); break;
            case 31: Grid(Pictures(CharacterSlot.Eyes), 4, () => Look.eyes, n => Look.eyes = n); break;
            case 32: Grid(Pictures(CharacterSlot.Brows), 4, () => Look.brows, n => Look.brows = n); break;
            case 40: Grid(Pictures(CharacterSlot.Top), 6, () => Look.top, n => Look.top = n); Colors("Warna", Own, 0, () => Look.topColor, c => Look.topColor = c); break;
            case 41: Grid(Pictures(CharacterSlot.Bottom), 6, () => Look.bottom, n => Look.bottom = n); Colors("Warna", Own, 0, () => Look.bottomColor, c => Look.bottomColor = c); break;
            case 42: Grid(new[] { ("Tanpa sepatu", "Telanjang") }.Concat(Pictures(CharacterSlot.Shoes)).ToArray(), 4, () => Look.shoes, n => Look.shoes = n); Colors("Warna", Own, 0, () => Look.shoesColor, c => Look.shoesColor = c); break;
            case 43: Grid(new[] { ("Tanpa tas", "TanpaTas") }.Concat(Pictures(CharacterSlot.Bag)).ToArray(), 4, () => Look.bag, n => Look.bag = n); Colors("Warna", Own, 0, () => Look.bagColor, c => Look.bagColor = c); break;
        }
        Paint();
    }
    static void Lit(Button pill, bool on, Color? back = null, Color? ink = null)
    {
        var c = pill.colors; var full = back ?? GameLook.Bright; c.normalColor = c.selectedColor = on ? full : new Color(1f, .965f, .91f, .16f); c.highlightedColor = on ? full : new Color(1f, .965f, .91f, .3f); pill.colors = c; pill.GetComponentInChildren<TMP_Text>().color = on ? ink ?? GameLook.Brown : Color.white;
    }
    (string, string)[] Pictures(CharacterSlot slot) => parts == null ? Array.Empty<(string, string)>() : parts.Options(slot).Select(p => (p.label, p.picture)).ToArray();
    public static Texture2D Icon(bool female, string name) => Resources.Load<Texture2D>($"Characters/{(female ? "Cewek" : "Cowok")}/ikon/{name}");

    /// <summary>Every choice as a picture; the name of the chosen one stands at the top.</summary>
    void Grid((string name, string picture)[] all, int across, Func<int> get, Action<int> set)
    {
        const float gap = 12; float w = (Wide - (across - 1) * gap) / across, h = across > 4 ? 148 : 190; int at = rows.Count; var tiles = new (MainMenuRoundedImage ring, MainMenuRoundedImage fill)[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            int k = i; var tile = ConnectStyle.Px(all[i].name, page, i % across * (w + gap), top + i / across * (h + gap), w, h); tiles[i].ring = ConnectStyle.Fill(ConnectStyle.Px("Ring", tile, 0, 0, w, h), GameLook.Orange, 24); tiles[i].fill = ConnectStyle.Fill(ConnectStyle.Px("Fill", tile, 5, 5, w - 10, h - 10), Color.white, 20); tiles[i].fill.raycastTarget = true;
            float size = Mathf.Min(w, h) - 14; var art = Icon(Look.female, all[i].picture); if (art != null) { var image = ConnectStyle.Px("Picture", tile, (w - size) * .5f, (h - size) * .5f, size, size).gameObject.AddComponent<RawImage>(); image.texture = art; image.raycastTarget = false; } else MenuStage.Words(tile, all[i].name, 20, 8, 0, w - 16, h, Color.white, TextAlignmentOptions.Center);
            var button = tile.gameObject.AddComponent<Button>(); button.targetGraphic = tiles[i].fill; button.navigation = new Navigation { mode = Navigation.Mode.None }; var c = button.colors; c.highlightedColor = new Color(1, 1, 1, .8f); c.pressedColor = new Color(.85f, .85f, .85f, 1); button.colors = c; button.onClick.AddListener(() => { row = at; set(k); Changed(); });
        }
        top += Mathf.CeilToInt(all.Length / (float)across) * (h + gap) + 4; int count = all.Length;
        rows.Add(new Row
        {
            move = by => { if (count > 0) set((get() + by + count) % count); }, climb = by => { int to = get() + by * across; if (by > 0 && to >= count && get() / across < (count - 1) / across) to = count - 1; if (to < 0 || to >= count) return false; set(to); return true; },
            paint = () => { int now = Mathf.Clamp(get(), 0, Mathf.Max(0, count - 1)); for (int i = 0; i < count; i++) { tiles[i].ring.enabled = i == now; tiles[i].fill.color = i == now ? new Color(1f, .97f, .90f, 1) : new Color(.93f, .91f, .85f, .62f); } chosen.text = count == 0 ? "" : all[now].name; }
        });
    }

    void Who()
    {
        var tiles = new (MainMenuRoundedImage ring, MainMenuRoundedImage fill, TMP_Text word)[2]; const float w = (Wide - 16) / 2, h = 252;
        for (int i = 0; i < 2; i++)
        {
            bool female = i == 1; var tile = ConnectStyle.Px(female ? "Perempuan" : "Laki-laki", page, i * (w + 16), 0, w, h); tiles[i].ring = ConnectStyle.Fill(ConnectStyle.Px("Ring", tile, 0, 0, w, h), GameLook.Orange, 30); tiles[i].fill = ConnectStyle.Fill(ConnectStyle.Px("Fill", tile, 6, 6, w - 12, h - 12), Color.white, 25); tiles[i].fill.raycastTarget = true;
            var art = Icon(female, "Orang"); if (art != null) { var image = ConnectStyle.Px("Picture", tile, 14, 20, 212, 212).gameObject.AddComponent<RawImage>(); image.texture = art; image.raycastTarget = false; }
            tiles[i].word = MenuStage.Words(tile, female ? "Perempuan" : "Laki-laki", 34, 232, 0, w - 250, h, Color.white); var button = tile.gameObject.AddComponent<Button>(); button.targetGraphic = tiles[i].fill; button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => Become(female));
        }
        rows.Add(new Row { move = by => Become(!Look.female), paint = () => { for (int i = 0; i < 2; i++) { bool on = Look.female == (i == 1); tiles[i].ring.enabled = on; tiles[i].fill.color = on ? new Color(1f, .97f, .90f, 1) : new Color(1f, .965f, .91f, .16f); tiles[i].word.color = on ? GameLook.Brown : Color.white; } } });
    }

    /// <summary>Man or woman: each has an own body, hair and clothes.</summary>
    public void Become(bool female)
    {
        if (Look.female == female || Parts(female) == null) return;
        Look.female = female; First(Look); Figure(); Paint();
    }

    /// <summary>What a new person wears before anything is chosen.</summary>
    static void First(CharacterLook look)
    {
        var parts = Parts(look.female); look.eyes = look.brows = 0; look.hair = look.shoes = 1; look.bag = 0; look.topColor = look.bottomColor = look.shoesColor = look.bagColor = Color.clear; if (parts == null) return;
        look.hair = 1 + parts.Find(CharacterSlot.Hair, look.female ? "rpanjang" : "racak"); look.top = parts.Find(CharacterSlot.Top, look.female ? "gblussailor" : "kemeja"); look.bottom = parts.Find(CharacterSlot.Bottom, look.female ? "gplisket" : "jeans");
    }

    TMP_InputField Field(string title, string hint, float y, string now, Action<string> set)
    {
        MenuStage.Words(page, title, 27, 0, y, Wide, 40, Color.white);
        var field = ConnectStyle.Input(title, page, 0, y + 50, Wide, 78, hint, null, MainMenuIcon.Kind.Tag, 30); field.characterLimit = 16; field.text = now; field.onValueChanged.AddListener(s => { set(s); notice.text = ""; });
        return field;
    }

    const float High = 84, Pitch = 96;
    Row Base(string title, int n)
    {
        int at = rows.Count; var rect = ConnectStyle.Px(title, page, 0, top + n * Pitch, Wide, High); var made = new Row { fill = ConnectStyle.Fill(rect, Color.white, 24) }; made.fill.raycastTarget = true; rows.Add(made);
        rect.gameObject.AddComponent<MenuHover>().Over = () => { if (row != at) { row = at; Paint(); } };
        MenuStage.Words(rect, title, 26, 28, 0, 230, High, Color.white); return made;
    }
    void Arrows(Row made, int at)
    {
        void Arrow(string sign, float x, int by) => MenuStage.GlassPill(made.fill.transform, sign, null, x, 14, 56, 56, () => { row = at; Move(by); });
        Arrow("<", 268, -1); Arrow(">", Wide - 78, 1);
    }

    void Bar(string title, string low, string high, int n, Func<float> get, Action<float> set)
    {
        var made = Base(title, n); int at = rows.Count - 1; Arrows(made, at); const int Count = 11; var cells = new MainMenuRoundedImage[Count]; float from = 440, one = 30;
        MenuStage.Words(made.fill.transform, low, 20, 334, 0, 98, High, GameLook.Faint, TextAlignmentOptions.Center); MenuStage.Words(made.fill.transform, high, 20, from + Count * one + 6, 0, 98, High, GameLook.Faint, TextAlignmentOptions.Center);
        for (int i = 0; i < Count; i++)
        {
            int k = i; var cell = ConnectStyle.Px("Cell", made.fill.transform, from + i * one, 26, one, 32); cells[i] = ConnectStyle.Fill(ConnectStyle.Px("Dot", cell, 3, 6, one - 6, 20), Color.white, 8);
            var hit = cell.gameObject.AddComponent<Image>(); hit.color = Color.clear; var button = cell.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => { row = at; set((k - 5) / 5f); Changed(); });
        }
        made.move = by => set(Mathf.Clamp(Mathf.Round(get() * 5 + by) / 5f, -1, 1));
        made.paint = () => { int now = Mathf.RoundToInt(get() * 5) + 5; for (int i = 0; i < Count; i++) cells[i].color = i == now ? GameLook.Bright : i < now ? GameLook.Orange : new Color(1, 1, 1, .2f); };
    }

    /// <summary>The first choice is the colour the piece came in.</summary>
    static readonly string[] Own = new[] { "#00000000" }.Concat(Cloths).ToArray();

    void Colors(string title, string[] from, int n, Func<Color> get, Action<Color> set)
    {
        var made = Base(title, n); int at = rows.Count - 1; var dots = new RectTransform[from.Length]; bool own = from == Own; float room = (Wide - 290) / from.Length, size = Mathf.Min(46, room - 8);
        for (int i = 0; i < from.Length; i++)
        {
            var color = Hex(from[i]); var dot = dots[i] = ConnectStyle.Px("Color", made.fill.transform, 276 + i * room, (High - size) * .5f, size, size); dot.pivot = new Vector2(.5f, .5f); dot.anchoredPosition += new Vector2(size * .5f, -size * .5f);
            ConnectStyle.Fill(ConnectStyle.Px("Ring", dot, -4, -4, size + 8, size + 8), Color.white, size * .5f + 4); var fill = ConnectStyle.Fill(ConnectStyle.Px("Fill", dot, 0, 0, size, size), own && i == 0 ? new Color(.30f, .24f, .20f) : color, size * .5f); fill.raycastTarget = true; if (own && i == 0) MenuStage.Words(dot, "asli", 17, 0, 0, size, size, Color.white, TextAlignmentOptions.Center);
            var button = dot.gameObject.AddComponent<Button>(); button.targetGraphic = fill; button.transition = Selectable.Transition.None; button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => { row = at; set(color); Changed(); });
        }
        int Now() { int best = -1; if (own && get().a < .5f) return 0; for (int i = own ? 1 : 0; i < from.Length; i++) if (((Vector4)(Hex(from[i]) - get())).sqrMagnitude < .0004f) best = i; return best; }
        made.move = by => set(Hex(from[(Now() + by + from.Length) % from.Length]));
        made.paint = () => { int now = Now(); for (int i = 0; i < dots.Length; i++) { dots[i].GetChild(0).gameObject.SetActive(i == now); dots[i].localScale = Vector3.one * (i == now ? 1.12f : 1); } };
    }

    /// <summary>Any colour at all: hue, strength and light.</summary>
    void Free(int n, Func<Color> get, Action<Color> set)
    {
        float h, s, v; Color.RGBToHSV(get(), out h, out s, out v);
        void Part(string title, int at, Func<float> read, Action<float> write) => Bar(title, "", "", at, () => { var c = get(); if (((Vector4)(Color.HSVToRGB(h, s, v) - c)).sqrMagnitude > .0004f) Color.RGBToHSV(c, out h, out s, out v); return read() * 2 - 1; }, x => { write((x + 1) * .5f); set(Color.HSVToRGB(h, s, v)); });
        Part("Warna bebas", n, () => h, x => h = Mathf.Min(x, .98f)); Part("Kuat", n + 1, () => s, x => s = x); Part("Terang", n + 2, () => v, x => v = Mathf.Max(.08f, x));
    }

    void Presets()
    {
        var all = new (string name, float weight, float height)[] { ("Sedang", 0, 0), ("Kurus", -.6f, 0), ("Kering", -1, .2f), ("Gendut", 1, 0), ("Tinggi", 0, 1), ("Pendek", 0, -1) }; float w = (Wide - 5 * 12) / 6;
        for (int i = 0; i < all.Length; i++) { var one = all[i]; MenuStage.GlassPill(page, one.name, null, i * (w + 12), top + 8, w, 64, () => { Look.weight = one.weight; Look.height = one.height; Changed(); }); }
    }
}

/// <summary>Dragging turns the figure.</summary>
public sealed class CreatorTurn : MonoBehaviour, IDragHandler
{
    public Action<float> Turned;
    public void OnDrag(PointerEventData data) => Turned?.Invoke(data.delta.x);
}
