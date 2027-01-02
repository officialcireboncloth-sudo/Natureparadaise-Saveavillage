using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Paints the fields for the soil station: brown earth under the batches, a ragged edge of grass, weeds and pebbles. Only the places of the batches come from the farm.</summary>
public static class SoilFieldPicture
{
    const int W = 1160, H = 800, Cell = 64; static Texture2D made; static string madeFor;

    static Color32[] Read(string name) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(Resources.Load<TextAsset>("UI/Ladang/" + name).bytes); var p = t.GetPixels32(); Object.Destroy(t); return p; }

    /// <param name="rects">The batches in pixels, y downwards.</param>
    public static Texture2D Make(List<Rect> rects)
    {
        string key = ""; foreach (var r in rects) key += $"{r.x:0},{r.y:0},{r.width:0},{r.height:0};"; if (made != null && key == madeFor) return made;
        Color32[] soil = Read("Tanah"), grass = Read("Rumput"), bits = Read("Hiasan"); var all = new Color32[W * H];
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            int at = (H - 1 - y) * W + x; float d = 1e6f; foreach (var r in rects) { float dx = Mathf.Max(r.xMin - x, x - r.xMax, 0f), dy = Mathf.Max(r.yMin - y, y - r.yMax, 0f), e = dx * dx + dy * dy; if (e < d) d = e; }
            if (d <= 1f) { all[at] = soil[at]; continue; } if (d > 3600f) { all[at] = grass[at]; continue; }
            // Grass reaches over the earth in tufts, fine ones on coarse ones.
            d = Mathf.Sqrt(d); float edge = 10f + 22f * Mathf.PerlinNoise(x * .021f + 7f, y * .021f) + 11f * Mathf.PerlinNoise(x * .11f, y * .11f + 3f) + 7f * Mathf.PerlinNoise(x * .34f + 9f, y * .22f), over = edge - d;
            if (over > 1f) { float dark = Mathf.Clamp01(1f - over / 9f) * .36f; var c = soil[at]; all[at] = new Color32((byte)(c.r * (1f - dark)), (byte)(c.g * (1f - dark)), (byte)(c.b * (1f - dark)), 255); }
            else { float mix = Mathf.Clamp01(1f - over); var c = Color32.Lerp(soil[at], grass[at], mix); float shade = 1f - .12f * Mathf.Clamp01(1f + over / 12f); all[at] = new Color32((byte)(c.r * shade), (byte)(c.g * shade), (byte)(c.b * shade), 255); }
        }
        var random = new System.Random(23); float F(float a, float b) => a + (float)random.NextDouble() * (b - a);
        void Stamp(int kind, float cx, float cy, bool flip)
        {
            int left = Mathf.RoundToInt(cx) - Cell / 2, top = Mathf.RoundToInt(cy) - Cell / 2; for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++)
            { int px = left + x, py = top + y; if (px < 0 || py < 0 || px >= W || py >= H) continue; var c = bits[(Cell - 1 - y) * Cell * 8 + kind * Cell + (flip ? Cell - 1 - x : x)]; if (c.a == 0) continue; int at = (H - 1 - py) * W + px; var mix = Color32.Lerp(all[at], c, c.a / 255f); mix.a = 255; all[at] = mix; }
        }
        // Tufts along the edge of the grass.
        foreach (var r in rects) for (float s = 0f; s < (r.width + r.height) * 2f; s += F(34f, 92f))
        {
            float t = s; Vector2 p, o; if (t < r.width) { p = new Vector2(r.xMin + t, r.yMin); o = Vector2.down; } else if ((t -= r.width) < r.height) { p = new Vector2(r.xMax, r.yMin + t); o = Vector2.right; } else if ((t -= r.height) < r.width) { p = new Vector2(r.xMax - t, r.yMax); o = Vector2.up; } else { p = new Vector2(r.xMin, r.yMax - (t - r.width)); o = Vector2.left; }
            p += o * F(27f, 40f); bool inside = false; foreach (var q in rects) if (p.x > q.xMin - 22f && p.x < q.xMax + 22f && p.y > q.yMin - 22f && p.y < q.yMax + 22f) inside = true; if (!inside) Stamp(F(0f, 1f) < .6f ? 7 : 6, p.x, p.y - 12f, F(0f, 1f) < .5f);
        }
        // A few weeds and pebbles in every batch, away from the label in the middle.
        foreach (var r in rects)
        {
            int n = Mathf.RoundToInt(r.width * r.height / 7200f); var used = new List<Vector2>(); for (int i = 0; i < n; i++) for (int go = 0; go < 12; go++)
            {
                Vector2 p = new(F(r.xMin + 34f, r.xMax - 34f), F(r.yMin + 30f, r.yMax - 28f)); if (Mathf.Abs(p.x - r.center.x) < 150f && Mathf.Abs(p.y - r.center.y) < 66f || used.Exists(u => (u - p).sqrMagnitude < 2900f)) continue;
                used.Add(p); Stamp(F(0f, 1f) < .24f ? random.Next(4, 6) : F(0f, 1f) < .12f ? 3 : random.Next(3), p.x, p.y, F(0f, 1f) < .5f); break;
            }
        }
        if (made == null) made = new Texture2D(W, H, TextureFormat.RGB24, false) { name = "Soil Station Fields", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave }; made.SetPixels32(all); made.Apply(false); madeFor = key; return made;
    }
}
