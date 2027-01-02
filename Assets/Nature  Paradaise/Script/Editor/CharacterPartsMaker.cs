using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Makes the list of pieces for each sex from what Blender wrote (Source~/Characters/who/who.json, Resources/Characters/who).</summary>
static class CharacterPartsMaker
{
    const string Root = "Assets/Nature  Paradaise/", Shared = Root + "Resources/Characters/";
    [Serializable] class Piece { public string shape, picture, label; public int slot, bit; }
    [Serializable] class All { public string[] bones, names; public float[] heads; public Piece[] parts; }
    static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Temp/WaterPreview");

    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        string ask = Path.Combine(Folder, "request-karakter");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(ask)) return;
        File.Delete(ask); string said;
        try { said = Make("Cowok") + "\n" + Make("Cewek"); } catch (Exception e) { said = "GAGAL " + e; }
        File.WriteAllText(Path.Combine(Folder, "karakter.txt"), said + "\nDONE\n");
    };

    static string Make(string who)
    {
        var all = JsonUtility.FromJson<All>(File.ReadAllText(Root + $"Source~/Characters/{who}/{who}.json")); string from = Shared + who + "/";
        var figure = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "mesh/Dummy/PlayerDummy/Player.fbx"); var body = figure.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "PlayerModel");
        var bind = body.sharedMesh.bindposes; var at = body.bones.Select((b, i) => (b.name, i)).GroupBy(b => b.name).ToDictionary(g => g.Key, g => g.First().i);

        // Blender's space to the old mesh's space, found from where the same bones are in both.
        Matrix4x4 hh = Matrix4x4.zero, uh = Matrix4x4.zero; int used = 0; Vector3 Rest(int i) => new(all.heads[i * 3], all.heads[i * 3 + 1], all.heads[i * 3 + 2]);
        for (int i = 0; i < all.bones.Length; i++)
        {
            if (!at.TryGetValue(all.bones[i], out int b)) continue;
            used++; Vector4 h = Rest(i); h.w = 1; Vector4 u = bind[b].inverse.GetColumn(3); u.w = 1; for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) { hh[r, c] += h[r] * h[c]; uh[r, c] += u[r] * h[c]; }
        }
        var map = uh * hh.inverse; float off = 0, size = map.MultiplyVector(Vector3.up).magnitude; for (int i = 0; i < all.bones.Length; i++) if (at.TryGetValue(all.bones[i], out int b)) off = Mathf.Max(off, Vector3.Distance(map.MultiplyPoint3x4(Rest(i)), bind[b].inverse.GetColumn(3)) / size);
        string said = $"{who}: tulang cocok {used}, selisih {off:0.00000}"; if (off > .004f) return said + " GAGAL tulang tidak cocok";
        var missing = all.names.Where(n => !at.ContainsKey(n)).ToArray(); if (missing.Length > 0) return said + " GAGAL tulang hilang " + string.Join(",", missing);

        string file = Shared + who + ".asset"; var set = AssetDatabase.LoadAssetAtPath<CharacterParts>(file); if (set == null) { AssetDatabase.DeleteAsset(file); set = ScriptableObject.CreateInstance<CharacterParts>(); AssetDatabase.CreateAsset(set, file); }
        set.folder = who; set.bones = all.names; set.joints = all.names.Select(n => Rest(Array.IndexOf(all.bones, n))).ToArray(); set.binds = all.names.Select(n => bind[at[n]] * map).ToArray(); set.mirrored = map.determinant < 0; set.figure = figure; set.moves = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Root + "Player/Animations/Player Locomotion.controller"); set.template = Template(body);
        set.parts.Clear(); int triangles = 0;
        foreach (var p in all.parts)
        {
            var slot = (CharacterSlot)p.slot; string picture = Directory.GetFiles(from, p.picture + ".*").First(f => f.EndsWith("jpg") || f.EndsWith("png")); var photo = new Texture2D(2, 2); photo.LoadImage(File.ReadAllBytes(picture));
            var shape = new CharacterParts.Shape(File.ReadAllBytes(from + p.shape + ".bytes")); triangles += shape.triangles.Length / 3; Vector3 tone = default; int counted = 0;
            if (slot is CharacterSlot.Eyes or CharacterSlot.Brows) { foreach (var c in photo.GetPixels()) if (c.a > .6f) { tone += new Vector3(c.r, c.g, c.b); counted++; } }
            else foreach (var q in shape.uv) { var c = photo.GetPixelBilinear(q.x, q.y); if (slot != CharacterSlot.Body || c.r - c.b > .2f) { tone += new Vector3(c.r, c.g, c.b); counted++; } }
            tone /= Mathf.Max(1, counted); UnityEngine.Object.DestroyImmediate(photo); if (AssetDatabase.LoadAssetAtPath<Texture2D>(picture.Replace('\\', '/')) == null) said += "\nGAGAL gambar " + picture;
            set.parts.Add(new CharacterParts.Part { shape = p.shape, picture = p.picture, label = p.label, slot = slot, bit = p.bit, tone = slot == CharacterSlot.Eyes ? Color.white : new Color(tone.x, tone.y, tone.z) });
        }
        EditorUtility.SetDirty(set); AssetDatabase.SaveAssets(); return said + $", {set.parts.Count} bagian, rata-rata {triangles / set.parts.Count} segitiga";
    }

    static Material Template(SkinnedMeshRenderer body)
    {
        string where = Root + "Material/Player/m_CharacterPart.mat"; var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Material/Player/CharacterPart.shader"); var m = AssetDatabase.LoadAssetAtPath<Material>(where); if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, where); }
        var old = body.sharedMaterial != null && body.sharedMaterial.HasProperty("_ShadeThreshold") ? body.sharedMaterial : AssetDatabase.LoadAssetAtPath<Material>(Root + "Material/Player/m_PlayerDummy.mat");
        foreach (string f in new[] { "_ShadeThreshold", "_ShadeSoftness", "_ShadeStrength", "_CastShadowStrength", "_AmbientInfluence", "_Brightness", "_RimStrength", "_SkinShadowStrength", "_SkinBrightness" }) m.SetFloat(f, old.GetFloat(f));
        foreach (string f in new[] { "_ShadowColor", "_RimColor" }) m.SetColor(f, old.GetColor(f)); m.SetFloat("_AutoSkinMask", 0); m.SetFloat("_SkinCleanliness", 0); EditorUtility.SetDirty(m); return m;
    }
}

/// <summary>How the pictures of the character pieces are brought in.</summary>
sealed class CharacterPictures : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Contains("/Resources/Characters/")) return; var import = (TextureImporter)assetImporter; if (!import.importSettingsMissing) return; bool face = assetPath.EndsWith(".png");
        import.alphaIsTransparency = face; import.mipMapsPreserveCoverage = face; import.alphaTestReferenceValue = .5f; import.wrapMode = TextureWrapMode.Clamp; import.maxTextureSize = assetPath.EndsWith("Badan.jpg") ? 2048 : 1024; import.textureCompression = face ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
    }
}
