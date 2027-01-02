using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Laid stone as flat surfaces with painted pictures: flagstones, small setts and sandstone bricks.
internal static partial class PulauPrototipe
{
    static Material flags, setts, bricks, caps, strips;

    static void MasonryPaint()
    {
        Color C(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out Color c); return c; }
        Material M(string name, Texture2D picture, float tile, string dark, string light, string joint, float moss, float bump, float wet)
        {
            string path = $"{Home}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var shader = Shader.Find("Nature Paradise/World/Painted Masonry"); if (shader == null) throw new System.Exception("shader batu susun tidak ada"); if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader; m.SetTexture("_Stones", picture); m.SetTexture("_Paint", paintNoise); m.SetFloat("_Tile", tile); m.SetColor("_Dark", C(dark)); m.SetColor("_Light", C(light)); m.SetColor("_Joint", C(joint)); m.SetColor("_Moss", C("8A9A3C")); m.SetFloat("_MossAmount", moss); m.SetFloat("_Bump", bump); m.SetFloat("_WetLine", wet); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
        }
        flags = M("M_Batu_Pipih", StonePicture("Gambar_Batu_Pipih", 0, 3.6f), 3.6f, "BBA88E", "D2C1A7", "DCCDB5", .5f, .12f, -100f);
        setts = M("M_Batu_Kotak", StonePicture("Gambar_Batu_Kotak", 1, 2.4f), 2.4f, "A3A092", "C6C2B3", "CFCAB8", .56f, .3f, -100f);
        bricks = M("M_Bata_Pasir", StonePicture("Gambar_Bata_Pasir", 2, 2.88f), 4.5f, "B08258", "DDB384", "EBD6B2", .24f, .5f, Sea + .35f);
        Material Smooth_(string name, string dark, string light) { string path = $"{Home}/{name}.mat"; var from = Painted(Granite(true)); var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); } m.shader = from.shader; m.CopyPropertiesFromMaterial(from); m.SetColor("_Dark", C(dark)); m.SetColor("_Light", C(light)); m.SetColor("_Edge", C(light)); m.SetFloat("_MossAmount", 0f); m.SetFloat("_Bump", .1f); m.SetFloat("_Strokes", .8f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m; }
        caps = Smooth_("M_Batu_Tutup", "A08F7B", "BBAB96"); strips = Smooth_("M_Batu_Tepi", "BDB8AC", "D2CDC1");
    }

    /// <summary>R = tone of the stone, G = brush work on it, B = lit (above .5) and shaded rim, A = distance to the joint, full at 6 cm. Repeats without seams.</summary>
    static Texture2D StonePicture(string name, int kind, float metres)
    {
        const int size = 512; const string recipe = "susun 1"; string path = $"{Home}/{name}.asset"; var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (picture != null && picture.name == name && AssetImporter.GetAtPath(path).userData == recipe) return picture;
        bool fresh = picture == null; if (fresh) picture = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = name };
        picture.wrapMode = TextureWrapMode.Repeat; picture.filterMode = FilterMode.Trilinear; picture.anisoLevel = 4;
        static float H(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; } }
        static int Wrap(int v, int n) => (v % n + n) % n;
        static float N(float u, float v, int nx, int ny, int s) { float x = u * nx, y = v * ny; int i = Mathf.FloorToInt(x), j = Mathf.FloorToInt(y); x -= i; y -= j; x = x * x * (3f - 2f * x); y = y * y * (3f - 2f * y); float K(int a, int b) => H(Wrap(a, nx), Wrap(b, ny), s); return Mathf.Lerp(Mathf.Lerp(K(i, j), K(i + 1, j), x), Mathf.Lerp(K(i, j + 1), K(i + 1, j + 1), x), y); }
        // Rows of stones: where each begins, over the whole picture.
        int rows = kind == 1 ? 8 : 12; float low = kind == 1 ? .27f : .3f, high = kind == 1 ? .5f : .62f; var starts = new List<float>[rows]; var random = new System.Random(kind * 17 + 5); for (int q = 0; q < rows; q++) { var cuts = new List<float> { 0f }; while (cuts[^1] < metres) cuts.Add(cuts[^1] + Mathf.Lerp(low, high, (float)random.NextDouble())); float k = metres / cuts[^1]; starts[q] = cuts.Select(c => c * k).ToList(); }
        float[] shift = Enumerable.Range(0, rows).Select(_ => (float)random.NextDouble() * metres).ToArray(), line = Enumerable.Range(0, rows + 1).Select(q => q * metres / rows + (q == 0 || q == rows ? 0f : ((float)random.NextDouble() - .5f) * .05f)).ToArray();
        const int cells = 6; (int, int) Id(int a, int b) { a = Wrap(a, cells); b = Wrap(b, cells); return H(a, b, 91) < .2f ? (Wrap(a + 1, cells), b) : (a, b); } // some stones are two in one
        var dots = new Color[size * size];
        System.Threading.Tasks.Parallel.For(0, size, j =>
        {
            for (int i = 0; i < size; i++)
            {
                float u = (i + .5f) / size, v = (j + .5f) / size, x = u * metres, y = v * metres, tone, edge; Vector2 side;
                float wx = (N(u, v, 9, 9, 3) - .5f) * .05f + (N(u, v, 26, 26, 4) - .5f) * .022f, wy = (N(u, v, 9, 9, 5) - .5f) * .05f + (N(u, v, 26, 26, 6) - .5f) * .022f;
                if (kind == 0)
                {
                    float one = metres / cells; Vector2 p = new((x + wx) / one, (y + wy) / one); int ci = Mathf.FloorToInt(p.x), cj = Mathf.FloorToInt(p.y); Vector2 near = default; float best = 99f; int ni = 0, nj = 0;
                    Vector2 At(int a, int b) => new(a + .1f + .8f * H(Wrap(a, cells), Wrap(b, cells), 21), b + .1f + .8f * H(Wrap(a, cells), Wrap(b, cells), 22));
                    for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { Vector2 q = At(ci + a, cj + b) - p; float d = q.sqrMagnitude; if (d < best) { best = d; near = q; ni = ci + a; nj = cj + b; } }
                    var mine = Id(ni, nj); edge = 9f; side = Vector2.up; for (int b = -3; b <= 3; b++) for (int a = -3; a <= 3; a++) { if (Id(ci + a, cj + b) == mine) continue; Vector2 q = At(ci + a, cj + b) - p, w = q - near; if (w.sqrMagnitude < 1e-6f) continue; float d = Vector2.Dot((near + q) * .5f, w.normalized); if (d < edge) { edge = d; side = w.normalized; } }
                    edge = Mathf.Max(0f, edge) * one; tone = H(mine.Item1, mine.Item2, 33);
                }
                else
                {
                    float yy = Mathf.Repeat(y + wy * .7f, metres); int q = 0; while (q + 1 < rows && line[q + 1] <= yy) q++; float xx = Mathf.Repeat(x + wx * .7f + shift[q], metres); int k = 0; while (k + 2 < starts[q].Count && starts[q][k + 1] <= xx) k++;
                    float left = xx - starts[q][k], right = starts[q][k + 1] - xx, down = yy - line[q], up = line[q + 1] - yy, h = Mathf.Min(left, right), t = Mathf.Min(down, up); const float round = .045f; edge = h < round && t < round ? Mathf.Max(0f, round - new Vector2(round - h, round - t).magnitude) : Mathf.Min(h, t); side = h < t ? new Vector2(left < right ? -1f : 1f, 0f) : new Vector2(0f, down < up ? -1f : 1f); tone = H(q, k, 40 + kind);
                }
                float brush = .5f + (N(u, v, 7, 11, 51) - .5f) * .5f + (N(u, v, 17, 34, 52) - .5f) * .42f + (N(u, v, 60, 70, 53) - .5f) * .22f, chip = Smooth(.7f, .8f, N(u, v, 22, 22, 54)) * .25f;
                float rim = (1f - Smooth(.02f, .075f, edge)) * Vector2.Dot(side, new Vector2(-.45f, .9f)) * (.35f + .65f * N(u, v, 15, 15, 55));
                dots[j * size + i] = new Color(tone, Mathf.Clamp01(brush - chip), Mathf.Clamp01(.5f + .5f * rim), Mathf.Clamp01(edge / .06f));
            }
        });
        picture.SetPixels(dots); picture.Apply(true); if (fresh) AssetDatabase.CreateAsset(picture, path); EditorUtility.SetDirty(picture); AssetDatabase.SaveAssetIfDirty(picture); var import = AssetImporter.GetAtPath(path); import.userData = recipe; import.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>A wall of bricks along a line, with a smooth cap. n = towards the open side; feet and top are heights over each point.</summary>
    static void BrickWall(Shape face, Shape cap, List<(Vector3 p, Vector3 n)> l, float below, float above, float half, bool closed = false)
    {
        if (Vector3.Dot(Vector3.Cross(Vector3.up, l[1].p - l[0].p), l[0].n) > 0f) l = Enumerable.Reverse(l).ToList(); // else it would look inwards
        float run = 0f; Vector2[] shape = { new(half + .09f, above - .02f), new(half + .1f, above + .08f), new(half + .02f, above + .15f), new(-half - .02f, above + .15f), new(-half - .1f, above + .08f), new(-half - .09f, above - .02f) }; int n = l.Count;
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            var (a, na) = l[i]; var (b, nb) = l[(i + 1) % n]; float len = (b - a).magnitude; Vector3 u = Vector3.up; float lean = half + .045f * (below + above);
            face.Quad(b + nb * lean - u * below, b + nb * half + u * above, a + na * half + u * above, a + na * lean - u * below, new(run + len, b.y - below), new(run + len, b.y + above), new(run, a.y + above), new(run, a.y - below)); face.Quad(a - na * half - u * .2f, a - na * half + u * above, b - nb * half + u * above, b - nb * half - u * .2f, new(run, a.y - .2f), new(run, a.y + above), new(run + len, b.y + above), new(run + len, b.y - .2f));
            Vector3 P((Vector3 p, Vector3 n) at, int k) => at.p + at.n * shape[k].x + u * shape[k].y; for (int k = 0; k + 1 < shape.Length; k++) { Vector3 p0 = P(l[(i + 1) % n], k), p1 = P(l[(i + 1) % n], k + 1), p2 = P(l[i], k + 1), p3 = P(l[i], k); cap.Quad(p0, p1, p2, p3, Vector2.zero, Vector2.up, Vector2.one, Vector2.right); }
            run += len;
        }
    }
    static void BrickPost(Shape face, Shape cap, Vector3 p, Vector3 n, float below, float above, float half) { Vector3 x = Vector3.Cross(Vector3.up, n); face.Box(p + Vector3.up * (above - below) * .5f, x * half, Vector3.up * (above + below) * .5f, n * half, 1f); cap.Box(p + Vector3.up * (above + .06f), x * (half + .1f), Vector3.up * .08f, n * (half + .1f), 1f); cap.Box(p + Vector3.up * (above + .17f), x * (half - .02f), Vector3.up * .04f, n * (half - .02f), 1f); }

    /// <summary>A flat piece between four corners (clockwise from above). plain: the picture lies still in the world; else it follows run and across, in metres.</summary>
    static void Flat(Shape s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float up, bool plain, float run0 = 0f, float run1 = 0f, float side0 = 0f, float side1 = 0f)
    {
        Vector3 u = Vector3.up * up; if (Vector3.Cross(b - a, c - a).y < 0f) { (b, d) = (d, b); if (plain) s.Quad(a + u, b + u, c + u, d + u, new(a.x, a.z), new(b.x, b.z), new(c.x, c.z), new(d.x, d.z)); else s.Quad(a + u, b + u, c + u, d + u, new(run0, side0), new(run0, side1), new(run1, side1), new(run1, side0)); }
        else if (plain) s.Quad(a + u, b + u, c + u, d + u, new(a.x, a.z), new(b.x, b.z), new(c.x, c.z), new(d.x, d.z)); else s.Quad(a + u, b + u, c + u, d + u, new(run0, side0), new(run1, side0), new(run1, side1), new(run0, side1));
    }
}
