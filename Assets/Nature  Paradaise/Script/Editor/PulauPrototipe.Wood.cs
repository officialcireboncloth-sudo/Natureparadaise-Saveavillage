using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Grain for everything of wood: a picture of brush strokes, drawn here, laid along each board by a second set of coordinates.
internal static partial class PulauPrototipe
{
    static Texture2D grainPicture;
    static Texture2D GrainPicture()
    {
        if (grainPicture != null) return grainPicture; const int w = 512, h = 256; string path = Home + "/Serat_Kayu.asset"; grainPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (grainPicture == null) { grainPicture = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "Serat_Kayu" }; AssetDatabase.CreateAsset(grainPicture, path); }
        grainPicture.wrapMode = TextureWrapMode.Repeat; grainPicture.filterMode = FilterMode.Trilinear; grainPicture.anisoLevel = 4;
        // Smooth noise that repeats: nx by ny cells over the picture.
        float Cell(int x, int y, int seed) { unchecked { uint q = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177); q = (q ^ (q >> 13)) * 1274126177u; return ((q ^ (q >> 16)) & 0xffff) / 65535f; } }
        float N(float u, float v, int nx, int ny, int seed) { float x = Mathf.Repeat(u, 1f) * nx, y = Mathf.Repeat(v, 1f) * ny; int i = (int)x, j = (int)y; float a = x - i, b = y - j; a = a * a * (3f - 2f * a); b = b * b * (3f - 2f * b); int i1 = (i + 1) % nx, j1 = (j + 1) % ny; i %= nx; j %= ny; return Mathf.Lerp(Mathf.Lerp(Cell(i, j, seed), Cell(i1, j, seed), a), Mathf.Lerp(Cell(i, j1, seed), Cell(i1, j1, seed), a), b); }
        var knots = new[] { new Vector3(.17f, .2f, 1f), new Vector3(.63f, .71f, .8f), new Vector3(.86f, .36f, .6f) }; var dots = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, v = y / (float)h, bend = (N(u, v, 4, 3, 1) - .5f) * .1f, knot = 0f, ring = 0f;
            foreach (var k in knots) { float dx = Mathf.Repeat(u - k.x + .5f, 1f) - .5f, dy = Mathf.Repeat(v - k.y + .5f, 1f) - .5f, r = new Vector2(dx * 2.6f, dy * 1.5f).magnitude / (.05f * k.z); knot = Mathf.Max(knot, 1f - Smooth(.55f, 1.05f, r)); ring = Mathf.Max(ring, Mathf.Exp(-Mathf.Pow((r - 1.7f) / .45f, 2f)) * .55f); bend += -dy * .85f * Mathf.Exp(-r * r / 9f); } // the grain flows round a knot
            float q = v + bend, broad = N(u, q, 2, 9, 2), stroke = N(u, q, 5, 26, 3), fine = N(u, q, 9, 64, 4), light = Mathf.Clamp01(.5f + (broad - .5f) * .75f + (stroke - .5f) * .7f + (fine - .5f) * .34f); light = Mathf.Lerp(light, Mathf.Round(light * 5f) / 5f, .45f); // laid down in strokes, not blended away
            float line = 1f - Smooth(0f, .13f, Mathf.Abs(N(u, q, 3, 15, 5) - .5f)), crack = line * Smooth(.5f, .68f, N(u, q, 6, 11, 6)); dots[y * w + x] = new Color(light, Mathf.Clamp01(crack + ring * .6f), knot, 1f);
        }
        grainPicture.SetPixels(dots); grainPicture.Apply(); EditorUtility.SetDirty(grainPicture); AssetDatabase.SaveAssetIfDirty(grainPicture); return grainPicture;
    }

    /// <summary>Gives a material the grain; its picture and tint stay.</summary>
    static Material Wooden(Material m, float strength = 1f)
    {
        var shader = Shader.Find("Nature Paradise/World/Painted Wood"); if (shader == null) throw new System.Exception("shader kayu tidak ada"); if (m.shader != shader) m.shader = shader;
        m.SetTexture("_Grain", GrainPicture()); m.SetFloat("_Strength", strength); m.enableInstancing = true; EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }
    static readonly Dictionary<Material, Material> boards = new();
    /// <summary>A wooden copy of somebody else's material.</summary>
    static Material WoodenCopy(Material from)
    {
        if (boards.TryGetValue(from, out var m) && m != null) return m; string path = $"{Home}/M_{string.Concat(from.name.Where(c => char.IsLetterOrDigit(c) || c == '_'))}_Serat.mat"; m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        Texture picture = null; foreach (string p in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_TextureSample", "_Albedo", "_BaseTexture" }) if (picture == null && from.HasProperty(p)) picture = from.GetTexture(p); Color tint = from.HasProperty("_BaseColor") ? from.GetColor("_BaseColor") : from.HasProperty("_Color") ? from.color : Color.white;
        if (from.name.StartsWith("M_Plank")) { picture = null; ColorUtility.TryParseHtmlString("#B98354", out tint); } Wooden(m, 1f); m.SetTexture("_BaseMap", picture); m.SetColor("_BaseColor", tint); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return boards[from] = m;
    }

    /// <summary>For a mesh of boards: finds each board by itself and lays the grain along its longest side.</summary>
    static List<Vector4> GrainOf(Mesh mesh, Vector3 scale, float seed)
    {
        Vector3[] at = mesh.vertices; int[] tri = mesh.triangles, up = Enumerable.Range(0, at.Length).ToArray(); int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        var same = new Dictionary<Vector3Int, int>(); for (int i = 0; i < at.Length; i++) { var key = Vector3Int.RoundToInt(at[i] * 2000f); if (same.TryGetValue(key, out int j)) up[Top(i)] = Top(j); else same[key] = i; }
        for (int k = 0; k < tri.Length; k += 3) { up[Top(tri[k])] = Top(tri[k + 1]); up[Top(tri[k + 1])] = Top(tri[k + 2]); }
        var low = new Dictionary<int, Bounds>(); for (int i = 0; i < at.Length; i++) { int t = Top(i); Vector3 p = Vector3.Scale(at[i], scale); if (low.TryGetValue(t, out var b)) { b.Encapsulate(p); low[t] = b; } else low[t] = new Bounds(p, Vector3.zero); }
        var made = new List<Vector4>(at.Length); for (int i = 0; i < at.Length; i++) { int t = Top(i); Vector3 s = low[t].size, p = Vector3.Scale(at[i], scale); float own = Mathf.Repeat(Mathf.Sin(t * 12.99f + seed * 78.23f) * 43758.55f, 1f); made.Add(s.x >= s.y && s.x >= s.z ? new(p.x, p.y + p.z, 1f, own) : s.y >= s.z ? new(p.y, p.x + p.z, 1f, own) : new(p.z, p.x + p.y, 1f, own)); } return made;
    }

    /// <summary>What still stands alone and is of plain boards.</summary>
    static void WoodKinds(Transform island, StringBuilder log)
    {
        var made = new Dictionary<Mesh, Mesh>(); int number = 0; string[] kinds = { "TFP_Wooden", "TFP_Wood_", "TFP_Chopping", "SM_Fence", "SM_Plank", "Papan_Kios", "Rimba" };
        foreach (var r in island.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter = r.GetComponent<MeshFilter>(); Mesh mesh = filter != null ? filter.sharedMesh : null; if (mesh == null || (r.sharedMaterials.Length != 1 && mesh.name != "Rimba") || r.sharedMaterial == null || r.sharedMaterial.shader.name.EndsWith("Painted Wood") || !kinds.Any(mesh.name.StartsWith)) continue;
            if (!made.TryGetValue(mesh, out var own)) { own = Object.Instantiate(Readable(mesh)); own.hideFlags = HideFlags.None; own.SetUVs(1, GrainOf(own, r.transform.lossyScale, number++)); string was = mesh.name; Keep(own); own.name = was; made[mesh] = own; }
            filter.sharedMesh = own; r.sharedMaterials = r.sharedMaterials.Select(m => m != null && (r.sharedMaterials.Length == 1 || m.name == "Kayu") ? WoodenCopy(m) : m).ToArray();
        }
        foreach (var copy in opened.Values) if (copy != null) Object.DestroyImmediate(copy); opened.Clear(); log.AppendLine($"serat kayu: {made.Count} bentuk");
        var names = new Dictionary<string, int>(); foreach (var r in island.GetComponentsInChildren<MeshRenderer>()) foreach (var m in r.sharedMaterials) if (m != null) { string k = m.name + " <" + m.shader.name.Split('/')[^1] + "> " + (r.GetComponent<MeshFilter>()?.sharedMesh?.name); names[k] = names.GetValueOrDefault(k) + 1; }
        System.IO.File.WriteAllLines("Temp/WaterPreview/bahan.txt", names.OrderByDescending(n => n.Value).Select(n => n.Value + " " + n.Key));
    }
}
