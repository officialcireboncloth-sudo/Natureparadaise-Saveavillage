using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>What the arena shows on the screen: the choice before, both sides and the time meanwhile, the outcome after.</summary>
public sealed class ArenaHud : MonoBehaviour
{
    static readonly Color Ours = new(.18f, .58f, .7f), Theirs = new(.87f, .36f, .28f), Pale = new(1f, 1f, 1f, .95f);
    static readonly string[] About = { "Lawan santai, hewan Lv.2", "Seimbang, hewan Lv.6", "Cepat dan tepat, hewan Lv.11" };

    ArenaMatch match;
    RectTransform safe, choice, field, outcome;
    Image flash;
    TMP_Text clock, big;
    float hurtAt = -9f, bigAt = -9f;
    int shownCount = -1, shownSecond = -1;
    bool oldCursor; CursorLockMode oldLock; bool cursor;

    readonly List<ConnectStyle.ButtonParts> gradeButtons = new();
    readonly List<(Image art, TMP_Text name, TMP_Text note)> slots = new();
    TMP_Text about;

    sealed class Row { public ArenaUnit unit; public RectTransform fill; public Graphic face; public TMP_Text name; public readonly List<(ArenaUnit unit, Image art)> animals = new(); }
    readonly List<Row> rows = new();

    public static ArenaHud Create(ArenaMatch match)
    {
        var hud = new GameObject("Tampilan Arena").AddComponent<ArenaHud>();
        hud.match = match;
        var canvas = ConnectStyle.Canvas(hud.transform, "Arena Canvas", 440);
        if (EventSystem.current == null) new GameObject("EventSystem_Arena", typeof(EventSystem), typeof(StandaloneInputModule));
        var veil = ConnectStyle.Stretch("Kena", canvas.transform).gameObject.AddComponent<Image>();
        veil.color = Color.clear; veil.raycastTarget = false; hud.flash = veil;
        hud.safe = ConnectStyle.Stretch("SafeArea", canvas.transform);
        hud.safe.gameObject.AddComponent<SafeAreaFitter>();
        return hud;
    }

    void Mouse(bool free)
    {
        if (free == cursor) return;
        cursor = free;
        if (free) { oldCursor = Cursor.visible; oldLock = Cursor.lockState; Cursor.visible = true; Cursor.lockState = CursorLockMode.None; }
        else { Cursor.visible = oldCursor; Cursor.lockState = oldLock; }
    }
    void OnDestroy() => Mouse(false);

    static RectTransform Middle(string name, Transform parent, float w, float h, float y, bool top)
    {
        var at = new Vector2(.5f, top ? 1f : .5f);
        var rect = GameplayHUDStyle.Rect(name, parent, at, at);
        rect.pivot = at; rect.sizeDelta = new Vector2(w, h); rect.anchoredPosition = new Vector2(0f, y);
        return rect;
    }

    static RectTransform Card(string name, Transform parent, float w, float h)
    {
        var card = Middle(name, parent, w, h, 0f, false);
        var shadow = ConnectStyle.Stretch("Shadow", card); shadow.offsetMin = new Vector2(-3, -9); shadow.offsetMax = new Vector2(3, -1);
        ConnectStyle.Fill(shadow, new Color(.04f, .07f, .02f, .24f), 26);
        ConnectStyle.Fill(ConnectStyle.Stretch("Body", card), ConnectStyle.Paper, 24).raycastTarget = true;
        return card;
    }

    // ---- Before ----

    public void ShowChoice()
    {
        Mouse(true);
        const float W = 620f, Pad = 30f;
        choice = Card("Pilih Lawan", safe, W, 470f);
        ConnectStyle.Label("Title", choice, "Arena 2 lawan 2", 27, Pad, 20, 400, 36, ConnectStyle.Ink, true);
        ConnectStyle.Label("Sub", choice, "Kamu dan Sari melawan dua petarung desa", 17, Pad, 56, W - 2 * Pad, 26, ConnectStyle.Muted);
        var close = ConnectStyle.Button("Close", choice, W - 60, 18, 40, 40, null, ConnectStyle.Tone.Ghost, "ic_tutup", MainMenuIcon.Kind.Close, iconSize: 24, radius: 20);
        close.button.onClick.AddListener(() => match.Cancel());

        ConnectStyle.Label("Lawan", choice, "Lawan", 18, Pad, 98, 200, 28, ConnectStyle.Ink, true);
        float w = (W - 2 * Pad - 20) / 3f;
        for (int i = 0; i < ArenaMatch.Grades.Length; i++)
        {
            int g = i;
            var b = ConnectStyle.Button("Lawan " + i, choice, Pad + i * (w + 10), 130, w, 50, ArenaMatch.Grades[i].name, ConnectStyle.Tone.Plain, fontSize: 19);
            b.button.onClick.AddListener(() => { match.grade = g; Paint(); });
            gradeButtons.Add(b);
        }
        about = ConnectStyle.Label("Tentang", choice, "", 15, Pad, 184, W - 2 * Pad, 24, ConnectStyle.Muted);

        ConnectStyle.Label("Hewan", choice, "Hewan yang kamu bawa", 18, Pad, 220, 300, 28, ConnectStyle.Ink, true);
        ConnectStyle.Label("Ketuk", choice, "ketuk untuk mengganti", 15, W - Pad - 220, 220, 220, 28, ConnectStyle.Muted, align: TextAlignmentOptions.MidlineRight);
        for (int i = 0; i < ArenaMatch.MostAnimals; i++)
        {
            int s = i;
            var b = ConnectStyle.Button("Hewan " + i, choice, Pad + i * (w + 10), 252, w, 122, null, ConnectStyle.Tone.Plain, radius: 16);
            b.button.onClick.AddListener(() => { match.Next(s); Paint(); });
            var art = ConnectStyle.Px("Potret", b.rect, (w - 62) * .5f, 8, 62, 62).gameObject.AddComponent<Image>();
            art.preserveAspect = true; art.raycastTarget = false;
            slots.Add((art, ConnectStyle.Label("Nama", b.rect, "", 17, 6, 70, w - 12, 24, ConnectStyle.Ink, true, align: TextAlignmentOptions.Center),
                ConnectStyle.Label("Ket", b.rect, "", 14, 6, 92, w - 12, 22, ConnectStyle.Muted, align: TextAlignmentOptions.Center)));
        }
        var go = ConnectStyle.Button("Mulai", choice, Pad, 396, W - 2 * Pad, 52, "Mulai Tanding", ConnectStyle.Tone.Primary, fontSize: 21);
        go.button.onClick.AddListener(() => match.Begin());
        Paint();
        Fit(choice);
    }

    void Paint()
    {
        for (int i = 0; i < gradeButtons.Count; i++) ConnectStyle.Paint(gradeButtons[i], i == match.grade ? ConnectStyle.Tone.Tab : ConnectStyle.Tone.Plain);
        about.text = About[match.grade];
        for (int i = 0; i < slots.Count; i++)
        {
            var pick = match.picks[i]; var (art, name, note) = slots[i];
            art.sprite = pick.None ? null : PetIcons.Head(pick.kind);
            art.color = pick.None ? Color.clear : Color.white;
            name.text = pick.None ? "Kosong" : pick.own != null ? pick.own.DisplayName : WildPet.Of(pick.kind).name;
            note.text = pick.None ? "tanpa hewan" : pick.own != null ? $"milikmu, Lv.{Mathf.Max(1, pick.own.WildLevel)}" : $"pinjaman, Lv.{ArenaMatch.Grades[match.grade].level}";
        }
    }

    void Fit(RectTransform card)
    {
        float room = Mathf.Min((safe.rect.width - 40f) / card.sizeDelta.x, (safe.rect.height - 40f) / card.sizeDelta.y);
        card.localScale = Vector3.one * Mathf.Clamp(room > 0f ? room : 1f, .3f, 1.15f);
    }

    // ---- Meanwhile ----

    public void ShowMatch()
    {
        Mouse(false);
        if (choice != null) Destroy(choice.gameObject);
        if (outcome != null) Destroy(outcome.gameObject);
        if (field != null) Destroy(field.gameObject);
        rows.Clear(); shownCount = shownSecond = -1;
        field = Middle("Pertandingan", safe, 800f, 90f, -14f, true);
        Side(0, 0f); Side(1, 460f);
        var time = ConnectStyle.Px("Waktu", field, 350, 0, 100, 44);
        ConnectStyle.Fill(time, new Color(.12f, .14f, .13f, .72f), 22);
        clock = ConnectStyle.Label("Angka", time, "3:00", 22, 0, 0, 100, 44, Pale, true, align: TextAlignmentOptions.Center);
        var stop = ConnectStyle.Button("Menyerah", field, 352, 50, 96, 30, "Menyerah", ConnectStyle.Tone.Plain, fontSize: 14, radius: 15);
        stop.button.onClick.AddListener(() => match.GiveUp());
        big = ConnectStyle.Label("Besar", field, "", 84, 200, 190, 400, 130, Color.white, true, align: TextAlignmentOptions.Center);
        HeadBar.Outline(big);
        Refresh();
    }

    void Side(int team, float x)
    {
        var card = ConnectStyle.Px(team == 0 ? "Tim Kamu" : "Lawan", field, x, 0, 340, 82);
        ConnectStyle.Fill(card, new Color(.985f, .968f, .925f, .93f), 16);
        float y = 7f;
        foreach (ArenaUnit u in match.units)
        {
            if (u.team != team || u.pet != null) continue;
            var row = new Row { unit = u };
            row.name = ConnectStyle.Label("Nama", card, u.name, 17, 14, y, 74, 34, ConnectStyle.Ink, true);
            var track = ConnectStyle.Px("Tenaga", card, 90, y + 12, 132, 10);
            ConnectStyle.Fill(track, new Color(.84f, .81f, .74f), 5);
            row.fill = GameplayHUDStyle.Rect("Isi", track, Vector2.zero, Vector2.one);
            row.face = ConnectStyle.Fill(row.fill, team == 0 ? Ours : Theirs, 5);
            float at = 234f;
            foreach (ArenaUnit a in match.units)
            {
                if (a.owner != u) continue;
                var art = ConnectStyle.Px("Hewan", card, at, y + 2, 30, 30).gameObject.AddComponent<Image>();
                art.sprite = PetIcons.Head(a.kind); art.preserveAspect = true; art.raycastTarget = false;
                row.animals.Add((a, art));
                at += 33f;
            }
            rows.Add(row);
            y += 34f;
        }
    }

    public void Refresh()
    {
        if (field == null) return;
        foreach (Row r in rows)
        {
            float share = r.unit.Share;
            r.fill.anchorMax = new Vector2(share, 1f);
            if (r.fill.gameObject.activeSelf != share > .01f) r.fill.gameObject.SetActive(share > .01f);
            r.name.color = r.unit.Out ? new Color(.6f, .58f, .54f) : ConnectStyle.Ink;
            foreach (var (u, art) in r.animals) art.color = u.Out ? new Color(.35f, .35f, .35f, .28f) : Color.white;
        }
        int second = Mathf.CeilToInt(Mathf.Max(0f, match.Left));
        if (second != shownSecond) { shownSecond = second; clock.text = $"{second / 60}:{second % 60:00}"; clock.color = second <= 20 ? new Color(1f, .7f, .5f) : Pale; }
        float t = Time.time - bigAt;
        if (big != null)
        {
            big.alpha = 1f - Mathf.InverseLerp(.55f, .9f, t);
            big.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, t / .22f));
        }
        float hurt = 1f - Mathf.Clamp01((Time.time - hurtAt) / .3f);
        flash.color = new Color(.85f, .16f, .1f, .16f * hurt);
    }

    /// <summary>Three, two, one.</summary>
    public void Count(float left)
    {
        int n = Mathf.Clamp(Mathf.CeilToInt(left - .4f), 0, 3);
        if (n == shownCount || big == null) return;
        shownCount = n; bigAt = Time.time;
        big.text = n > 0 ? n.ToString() : "Mulai!";
        HuntSounds.Play(HuntSounds.Kind.Collect, match.Middle, .3f, n > 0 ? .8f : 1.3f);
    }

    public void Hurt() => hurtAt = Time.time;

    // ---- After ----

    public void ShowResult()
    {
        Mouse(true);
        flash.color = Color.clear;
        if (big != null) big.text = "";
        const float W = 480f;
        outcome = Card("Hasil", safe, W, 236f);
        int left = 0, all = 0;
        foreach (ArenaUnit u in match.units) if (u.team == 0 && u.pet != null) { all++; if (!u.Out) left++; }
        int spent = Mathf.RoundToInt(180f - Mathf.Max(0f, match.Left));
        string word = match.Result > 0 ? "Tim kamu menang!" : match.Result < 0 ? "Belum berhasil" : "Seri";
        ConnectStyle.Label("Hasil", outcome, word, 31, 20, 26, W - 40, 44, match.Result > 0 ? ConnectStyle.GreenDeep : ConnectStyle.Ink, true, align: TextAlignmentOptions.Center);
        ConnectStyle.Label("Rincian", outcome, $"Waktu {spent / 60}:{spent % 60:00}" + (all > 0 ? $", {left} dari {all} hewan masih berdiri" : ""), 17, 20, 74, W - 40, 28, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        ConnectStyle.Label("Aman", outcome, "Semua hewan pulih kembali", 15, 20, 102, W - 40, 26, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
        ConnectStyle.Button("Selesai", outcome, 30, 156, 200, 50, "Selesai", ConnectStyle.Tone.Plain, fontSize: 19).button.onClick.AddListener(() => match.Finish());
        ConnectStyle.Button("Lagi", outcome, 250, 156, 200, 50, "Tanding Lagi", ConnectStyle.Tone.Primary, fontSize: 19).button.onClick.AddListener(() => match.Begin());
        Fit(outcome);
    }

    void Update()
    {
        if (choice != null && match.phase == ArenaMatch.Phase.Choosing && Input.GetKeyDown(KeyCode.Escape)) match.Cancel();
    }
}
