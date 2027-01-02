using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Rounded boulders, log stairs, the pond with its waterfall, stepping stones and plants of the prototype island.
internal static partial class PulauPrototipe
{
    // ---- Where the water is ----

    static readonly Vector2 Pond = new(566, 505), PondSize = new(34, 28);
    static readonly Vector2 CrossWest = new(420, 682), CrossEast = new(464, 690);   // stepping stones over the river
    const float FallTop = 5f, FallLine = 477.5f, ShoreDeck = .72f, CrossHigh = .42f;

    static float PondOut(Vector2 p) { Vector2 d = p - Pond; return (new Vector2(d.x / PondSize.x, d.y / PondSize.y).magnitude - 1f) * PondSize.y; }
    /// <summary>Pixels to the middle of the river; the pond counts as river.</summary>
    static float Wet(Vector2 p) => Mathf.Min(Mathf.Min(river[p], PondOut(p) + RiverHalf), FarmWet(p));
    /// <summary>Pixels to the plank walk that bends round the pond; below zero on it.</summary>
    static float DeckAway(Vector2 p)
    {
        float turn = Mathf.Atan2(p.y - Pond.y, Pond.x - p.x) * Mathf.Rad2Deg, over = Mathf.Max(-42f - turn, turn - 26f) /* on the side of the farm */;
        return Mathf.Max(Mathf.Abs(PondOut(p) - 6f) - 6.5f, over * .6f);
    }

    /// <summary>River bed, pond, the ledge the water falls from, and the shore under the plank walk.</summary>
    static float OnWater(Vector2 p, float h)
    {
        h = Mathf.Lerp(h, FallTop + .3f, 1f - Smooth(12f, 36f, (p - new Vector2(Pond.x, 454f)).magnitude));
        float wet = Wet(p) + 1.6f * Noise(p, 17f) * Smooth(0f, 20f, PondOut(p));
        float steep = (1f - Smooth(8f, 22f, PondOut(p))) * Smooth(2f, 18f, Pond.y - p.y); steep = Mathf.Max(steep, .8f * Smooth(-8f, 0f, Mathf.Max(estate[p], wood[p]))); steep = Mathf.Max(steep, .55f * (1f - Smooth(20f, 30f, WoodPondOut(p)))); // the rock side of the pond, and the level farm
        h = Mathf.Lerp(h, Mathf.Min(h, .35f), 1f - Smooth(RiverHalf + 1f, RiverHalf + Mathf.Lerp(20f, 7f, steep), wet));
        h = Mathf.Lerp(h, -1.1f, 1f - Smooth(RiverHalf - 9f, RiverHalf + 2f, wet));
        return Mathf.Lerp(h, ShoreDeck, 1f - Smooth(0f, PondOut(p) < 0f ? 3f : 12f, DeckAway(p)));
    }

    // ---- Boulders ----

    static readonly List<(Vector2 at, float size)> foam = new();
    static readonly List<(Vector2 at, float high, float size)> rockTops = new();
    static int rockCount;

    static Vector2 Jitter(int i, int j, float size)
    {
        var r = new System.Random(i * 7919 + j * 104729 + (int)(size * 10f));
        return new Vector2((i + .5f + ((float)r.NextDouble() - .5f) * .7f + (j & 1) * .5f) * size, (j + .5f + ((float)r.NextDouble() - .5f) * .7f) * size);
    }

    /// <summary>Boulders that fit together: every cell for which choose gives a foot and a top becomes one stone.</summary>
    static void Boulders(float size, float loose, System.Func<Vector2, System.Random, (float foot, float top)?> choose)
    {
        for (int j = 0; j * size < Sheet.y - Margin; j++)
            for (int i = 0; i * size < Sheet.x - Margin; i++)
            {
                Vector2 at = Jitter(i, j, size);
                var random = new System.Random(i * 31 + j * 977 + (int)size);
                if (choose(at, random) is not { } span || span.top - span.foot < .3f) continue;
                var edge = new List<Vector2> { at + new Vector2(-2, -2) * size, at + new Vector2(2, -2) * size, at + new Vector2(2, 2) * size, at + new Vector2(-2, 2) * size };
                for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) if (a != 0 || b != 0) edge = Cut(edge, at, Jitter(i + a, j + b, size), 0f);
                if (loose > 0f) for (int k = 0; k < edge.Count; k++) edge[k] = Vector2.Lerp(edge[k], at + (edge[k] - at).normalized * size * .5f, loose);
                for (int k = 0; k < edge.Count; k++) for (int n = 0; n < 14 && Closed(edge[k]) < 4.5f; n++) edge[k] = Vector2.Lerp(edge[k], at, .12f);
                Boulder(at, edge, span.foot, span.top, random);
            }
    }

    static void RockAreas(Transform island, StringBuilder log)
    {
        stoneRoot = new GameObject("Batu").transform; stoneRoot.SetParent(island, false); foam.Clear(); rockTops.Clear(); rockCount = 0;
        // The wall in the north.
        Boulders(15f, .2f, (at, r) =>
        {
            float there = Wall(at, out _), closed = Closed(at);
            if (there < .4f || closed < 8f || closed > 17f || coast[at] < 8f || r.NextDouble() > .42 || Round(at, Pool, PoolSize) < 12f) return null;
            float low = Foot(at, 5f); return (low - .4f, low + Mathf.Lerp(.9f, 2.7f, (float)r.NextDouble()));
        });
        int wall = rockCount;
        // The banks beside the roads, wherever they do not stand between the camera and whoever walks there.
        Boulders(10f, 0f, (at, r) =>
        {
            float closed = Closed(at);
            if (closed < 7f || closed > 20f || Noise(at, 62f) < .22f || North(at) < .45f || r.NextDouble() < .86 || Wet(at) < RiverHalf + 14f || coast[at] < 16f || sand[at] > -12f || Wall(at, out _) > .1f) return null;
            Vector2 away = new(Closed(at + Vector2.right * 2f) - Closed(at - Vector2.right * 2f), Closed(at + Vector2.up * 2f) - Closed(at - Vector2.up * 2f));
            if (away.normalized.y > .3f) return null;
            float low = Foot(at, 9f);
            return (low - .8f, Mathf.Max(High(at), low + 1.1f) + Mathf.Lerp(.35f, 1f, (float)r.NextDouble()) - (closed < 12f ? .55f * (float)r.NextDouble() : 0f));
        });
        int banks = rockCount;
        // Both sides of the river, now big, now small, with grass in between.
        Boulders(9f, .15f, (at, r) =>
        {
            float wet = Wet(at);
            if (wet < RiverHalf - 1.5f || wet > RiverHalf + 11f || Noise(at + Vector2.one * 300f, 40f) < -.2f || Closed(at) < 6f || PondOut(at) < 18f || coast[at] < 4f) return null;
            return (-1.2f, Mathf.Clamp(High(at), .1f, 2.6f) + Mathf.Lerp(.25f, .95f, (float)r.NextDouble()));
        });
        // Round the pond; the tallest stones stand on both sides of the waterfall.
        Boulders(11f, 0f, (at, r) =>
        {
            float o = PondOut(at), side = Mathf.Abs(at.x - Pond.x);
            if (o < -3f || o > 17f || DeckAway(at) < 9f || Closed(at) < 8f || river[at] < RiverHalf + 2f) return null;
            if (at.y < Pond.y && side < 11f && o < 26f) return null; // left open for the water
            float top = at.y < Pond.y ? Mathf.Lerp(FallTop + 1.3f, 1.4f, Smooth(12f, 48f, side)) : 1.1f;
            return (-1.2f, top * Mathf.Lerp(o < 5f ? .45f : .85f, o < 5f ? .85f : 1.1f, (float)r.NextDouble()));
        });
        RidgeRocks();
        void Lone(Vector2 at, float reach, float foot, float top)
        {
            var edge = Enumerable.Range(0, 9).Select(k => at + new Vector2(Mathf.Cos(k * .698f), Mathf.Sin(k * .698f)) * reach * (1f + .25f * Noise(at + Vector2.one * k * 9f, 7f))).ToList();
            Boulder(at, edge, foot, top, new System.Random((int)(at.x * 13f + at.y * 7f)));
        }
        // Where the stream above the fall comes out from under the rocks, and two that split it at the bottom.
        Lone(new Vector2(560, 447), 9f, 4f, FallTop + 1.8f); Lone(new Vector2(573, 449), 8f, 4f, FallTop + 1.4f); Lone(new Vector2(567, 440), 10f, 4f, FallTop + 2.4f);
        CascadeRocks(Lone);
        Lone(new Vector2(549, 512), 3.6f, -1.2f, .5f); Lone(new Vector2(545, 506), 2.6f, -1.2f, .35f);
        // Round the pool of the old tree.
        for (int i = 0; i < 26; i++)
        {
            float a = (i * 13.85f + 6f * Noise(new Vector2(i * 31f, 5f), 9f)) * Mathf.Deg2Rad; Vector2 at = Pool + new Vector2(Mathf.Cos(a) * (PoolSize.x + 1f), Mathf.Sin(a) * (PoolSize.y + 1f));
            if ((at - Circle).magnitude < CircleReach + 6f || Mathf.Abs(Mathf.Abs(at.x - Pool.x + 1f) - 26f) < 7f && at.y < Pool.y - 20f) continue;
            float big = 3.2f + 3f * Mathf.Abs(Noise(at + Vector2.one * 77f, 8f)) + (at.y < Pool.y ? 1.6f : 0f); Lone(at, big, ShrineHigh - 1f, ShrineHigh + big * .17f);
        }
        // Single stones in the stream.
        List<Vector2> stream = Even(Curve(River, false), 26f);
        for (int i = 3; i < stream.Count - 2; i++)
        {
            Vector2 way = (stream[i + 1] - stream[i]).normalized, at = stream[i] + new Vector2(-way.y, way.x) * (i % 2 == 0 ? 5f : -4.5f);
            if (Bridges.Any(b => (b.at - at).magnitude < 24f) || Away(at, CrossWest, CrossEast) < 13f || PondOut(at) < 12f) continue;
            Lone(at, 2.6f + 1.6f * Mathf.Abs(Noise(at, 9f)), -1.2f, .3f + .3f * Mathf.Abs(Noise(at, 5f)));
        }
        // Stepping stones: flat, close enough to walk over.
        Vector2 over = CrossEast - CrossWest, across = new Vector2(-over.y, over.x).normalized;
        for (int i = 0; i < 8; i++)
        {
            Vector2 at = CrossWest + over * ((i + .5f) / 8f) + across * (i % 2 == 0 ? 2.6f : -2.2f);
            FlatStone(at, 4.2f + .5f * Noise(at, 5f), CrossHigh, i);
            if (i % 2 == 1) FlatStone(at + across * 6.6f, 2.6f, CrossHigh - .08f, i + 20);
        }

        int triangles = stoneRoot.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3);
        log.AppendLine($"batu {rockCount} (tebing {wall}, tepi jalan {banks - wall}), {triangles} segitiga");
    }

    static float Foot(Vector2 at, float reach) => Mathf.Min(High(at), Mathf.Min(Mathf.Min(High(at + Vector2.right * reach), High(at - Vector2.right * reach)), Mathf.Min(High(at + Vector2.up * reach), High(at - Vector2.up * reach))));

    // ---- Wood ----

    /// <summary>A round log from a to b; its pale cut ends show.</summary>
    static void Log(Shape s, Vector3 a, Vector3 b, float thick)
    {
        const int sides = 8;
        Vector3 way = (b - a).normalized, x = Vector3.Cross(way, Mathf.Abs(way.y) > .8f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(x, way);
        float length = (b - a).magnitude; int first = s.at.Count;
        for (int k = 0; k <= sides; k++)
        {
            float t = k * Mathf.PI * 2f / sides; Vector3 off = (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * thick;
            s.at.Add(a + off * 1.05f); s.at.Add(b + off * .95f); s.uv.Add(new(k / (float)sides, 0f)); s.uv.Add(new(k / (float)sides, length * .5f));
            if (k == sides) { s.seam.Add((s.at.Count - 2, first)); s.seam.Add((s.at.Count - 1, first + 1)); }
            if (k > 0) { int c = s.at.Count - 4; s.Face(c, c + 1, c + 3, (a + b) * .5f); s.Face(c, c + 3, c + 2, (a + b) * .5f); }
        }
        foreach (var (end, out_) in new[] { (a, -way), (b, way) })
        {
            int c = s.at.Count; s.at.Add(end + out_ * .015f); s.uv.Add(new(.5f, .5f));
            for (int k = 0; k <= sides; k++) { float t = k * Mathf.PI * 2f / sides; s.at.Add(end + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * thick); s.uv.Add(new(.5f + .03f * Mathf.Cos(t), .5f + .03f * Mathf.Sin(t))); if (k > 0) s.Face(c, c + k, c + k + 1, end - out_); }
        }
    }

    /// <summary>One step of the stairs down a slope: a log across the path between two short posts.</summary>
    static void LogStep(Shape s, Vector2 p, Vector2 way, float half, float high, int seed)
    {
        var r = new System.Random(seed); float R() => (float)r.NextDouble() - .5f;
        Vector2 side = new(-way.y, way.x);
        Vector2 a = p - side * (half + R() * 1.6f) + way * R() * 1f, b = p + side * (half + R() * 1.6f) + way * R() * 1f;
        Log(s, InWorld(a, high + .03f + R() * .05f), InWorld(b, high + .03f + R() * .05f), .15f);
        foreach (Vector2 end in new[] { p - side * (half - 1.6f), p + side * (half - 1.6f) })
        {
            Vector2 at = end + way * 1.35f;
            Log(s, InWorld(at, high - .5f), InWorld(at + new Vector2(R(), R()) * .3f, high + .3f + R() * .12f), .135f);
        }
    }

    static void WoodStairs(Transform island)
    {
        var s = new Shape();
        const float step = 3.2f; // pixels between logs
        int seed = 1;
        foreach (Flight f in flights.Where(f => f.kind == Climb.Wood))
        {
            int count = Mathf.Max(3, Mathf.RoundToInt((f.to - f.from) / step));
            for (int k = 0; k <= count; k++) { float along = Mathf.Lerp(f.from, f.to, k / (float)count); Vector2 p = f.Point(along, out Vector2 way); LogStep(s, p, -way, RoadWidth * .5f, f.At(along), seed++); }
        }
        for (int i = StoneStairs; i < Stairs.Length; i++)
        {
            var stair = Stairs[i]; Vector2 way = stair.foot - stair.top;
            if (stair.foot == CrossEast) continue;
            int count = Mathf.Max(3, Mathf.RoundToInt(way.magnitude / step));
            for (int k = 0; k <= count; k++) LogStep(s, stair.top + way * k / count, way.normalized, stair.width * .5f, Mathf.Lerp(stairHighs[i], stairLows[i], k / (float)count), seed++);
        }
        s.Put("Tangga_Kayu", island, Bark(), false);

        StoneSteps(island);

        // The plank walk round the pond.
        var deck = new Shape(); var deckRoot = new GameObject("Jalan Papan Kolam").transform; deckRoot.SetParent(island, false);
        for (float turn = -41f; turn < 25f; turn += 1.75f)
        {
            float a = turn * Mathf.Deg2Rad; Vector2 way = new(-Mathf.Cos(a), Mathf.Sin(a)), rim = Vector2.zero;
            for (float d = 20f; d < 80f; d += .5f) if (PondOut(Pond + way * d) > 6f) { rim = Pond + way * d; break; }
            Vector3 c = InWorld(rim, ShoreDeck + .03f), across = new Vector3(way.x, 0f, -way.y), unused = default;
            int k = Mathf.RoundToInt(turn / 1.75f);
            Plank(deckRoot, c + Vector3.up * .012f * (k % 3), across * (1.3f + .05f * (k % 2)), .118f * (rim - Pond).magnitude / 34f, k + 60);
            if (k % 6 == 0) foreach (float o in new[] { -1.2f, 1.2f }) Log(deck, c + across * o - Vector3.up * 1.4f, c + across * o - Vector3.up * .02f, .12f);
        }
        deck.Put("Tiang_Papan_Kolam", island, Bark(), false);
    }

    // ---- Falling water and foam ----

    static Material WaterPaint(string name, float mode, System.Action<Material> more = null)
    {
        string path = $"{Home}/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Nature Paradise/Waterfall")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Mode", mode); more?.Invoke(m); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    static void PondWater(Transform island)
    {
        Fall(island, "Air_Terjun_Kolam", new Vector2(Pond.x, FallLine), FallTop, 0f, 3f, 447f); Cascade(island);

        // White water: under the fall, and round every stone that stands in the stream.
        var white = new Shape();
        void Disc(Vector2 at, float x, float z, float lift)
        {
            int c = white.at.Count; Vector3 o = InWorld(at, .05f + lift); white.at.Add(o); white.uv.Add(Vector2.one * .5f);
            for (int k = 0; k <= 18; k++) { float a = k * Mathf.PI * 2f / 18f; white.at.Add(o + new Vector3(Mathf.Cos(a) * x, 0f, Mathf.Sin(a) * z)); white.uv.Add(new(.5f + .5f * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a))); if (k > 0) white.tri.AddRange(new[] { c, c + k + 1, c + k }); }
        }
        foreach (var (at, size) in foam) Disc(at, size, size, .001f * (white.at.Count % 7));
        Quiet(white.Put("Buih_Sungai", island, WaterPaint("M_Buih_Sungai", 1f), false));

        // An unseen floor between the stepping stones, so nobody falls through.
        var floor = new GameObject("Pijakan Sungai (tidak terlihat)"); floor.transform.SetParent(island, false);
        Vector3 west = InWorld(CrossWest, CrossHigh), east = InWorld(CrossEast, CrossHigh);
        floor.transform.SetPositionAndRotation((west + east) * .5f - Vector3.up * .1f, Quaternion.LookRotation(east - west));
        floor.AddComponent<BoxCollider>().size = new Vector3(3.4f, .2f, (east - west).magnitude + 1.4f);
    }

    /// <summary>A curtain of water that faces the camera, and the stream that brings it from (x, back) to the edge.</summary>
    static void Fall(Transform island, string name, Vector2 edge, float top, float bottom, float wide, float back)
    {
        var kit = AssetDatabase.LoadAssetAtPath<HighFallsKit>(Root + "/Resources/World/High Falls.asset");
        string path = Home + "/M_Air_Terjun_Kolam.mat"; var falling = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (falling == null) { falling = new Material(kit.fallMaterial); AssetDatabase.CreateAsset(falling, path); }
        falling.SetColor("_Top_Color", new Color(.34f, .72f, .86f, 0f)); falling.SetColor("_Bottom_Color", new Color(.52f, .88f, .92f, 0f)); // as HighFalls sets it on Pulau C
        falling.SetFloat("_Fall_Speed", .26f); falling.SetFloat("_Noise_Threshold", .5f); falling.SetFloat("_Emissive", .2f); falling.SetFloat("_Opacity_Top", .58f); falling.SetFloat("_Opacity_Bottom", .42f);
        EditorUtility.SetDirty(falling);

        Vector3 lip = InWorld(edge, 0f); var s = new Shape();
        float tall = (top - bottom) / kit.fall.bounds.max.y, across = wide / kit.fall.bounds.size.x;
        s.at.AddRange(kit.fall.vertices.Select(o => new Vector3(lip.x - o.x * across, Sea + bottom + o.y * tall, lip.z - (o.z - kit.fallLip) * .3f - .1f))); s.uv.AddRange(kit.fall.uv); s.tri.AddRange(kit.fall.triangles);
        _ = s; // the falling water itself: Cascade

        var stream = new Shape();
        for (int i = 0; i <= 8; i++)
            for (int j = 0; j <= 4; j++)
            {
                float k = i / 8f, u = j / 4f;
                var on = new Vector2(edge.x + (u - .5f) * wide * Mathf.Lerp(1.7f, 2.3f, k), Mathf.Lerp(back, edge.y + 1.2f, k)); stream.at.Add(InWorld(on, k > .85f ? top + .04f : Mathf.Max(High(on), top) + .1f)); stream.uv.Add(new(u, k));
                if (i > 0 && j > 0) { int c = stream.at.Count - 1; Vector3 under = stream.at[c] - Vector3.up * 3f; stream.Face(c, c - 1, c - 6, under); stream.Face(c, c - 6, c - 5, under); }
            }

        var white = new Shape(); Vector3 o0 = InWorld(edge + new Vector2(0f, 4f), bottom + .05f); white.at.Add(o0); white.uv.Add(Vector2.one * .5f);
        for (int k = 0; k <= 18; k++) { float a = k * Mathf.PI / 9f; white.at.Add(o0 + new Vector3(Mathf.Cos(a) * wide * .85f, 0f, Mathf.Sin(a) * Mathf.Min(1.6f, wide * .7f))); white.uv.Add(new(.5f + .5f * Mathf.Cos(a), .5f + .5f * Mathf.Sin(a))); if (k > 0) white.Face(0, k, k + 1, o0 - Vector3.up); }
    }

    static void Quiet(GameObject go) { var r = go.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }

    // ---- Plants ----

    static void Plants(Transform island, StringBuilder log)
    {
        var parent = new GameObject("Tanaman").transform; parent.SetParent(island, false);
        const string meadow = Root + "/mesh/World/Meadow/";
        (GameObject prefab, float wide)[] Kit(params string[] names) => names.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(meadow + n + ".prefab")).Where(p => p != null).Select(p =>
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(p); var b = copy.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            Object.DestroyImmediate(copy); return (p, Mathf.Max(.1f, Mathf.Max(b.size.x, b.size.z)));
        }).ToArray();
        var bushes = Kit("Semak Hijau 1", "Semak Hijau 2", "Semak Hijau 3", "Semak Limau 1", "Semak Limau 2");
        var ferns = Kit("Semak Hijau 1", "Rumput Daun", "Semak Limau 1");
        var flowers = Kit("Bunga Pink", "Bunga Kuning", "Bunga Ungu", "Bunga Oranye", "Daisy");
        var random = new System.Random(4711); float R() => (float)random.NextDouble();
        int count = 0;
        void Put((GameObject prefab, float wide)[] kit, int pick, Vector2 p, float high, float wide)
        {
            var (prefab, own) = kit[pick % kit.Length];
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(InWorld(p, high - .04f), Quaternion.Euler(0f, R() * 360f, 0f));
            go.transform.localScale = prefab.transform.localScale * (wide / own);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (kit != bushes) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            count++;
        }
        bool Rocky(Vector2 p, float reach) => rockTops.Any(t => (t.at - p).sqrMagnitude < reach * reach);
        for (float y = 30f; y < 1060f; y += 9f)
            for (float x = 30f; x < 1420f; x += 9f)
            {
                var p = new Vector2(x + R() * 8f, y + R() * 8f);
                float closed = Closed(p), chance = R(), kind = R(); int patch = Mathf.Abs(Mathf.RoundToInt(Noise(p, 55f) * 9f));
                if (closed < 4.6f || coast[p] < 14f || sand[p] > -6f || Outside(p, Quay) < 8f) continue;
                float wet = Wet(p), wall = Wall(p, out _), h = High(p);
                if (wet < RiverHalf + 16f)
                {
                    if (wet < RiverHalf + 4f || h < .3f || chance > .5f) continue;
                    if (kind < .34f && closed > 7f) Put(bushes, patch, p, h, 1.6f + R() * 1.3f); else if (kind < .7f) Put(ferns, patch, p, h, 1f + R() * .7f); else Put(flowers, patch, p, h, 1f + R() * .7f);
                }
                else if (wall > .4f)
                {
                    if (closed > 13f) // the ledges
                    {
                        if (closed < 40f && chance < .5f && Mathf.Abs(High(p + Vector2.up * 3f) - h) < .5f && Mathf.Abs(High(p - Vector2.up * 3f) - h) < .5f) Put(bushes, patch, p, h, 1.6f + R() * 1.6f);
                        continue;
                    }
                    if (chance > .5f) continue; // the foot of the wall
                    if (kind < .55f && closed > 7f) Put(bushes, patch, p, h, 2f + R() * 1.6f); else if (kind < .8f) Put(ferns, patch, p, h, .9f + R() * .6f); else Put(flowers, patch, p, h, 1f + R() * .7f);
                }
                else if (closed < 9f)
                {
                    if (chance > .2f + .16f * Noise(p, 80f)) continue; // beside the roads
                    if (kind < .3f) Put(ferns, patch, p, h, .7f + R() * .4f); else Put(flowers, patch, p, h, 1f + R() * .7f);
                }
                else if (closed < 24f && Rocky(p, 14f) && chance < .22f) Put(kind < .7f ? bushes : ferns, patch, p, h, 1.6f + R() * 1.3f); // behind the boulders
            }
        for (int i = 0; i < 70; i++)
        {
            float a = R() * 360f * Mathf.Deg2Rad; Vector2 p = Shrine + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (46f + R() * 22f);
            if (Round(p, Pool, PoolSize) < 5f || (p - Circle).magnitude < CircleReach + 7f || Mathf.Abs(p.x - 724f) < 26f && p.y > 236f) continue;
            var kit = i % 3 == 0 ? bushes : i % 3 == 1 ? flowers : ferns; Put(kit, i / 3, p, High(p), kit == bushes ? 1.6f + R() * 1.2f : 1f + R() * .6f);
        }
        log.AppendLine($"tanaman {count}");
    }
}
