using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

// The east side of the island: a sea wall with sharp boulders at its foot, and a breakwater with a small lighthouse to fish from.
internal static partial class PulauPrototipe
{
    static readonly Vector2[] Mole = P(1344,803, 1366,812, 1391,825, 1407,845, 1414,868);
    const float MoleHigh = 1.25f, MoleHalf = 8f, HeadReach = 34f, WallLine = 9f, LampHigh = 11.6f, WalkFrom = 11f, WalkTo = 31f;
    static Vector2 Head => Mole[^1];

    /// <summary>Pixels to the walkway of the breakwater; below zero on it.</summary>
    static float MoleAway(Vector2 p)
    {
        if (p.x < 1270f || p.y < 730f || p.y > 990f) return 90f; float d = 999f; for (int i = 0; i + 1 < Mole.Length; i++) d = Mathf.Min(d, Away(p, Mole[i], Mole[i + 1])); return Mathf.Min(d - MoleHalf, (p - Head).magnitude - HeadReach);
    }
    static float OnMole(Vector2 p, float h)
    {
        float e = MoleAway(p); if (e > 60f) return h; if (h > MoleHigh) return Mathf.Lerp(MoleHigh, h, Smooth(0f, 24f, e)); // on land: a ramp
        return Mathf.Max(h, e <= 0f ? MoleHigh : MoleHigh - 4.6f * Smooth(0f, 26f, e) - .5f * Smooth(0f, 3f, e) - 6f * Smooth(20f, 60f, e));
    }

    static float WallShare(Vector2 p) => p.x < 1290f ? 0f : Smooth(432f, 446f, p.y) * (1f - Smooth(812f, 834f, p.y));
    /// <summary>How high the levelled strip behind the wall lies: flat, and down to the beach in the south.</summary>
    static float EastHigh(Vector2 p) => Mathf.Lerp(3.1f, 1.75f, Smooth(735f, 792f, p.y));
    static float EastFlat(Vector2 p, float h) { if (p.x < 1270f || p.y < 440f || p.y > 830f) return h; return Mathf.Lerp(h, EastHigh(p), (1f - Smooth(52f, 78f, coast[p])) * Smooth(440f, 500f, p.y) * (1f - Smooth(806f, 830f, p.y))); }
    /// <summary>Pixels to the paved walk along the sea; below zero on it.</summary>
    static float Promenade(Vector2 p) => WallShare(p) < .6f ? 90f : Mathf.Max(WalkFrom - 2f - coast[p], coast[p] - WalkTo - 17f) /* as far as the road */;
    static float OnSeaWall(Vector2 p, float h)
    {
        float share = WallShare(p), inland; if (share <= 0f || (inland = coast[p]) > 56f || inland < -14f) return h;
        float top = EastHigh(p), low = Mathf.Min(-.5f, inland < 0f ? h : 0f), made = inland > WallLine ? Mathf.Lerp(top, h, Smooth(36f, 56f, inland)) : Mathf.Lerp(low, top, Smooth(WallLine - 1.6f, WallLine, inland)); return Mathf.Lerp(h, made, share);
    }
    // The line of the wall, the way inland at each point, and the paved links from the walk to the road.
    static List<Vector2> seaLine = new(), seaLand = new(); static List<(Vector2 a, Vector2 b, float half)> seaLinks = new(); const float WalkEdge = 20f;
    static void MeasureSea()
    {
        seaLinks = new(); var line = new List<Vector2>(); for (float y = 438f; y <= 828f; y += 4f) { float x = 1440f; while (x > 1290f && coast[new Vector2(x, y)] < WallLine) x -= .25f; var p = new Vector2(x, y); if (MoleAway(p) > 1f) line.Add(p); }
        for (int pass = 0; pass < 10; pass++) { var old = line.ToArray(); for (int i = 1; i + 1 < old.Length; i++) if ((old[i + 1] - old[i]).magnitude < 9f && (old[i] - old[i - 1]).magnitude < 9f) line[i] = (old[i - 1] + old[i] * 2f + old[i + 1]) * .25f; }
        seaLand = new(); for (int i = 0; i < line.Count; i++) { int a = i, b = i; for (int k = 0; k < 3; k++) { if (a > 0 && (line[a] - line[a - 1]).magnitude < 9f) a--; if (b + 1 < line.Count && (line[b + 1] - line[b]).magnitude < 9f) b++; } Vector2 w = line[b] - line[a], q = new Vector2(-w.y, w.x).normalized; if (coast[line[i] + q * 5f] < coast[line[i] - q * 5f]) q = -q; seaLand.Add(q); }
        seaLine = line; int skip = line.FindIndex(p => p.y > 446f), n = line.Count(p => p.y > 446f && p.y < Mole[0].y - 8f);
        for (int g = 12; g + 3 < n; g += 24) { Vector2 q = line[skip + g], w = seaLand[skip + g]; for (float o = WalkEdge; o < WalkEdge + 34f; o += 1f) if (roads[q + w * o] < RoadWidth * .5f - 1f) { seaLinks.Add((q + w * WalkEdge, q + w * o, 14f)); break; } }
    }
    static bool OnWall(Vector2 p) => p.x > 1270f && seaLinks.Any(l => Away(p, l.a, l.b) < l.half) || WallShare(p) > .4f && coast[p] < WalkTo + 1.5f || MoleAway(p) < 1.5f;

    static void SeaWall(Transform island, StringBuilder log)
    {
        var root = new GameObject("Tembok Laut").transform; root.SetParent(island, false); var r = new System.Random(77); float R() => (float)r.NextDouble(); Material rough = Painted(Granite(false));
        void Stop(Vector3 a, Vector3 b, float tall = 1.5f, float thick = .35f) { var go = new GameObject("Batas"); go.transform.SetParent(root, false); go.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * tall * .5f, Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.z - a.z))); go.AddComponent<BoxCollider>().size = new Vector3(thick, tall, new Vector2(b.x - a.x, b.z - a.z).magnitude + .1f); }
        MasonryPaint(); var line = seaLine; var face = new Shape(); var cap = new Shape();
        // The wall: sandstone bricks, a smooth cap, and a post now and then.
        var part = new List<(Vector3 p, Vector3 n)>(); int posts = 0; void Close() { if (part.Count > 1) { BrickWall(face, cap, part, 3.9f, .5f, .2f); BrickPost(face, cap, part[0].p, part[0].n, 3.9f, .72f, .33f); BrickPost(face, cap, part[^1].p, part[^1].n, 3.9f, .72f, .33f); posts += 2; } part.Clear(); }
        for (int i = 0; i < line.Count; i++)
        {
            Vector2 land = seaLand[i], q = line[i] + land * 1.5f; if (i > 0 && (line[i] - line[i - 1]).magnitude > 12f) Close(); Vector3 at = InWorld(line[i], High(q) + .02f), n = new(-land.x, 0f, land.y); if (part.Count > 0) Stop(part[^1].p, at); part.Add((at, n)); if (part.Count > 6 && i % 16 == 8 && i + 6 < line.Count) { BrickPost(face, cap, at, n, 3.9f, .72f, .33f); posts++; }
        }
        Close();
        // Boulders with sharp points, heaped against wall and breakwater.
        Shape heap = new(); var heaps = new Dictionary<Vector2Int, Shape>(); int sharp = 0;
        void Spike(Vector2 p, float size, Vector2 lean) { var key = Vector2Int.FloorToInt(p / 70f); if (!heaps.TryGetValue(key, out heap)) heaps[key] = heap = new(); Sharp(heap, InWorld(p, Mathf.Max(High(p), -1.5f) - .12f * size), size, new Vector3(lean.x, 0f, -lean.y), r); sharp++; }
        var taken = new List<Vector3>(); bool Room(Vector2 p, float size) { float d = size * 2.1f; if (taken.Any(t => ((Vector2)t - p).sqrMagnitude < (d + t.z) * (d + t.z) * .8f)) return false; taken.Add(new Vector3(p.x, p.y, d)); return true; }
        for (int i = 0; i < 9000; i++) { Vector2 p = new(1290f + R() * 140f, 440f + R() * 392f); float c = coast[p]; if (c > WallLine - 2.6f || c < -10f || WallShare(p) < .5f || MoleAway(p) < 4f) continue; float size = Mathf.Lerp(1.25f, .75f, R() * R() + (c < -4f ? .3f : 0f)); if (!Room(p, size)) continue; Vector2 slope = new(coast[p - Vector2.right * 3f] - coast[p + Vector2.right * 3f], coast[p - Vector2.up * 3f] - coast[p + Vector2.up * 3f]); Spike(p, size, slope.normalized); }
        for (int i = 0; i < 14000; i++) { Vector2 p = new(1330f + R() * 150f, 780f + R() * 150f); float e = MoleAway(p); if (e < 2.2f || e > 16f || coast[p] > 7f) continue; float size = Mathf.Lerp(1.3f, .8f, R() * R() + (e > 10f || e < 4f ? .3f : 0f)); if (!Room(p, size)) continue; Vector2 slope = new(MoleAway(p + Vector2.right * 2f) - MoleAway(p - Vector2.right * 2f), MoleAway(p + Vector2.up * 2f) - MoleAway(p - Vector2.up * 2f)); Spike(p, size, slope.normalized); }
        foreach (var (key, s) in heaps) s.Put($"Batu_Lancip_{key.x}_{key.y}", root, rough, false);
        // The floor of the breakwater, its kerb and what keeps one from falling off.
        var flat = new Shape(); var small = new Shape(); var strip = new Shape(); var path = Even(Mole.ToList(), 5f); Vector3 head = InWorld(Head, MoleHigh); float far = HeadReach * Metre, half = MoleHalf * Metre;
        Vector3 Cross2(int i) { Vector2 w = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]; return Vector3.Cross(Vector3.up, new Vector3(w.x, 0f, -w.y).normalized); }
        float run = 0f; var left = new List<(Vector3, Vector3)>(); var right = new List<(Vector3, Vector3)>();
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Vector3 a = InWorld(path[i], MoleHigh), b = InWorld(path[i + 1], MoleHigh), x = Cross2(i), z = Cross2(i + 1); float len = (b - a).magnitude; if ((path[i] - Head).magnitude < HeadReach - 6f) break;
            void Lane(Shape s, float o0, float o1, float up, bool plain) => Flat(s, a + x * o0, b + z * o0, b + z * o1, a + x * o1, up, plain, run, run + len, o0, o1); float inner = half - .5f; Lane(flat, -inner + .1f, inner - .1f, .035f, true); foreach (int k in new[] { -1, 1 }) { Lane(strip, k * (inner - .1f), k * inner, .045f, true); Lane(small, k * inner, k * (half + .1f), .035f, false); } run += len;
            if (coast[(path[i] + path[i + 1]) * .5f] > 8f || (path[i + 1] - Head).magnitude < HeadReach + .5f) continue; foreach (int k in new[] { -1, 1 }) { var side = k < 0 ? left : right; if (side.Count == 0) side.Add((a + x * k * (half + .14f), x * k)); side.Add((b + z * k * (half + .14f), z * k)); Stop(a + x * k * (half + .14f), b + z * k * (half + .14f), 1.2f, .2f); }
        }
        foreach (var side in new[] { left, right }) { BrickWall(face, cap, side, .7f, .24f, .14f); BrickPost(face, cap, side[0].Item1, side[0].Item2, .7f, .5f, .26f); }
        Vector3 Way(float t) => new(Mathf.Cos(t), 0f, Mathf.Sin(t));
        // Rings round the tower, which stands exactly in the middle: setts, flags, setts.
        void Round_(Shape s, float r0, float r1, float up, bool plain) { float round = Mathf.Max(1f, Mathf.Round(Mathf.PI * (r0 + r1) / 2.4f)) * 2.4f; for (int k = 0; k < 48; k++) { float t = k * Mathf.PI / 24f, u = (k + 1) * Mathf.PI / 24f; Flat(s, head + Way(t) * r0, head + Way(t) * r1, head + Way(u) * r1, head + Way(u) * r0, up, plain, r0, r1, round * k / 48f, round * (k + 1) / 48f); } }
        Round_(small, 1.9f, 3.1f, .04f, false); Round_(strip, 3.1f, 3.22f, .05f, true); Round_(flat, 3.22f, far - 1f, .045f, true); Round_(strip, far - 1f, far - .88f, .05f, true); Round_(small, far - .88f, far + .1f, .04f, false);
        var ringed = new List<(Vector3, Vector3)>(); int first = 0; bool Out(int k) { Vector3 m = Way((k + .5f) * Mathf.PI / 24f); Vector2 on = Head + new Vector2(m.x, -m.z) * HeadReach; return Enumerable.Range(0, Mole.Length - 1).Min(i => Away(on, Mole[i], Mole[i + 1])) < MoleHalf + 1.2f; } while (!Out(first)) first++; while (Out(first)) first++;
        for (int k = first; k < first + 48 && !Out(k); k++) { Vector3 d = Way(k * Mathf.PI / 24f), e = Way((k + 1) * Mathf.PI / 24f); if (ringed.Count == 0) ringed.Add((head + d * (far + .14f), d)); ringed.Add((head + e * (far + .14f), e)); Stop(head + d * (far + .14f), head + e * (far + .14f), 1.2f, .2f); }
        ringed.Reverse(); BrickWall(face, cap, ringed, .7f, .24f, .14f); foreach (var e in new[] { ringed[0], ringed[^1] }) BrickPost(face, cap, e.Item1, e.Item2, .7f, .5f, .26f);
        var tower = new Craft(9); LightTower(tower); var light = Made(root, "Mercusuar", tower, head, 0f); var c2 = light.AddComponent<CapsuleCollider>(); c2.radius = 2.2f; c2.height = 14f; c2.center = Vector3.up * 5f;
        var gear = new Craft(12); gear.Rods(new Vector3(-2.2f, 0f, -5.7f), 3); gear.Rods(new Vector3(4.7f, 0f, -3.5f), 2); gear.Bench(new Vector3(3.3f, 0f, -2.3f)); gear.Bench(new Vector3(-3.3f, 0f, -2.3f)); gear.Pail(new Vector3(-2.9f, 0f, -5f), true); gear.Pail(new Vector3(4.1f, 0f, -3.9f), false); gear.Tackle(new Vector3(-1.4f, 0f, -5f)); gear.Urn(new Vector3(-1.5f, 0f, -2.75f), 1f, Tone.CoralPink); gear.Urn(new Vector3(1.5f, 0f, -2.75f), 1f, Tone.CoralLilac); Made(root, "Alat Mancing", gear, head, 0f);
        foreach (int k in new[] { -1, 1 }) { var seat = new GameObject("Bangku"); seat.transform.SetParent(root, false); seat.transform.position = head + new Vector3(k * 3.3f, .3f, -2.3f); seat.AddComponent<BoxCollider>().size = new Vector3(1.7f, .7f, .5f); }
        SeaWalk(root, line, flat, small, strip, log);
        face.Put("Tembok_Bata_Laut", root, bricks, false); cap.Put("Tutup_Tembok_Laut", root, caps, false); flat.Put("Batu_Pipih_Laut", root, flags, false); small.Put("Batu_Kotak_Laut", root, setts, false); strip.Put("Batu_Tepi_Laut", root, strips, false);
        // Where the fish are: beyond the stones, south and east of the head.
        foreach (var (name, id, d) in new[] { ("Pemecah Ombak Selatan", "prototipe-ombak-selatan", new Vector3(-1.5f, 0f, -11.4f)), ("Pemecah Ombak Timur", "prototipe-ombak-timur", new Vector3(11.4f, 0f, -2.5f)) }) { var go = new GameObject("Spot Mancing " + name); go.transform.SetParent(root, false); Vector3 p = head + d; p.y = Sea; go.transform.position = p; var spot = go.AddComponent<FishingSpot>(); spot.ConfigureLocation(FishingWaterType.Ocean, name, 2.2f); var so = new UnityEditor.SerializedObject(spot); so.FindProperty("spotId").stringValue = id; so.ApplyModifiedPropertiesWithoutUndo(); }
        log.AppendLine($"tembok laut {line.Count * 4 * Metre:0} m, {posts} tiang, {sharp} batu lancip");
    }

    /// <summary>A split boulder: a crooked foot, a shoulder and a point that is off the middle.</summary>
    static void Sharp(Shape s, Vector3 foot, float size, Vector3 lean, System.Random r)
    {
        float R() => (float)r.NextDouble(); int n = 5 + r.Next(3); float turn = R() * 6.28f, tall = size * (r.Next(3) == 0 ? 1.15f + .5f * R() : .6f + .45f * R()); var low = new Vector3[n]; var mid = new Vector3[n]; Vector3 side = new Vector3(R() - .5f, 0f, R() - .5f) * .95f * size + lean * .22f * size, tip = foot + Vector3.up * tall + side, inside = foot + Vector3.up * tall * .3f; float cut = .42f + .16f * R();
        for (int i = 0; i < n; i++) { float a = turn + (i + .35f * (R() - .5f)) * Mathf.PI * 2f / n; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); low[i] = foot - Vector3.up * .35f * size + d * size * (.68f + .22f * R()); mid[i] = foot + Vector3.up * tall * (cut + .2f * (R() - .5f)) + side * .45f + d * size * (.46f + .24f * R()); }
        Vector3 top = tip + new Vector3(R() - .5f, -.12f, R() - .5f) * .35f * size; void T(Vector3 a, Vector3 b, Vector3 c) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b); s.Tri(a, b, c, Vector2.zero, Vector2.up, Vector2.right); }
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; T(low[i], low[j], mid[j]); T(low[i], mid[j], mid[i]); Vector3 peak = i < n / 2 ? tip : top; T(mid[i], mid[j], peak); } T(tip, top, mid[n / 2]); T(tip, top, mid[0]);
    }

    static GameObject Made(Transform parent, string name, Craft c, Vector3 at, float turn, Material look = null)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f)); go.GetComponent<MeshFilter>().sharedMesh = Keep(c.Loose()); go.GetComponent<MeshRenderer>().sharedMaterial = look != null ? look : homePaint; return go;
    }

    /// <summary>The paved walk behind the wall: stones, benches that look at the sea, pots, lamps, a border of flowers and an arbour.</summary>
    static void SeaWalk(Transform root, List<Vector2> line, Shape flat, Shape small, Shape strip, StringBuilder log)
    {
        int skip = line.FindIndex(p => p.y > 446f), n = line.Count(p => p.y > 446f && p.y < Mole[0].y - 8f); var land = seaLand.GetRange(skip, n); line = line.GetRange(skip, n);
        Vector2 P(int i, float o) => line[i] + land[i] * o; Vector3 V(int i, float o, float up = 0f) { Vector2 p = P(i, o); return InWorld(p, High(p) + up); } bool Gap(int i) => i % 24 is >= 9 and <= 14; int things = 0;
        const float From = .8f, Edge = WalkEdge; int part = 0; float run = 0f; void Band(Shape s, int i, float o0, float o1, float up, bool plain) => Flat(s, V(i, o0), V(i + 1, o0), V(i + 1, o1), V(i, o1), up, plain, run, run + (V(i + 1, 10f) - V(i, 10f)).magnitude, o0 * Metre, o1 * Metre);
        void Block(GameObject go, Vector3 size, Vector3 centre) { var b = go.AddComponent<BoxCollider>(); b.size = size; b.center = centre; }
        for (int first = 0; first + 1 < n; first += 24)
        {
            var c = new Craft(40 + part); int last = Mathf.Min(n - 1, first + 24);
            for (int i = first; i < last; i++)
            {
                if ((line[i + 1] - line[i]).magnitude > 12f) continue;
                Band(small, i, From, From + 3f, .035f, false); Band(strip, i, From + 3f, From + 3.6f, .045f, true); Band(flat, i, From + 3.6f, Edge - 3.6f, .035f, true); Band(strip, i, Edge - 3.6f, Edge - 3f, .045f, true); Band(small, i, Edge - 3f, Edge, .035f, false);
                if (Gap(i)) { float end = Edge; int g = i / 24 * 24; foreach (var (a0, b0, _) in seaLinks) if ((a0 - P(Mathf.Min(n - 1, g + 12), Edge)).magnitude < 12f) end = Edge + (b0 - a0).magnitude; if (end > Edge + 1f) { Band(small, i, Edge, end - .8f, .03f, false); Band(strip, i, end - .8f, end, .045f, true); } run += (V(i + 1, 10f) - V(i, 10f)).magnitude; continue; }
                run += (V(i + 1, 10f) - V(i, 10f)).magnitude;
                // A low kerb with flowers behind it.
                Vector3 a = V(i, Edge + .8f, .07f), b = V(i + 1, Edge + .8f, .07f); c.Box((a + b) * .5f, (b - a) * .47f, Vector3.up * .13f, Vector3.Cross((b - a).normalized, Vector3.up) * .11f, i % 2 == 0 ? Tone.Stone : Tone.Stone2, .2f);
                int colour = ((i / 4) % 5) switch { 0 => Tone.CoralPink, 1 => Tone.White, 2 => Tone.CoralLilac, 3 => Tone.Yellow, _ => Tone.CoralOrange };
                for (int k = 0; k < 4; k++) { float o = Edge + 2.4f + 2f * (k % 2) + .7f * c.R(); if (roads[P(i, o)] < RoadWidth * .5f + 1f) continue; Vector3 q = Vector3.Lerp(V(i, o), V(i + 1, o), (k + c.R() * .6f) / 4f); if (k == 3) c.Tulip(q, colour); else c.Posy(q, colour); }
            }
            Made(root, $"Jalan Tepi Laut {part++}", c, Vector3.zero, 0f);
        }
        for (int i = 3; i + 3 < n; i += 6)
        {
            Vector3 sea = V(i, 0f) - V(i, 6f); sea.y = 0f; float turn = Quaternion.LookRotation(-sea).eulerAngles.y; Vector3 at = V(i, 3.6f, .03f); things++; var c = new Craft(90 + i);
            switch (i / 6 % 4)
            {
                case 0: StreetLamp(root, "Lampu_Laut", V(i, 2.6f, .02f), turn - 90f); break;
                case 1: c.Trough(1f, i % 24 < 12 ? Tone.CoralPink : Tone.Yellow); Block(Made(root, "Bak Bunga", c, at, turn), new Vector3(2.1f, 1f, .7f), Vector3.up * .5f); break;
                case 2: c.Bench(Vector3.zero, true); c.Urn(new Vector3(-1.35f, 0f, 0f), .85f, Tone.CoralOrange); c.Urn(new Vector3(1.35f, 0f, 0f), .85f, Tone.CoralLilac); Block(Made(root, "Bangku Laut", c, at, turn), new Vector3(3.2f, 1f, .6f), Vector3.up * .5f); break;
                default: c.Urn(Vector3.zero, 1.15f, Tone.White); c.Topiary(new Vector3(0f, .62f, 0f), 1.5f); Block(Made(root, "Pot Pohon", c, at, turn), new Vector3(.8f, 1.6f, .8f), Vector3.up * .8f); break;
            }
        }
        for (int i = 8; i < n; i += 24) foreach (int k in new[] { 0, 7 }) { if (i + k >= n) continue; var c = new Craft(300 + i + k); c.Urn(Vector3.zero, 1f, i % 48 < 24 ? Tone.CoralPink : Tone.Yellow); Block(Made(root, "Pot Gerbang", c, V(i + k, Edge + 1.6f, .02f), 0f), new Vector3(.7f, .9f, .7f), Vector3.up * .45f); things++; }
        // The arbour across the walk.
        foreach (float y in new[] { 540f, 676f }) { int i = 0; for (int k = 0; k < n; k++) if (Mathf.Abs(line[k].y - y) < Mathf.Abs(line[i].y - y)) i = k; Vector3 ahead = V(i, 0f) - V(i, 6f); ahead.y = 0f; var c = new Craft(500 + i); c.Arbour(3.5f, 3.2f); var go = Made(root, "Pergola Bunga", c, V(i, (From + Edge) * .5f, .02f), Quaternion.LookRotation(ahead).eulerAngles.y + 90f); foreach (int s in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Block(go, new Vector3(.3f, 2.6f, .3f), new Vector3(s * 1.75f, 1.3f, z * 1.4f)); things++; }
        log.AppendLine($"jalan tepi laut {n * 4 * Metre:0} m, {things} hiasan");
    }

    static void LightTower(Craft c)
    {
        // A stone foot, then bands of plaster where the bricks show through here and there.
        float Rad(float y) => Mathf.Lerp(1.95f, 1.2f, (y - 1.5f) / 8.7f); void Ring(float y, float h, float wide, float swell, float share, System.Func<int> tone, float from = 0f) { float r = Rad(Mathf.Max(1.5f, y + h * .5f)) + (y < 1.5f ? .2f - y * .1f : 0f); int k = Mathf.RoundToInt(r * 6.283f / wide); for (int i = 0; i < k; i++) { if (c.R() > share) continue; float t = (i + from) * Mathf.PI * 2f / k; Vector3 n = new(Mathf.Cos(t), 0f, Mathf.Sin(t)); c.Stone(new Side(n * (r - .03f), Vector3.Cross(n, Vector3.up), n), 0f, y, r * 6.283f / k * .97f, h * .96f, swell, tone()); } }
        c.Round(Vector3.zero, Tone.Stone2, 20, 2.3f, -.3f, 2.12f, .4f, 2f, 1.5f); for (int row = 0; row < 4; row++) Ring(-.04f + row * .39f, .39f, .74f, .045f, 1f, () => c.R() < .55f ? Tone.Stone : c.R() < .7f ? Tone.Stone2 : Tone.Pale, row % 2 * .5f);
        c.Round(Vector3.zero, Tone.Stone, 20, 2.04f, 1.48f, 2.14f, 1.54f, 2.12f, 1.68f, 1.95f, 1.72f);
        for (int i = 0; i < 6; i++) { float a = 1.7f + i * 1.42f, b = a + 1.42f; bool pale = i % 2 == 0; c.Round(Vector3.zero, pale ? Tone.White : Tone.Red, 20, Rad(a), a, Rad((a + b) * .5f) + .015f, (a + b) * .5f, Rad(b), b); for (int row = 0; row < 4; row++) Ring(a + .08f + row * .32f, .26f, .5f, .035f, .17f, () => pale ? (c.R() < .5f ? Tone.Cream : Tone.Pale) : c.R() < .5f ? Tone.RoofRed : Tone.Rose, row % 2 * .5f); }
        c.Round(Vector3.zero, Tone.Stone, 20, Rad(10.1f) + .02f, 10.05f, 1.45f, 10.25f, 1.42f, 10.4f, 1f, 10.42f);
        for (int k = 0; k < 12; k++) { float t = k * Mathf.PI / 6f; Vector3 n = new(Mathf.Cos(t), 0f, Mathf.Sin(t)); c.Beam(n * 1.15f + Vector3.up * 9.75f, n * 1.9f + Vector3.up * 10.42f, .16f, .14f, n, Tone.Timber); } c.Round(Vector3.zero, Tone.Plank, 20, 1.95f, 10.4f, 2.05f, 10.44f, 2.05f, 10.56f, 1.95f, 10.6f, .6f, 10.6f);
        for (int k = 0; k < 16; k++) { float t = k * Mathf.PI / 8f, u = (k + 1) * Mathf.PI / 8f; Vector3 a = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * 1.9f, b = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u)) * 1.9f; c.Beam(a + Vector3.up * 10.58f, a + Vector3.up * 11.42f, .09f, .09f, a, Tone.Timber); foreach (float y in new[] { 10.98f, 11.4f }) c.Beam(a + Vector3.up * y, b + Vector3.up * y, .09f, .08f, a + b, Tone.Timber); }
        c.Round(Vector3.zero, Tone.Red, 16, 1.02f, 10.6f, 1.02f, 10.95f, .95f, 11f); c.Round(Vector3.zero, Tone.Yellow, 14, .84f, 10.95f, .88f, 11.5f, .84f, 12.3f); for (int k = 0; k < 8; k++) { float t = k * Mathf.PI / 4f, u = (k + 1) * Mathf.PI / 4f; Vector3 a = new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * .92f, b = new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u)) * .92f; c.Beam(a + Vector3.up * 10.9f, a + Vector3.up * 12.35f, .1f, .1f, a, Tone.Dark); c.Beam(a + Vector3.up * 11.65f, b + Vector3.up * 11.65f, .06f, .06f, a + b, Tone.Dark); }
        // The cap: rows of rounded tiles.
        c.Round(Vector3.zero, Tone.RoofRed, 20, .9f, 12.28f, 1.42f, 12.2f, 1.38f, 12.36f, .95f, 12.95f, .42f, 13.4f, .14f, 13.62f); for (int row = 0; row < 5; row++) { float y = 12.26f + row * .25f, r = Mathf.Lerp(1.4f, .42f, row / 4.4f); int k = Mathf.RoundToInt(r * 6.283f / .36f); for (int i = 0; i < k; i++) { float t = (i + row * .5f) * Mathf.PI * 2f / k; Vector3 n = new(Mathf.Cos(t), 0f, Mathf.Sin(t)); c.Beam(n * r + Vector3.up * y, n * (r - .3f) + Vector3.up * (y + .33f), .33f, .07f, n + Vector3.up, c.R() < .7f ? Tone.RoofRed : Tone.Red, .16f + .22f * c.R()); } }
        c.Round(Vector3.zero, Tone.Yellow, 8, .1f, 13.55f, .07f, 14.1f, .02f, 14.5f); c.Ball(Vector3.up * 13.78f, .2f, Tone.Yellow, 9, 1f);
        c.Door(new Side(new Vector3(0f, 0f, -2.13f), Vector3.right, Vector3.back), 0f, 1.15f, 2.15f, Tone.RoofTeal, false); foreach (var (y, a) in new[] { (4.7f, 0f), (7.5f, 0f), (6.1f, 62f), (6.1f, -62f) }) { Vector3 n = Quaternion.Euler(0f, a, 0f) * Vector3.back; c.Window(new Side(n * (Rad(y + .5f) - .02f), Quaternion.Euler(0f, a, 0f) * Vector3.right, n), 0f, y, .72f, 1.05f, true, a == 0f && y < 5f); }
        foreach (int k in new[] { -1, 1 }) c.Box(new Vector3(0f, .06f, -2.55f), Vector3.right * .95f, Vector3.up * .09f, Vector3.forward * .4f, Tone.Stone, .2f);
        // Ivy that climbs one side.
        for (int i = 0; i < 150; i++) { float y = 4.6f * c.R() * c.R() + .1f, t = -.62f + (c.R() - .5f) * Mathf.Lerp(1.15f, .3f, y / 4.7f) + .1f * y; Vector3 n = new(Mathf.Cos(t), 0f, Mathf.Sin(t)); c.Ball(n * (y < 1.6f ? 2.15f : Rad(y) + .05f) + Vector3.up * y, .1f + .1f * c.R(), i % 11 == 0 ? Tone.White : c.R() < .55f ? Tone.Leaf : Tone.Leaf2, 6, .8f); }
    }

    sealed partial class Craft
    {
        /// <summary>A tuft with three or four round blossoms.</summary>
        public void Posy(Vector3 p, int tone) { p.y -= .02f; float s = .8f + .4f * R(); Ball(p + Vector3.up * .1f * s, .15f * s, R() < .5f ? Tone.Leaf : Tone.Leaf2, 6, .85f); for (int k = 0; k < 4; k++) { float a = k * 1.7f + R(); Ball(p + new Vector3(Mathf.Cos(a) * .11f, .2f + .06f * R(), Mathf.Sin(a) * .11f) * s, .062f * s, tone, 5, .8f); } }
        void Blooms(Vector3 c, Vector3 reach, int leaves, int tone) { for (int i = 0; i < leaves; i++) { Vector3 d = new((R() - .5f) * 2f, R(), (R() - .5f) * 2f); d = Vector3.Scale(d.normalized * (.55f + .45f * R()), reach); Ball(c + d * .8f, .13f + .06f * R(), i % 3 == 0 ? Tone.Leaf2 : Tone.Leaf, 6, .85f); if (i % 2 == 0) Ball(c + d * 1.12f + Vector3.up * .05f, .07f + .025f * R(), i % 8 == 0 ? Tone.White : tone, 5, .85f); } }
        public void Urn(Vector3 p, float s, int tone) { Round(p, Tone.RoofRed, 14, .17f * s, 0f, .2f * s, .03f * s, .3f * s, .28f * s, .31f * s, .44f * s, .36f * s, .46f * s, .36f * s, .55f * s, .29f * s, .55f * s, .27f * s, .48f * s); Round(p, Tone.Mustard, 14, .307f * s, .3f * s, .317f * s, .34f * s, .309f * s, .38f * s); Round(p, Tone.Coffee, 10, .29f * s, .49f * s, .001f, .51f * s); if (tone != Tone.White || s < 1.1f) Blooms(p + Vector3.up * .56f * s, new Vector3(.34f, .32f, .34f) * s, 20, tone); }
        public void Topiary(Vector3 p, float s) { Tube(new[] { p, p + new Vector3(.02f, .5f * s, 0f) }, new[] { .05f, .04f }, 6, Tone.Dark, .4f, .3f, false); for (int k = 0; k < 2; k++) { Vector3 c = p + Vector3.up * (.48f + k * .5f) * s; float r = (k == 0 ? .3f : .21f) * s; Ball(c, r, Tone.Leaf, 9, .95f); for (int i = 0; i < 26; i++) { Vector3 d = new Vector3(R() - .5f, R() - .4f, R() - .5f).normalized; Ball(c + d * r * .9f, .075f * s, i % 7 == 0 ? Tone.White : R() < .5f ? Tone.Leaf2 : Tone.Leaf, 5, .85f); } } }
        /// <summary>A long stone trough full of flowers; x along the wall.</summary>
        public void Trough(float half, int tone) { foreach (int s in new[] { -1, 1 }) { for (int k = 0; k < 4; k++) Box(new Vector3(-half + (k + .5f) * half * .5f, .22f, s * .27f), Vector3.right * (half * .25f - .012f), Vector3.up * .22f, Vector3.forward * .07f, k % 2 == 0 ? Tone.Stone : Tone.Stone2, .25f + .1f * R()); Box(new Vector3(s * half, .22f, 0f), Vector3.right * .07f, Vector3.up * .22f, Vector3.forward * .3f, Tone.Stone); Box(new Vector3(0f, .46f, s * .28f), Vector3.right * (half + .1f), Vector3.up * .035f, Vector3.forward * .1f, Tone.Stone, .12f); Box(new Vector3(s * half, .46f, 0f), Vector3.right * .1f, Vector3.up * .035f, Vector3.forward * .28f, Tone.Stone, .12f); } Face(Vector3.up, Tone.Coffee, (new Vector3(-half, .4f, -.22f), .5f), (new Vector3(half, .4f, -.22f), .5f), (new Vector3(half, .4f, .22f), .5f), (new Vector3(-half, .4f, .22f), .5f)); for (int k = 0; k < 4; k++) Blooms(new Vector3(-half + (k + .5f) * half * .5f, .44f, 0f), new Vector3(.28f, .34f, .26f), 10, k % 2 == 0 ? tone : Tone.CoralLilac); }
        /// <summary>Timber posts with beams across and flowers that hang over them; one walks through along z.</summary>
        public void Arbour(float wide, float deep) { float w = wide * .5f, d = deep * .44f; foreach (int s in new[] { -1, 1 }) { foreach (int z in new[] { -1, 1 }) { Beam(new Vector3(s * w, -.1f, z * d), new Vector3(s * w, 2.6f, z * d), .2f, .2f, Vector3.right * s, Tone.Timber); Box(new Vector3(s * w, .12f, z * d), Vector3.right * .19f, Vector3.up * .14f, Vector3.forward * .19f, Tone.Stone); Beam(new Vector3(s * w, 2.05f, z * d), new Vector3(s * (w - .5f), 2.55f, z * d), .13f, .13f, Vector3.back, Tone.Timber); } Beam(new Vector3(s * w, 2.65f, -deep * .62f), new Vector3(s * w, 2.65f, deep * .62f), .17f, .18f, Vector3.right * s, Tone.Timber); } for (int i = 0; i < 7; i++) { float z = Mathf.Lerp(-deep * .55f, deep * .55f, i / 6f); Beam(new Vector3(-w - .4f, 2.8f, z), new Vector3(w + .4f, 2.8f, z), .13f, .14f, Vector3.back, Tone.Plank); } for (int i = 0; i < 190; i++) { bool post = i % 4 == 0; int s = R() < .5f ? -1 : 1; Vector3 p = post ? new Vector3(s * w, R() * 2.7f, d * (i % 8 == 0 ? 1 : -1)) + new Vector3(R() - .5f, 0f, R() - .5f) * .3f : new Vector3(s * (w + .35f) * (1f - R() * R() * .8f), 2.86f + .14f * R(), (R() - .5f) * deep * 1.15f); Ball(p, .13f + .09f * R(), R() < .5f ? Tone.Leaf : Tone.Leaf2, 6, .8f); if (i % 2 == 0) Ball(p + new Vector3((R() - .5f) * .2f, post ? .05f : R() < .4f ? -.2f : .13f, (R() - .5f) * .2f), .085f, i % 6 == 0 ? Tone.White : Tone.Pink, 5, .85f); } }
        /// <summary>Of the size of the player, who is 1.5 m tall: the seat is .4 m high.</summary>
        public void Bench(Vector3 p, bool rest) { const float k = .87f; Bench(p); if (!rest) return; foreach (int s in new[] { -1, 1 }) Beam(p + new Vector3(s * .6f, .4f, .2f) * k, p + new Vector3(s * .6f, .95f, .32f) * k, .08f, .07f, Vector3.right, Tone.Dark); for (int i = 0; i < 2; i++) Beam(p + new Vector3(-.8f, .64f + i * .2f, .26f + i * .04f) * k, p + new Vector3(.8f, .64f + i * .2f, .26f + i * .04f) * k, .13f, .045f, Vector3.back, Tone.Plank); }
        public void Rods(Vector3 p, int n) { for (int i = 0; i < n; i++) { Vector3 a = p + new Vector3(i * .62f, 0f, 0f), d = new Vector3(i % 2 == 0 ? -.55f : .5f, .8f, -.4f).normalized; Beam(a, a + Vector3.up * .55f, .07f, .07f, Vector3.back, Tone.Dark); Vector3 b = a + Vector3.up * .3f - d * .12f, m = b + d * 1.2f, t = b + d * 2.3f - Vector3.up * .22f; Tube(new[] { b, b + d * .3f }, new[] { .045f, .04f }, 6, Tone.Rope, .3f, .2f); Tube(new[] { b + d * .3f, m, t }, new[] { .034f, .026f, .014f }, 5, i % 2 == 0 ? Tone.Blue : Tone.Red, .3f, .2f); Ball(b + d * .34f - Vector3.up * .06f, .05f, Tone.Iron, 7, 1f); } }
        public void Bench(Vector3 p) { const float k = .87f; foreach (int s in new[] { -1, 1 }) Box(p + new Vector3(s * .6f, .2f, 0f) * k, Vector3.right * .06f, Vector3.up * .2f * k, Vector3.forward * .155f, Tone.Dark); for (int i = 0; i < 3; i++) Box(p + new Vector3(0f, .43f, (i - 1) * .15f) * k, Vector3.right * .8f * k, Vector3.up * .026f, Vector3.forward * .059f, Tone.Plank); }
        public void Pail(Vector3 p, bool full) { Round(p, Tone.Blue, 12, .001f, .01f, .15f, .01f, .2f, .3f, .215f, .32f, .19f, .3f, .17f, .2f); Tube(Enumerable.Range(0, 7).Select(i => { float a = i / 6f * Mathf.PI; return p + new Vector3(Mathf.Cos(a) * .2f, .31f + Mathf.Sin(a) * .17f, .03f); }).ToArray(), Enumerable.Repeat(.009f, 7).ToArray(), 4, Tone.Iron, .3f, .3f); if (full) for (int i = 0; i < 3; i++) { float a = i * 2.1f; Vector3 q = p + new Vector3(Mathf.Cos(a) * .07f, .2f, Mathf.Sin(a) * .07f); Tube(new[] { q, q + new Vector3(Mathf.Cos(a) * .05f, .16f, Mathf.Sin(a) * .05f), q + new Vector3(Mathf.Cos(a) * .08f, .24f, Mathf.Sin(a) * .08f) }, new[] { .05f, .045f, .012f }, 6, i == 1 ? Tone.CoralOrange : Tone.Stone, .3f, .15f); } else Round(p, Tone.CoralMint, 12, .18f, .21f, .001f, .22f); }
        public void Tackle(Vector3 p) { Box(p + Vector3.up * .11f, Vector3.right * .22f, Vector3.up * .11f, Vector3.forward * .13f, Tone.Sage); Box(p + Vector3.up * .24f, Vector3.right * .23f, Vector3.up * .025f, Vector3.forward * .14f, Tone.Timber); Beam(p + new Vector3(-.07f, .3f, 0f), p + new Vector3(.07f, .3f, 0f), .03f, .03f, Vector3.up, Tone.Iron); }
    }
}
