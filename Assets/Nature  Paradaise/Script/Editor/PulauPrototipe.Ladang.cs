using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// The player's own farm in the west: level ground of 64 x 60 plots with cliffs in the north, walls of rock in the east and west,
// the river and its pond in the south-east, a low fence in the south. Behind the western rocks lies a strip of wood with a hidden brook.
// Two gates only: the bridge in the east, and the road to the seaside park in the south.
internal static partial class PulauPrototipe
{
    const float FarmHigh = 2f, WoodHigh = 1.7f; // metres above the sea
    static readonly Vector2[] Estate = P(130,326, 200,298, 296,240, 440,234, 500,262, 512,330, 506,420, 511,470, 504,520, 490,560, 474,590, 466,622, 444,656, 400,664, 140,664, 110,640, 108,480, 110,380);
    static readonly Vector2[] Wood = P(40,352, 60,334, 82,330, 82,560, 70,564, 58,560, 46,520, 34,460, 32,400);
    /// <summary>What may be tilled: 320 x 300 pixels are 64 x 60 plots of one metre.</summary>
    static readonly Rect Tilth = new(118, 345, 320, 300);
    static readonly Vector2[] Lily = P(113,603, 140,595, 166,601, 178,621, 174,642, 150,654, 125,650, 111,630);
    static readonly Vector2[] Brook = P(72,326, 58,350, 50,400, 48,450, 54,500, 62,545, 58,575, 42,600);
    const float BrookHalf = 7f;
    static readonly Vector2 LogWest = new(33, 453), LogEast = new(66, 447); // a fallen tree over the brook
    static readonly Vector2 SouthGate = new(372, 668);

    /// <summary>Walls of rock beside the farm: the line of the crest, half the width at the foot, and how far it stands above the farm.</summary>
    static readonly (Vector2[] line, float half, float tall)[] Ridges =
    {
        (P(522,250, 530,300, 532,350, 529,400, 536,436, 548,448), 11f, 4.4f), // towards the square
        (P(606,458, 617,500, 607,544), 8f, 1.9f),                             // the far side of the pond
        (P(108,312, 97,350, 95,400, 96,426), 9f, 4.2f), (P(96,468, 95,520, 96,580, 98,625, 107,657, 116,670), 9f, 3.4f), (P(96,580, 84,600, 68,614), 8f, 2.4f),
    };
    /// <summary>Trodden earth on the farm: the lane round the plots, and the ways to the house, the pond, the bridge, the gate and the wood.</summary>
    static readonly Vector2[][] Lanes =
    {
        P(111,331, 452,331, 452,604, 445,628, 436,654, 190,654, 190,622, 184,592, 164,577, 111,577, 111,331), P(375,305, 375,343), P(443,462, 484,500, 497,540, 489,576, 480,590), P(484,500, 503,529), P(372,648, 372,668), P(117,440, 98,446, 70,447),
    };

    static Field2 estate, wood, lily, brook, lanes, trodden;

    /// <summary>Everything that stood here before belongs to the settlement now and waits for its place there: the west above the southern fence.</summary>
    static bool Mine(Vector2 p) => p.x < 564f && p.y > 150f && p.y < 664f && (p.x < 520f || p.y < 480f);

    static void MeasureEstate()
    {
        estate = Field2.Area(Estate.ToList(), 60f); wood = Field2.Area(Curve(Wood, true), 60f); lily = Field2.Area(Curve(Lily, true), 80f);
        brook = new Field2(80f); brook.Line(Curve(Brook, false), 80f);
        lanes = new Field2(60f); foreach (var l in Lanes) lanes.Line(l.ToList(), 60f); trodden = new Field2(60f); foreach (var l in Lanes.Skip(1)) trodden.Line(l.ToList(), 60f); trodden.Line(Curve(WoodTrail, false), 60f); // the way round the plots is kept free but stays green lanes.Line(Curve(WoodTrail, false), 60f); // the trail in the wood is trodden earth too
    }

    /// <summary>The lily pond and the brook, measured like the river: RiverHalf is the edge of the water.</summary>
    static float FarmWet(Vector2 p) => Mathf.Min(Mathf.Min(RiverHalf - lily[p], WoodPondOut(p) + RiverHalf), brook[p] - BrookHalf + RiverHalf);

    /// <summary>Below zero where one may walk: the farm and the wood as far as the water, the ways between them, the log.</summary>
    static float FarmAway(Vector2 p)
    {
        float dry = Mathf.Min(Wet(p) - RiverHalf - 3f, coast[p] - 12f);
        float d = -Mathf.Min(dry, Mathf.Max(estate[p], wood[p]));
        return Mathf.Min(d, Mathf.Min(Away(p, new(116, 441), new(76, 447)) - 7f, Away(p, LogWest, LogEast) - 4f));
    }

    /// <summary>Pixels to the foot of the nearest wall of rock; below zero in it.</summary>
    static float RidgeAway(Vector2 p) => RidgeAway(p, out _);
    static float RidgeAway(Vector2 p, out float tall)
    {
        float best = 90f; tall = 0f; if (p.x > 640f || p.y > 700f || p.y < 200f) return best;
        foreach (var r in Ridges) for (int i = 0; i + 1 < r.line.Length; i++) { float d = Away(p, r.line[i], r.line[i + 1]) - r.half; if (d < best) { best = d; tall = r.tall; } }
        return best;
    }

    /// <summary>Level ground for the farm and the wood.</summary>
    static float OnFarm(Vector2 p, float h)
    {
        h = Mathf.Lerp(h, FarmHigh, Smooth(-55f, -4f, estate[p]));
        h = Mathf.Lerp(h, WoodHigh + .25f * Noise(p, 26f), Smooth(-14f, 0f, wood[p]) * (1f - Smooth(-10f, 0f, estate[p])));
        return Mathf.Lerp(h, (FarmHigh + WoodHigh) * .5f, 1f - Smooth(8f, 14f, Away(p, new(104, 443), new(86, 446))));
    }

    static float OnRidges(Vector2 p, float h)
    {
        float away = RidgeAway(p, out float tall); if (away > 0f || tall <= 0f) return h;
        return Mathf.Max(h, Mathf.Lerp(h, FarmHigh + tall - .7f + .5f * Noise(p, 19f), Smooth(0f, 6f, -away)));
    }

    // ---- What stands there ----

    static void Farmstead(Transform island, StringBuilder log)
    {
        var root = new GameObject("Ladang Pemain").transform; root.SetParent(island, false); var r = new System.Random(6151); float R() => (float)r.NextDouble();
        Vector3 On(Vector2 p, float up = 0f) => InWorld(p, High(p) + up);

        var before = flowers.ToDictionary(f => f.Key, f => f.Value); flowers.Clear(); // these are already standing
        // The fence in the south stays low: the camera looks over it from there. The river closes the last piece.
        float fence = FarmFence(root, "Pagar Ladang", new(124, 668), SouthGate + new Vector2(-13f, 0f)) + FarmFence(root, "Pagar Ladang", SouthGate + new Vector2(13f, 0f), new(431, 668));
        FarmGate(root, "Gerbang Selatan Ladang", On(SouthGate), 0f, 2.5f);
        { var (at, turn, length) = Bridges[0]; Vector2 way = new(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad)), foot = at - way * (length * .5f + 5f); FarmGate(root, "Gerbang Jembatan Ladang", On(foot), 90f + turn, 2.5f); }

        // The east side: along the river to the bridge, and on to the rocks. The ways to the bridge and the pond stay open.
        {
            var (at, turn, length) = Bridges[0]; Vector2 way = new(Mathf.Cos(turn * Mathf.Deg2Rad), Mathf.Sin(turn * Mathf.Deg2Rad)), foot = at - way * (length * .5f + 5f), side = new(-way.y, way.x); if (side.y < 0f) side = -side; Vector2 gateLow = foot + side * 13f, gateHigh = foot - side * 13f;
            Vector2 Dry(Vector2 p) { for (int i = 0; i < 40 && (Wet(p) < RiverHalf + 5f || RidgeAway(p) < 1f); i++) p += new Vector2(-1f, 0f); return p; }
            void Run(params Vector2[] line) { for (int i = 0; i + 1 < line.Length; i++) { int n = Mathf.Max(1, Mathf.RoundToInt((line[i + 1] - line[i]).magnitude / 20f)); for (int k = 0; k < n; k++) { Vector2 a = Vector2.Lerp(line[i], line[i + 1], k / (float)n), b = Vector2.Lerp(line[i], line[i + 1], (k + 1f) / n); if (i > 0 || k > 0) a = Dry(a); if (i + 2 < line.Length || k + 1 < n) b = Dry(b); fence += FarmFence(root, "Pagar Timur", a, b); } } }
            Run(new(431, 668), new(449, 651), new(463, 624), gateLow); Run(gateHigh, Vector2.Lerp(gateHigh, new(505, 540), .8f)); Run(new(507, 519), new(510, 490), new(513, 465), new(524, 447));
        }

        // The deck along the edge of the lily pond, and the fallen tree over the brook.
        LilyDeck(root);
        {
            var s = new Shape(); float up = Mathf.Max(High(LogWest), High(LogEast)) - .12f; Vector3 a = InWorld(LogWest, up), b = InWorld(LogEast, up + .05f), way = (b - a).normalized; Log(s, a - way * .7f, b + way * .9f, .38f);
            Log(s, Vector3.Lerp(a, b, .8f), Vector3.Lerp(a, b, .8f) + new Vector3(.3f, .75f, -.75f), .1f); Log(s, Vector3.Lerp(a, b, .22f), Vector3.Lerp(a, b, .22f) + new Vector3(-.25f, .6f, .8f), .09f); s.Put("Batang_Tumbang", root, Bark(), false);
            var floor = new GameObject("Titian Batang (tidak terlihat)"); floor.transform.SetParent(root, false); floor.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * .26f, Quaternion.LookRotation(way)); floor.AddComponent<BoxCollider>().size = new Vector3(1.1f, .2f, (b - a).magnitude + 1f);
        }

        // The wood: trees at both edges with the path left open, bushes and ferns under them.
        string[] kinds = { "P_OakTree_07_Summer", "P_BirchTree_06_Summer", "P_BirchTree_02_Summer", "P_BirchTree_07_Summer" }; float[] sizes = { .6f, .66f, .6f, .58f }; var trees = new List<Vector2>(); int plants = 0;
        void Tree(Vector2 p, int kind, float size)
        {
            if (Wet(p) < RiverHalf + 3f || coast[p] < 8f) return; var go = Stand(root, Birch2(kinds[kind]), On(p, -.08f), R() * 360f, Vector3.one * (sizes[kind] * size)); trees.Add(p); crowns.Add(On(p));
            foreach (var m in go.GetComponentsInChildren<MeshRenderer>()) m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; float real = go.transform.lossyScale.y; var c = go.AddComponent<CapsuleCollider>(); c.radius = .3f / real; c.height = 3f / real; c.center = Vector3.up * (1.2f / real);
        }
        foreach (var (x, y, k) in new[] { (80f, 338f, 0), (81f, 362f, 2), (80f, 386f, 1), (82f, 410f, 0), (81f, 474f, 3), (82f, 497f, 0), (81f, 521f, 2), (81f, 545f, 1), (40f, 366f, 1), (35f, 396f, 3), (35f, 424f, 2), (37f, 500f, 1) }) Tree(new(x + 2f * (R() - .5f), y + 4f * (R() - .5f)), k, .85f + .3f * R());
        // A few on the crests of the rocks, where they break the straight line of the top.
        foreach (var (x, y, k) in new[] { (531f, 286f, 1), (531f, 330f, 3), (530f, 388f, 2), (96f, 338f, 3), (95f, 392f, 1), (95f, 500f, 2), (96f, 556f, 3) }) Tree(new(x, y), k, .72f + .2f * R());
        string[] low = { "Rumput Daun", "Tanaman Daun A", "Tanaman Daun B", "Semak Hijau 2", "Rumput Daun", "Semak Limau 1" };
        for (int i = 0; i < 700 && plants < 90; i++)
        {
            Vector2 p = new(28f + R() * 62f, 332f + R() * 232f); if (wood[p] < -7f || coast[p] < 12f || Wet(p) < RiverHalf + 2.5f || lanes[p] < 7f || Away(p, LogWest, LogEast) < 7f || RidgeAway(p) < .5f || p.x is > 62f and < 73f && R() < .85f || trees.Any(t => (t - p).sqrMagnitude < 9f)) continue;
            Flower(low[r.Next(low.Length)], p, .8f + .3f * R(), -.05f); plants++;
        }
        // Bushes and flowers at the foot of the rocks and outside the fence.
        string[] foot_ = { "Semak Hijau 1", "Semak Limau 2", "Semak Hijau 3", "Semak Putih", "Semak Hijau 5", "Semak Limau 1" }, bloom = { "Daisy", "Bunga Pink", "Bunga Kuning", "Bunga Ungu" };
        foreach (var ridge in Ridges) foreach (Vector2 q in Even(Curve(ridge.line, false), 9f)) foreach (int s in new[] { -1, 1 })
        {
            Vector2 p = q + new Vector2(s * (ridge.half + 1.5f + 2f * R()), 5f * (R() - .5f)); if (R() < .42f || lanes[p] < 8f || Wet(p) < RiverHalf + 4f || coast[p] < 14f || Walkway(p, 2f) || Away(p, new(116, 441), new(76, 447)) < 10f) continue;
            Flower(R() < .6f ? foot_[r.Next(foot_.Length)] : bloom[r.Next(bloom.Length)], p, .75f + .3f * R(), -.05f); plants++;
        }
        for (float x = 130f; x < 430f; x += 7f + 6f * R()) { Vector2 p = new(x, 673.5f + 2f * R()); if (Mathf.Abs(x - SouthGate.x) < 20f || Walkway(p, 2f)) continue; Flower(R() < .45f ? foot_[r.Next(foot_.Length)] : bloom[r.Next(bloom.Length)], p, .6f + .15f * R(), -.05f); plants++; }

        // Water plants in the lily pond.
        const string wet = Root + "/mesh/World/WaterPlants/Rawa15/"; string[] afloat = { "Seroja", "Seroja", "Kiambang", "Seroja" }, bank = { "EkorKucing", "IrisKuning", "Papirus", "Pontederia" }; int shown = 0; var set = new List<Vector2>();
        for (int i = 0; i < 400 && shown < 36; i++)
        {
            Vector2 p = new(106f + R() * 76f, 584f + R() * 74f); float into = lily[p]; bool edge = shown % 3 == 2; if (edge ? into is < -.5f or > 2.5f : into < 7f) continue; if (DeckingAway(p) < 6f || lanes[p] < 7f || set.Any(q => (q - p).sqrMagnitude < 46f)) continue;
            set.Add(p); var go = ThingAt(wet + (edge ? bank[shown / 3 % 4] : afloat[shown % 4]) + ".prefab", InWorld(p, edge ? High(p) : .02f), R() * 360f, .95f + .3f * R()); Brighten(go); foreach (var m in go.GetComponentsInChildren<Renderer>()) m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shown++;
        }
        foreach (var (cell, l) in flowers) Bunch(root, $"Semak_Ladang_{cell.x}_{cell.y}", l, false);
        foreach (var (cell, l) in before) if (flowers.TryGetValue(cell, out var mine)) mine.AddRange(l); else flowers[cell] = l;
        int plots = 0; for (int y = 0; y < 60; y++) for (int x = 0; x < 64; x++) { Vector2 p = new(Tilth.x + (x + .5f) * 5f, Tilth.y + (y + .5f) * 5f); if (Tilled(p) > .5f) plots++; }
        log.AppendLine($"ladang pemain: {plots} petak 1 m, pagar {fence:0} m, pohon {trees.Count}, tanaman {plants}, tanaman air {shown}, tinggi tanah {Enumerable.Range(0, 400).Select(i => High(new(125f + i % 20 * 15.5f, 350f + i / 20 * 12f))).Min():0.00} sampai {Enumerable.Range(0, 400).Select(i => High(new(200f + i % 20 * 11.5f, 350f + i / 20 * 14f))).Max():0.00} m");
    }

    static GameObject Birch2(string name) => Painted(AssetDatabase_Tree(name));

    /// <summary>1 on the ground that may be tilled, less near the pond and the lanes.</summary>
    static float Tilled(Vector2 p) => 1f - Smooth(-.8f, .8f, Mathf.Max(Outside(p, Tilth), -Outside(p, LilyCorner)));
    /// <summary>The south-west corner, 16 x 15 plots, belongs to the pond.</summary>
    static readonly Rect LilyCorner = new(108, 570, 90, 85);

    /// <summary>Round posts with a cut top and a rope mark, two rails that never lie quite level, a stone at the foot here and there. Metres of fence.</summary>
    static float FarmFence(Transform parent, string name, Vector2 a, Vector2 b)
    {
        var t = new Toy(); var r = new System.Random((int)(a.x * 7f + b.x)); float R() => (float)r.NextDouble() - .5f; Vector3 o = InWorld(a, High(a)); float length = (b - a).magnitude * Metre; int n = Mathf.Max(1, Mathf.RoundToInt(length / 1.9f)); Vector3 before = default; var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = o;
        for (int i = 0; i <= n; i++)
        {
            Vector2 p = Vector2.Lerp(a, b, i / (float)n); Vector3 at = InWorld(p, High(p)) - o; bool thick = i % 4 == 0; float tall = thick ? 1.12f : .96f, wide = thick ? .13f : .1f; Vector3 lean = new(R() * .05f, 0f, R() * .05f);
            t.Rod(at + Vector3.down * .35f, at + Vector3.up * tall + lean, wide * 1.12f, wide, Hue.DarkWood, 8); t.Turned(at + Vector3.up * tall + lean, Hue.PaleWood, 8, wide * 1.02f, 0f, wide * .9f, .035f, .001f, thick ? .1f : .05f);
            t.Turned(at + Vector3.up * (tall - .3f) + lean * .7f, Hue.Rope, 8, wide * 1.04f, 0f, wide * 1.2f, .02f, wide * 1.2f, .07f, wide * 1.04f, .09f);
            if (r.Next(3) == 0) t.Turned(at + new Vector3(.2f * R(), -.05f, -.2f), Hue.Grey, 7, .17f, 0f, .18f, .09f, .1f, .19f, .001f, .21f);
            if (i > 0)
            {
                foreach (float h in new[] { .74f, .38f }) { Vector3 u = before + new Vector3(-.06f, h + .07f * R(), -.02f), v = at + new Vector3(.06f, h + .07f * R(), -.02f), m = (u + v) * .5f + new Vector3(0f, .03f * R(), .02f * R()); t.Rod(u, m, .06f, .055f, Hue.Wood, 7); t.Rod(m, v, .055f, .05f, Hue.Wood, 7); }
                var box = new GameObject("Batas Pagar"); box.transform.SetParent(go.transform, false); box.transform.SetPositionAndRotation(o + (before + at) * .5f + Vector3.up * .8f, Quaternion.LookRotation(at - before)); box.AddComponent<BoxCollider>().size = new Vector3(.22f, 2f, (at - before).magnitude + .05f);
            }
            before = at;
        }
        var look = Set(parent, t.Done(name.Replace(' ', '_') + "_" + (int)a.x), o, 0f); look.transform.SetParent(go.transform, true); return length;
    }

    /// <summary>Two thick posts with a bent beam between them, a board with a sprout on it and a lantern on each side. Turn 0: one walks through to the north.</summary>
    static void FarmGate(Transform parent, string name, Vector3 at, float turn, float half)
    {
        var t = new Toy(); const float tall = 2.75f;
        foreach (int s in new[] { -1, 1 })
        {
            Vector3 p = new(s * half, 0f, 0f); t.Turned(p, Hue.Grey, 9, .36f, -.3f, .37f, .16f, .3f, .27f, .2f, .3f); t.Rod(p, p + new Vector3(s * -.06f, tall, 0f), .17f, .14f, Hue.DarkWood, 9);
            t.Turned(p + new Vector3(s * -.06f, tall, 0f), Hue.PaleWood, 9, .15f, 0f, .13f, .04f, .001f, .12f); t.Turned(p + new Vector3(s * -.045f, 2.15f, 0f), Hue.Rope, 9, .155f, 0f, .19f, .03f, .19f, .16f, .15f, .19f); t.Rod(p + new Vector3(s * -.05f, 1.75f, 0f), new Vector3(s * (half - .72f), 2.42f, 0f), .06f, .055f, Hue.Wood, 6);
            t.Rod(p + new Vector3(0f, 1.72f, -.12f), p + new Vector3(0f, 1.78f, -.42f), .035f, .03f, Hue.Iron, 5); t.Turned(p + new Vector3(0f, 1.34f, -.4f), Hue.Iron, 6, .12f, 0f, .12f, .03f, .001f, .03f); t.Turned(p + new Vector3(0f, 1.37f, -.4f), Hue.Yellow, 6, .085f, 0f, .1f, .2f); t.Turned(p + new Vector3(0f, 1.56f, -.4f), Hue.Iron, 6, .15f, 0f, .04f, .14f, .001f, .2f);
        }
        const int cuts = 10; Vector3 Beam(float k) => new(Mathf.Lerp(-half - .45f, half + .45f, k), 2.5f + .34f * Mathf.Sin(k * Mathf.PI), 0f); for (int i = 0; i < cuts; i++) t.Rod(Beam(i / (float)cuts), Beam((i + 1f) / cuts), .115f, .115f, Hue.Wood, 8);
        t.Box(new Vector3(0f, 2.22f, -.03f), new Vector3(1.5f, .5f, .07f), Hue.PaleWood); foreach (float y in new[] { 1.98f, 2.46f }) t.Box(new Vector3(0f, y, -.04f), new Vector3(1.6f, .06f, .11f), Hue.DarkWood); foreach (int s in new[] { -1, 1 }) t.Rod(new Vector3(s * .6f, 2.45f, 0f), new Vector3(s * .6f, 2.8f, 0f), .022f, .022f, Hue.Rope, 5);
        t.Rod(new Vector3(0f, 2.05f, -.08f), new Vector3(0f, 2.24f, -.09f), .022f, .018f, Hue.Green, 5); foreach (int s in new[] { -1, 1 }) { Vector3 a = new(0f, 2.22f, -.09f), b = new(s * .13f, 2.36f, -.1f), c = new(s * .26f, 2.34f, -.09f), d = new(s * .14f, 2.24f, -.1f); t.Sheet(a, b, c, d, Hue.Green); }
        var go = Set(parent, t.Done(name.Replace(' ', '_')), at, turn); go.name = name; foreach (int s in new[] { -1, 1 }) { var c = go.AddComponent<CapsuleCollider>(); c.center = new Vector3(s * half, 1.2f, 0f); c.radius = .24f; c.height = 2.6f; cosyLights.Add((go.transform.TransformPoint(new Vector3(s * half, 1.47f, -.4f)), .5f, true)); }
    }

    /// <summary>The rocks that make the walls: big ones that fit together, highest along the crest.</summary>
    static void RidgeRocks()
    {
        Boulders(11f, .06f, (at, r) =>
        {
            float away = RidgeAway(at, out float tall); if (away > -.8f || coast[at] < 3f || Wet(at) < RiverHalf + 1f || Wall(at, out _) > .6f) return null;
            float crest = Smooth(-.8f, -7.5f, away), top = FarmHigh + tall * Mathf.Lerp(.42f, 1f, crest) + Mathf.Lerp(-.5f, .9f, (float)r.NextDouble()); return (Foot(at, 6f) - .5f, top);
        });
        // Some round the lily pond, most of them in the north and west.
        Boulders(7f, .15f, (at, r) => { float into = lily[at]; if (into is < -4f or > 1.5f || Noise(at + Vector2.one * 55f, 16f) < (at.y > 622f ? .3f : -.15f) || DeckingAway(at) < 7f || lanes[at] < 8f) return null; return (-.9f, Mathf.Lerp(.35f, 1.05f, (float)r.NextDouble())); });
        // Smaller ones that have come down lie at the foot.
        Boulders(7f, .2f, (at, r) => { float away = RidgeAway(at); if (away is < -2f or > 3f || r.NextDouble() < .45 || coast[at] < 8f || Wet(at) < RiverHalf + 3f || lanes[at] < 9f || Wall(at, out _) > .3f) return null; float low = Foot(at, 3f); return (low - .3f, low + Mathf.Lerp(.5f, 1.3f, (float)r.NextDouble())); });
    }

    /// <summary>What still stands on the farm and does not belong to it, for the report.</summary>
    static string Strangers(Transform island)
    {
        var names = new Dictionary<string, int>(); Transform own = island.Find("Ladang Pemain");
        foreach (var m in island.GetComponentsInChildren<MeshRenderer>()) { if (m.transform.IsChildOf(own)) continue; Bounds b = m.bounds; if (b.size.x > 25f || b.size.z > 25f) continue; Vector2 p = new(b.center.x / Metre - Margin, Sheet.y - Margin - b.center.z / Metre); if (estate[p] < 8f && wood[p] < 4f) continue; string n = m.transform.parent != null ? m.transform.parent.name + "/" + m.name : m.name; names[n] = names.TryGetValue(n, out int c) ? c + 1 : 1; }
        return names.Count == 0 ? "tidak ada" : string.Join(", ", names.OrderByDescending(n => n.Value).Take(40).Select(n => $"{n.Key} {n.Value}"));
    }
}
