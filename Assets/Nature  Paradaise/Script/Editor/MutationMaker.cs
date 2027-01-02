using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// "request-mutasi" in Temp/WaterPreview, one line each "item asset|hue|mode|name": gives the mutated fruit a model of its own, the normal one
/// in another colour with its leaves left green, and fills in name, words and luck. Answer mutasi.txt.
/// </summary>
static class MutationMaker
{
    const string Root = "Assets/Nature  Paradaise/", Meshes = Root + "mesh/Crops/Mutasi", Prefabs = Root + "Prefabs/Crops/Mutasi";
    const float Luck = .10f;
    static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Temp/WaterPreview");

    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        string ask = Path.Combine(Folder, "request-mutasi"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(ask)) return;
        var lines = File.ReadAllLines(ask); File.Delete(ask); string said; try { said = Make(lines); } catch (Exception e) { said = "GAGAL " + e; }
        File.WriteAllText(Path.Combine(Folder, "mutasi.txt"), said + "\nDONE\n");
    };

    static string Make(string[] lines)
    {
        Directory.CreateDirectory(Meshes); Directory.CreateDirectory(Prefabs); AssetDatabase.Refresh();
        var paint = AssetDatabase.LoadAssetAtPath<Material>(Root + "Material/Shared/Plants/NP_Crop.mat"); var pictures = new Dictionary<Texture, Texture2D>(); string say = ""; int made = 0;
        foreach (string line in lines)
        {
            var p = line.Split('|'); if (p.Length < 4) continue; var item = AssetDatabase.LoadAssetAtPath<ItemSO>(p[0]); var normal = item != null ? item.mutationSourceItem : null;
            if (normal == null || normal.worldPrefab == null) { say += "TANPA ASAL " + p[0] + "\n"; continue; }
            float hue = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture); string name = item.name.Replace(" ", "_"), prefabPath = $"{Prefabs}/{name}.prefab"; int n = 0;
            var model = Object.Instantiate(normal.worldPrefab); model.name = name;
            try
            {
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var show = filter.GetComponent<MeshRenderer>(); if (filter.sharedMesh == null || show == null) continue;
                    string path = $"{Meshes}/{name}_{n++}.asset"; var mesh = Object.Instantiate(filter.sharedMesh); mesh.name = Path.GetFileNameWithoutExtension(path);
                    Colour(mesh, show.sharedMaterials, hue, p[2], pictures);
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (old == null) AssetDatabase.CreateAsset(mesh, path); else { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); mesh = old; }
                    filter.sharedMesh = mesh; show.sharedMaterials = Enumerable.Repeat(paint, mesh.subMeshCount).ToArray();
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(model, prefabPath); item.worldPrefab = prefab; item.worldScale = normal.worldScale;
            }
            finally { Object.DestroyImmediate(model); }
            if (p[3].Length > 0) item.itemName = p[3] + " Mutasi";
            item.inventoryDescription = $"{item.itemName}: warnanya lain dari yang biasa. Hadiah langka dari panen bintang 5. Harga jual 3x.";
            EditorUtility.SetDirty(item); made++;
        }
        foreach (string guid in AssetDatabase.FindAssets("t:TreeDefinition", new[] { Root + "Resources" }))
        {
            var tree = AssetDatabase.LoadAssetAtPath<TreeDefinition>(AssetDatabase.GUIDToAssetPath(guid)); if (!tree.UsesFruitCare) continue;
            tree.fruitMutationChance = Luck; tree.fruitAmountsByStars = new[] { 4, 8, 12, 16, 20 }; EditorUtility.SetDirty(tree);
        }
        foreach (string guid in AssetDatabase.FindAssets("t:CropDataSO", new[] { Root.TrimEnd('/') }))
        { var crop = AssetDatabase.LoadAssetAtPath<CropDataSO>(AssetDatabase.GUIDToAssetPath(guid)); crop.mutationChance = Luck; EditorUtility.SetDirty(crop); }
        foreach (var t in pictures.Values) Object.DestroyImmediate(t);
        AssetDatabase.SaveAssets(); return say + made + " dibuat";
    }

    // What the crop shader knows: leaf 0, stem 1, petal 2, fruit 3, wood 4, net 5, stripes 6, fuzz 7.
    static bool Fruity(float kind) => kind > 1.5f && kind < 3.5f || kind > 4.5f && kind < 7.5f;

    static void Colour(Mesh mesh, Material[] materials, float hue, string mode, Dictionary<Texture, Texture2D> pictures)
    {
        int n = mesh.vertexCount; var colour = mesh.colors; var kind = mesh.uv2; var uv = mesh.uv; bool own = materials.Length > 0 && materials[0] != null && materials[0].shader.name == "Nature Paradise/Crop";
        if (!own)
        {
            colour = new Color[n]; kind = new Vector2[n];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var look = materials[Mathf.Min(s, materials.Length - 1)]; var t = look != null && look.HasProperty("_BaseMap") ? look.GetTexture("_BaseMap") : null; var tint = look != null && look.HasProperty("_BaseColor") ? look.GetColor("_BaseColor") : Color.white; var picture = Readable(t, pictures);
                foreach (int i in mesh.GetIndices(s)) { var c = picture != null && uv.Length == n ? picture.GetPixelBilinear(uv[i].x, uv[i].y) * tint : tint; c.a = 1; colour[i] = c; kind[i] = new Vector2(3, 0); }
            }
        }
        // Leafy vegetables have nothing but leaves: there the leaves take the colour.
        bool all = mode == "a" || own && !kind.Any(k => Fruity(k.x));
        for (int i = 0; i < n; i++)
        {
            float weight = own ? all || Fruity(kind[i].x) ? 1f : 0f : Weight(colour[i], mode); if (!own && weight < .5f) { kind[i] = new Vector2(1, 0); if (colour[i].maxColorComponent < .2f) colour[i] = new Color(.30f, .48f, .17f); }
            if (weight > 0) colour[i] = Color.Lerp(colour[i], Turn(colour[i], hue, mode), weight);
        }
        mesh.colors = colour; mesh.uv2 = kind;
    }

    static float Weight(Color c, string mode)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v); h *= 360; float dull = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.06f, .16f, s)); if (mode == "a") return dull;
        float from = mode == "d" ? 74 : 58; float green = Mathf.InverseLerp(from, from + 12, h) * (1 - Mathf.InverseLerp(165, 180, h)); return dull * (1 - green) * (mode == "b" ? 1 : Mathf.InverseLerp(.15f, .3f, v));
    }

    static Color Turn(Color c, float hue, string mode)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v); float to = Mathf.Repeat(hue / 360f, 1);
        if (s < .2f) { s = .30f + .35f * (1 - v); }
        else if (mode == "b") { s = Mathf.Clamp(s, .6f, .86f); v = Mathf.Clamp01(.3f + Mathf.Sqrt(v) * .75f); }
        else { s = Mathf.Clamp(s * .8f, .12f, .72f); if (hue > 195 && hue < 330) v *= .9f; }
        var r = Color.HSVToRGB(to, s, v); r.a = c.a; return r;
    }

    static Texture2D Readable(Texture t, Dictionary<Texture, Texture2D> pictures)
    {
        if (t == null) return null; if (pictures.TryGetValue(t, out var copy)) return copy;
        var film = RenderTexture.GetTemporary(2048, 2048, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, film); var before = RenderTexture.active; RenderTexture.active = film;
        copy = new Texture2D(2048, 2048, TextureFormat.RGBA32, false); copy.ReadPixels(new Rect(0, 0, 2048, 2048), 0, 0); copy.Apply(); RenderTexture.active = before; RenderTexture.ReleaseTemporary(film); return pictures[t] = copy;
    }
}
