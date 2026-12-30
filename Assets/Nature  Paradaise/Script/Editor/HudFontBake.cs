using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// "request-fonthud" in Temp/WaterPreview bakes the font of the top HUD: Noto Sans JP Medium (SIL Open Font License), Latin
// characters only, into a small static atlas. The 9 MB source font stays on the computer; the game only carries the atlas.
[InitializeOnLoad]
internal static class HudFontBake
{
    const string Target = "Assets/Nature  Paradaise/Resources/UI/Fonts/NotoSansJP HUD SDF.asset";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static HudFontBake() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-fonthud");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        string report;
        try { report = Bake(); }
        catch (System.Exception e) { report = e.ToString(); }
        File.WriteAllText(Path.Combine(Folder, "fonthud.txt"), report + "\nDONE\n");
    }

    static string Bake()
    {
        string source = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Fonts), "NotoSansJP-VariableFont_wght.ttf");
        var log = new StringBuilder();
        // The named weights of a variable font sit in the upper half of the face index; look for Medium.
        int face = -1;
        for (int i = 0; i <= 9; i++)
        {
            if (FontEngine.LoadFontFace(source, 90, i << 16) != FontEngineError.Success) continue;
            string style = FontEngine.GetFaceInfo().styleName;
            log.AppendLine($"{i}: {FontEngine.GetFaceInfo().familyName} {style}");
            if (style == "Medium") face = i << 16;
        }
        if (face < 0) return log + "Medium tidak ditemukan";

        var text = new StringBuilder();
        for (char c = ' '; c <= '~'; c++) text.Append(c);
        text.Append("\u00a0\u00b0\u00b7\u00d7\u00e9\u2013\u2014\u2022\u2026");
        var font = TMP_FontAsset.CreateFontAsset(source, face, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024);
        font.TryAddCharacters(text.ToString(), out string missing);
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        font.name = "NotoSansJP HUD SDF";
        font.material.name = "NotoSansJP HUD SDF Material";
        font.atlasTextures[0].name = "NotoSansJP HUD SDF Atlas";
        // A soft dark halo, slightly below the letters, keeps the cream text readable without any panel.
        var material = font.material;
        material.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        material.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(.10f, .10f, .03f, .8f));
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, .15f);
        material.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -.35f);
        material.SetFloat(ShaderUtilities.ID_UnderlayDilate, .55f);
        material.SetFloat(ShaderUtilities.ID_UnderlaySoftness, .75f);
        if (File.Exists(Target)) AssetDatabase.DeleteAsset(Target);
        AssetDatabase.CreateAsset(font, Target);
        AssetDatabase.AddObjectToAsset(material, font);
        AssetDatabase.AddObjectToAsset(font.atlasTextures[0], font);
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssetIfDirty(font);
        log.AppendLine($"huruf {font.characterTable.Count}, tidak ada: '{missing}', atlas {font.atlasTextures.Length}, lebar 0 {font.characterLookupTable['0'].glyph.metrics.horizontalAdvance / 90f:0.000} em, bullet {(font.characterLookupTable.TryGetValue('\u2022', out var b) ? b.glyph.metrics.horizontalAdvance / 90f : -1f):0.000} em");
        return log.ToString();
    }
}
