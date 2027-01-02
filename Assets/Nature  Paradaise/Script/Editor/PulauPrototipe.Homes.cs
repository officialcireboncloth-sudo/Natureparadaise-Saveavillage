using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The shops and farm buildings of the village, made here: small and stout, bent roofs in one calm colour, thick timber round every
// edge, round-headed doors and windows, big stones at the foot, a deck in front and a lean-to at the side.
internal static partial class PulauPrototipe
{
    static class Tone
    {
        public const int Timber = 0, Dark = 1, Plank = 2, Deck = 3, Stone = 4, Stone2 = 5, Leaf = 6, Leaf2 = 7, Pink = 8, White = 9, Yellow = 10, Red = 11, Iron = 12, Rope = 13;
        public const int Fern = 46, FernLight = 47, Brass = 48, Lit = 49, Navy = 50, Chalk = 51, PalmBark = 52, PalmRing = 53, PalmLeaf = 54, PalmRib = 55; public const int Floor = 56, FloorGap = 57, Moss = 58, Honey = 59, Amber = 60, Board = 61, Umber = 62, Teal = 63; // the street lamps
        public const int Cream = 14, Mustard = 15, Sage = 16, Rose = 17, Sky = 18, Pale = 19, Brown = 20, RoofRed = 21, RoofTeal = 22, RoofBlue = 23, RoofStraw = 24, RoofPlum = 25, RoofGreen = 26, RoofOrange = 27, Purple = 28, Clay = 29, Coffee = 30, Blue = 31, Earth = 32, Wall = 33, CoralPink = 34, CoralOrange = 35, CoralGold = 36, CoralMint = 37, CoralRed = 38, CoralLilac = 39, SeaRock = 40, SeaRock2 = 41, SeaGreen = 42, SeaGreen2 = 43, Kelp = 44, Kelp2 = 45;
    }
    static readonly string[] Tones = { "9A6239", "6F4529", "B9804E", "B07A4C", "B4B1A8", "9F9D98", "5E9A3C", "7DB548", "EE8FB4", "FBF3E2", "F6C64A", "D2523F", "4B4F58", "D2B47E",
        "F4E3BE", "EDBB4E", "A9C08A", "E9A98C", "9CC6CF", "F3EFE4", "A5714A", "B65440", "3E8A93", "50789A", "CFA455", "6F6A80", "5E9142", "C67440", "A777C4", "C8734A", "5A3626", "3E86B8", "9C5B36", "BDB094", "FF7FA8", "FF9238", "FFDC4A", "54E0CB", "FF5F5F", "C99AF2", "7E7488", "9A8FA2", "3FC48F", "2A9C7F", "A9C24A", "7FA03A", "3B5A52", "5C8676", "CF9C42", "FFF1CF", "34516F", "F4F1E8", "A87850", "C59B6C", "5FA233", "A9CC5C", "96785F", "5E4636", "536A40", "D0A06C", "BA793E", "9F774E", "74482C", "1F7268" };

    static Material homePaint, homeGlass;
    static void HomePaint()
    {
        string path = Home + "/Palet_Rumah_2.asset"; var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); if (picture == null) { picture = new Texture2D(512, 16, TextureFormat.RGBA32, true) { name = "Palet_Rumah" }; AssetDatabase.CreateAsset(picture, path); }
        picture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 512; x++) for (int y = 0; y < 16; y++)
        {
            // v = 0 lit edge, .3 the colour itself, 1 deep in a corner; the shade turns a little cooler.
            ColorUtility.TryParseHtmlString("#" + Tones[Mathf.Min(x / 8, Tones.Length - 1)], out Color c); float v = y / 15f, l = v < .3f ? Mathf.Lerp(1.17f, 1f, v / .3f) : Mathf.Lerp(1f, .5f, (v - .3f) / .7f); picture.SetPixel(x, y, new Color(c.r * l, c.g * Mathf.Lerp(l, 1f, .06f), c.b * Mathf.Lerp(l, 1f, .2f), 1f));
        }
        picture.Apply(); EditorUtility.SetDirty(picture); AssetDatabase.SaveAssetIfDirty(picture); homePaint = Wooden(Paint("M_Rumah_Desa", picture, Color.white)); homeGlass = Paint("M_Rumah_Window", null, new Color(.42f, .67f, .74f));
    }

    /// <summary>A place on a wall: x to the right seen from outside, y up, d out of the wall.</summary>
    readonly struct Side { public readonly Vector3 o, r, u, n; public Side(Vector3 o, Vector3 r, Vector3 n) { this.o = o; this.r = r; this.n = n; u = Vector3.up; } public Vector3 At(float x, float y, float d = 0f) => o + r * x + u * y + n * d; }

    sealed class Wing { public float x, z, wide, deep, tall, rise; public bool across, hideBack; public int wall, roof; }

    sealed partial class Craft
    {
        public readonly List<Vector3> at = new(); public readonly List<Vector2> uv = new(); public readonly List<Vector4> wood = new(); public readonly List<int> tri = new(), glass = new(); readonly System.Random random; public Craft(int seed) { random = new System.Random(seed); }
        public float R() => (float)random.NextDouble();
        /// <summary>How much grain; below zero: by the colour. The tone of the board being made; below zero: a new one for each face.</summary>
        public float grain = -1f, own = -1f; public bool downhill;
        float Wood(int tone) => grain >= 0f ? (tone is Tone.Leaf or Tone.Leaf2 or Tone.Stone or Tone.Stone2 ? 0f : grain) : tone is Tone.Timber or Tone.Dark or Tone.Plank or Tone.Deck or Tone.Brown ? 1f : tone is Tone.Honey or Tone.Amber or Tone.Board or Tone.Umber ? 6f : tone >= Tone.RoofRed && tone <= Tone.RoofOrange ? .75f : 0f;
        public int Dot(Vector3 p, int tone, float v) { wood.Add(tone is Tone.Stone or Tone.Stone2 or Tone.Wall ? new Vector4(p.x + p.y * .6f, p.z + p.y * .8f, 3f, .8f) : default); at.Add(p); uv.Add(new Vector2((tone * 8 + 4f) / 512f, Mathf.Clamp(v, .03f, .97f))); return at.Count - 1; }
        public void Join(int a, int b, int c) => Tri(tri, a, b, c, Vector3.up);
        void Tri(List<int> l, int a, int b, int c, Vector3 n) { if (Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), n) < 0f) (b, c) = (c, b); l.Add(a); l.Add(b); l.Add(c); }
        public void Face(Vector3 n, int tone, params (Vector3 p, float v)[] ring) { int f = at.Count; foreach (var (p, v) in ring) Dot(p, tone, v); float much = Wood(tone); if (much > 0f) { Vector3 way = ring[2].p - ring[1].p; if (!downhill) for (int i = 0; i < ring.Length; i++) { Vector3 e = ring[(i + 1) % ring.Length].p - ring[i].p; if (e.sqrMagnitude > way.sqrMagnitude) way = e; } way.Normalize(); Vector3 side = Vector3.Cross(way, n).normalized; float mine = own >= 0f ? own : R(), shift = R() * 5f; for (int i = 0; i < ring.Length; i++) { Vector3 p = ring[i].p - ring[0].p; wood[f + i] = new Vector4(Vector3.Dot(p, way) + shift, Vector3.Dot(p, side) + shift * 1.7f, much, mine); } } for (int i = 1; i + 1 < ring.Length; i++) Tri(tri, f, f + i, f + i + 1, n); }
        public void Glass(Vector3 n, params Vector3[] ring) { int f = at.Count; foreach (var p in ring) Dot(p, Tone.Sky, .3f); for (int i = 1; i + 1 < ring.Length; i++) Tri(glass, f, f + i, f + i + 1, n); }
        /// <summary>A smooth band between two rows of points.</summary>
        public void Band(IList<Vector3> a, IList<Vector3> b, int tone, float va, float vb, System.Func<int, Vector3> n) { int f = at.Count, c = a.Count; for (int i = 0; i < c; i++) Dot(a[i], tone, va); for (int i = 0; i < c; i++) Dot(b[i], tone, vb); float much = Wood(tone); if (much > 0f) { float far = R() * 5f, mine = own >= 0f ? own : R(); for (int i = 0; i < c; i++) { if (i > 0) far += (a[i] - a[i - 1]).magnitude; wood[f + i] = new Vector4(far, 0f, much, mine); wood[f + c + i] = new Vector4(far, (b[i] - a[i]).magnitude, much, mine); } } for (int i = 0; i + 1 < c; i++) { Tri(tri, f + i, f + i + 1, f + c + i + 1, n(i)); Tri(tri, f + i, f + c + i + 1, f + c + i, n(i)); } }
        public void Box(Vector3 c, Vector3 r, Vector3 u, Vector3 f, int tone, float v = .3f)
        {
            float kept = own; if (own < 0f) own = R();
            void S(Vector3 n, Vector3 a, Vector3 b, float v0, float v1) => Face(n, tone, (c + n - a - b, v0), (c + n + a - b, v0), (c + n + a + b, v1), (c + n - a + b, v1));
            S(u, r, f, v - .22f, v - .22f); S(-u, r, f, .85f, .85f); S(r, f, u, v + .22f, v); S(-r, f, u, v + .22f, v); S(f, r, u, v + .2f, v); S(-f, r, u, v + .2f, v); own = kept;
        }
        /// <summary>A timber from a to b with worn corners.</summary>
        public void Beam(Vector3 a, Vector3 b, float wide, float deep, Vector3 out_, int tone, float v = .3f)
        {
            float kept = own; if (own < 0f) own = R(); Vector3 way = b - a, w = way.normalized, side = Vector3.Cross(w, out_).normalized * wide * .5f, o = Vector3.Cross(side, w).normalized * deep * .5f; if (Vector3.Dot(o, out_) < 0f) o = -o; float cut = Mathf.Min(wide, deep) * .22f; Vector3 sc = side.normalized * cut, oc = o.normalized * cut;
            Vector3[] ring = { -side - o, -side + o - oc, -side + sc + o, side - sc + o, side + o - oc, side - o }; float[] vs = { v + .3f, v + .15f, v - .15f, v - .15f, v + .15f, v + .3f };
            for (int i = 0; i < 6; i++) { int j = (i + 1) % 6; Face(ring[i] + ring[j], tone, (a + ring[i], vs[i]), (b + ring[i], vs[i]), (b + ring[j], vs[j]), (a + ring[j], vs[j])); }
            Face(-w, tone, ring.Select(p => (a + p, v + .05f)).ToArray()); Face(w, tone, ring.Select(p => (b + p, v + .05f)).ToArray()); own = kept;
        }
        /// <summary>A stone or cushion that swells out of a wall.</summary>
        public void Stone(Side s, float x, float y, float w, float h, float swell, int tone)
        {
            const int n = 8; var low = new Vector3[n]; var top = new Vector3[n]; float turn = R() * .5f;
            for (int i = 0; i < n; i++) { float a = (i + .5f + turn * .3f) * Mathf.PI * 2f / n, c = Mathf.Cos(a), q = Mathf.Sin(a), k = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 3.2f) + Mathf.Pow(Mathf.Abs(q), 3.2f), 1f / 3.2f) * (.93f + .1f * R()); low[i] = s.At(x + c * k * w * .5f, y + q * k * h * .5f, -.02f); top[i] = s.At(x + c * k * w * .36f, y + q * k * h * .36f + h * .02f, swell); }
            for (int i = 0; i < n; i++) { int j = (i + 1) % n; float lit = (low[i].y + low[j].y) * .5f > s.At(x, y).y ? .12f : .5f; Face((low[i] + low[j]) * .5f - s.At(x, y, -swell), tone, (low[i], lit + .3f), (low[j], lit + .3f), (top[j], lit), (top[i], lit)); } Face(s.n, tone, top.Select(p => (p, .24f)).ToArray());
        }
        /// <summary>A round tuft of leaves or a blossom.</summary>
        public void Ball(Vector3 c, float r, int tone, int sides = 6, float flat = .85f)
        {
            var rows = new List<Vector3[]>(); foreach (float a in new[] { -.6f, .15f, .75f }) rows.Add(Enumerable.Range(0, sides + 1).Select(i => { float t = (i % sides + a * .6f) * Mathf.PI * 2f / sides; return c + new Vector3(Mathf.Cos(t) * Mathf.Cos(a), Mathf.Sin(a) * flat, Mathf.Sin(t) * Mathf.Cos(a)) * r; }).ToArray());
            for (int k = 0; k < 2; k++) { var a = rows[k]; var b = rows[k + 1]; Band(a, b, tone, .62f - k * .3f, .32f - k * .22f, i => (a[i] + a[i + 1] + b[i]) / 3f - c); } var top = rows[2]; Face(Vector3.up, tone, top.Take(sides).Select(p => (p, .08f)).ToArray());
        }
        public void Round(Vector3 foot, int tone, int sides, params float[] line)
        {
            for (int r = 0; r + 1 < line.Length / 2; r++) { Vector3[] Ring(int k) => Enumerable.Range(0, sides + 1).Select(i => { float t = i % sides * Mathf.PI * 2f / sides; return foot + new Vector3(Mathf.Cos(t) * line[k * 2], line[k * 2 + 1], Mathf.Sin(t) * line[k * 2]); }).ToArray(); var a = Ring(r); var b = Ring(r + 1); float dr = line[r * 2 + 2] - line[r * 2], dy = line[r * 2 + 3] - line[r * 2 + 1]; Band(a, b, tone, .42f, .24f, i => { Vector3 d = (a[i] + a[i + 1] + b[i] + b[i + 1]) * .25f - foot; d.y = 0f; if (d.sqrMagnitude < 1e-8f) d = Vector3.right; d.Normalize(); return new Vector3(d.x * dy, -dr, d.z * dy); }); }
        }

        // ---- Parts of a house ----

        const float Over = .62f, End = .5f;
        static float Drop(float t) => .58f * t + .42f * (1f - (1f - t) * (1f - t)); // steep at the ridge, flatter towards the eaves
        /// <summary>Point of a roof: side -1 or 1, t from ridge to eaves, s along the ridge.</summary>
        static Vector3 RoofAt(Wing w, int side, float t, float s, out Vector3 n)
        {
            float span = w.across ? w.deep : w.wide, length = (w.across ? w.wide : w.deep) + End * 2f, half = span * .5f + Over, drop = w.rise / Drop(span * .5f / half);
            Vector3 P(float q) { float sag = Mathf.Pow(s * 2f - 1f, 2f) * .34f * (1f - q * .45f), a = side * q * half, b = (s - .5f) * length, y = w.tall + w.rise + .06f - drop * Drop(q) + sag; return w.across ? new Vector3(w.x + b, y, w.z + a) : new Vector3(w.x + a, y, w.z + b); }
            Vector3 p = P(t), d = (P(Mathf.Min(1.02f, t + .02f)) - P(t - .02f)).normalized, along = w.across ? Vector3.right : Vector3.forward; n = Vector3.Cross(d, along).normalized; if (n.y < 0f) n = -n; return p;
        }
        static float HalfAt(Wing w, float y) { float span = w.across ? w.deep : w.wide, half = span * .5f + Over, drop = w.rise / Drop(span * .5f / half); if (y <= w.tall) return span * .5f; float a = 0f, b = 1f; for (int i = 0; i < 14; i++) { float m = (a + b) * .5f; if (w.tall + w.rise - drop * Drop(m) > y) a = m; else b = m; } return Mathf.Min(span * .5f, a * half); }

        public void Roof(Wing w)
        {
            float length = (w.across ? w.wide : w.deep) + End * 2f; int rows = Mathf.RoundToInt(((w.across ? w.deep : w.wide) * .5f + Over) * 1.25f / .6f);
            foreach (int side in new[] { -1, 1 }) for (int r = 0; r < rows; r++)
            {
                // Uneven wooden shingles, each row lying over the one below; dark underneath, so that the gaps read.
                float t0 = (rows - r) / (float)rows, t1 = Mathf.Max(0f, (rows - r - 1f) / rows); Vector3 up = default; Vector3[] Line(float t, float lift) => Enumerable.Range(0, 9).Select(k => { var q = RoofAt(w, side, t, k / 8f, out var n); up = n; return q + n * lift; }).ToArray(); Band(Line(t0, .015f), Line(t1, .015f), w.roof, .93f, .95f, _ => up);
                for (float s = 0f; s < 1f - .001f;)
                {
                    float wide = (.36f + .3f * R()) / length, e = s + wide; if (1f - e < .28f / length) e = 1f; float slip = (.02f + .16f * R()) / rows, slant = (R() - .5f) * .16f / rows, a = s + .012f / length, b = e - .012f / length, lift = .07f + .05f * R(), shade = .16f + .26f * R() * R() + (R() < .12f ? .12f : 0f);
                    float lowA = Mathf.Min(1.03f, t0 + slip + slant), lowB = Mathf.Min(1.03f, t0 + slip - slant), head = Mathf.Max(0f, t1 - .12f / rows); Vector3 A = RoofAt(w, side, lowA, a, out var n) + n * lift, B = RoofAt(w, side, lowB, b, out _) + n * lift, C = RoofAt(w, side, head, b, out _) + n * .035f, D = RoofAt(w, side, head, a, out _) + n * .035f, away = A - D, along = (B - A).normalized, d = -n * (lift + .01f);
                    downhill = true; Face(n, w.roof, (A, shade), (B, shade), (C, shade + .3f), (D, shade + .3f)); downhill = false; Face(away, w.roof, (A, .55f), (B, .55f), (B + d, .9f), (A + d, .9f)); Face(-along, w.roof, (D, .7f), (A, .55f), (A + d, .9f)); Face(along, w.roof, (C, .7f), (B, .55f), (B + d, .9f)); s = e;
                }
            }
            int caps = Mathf.RoundToInt(length / .5f); for (int k = 0; k < caps; k++)
            {
                Vector3 a = RoofAt(w, 1, 0f, k / (float)caps, out _), b = RoofAt(w, 1, 0f, (k + 1.12f) / caps, out _), along = (b - a).normalized, across = Vector3.Cross(Vector3.up, along).normalized; Vector3[] Arc(Vector3 p, float g) => Enumerable.Range(0, 6).Select(i => { float q = Mathf.Lerp(-.25f, Mathf.PI + .25f, i / 5f); return p + across * Mathf.Cos(q) * .25f * g + Vector3.up * (Mathf.Sin(q) * .24f * g + .02f); }).ToArray();
                var near = Arc(a, 1.12f); var far = Arc(b, .94f); Band(near, far, w.roof, .12f, .4f, i => (near[i] + near[i + 1]) * .5f - a + Vector3.up * .02f); Face(-along, w.roof, near.Select(p => (p, .55f)).ToArray()); Face(along, w.roof, far.Select(p => (p, .55f)).ToArray());
            }
            // Thick boards along both gables, and a beam end under the ridge.
            foreach (int end in new[] { 0, 1 })
            {
                if (end == 1 && w.hideBack) continue; Vector3 out_ = (w.across ? Vector3.right : Vector3.forward) * (end == 0 ? -1f : 1f);
                foreach (int side in new[] { -1, 1 })
                {
                    const int n = 8; var a = new Vector3[n + 1]; var b = new Vector3[n + 1]; Vector3 mid = default; for (int i = 0; i <= n; i++) { Vector3 p = RoofAt(w, side, i / (float)n * 1.015f, end, out var up); float hang = .36f + (i == n ? .06f : 0f); a[i] = p + up * .17f; b[i] = p - up * (hang - .17f); if (i == 0) { a[i] = new Vector3(p.x, p.y + .2f, p.z); b[i] = new Vector3(p.x, p.y - .3f, p.z); } mid = up; }
                    Vector3[] Off(Vector3[] l, float d) => l.Select(p => p + out_ * d).ToArray(); Band(Off(a, .12f), Off(b, .12f), Tone.Timber, .1f, .42f, _ => out_); Band(Off(a, .12f), Off(a, -.1f), Tone.Timber, .05f, .1f, i => a[i] - b[i]); Band(Off(b, .12f), Off(b, -.1f), Tone.Timber, .7f, .9f, i => b[i] - a[i]); Face(a[n] - a[n - 1], Tone.Timber, (a[n] + out_ * .12f, .3f), (b[n] + out_ * .12f, .5f), (b[n] - out_ * .1f, .5f), (a[n] - out_ * .1f, .3f));
                }
                Vector3 peak = RoofAt(w, 1, 0f, end, out _); Beam(peak + out_ * .2f - Vector3.up * .5f, peak + out_ * .2f + Vector3.up * .42f, .24f, .2f, out_, Tone.Dark); Ball(peak + out_ * .2f + Vector3.up * .5f, .15f, Tone.Timber, 6, 1f);
            }
        }

        /// <summary>The four walls of a wing. Index: 0 front (south), 1 right, 2 back, 3 left.</summary>
        public static Side Wall(Wing w, int k) => k switch { 0 => new Side(new Vector3(w.x, 0f, w.z - w.deep * .5f), Vector3.right, Vector3.back), 1 => new Side(new Vector3(w.x + w.wide * .5f, 0f, w.z), Vector3.forward, Vector3.right), 2 => new Side(new Vector3(w.x, 0f, w.z + w.deep * .5f), Vector3.left, Vector3.forward), _ => new Side(new Vector3(w.x - w.wide * .5f, 0f, w.z), Vector3.back, Vector3.left) };
        public void Walls(Wing w, bool planks, float ground, float door = 0f)
        {
            for (int k = 0; k < 4; k++)
            {
                if (k == 2 && w.hideBack) continue; var s = Wall(w, k); bool gable = (k % 2 == 0) != w.across; float half = (k % 2 == 0 ? w.wide : w.deep) * .5f, top = gable ? w.tall + w.rise - .12f : w.tall + .1f; int rows = Mathf.Max(1, Mathf.RoundToInt(top / (planks ? .4f : .9f)));
                for (int r = 0; r < rows; r++)
                {
                    float y0 = top * r / rows, y1 = top * (r + 1) / rows, a = gable ? HalfAt(w, y0) : half, b = gable ? HalfAt(w, y1) : half, deep = y1 > w.tall - .2f ? .22f : 0f, was = grain = planks ? .8f : 0f, shade = planks ? .2f + .13f * R() : .24f; if (y0 < .4f) shade += .12f;
                    Face(s.n, w.wall, (s.At(-a, y0, .05f), shade + (planks ? .1f : .04f) + deep * .4f), (s.At(a, y0, .05f), shade + (planks ? .1f : .04f) + deep * .4f), (s.At(b, y1, planks ? .012f : .05f), shade + deep), (s.At(-b, y1, planks ? .012f : .05f), shade + deep));
                    if (planks) Face(-s.u, w.wall, (s.At(-a, y0, .05f), .95f), (s.At(a, y0, .05f), .95f), (s.At(a, y0, 0f), .95f), (s.At(-a, y0, 0f), .95f));
                }
                grain = -1f;
                // Stones at the foot, posts at the corners, a beam under the gable.
                for (int row = 0; row < 2; row++) { float h = row == 0 ? .52f : .4f, y = ground + (row == 0 ? .26f : .68f), x = -half + (row == 1 ? .1f : -.05f); while (x < half - .15f) { float wide = Mathf.Min(.5f + .4f * R(), half - x); if (half - x - wide < .3f) wide = half - x; if (k == 0 && door > 0f && x + wide > -door && x < door) { if (x < -door - .2f) wide = -door - x; else { x = Mathf.Max(x + .01f, door); continue; } } Stone(s, x + wide * .5f, y, wide * .97f, h * (.92f + .16f * R()), .15f + .05f * R(), R() < .6f ? Tone.Stone : Tone.Stone2); x += wide; } }
                foreach (int e in new[] { -1, 1 }) if (k % 2 == 0) Beam(s.At(e * (half - .02f), ground + .1f, .02f), s.At(e * (half - .02f), w.tall - .14f, .02f), .36f, .36f, s.n, Tone.Timber);
                float beam = gable ? w.tall - .02f : w.tall - .34f; Beam(s.At(-half, beam, .1f), s.At(half, beam, .1f), .26f, .2f, s.n, Tone.Timber);
            }
        }

        static List<Vector2> Outline(float w, float h, bool arch) { var l = new List<Vector2> { new(-w * .5f, 0f), new(w * .5f, 0f) }; if (!arch) { l.Add(new(w * .5f, h)); l.Add(new(-w * .5f, h)); return l; } float r = Mathf.Min(w * .5f, h * .5f); for (int i = 0; i <= 8; i++) { float a = i / 8f * Mathf.PI; l.Add(new(Mathf.Cos(a) * w * .5f, h - r + Mathf.Sin(a) * r)); } return l; }
        void Frame(Side s, float x, float y, List<Vector2> line, float wide, float deep, int tone) { for (int i = 1; i < line.Count; i++) { Vector2 a = line[i], b = line[(i + 1) % line.Count]; Vector2 d = (b - a).normalized * wide * .22f; Beam(s.At(x + a.x - d.x, y + a.y - d.y, deep * .5f), s.At(x + b.x + d.x, y + b.y + d.y, deep * .5f), wide, deep, s.n, tone, .24f); } }
        public void Window(Side s, float x, float y, float w, float h, bool arch, bool flowers, int shutters = -1)
        {
            var line = Outline(w, h, arch); Glass(s.n, line.Select(p => s.At(x + p.x, y + p.y, .09f)).ToArray()); Frame(s, x, y, line, .17f, .22f, Tone.Timber);
            Beam(s.At(x, y, .1f), s.At(x, y + h, .1f), .07f, .1f, s.n, Tone.Timber); Beam(s.At(x - w * .5f, y + h * .48f, .1f), s.At(x + w * .5f, y + h * .48f, .1f), .07f, .1f, s.n, Tone.Timber); Beam(s.At(x - w * .5f - .2f, y - .06f, .16f), s.At(x + w * .5f + .2f, y - .06f, .16f), .17f, .34f, s.n, Tone.Timber, .2f);
            if (shutters >= 0) foreach (int k in new[] { -1, 1 }) { float c = x + k * (w * .5f + .36f); for (int i = 0; i < 3; i++) Beam(s.At(c + (i - 1) * .17f, y + .02f, .09f), s.At(c + (i - 1) * .17f, y + h * (arch ? .8f : .98f), .09f), .16f, .09f, s.n, shutters); foreach (float q in new[] { .2f, .62f }) Beam(s.At(c - .25f, y + h * q, .15f), s.At(c + .25f, y + h * q, .15f), .1f, .06f, s.n, Tone.Timber); }
            if (!flowers) return; Box(s.At(x, y - .3f, .3f), s.r * (w * .5f + .08f), Vector3.up * .15f, s.n * .16f, Tone.Dark); int n = Mathf.RoundToInt(w / .2f); for (int i = 0; i <= n; i++) { float q = x + (i / (float)n - .5f) * (w + .04f); Ball(s.At(q, y - .12f + .05f * R(), .3f + .06f * R()), .15f + .03f * R(), i % 2 == 0 ? Tone.Leaf : Tone.Leaf2); if (i % 2 == 0) Ball(s.At(q + .05f, y + .02f + .05f * R(), .38f), .085f, i % 4 == 0 ? Tone.Pink : Tone.White, 5); }
        }
        public void Door(Side s, float x, float w, float h, int tone, bool twin)
        {
            var line = Outline(w, h, true); int n = Mathf.RoundToInt(w / .22f); float r = Mathf.Min(w * .5f, h * .5f); float Top(float q) => h - r + Mathf.Sqrt(Mathf.Max(0f, 1f - q * q / (w * w * .25f))) * r;
            grain = 1f; for (int i = 0; i < n; i++) { float a = (i / (float)n - .5f) * w, b = ((i + 1f) / n - .5f) * w, v = .24f + .14f * R(); Face(s.n, tone, (s.At(x + a + .012f, 0f, .07f), v + .2f), (s.At(x + b - .012f, 0f, .07f), v + .2f), (s.At(x + b - .012f, Top(b), .07f), v), (s.At(x + a + .012f, Top(a), .07f), v)); } grain = -1f; Face(s.n, Tone.Coffee, line.Select(p => (s.At(x + p.x, p.y, .055f), .7f)).ToArray());
            Frame(s, x, 0f, line, .24f, .3f, Tone.Timber); if (twin) Beam(s.At(x, 0f, .08f), s.At(x, h - .1f, .08f), .09f, .08f, s.n, Tone.Dark);
            foreach (float q in new[] { .22f, .55f }) Beam(s.At(x - w * .46f, h * q, .1f), s.At(x + w * .46f, h * q, .1f), .12f, .05f, s.n, Tone.Dark); foreach (int k in twin ? new[] { -1, 1 } : new[] { 1 }) Ball(s.At(x + (twin ? k * .16f : w * .33f), h * .4f, .16f), .07f, Tone.Yellow, 6, 1f);
            foreach (int k in twin ? new[] { -1, 1 } : new[] { 0 }) { float c = x + k * w * .25f, g = twin ? .5f : .52f; var l = Outline(g, .5f, true); Glass(s.n, l.Select(p => s.At(c + p.x, h * .6f + p.y, .1f)).ToArray()); Frame(s, c, h * .6f, l, .07f, .14f, Tone.Dark); }
        }
        public void Awning(Side s, float x, float y, float w, float reach, int a, int b)
        {
            grain = 0f; int n = Mathf.RoundToInt(w / .34f); for (int i = 0; i < n; i++) { float x0 = x + (i / (float)n - .5f) * w, x1 = x + ((i + 1f) / n - .5f) * w; int tone = i % 2 == 0 ? a : b; Vector3[] Row(float q) => new[] { x0, (x0 + x1) * .5f, x1 }.Select((p, k) => s.At(p, y - q * q * .3f - q * .42f + (k == 1 ? .05f : 0f), .08f + q * reach)).ToArray(); for (int k = 0; k < 4; k++) Band(Row(k / 4f), Row((k + 1) / 4f), tone, .1f + k * .05f, .15f + k * .05f, _ => Vector3.up + s.n * .3f); var lip = Row(1f); Face(s.n, tone, (lip[0], .3f), (lip[1], .3f), (lip[2], .3f), (lip[2] + Vector3.down * .13f, .42f), (lip[1] + Vector3.down * .3f, .42f), (lip[0] + Vector3.down * .13f, .42f)); }
            grain = -1f; foreach (int k in new[] { -1, 1 }) Beam(s.At(x + k * w * .48f, y - 1.1f, .06f), s.At(x + k * w * .48f, y - .72f, reach * .95f), .08f, .08f, Vector3.up, Tone.Dark);
        }
        public void Porch(float half, float front, float reach, float ground, float gap, bool rails = true)
        {
            float z1 = front - reach; int n = Mathf.RoundToInt(half * 2f / .36f); for (int i = 0; i < n; i++) { float x = (i + .5f) / n * half * 2f - half; Box(new Vector3(x, -.07f, (front + z1) * .5f - .04f * R()), Vector3.right * (half / n - .014f), Vector3.up * .07f, Vector3.forward * (reach * .5f + .06f), Tone.Deck, .28f + .1f * R()); }
            Beam(new Vector3(-half, -.26f, z1 + .04f), new Vector3(half, -.26f, z1 + .04f), .28f, .16f, Vector3.back, Tone.Timber); foreach (int k in new[] { -1, 1 }) Beam(new Vector3(k * (half - .04f), -.26f, z1), new Vector3(k * (half - .04f), -.26f, front), .28f, .16f, Vector3.right * k, Tone.Timber);
            void Post(float x, float z) { Beam(new Vector3(x, ground - .3f, z), new Vector3(x, 1.02f, z), .2f, .2f, Vector3.back, Tone.Timber); Ball(new Vector3(x, 1.08f, z), .14f, Tone.Timber, 6, .8f); }
            void Rail(Vector3 a, Vector3 b, Vector3 out_) { Beam(a + Vector3.up * .82f, b + Vector3.up * .82f, .13f, .16f, Vector3.up, Tone.Plank); Beam(a + Vector3.up * .22f, b + Vector3.up * .22f, .1f, .1f, out_, Tone.Timber); int c = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / .9f)); for (int i = 0; i < c; i++) { Vector3 p = Vector3.Lerp(a, b, i / (float)c), q = Vector3.Lerp(a, b, (i + 1f) / c); Beam(p + Vector3.up * .24f, q + Vector3.up * .8f, .08f, .07f, out_, Tone.Timber); Beam(p + Vector3.up * .8f, q + Vector3.up * .24f, .08f, .07f, out_, Tone.Timber); } }
            // The player's deck is open: only a skirt of boards under the edge.
            if (!rails) for (int i = 0; i < n; i++) { float x = (i + .5f) / n * half * 2f - half; if (Mathf.Abs(x) > gap) Box(new Vector3(x, (ground - .2f) * .5f - .05f, z1 + .08f), Vector3.right * (half / n - .01f), Vector3.up * -(ground + .1f) * .5f, Vector3.forward * .025f, Tone.Brown, .45f + .1f * R()); }
            if (rails) foreach (int k in new[] { -1, 1 }) { Vector3 inner = new(k * gap, 0f, z1 + .1f), corner = new(k * (half - .1f), 0f, z1 + .1f), back = new(k * (half - .1f), 0f, front - .2f); Post(inner.x, inner.z); Post(corner.x, corner.z); Rail(inner, corner, Vector3.back); Rail(corner, back, Vector3.right * k); }
            for (int i = 0; i < 2; i++) Box(new Vector3(0f, -.16f - i * .17f, z1 - .16f - i * .3f), Vector3.right * (gap - .02f), Vector3.up * .075f, Vector3.forward * .19f, Tone.Deck, .26f);
        }
        /// <summary>A shed with a boarded roof that leans on the house.</summary>
        public void LeanTo(Wing w, int side, float wide, float deep, float ground, int wall, bool pane = false)
        {
            float x0 = w.x + side * w.wide * .5f, z = w.z - w.deep * .5f + deep * .5f + .5f, high = w.tall - .52f, low = w.tall - 1.12f; var body = new Wing { x = x0 + side * wide * .5f, z = z, wide = wide, deep = deep, tall = low, rise = .01f, across = true, wall = wall };
            foreach (int k in new[] { 0, side > 0 ? 1 : 3 }) { var s = Wall(body, k); float half = (k == 0 ? wide : deep) * .5f; int rows = 6; grain = .9f; for (int r = 0; r < rows; r++) { float y0 = low * r / rows, y1 = low * (r + 1) / rows, v = .22f + .13f * R(); Face(s.n, wall, (s.At(-half, y0, .05f), v + .1f), (s.At(half, y0, .05f), v + .1f), (s.At(half, y1, .012f), v), (s.At(-half, y1, .012f), v)); Face(Vector3.down, wall, (s.At(-half, y0, .05f), .95f), (s.At(half, y0, .05f), .95f), (s.At(half, y0, 0f), .95f), (s.At(-half, y0, 0f), .95f)); } grain = -1f; if (k == 0) Face(s.n, wall, (s.At(-side * half, low, .02f), .5f), (s.At(side * half, low, .02f), .5f), (s.At(-side * half, high, .02f), .5f)); for (float x = -half; x < half - .1f;) { float q = Mathf.Min(.5f + .35f * R(), half - x), gap = k == 0 && !pane ? Mathf.Min(1.1f, wide * .5f) * .5f + .14f : 0f; if (x + q > -gap && x < gap) { if (x < -gap - .2f) q = -gap - x; else { x = Mathf.Max(x + .01f, gap); continue; } } Stone(s, x + q * .5f, ground + .3f, q * .97f, .56f, .15f, R() < .6f ? Tone.Stone : Tone.Stone2); x += q; } }
            Beam(new Vector3(x0 + side * wide, ground + .1f, z - deep * .5f), new Vector3(x0 + side * wide, low + .1f, z - deep * .5f), .3f, .3f, Vector3.back, Tone.Timber);
            int n = Mathf.RoundToInt((deep + .9f) / .46f); for (int i = 0; i < n; i++) { float q = z - deep * .5f - .45f + (i + .5f) / n * (deep + .9f); Beam(new Vector3(x0 - side * .1f, high + .22f, q), new Vector3(x0 + side * (wide + .5f + .1f * R()), low - .02f + .03f * R(), q), (deep + .9f) / n - .015f, .13f, Vector3.up, Tone.Brown, .2f + .15f * R()); } Beam(new Vector3(x0, high + .16f, z - deep * .5f - .47f), new Vector3(x0 + side * (wide + .55f), low - .06f, z - deep * .5f - .47f), .28f, .14f, Vector3.back, Tone.Timber);
            var f = Wall(body, 0); if (pane) Window(f, 0f, .56f, 1.15f, .84f, true, true); else Door(f, 0f, Mathf.Min(1.1f, wide * .5f), Mathf.Min(1.75f, low - .2f), Tone.Plank, false);
        }
        /// <summary>Where the smoke leaves the last chimney made.</summary>
        public Vector3? mouth;
        public void Chimney(Vector3 foot, float tall)
        {
            float y = 0f; while (y < tall) { float h = .3f + .06f * R(), w = Mathf.Lerp(.56f, .46f, y / tall); for (int k = 0; k < 4; k++) { Vector3 n = Quaternion.Euler(0f, k * 90f, 0f) * Vector3.back; var s = new Side(foot + Vector3.up * y + n * w, Vector3.Cross(n, Vector3.up), n); float cut = (R() - .5f) * .3f * w; Stone(s, (-w + cut) * .5f, h * .5f, w + cut, h, .07f, R() < .5f ? Tone.Stone : Tone.Stone2); Stone(s, (w + cut) * .5f, h * .5f, w - cut, h, .07f, R() < .5f ? Tone.Stone : Tone.Stone2); Face(n, Tone.Stone2, (s.At(-w, 0f), .6f), (s.At(w, 0f), .6f), (s.At(w, h), .6f), (s.At(-w, h), .6f)); } y += h; }
            Box(foot + Vector3.up * (y + .07f), Vector3.right * .6f, Vector3.up * .09f, Vector3.forward * .6f, Tone.Stone); Round(foot + Vector3.up * (y + .14f), Tone.Clay, 10, .27f, 0f, .22f, .32f, .29f, .36f, .29f, .47f, .18f, .47f, .16f, .3f); mouth = foot + Vector3.up * (y + .5f);
        }
        /// <summary>Leaves and blossoms along the front edge of a roof.</summary>
        public void Garland(Wing w, float from, float to)
        {
            for (float q = from; q <= to; q += .075f) { int side = q < 0f ? -1 : 1; Vector3 p = RoofAt(w, side, Mathf.Abs(q), 0f, out var n) + n * .16f + Vector3.back * .2f; float big = .17f + .09f * R(); Ball(p + new Vector3((R() - .5f) * .1f, -.05f, 0f), big, R() < .5f ? Tone.Leaf : Tone.Leaf2); if (R() < .4f) Ball(p + new Vector3((R() - .5f) * .2f, -.3f, .02f), big * .8f, Tone.Leaf); if (R() < .6f) Ball(p + new Vector3((R() - .5f) * .16f, .03f, -big * .75f), .085f, R() < .5f ? Tone.Pink : R() < .5f ? Tone.Purple : Tone.White, 5); }
        }
        /// <summary>A creeper that has found its way over the roof.</summary>
        public void Creeper(Wing w, int side, float s, float from, float to) { for (float t = from; t < to; t += .055f) { s += (R() - .5f) * .05f; for (int k = 0; k < 3; k++) { Vector3 p = RoofAt(w, side, Mathf.Clamp01(t + (R() - .5f) * .07f), Mathf.Clamp(s + (R() - .5f) * .09f, .02f, .98f), out var n); Ball(p + n * .12f, .11f + .1f * R(), R() < .6f ? Tone.Leaf2 : Tone.Leaf, 5, .6f); } } }
        public void Sign(Side s, float y, string kind)
        {
            var oval = Enumerable.Range(0, 14).Select(i => { float a = i * Mathf.PI * 2f / 14f; return new Vector2(Mathf.Cos(a) * .86f, Mathf.Sin(a) * .54f); }).ToArray(); const float d = .34f; Face(s.n, Tone.Cream, oval.Select(p => (s.At(p.x, y + p.y, d), .22f)).ToArray()); for (int i = 0; i < 14; i++) { Vector2 a = oval[i], b = oval[(i + 1) % 14]; Beam(s.At(a.x * 1.04f, y + a.y * 1.04f, d - .04f), s.At(b.x * 1.04f, y + b.y * 1.04f, d - .04f), .15f, .2f, s.n, Tone.Dark, .2f); } foreach (int k in new[] { -1, 1 }) Beam(s.At(k * .5f, y + .4f, .05f), s.At(k * .5f, y + .4f, d), .1f, .1f, Vector3.up, Tone.Dark);
            void Bar(float x, float yy, float w, float h, int tone, float turn = 0f, float o = .04f) { Vector3 r = Quaternion.AngleAxis(turn, s.n) * s.r, u = Quaternion.AngleAxis(turn, s.n) * Vector3.up; Box(s.At(x, y + yy, d + o), r * w * .5f, u * h * .5f, s.n * .04f, tone, .25f); }
            void Disc(float x, float yy, float w, float h, int tone, float o = .05f, float from = 0f, float to = 1f) => Face(s.n, tone, Enumerable.Range(0, 13).Select(i => { float a = Mathf.Lerp(from, to, i / 12f) * Mathf.PI * 2f; return (s.At(x + Mathf.Cos(a) * w, y + yy + Mathf.Sin(a) * h, d + o), .25f); }).ToArray());
            switch (kind)
            {
                case "buku": Bar(-.2f, 0f, .38f, .5f, Tone.Blue, 5f); Bar(.2f, 0f, .38f, .5f, Tone.Blue, -5f); Bar(-.19f, .03f, .31f, .43f, Tone.White, 5f, .08f); Bar(.19f, .03f, .31f, .43f, Tone.White, -5f, .08f); break;
                case "silang": Bar(0f, 0f, .2f, .62f, Tone.Red); Bar(0f, 0f, .62f, .2f, Tone.Red, 0f, .05f); break;
                case "kopi": Disc(.27f, .02f, .16f, .15f, Tone.Coffee); Disc(.27f, .02f, .09f, .085f, Tone.Cream, .06f); Bar(0f, .1f, .46f, .16f, Tone.Coffee); Disc(0f, .05f, .23f, .27f, Tone.Coffee, .085f, .5f, 1f); Bar(0f, -.27f, .56f, .06f, Tone.Coffee); foreach (int k in new[] { -1, 1 }) Bar(k * .09f, .3f, .05f, .15f, Tone.Clay, k * 14f); break;
                case "makan": Bar(-.2f, -.12f, .07f, .4f, Tone.Iron); foreach (int k in new[] { -1, 0, 1 }) Bar(-.2f + k * .075f, .2f, .04f, .26f, Tone.Iron); Bar(-.2f, .09f, .2f, .06f, Tone.Iron); Bar(.2f, -.12f, .07f, .4f, Tone.Iron); Disc(.2f, .16f, .1f, .19f, Tone.Iron); break;
                case "ikan": Disc(.06f, 0f, .36f, .2f, Tone.Blue); Face(s.n, Tone.Blue, (s.At(-.22f, y, d + .05f), .25f), (s.At(-.5f, y + .22f, d + .05f), .15f), (s.At(-.5f, y - .22f, d + .05f), .4f)); Disc(.25f, .05f, .045f, .045f, Tone.White, .07f); break;
                case "palu": Bar(-.02f, -.05f, .09f, .56f, Tone.Timber, 35f); Bar(.15f, .2f, .46f, .2f, Tone.Iron, 35f, .06f); break;
                case "ayam": Disc(-.02f, -.05f, .28f, .21f, Tone.Timber); Disc(.2f, .14f, .13f, .13f, Tone.Timber, .055f); Bar(.2f, .29f, .12f, .08f, Tone.Red); Bar(.36f, .13f, .1f, .06f, Tone.Yellow); Bar(-.3f, .1f, .22f, .14f, Tone.Dark, 40f); break;
                default: Ball(s.At(0f, y, d + .02f), .2f, Tone.Yellow, 8); break;
            }
        }
    }

    sealed class Plan
    {
        public string name, sign; public float wide = 6.6f, deep = 6.4f, tall = 2.75f, rise = 2.9f, porch = 1.9f; public bool planks = true, across, awning, twin, tower, garland = true; public int wall, roof, lean, shutters = -1, door = Tone.Plank, stripe = Tone.Red;
    }
    static readonly Plan[] Plans =
    {
        new() { name = "Perpustakaan", sign = "buku", wide = 7.4f, wall = Tone.Cream, planks = false, roof = Tone.RoofRed, lean = 1, twin = true, shutters = Tone.Sage },
        new() { name = "Klinik", sign = "silang", wide = 7f, deep = 5.4f, rise = 2.3f, wall = Tone.Pale, planks = false, roof = Tone.RoofTeal, across = true, twin = true, shutters = Tone.RoofTeal },
        new() { name = "TokoAyam", sign = "ayam", wide = 6f, deep = 5.6f, wall = Tone.Mustard, roof = Tone.RoofRed, lean = 1, awning = true, stripe = Tone.Red },
        new() { name = "KedaiKopi", sign = "kopi", wide = 7f, deep = 5.4f, rise = 2.3f, wall = Tone.Sage, roof = Tone.RoofPlum, across = true, awning = true, stripe = Tone.Clay },
        new() { name = "Kafe", sign = "makan", wide = 7.2f, wall = Tone.Rose, planks = false, roof = Tone.RoofStraw, lean = -1, twin = true, awning = true, stripe = Tone.RoofTeal },
        new() { name = "TempatIbadah", wide = 7f, deep = 8f, tall = 3.2f, rise = 3.5f, wall = Tone.Pale, planks = false, roof = Tone.RoofBlue, tower = true, twin = true },
        new() { name = "TokoBangunan", sign = "palu", wide = 7.6f, deep = 5.4f, rise = 2.3f, wall = Tone.Brown, roof = Tone.RoofGreen, lean = 1, twin = true, across = true },
        new() { name = "TokoPancing", sign = "ikan", porch = 0f, wide = 6.4f, deep = 5.6f, wall = Tone.Sky, roof = Tone.RoofOrange, lean = -1, awning = true, stripe = Tone.Blue },
        new() { name = "Lumbung", wide = 7f, tall = 3f, rise = 3.1f, wall = Tone.RoofRed, roof = Tone.RoofStraw, lean = 1, twin = true, porch = 0f, garland = false },
        new() { name = "KandangAyam", wide = 5f, deep = 4.6f, tall = 2.2f, rise = 2.2f, wall = Tone.Mustard, roof = Tone.RoofRed, porch = 0f, garland = false, lean = -1 },
        new() { name = "Rumah1", wide = 6.6f, deep = 5f, rise = 2.2f, wall = Tone.Cream, roof = Tone.RoofOrange, across = true, shutters = Tone.RoofTeal },
        new() { name = "Rumah2", wide = 6f, deep = 5.6f, wall = Tone.Sky, roof = Tone.RoofBlue, lean = 1, shutters = Tone.White },
    };

    /// <summary>Makes the building and keeps it as a prefab; its door stands in the middle, the front looks south, the floor is at 0.</summary>
    static string Raise(string name)
    {
        if (name.StartsWith("Pemain")) return RaiseTimber(name[^1] - '0');
        var p = Plans.First(q => q.name == name); if (homePaint == null) HomePaint(); var c = new Craft(name.Sum(l => l * 7)); const float ground = -.42f; float front = 0f; var root = new GameObject("Gaya_" + name);
        var main = new Wing { x = 0f, z = p.deep * .5f, wide = p.wide, deep = p.deep, tall = p.tall, rise = p.rise, across = p.across, wall = p.wall, roof = p.roof }; Wing face = main; c.Walls(main, p.planks, ground, p.across ? 0f : (p.twin ? .875f : .6f) + .14f); c.Roof(main);
        if (p.across)
        {
            // A gable of its own over the door.
            face = new Wing { x = 0f, z = .9f, wide = p.wide * .5f, deep = 3.4f, tall = p.tall + .1f, rise = p.rise * .86f, wall = p.wall, roof = p.roof, hideBack = true }; front = face.z - face.deep * .5f; c.Walls(face, p.planks, ground, (p.twin ? .875f : .6f) + .14f); c.Roof(face);
        }
        var s = Craft.Wall(face, 0); var wall = Craft.Wall(main, 0); float door = p.twin ? 1.75f : 1.2f, high = Mathf.Min(2.35f, p.tall - .3f); c.Door(s, 0f, door, high, p.door, p.twin);
        float mid = p.across ? (face.wide * .5f + main.wide * .5f) * .5f : (door * .5f + main.wide * .5f) * .5f + .06f, pane = Mathf.Min(1.15f, (p.across ? main.wide - face.wide : main.wide - door) * .5f - .95f - (p.shutters >= 0 ? .35f : 0f)); pane = Mathf.Max(.62f, pane);
        foreach (int k in new[] { -1, 1 }) if (p.porch > 0f || !p.twin) c.Window(wall, k * mid, .82f, pane, 1.3f, true, true, p.shutters);
        if (p.awning) foreach (int k in new[] { -1, 1 }) c.Awning(wall, k * mid, 2.62f, pane + .8f, .95f, p.stripe, Tone.White);
        float peak = face.tall + face.rise; if (p.sign != null) c.Sign(s, face.tall + face.rise * .36f, p.sign); else if (p.tower || p.name == "Lumbung") c.Window(s, 0f, face.tall + .42f, 1.1f, 1.1f, true, false); else c.Window(s, 0f, face.tall + .3f, .75f, .8f, true, false);
        foreach (int k in new[] { 1, 3 }) { var side = Craft.Wall(main, k); if (p.lean == (k == 1 ? 1 : -1)) continue; c.Window(side, -p.deep * .2f, .85f, .95f, 1.25f, true, false); c.Window(side, p.deep * .2f, .85f, .95f, 1.25f, true, false); }
        if (p.garland) c.Garland(face, p.name.Length % 2 == 0 ? -.95f : -.45f, p.name.Length % 2 == 0 ? .4f : .95f);
        if (p.garland) { c.Creeper(main, p.across ? -1 : p.name.Length % 2 == 0 ? 1 : -1, p.across ? .82f : .12f, .55f, 1.02f); if (p.name.Length % 3 != 0) c.Creeper(main, p.across ? -1 : p.name.Length % 2 == 0 ? -1 : 1, p.across ? .1f : .3f, .3f, .7f); }
        if (p.lean != 0) c.LeanTo(main, p.lean, 2.3f, p.deep * .6f, ground, p.planks ? p.wall : Tone.Plank, p.name == "TokoPancing");
        float porch = Mathf.Max(p.wide * .5f + .1f, 0f); if (p.porch > 0f) { c.Porch(porch, front, p.porch, ground, door * .5f + .35f); if (p.across) foreach (int k in new[] { -1, 1 }) c.Box(new Vector3(k * (face.wide * .5f + porch) * .5f, -.07f, front * .5f), Vector3.right * (porch - face.wide * .5f) * .5f, Vector3.up * .07f, Vector3.forward * -front * .5f, Tone.Deck); }
        if (!p.tower && p.name is not ("Lumbung" or "KandangAyam")) c.Chimney(p.across ? new Vector3(-p.wide * .28f, p.tall + p.rise * .35f, p.deep * .72f) : new Vector3(p.wide * .24f, p.tall + p.rise * .2f, p.deep * .62f), p.rise * .8f);
        if (p.tower)
        {
            float t = 2.3f, x = -p.wide * .5f - .5f; var low = new Wing { x = x, z = 1.6f, wide = t, deep = t, tall = 5.4f, rise = 1.9f, wall = p.wall, roof = p.roof }; c.Walls(low, false, ground); c.Roof(low); var q = Craft.Wall(low, 0); c.Window(q, 0f, 1f, .7f, 1.4f, true, true); c.Window(q, 0f, 3.6f, 1f, 1.45f, true, false); c.Round(q.At(0f, 3.95f, .3f), Tone.Yellow, 10, .3f, 0f, .24f, .12f, .19f, .42f, .08f, .52f, .001f, .54f); c.Beam(q.At(-.5f, 4.52f, .25f), q.At(.5f, 4.52f, .25f), .12f, .3f, q.n, Tone.Dark);
        }
        var mesh = Kept("Bangunan_" + name); mesh.indexFormat = c.at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.SetVertices(c.at); mesh.SetUVs(0, c.uv); mesh.SetUVs(1, c.wood); mesh.subMeshCount = 2; mesh.SetTriangles(c.tri, 0); mesh.SetTriangles(c.glass, 1); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
        root.AddComponent<MeshFilter>().sharedMesh = mesh; root.AddComponent<MeshRenderer>().sharedMaterials = new[] { homePaint, homeGlass };
        void Stop(float x, float y, float z, float w, float h, float d) { var b = root.AddComponent<BoxCollider>(); b.center = new Vector3(x, y, z); b.size = new Vector3(w, h, d); }
        Stop(0f, 1.6f, p.deep * .5f, p.wide + .2f, 4.2f, p.deep + .2f); if (p.across) Stop(0f, 1.6f, front * .5f, face.wide + .2f, 4.2f, -front + .1f); if (p.lean != 0) Stop(p.lean * (p.wide * .5f + 1.15f), 1.3f, p.deep * .3f + .5f, 2.4f, 3.4f, p.deep * .6f + .2f); if (p.tower) Stop(-p.wide * .5f - .5f, 1.6f, 1.6f, 2.5f, 4.2f, 2.5f);
        if (p.porch > 0f) { Stop(0f, -.45f, front - p.porch * .5f, porch * 2f, .9f, p.porch + .1f); Stop(0f, -.55f, front - p.porch - .2f, door + .7f, .82f, .6f); float open = door * .5f + .35f, w = porch - open; foreach (int k in new[] { -1, 1 }) { Stop(k * (open + w * .5f), .5f, front - p.porch + .1f, w, 1.1f, .2f); Stop(k * (porch - .1f), .5f, front - p.porch * .5f, .2f, 1.1f, p.porch); } }
        if (c.mouth is Vector3 m) { var top = new GameObject("Mulut Asap").transform; top.SetParent(root.transform, false); top.localPosition = m; }
        string path = $"{Home}/Gaya_{name}.prefab"; PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); return path;
    }
}
