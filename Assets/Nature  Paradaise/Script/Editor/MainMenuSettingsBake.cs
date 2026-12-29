using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Second step of the Nature Paradise main menu (after <see cref="MainMenuNatureBake"/>):
/// - main list becomes Lanjutkan, Game Baru, Muat Game, Pengaturan, Keluar (Buku Ikan and Kredit leave the menu);
/// - the Settings panel is rebuilt as the five-tab screen of the design (title, tabs, rows with switches, "value >"
///   choices, sliders and key caps, Kembali / Atur Ulang / Terapkan) over a blue shade on the left.
/// Run from the menu or with "request-bakesettings" in Temp/WaterPreview. Safe to run again.
/// </summary>
[InitializeOnLoad]
internal static class MainMenuSettingsBake
{
    const string PrefabPath = "Assets/Nature  Paradaise/Prefabs/UI/MainMenu.prefab";
    const string Art = "Assets/Nature  Paradaise/Resources/UI/MainMenu/";
    const string Fonts = "Assets/Nature  Paradaise/Resources/UI/Fonts/";
    const float RowWidth = 530f, RowHeight = 48f, ItemWidth = 400f, ItemHeight = 62f;

    static readonly Color Ink = new(.17f, .21f, .16f, 1f);
    static readonly Color Light = new(1f, .99f, .95f, 1f);
    static readonly Color Sage = new(.80f, .87f, .64f, 1f);
    static readonly Color SageText = new(.83f, .91f, .66f, 1f);
    static readonly Color Line = new(.80f, .90f, 1f, .28f);
    static readonly Color ChoiceFill = new(.03f, .17f, .36f, .38f);
    static readonly Color ChoiceRing = new(.86f, .93f, 1f, .62f);
    static readonly Color Track = new(.36f, .46f, .60f, .85f);

    static TMP_FontAsset font;
    static Material shadow;
    static TMP_FontAsset titleFont;
    static Material titleShadow;
    static Sprite round, ring;

    static string Request => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview", "request-bakesettings"));

    static MainMenuSettingsBake() => EditorApplication.update += () =>
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
        File.Delete(Request);
        Bake();
    };

    [MenuItem("Nature Paradise/UI/Main Menu/Bake Settings", false, 103)]
    static void Bake()
    {
        // Design fonts (both SIL Open Font License): Noto Sans for text, Fraunces Soft Bold for the big title.
        font = EnsureFont("NotoSans-Variable.ttf", "NotoSans SDF", .12f, .38f, out shadow);
        titleFont = EnsureFont("Fraunces-SoftBold.ttf", "Fraunces SDF", 0f, .45f, out titleShadow);
        round = EnsureSliced("Round", () => Circle(64, 0f));
        ring = EnsureSliced("RoundRing", () => Circle(64, 3f));
        Texture2D shade = EnsureTexture("SettingsShade", ShadeGradient);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var controller = root.GetComponent<MainMenuController>();
            var data = new SerializedObject(controller);
            T Ref<T>(string field) where T : Object => data.FindProperty(field).objectReferenceValue as T;
            void SetRef(string field, Object value) => data.FindProperty(field).objectReferenceValue = value;

            BakeMainList(Ref<GameObject>("mainPanel"), Ref<Button>("startButton"), Ref<Button>("loadButton"), Ref<Button>("settingsButton"),
                Ref<Button>("exitButton"), Ref<Button>("fishCollectionButton"), Ref<Button>("creditsButton"), out Button loadGame);
            SetRef("loadGameButton", loadGame);
            SetRef("fishCollectionButton", null);
            SetRef("creditsButton", null);
            UseSans(root, Ref<GameObject>("mainPanel"));
            data.FindProperty("layoutVersion").intValue = 4;

            var panel = Ref<GameObject>("settingsPanel");
            var built = BuildSettings(panel, shade);
            SetRef("masterSlider", built.master); SetRef("masterValue", built.masterValue);
            SetRef("ambientSlider", built.music); SetRef("ambientValue", built.musicValue);
            SetRef("mainSlider", built.effects); SetRef("mainValue", built.effectsValue);
            SetRef("settingsBackButton", built.back);
            data.ApplyModifiedPropertiesWithoutUndo();

            if (root.TryGetComponent(out MainMenuNatureLook look))
            {
                var lookData = new SerializedObject(look);
                lookData.FindProperty("settingsPanel").objectReferenceValue = panel;
                lookData.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[MAIN MENU] Settings screen and new main list baked into " + PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ---------- Main list ----------

    static void BakeMainList(GameObject mainPanel, Button start, Button continueButton, Button settings, Button exit,
        Button fishBook, Button credits, out Button loadGame)
    {
        if (fishBook != null) Object.DestroyImmediate(fishBook.gameObject);
        if (credits != null) Object.DestroyImmediate(credits.gameObject);
        Transform existing = mainPanel.transform.Find("Load Game Button");
        if (existing != null) loadGame = existing.GetComponent<Button>();
        else
        {
            loadGame = Object.Instantiate(start, mainPanel.transform);
            loadGame.name = "Load Game Button";
        }
        TMP_Text label = loadGame.transform.Find("Label")?.GetComponent<TMP_Text>();
        if (label != null) { label.text = "Muat Game"; label.fontSharedMaterial = shadow; label.color = Light; }
        if (loadGame.transform.Find("Pill") is Transform pill && pill.TryGetComponent(out Graphic pillGraphic)) pillGraphic.color = new Color(.85f, .91f, .77f, 0f);
        if (loadGame.transform.Find("Arrow") is Transform arrow && arrow.TryGetComponent(out TMP_Text arrowText)) arrowText.alpha = 0f;

        Button[] order = { continueButton, start, loadGame, settings, exit };
        for (int i = 0; i < order.Length; i++)
            if (order[i] != null) order[i].transform.SetSiblingIndex(i);
        var rect = (RectTransform)mainPanel.transform;
        rect.sizeDelta = new Vector2(ItemWidth, order.Length * (ItemHeight + 6f));
    }

    // ---------- Settings screen ----------

    struct Built
    {
        public Slider master, music, effects;
        public TMP_Text masterValue, musicValue, effectsValue;
        public Button back;
    }

    static Built BuildSettings(GameObject panel, Texture2D shadeTexture)
    {
        var built = new Built();
        // Clear the old panel (its layout group too: everything here is placed by hand).
        for (int i = panel.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);
        foreach (Component c in panel.GetComponents<Component>())
            if (c is LayoutGroup || c is ContentSizeFitter || c is MainMenuSettings) Object.DestroyImmediate(c);
        if (panel.TryGetComponent(out Image panelImage)) { panelImage.color = Color.clear; panelImage.raycastTarget = false; }
        var rect = (RectTransform)panel.transform;
        Corner(rect, new Vector2(0f, 1f), new Vector2(64f, -92f), new Vector2(720f, 800f));

        // Blue shade over the sea on the left, fading out towards the picture.
        RawImage shade = Layer<RawImage>("Shade", panel.transform);
        shade.texture = shadeTexture;
        Corner(shade.rectTransform, new Vector2(0f, 1f), new Vector2(-264f, 300f), new Vector2(1000f, 1500f));

        TMP_Text title = Text("Title", panel.transform, "Pengaturan", 88f, shadow, Light);
        title.font = titleFont;
        title.fontSharedMaterial = titleShadow;
        Corner(title.rectTransform, new Vector2(0f, 1f), new Vector2(6f, -16f), new Vector2(700f, 130f));
        title.overflowMode = TextOverflowModes.Overflow;
        title.alignment = TextAlignmentOptions.MidlineLeft;

        // Tabs.
        string[] names = { "Permainan", "Tampilan", "Audio", "Kontrol", "Aksesibilitas" };
        var tabs = new Button[names.Length];
        float x = 0f;
        for (int i = 0; i < names.Length; i++)
        {
            Button tab = Clickable("Tab " + names[i], panel.transform);
            Image pill = Rounded("Pill", tab.transform, round, 23f, i == 0 ? Sage : new Color(Sage.r, Sage.g, Sage.b, 0f));
            Stretch(pill.rectTransform);
            tab.targetGraphic = pill;
            TMP_Text label = Text("Label", tab.transform, names[i], 26f, i == 0 ? font.material : shadow, i == 0 ? Ink : Light);
            label.alignment = TextAlignmentOptions.Center;
            Stretch(label.rectTransform);
            label.overflowMode = TextOverflowModes.Overflow;
            float width = Measure(names[i], 26f) + 36f;
            Corner((RectTransform)tab.transform, new Vector2(0f, 1f), new Vector2(x, -160f), new Vector2(width, 46f));
            x += width + 4f;
            tabs[i] = tab;
        }
        Rule("Divider", panel.transform, new Vector2(0f, -218f), Mathf.Max(RowWidth + 30f, x - 4f), Line);

        // Pages.
        var pages = new GameObject[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            RectTransform page = Layer<RectTransform>("Page " + names[i], panel.transform);
            Corner(page, new Vector2(0f, 1f), new Vector2(0f, -232f), new Vector2(RowWidth, 470f));
            page.gameObject.SetActive(i == 0);
            pages[i] = page.gameObject;
        }

        // Permainan.
        float y = 0f;
        Transform p = pages[0].transform;
        Section(p, ref y, "Umum");
        Choice(p, ref y, "Bahasa", "game.language", new[] { "Indonesia" }, 0, 170f);
        Toggle(p, ref y, "Tampilkan Minimap", "game.minimap", true);
        Toggle(p, ref y, "Tampilkan Jarak Penanda", "game.waypointDistance", true);
        Toggle(p, ref y, "Tampilkan Tips Tutorial", "game.tutorialTips", true);
        Section(p, ref y, "Bertani");
        Toggle(p, ref y, "Tampilkan Grid Petak", "farm.tileGrid", true);
        Toggle(p, ref y, "Tampilkan Penanda Panen", "farm.harvestMarkers", true);
        Toggle(p, ref y, "Tahan untuk Ulang Alat", "farm.holdRepeat", false);

        // Tampilan.
        y = 0f; p = pages[1].transform;
        Choice(p, ref y, "Mode Layar", "display.mode", new[] { "Layar Penuh" }, 0, 180f);
        Choice(p, ref y, "Resolusi", "display.resolution", new[] { "1920 \u00d7 1080" }, 0, 196f);
        Choice(p, ref y, "Kualitas Grafis", "display.quality", new[] { "High" }, 0, 180f);
        Choice(p, ref y, "Batas FPS", "display.fps", new[] { "60 FPS" }, 1, 180f);
        Toggle(p, ref y, "VSync", "display.vsync", true);
        SliderRow(p, ref y, "Kecerahan", "display.brightness", .5f, out _, out _);

        // Audio: the first three drive the game's own volumes through MainMenuController.
        y = 0f; p = pages[2].transform;
        SliderRow(p, ref y, "Volume Utama", "audio.master", .8f, out built.master, out built.masterValue);
        SliderRow(p, ref y, "Musik", "audio.music", .6f, out built.music, out built.musicValue);
        SliderRow(p, ref y, "Efek Suara", "audio.effects", .8f, out built.effects, out built.effectsValue);
        SliderRow(p, ref y, "Suasana", "sound.ambience", .7f, out _, out _);
        Toggle(p, ref y, "Senyap saat Tidak Fokus", "sound.muteUnfocused", true);

        // Kontrol.
        y = 0f; p = pages[3].transform;
        Choice(p, ref y, "Perangkat Input", "controls.device", new[] { "Keyboard & Mouse", "Layar Sentuh", "Gamepad" }, Application.isMobilePlatform ? 1 : 0, 236f);
        SliderRow(p, ref y, "Sensitivitas Kamera", "controls.cameraSensitivity", .5f, out _, out _);
        Toggle(p, ref y, "Balik Sumbu Y", "controls.invertY", false);
        Section(p, ref y, "Tombol");
        KeyRow(p, ref y, "Pakai Alat", "F");
        KeyRow(p, ref y, "Buka Tas", "Tab");
        KeyRow(p, ref y, "Buka Peta", "M");
        KeyRow(p, ref y, "Panggil Hewan", "V");

        // Aksesibilitas.
        y = 0f; p = pages[4].transform;
        Choice(p, ref y, "Skala UI", "access.uiScale", new[] { "80%", "90%", "100%", "110%", "125%" }, 2, 170f);
        Choice(p, ref y, "Ukuran Teks", "access.textSize", new[] { "Kecil", "Sedang", "Besar" }, 1, 170f);
        Choice(p, ref y, "Guncangan Layar", "access.screenShake", new[] { "Mati", "Sedikit", "Penuh" }, 0, 170f);
        Toggle(p, ref y, "Kurangi Kilatan", "access.reduceFlashes", true);
        Choice(p, ref y, "Penanda Berwarna", "access.colorMarkers", new[] { "Ikon + Warna", "Ikon Saja", "Warna Saja" }, 0, 196f);
        Choice(p, ref y, "Input Panggil Hewan", "access.callInput", new[] { "Tahan", "Tekan" }, 0, 170f);

        // Bottom bar.
        Button back = Clickable("Back", panel.transform);
        Corner((RectTransform)back.transform, new Vector2(0f, 1f), new Vector2(0f, -724f), new Vector2(196f, 46f));
        Image escCap = Rounded("Esc", back.transform, round, 8f, Light);
        Corner(escCap.rectTransform, new Vector2(0f, .5f), new Vector2(2f, 0f), new Vector2(58f, 36f));
        Image escEdge = Rounded("Edge", escCap.transform, ring, 8f, new Color(Ink.r, Ink.g, Ink.b, .7f));
        Stretch(escEdge.rectTransform);
        TMP_Text escText = Text("Key", escCap.transform, "Esc", 21f, font.material, Ink);
        escText.alignment = TextAlignmentOptions.Center;
        Stretch(escText.rectTransform);
        TMP_Text backLabel = Text("Label", back.transform, "Kembali", 26f, shadow, Light);
        backLabel.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(backLabel.rectTransform);
        backLabel.rectTransform.offsetMin = new Vector2(74f, 0f);
        back.targetGraphic = backLabel;
        built.back = back;

        Button defaults = Clickable("Restore Defaults", panel.transform);
        Corner((RectTransform)defaults.transform, new Vector2(0f, 1f), new Vector2(210f, -724f), new Vector2(170f, 46f));
        TMP_Text defaultsLabel = Text("Label", defaults.transform, "Atur Ulang", 26f, shadow, Light);
        defaultsLabel.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(defaultsLabel.rectTransform);
        defaults.targetGraphic = defaultsLabel;

        Button apply = Clickable("Apply", panel.transform);
        Corner((RectTransform)apply.transform, new Vector2(0f, 1f), new Vector2(RowWidth - 150f, -724f), new Vector2(150f, 50f));
        Image applyPill = Rounded("Pill", apply.transform, round, 25f, Sage);
        Stretch(applyPill.rectTransform);
        apply.targetGraphic = applyPill;
        TMP_Text applyLabel = Text("Label", apply.transform, "Terapkan", 27f, font.material, Ink);
        applyLabel.alignment = TextAlignmentOptions.Center;
        Stretch(applyLabel.rectTransform);

        var settings = panel.AddComponent<MainMenuSettings>();
        var s = new SerializedObject(settings);
        SetArray(s.FindProperty("tabs"), tabs);
        SetArray(s.FindProperty("pages"), pages);
        s.FindProperty("applyButton").objectReferenceValue = apply;
        s.FindProperty("applyLabel").objectReferenceValue = applyLabel;
        s.FindProperty("defaultsButton").objectReferenceValue = defaults;
        s.FindProperty("escapeKey").objectReferenceValue = escCap.gameObject;
        s.FindProperty("shadowMaterial").objectReferenceValue = shadow;
        s.FindProperty("plainMaterial").objectReferenceValue = font.material;
        s.ApplyModifiedPropertiesWithoutUndo();

        // Keyboard / gamepad: tabs left-right, everything else top to bottom.
        for (int i = 0; i < tabs.Length; i++)
            tabs[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = i > 0 ? tabs[i - 1] : null,
                selectOnRight = i < tabs.Length - 1 ? tabs[i + 1] : null,
                selectOnDown = back,
            };
        return built;
    }

    // ---------- Rows ----------

    static RectTransform Row(Transform page, ref float y, string label, bool separator = true)
    {
        RectTransform row = Layer<RectTransform>("Row " + label, page);
        Corner(row, new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(RowWidth, RowHeight));
        TMP_Text text = Text("Label", row, label, 25f, shadow, Light);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        Corner(text.rectTransform, new Vector2(0f, .5f), new Vector2(4f, 0f), new Vector2(330f, RowHeight));
        if (separator) Rule("Line", row, new Vector2(0f, -RowHeight + 1f), RowWidth, Line);
        y += RowHeight;
        return row;
    }

    static void Section(Transform page, ref float y, string title)
    {
        if (y > 0f) y += 8f;
        RectTransform row = Layer<RectTransform>("Section " + title, page);
        Corner(row, new Vector2(0f, 1f), new Vector2(0f, -y), new Vector2(RowWidth, 40f));
        TMP_Text text = Text("Label", row, title, 25f, shadow, SageText);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.overflowMode = TextOverflowModes.Overflow;
        float width = Measure(title, 25f) + 16f;
        Corner(text.rectTransform, new Vector2(0f, .5f), new Vector2(2f, 0f), new Vector2(width + 4f, 40f));
        RectTransform line = Rule("Line", row, new Vector2(width + 20f, -20f), RowWidth - width - 20f, new Color(SageText.r, SageText.g, SageText.b, .5f));
        line.anchorMin = line.anchorMax = line.pivot = new Vector2(0f, 1f);
        y += 40f;
    }

    static void Toggle(Transform page, ref float y, string label, string key, bool on)
    {
        RectTransform row = Row(page, ref y, label);
        Button button = Clickable("Switch", row);
        Corner((RectTransform)button.transform, new Vector2(1f, .5f), new Vector2(-4f, 0f), new Vector2(66f, 32f));
        Image track = Rounded("Track", button.transform, round, 16f, on ? Sage : Track);
        Stretch(track.rectTransform);
        button.targetGraphic = track;
        Image knob = Rounded("Knob", button.transform, round, 13f, Light);
        knob.rectTransform.anchorMin = knob.rectTransform.anchorMax = knob.rectTransform.pivot = new Vector2(.5f, .5f);
        knob.rectTransform.sizeDelta = new Vector2(26f, 26f);
        knob.rectTransform.anchoredPosition = new Vector2(on ? 14f : -14f, 0f);
        Configure(row, key, MenuSettingRow.Kind.Toggle, null, on ? 1f : 0f, button, knob.rectTransform, track, null, null);
    }

    static void Choice(Transform page, ref float y, string label, string key, string[] options, int fallback, float width)
    {
        RectTransform row = Row(page, ref y, label);
        Button button = Clickable("Choice", row);
        Corner((RectTransform)button.transform, new Vector2(1f, .5f), new Vector2(-2f, 0f), new Vector2(width, 38f));
        Image fill = Rounded("Fill", button.transform, round, 19f, ChoiceFill);
        Stretch(fill.rectTransform);
        Image outline = Rounded("Ring", button.transform, ring, 19f, ChoiceRing);
        Stretch(outline.rectTransform);
        button.targetGraphic = fill;
        TMP_Text value = Text("Value", button.transform, options[Mathf.Clamp(fallback, 0, options.Length - 1)], 22f, font.material, Light);
        value.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(value.rectTransform);
        value.rectTransform.offsetMin = new Vector2(18f, 0f);
        value.rectTransform.offsetMax = new Vector2(-34f, 0f);
        TMP_Text chevron = Text("Chevron", button.transform, ">", 24f, font.material, Light);
        chevron.fontStyle = FontStyles.Bold;
        chevron.alignment = TextAlignmentOptions.Center;
        Corner(chevron.rectTransform, new Vector2(1f, .5f), new Vector2(-10f, 3f), new Vector2(20f, 38f));
        Configure(row, key, MenuSettingRow.Kind.Choice, options, fallback, button, null, null, value, null);
    }

    static void SliderRow(Transform page, ref float y, string label, string key, float fallback, out Slider slider, out TMP_Text value)
    {
        RectTransform row = Row(page, ref y, label);
        var holder = Layer<RectTransform>("Slider", row);
        Corner(holder, new Vector2(1f, .5f), new Vector2(-70f, 0f), new Vector2(184f, 30f));
        slider = holder.gameObject.AddComponent<Slider>();
        Image back = Rounded("Track", holder, round, 4f, Track);
        back.rectTransform.anchorMin = new Vector2(0f, .5f); back.rectTransform.anchorMax = new Vector2(1f, .5f);
        back.rectTransform.sizeDelta = new Vector2(0f, 8f); back.rectTransform.anchoredPosition = Vector2.zero;
        RectTransform fillArea = Layer<RectTransform>("Fill Area", holder);
        fillArea.anchorMin = new Vector2(0f, .5f); fillArea.anchorMax = new Vector2(1f, .5f);
        fillArea.sizeDelta = new Vector2(0f, 8f); fillArea.anchoredPosition = Vector2.zero;
        Image fill = Rounded("Fill", fillArea, round, 4f, Sage);
        fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = new Vector2(.5f, 1f);
        fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
        RectTransform handleArea = Layer<RectTransform>("Handle Slide Area", holder);
        handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
        handleArea.offsetMin = new Vector2(12f, 0f); handleArea.offsetMax = new Vector2(-12f, 0f);
        Image handle = Rounded("Handle", handleArea, round, 13f, Light);
        handle.raycastTarget = true;
        // The slider stretches its handle over the full height (30): shrink it back to a 26 px knob.
        handle.rectTransform.anchorMin = new Vector2(.5f, 0f); handle.rectTransform.anchorMax = new Vector2(.5f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(26f, -4f);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.minValue = 0f; slider.maxValue = 1f;
        slider.SetValueWithoutNotify(fallback);
        back.raycastTarget = true;
        value = Text("Value", row, $"{Mathf.RoundToInt(fallback * 100f)}%", 23f, shadow, Light);
        value.alignment = TextAlignmentOptions.MidlineRight;
        Corner(value.rectTransform, new Vector2(1f, .5f), new Vector2(-2f, 0f), new Vector2(64f, RowHeight));
        Configure(row, key, MenuSettingRow.Kind.Slider, null, fallback, null, null, null, value, slider);
    }

    static void KeyRow(Transform page, ref float y, string label, string key)
    {
        RectTransform row = Row(page, ref y, label);
        float width = Mathf.Max(44f, key.Length * 14f + 24f);
        Image cap = Rounded("Key", row, round, 7f, Light);
        Corner(cap.rectTransform, new Vector2(1f, .5f), new Vector2(-14f, 0f), new Vector2(width, 32f));
        TMP_Text text = Text("Text", cap.transform, key, 20f, font.material, Ink);
        text.alignment = TextAlignmentOptions.Center;
        Stretch(text.rectTransform);
        Configure(row, "key." + key, MenuSettingRow.Kind.Key, null, 0f, null, null, null, null, null);
    }

    static void Configure(RectTransform row, string key, MenuSettingRow.Kind kind, string[] options, float fallback, Button button,
        RectTransform knob, Graphic track, TMP_Text value, Slider slider)
    {
        var setting = row.gameObject.AddComponent<MenuSettingRow>();
        setting.Configure(key, kind, options, fallback, button, knob, track, value, slider);
    }

    // ---------- Fonts ----------

    // A dynamic SDF font made from a TTF in Resources/UI/Fonts, its plain material slightly heavier (dilate) and a
    // copy with a soft dark underlay for light text over the picture.
    static TMP_FontAsset EnsureFont(string ttf, string name, float dilate, float shadowAlpha, out Material withShadow)
    {
        string path = Fonts + name + ".asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (asset == null)
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(Fonts + ttf);
            asset = TMP_FontAsset.CreateFontAsset(source, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = name;
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasTextures[0].name = name + " Atlas";
            AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
            asset.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00b7\u00d7\u203a\u2192");
            EditorUtility.SetDirty(asset);
        }
        asset.material.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
        EditorUtility.SetDirty(asset.material);
        string shadowPath = Fonts + name + " Shadow.mat";
        withShadow = AssetDatabase.LoadAssetAtPath<Material>(shadowPath);
        if (withShadow == null)
        {
            withShadow = new Material(asset.material) { name = name + " Shadow" };
            AssetDatabase.CreateAsset(withShadow, shadowPath);
        }
        withShadow.CopyPropertiesFromMaterial(asset.material);
        withShadow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        withShadow.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(.02f, .10f, .22f, shadowAlpha));
        withShadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, .2f);
        withShadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.5f);
        withShadow.SetFloat(ShaderUtilities.ID_UnderlayDilate, .1f);
        withShadow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .6f);
        EditorUtility.SetDirty(withShadow);
        AssetDatabase.SaveAssets();
        return asset;
    }

    // Main list, save card and studio line in the same sans as the design (the menu swaps the two materials on hover).
    static void UseSans(GameObject root, GameObject mainPanel)
    {
        foreach (Transform item in mainPanel.transform)
            foreach (TMP_Text text in item.GetComponentsInChildren<TMP_Text>(true))
            {
                bool lit = text.fontSharedMaterial != null && text.fontSharedMaterial.name.Contains("Shadow");
                text.font = font;
                text.fontSharedMaterial = lit ? shadow : font.material;
                if (text.name == "Label") text.fontSize = 32f;
            }
        Transform card = FindDeep(root.transform, "Save Card");
        if (card != null)
            foreach (TMP_Text text in card.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = font;
                text.fontSharedMaterial = font.material;
                text.fontStyle = text.name == "Name" ? FontStyles.Bold : FontStyles.Normal;
            }
        Transform studio = FindDeep(root.transform, "Studio");
        if (studio != null && studio.TryGetComponent(out TMP_Text line)) { line.font = font; line.fontSharedMaterial = shadow; line.fontSize = 24f; }
        if (root.TryGetComponent(out MainMenuNatureLook look))
        {
            var data = new SerializedObject(look);
            data.FindProperty("shadowMaterial").objectReferenceValue = shadow;
            data.FindProperty("plainMaterial").objectReferenceValue = font.material;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            if (child.name == name) return child;
        return null;
    }

    // ---------- Pieces ----------

    // Width of a line of Bree Serif text (TMP cannot measure reliably while baking a prefab that is not on screen).
    static float Measure(string value, float size)
    {
        float width = 0f;
        foreach (char c in value)
            width += c == ' ' ? .26f : char.IsUpper(c) ? .66f : "ijlt".IndexOf(c) >= 0 ? .3f : "mw".IndexOf(c) >= 0 ? .86f : .56f;
        return width * size;
    }


    static Button Clickable(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        return button;
    }

    static Image Rounded(string name, Transform parent, Sprite sprite, float radius, Color color)
    {
        Image image = Layer<Image>(name, parent);
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 32f / Mathf.Max(1f, radius);
        image.color = color;
        image.raycastTarget = true;
        return image;
    }

    static RectTransform Rule(string name, Transform parent, Vector2 position, float width, Color color)
    {
        Image line = Layer<Image>(name, parent);
        line.color = color;
        Corner(line.rectTransform, new Vector2(0f, 1f), position, new Vector2(width, 1.5f));
        return line.rectTransform;
    }

    static TMP_Text Text(string name, Transform parent, string value, float size, Material material, Color color)
    {
        var text = Layer<TextMeshProUGUI>(name, parent);
        text.font = font;
        text.fontSharedMaterial = material;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    static T Layer<T>(string name, Transform parent) where T : Component
    {
        var layer = new GameObject(name, typeof(RectTransform));
        layer.transform.SetParent(parent, false);
        T component = typeof(T) == typeof(RectTransform) ? layer.GetComponent<T>() : layer.AddComponent<T>();
        if (component is Graphic graphic) graphic.raycastTarget = false;
        return component;
    }

    static void SetArray(SerializedProperty array, IList<Button> values)
    {
        array.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    static void SetArray(SerializedProperty array, IList<GameObject> values)
    {
        array.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void Corner(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = corner;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }

    // ---------- Textures ----------

    static Sprite EnsureSliced(string name, System.Func<Texture2D> create)
    {
        string path = Art + name + ".png";
        if (!File.Exists(path))
        {
            Texture2D made = create();
            File.WriteAllBytes(path, made.EncodeToPNG());
            Object.DestroyImmediate(made);
            AssetDatabase.ImportAsset(path);
        }
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != new Vector4(32f, 32f, 32f, 32f) || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = new Vector4(32f, 32f, 32f, 32f);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Texture2D EnsureTexture(string name, System.Func<Texture2D> create)
    {
        string path = Art + name + ".png";
        if (!File.Exists(path))
        {
            Texture2D made = create();
            File.WriteAllBytes(path, made.EncodeToPNG());
            Object.DestroyImmediate(made);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // White disc (ringWidth 0) or ring, anti-aliased; sliced with a 32 px border it makes any pill or rounded box.
    static Texture2D Circle(int size, float ringWidth)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        float r = size * .5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = new Vector2(x + .5f - r, y + .5f - r).magnitude;
            float alpha = Mathf.Clamp01(r - d);
            if (ringWidth > 0f) alpha *= Mathf.Clamp01(d - (r - ringWidth) + .5f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // Deep sea blue on the left, gone by two thirds of the way across.
    static Texture2D ShadeGradient()
    {
        var texture = new Texture2D(128, 1, TextureFormat.RGBA32, false);
        for (int x = 0; x < 128; x++)
        {
            float t = x / 127f;
            float a = t < .6f ? .78f : .78f * Mathf.Pow(1f - Mathf.InverseLerp(.6f, .86f, t), 1.6f);
            texture.SetPixel(x, 0, new Color(.06f, .30f, .62f, a));
        }
        texture.Apply();
        return texture;
    }
}
