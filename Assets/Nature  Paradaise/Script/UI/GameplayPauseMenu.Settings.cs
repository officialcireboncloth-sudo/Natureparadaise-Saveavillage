using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Settings. Only things the game really does are listed; every change works at once and is kept when the menu closes.
public sealed partial class GameplayPauseMenu
{
    static readonly (string text, string icon)[] Tabs =
        { ("Permainan", "jeda_permainan"), ("Tampilan", "jeda_tampilan"), ("Suara", "jeda_suara"), ("Kontrol", "jeda_kontrol"), ("Kenyamanan", "jeda_nyaman") };
    static readonly (FullScreenMode mode, string text)[] Modes =
        { (FullScreenMode.ExclusiveFullScreen, "Layar Penuh"), (FullScreenMode.FullScreenWindow, "Tanpa Bingkai"), (FullScreenMode.Windowed, "Jendela") };
    static readonly string[] Rates = { "30 FPS", "60 FPS", "120 FPS", "Tanpa Batas" };
    static readonly string[] Sizes = { "Kecil", "Sedang", "Besar" };

    int settingsTab;
    RectTransform settingsList;
    float settingsY;
    TMP_Text infoTitle, infoText;
    readonly List<Action> resets = new();

    void TurnTabs()
    {
        int turn = Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4) ? -1 : Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5) ? 1 : 0;
        if (turn == 0) return;
        settingsTab = (settingsTab + turn + Tabs.Length) % Tabs.Length;
        ShowPage(SettingsPage);
    }

    void Settings()
    {
        var p = PageSheet("Pengaturan", "jeda_atur");
        resets.Clear();
        // The parts stand in a column on the left, each with its name.
        const float rail = 282, tabHigh = 86, left = rail + 24, wide = 1500 - left, listHigh = 568;
        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i; bool now = i == settingsTab; Color idle = new(.055f, .045f, .045f, .42f);
            var rect = ConnectStyle.Px("Tab " + Tabs[i].text, p, 0, 100 + i * (tabHigh + 10), rail, tabHigh);
            var fill = ConnectStyle.Fill(rect, now ? Color.white : idle, 24); fill.raycastTarget = true;
            Icon(rect, Tabs[i].icon, now ? IconOn : IconOff, 20, 17, 52);
            Label(rect, Tabs[i].text, 24, 88, 0, rail - 96, tabHigh, now ? Brown : Cream, true);
            var tab = rect.gameObject.AddComponent<PauseMenuTab>(); tab.targetGraphic = fill; tab.transition = Selectable.Transition.None; tab.navigation = new Navigation { mode = Navigation.Mode.None };
            tab.Hover = on => { if (!now) fill.color = on ? new Color(.36f, .29f, .24f, .80f) : idle; };
            tab.onClick.AddListener(() => { settingsTab = index; ShowPage(SettingsPage); });
        }
        if (!Phone)
        {
            float y = 100 + Tabs.Length * (tabHigh + 10) + 10;
            KeyCap(p, "Q", 20, y, 40); KeyCap(p, "E", 68, y, 40); Label(p, "Ganti bagian", 20, 122, y, 160, 38, Faint);
        }
        settingsList = ConnectStyle.Scroll("Rows", p, left, 100, wide, listHigh, out var scroll);
        settingsY = 0;
        InfoStrip(p, left, 690, wide, 112, 380);
        if (settingsTab == 0) GameRows(); else if (settingsTab == 1) ScreenRows(); else if (settingsTab == 2) SoundRows(); else if (settingsTab == 3) ControlRows(); else ComfortRows();

        settingsList.sizeDelta = new Vector2(settingsList.sizeDelta.x, Mathf.Max(listHigh, settingsY));
        Dress(scroll, settingsY > listHigh);
        if (resets.Count > 0) MakePill(p, "Reset", 1270, 838, 230, 56, "Atur Ulang", "jeda_ulang", false, () => { foreach (var one in resets) one(); Options.Apply(); ShowPage(SettingsPage); });
        SelectFirst();
    }

    static void Edge(MainMenuRoundedImage image, float width, Color color) { image.borderWidth = width; image.borderColor = color; image.SetVerticesDirty(); }

    void GameRows()
    {
        Choice("Kamera", "Dari atas, dari belakang pemain, atau dari belakang hanya saat berburu. Tombol Z juga menggantinya.",
            new[] { "Dari Atas", "Dari Belakang", "Saat Berburu" }, () => Options.cameraView, v => Options.cameraView = v, 0);
        Switch("Nama Barang", "Menulis nama barang di tas kalau gambarnya belum ada.", () => Options.showItemNames, v => Options.showItemNames = v, true);

    }

    void ScreenRows()
    {
        if (!Phone)
        {
            Choice("Mode Layar", "Jendela memudahkan pindah ke aplikasi lain. Layar penuh paling lancar.", Modes.Select(m => m.text).ToArray(),
                () => Mathf.Max(0, Array.FindIndex(Modes, m => m.mode == Screen.fullScreenMode)), v => Screen.fullScreenMode = Modes[v].mode, -1);
            var sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Append(new Vector2Int(Screen.width, Screen.height)).Distinct().OrderBy(s => s.x).ThenBy(s => s.y).ToList();
            int now = sizes.IndexOf(new Vector2Int(Screen.width, Screen.height));
            Choice("Resolusi", "Makin besar makin tajam, tapi makin berat.", sizes.Select(s => $"{s.x} × {s.y}").ToArray(),
                () => now, v => { now = v; Screen.SetResolution(sizes[v].x, sizes[v].y, Screen.fullScreenMode); }, -1);
        }
        const string rate = MenuSettingRow.Prefix + "display.fps";
        Choice("Batas FPS", "Gerakan lebih halus kalau tinggi. 30 membuat HP lebih dingin dan hemat baterai.", Rates,
            () => Mathf.Clamp(PlayerPrefs.GetInt(rate, 1), 0, Rates.Length - 1), v => { PlayerPrefs.SetInt(rate, v); MenuSettingRow.ApplySaved(); }, 1);
        string[] levels = QualitySettings.names.Length > 0 ? QualitySettings.names : new[] { "Bawaan" };
        if (levels.Length > 1) Choice("Kualitas Gambar", "Turunkan kalau game terasa berat.", levels, () => Options.quality, v => Options.quality = v, -1);
        Choice("Efek Hujan", "Jumlah tetes hujan dan terangnya kilat. Tanaman tetap tersiram hujan.", new[] { "Mati", "Ringan", "Normal" }, () => Options.rainEffects, v => Options.rainEffects = v, 1);
    }

    void SoundRows()
    {
        Slide("Volume Utama", "Keras pelannya semua suara.", () => GameAudio.MasterVolume, v => { Options.master = v; GameAudio.SetMaster(v); }, 1f);
        Slide("Musik", "Lagu latar saja. Suara alam punya pengatur sendiri.", () => GameAudio.MusicVolume, GameAudio.SetMusic, .8f);
        Slide("Suara Alam", "Burung, sungai, laut, angin, dan hujan.", () => GameAudio.AmbientVolume, v => { Options.music = v; GameAudio.SetAmbient(v); }, .8f);
        Slide("Efek Suara", "Alat, hewan, tombol, dan kejadian di sekitarmu.", () => GameAudio.MainVolume, v => { Options.effects = v; GameAudio.SetMain(v); }, .9f);
        Slide("Langkah Kaki", "Keras pelannya langkahmu sendiri.", () => GameAudio.StepVolume, GameAudio.SetSteps, 1f);
        Switch("Diam Saat Pindah Jendela", "Game tidak bersuara selama kamu membuka aplikasi lain.", () => GameAudio.QuietAway, v => GameAudio.QuietAway = v, true);
    }

    void ControlRows()
    {
        Slide("Kecepatan Kamera", "Cepat lambatnya kamera saat menoleh dan mendekat.", () => Options.cameraSensitivity, v => Options.cameraSensitivity = v, .55f);
        if (Phone) return;
        Label(settingsList, "Tombol", 24, 24, settingsY + 14, 400, 40, Cream, true); settingsY += 62;
        var keys = new[] { ("Jalan", "W A S D"), ("Pilih alat", "1 – 8"), ("Pakai alat", "F"), ("Ganti kamera", "Z"), ("Menoleh", "Klik kanan"), ("Tas", "Tab"), ("Misi", "J"), ("Peta", "M"), ("Panggil hewan", "V"), ("Menu", MenuKeyLabel() == "ESC" ? "Esc" : MenuKeyLabel()) };
        for (int i = 0; i < keys.Length; i++)
        {
            float x = 24 + i % 2 * 580, y = settingsY + i / 2 * 56;
            Label(settingsList, keys[i].Item1, 22, x, y, 220, 42, Cream);
            float w = Mathf.Max(56, keys[i].Item2.Length * 13 + 28);
            KeyCap(settingsList, keys[i].Item2, x + 480 - w, y, w, 42);
        }
        settingsY += (keys.Length + 1) / 2 * 56;
    }

    void ComfortRows()
    {
        Choice("Ukuran Tampilan", "Besar kecilnya tombol, tas, dan tulisan di layar.", Sizes, () => Options.uiSize, v => Options.uiSize = v, 1, true);
        Choice("Ukuran Tulisan Menu", "Besar kecilnya tulisan di menu ini.", Sizes, () => Options.textSize, v => Options.textSize = v, 1, true);
        Switch("Kurangi Gerakan Kamera", "Kamera lebih tenang: tidak bergoyang saat ada benturan.", () => Options.reduceCameraMotion, v => Options.reduceCameraMotion = v, false);
    }

    // ---------- One line each ----------

    const float LineWidth = 1170, LineHeight = 74, Middle = LineWidth - 226;
    static readonly Color Part = new(.84f, .80f, .77f, .85f), PartOff = new(1f, 1f, 1f, .16f), PartLit = new(.55f, .47f, .40f, 1f), PartLitOff = new(.25f, .15f, .07f, .18f);

    PauseMenuRow Line(string name, string about, Action click)
    {
        var row = Row(settingsList, name, 0, settingsY, LineWidth, LineHeight, on => { if (on) { infoTitle.text = name; infoText.text = about; } }, click, 13);
        row.Tint(Label(row.transform, name, 24, 34, 0, 460, LineHeight, Cream, true), Cream, Brown);
        settingsY += LineHeight + 6;
        return row;
    }

    void Arrow(PauseMenuRow row, int side, float x, Action<int> turn)
    {
        var rect = ConnectStyle.Px(side < 0 ? "Less" : "More", row.transform, x, 11, 48, 48);
        var hit = rect.gameObject.AddComponent<Image>(); hit.color = Clear;
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = hit; button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => turn(side));
        row.Tint(Icon(rect, side < 0 ? "ic_kembali" : "ic_lanjut", Part, 11, 11, 26), Part, PartLit);
    }

    /// <summary>Two values lie side by side as pills; more are turned through with arrows. <paramref name="standard"/> is what
    /// "Atur Ulang" returns to; -1 leaves it alone.</summary>
    void Choice(string name, string about, string[] values, Func<int> get, Action<int> set, int standard, bool redraw = false)
    {
        if (standard >= 0) resets.Add(() => set(standard));
        if (values.Length == 2) { Pair(name, about, values, get, v => { set(v); Options.Apply(); }); return; }
        TMP_Text value = null; var dots = new List<Graphic>(); PauseMenuRow row = null;
        void Paint()
        {
            int now = get(); value.text = now >= 0 && now < values.Length ? values[now] : "-";
            for (int i = 0; i < dots.Count; i++) row.Tint(dots[i], i == now ? Cream : PartOff, i == now ? PartLit : PartLitOff);
        }
        void Turn(int side)
        {
            if (values.Length == 0) return;
            set((Mathf.Max(0, get()) + side + values.Length) % values.Length); Options.Apply();
            if (!redraw) { Paint(); return; }
            // The size of the sheet itself changed.
            EnsureCanvas(); ShowPage(SettingsPage);
            foreach (var other in sheet.GetComponentsInChildren<PauseMenuRow>()) if (other.name == name) other.Select();
        }
        row = Line(name, about, () => Turn(1)); row.Side = Turn;
        Arrow(row, -1, Middle - 206, Turn); Arrow(row, 1, Middle + 158, Turn);
        bool few = values.Length <= 8;
        value = Label(row.transform, "", 23, Middle - 150, few ? 8 : 0, 300, few ? 40 : LineHeight, Cream, true, TextAlignmentOptions.Center);
        row.Tint(value, Cream, Brown);
        for (int i = 0; few && i < values.Length; i++) dots.Add(ConnectStyle.Fill(ConnectStyle.Px("Dot", row.transform, Middle - values.Length * 11 + 2 + i * 22, 52, 18, 5), PartOff, 2.5f));
        Paint();
    }

    void Switch(string name, string about, Func<bool> get, Action<bool> set, bool standard)
    {
        resets.Add(() => set(standard));
        Pair(name, about, new[] { "Tidak", "Ya" }, () => get() ? 1 : 0, v => { set(v == 1); Options.Apply(); });
    }

    void Pair(string name, string about, string[] values, Func<int> get, Action<int> set)
    {
        var fills = new MainMenuRoundedImage[2]; var words = new TMP_Text[2]; PauseMenuRow row = null;
        void Paint()
        {
            for (int i = 0; i < 2; i++)
            {
                bool now = get() == i;
                row.Tint(fills[i], now ? new Color(0f, 0f, 0f, .38f) : new Color(0f, 0f, 0f, .20f), now ? Color.white : new Color(.25f, .15f, .07f, .10f));
                row.Tint(words[i], now ? Cream : new Color(1f, .93f, .87f, .34f), now ? Brown : new Color(.25f, .15f, .07f, .45f));
                Edge(fills[i], now ? 2.5f : 1.5f, now ? new Color(1f, .96f, .92f, .88f) : new Color(1f, 1f, 1f, .07f));
            }
        }
        void Pick(int v) { set(v); Paint(); }
        row = Line(name, about, () => Pick(1 - get())); row.Side = side => Pick(side > 0 ? 1 : 0);
        for (int i = 0; i < 2; i++)
        {
            int index = i; var rect = ConnectStyle.Px(values[i], row.transform, Middle - 196 + i * 198, 13, 192, 44);
            fills[i] = ConnectStyle.Fill(rect, Clear, 22); fills[i].raycastTarget = true;
            words[i] = Label(rect, values[i], 22, 8, 0, 176, 44, Cream, true, TextAlignmentOptions.Center);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = fills[i]; button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; button.onClick.AddListener(() => Pick(index));
        }
        Paint();
    }

    /// <summary>Ten capsules. They can be dragged, and the arrows go by five percent.</summary>
    void Slide(string name, string about, Func<float> get, Action<float> set, float standard)
    {
        const int count = 10; const float step = 23;
        resets.Add(() => set(standard));
        Slider slider = null; var parts = new MainMenuRoundedImage[count];
        void Turn(int side) => slider.value = Mathf.Round((slider.value + side * .05f) * 20f) / 20f;
        var row = Line(name, about, null); row.Side = Turn;
        Arrow(row, -1, Middle - 206, Turn); Arrow(row, 1, Middle + 158, Turn);
        float left = Middle - 148;
        for (int i = 0; i < count; i++) parts[i] = ConnectStyle.Fill(ConnectStyle.Px("Part", row.transform, left + i * step, 20, 16, 30), Part, 8);
        var value = Label(row.transform, "", 22, Middle + 86, 0, 76, LineHeight, Cream, true, TextAlignmentOptions.Center); row.Tint(value, Cream, Brown);
        var area = ConnectStyle.Px("Slider", row.transform, left - 4, 6, count * step + 2, 58);
        var hit = area.gameObject.AddComponent<Image>(); hit.color = Clear;
        var handle = GameplayHUDStyle.Rect("Handle", area, new Vector2(0, 0), new Vector2(0, 1)); handle.sizeDelta = new Vector2(2, 0);
        slider = area.gameObject.AddComponent<Slider>();
        slider.handleRect = handle; slider.transition = Selectable.Transition.None; slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.minValue = 0; slider.maxValue = 1; slider.SetValueWithoutNotify(get());
        void Write()
        {
            float v = Mathf.Round(slider.value * 20f) / 20f; value.text = $"{Mathf.RoundToInt(v * 100f)}%";
            for (int i = 0; i < count; i++)
            {
                bool full = v * count > i + .01f; var rect = parts[i].rectTransform;
                rect.sizeDelta = new Vector2(full ? 16 : 12, full ? 30 : 12); rect.anchoredPosition = new Vector2(left + i * step + (full ? 0 : 2), full ? -20 : -29);
                row.Tint(parts[i], full ? Part : PartOff, full ? PartLit : PartLitOff);
            }
        }
        slider.onValueChanged.AddListener(v => { set(Mathf.Round(v * 20f) / 20f); Write(); });
        Write();
    }
}
