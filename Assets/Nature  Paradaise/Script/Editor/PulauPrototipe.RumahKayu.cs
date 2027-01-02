using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The player's wooden house in five levels, after the pictures of the designer: honey boards, thick amber timber, a hipped
// roof of dark green clay tiles, teal door, a deck with low sturdy rails. Lv.2 a wider deck and a wood shed, Lv.3 a second floor, Lv.4 a balcony,
// Lv.5 a side wing, a roof all round and a balcony along the whole front. The door always stands at x = 0, the front looks to -z.
// "request-rumah" in Temp/WaterPreview makes the five models and takes pictures of them, without building the island.
internal static partial class PulauPrototipe
{
    const float HomeFront = -.6f, HomeFoot = -.44f;

    sealed partial class Craft
    {
        public readonly List<int> lamp = new();
        static Side FrontOf(float z) => new(new Vector3(0f, 0f, z), Vector3.right, Vector3.back);
        void Spread(List<int> list, Vector3 n, int tone, params Vector3[] ring) { int f = at.Count; foreach (var p in ring) Dot(p, tone, .2f); for (int i = 1; i + 1 < ring.Length; i++) Tri(list, f, f + i, f + i + 1, n); }
        public void Bar(float x0, float x1, float y0, float y1, float z0, float z1, int tone, float v = .3f) => Box(new Vector3(x0 + x1, y0 + y1, z0 + z1) * .5f, Vector3.right * (x1 - x0) * .5f, Vector3.up * (y1 - y0) * .5f, Vector3.forward * (z1 - z0) * .5f, tone, v);

        // ---- Walls ----

        void Boards(Side s, float a, float b, float y0, float y1)
        {
            int rows = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / .31f)); grain = 6f;
            for (int r = 0; r < rows; r++)
            {
                float y = Mathf.Lerp(y0, y1, r / (float)rows), t = Mathf.Lerp(y0, y1, (r + 1f) / rows), v = .2f + .1f * R(), deep = r == rows - 1 ? .2f : 0f; own = R();
                Face(s.n, Tone.Honey, (s.At(a, y + .012f, .05f), v + .02f), (s.At(b, y + .012f, .05f), v + .02f), (s.At(b, t, .03f), v + .1f + deep), (s.At(a, t, .03f), v + .1f + deep)); Face(-s.u, Tone.Honey, (s.At(a, y + .012f, .05f), .8f), (s.At(b, y + .012f, .05f), .8f), (s.At(b, y + .012f, 0f), .9f), (s.At(a, y + .012f, 0f), .9f)); Face(s.n, Tone.Honey, (s.At(a, y - .01f, .02f), .85f), (s.At(b, y - .01f, .02f), .85f), (s.At(b, y + .014f, .02f), .85f), (s.At(a, y + .014f, .02f), .85f));
            }
            grain = own = -1f;
        }
        public void Storey(float x0, float x1, float z0, float z1, float y0, float y1, params float[] posts)
        {
            Side f = FrontOf(z0), b = new(new Vector3(0f, 0f, z1), Vector3.left, Vector3.forward), l = new(new Vector3(x0, 0f, 0f), Vector3.back, Vector3.left), r = new(new Vector3(x1, 0f, 0f), Vector3.forward, Vector3.right);
            foreach (var (s, p, q) in new[] { (f, x0, x1), (b, -x1, -x0), (l, -z1, -z0), (r, z0, z1) }) { Boards(s, p, q, y0, y1); Beam(s.At(p - .1f, y1 - .1f, .07f), s.At(q + .1f, y1 - .1f, .07f), .22f, .2f, s.n, Tone.Amber); Beam(s.At(p - .1f, y0 + .07f, .07f), s.At(q + .1f, y0 + .07f, .07f), .18f, .18f, s.n, Tone.Amber, .36f); }
            foreach (float x in new[] { x0, x1 }) foreach (float z in new[] { z0, z1 }) Beam(new Vector3(x, y0, z), new Vector3(x, y1, z), .34f, .34f, z == z0 ? Vector3.back : Vector3.forward, Tone.Amber); foreach (float x in posts) Beam(f.At(x, y0, .1f), f.At(x, y1, .1f), .3f, .26f, f.n, Tone.Amber);
        }
        /// <summary>A plain framed window; slide = a boarded shutter that is pushed to the left, in metres.</summary>
        public void Lattice(Side s, float x, float y, float w, float h, int cols, int rows, float slide = 0f)
        {
            float a = x - w * .5f, b = x + w * .5f, g = a + slide; Spread(glass, s.n, Tone.Sky, s.At(a, y, .07f), s.At(b, y, .07f), s.At(b, y + h, .07f), s.At(a, y + h, .07f));
            for (int i = 1; i < cols; i++) { float q = Mathf.Lerp(g, b, i / (float)cols); Beam(s.At(q, y, .1f), s.At(q, y + h, .1f), .075f, .08f, s.n, Tone.Amber); } for (int i = 1; i < rows; i++) Beam(s.At(g, y + h * i / rows, .1f), s.At(b, y + h * i / rows, .1f), .075f, .08f, s.n, Tone.Amber);
            foreach (float q in new[] { a - .07f, b + .07f }) Beam(s.At(q, y - .05f, .12f), s.At(q, y + h + .05f, .12f), .17f, .18f, s.n, Tone.Amber, .26f); Beam(s.At(a - .24f, y + h + .09f, .14f), s.At(b + .24f, y + h + .09f, .14f), .19f, .24f, s.n, Tone.Amber, .2f); Beam(s.At(a - .24f, y - .09f, .15f), s.At(b + .24f, y - .09f, .15f), .15f, .28f, s.n, Tone.Amber, .2f);
            if (slide <= 0f) return; int n = Mathf.RoundToInt((slide + .2f) / .2f); for (int i = 0; i < n; i++) { float q = a - .2f + (i + .5f) / n * (slide + .2f); Beam(s.At(q, y - .02f, .24f), s.At(q, y + h + .02f, .24f), (slide + .2f) / n - .012f, .08f, s.n, Tone.Amber, .22f + .1f * R()); }
            foreach (float q in new[] { y + .1f, y + h - .1f }) Beam(s.At(a - .22f, q, .29f), s.At(g + .02f, q, .29f), .13f, .05f, s.n, Tone.Amber, .2f); Beam(s.At(a - .3f, y + h + .12f, .3f), s.At(g + .1f, y + h + .12f, .3f), .1f, .1f, s.n, Tone.Umber, .3f); Beam(s.At(g - .1f, y + h * .2f, .31f), s.At(g - .1f, y + h * .42f, .31f), .07f, .06f, s.n, Tone.Umber, .5f);
        }
        public void Entrance(Side s, float x, float y, float w, float h, bool mat)
        {
            int n = 5; for (int i = 0; i < n; i++) { float a = x + (i / (float)n - .5f) * w, b = x + ((i + 1f) / n - .5f) * w, v = .24f + .12f * R(); grain = .8f; own = R(); Face(s.n, Tone.Teal, (s.At(a + .01f, y, .08f), v + .14f), (s.At(b - .01f, y, .08f), v + .14f), (s.At(b - .01f, y + h, .08f), v), (s.At(a + .01f, y + h, .08f), v)); grain = own = -1f; }
            Face(s.n, Tone.Teal, (s.At(x - w * .5f, y, .06f), .95f), (s.At(x + w * .5f, y, .06f), .95f), (s.At(x + w * .5f, y + h, .06f), .95f), (s.At(x - w * .5f, y + h, .06f), .95f)); foreach (int k in new[] { -1, 1 }) Beam(s.At(x + k * (w * .5f + .09f), y, .13f), s.At(x + k * (w * .5f + .09f), y + h + .05f, .13f), .2f, .22f, s.n, Tone.Amber, .26f);
            Beam(s.At(x - w * .5f - .25f, y + h + .1f, .15f), s.At(x + w * .5f + .25f, y + h + .1f, .15f), .22f, .26f, s.n, Tone.Amber, .2f); Beam(s.At(x + w * .33f, y + h * .4f, .13f), s.At(x + w * .33f, y + h * .58f, .13f), .07f, .07f, s.n, Tone.Iron, .4f);
            if (mat) { Vector3 o = s.At(x + .05f, y + .025f, .72f); Box(o, s.r * .68f, Vector3.up * .025f, s.n * .24f, Tone.Teal, .12f); }
        }

        // ---- Roofs of clay tiles ----

        /// <summary>Clay tiles over a bent surface: p(a, v) = the point a metres along the eaves and v metres up the slope. Every tile is a
        /// piece of its own: a round cover beside a shallow trough, a thick lip, laid a little unevenly.</summary>
        void Tiles(System.Func<float, float, Vector3> p, float wide, float run, Vector3 facing, System.Func<float, float> from = null, System.Func<float, float> to = null)
        {
            from ??= _ => 0f; to ??= _ => wide;
            int rows = Mathf.Max(1, Mathf.RoundToInt(run / .46f)), cols = Mathf.Max(1, Mathf.RoundToInt(wide / .35f)); float[] across = { 0f, .1f, .24f, .38f, .52f, .62f, .8f, 1f }, high = { .018f, .07f, .108f, .108f, .07f, .018f, -.012f, .018f }; int m = across.Length;
            Vector3 Up(float x, float v) { Vector3 n = Vector3.Cross(p(x + .05f, v) - p(x - .05f, v), p(x, v + .05f) - p(x, v - .05f)).normalized; return Vector3.Dot(n, facing) < 0f ? -n : n; }
            for (int r = 0; r < rows; r++)
            {
                float v0 = run * r / rows, v1 = run * (r + 1f) / rows; grain = 0f; Vector3 q = Up(wide * .5f, v0); Face(q, Tone.Moss, (p(from(v0), v0) - q * .02f, .97f), (p(to(v0), v0) - q * .02f, .97f), (p(to(v1), v1) - q * .02f, .97f), (p(from(v1), v1) - q * .02f, .97f));
                for (int k = 0; k < cols; k++)
                {
                    float l0 = from(v0), r0 = to(v0), l1 = from(v1), r1 = to(v1); if (wide * (k + 1f) / cols <= l0 + .01f || wide * k / cols >= r0 - .01f) continue;
                    float x0 = wide * k / cols, w = wide / cols, slip = -.055f + (R() - .5f) * .028f, side = (R() - .5f) * .01f, lift = .05f + .012f * R(), roll = (R() - .5f) * .014f, shade = .2f + .14f * R(); Vector3 n = Up(x0 + w * .5f, v0); var low = new Vector3[m]; var top = new Vector3[m]; var lip = new Vector3[m];
                    for (int i = 0; i < m; i++) { float x = x0 + side + across[i] * w; low[i] = p(Mathf.Clamp(x, l0, r0), v0 + slip) + n * (high[i] + lift + roll * (across[i] - .5f)); top[i] = p(Mathf.Clamp(x, l1, r1), Mathf.Min(run, v1 + .035f)) + n * (high[i] * .88f + .004f); lip[i] = low[i] - n * .042f; }
                    grain = 7f; own = R(); Band(low, top, Tone.Moss, shade - .12f, shade + .26f, i => n); Band(lip, low, Tone.Moss, .78f, .4f, i => p(x0, v0) - p(x0, v0 + .1f)); grain = own = -1f;
                }
            }
        }
        /// <summary>Half-round tiles in a bed of mortar along a line: a ridge or the edge of a gable.</summary>
        void Caps(IList<Vector3> line, float r = .17f)
        {
            float all = 0f; for (int i = 1; i < line.Count; i++) all += (line[i] - line[i - 1]).magnitude; Vector3 On(float d) { for (int i = 1; i < line.Count; i++) { float s = (line[i] - line[i - 1]).magnitude; if (d <= s || i == line.Count - 1) return Vector3.LerpUnclamped(line[i - 1], line[i], d / s); d -= s; } return line[^1]; } int n = Mathf.Max(1, Mathf.RoundToInt(all / .42f));
            for (int i = 0; i < n; i++)
            {
                Vector3 a = On(all * i / n), b = On(all * (i + 1.12f) / n), way = (b - a).normalized, side = Vector3.Cross(Vector3.up, way).normalized, up = Vector3.Cross(way, side).normalized; if (up.y < 0f) up = -up; float turn = (R() - .5f) * .08f; Vector3[] Arc(Vector3 c, float g) => Enumerable.Range(0, 8).Select(k => { float t = Mathf.Lerp(-.15f, Mathf.PI + .15f, k / 7f) + turn; return c + side * Mathf.Cos(t) * r * g + up * (Mathf.Sin(t) * r * g * .92f + .03f); }).ToArray();
                var x = Arc(a, 1.13f); var y = Arc(b, .95f); var z = Arc(a, .96f); float v = .12f + .12f * R(); grain = 7f; own = R(); Band(x, y, Tone.Moss, v, v + .24f, k => (x[k] + x[k + 1]) * .5f - a); Band(z, x, Tone.Moss, .8f, .5f, k => -way); if (i == n - 1) { Face(way, Tone.Moss, y.Select(c => (c, .55f)).ToArray()); } grain = own = -1f;
            }
        }
        /// <summary>A hipped roof with a straight level ridge over a rectangle of eaves, as in the pictures.</summary>
        public void Hip(float x0, float x1, float z0, float z1, float y, float slope, bool eaves = true)
        {
            float w = x1 - x0, d = z1 - z0, half = d * .5f, k = Mathf.Sqrt(1f + slope * slope), run = half * k, top = y + half * slope, z = (z0 + z1) * .5f;
            void Side_(Vector3 o, Vector3 u, Vector3 up, float wide) => Tiles((a, v) => o + u * a + up * v, wide, run, Vector3.up, v => Mathf.Max(0f, v) / k, v => wide - Mathf.Max(0f, v) / k);
            Side_(new Vector3(x0, y, z0), Vector3.right, new Vector3(0f, slope, 1f) / k, w); Side_(new Vector3(x1, y, z1), Vector3.left, new Vector3(0f, slope, -1f) / k, w); Side_(new Vector3(x0, y, z1), Vector3.back, new Vector3(1f, slope, 0f) / k, d); Side_(new Vector3(x1, y, z0), Vector3.forward, new Vector3(-1f, slope, 0f) / k, d);
            Vector3 e = new(x0 + half, top + .09f, z), g = new(x1 - half, top + .09f, z); foreach (var (c, q) in new[] { (new Vector3(x0, y + .08f, z0), e), (new Vector3(x0, y + .08f, z1), e), (new Vector3(x1, y + .08f, z0), g), (new Vector3(x1, y + .08f, z1), g) }) Caps(new[] { c, q }, .16f); Caps(new[] { e + Vector3.left * .12f, g + Vector3.right * .12f }, .2f);
            if (!eaves) return; float i = .09f, h = y - .1f; foreach (var (a, b, o) in new[] { (new Vector3(x0 + i, h, z0 + i), new Vector3(x1 - i, h, z0 + i), Vector3.back), (new Vector3(x0 + i, h, z1 - i), new Vector3(x1 - i, h, z1 - i), Vector3.forward), (new Vector3(x0 + i, h, z0 + i), new Vector3(x0 + i, h, z1 - i), Vector3.left), (new Vector3(x1 - i, h, z0 + i), new Vector3(x1 - i, h, z1 - i), Vector3.right) }) Beam(a, b, .2f, .11f, o, Tone.Amber, .24f);
            Face(Vector3.down, Tone.Amber, (new Vector3(x0 + i, h - .04f, z0 + i), .75f), (new Vector3(x1 - i, h - .04f, z0 + i), .75f), (new Vector3(x1 - i, h - .04f, z1 - i), .75f), (new Vector3(x0 + i, h - .04f, z1 - i), .75f));
        }
        /// <summary>The upper step of a roof in two steps, on the same slope.</summary>
        public void Crown(float x0, float x1, float z0, float z1, float y, float slope, float inset) => Hip(x0 + inset, x1 - inset, z0 + inset, z1 - inset, y + inset * slope + .15f, slope, false);

        /// <summary>A roof with one slope, falling from x = high to x = low.</summary>
        public void Lean(float high, float low, float yHigh, float yLow, float z0, float z1)
        {
            Vector3 a = new(high, yHigh, z0), b = new(low, yLow, z0), up = a - b; float run = up.magnitude, d = z1 - z0; up /= run; Vector3 n = Vector3.Cross(up, Vector3.forward).normalized; if (n.y < 0f) n = -n; Tiles((x, v) => b + Vector3.forward * x + up * v, d, run, n);
            Caps(new[] { new Vector3(high, yHigh + .09f, z0 - .05f), new Vector3(high, yHigh + .09f, z1) }); Caps(new[] { b + n * .07f + Vector3.forward * .03f, a + n * .07f + Vector3.forward * .03f }, .12f); Beam(a - n * .1f - up * .02f, b - n * .1f - up * .1f, .28f, .16f, Vector3.back, Tone.Amber, .2f); Beam(b - n * .08f, new Vector3(low, yLow, z1) - n * .08f, .18f, .1f, new Vector3(low - high, 0f, 0f).normalized, Tone.Amber, .24f);
            Face(-n, Tone.Amber, (a - n * .05f, .75f), (b - n * .05f, .75f), (new Vector3(low, yLow, z1) - n * .05f, .8f), (new Vector3(high, yHigh, z1) - n * .05f, .8f));
        }

        // ---- Deck, rails, wood, lights, green ----

        public void Terrace(float x0, float x1, float reach, float step0, float step1)
        {
            float z1 = HomeFront, z0 = z1 - reach; int n = Mathf.RoundToInt(reach / .25f); Bar(x0 + .03f, x1 - .03f, -.12f, -.05f, z0 + .03f, z1, Tone.Umber, .8f); grain = 6f; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(z0, z1, i / (float)n), b = Mathf.Lerp(z0, z1, (i + 1f) / n), cut = Mathf.Lerp(x0, x1, .3f + .4f * R()); Bar(x0, cut - .008f, -.1f, 0f, a + .01f, b - .01f, Tone.Board, .27f + .05f * R()); Bar(cut + .008f, x1, -.1f, 0f, a + .01f, b - .01f, Tone.Board, .27f + .05f * R()); foreach (float e in new[] { x0 + .1f, cut - .08f, cut + .08f, x1 - .1f }) Face(Vector3.up, Tone.Iron, (new Vector3(e - .014f, .003f, (a + b) * .5f - .014f), .3f), (new Vector3(e + .014f, .003f, (a + b) * .5f - .014f), .3f), (new Vector3(e + .014f, .003f, (a + b) * .5f + .014f), .3f), (new Vector3(e - .014f, .003f, (a + b) * .5f + .014f), .3f)); }
            Beam(new Vector3(x0 - .05f, -.12f, z0 - .02f), new Vector3(x1 + .05f, -.12f, z0 - .02f), .22f, .12f, Vector3.back, Tone.Board, .22f); foreach (var (x, o) in new[] { (x0, Vector3.left), (x1, Vector3.right) }) { Beam(new Vector3(x, -.12f, z0), new Vector3(x, -.12f, z1), .22f, .12f, o, Tone.Board, .22f); } Bar(x0 + .04f, x1 - .04f, HomeFoot - .12f, -.2f, z0 + .05f, z0 + .12f, Tone.Umber, .5f); foreach (float x in new[] { x0 + .05f, x1 - .11f }) Bar(x, x + .06f, HomeFoot - .12f, -.2f, z0 + .05f, z1, Tone.Umber, .5f);
            for (int i = 0; i < 3; i++) { float z = z0 - .3f * i, y = -.13f - .14f * i; Bar(step0, step1, y - .06f, y, z - .36f, z + .02f, Tone.Board, .22f); Bar(step0 + .03f, step1 - .03f, Mathf.Min(y - .07f, HomeFoot - .1f), y - .06f, z - .3f, z + .02f, Tone.Board, .5f); } grain = -1f;
        }
        public void Rail(Vector3 a, Vector3 b, Vector3 out_, bool first = true, bool last = true)
        {
            float len = (b - a).magnitude; void Post(Vector3 p) { Beam(p, p + Vector3.up * .78f, .26f, .26f, out_, Tone.Umber, .26f); Box(p + Vector3.up * .8f, Vector3.right * .16f, Vector3.up * .035f, Vector3.forward * .16f, Tone.Umber, .14f); } if (first) Post(a); if (last) Post(b);
            foreach (var (y, h) in new[] { (.64f, .15f), (.3f, .13f) }) Beam(a + Vector3.up * y, b + Vector3.up * y, h, .13f, out_, Tone.Umber, .2f); int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.1f)); for (int i = 1; i < n; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)n); Beam(p, p + Vector3.up * .58f, .17f, .15f, out_, Tone.Umber, .34f); }
        }
        public void Baluster(Vector3 a, Vector3 b, Vector3 out_, params float[] posts)
        {
            float len = (b - a).magnitude; Beam(a + Vector3.up * .74f, b + Vector3.up * .74f, .13f, .2f, out_, Tone.Amber, .16f); Beam(a + Vector3.up * .12f, b + Vector3.up * .12f, .1f, .12f, out_, Tone.Amber, .3f); int n = Mathf.RoundToInt(len / .3f); for (int i = 1; i < n; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)n); Beam(p + Vector3.up * .12f, p + Vector3.up * .7f, .085f, .07f, out_, Tone.Amber, .34f); } foreach (float t in posts) { Vector3 p = Vector3.Lerp(a, b, t); Beam(p, p + Vector3.up * .92f, .22f, .22f, out_, Tone.Amber, .24f); }
        }
        public void Log(Vector3 a, Vector3 b, float r)
        {
            Vector3 way = (b - a).normalized, s = Vector3.Cross(Vector3.up, way).normalized, u = Vector3.Cross(way, s); Vector3[] Ring(Vector3 c, float g) => Enumerable.Range(0, 10).Select(i => { float t = i % 9 * Mathf.PI * 2f / 9f; return c + (s * Mathf.Cos(t) + u * Mathf.Sin(t)) * r * g; }).ToArray();
            var p = Ring(a, 1f); var q = Ring(b, 1f); Band(p, q, Tone.Timber, .3f, .4f, i => p[i] + p[i + 1] - a * 2f); foreach (var (g, tone, d) in new[] { (1f, Tone.Umber, 0f), (.86f, Tone.Honey, .008f), (.5f, Tone.Amber, .014f), (.38f, Tone.Honey, .02f) }) Face(-way, tone, Ring(a - way * d, g).Take(9).Select(x => (x, .2f)).ToArray());
        }
        /// <summary>Firewood on a low rack.</summary>
        public void Firewood(float x, float z, float y = 0f) { foreach (int k in new[] { -1, 1 }) { Beam(new Vector3(x + k * .5f, y, z - .3f), new Vector3(x + k * .5f, y + .3f, z - .3f), .13f, .13f, Vector3.back, Tone.Amber); Beam(new Vector3(x - .66f, y + .3f, z + k * .3f), new Vector3(x + .66f, y + .3f, z + k * .3f), .1f, .1f, Vector3.back, Tone.Amber); } for (int row = 0; row < 3; row++) for (int i = 0; i < 4 - row; i++) Log(new Vector3(x + (i - (3 - row) * .5f) * .32f, y + .5f + row * .275f, z - .48f - .05f * R()), new Vector3(x + (i - (3 - row) * .5f) * .32f, y + .5f + row * .275f, z + .45f), .155f); }
        /// <summary>A brace that bends from a post to a beam.</summary>
        public void Brace(Vector3 post, Vector3 beam) { Vector3 mid = (post + beam) * .5f + new Vector3((post.x - beam.x) * .07f, (beam.y - post.y) * .07f, 0f); Beam(post, mid, .14f, .14f, Vector3.back, Tone.Amber); Beam(mid, beam, .14f, .14f, Vector3.back, Tone.Amber); }
        void Lantern(Vector3 p, float g)
        {
            float w = .1f * g, h = .27f * g; for (int k = 0; k < 4; k++) { Vector3 n = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.back, r = Vector3.Cross(n, Vector3.up); Spread(lamp, n, Tone.Lit, p + n * w - r * w, p + n * w + r * w, p + n * w * 1.2f + r * w * 1.2f + Vector3.up * h, p + n * w * 1.2f - r * w * 1.2f + Vector3.up * h); Vector3 e = n * w + r * w; Beam(p + e, p + e * 1.2f + Vector3.up * h, .035f * g, .035f * g, n, Tone.Iron, .4f); }
            Box(p, Vector3.right * w * 1.25f, Vector3.up * .025f * g, Vector3.forward * w * 1.25f, Tone.Iron); Round(p + Vector3.up * h, Tone.Iron, 8, .19f * g, 0f, .17f * g, .04f * g, .07f * g, .13f * g, .035f * g, .17f * g, .001f, .2f * g);
        }
        public void WallLamp(Side s, float x, float y) { Beam(s.At(x, y + .38f, .05f), s.At(x, y + .38f, .25f), .05f, .05f, Vector3.up, Tone.Iron); Box(s.At(x, y + .34f, .05f), s.r * .06f, Vector3.up * .12f, s.n * .03f, Tone.Iron); Lantern(s.At(x, y, .25f), .95f); }
        public void PostLamp(Vector3 p) { Box(p + Vector3.up * .06f, Vector3.right * .17f, Vector3.up * .06f, Vector3.forward * .17f, Tone.Amber); Beam(p, p + Vector3.up * .42f, .17f, .17f, Vector3.back, Tone.Amber); Box(p + Vector3.up * .44f, Vector3.right * .2f, Vector3.up * .035f, Vector3.forward * .2f, Tone.Amber, .16f); Lantern(p + Vector3.up * .5f, 1.45f); }
        public void FlowerBox(Vector3 p, float w) { Box(p, Vector3.right * w * .5f, Vector3.up * .12f, Vector3.forward * .13f, Tone.Amber, .3f); for (int i = 0; i < 9; i++) { float x = (i / 8f - .5f) * w; Ball(p + new Vector3(x, .15f + .05f * R(), -.05f * R()), .13f + .03f * R(), i % 2 == 0 ? Tone.Leaf : Tone.Leaf2); if (i % 2 == 0) { Ball(p + new Vector3(x + .04f, .3f + .04f * R(), -.1f), .075f, Tone.Yellow, 5, .7f); Ball(p + new Vector3(x, -.1f - .18f * R(), -.17f), .075f, Tone.Leaf2, 5); } } }
        public void Pot(Vector3 p) { Round(p, Tone.Timber, 10, .17f, 0f, .24f, .16f, .25f, .3f, .22f, .36f, .18f, .36f, .17f, .3f); for (int i = 0; i < 9; i++) { float a = i * .7f, l = .55f + .2f * R(); Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), s = Vector3.Cross(Vector3.up, d) * .09f, b = p + Vector3.up * .32f, m = b + d * .2f * l + Vector3.up * .55f * l, e = b + d * .5f * l + Vector3.up * .72f * l; Face(Vector3.up - d, i % 2 == 0 ? Tone.Leaf : Tone.Leaf2, (b, .5f), (m - s, .25f), (e, .1f), (m + s, .25f)); Face(d - Vector3.up, Tone.Leaf, (b, .6f), (m - s, .45f), (e, .3f), (m + s, .45f)); } }
        public void LowHedge(float x0, float x1, float z) { for (float x = x0 + .2f; x < x1 - .1f; x += .25f) for (int k = 0; k < 3; k++) Ball(new Vector3(x + .08f * R(), HomeFoot + .18f + (k == 1 ? .2f : 0f) + .05f * R(), z + (k - 1) * .2f), .27f + .05f * R(), R() < .5f ? Tone.Leaf : Tone.Leaf2); for (float x = x0 + .5f; x < x1; x += 1.3f) Ball(new Vector3(x + R() * .4f, HomeFoot + .32f, z - .42f), .07f, Tone.Yellow, 5, .7f); }
        public void StoneStack(float x, float z, float y0, float y1)
        {
            int n = Mathf.RoundToInt((y1 - y0) / .3f); for (int i = 0; i < n; i++) { float y = Mathf.Lerp(y0, y1, i / (float)n), t = Mathf.Lerp(y0, y1, (i + 1f) / n) - .02f, cut = (i % 2 == 0 ? -.12f : .14f) + .06f * R(), g = .44f; Bar(x - g, x + cut - .012f, y, t, z - g, z + g, Tone.Stone, .16f + .14f * R()); Bar(x + cut + .012f, x + g, y, t, z - g, z + g, Tone.Stone, .16f + .14f * R()); Bar(x - g + .03f, x + g - .03f, y, t + .03f, z - g + .03f, z + g - .03f, Tone.Stone2, .75f); }
            Bar(x - .54f, x + .54f, y1, y1 + .2f, z - .54f, z + .54f, Tone.Stone, .14f); Bar(x - .3f, x + .3f, y1 + .19f, y1 + .206f, z - .3f, z + .3f, Tone.Iron, .8f);
        }
    }

    static readonly Vector2 HouseCounter = new(899, 575);
    /// <summary>Where the house is enlarged and furniture is bought: in front of the door of the building shop.</summary>
    static void HouseCounterPlace(Transform root, StringBuilder log)
    {
        var go = new GameObject("Toko Rumah dan Interior"); go.transform.SetParent(root, false); go.transform.position = InWorld(HouseCounter, High(HouseCounter) + .4f); var shop = go.AddComponent<HouseShop>();
        for (int level = 1; level <= 5; level++)
        {
            log.AppendLine($"potret rumah Lv.{level}: {Portrait($"{Home}/Gaya_Pemain{level}.prefab", level)}"); string path = $"{Home}/Potret_Rumah_{level}.png"; File.Copy(Path.Combine(Folder, $"rumah_{level}_depan.png"), path, true); AssetDatabase.ImportAsset(path); shop.pictures.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        }
        log.AppendLine("toko rumah: " + go.transform.position);
    }

    static string RaiseTimber(int level)
    {
        if (homePaint == null) HomePaint(); var c = new Craft(level * 101 + 9); const float F = HomeFront; var root = new GameObject("Gaya_Pemain" + level); var wall = new Side(new Vector3(0f, 0f, F), Vector3.right, Vector3.back);
        void Stop(float x0, float x1, float y0, float y1, float z0, float z1) { var b = root.AddComponent<BoxCollider>(); b.center = new Vector3(x0 + x1, y0 + y1, z0 + z1) * .5f; b.size = new Vector3(x1 - x0, y1 - y0, z1 - z0); }
        // Width of the body and the deck, how far the deck reaches, the gap in the rail.
        var (left, right, back, deck0, deck1, reach) = level switch { 1 => (-5.2f, 2.6f, 4.2f, -5.5f, 3.2f, 2.1f), 2 => (-5.2f, 2.6f, 4.2f, -7.5f, 3.5f, 2.4f), 3 => (-5.2f, 2.9f, 4.7f, -7.4f, 3.6f, 2.2f), 4 => (-6.4f, 3.7f, 5.2f, -7.3f, 4.6f, 2.5f), _ => (-6.7f, 5.3f, 5.4f, -7.5f, 6.1f, 2.3f) };
        float gap0 = -2f, gap1 = 1.75f, edge = F - reach + .16f; c.Bar(left - .05f, right + .05f, HomeFoot - .12f, .02f, F + .02f, back + .05f, Tone.Umber, .5f); c.Terrace(deck0, deck1, reach, gap0 + .2f, gap1 - .2f);
        c.Entrance(wall, 0f, 0f, 1.12f, 2f, true);
        if (level != 5) { foreach (var (a, b) in new[] { (deck0 + .15f, gap0), (gap1, deck1 - .15f) }) c.Rail(new Vector3(a, 0f, edge), new Vector3(b, 0f, edge), Vector3.back); foreach (var (x, o) in new[] { (deck0 + .15f, Vector3.left), (deck1 - .15f, Vector3.right) }) c.Rail(new Vector3(x, 0f, edge), new Vector3(x, 0f, F - .15f), o, false); }
        if (level <= 2)
        {
            const float top = 2.62f; c.Storey(left, right, F, back, 0f, top, -1.05f); c.Lattice(wall, -3.15f, .8f, 3.1f, 1.35f, 2, 2, 1.05f); c.Lattice(wall, 1.68f, 1.3f, .95f, .42f, 1, 1); c.Hip(left - .6f, right + .6f, F - .6f, back + .6f, top + .02f, .68f); c.Crown(left - .6f, right + .6f, F - .6f, back + .6f, top + .02f, .68f, 1.3f);
            // The little roof over the door.
            c.Lean(-1.35f, right + .7f, 3.45f, 2.3f, F - 1.5f, F + .9f); float z = F - 1.3f; c.Beam(new Vector3(-1.05f, 0f, z), new Vector3(-1.05f, 3.25f, z), .28f, .28f, Vector3.back, Tone.Amber); c.Beam(new Vector3(right, 0f, z), new Vector3(right, 2.36f, z), .28f, .28f, Vector3.back, Tone.Amber); c.Beam(new Vector3(-1f, 2.5f, z), new Vector3(1f, 2.76f, z), .15f, .15f, Vector3.back, Tone.Amber); c.Brace(new Vector3(right, 1.8f, z), new Vector3(right - .55f, 2.3f, z)); Stop(-1.2f, -.9f, 0f, 2f, z - .15f, z + .15f); Stop(right - .15f, right + .15f, 0f, 2f, z - .15f, z + .15f);
            c.StoneStack(-2.6f, 2.5f, 3.4f, 5.75f); 
        }
        if (level is 2 or 3)
        {
            // The wood shed on the left.
            float a = left - 1.95f; c.Bar(a, left, -.1f, 0f, F, F + 2.5f, Tone.Board, .3f); c.Lean(left + .05f, a - .4f, level == 2 ? 2.55f : 2.75f, 1.95f, F - .35f, F + 2.7f); foreach (float z in new[] { F + .1f, F + 2.4f }) c.Beam(new Vector3(a + .1f, HomeFoot, z), new Vector3(a + .1f, 2f, z), .26f, .26f, Vector3.back, Tone.Amber); c.Bar(a + .1f, left, 0f, 2f, F + 2.35f, F + 2.42f, Tone.Umber, .7f); c.Brace(new Vector3(a + .1f, 1.3f, F + .1f), new Vector3(a + .65f, 1.98f, F + .1f)); c.Brace(new Vector3(left - .1f, 1.3f, F + .1f), new Vector3(left - .6f, 2.15f, F + .1f)); c.Firewood(a + 1.02f, F + .95f); Stop(a - .05f, left, HomeFoot, 2.2f, F, F + 2.5f);
        }
        if (level == 3)
        {
            const float mid = 2.65f, top = 5.1f; c.Storey(left, right, F, back, 0f, mid, -1.05f); c.Storey(left, right, F, back, mid, top, -1.05f); c.Beam(new Vector3(left - .2f, mid, F - .12f), new Vector3(right + .2f, mid, F - .12f), .28f, .3f, Vector3.back, Tone.Amber, .2f); c.Lattice(wall, -3.15f, .8f, 3.1f, 1.3f, 2, 2, 1.05f); c.Lattice(wall, 1.85f, 1.3f, 1.05f, .42f, 1, 1); c.Lattice(wall, -3.1f, 3.35f, 2.6f, 1.25f, 2, 2); c.Lattice(wall, .95f, 3.35f, 2.4f, 1.25f, 2, 2);
            c.Beam(wall.At(-.95f, 2.5f, .22f), wall.At(right, 2.18f, .22f), .18f, .16f, Vector3.back, Tone.Amber); c.Brace(wall.At(right - .05f, 1.7f, .2f), wall.At(right - .5f, 2.2f, .2f)); c.Hip(left - .6f, right + .6f, F - .6f, back + .6f, top + .02f, .64f); c.StoneStack(-2.6f, 2.7f, 5.9f, 8.2f);
        }
        if (level == 4)
        {
            const float mid = 2.7f, top = 5.3f, up = 2.86f, out_ = F - 1.25f, b0 = -1.45f; float b1 = right + .1f; c.Storey(left, right, F, back, 0f, mid, -4.75f, -1.05f); c.Storey(left, right, F, back, mid, top, -1.4f); c.Beam(new Vector3(left - .2f, mid, F - .12f), new Vector3(b0, mid, F - .12f), .28f, .3f, Vector3.back, Tone.Amber, .2f);
            c.Face(Vector3.back, Tone.Umber, (wall.At(left + .25f, .05f, .065f), .7f), (wall.At(-4.95f, .05f, .065f), .7f), (wall.At(-4.95f, 2.3f, .065f), .85f), (wall.At(left + .25f, 2.3f, .065f), .85f)); c.Firewood(-5.58f, F - .55f); c.Brace(wall.At(left + .15f, 1.5f, .2f), wall.At(left + .65f, 2.25f, .2f)); c.Brace(wall.At(-4.9f, 1.5f, .2f), wall.At(-5.4f, 2.25f, .2f)); Stop(left, -4.8f, 0f, 1.4f, F - 1.1f, F);
            c.Lattice(wall, -2.9f, .8f, 2.7f, 1.3f, 2, 2, .9f); c.Lattice(wall, 2.25f, .8f, 1.7f, 1.3f, 2, 2); c.Lattice(wall, -3.9f, 3.35f, 2.7f, 1.3f, 3, 2); c.Lattice(wall, -.35f, 3.4f, 1.15f, 1.2f, 2, 2); c.Lattice(wall, 2.75f, 3.4f, 1.15f, 1.2f, 2, 2); c.Entrance(wall, 1.2f, up, 1.05f, 1.9f, false); c.WallLamp(wall, .43f, 4.1f); c.WallLamp(wall, 1.96f, 4.1f);
            for (int i = 0; i < 5; i++) c.Bar(b0, b1, up - .1f, up, Mathf.Lerp(out_, F, i / 5f) + .005f, Mathf.Lerp(out_, F, (i + 1f) / 5f) - .005f, Tone.Board, .26f); c.Beam(new Vector3(b0 - .08f, up - .15f, out_), new Vector3(b1 + .08f, up - .15f, out_), .28f, .16f, Vector3.back, Tone.Amber, .2f); foreach (var (x, o) in new[] { (b0, Vector3.left), (b1, Vector3.right) }) { c.Beam(new Vector3(x, up - .15f, out_), new Vector3(x, up - .15f, F), .28f, .16f, o, Tone.Amber, .2f); c.Baluster(new Vector3(x, up, out_ + .05f), new Vector3(x, up, F), o); }
            c.Baluster(new Vector3(b0, up, out_ + .05f), new Vector3(b1, up, out_ + .05f), Vector3.back, 0f, .34f, .67f, 1f); c.FlowerBox(new Vector3(2.9f, up + .78f, out_ - .1f), 1f); foreach (var (x, k) in new[] { (-1.2f, 1), (right - .1f, -1) }) { c.Beam(new Vector3(x, 0f, out_ + .1f), new Vector3(x, up - .2f, out_ + .1f), .28f, .28f, Vector3.back, Tone.Amber); c.Brace(new Vector3(x + k * .05f, 1.9f, out_ + .1f), new Vector3(x + k * .65f, up - .3f, out_ + .1f)); Stop(x - .15f, x + .15f, 0f, 2f, out_ - .05f, out_ + .25f); }
            c.Hip(left - .6f, right + .6f, F - .7f, back + .6f, top + .02f, .6f); c.Crown(left - .6f, right + .6f, F - .7f, back + .6f, top + .02f, .6f, 1.5f); c.StoneStack(-3.1f, 2.9f, 6.1f, 8.5f);
        }
        if (level == 5)
        {
            const float top = 2.7f, eaves = F - 1.45f, y = 2.85f, z2 = F + .3f, a = -5.3f, b = 2.5f, up = 3.5f, high = 5.95f; c.Storey(left, right, F, back, 0f, top, -4.75f, -1.05f, 3.1f); c.Hip(left - .75f, right + .75f, eaves, back + .6f, y, .42f);
            foreach (float x in new[] { deck0 + .3f, -4.4f, -1.2f, 3.1f, deck1 - .3f }) { float z = eaves + .25f; c.Beam(new Vector3(x, 0f, z), new Vector3(x, y - .12f, z), .28f, .28f, Vector3.back, Tone.Amber); foreach (int k in new[] { -1, 1 }) if ((x > deck0 + 1f || k > 0) && (x < deck1 - 1f || k < 0)) c.Brace(new Vector3(x + k * .05f, 2.05f, z), new Vector3(x + k * .6f, y - .2f, z)); Stop(x - .15f, x + .15f, 0f, 2f, z - .15f, z + .15f); } c.Beam(new Vector3(deck0 + .3f, y - .2f, eaves + .25f), new Vector3(deck1 - .3f, y - .2f, eaves + .25f), .2f, .2f, Vector3.back, Tone.Amber);
            c.Face(Vector3.back, Tone.Umber, (wall.At(left + .25f, .05f, .065f), .7f), (wall.At(-4.95f, .05f, .065f), .7f), (wall.At(-4.95f, 2.3f, .065f), .85f), (wall.At(left + .25f, 2.3f, .065f), .85f)); c.Firewood(-5.8f, F - .55f); Stop(left, -5f, 0f, 1.4f, F - 1.1f, F); c.Lattice(wall, -2.95f, .8f, 2.7f, 1.3f, 2, 2, .9f); c.Lattice(wall, 1.95f, 1.35f, 1.05f, .42f, 1, 1); c.Lattice(wall, 4.2f, .8f, 1.35f, 1.15f, 2, 2); c.WallLamp(wall, -.93f, 1.35f); c.WallLamp(wall, .95f, 1.35f); foreach (float x in new[] { deck0 + .3f, deck1 - .3f }) c.WallLamp(new Side(new Vector3(0f, 0f, eaves + .1f), Vector3.right, Vector3.back), x, 1.75f);
            // Second floor with a balcony along the whole front.
            var s2 = new Side(new Vector3(0f, 0f, z2), Vector3.right, Vector3.back); c.Storey(a, b, z2, back - .2f, 3.1f, high); float o = z2 - 1.1f; for (int i = 0; i < 4; i++) c.Bar(a - .1f, b + .1f, up - .1f, up, Mathf.Lerp(o, z2, i / 4f) + .005f, Mathf.Lerp(o, z2, (i + 1f) / 4f) - .005f, Tone.Board, .26f); c.Bar(a - .12f, b + .12f, up - .3f, up - .04f, o - .08f, o + .08f, Tone.Amber, .2f); foreach (float x in new[] { a - .08f, b + .08f }) c.Bar(x - .08f, x + .08f, up - .3f, up - .04f, o, z2, Tone.Amber, .2f);
            c.Baluster(new Vector3(a, up, o + .05f), new Vector3(b, up, o + .05f), Vector3.back, .27f, .6f); foreach (var (x, n) in new[] { (a, Vector3.left), (b, Vector3.right) }) { c.Baluster(new Vector3(x, up, o + .05f), new Vector3(x, up, z2), n); } foreach (float x in new[] { a, -.9f, b }) { c.Beam(new Vector3(x, up, o + .05f), new Vector3(x, high, o + .05f), .26f, .26f, Vector3.back, Tone.Amber); foreach (int k in new[] { -1, 1 }) if ((x > a || k > 0) && (x < b || k < 0)) c.Brace(new Vector3(x + k * .05f, high - .65f, o + .05f), new Vector3(x + k * .5f, high - .1f, o + .05f)); }
            c.Lattice(s2, -2.9f, 3.95f, 2.9f, 1.3f, 2, 2, .95f); c.Lattice(s2, .95f, 3.95f, 2f, 1.3f, 2, 2); c.WallLamp(s2, -4.75f, 4.55f); c.WallLamp(s2, -.45f, 4.55f); foreach (float x in new[] { -4.1f, -1.9f, 1f }) c.FlowerBox(new Vector3(x, up + .72f, o - .1f), .9f); c.Pot(new Vector3(a + .45f, up, z2 - .5f)); c.Pot(new Vector3(b - .4f, up, z2 - .5f)); c.Hip(a - .6f, b + .6f, o - .45f, back + .4f, high + .02f, .58f); c.StoneStack(-3.3f, 3.1f, 6.8f, 9.2f);
            foreach (var (p, q) in new[] { (deck0 + .15f, gap0), (gap1, deck1 - .15f) }) { c.Rail(new Vector3(p, 0f, edge), new Vector3(q, 0f, edge), Vector3.back); } foreach (var (x, n) in new[] { (deck0 + .15f, Vector3.left), (deck1 - .15f, Vector3.right) }) c.Rail(new Vector3(x, 0f, edge), new Vector3(x, 0f, F - .15f), n, false);
            float hedge = F - reach - .42f; c.LowHedge(deck0 - .2f, gap0 + .1f, hedge); c.LowHedge(gap1 - .1f, deck1 + .2f, hedge); foreach (float x in new[] { deck0 + 1.2f, gap0 - .9f, gap1 + .9f, deck1 - 1.1f }) c.PostLamp(new Vector3(x, HomeFoot - .02f, hedge - .42f)); Stop(deck0 - .3f, gap0 + .1f, HomeFoot, .3f, hedge - .5f, hedge + .35f); Stop(gap1 - .1f, deck1 + .3f, HomeFoot, .3f, hedge - .5f, hedge + .35f);
        }
        // Windows on the sides and the back.
        foreach (int k in new[] { -1, 1 }) { var s = k < 0 ? new Side(new Vector3(left, 0f, 0f), Vector3.back, Vector3.left) : new Side(new Vector3(right, 0f, 0f), Vector3.forward, Vector3.right); if (k > 0 || level is 1 or 4 or 5) c.Lattice(s, k * 2.2f, .85f, 1.5f, 1.25f, 2, 2); if (level is 3 or 4) c.Lattice(s, k * 2.2f, 3.4f, 1.5f, 1.2f, 2, 2); }

        // What one bumps into: the house, the deck, the rails, and a slope instead of the steps.
        Stop(left - .1f, right + .1f, HomeFoot, 4f, F - .05f, back + .1f); Stop(deck0, deck1, HomeFoot - .4f, 0f, F - reach, F); foreach (var (p, q) in new[] { (deck0, gap0 + .1f), (gap1 - .1f, deck1) }) Stop(p, q, 0f, 1f, edge - .12f, edge + .12f); foreach (float x in new[] { deck0 + .15f, deck1 - .15f }) Stop(x - .12f, x + .12f, 0f, 1f, edge, F);
        { var ramp = new GameObject("Tangga"); ramp.transform.SetParent(root.transform, false); Vector3 p = new(0f, 0f, F - reach), q = new(0f, HomeFoot - .03f, F - reach - 1.1f); ramp.transform.SetLocalPositionAndRotation(new Vector3((gap0 + gap1) * .5f, 0f, 0f) + (p + q) * .5f, Quaternion.LookRotation(p - q)); var b = ramp.AddComponent<BoxCollider>(); b.size = new Vector3(gap1 - gap0 - .4f, .3f, (p - q).magnitude); b.center = Vector3.down * .15f; }

        var mesh = Kept("Bangunan_Pemain" + level); mesh.indexFormat = c.at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.SetVertices(c.at); mesh.SetUVs(0, c.uv); mesh.SetUVs(1, c.wood); mesh.subMeshCount = 3; mesh.SetTriangles(c.tri, 0); mesh.SetTriangles(c.glass, 1); mesh.SetTriangles(c.lamp, 2); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
        var pane = Paint("M_Rumah_Window_Pemain", null, new Color(.13f, .3f, .46f)); var glow = Paint("M_Rumah_Window_Lentera", null, new Color(1f, .84f, .5f)); root.AddComponent<MeshFilter>().sharedMesh = mesh; root.AddComponent<MeshRenderer>().sharedMaterials = level > 3 ? new[] { homePaint, pane, glow } : new[] { homePaint, pane };
        if (level <= 3) { mesh.subMeshCount = 2; AssetDatabase.SaveAssetIfDirty(mesh); } string path = $"{Home}/Gaya_Pemain{level}.prefab"; PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return path;
    }

    [InitializeOnLoadMethod]
    static void WatchHomes() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-rumah"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return; File.Delete(request); string said = "";
        try { HomePaint(); for (int level = 1; level <= 5; level++) { string path = RaiseTimber(level); said += $"Lv.{level} {Portrait(path, level)}\n"; } } catch (System.Exception e) { said += "GAGAL " + e; }
        File.WriteAllText(Path.Combine(Folder, "rumah.txt"), said + "DONE\n");
    };

    /// <summary>A picture of one house by day on a green floor, far from everything else.</summary>
    static string Portrait(string path, int level)
    {
        Vector3 o = new(0f, 900f, 0f); var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), o, Quaternion.identity); var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.position = o + Vector3.up * HomeFoot; floor.transform.localScale = Vector3.one * 8f; floor.GetComponent<MeshRenderer>().sharedMaterial = Paint("M_Foto_Rumput", null, new Color(.42f, .62f, .2f));
        var off = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type == LightType.Directional).ToList(); foreach (var l in off) l.enabled = false; var sun = new GameObject("matahari foto").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .95f, .85f); sun.intensity = 1.35f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(50f, 28f, 0f); var was = (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog); RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.5f, .54f, .6f); RenderSettings.fog = false;
        try
        {
            foreach (var (name, turn, pitch) in new[] { ("depan", 0f, 36f), ("serong", 32f, 42f) })
            {
                var c = new GameObject("foto").AddComponent<Camera>(); c.fieldOfView = 30f; c.nearClipPlane = .3f; c.farClipPlane = 120f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.42f, .62f, .2f); var look = Quaternion.Euler(pitch, turn, 0f); c.transform.SetPositionAndRotation(o + new Vector3(-.9f, level > 2 ? 3f : 1.6f, 1f) - look * Vector3.forward * (level > 2 ? 29f : 22f), look);
                var target = new RenderTexture(1280, 760, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; c.targetTexture = target; c.Render(); RenderTexture.active = target; var image = new Texture2D(1280, 760, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1280, 760), 0, 0); image.Apply(); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(Folder, $"rumah_{level}_{name}.png"), image.EncodeToPNG()); Object.DestroyImmediate(image); Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(target);
            }
            var box = go.GetComponent<MeshRenderer>().bounds.size; return $"{box.x:0.0} x {box.z:0.0} x {box.y:0.0} m, {go.GetComponent<MeshFilter>().sharedMesh.vertexCount} titik";
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(floor); Object.DestroyImmediate(sun.gameObject); foreach (var l in off) l.enabled = true; RenderSettings.ambientMode = was.ambientMode; RenderSettings.ambientLight = was.ambientLight; RenderSettings.fog = was.fog; }
    }
}
