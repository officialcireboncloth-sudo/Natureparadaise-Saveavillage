using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Bakes the "Nature Paradise" main menu look into MainMenu.prefab: removes the old dark layout
/// (title text, tagline, corner quote, footer, shade, button icons) and saves the new logo, text menu,
/// save card, petals and video layer as real objects that can be edited in the prefab.
/// Run from the menu or with "request-bakemenu" in Temp/WaterPreview.
/// </summary>
[InitializeOnLoad]
internal static class MainMenuNatureBake
{
    const string PrefabPath = "Assets/Nature  Paradaise/Prefabs/UI/MainMenu.prefab";
    const string Art = "Assets/Nature  Paradaise/Resources/UI/MainMenu/";
    const string Fonts = "Assets/Nature  Paradaise/Resources/UI/Fonts/";
    const float ItemWidth = 400f, ItemHeight = 62f;
    static readonly Color Ink = new(.17f, .21f, .16f, 1f);
    static readonly Color InkSoft = new(.36f, .40f, .33f, 1f);
    static readonly Color Pill = new(.85f, .91f, .77f, .97f);
    static readonly Color Light = new(1f, .99f, .95f, 1f);
    static readonly Color CardPaper = new(.985f, .97f, .925f, .95f);

    static string Request => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview", "request-bakemenu"));

    static MainMenuNatureBake() => EditorApplication.update += () =>
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
        File.Delete(Request);
        Bake();
    };

    [MenuItem("Nature Paradise/UI/Main Menu/Bake Nature Look", false, 102)]
    static void Bake()
    {
        TMP_FontAsset font = EnsureFont(out Material shadow);
        Texture2D pill = EnsureTexture("Pill", () => Rounded((int)ItemWidth, (int)ItemHeight, ItemHeight * .5f));
        Texture2D cardTexture = EnsureTexture("Card", () => Rounded(440, 128, 26f));
        Texture2D gradient = EnsureTexture("Readability", Gradient);
        Sprite still = EnsureSprite("MenuBay_Still");
        Sprite logo = EnsureSprite("Logo");
        Texture2D portrait = EnsureTexture("FarmerPortrait", null);
        var petals = new System.Collections.Generic.List<Texture2D>();
        foreach (string name in new[] { "Leaf01", "Petal01", "Leaf02", "Petal02", "Leaf03", "Petal03" })
        {
            Texture2D texture = EnsureTexture(name, null);
            if (texture != null) petals.Add(texture);
        }
        VideoClip clip = AssetDatabase.LoadAssetAtPath<VideoClip>(Art + "MenuBay.mp4");

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var controller = root.GetComponent<MainMenuController>();
            var data = new SerializedObject(controller);
            T Ref<T>(string field) where T : Object => data.FindProperty(field).objectReferenceValue as T;
            var background = Ref<Image>("background");
            var titleImage = Ref<Image>("titleImage");
            var mainPanel = Ref<GameObject>("mainPanel");
            var startButton = Ref<Button>("startButton");
            var loadButton = Ref<Button>("loadButton");
            GameObject[] subPanels = { Ref<GameObject>("playPanel"), Ref<GameObject>("settingsPanel"), Ref<GameObject>("overwritePanel"), Ref<GameObject>("creditsPanel") };
            Transform safe = mainPanel.transform.parent;

            // Old layout and any previous bake.
            Remove(Ref<TMP_Text>("titleText")?.gameObject, Ref<RectTransform>("tagline")?.gameObject, Ref<RectTransform>("footer")?.gameObject,
                Ref<GameObject>("cornerQuote"), root.transform.Find("Background Shade")?.gameObject,
                root.transform.Find("Nature Video")?.gameObject, root.transform.Find("Menu Readability")?.gameObject,
                root.transform.Find("Falling Petals")?.gameObject, safe.Find("Save Card")?.gameObject, safe.Find("Studio")?.gameObject);
            foreach (string field in new[] { "titleText", "tagline", "footer", "cornerQuote", "languageButton", "graphicsButton", "languageValue", "graphicsValue", "versionValue" })
                data.FindProperty(field).objectReferenceValue = null;
            data.FindProperty("titleMode").enumValueIndex = (int)MainMenuTitleMode.Image;
            data.FindProperty("titleSprite").objectReferenceValue = logo;
            data.FindProperty("backgroundSprite").objectReferenceValue = still;
            data.FindProperty("layoutVersion").intValue = 3;

            // Background: still frame in the existing slot, the video fades in above it at runtime.
            background.sprite = still;
            background.color = Color.white;
            if (background.TryGetComponent(out AspectRatioFitter fitter)) { fitter.enabled = true; fitter.aspectRatio = 16f / 9f; }
            int index = background.transform.GetSiblingIndex() + 1;
            RawImage video = Layer<RawImage>("Nature Video", root.transform, index++);
            Stretch(video.rectTransform, Vector2.zero, Vector2.one);
            var videoFit = video.gameObject.AddComponent<AspectRatioFitter>();
            videoFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            videoFit.aspectRatio = 16f / 9f;
            video.color = new Color(1f, 1f, 1f, 0f);
            RawImage shade = Layer<RawImage>("Menu Readability", root.transform, index++);
            Stretch(shade.rectTransform, Vector2.zero, new Vector2(.6f, 1f));
            shade.texture = gradient;
            RectTransform petalLayer = Layer<RectTransform>("Falling Petals", root.transform, index);
            Stretch(petalLayer, Vector2.zero, Vector2.one);
            for (int i = 0; i < 10 && petals.Count > 0; i++)
            {
                RawImage petal = Layer<RawImage>("Petal", petalLayer, -1);
                petal.texture = petals[i % petals.Count];
                petal.color = new Color(1f, 1f, 1f, .92f);
                float size = 32f + (i * 7) % 20;
                petal.rectTransform.sizeDelta = new Vector2(size, size);
                petal.rectTransform.anchoredPosition = new Vector2(-150f + (i * 211) % 1050, 480f - (i * 137) % 1000);
                petal.rectTransform.localEulerAngles = new Vector3(0f, 0f, (i * 53) % 360);
            }

            // Logo.
            titleImage.sprite = logo;
            titleImage.color = Color.white;
            titleImage.preserveAspect = true;
            titleImage.gameObject.SetActive(true);
            Corner(titleImage.rectTransform, new Vector2(0f, 1f), new Vector2(84f, -64f), new Vector2(600f, 262f));

            // Text menu with a sage pill on the active entry.
            if (loadButton != null) loadButton.transform.SetSiblingIndex(0);
            if (mainPanel.TryGetComponent(out Image panelImage)) { panelImage.color = Color.clear; panelImage.raycastTarget = false; }
            if (mainPanel.TryGetComponent(out VerticalLayoutGroup layout))
            {
                layout.padding = new RectOffset(0, 0, 0, 0);
                layout.spacing = 6f;
                layout.childAlignment = TextAnchor.UpperLeft;
                layout.childControlWidth = true; layout.childForceExpandWidth = false;
                layout.childControlHeight = true; layout.childForceExpandHeight = false;
            }
            Corner((RectTransform)mainPanel.transform, new Vector2(0f, 1f), new Vector2(64f, -372f), new Vector2(ItemWidth, mainPanel.GetComponentsInChildren<Button>(true).Length * (ItemHeight + 6f)));
            foreach (Transform child in mainPanel.transform)
            {
                if (!child.TryGetComponent(out Button button)) continue;
                bool active = button == loadButton;
                foreach (MainMenuIcon icon in child.GetComponentsInChildren<MainMenuIcon>(true)) Object.DestroyImmediate(icon.gameObject);
                Remove(child.Find("Pill")?.gameObject, child.Find("Arrow")?.gameObject);
                button.transition = Selectable.Transition.None;
                if (button.targetGraphic != null) button.targetGraphic.color = Color.clear;
                if (child.TryGetComponent(out LayoutElement element))
                {
                    element.preferredWidth = ItemWidth; element.preferredHeight = ItemHeight; element.minHeight = ItemHeight;
                }
                RawImage pillImage = Layer<RawImage>("Pill", child, 0);
                Stretch(pillImage.rectTransform, Vector2.zero, Vector2.one);
                pillImage.texture = pill;
                pillImage.color = active ? Pill : new Color(Pill.r, Pill.g, Pill.b, 0f);
                TMP_Text label = child.Find("Label")?.GetComponent<TMP_Text>();
                if (label != null)
                {
                    if (button == startButton) label.text = "Game Baru";
                    Place(label.rectTransform, new Vector2(30f, 0f), new Vector2(-64f, 0f));
                    label.enableAutoSizing = false;
                    label.fontSize = 33f;
                    label.fontStyle = FontStyles.Normal;
                    label.alignment = TextAlignmentOptions.MidlineLeft;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    Style(label, font, active ? font.material : shadow, active ? Ink : Light);
                }
                TMP_Text arrow = Text("Arrow", child, "\u2192", 34f, null, null, Ink);
                arrow.alignment = TextAlignmentOptions.MidlineRight;
                arrow.alpha = active ? 1f : 0f;
                RectTransform arrowRect = arrow.rectTransform;
                arrowRect.anchorMin = new Vector2(1f, 0f); arrowRect.anchorMax = Vector2.one;
                arrowRect.pivot = new Vector2(1f, .5f);
                arrowRect.sizeDelta = new Vector2(48f, 0f); arrowRect.anchoredPosition = new Vector2(-24f, 2f);
                if (!child.TryGetComponent(out CanvasGroup _)) child.gameObject.AddComponent<CanvasGroup>();
            }

            // Other panels keep their own look for now; place them under the logo and fix the slider knobs.
            foreach (GameObject panel in subPanels)
            {
                if (panel == null || panel.TryGetComponent(out MainMenuSettings _)) continue; // Bake Settings owns that one
                Corner((RectTransform)panel.transform, new Vector2(0f, 1f), new Vector2(64f, -360f), new Vector2(560f, 416f));
                foreach (Slider slider in panel.GetComponentsInChildren<Slider>(true))
                    if (slider.handleRect != null) slider.handleRect.sizeDelta = new Vector2(20f, -22f);
            }

            // Save card.
            var cardObject = new GameObject("Save Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(Button), typeof(CanvasGroup));
            cardObject.transform.SetParent(safe, false);
            var card = (RectTransform)cardObject.transform;
            Corner(card, new Vector2(1f, 0f), new Vector2(-52f, 44f), new Vector2(440f, 128f));
            var paper = cardObject.GetComponent<RawImage>();
            paper.texture = cardTexture;
            paper.color = CardPaper;
            var cardButton = cardObject.GetComponent<Button>();
            cardButton.transition = Selectable.Transition.None;
            cardButton.targetGraphic = paper;
            cardButton.navigation = new Navigation { mode = Navigation.Mode.None };
            RawImage face = Layer<RawImage>("Portrait", card, -1);
            face.texture = portrait;
            RectTransform faceRect = face.rectTransform;
            faceRect.anchorMin = faceRect.anchorMax = faceRect.pivot = new Vector2(0f, .5f);
            faceRect.sizeDelta = new Vector2(96f, 96f); faceRect.anchoredPosition = new Vector2(16f, 0f);
            TMP_Text cardName = Text("Name", card, "Petani", 32f, font, font.material, Ink);
            Place(cardName.rectTransform, new Vector2(128f, 64f), new Vector2(-18f, -14f));
            TMP_Text cardDetail = Text("Detail", card, "Hari 1 \u00b7 Musim Hujan", 21f, font, font.material, InkSoft);
            Place(cardDetail.rectTransform, new Vector2(128f, 16f), new Vector2(-18f, -64f));

            // Studio line.
            TMP_Text studio = Text("Studio", safe, "Never Nightmare Studio", 25f, font, shadow, Light);
            studio.alignment = TextAlignmentOptions.BottomLeft;
            Corner(studio.rectTransform, Vector2.zero, new Vector2(64f, 36f), new Vector2(700f, 44f));

            if (!root.TryGetComponent(out MainMenuNatureLook look)) look = root.AddComponent<MainMenuNatureLook>();
            var lookData = new SerializedObject(look);
            void Set(string field, Object value) => lookData.FindProperty(field).objectReferenceValue = value;
            Set("video", video); Set("videoClip", clip); Set("logo", titleImage.rectTransform);
            Set("card", card); Set("cardButton", cardButton); Set("cardName", cardName); Set("cardDetail", cardDetail);
            Set("studio", studio); Set("petalLayer", petalLayer); Set("mainPanel", mainPanel);
            Set("startButton", startButton); Set("loadButton", loadButton);
            Set("shadowMaterial", shadow); Set("plainMaterial", font.material);
            lookData.ApplyModifiedPropertiesWithoutUndo();
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("[MAIN MENU] Nature look baked into " + PrefabPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // ---------- Assets ----------

    static TMP_FontAsset EnsureFont(out Material shadow)
    {
        string path = Fonts + "BreeSerif SDF.asset";
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (font == null)
        {
            var source = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "BreeSerif-Regular.ttf");
            font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            font.name = "BreeSerif SDF";
            AssetDatabase.CreateAsset(font, path);
            font.material.name = "BreeSerif SDF Material";
            AssetDatabase.AddObjectToAsset(font.material, font);
            font.atlasTextures[0].name = "BreeSerif SDF Atlas";
            AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
            font.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~\u00b7");
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssets();
        }
        string shadowPath = Fonts + "BreeSerif SDF Shadow.mat";
        shadow = AssetDatabase.LoadAssetAtPath<Material>(shadowPath);
        if (shadow == null)
        {
            shadow = new Material(font.material) { name = "BreeSerif SDF Shadow" };
            shadow.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            shadow.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(.02f, .12f, .22f, .55f));
            shadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, .25f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.6f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlayDilate, .15f);
            shadow.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .55f);
            AssetDatabase.CreateAsset(shadow, shadowPath);
        }
        return font;
    }

    static Texture2D EnsureTexture(string name, System.Func<Texture2D> create)
    {
        string path = Art + name + ".png";
        if (!File.Exists(path) && create != null)
        {
            Texture2D made = create();
            File.WriteAllBytes(path, made.EncodeToPNG());
            Object.DestroyImmediate(made);
            AssetDatabase.ImportAsset(path);
        }
        if (!File.Exists(path)) return null;
        Configure(path, false);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Sprite EnsureSprite(string name)
    {
        string path = Art + name + ".png";
        if (!File.Exists(path)) return null;
        Configure(path, true);
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static void Configure(string path, bool sprite)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) return;
        var type = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (importer.textureType == type && !importer.mipmapEnabled && importer.alphaIsTransparency &&
            importer.wrapMode == TextureWrapMode.Clamp && (sprite || importer.npotScale == TextureImporterNPOTScale.None)) return;
        importer.textureType = type;
        if (sprite) importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }

    static Texture2D Rounded(int width, int height, float radius)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        float hx = width * .5f, hy = height * .5f;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float qx = Mathf.Abs(x + .5f - hx) - (hx - radius);
            float qy = Mathf.Abs(y + .5f - hy) - (hy - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
            pixels[y * width + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(.5f - outside) * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    static Texture2D Gradient()
    {
        var texture = new Texture2D(64, 1, TextureFormat.RGBA32, false);
        for (int x = 0; x < 64; x++)
        {
            float t = x / 63f;
            texture.SetPixel(x, 0, new Color(.03f, .16f, .28f, .42f * (1f - t) * (1f - t)));
        }
        texture.Apply();
        return texture;
    }

    // ---------- Objects ----------

    static void Remove(params GameObject[] objects)
    {
        foreach (GameObject target in objects)
            if (target != null) Object.DestroyImmediate(target);
    }

    static void Style(TMP_Text text, TMP_FontAsset font, Material material, Color color)
    {
        if (font != null) text.font = font;
        if (material != null) text.fontSharedMaterial = material;
        text.color = color;
    }

    static TMP_Text Text(string name, Transform parent, string value, float size, TMP_FontAsset font, Material material, Color color)
    {
        var text = Layer<TextMeshProUGUI>(name, parent, -1);
        text.text = value;
        text.fontSize = size;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        Style(text, font, material, color);
        return text;
    }

    static T Layer<T>(string name, Transform parent, int index) where T : Component
    {
        var layer = new GameObject(name, typeof(RectTransform));
        layer.transform.SetParent(parent, false);
        if (index >= 0) layer.transform.SetSiblingIndex(index);
        T component = typeof(T) == typeof(RectTransform) ? layer.GetComponent<T>() : layer.AddComponent<T>();
        if (component is Graphic graphic) graphic.raycastTarget = false;
        return component;
    }

    static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void Place(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin; rect.offsetMax = offsetMax;
    }

    static void Corner(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = corner;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
