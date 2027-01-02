using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// The painted look of the island: one picture of procedural noise, and copies of the materials of Pulau C that use it.
// Pulau C itself keeps its own materials.
internal static partial class PulauPrototipe
{
    const string PaintPath = Home + "/NoiseLukis.png";
    static Texture2D paintNoise; static readonly Dictionary<(Material, bool), Material> paintedAs = new();

    /// <summary>R = patches of one tone each with wavy borders, G = brush strokes, B = soft waves, A = small dabs. Without seams at the edges.</summary>
    static void MakePaint()
    {
        paintedAs.Clear(); const int size = 512; const string recipe = "lukis 1";
        paintNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintPath);
        if (paintNoise != null && AssetImporter.GetAtPath(PaintPath).userData == recipe) return;
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
        static int Wrap(int v, int n) => (v % n + n) % n;
        static float Waves(float x, float y, int n, int s)
        {
            float sum = 0f, all = 0f, a = 1f;
            for (int o = 0; o < 4; o++, n *= 2, a *= .5f)
            {
                float u = x * n, v = y * n; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v); u -= i; v -= j; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
                float H(int p, int q) => Hash(Wrap(p, n), Wrap(q, n), s + o);
                sum += a * Mathf.Lerp(Mathf.Lerp(H(i, j), H(i + 1, j), u), Mathf.Lerp(H(i, j + 1), H(i + 1, j + 1), u), v); all += a;
            }
            return sum / all;
        }
        // Tone of the nearest cell, how far inside it one is, and the distance to its middle.
        static (float tone, float inside, float middle) Cells(float x, float y, int nx, int ny, int s)
        {
            float u = x * nx, v = y * ny, one = 9f, two = 9f, tone = 0f; int i = Mathf.FloorToInt(u), j = Mathf.FloorToInt(v);
            for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++)
            {
                int p = Wrap(i + a, nx), q = Wrap(j + b, ny); float dx = i + a + .15f + .7f * Hash(p, q, s) - u, dy = j + b + .15f + .7f * Hash(p, q, s + 1) - v, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < one) { two = one; one = d; tone = Hash(p, q, s + 2); } else if (d < two) two = d;
            }
            return (tone, two - one, one);
        }
        var pixels = new Color[size * size];
        System.Threading.Tasks.Parallel.For(0, size, j =>
        {
            for (int i = 0; i < size; i++)
            {
                float x = (i + .5f) / size, y = (j + .5f) / size, wx = Waves(x, y, 6, 11) - .5f, wy = Waves(x, y, 6, 23) - .5f;
                var patch = Cells(x + wx * .11f, y + wy * .11f, 7, 7, 31); float r = Mathf.Lerp(.5f, patch.tone, Smooth(0f, .16f, patch.inside));
                // Two layers of slanting strokes, the upper one with gaps.
                var low = Cells(x + y + wx * .05f, y * 1f + wy * .03f, 9, 26, 51); var top = Cells(x + y + wx * .07f + .4f, y + wy * .04f + .2f, 7, 19, 71);
                float g = Mathf.Lerp(Mathf.Lerp(.5f, low.tone, Smooth(0f, .2f, low.inside)), top.tone, .8f * Smooth(.05f, .25f, top.inside) * (Hash((int)(top.tone * 9999f), 3, 5) > .45f ? 1f : 0f));
                float w = Smooth(.22f, .78f, Waves(x, y, 5, 91));
                var dab = Cells(x + wx * .03f, y + wy * .03f, 22, 16, 111); float a = dab.tone > .5f ? 1f - Smooth(.16f, .3f, dab.middle) : 0f;
                pixels[j * size + i] = new Color(r, g, w, a);
            }
        });
        var picture = new Texture2D(size, size, TextureFormat.RGBA32, false, true); picture.SetPixels(pixels); File.WriteAllBytes(PaintPath, picture.EncodeToPNG()); Object.DestroyImmediate(picture);
        AssetDatabase.ImportAsset(PaintPath); var import = (TextureImporter)AssetImporter.GetAtPath(PaintPath);
        import.sRGBTexture = false; import.alphaSource = TextureImporterAlphaSource.FromInput; import.alphaIsTransparency = false; import.mipmapEnabled = true; import.wrapMode = TextureWrapMode.Repeat; import.maxTextureSize = size; import.userData = recipe; import.SaveAndReimport();
        paintNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(PaintPath);
    }

    static Material Ground2()
    {
        string path = Home + "/M_Tanah_Lukis.mat"; var from = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Map/TerrainData/Pulau_C/M_Pulau_C_Terrain.mat"); var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(from); m.shader = Shader.Find("Nature Paradise/World/Painted Ground"); m.SetTexture("_Paint", paintNoise); m.SetFloat("_Flat", .6f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    static bool Leafy(Material m) => m != null && (m.shader.name.EndsWith("/Meadow Cover") || m.shader.name.EndsWith("/Painted Cover"));

    /// <summary>The painted sister of a stone or meadow material; any other comes back as it is. Joined = for many plants in one mesh.</summary>
    static Material Painted(Material from, bool joined = false)
    {
        if (from == null) return null; bool stone = from.shader.name.EndsWith("/Wild Rock") || from.shader.name.EndsWith("/Painted Rock"), leaf = Leafy(from); if (!stone && !leaf) return from;
        if (paintedAs.TryGetValue((from, joined), out var m)) return m;
        string at = AssetDatabase.GetAssetPath(from); bool own = at.StartsWith(Home) && !joined; m = from;
        if (!own) { string path = $"{Home}/M_{from.name} Lukis{(joined ? " Gabung" : "")}.mat"; m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); } }
        if (!own) m.CopyPropertiesFromMaterial(from); m.shader = Shader.Find("Nature Paradise/World/" + (stone ? "Painted Rock" : "Painted Cover"));
        m.SetTexture("_Paint", paintNoise); m.enableInstancing = true;
        if (stone) { m.SetFloat("_Strokes", from.name.Contains("Lantai") ? .4f : from.name.Contains("Rata") ? .7f : 1f); if (from.name.Contains("Tiang")) { m.SetColor("_Dark", new Color(.62f, .605f, .58f)); m.SetColor("_Light", new Color(.82f, .795f, .75f)); m.SetColor("_Edge", new Color(.95f, .93f, .885f)); } } else m.SetFloat("_Joined", joined ? 1f : 0f);
        if (leaf && from.name.Contains("Tanaman Daun")) { m.SetFloat("_Gray", .85f); m.SetColor("_Root", new Color(.25f, .42f, .13f)); m.SetColor("_Tip", new Color(.5f, .69f, .24f)); m.SetColor("_TipB", new Color(.42f, .62f, .21f)); } // the picture is emerald green
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); paintedAs[(from, joined)] = m; return m;
    }

    static GameObject Painted(GameObject prefab)
    {
        if (!prefab.GetComponentsInChildren<Renderer>(true).Any(r => r.sharedMaterials.Any(Leafy))) return prefab;
        string path = $"{Home}/{prefab.name} Lukis.prefab"; var copy = Object.Instantiate(prefab); copy.name = prefab.name;
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m => Painted(m)).ToArray();
        var made = PrefabUtility.SaveAsPrefabAsset(copy, path); Object.DestroyImmediate(copy); return made;
    }

    /// <summary>Remembers where each plant of a joined mesh stands: only its tips move in the wind, as when it stood alone.</summary>
    static void Feet(Mesh joined, List<CombineInstance> parts)
    {
        var feet = new List<Vector4>(); foreach (var c in parts) { Vector3 foot = c.transform.GetColumn(3); foreach (Vector3 v in c.mesh.vertices) feet.Add(new Vector4(foot.x, foot.y, foot.z, v.y)); }
        if (feet.Count != joined.vertexCount) throw new System.Exception($"kaki tanaman {feet.Count} bukan {joined.vertexCount}"); joined.SetUVs(1, feet);
    }

    static void Repaint(Transform island, StringBuilder log)
    {
        int n = 0;
        foreach (var r in island.GetComponentsInChildren<MeshRenderer>(true))
        {
            var before = r.sharedMaterials; if (before.Any(m => m != null && m.name.EndsWith("Lukis Gabung"))) continue;
            var after = before.Select(m => Painted(m)).ToArray(); if (before.SequenceEqual(after)) continue; r.sharedMaterials = after; n++;
        }
        log.AppendLine($"dilukis {n} gambar, {paintedAs.Count} bahan");
    }
}
