using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The bottom of the shallow sea: rippled sand, gardens of coral on dark rock, meadows of sea grass, tall weed at the drop, small fish.
internal static partial class PulauPrototipe
{
    /// <summary>Metres below the sea: a wide shallow shelf, then the drop.</summary>
    static float SeaFloor(Vector2 p, float rough, float beach)
    {
        float off = -rough, shelf = Mathf.Lerp(off * .085f, off < 24f ? off * .045f : 1.08f + (off - 24f) * .034f, beach);
        shelf += Smooth(6f, 14f, off) * (.045f * Mathf.Sin(off * .8f + 5f * Noise(p, 26f)) + .22f * Noise(p, 31f)); // ripples and shallow hollows
        return -Mathf.Lerp(shelf, 8.6f, Smooth(54f, 71f, off));
    }

    static Material Reefy(string name, bool fish)
    {
        var shader = Shader.Find("Nature Paradise/World/Painted Reef"); if (shader == null) throw new System.Exception("shader karang tidak ada"); var picture = homePaint.GetTexture("_BaseMap"); string path = $"{Home}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader; m.SetTexture("_BaseMap", picture); m.SetFloat("_Fish", fish ? 1f : 0f); m.SetColor("_BaseColor", new Color(1.5f, 1.08f, 1.02f)); // the water takes the red away again
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    static void Reef(Transform island, StringBuilder log)
    {
        var root = new GameObject("Bawah Laut").transform; root.SetParent(island, false); var cells = new Dictionary<Vector2Int, Craft>(); var r = new System.Random(4117); float R() => (float)r.NextDouble(); var gardens = new List<Vector2>(); int grass = 0, weed = 0, coral = 0, triangles = 0;
        Craft Cell(Vector2 p) { var key = Vector2Int.FloorToInt(p / 80f); if (!cells.TryGetValue(key, out var c)) cells[key] = c = new Craft(key.x * 91 + key.y * 7 + 3); return c; }
        bool Sea_(Vector2 p, float from, float to) => coast[p] < -from && coast[p] > -to && Wet(p) > RiverHalf + 8f && Outside(p, Quay) > 5f && p.x > 4f && p.y > 4f && p.x < 1444f && p.y < 1082f && MoleAway(p) > 24f && (p.x < 1320f || p.y > 850f || p.y < 430f || coast[p] < -26f); Vector3 Foot(Vector2 p) => InWorld(p, High(p));
        // Gardens of coral: close at the beach, here and there round the rest of the island.
        for (int i = 0; i < 60000 && gardens.Count < 190; i++)
        {
            Vector2 p = new(R() * 1448f, R() * 1086f); if (!Sea_(p, 13f, 58f)) continue; bool beach = sand[p] > -75f; if (gardens.Any(g => (g - p).sqrMagnitude < (beach ? 23f * 23f : 38f * 38f))) continue; gardens.Add(p); float big = 1f + .65f * R();
            int many = 7 + (int)(R() * 5f); int tone = (int)(R() * 5f);
            for (int k = 0; k < many; k++)
            {
                float a = R() * Mathf.PI * 2f, far = (k < 3 ? 1.5f + 2.5f * k : 3f + 6.5f * Mathf.Sqrt(R())) * big; Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .8f) * far; if (!Sea_(q, 11f, 60f)) continue; Vector3 foot = Foot(q); float deep = Sea - foot.y - .12f; if (deep < .3f) continue; var c = Cell(q); coral++;
                if (k < 2) c.SeaRock(foot, Mathf.Min(.62f * big + .2f * R(), deep * .55f)); if (k < 2) foot += Vector3.up * Mathf.Min(.36f * big, deep * .35f); float size = Mathf.Min(big, (Sea - foot.y - .1f) / .95f); if (size < .22f) continue;
                switch ((k + tone) % 7) { case 0: c.Tubes(foot, size); break; case 1: c.Antler(foot, size, Tone.CoralPink); break; case 2: c.Table(foot, size, Tone.CoralOrange); break; case 3: c.Brain(foot, size, R() < .5f ? Tone.CoralGold : Tone.CoralMint); break; case 4: c.Fan(foot, size, R() < .5f ? Tone.CoralRed : Tone.CoralLilac); break; case 5: c.Antler(foot, size * .85f, R() < .5f ? Tone.CoralMint : Tone.CoralGold); break; default: c.Fingers(foot, size, R() < .5f ? Tone.CoralLilac : Tone.CoralOrange); break; }
            }
            for (int k = 0; k < 6; k++) { float a = R() * Mathf.PI * 2f; Vector2 q = p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (7f + 4f * R()) * big; if (Sea_(q, 9f, 60f)) { Cell(q).SeaGrass(Foot(q), Mathf.Min(.65f, Sea - Foot(q).y - .08f)); grass++; } }
        }
        // Meadows of grass, and tall weed where the floor falls away.
        for (int i = 0; i < 40000; i++)
        {
            Vector2 p = new(R() * 1448f, R() * 1086f); if (!Sea_(p, 9f, 62f)) continue; float deep = Sea - Foot(p).y - .1f; if (deep < .3f) continue;
            if (coast[p] < -38f && Noise(p + Vector2.one * 210f, 24f) > .05f && R() < .75f) { Cell(p).Kelp(Foot(p), Mathf.Min(deep * .92f, 1.5f + .9f * R())); weed++; } else if (Noise(p + Vector2.one * 90f, 33f) > .22f && R() < .9f && gardens.All(g => (g - p).sqrMagnitude > 25f)) { Cell(p).SeaGrass(Foot(p), Mathf.Min(.3f + .35f * R(), deep)); grass++; }
        }
        for (int i = 0; i < 9000; i++) { Vector2 p = new(R() * 1448f, R() * 1086f); if (!Sea_(p, 10f, 50f) || R() > .16f) continue; if (R() < .4f) Cell(p).Star(Foot(p), .17f + .09f * R(), R() < .6f ? Tone.CoralRed : Tone.CoralGold); else Cell(p).Pebbles(Foot(p)); }
        var look = Reefy("M_Karang", false); foreach (var (key, c) in cells) { if (c.at.Count == 0) continue; triangles += c.tri.Count / 3; var mesh = Keep(c.Loose()); var shown = Shown(root, "Karang", mesh, look); shown.receiveShadows = true; shown.shadowCastingMode = ShadowCastingMode.Off; }
        // Shoals above the gardens.
        int fish = 0; var shoals = new Dictionary<Vector2Int, (Craft c, List<Vector4> swim, List<Vector2> speed, Bounds b)>(); int[] coats = { Tone.CoralGold, Tone.CoralOrange, Tone.Blue, Tone.White };
        foreach (var g in gardens)
        {
            float ring = 5f + 5f * R(); if (R() < .4f || Enumerable.Range(0, 8).Any(k => { Vector2 q = g + new Vector2(Mathf.Cos(k * .785f), Mathf.Sin(k * .785f)) * (ring + 3f); return !Sea_(q, 10f, 70f) || High(q) > -.75f; })) continue;
            var key = Vector2Int.FloorToInt(g / 160f); if (!shoals.TryGetValue(key, out var s)) s = (new Craft(5), new(), new(), new Bounds(InWorld(g, -.5f), Vector3.one)); int coat = coats[(int)(R() * 4f)], n = 5 + (int)(R() * 5f); float start = R() * 6.28f, speed = .5f + .35f * R();
            for (int k = 0; k < n; k++) { int first = s.c.at.Count; Vector3 centre = InWorld(g, 0f); s.c.Fish(Sea - .42f - .22f * R(), .34f + .12f * R(), coat); var ringAt = new Vector4(centre.x, centre.z, (ring + (R() - .5f) * 4f) * Metre, start + k * .2f + R() * .12f); while (s.swim.Count < s.c.at.Count) { s.swim.Add(ringAt); s.speed.Add(new Vector2(speed, 0f)); } fish++; }
            s.b.Encapsulate(new Bounds(InWorld(g, -.5f), new Vector3(6f, 2f, 6f))); shoals[key] = s;
        }
        var skin = Reefy("M_Ikan_Kecil", true); foreach (var (key, s) in shoals) { s.c.wood.Clear(); s.c.wood.AddRange(s.swim); var mesh = Keep(s.c.Loose()); mesh.SetUVs(2, s.speed); mesh.bounds = s.b; var shown = Shown(root, "Ikan Kecil", mesh, skin); shown.receiveShadows = false; shown.shadowCastingMode = ShadowCastingMode.Off; }
        log.AppendLine($"bawah laut: {gardens.Count} taman karang, {coral} karang, {grass} lamun, {weed} rumput laut, {fish} ikan kecil, {triangles} segitiga");
    }

    sealed partial class Craft
    {
        void Tube(Vector3[] line, float[] wide, int sides, int tone, float low, float high, bool lid = true)
        {
            Vector3[] Ring(int i) { Vector3 d = (line[Mathf.Min(i + 1, line.Length - 1)] - line[Mathf.Max(i - 1, 0)]).normalized; var q = Quaternion.FromToRotation(Vector3.up, d); return Enumerable.Range(0, sides + 1).Select(k => { float t = k % sides * Mathf.PI * 2f / sides; return line[i] + q * new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * wide[i]; }).ToArray(); }
            for (int i = 0; i + 1 < line.Length; i++) { var a = Ring(i); var b = Ring(i + 1); int at_ = i; Band(a, b, tone, Mathf.Lerp(low, high, i / (line.Length - 1f)), Mathf.Lerp(low, high, (i + 1f) / (line.Length - 1f)), k => (a[k] + a[k + 1]) * .5f - line[at_]); }
            if (lid) { var top = Ring(line.Length - 1); Face(line[^1] - line[^2], tone, top.Take(sides).Select(p => (p, Mathf.Max(.03f, high - .1f))).ToArray()); }
        }
        public void Tubes(Vector3 foot, float size)
        {
            int n = 4 + (int)(R() * 3f); for (int i = 0; i < n; i++) { float a = i * 2.4f + R(), far = i == 0 ? 0f : (.13f + .15f * R()) * size, h = (i == 0 ? .8f : .35f + .35f * R()) * size, w = (.085f + .04f * R()) * size; Vector3 b = foot + new Vector3(Mathf.Cos(a) * far, -.06f, Mathf.Sin(a) * far), t = b + new Vector3(Mathf.Cos(a) * .1f * size, h, Mathf.Sin(a) * .1f * size), up = (t - b).normalized; Tube(new[] { b, Vector3.Lerp(b, t, .55f), t }, new[] { w * .8f, w * .92f, w * 1.15f }, 6, Tone.CoralLilac, .75f, .16f, false); Tube(new[] { t, t + up * .035f, t + up * .005f }, new[] { w * 1.15f, w, w * .72f }, 6, Tone.CoralLilac, .06f, .06f, false); Tube(new[] { t + up * .005f, t - up * .1f }, new[] { w * .72f, w * .6f }, 6, Tone.CoralLilac, .8f, .97f); }
        }
        public void Antler(Vector3 foot, float size, int tone)
        {
            void Branch(Vector3 p, Vector3 d, float len, float wide, int left) { Vector3 q = p + d * len; Tube(new[] { p, q }, new[] { wide, wide * .74f }, 5, tone, .25f + left * .17f, .08f + left * .15f, left == 0); if (left == 0) return; int n = left == 2 ? 3 : 2; float turn = R() * 6.28f; for (int i = 0; i < n; i++) { float a = turn + i * 6.28f / n; Branch(q, (d + new Vector3(Mathf.Cos(a), .25f, Mathf.Sin(a)) * .75f).normalized, len * (.66f + .2f * R()), wide * .74f, left - 1); } }
            for (int i = 0; i < 2; i++) { float a = i * 3.1f + R(); Branch(foot - Vector3.up * .05f, new Vector3(Mathf.Cos(a) * .5f, 1f, Mathf.Sin(a) * .5f).normalized, .3f * size, .055f * size, 2); }
        }
        public void Table(Vector3 foot, float size, int tone)
        {
            for (int k = 0; k < 3; k++) { Vector3 p = foot + new Vector3((R() - .5f) * .35f, (.18f + .19f * k) * size, (R() - .5f) * .3f) * (k == 0 ? .6f : 1f); float w = (.46f - .09f * k + .1f * R()) * size; const int n = 11; float turn = R() * 6f; Vector3[] Ring(float f, float y) => Enumerable.Range(0, n + 1).Select(i => { float t = i % n * Mathf.PI * 2f / n, q = w * f * (1f + .13f * Mathf.Sin(t * 3f + turn) + .06f * Mathf.Sin(t * 7f + turn)); return p + new Vector3(Mathf.Cos(t) * q, y * size, Mathf.Sin(t) * q); }).ToArray(); var inner = Ring(.42f, .0f); var edge = Ring(1f, .07f); var under = Ring(.95f, .02f); var stem = Ring(.2f, -.2f); Face(Vector3.up, tone, inner.Take(n).Select(q => (q, .5f)).ToArray()); Band(inner, edge, tone, .46f, .1f, _ => Vector3.up); Band(edge, under, tone, .05f, .3f, i => edge[i] - p); Band(under, stem, tone, .7f, .95f, _ => Vector3.down); }
        }
        public void Brain(Vector3 foot, float size, int tone)
        {
            const int n = 14; float w = (.26f + .12f * R()) * size; var rows = new List<Vector3[]>(); for (int k = 0; k < 5; k++) { float a = k / 4f * 1.35f, sway = R(); rows.Add(Enumerable.Range(0, n + 1).Select(i => { float t = i % n * Mathf.PI * 2f / n, groove = 1f + (i % 2 == 0 ? .055f : -.05f) * Mathf.Cos(a); return foot + new Vector3(Mathf.Cos(t) * Mathf.Cos(a) * groove, Mathf.Sin(a) * .85f - .06f, Mathf.Sin(t) * Mathf.Cos(a) * groove) * w; }).ToArray()); }
            for (int k = 0; k < 4; k++) { int f = at.Count; for (int q = 0; q < 2; q++) for (int i = 0; i <= n; i++) Dot(rows[k + q][i], tone, (i % 2 == 0 ? .1f : .55f) + (.3f - .08f * (k + q))); for (int i = 0; i < n; i++) { Vector3 o = rows[k][i] - foot; Tri(tri, f + i, f + i + 1, f + n + 2 + i, o); Tri(tri, f + i, f + n + 2 + i, f + n + 1 + i, o); } } Face(Vector3.up, tone, rows[4].Take(n).Select(p => (p, .12f)).ToArray());
        }
        public void Fan(Vector3 foot, float size, int tone)
        {
            float turn = (R() - .5f) * 1.2f; Vector3 x = new(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), z = new(-x.z, 0f, x.x); int n = 9; for (int i = 0; i < n; i++) { float a = Mathf.Lerp(-1.05f, 1.05f, i / (n - 1f)), h = (.72f + .12f * R()) * size * Mathf.Cos(a * .55f); Vector3 d = x * Mathf.Sin(a) + Vector3.up * Mathf.Cos(a); Vector3 p = foot - Vector3.up * .04f, m = p + d * h * .5f + z * .04f, t = p + d * h; Tube(new[] { p, m, t }, new[] { .028f * size, .024f * size, .016f * size }, 4, tone, .5f, .08f); foreach (float q in new[] { .45f, .62f, .79f }) foreach (int s in new[] { -1, 1 }) { Vector3 b = Vector3.Lerp(p, t, q), e = b + (d * .7f + x * s * .75f).normalized * h * .2f; Tube(new[] { b, e }, new[] { .016f * size, .01f * size }, 3, tone, .3f, .1f); } }
        }
        public void Fingers(Vector3 foot, float size, int tone) { int n = 9 + (int)(R() * 5f); for (int i = 0; i < n; i++) { float a = i * 2.4f, far = .07f * Mathf.Sqrt(i) * size, h = (.42f - far * .5f + .16f * R()) * size; Vector3 b = foot + new Vector3(Mathf.Cos(a) * far, -.05f, Mathf.Sin(a) * far), t = b + new Vector3(Mathf.Cos(a) * far * .9f, h, Mathf.Sin(a) * far * .9f); float w = .05f * size; Tube(new[] { b, Vector3.Lerp(b, t, .8f), t }, new[] { w * .8f, w, w * .6f }, 6, tone, .65f, .06f); } }
        public void SeaRock(Vector3 foot, float size) { for (int i = 0; i < 3; i++) { float a = R() * 6.28f, far = i == 0 ? 0f : size * .85f; Ball(foot + new Vector3(Mathf.Cos(a) * far, size * (i == 0 ? .05f : -.02f), Mathf.Sin(a) * far), size * (i == 0 ? 1f : .55f + .2f * R()), i == 1 ? Tone.SeaRock2 : Tone.SeaRock, 9, .62f); } }
        public void Pebbles(Vector3 foot) { int n = 1 + (int)(R() * 3f); for (int i = 0; i < n; i++) Ball(foot + new Vector3((R() - .5f) * .6f, 0f, (R() - .5f) * .6f), .07f + .09f * R(), R() < .5f ? Tone.SeaRock2 : Tone.Wall, 6, .55f); }
        public void Star(Vector3 foot, float size, int tone) { float turn = R() * 6f; Vector3 top = foot + Vector3.up * .06f; for (int i = 0; i < 10; i++) { Vector3 P(int k) { float a = turn + k * Mathf.PI / 5f, q = size * (k % 2 == 0 ? 1f : .42f); return foot + new Vector3(Mathf.Cos(a) * q, .015f, Mathf.Sin(a) * q); } Face(Vector3.up, tone, (top, .08f), (P(i), .35f), (P(i + 1), .35f)); } }
        void Leaf(Vector3 foot, Vector3 lean, float tall, float wide, int tone, int parts, float sway, float time) { Vector3 side = Vector3.Cross(lean + Vector3.up * .01f, Vector3.up).normalized * wide * .5f; if (side.sqrMagnitude < 1e-6f) side = Vector3.right * wide * .5f; int f = at.Count; for (int i = 0; i <= parts; i++) { float t = i / (float)parts, w = i == parts ? .12f : Mathf.Lerp(.75f, 1f, Mathf.Sin(t * 3f)); Vector3 p = foot + Vector3.up * tall * t * (1f - .12f * t) + lean * t * t; for (int s = -1; s <= 1; s += 2) { int q = Dot(p + side * s * w, tone, Mathf.Lerp(.72f, .08f, t) + (s > 0 ? .1f : 0f)); wood[q] = new Vector4(sway * t * t, time, 0f, 0f); } } for (int i = 0; i < parts; i++) { int k = f + i * 2; Join(k, k + 1, k + 3); Join(k, k + 3, k + 2); } }
        public void SeaGrass(Vector3 foot, float tall) { if (tall < .12f) return; int n = 7 + (int)(R() * 4f); float time = foot.x * .5f + foot.z * .3f; for (int i = 0; i < n; i++) { float a = R() * 6.28f; Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Leaf(foot + o * .2f * R(), o * tall * (.25f + .3f * R()), tall * (.65f + .4f * R()), .08f, R() < .6f ? Tone.SeaGreen : Tone.SeaGreen2, 3, tall * .16f, time + R() * .5f); } }
        public void Kelp(Vector3 foot, float tall)
        {
            float time = foot.x * .5f + foot.z * .3f; Vector3 lean = new Vector3(R() - .5f, 0f, R() - .5f) * .3f; int n = Mathf.Max(4, Mathf.RoundToInt(tall / .17f)); for (int i = 0; i < n; i++) { float t = (i + .5f) / n, a = i * 2.5f; Vector3 p = foot + Vector3.up * tall * .86f * t + lean * t * t, o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); int f = at.Count; float len = .6f * (1.1f - .5f * t), sway = tall * .13f * t * t; Vector3 s = Vector3.Cross(o, Vector3.up) * .15f, mid = p + o * len * .5f + Vector3.up * len * .32f, tip = p + o * len + Vector3.up * len * .22f; float[] v = { .7f, .3f, .38f, .1f }; Vector3[] q = { p, mid - s, mid + s, tip }; for (int k = 0; k < 4; k++) { int d = Dot(q[k], i % 2 == 0 ? Tone.Kelp : Tone.Kelp2, v[k] - t * .06f); wood[d] = new Vector4(sway + (k == 3 ? .03f : 0f), time, 0f, 0f); } Join(f, f + 1, f + 2); Join(f + 1, f + 3, f + 2); }
        }
        /// <summary>A small fish that looks along x, at this height; the shader lets it swim.</summary>
        public void Fish(float y, float len, int tone)
        {
            Vector3 P(float x, float h, float z) => new(x * len, y + h * len, z * len); Vector3 nose = P(.5f, 0f, 0f), top = P(.08f, .24f, 0f), low = P(.08f, -.2f, 0f), l = P(.12f, .02f, -.13f), r = P(.12f, .02f, .13f), end = P(-.32f, .02f, 0f); foreach (var s in new[] { l, r }) { Vector3 n = s == l ? Vector3.back : Vector3.forward; Face(n + Vector3.up, tone, (nose, .2f), (top, .05f), (s, .15f)); Face(n + Vector3.down, tone, (nose, .3f), (low, .5f), (s, .15f)); Face(n + Vector3.up, tone, (end, .2f), (top, .05f), (s, .15f)); Face(n + Vector3.down, tone, (end, .4f), (low, .5f), (s, .15f)); }
            Face(Vector3.up + Vector3.forward, tone, (end, .4f), (P(-.58f, .2f, .05f), .1f), (P(-.48f, 0f, 0f), .3f)); Face(Vector3.up + Vector3.forward, tone, (end, .4f), (P(-.58f, -.17f, -.05f), .1f), (P(-.48f, 0f, 0f), .3f));
        }
    }
}
