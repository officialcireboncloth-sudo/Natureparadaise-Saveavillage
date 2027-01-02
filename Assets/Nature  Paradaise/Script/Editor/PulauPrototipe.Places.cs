using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Two places of the prototype island: the old tree in its pool under the northern wall, and the stone quay with its pier in the south.
internal static partial class PulauPrototipe
{
    // ---- Shape of the ground ----

    static readonly Vector2 Shrine = new(724, 186), ShrineSize = new(58, 58), Pool = new(724, 168), PoolSize = new(50, 34), Circle = new(724, 222);
    const float ShrineHigh = 2.2f, PoolHigh = 2.02f, IsleReach = 16f, CircleReach = 24f;
    static readonly Rect Quay = Rect.MinMaxRect(898, 966, 992, 1012), Pier = Rect.MinMaxRect(960, 1010, 976, 1056);
    const float QuayHigh = 1.2f;

    static float Round(Vector2 p, Vector2 centre, Vector2 size) { Vector2 d = p - centre; return (new Vector2(d.x / size.x, d.y / size.y).magnitude - 1f) * Mathf.Min(size.x, size.y); }

    static float DeckingAway(Vector2 p) { float d = 99f; foreach (var (a, b, half, _) in Decking) { Vector2 way = (b - a).normalized, q = p - (a + b) * .5f; d = Mathf.Min(d, Mathf.Max(Mathf.Abs(Vector2.Dot(q, way)) - (b - a).magnitude * .5f, Mathf.Abs(way.x * q.y - way.y * q.x) - half)); } return Mathf.Min(d + 2.6f, LilyDeckAway(p) + 2.6f); }
    static float PlacesAway(Vector2 p) => Mathf.Min(DeckingAway(p), Mathf.Min(Round(p, Shrine, ShrineSize), Mathf.Min(Outside(p, Quay), Outside(p, Pier)) + 2.6f));

    static float OnShrine(Vector2 p, float h)
    {
        h = Mathf.Lerp(h, ShrineHigh, 1f - Smooth(0f, 26f, Round(p, Shrine, ShrineSize)));
        float pool = Round(p, Pool, PoolSize), isle = (p - Pool).magnitude - IsleReach, court = (p - Circle).magnitude - CircleReach;
        return h - .85f * (1f - Smooth(-10f, 0f, pool)) * Smooth(-1f, 3f, isle) * Smooth(-1f, 2f, court);
    }

    static float OnQuay(Vector2 p, float h)
    {
        float q = Outside(p, Quay);
        if (p.y > Quay.yMax - 2f && q < 34f && p.x > Quay.xMin - 3f && p.x < Quay.xMax + 16f) h = Mathf.Min(h, Mathf.Lerp(-1.3f, Mathf.Max(h, -1.3f), Smooth(9f, 34f, q)));
        return Mathf.Lerp(h, QuayHigh - .05f, 1f - Smooth(-2f, .5f, q));
    }

    // ---- What stands there ----

    /// <summary>A ring, or a piece of one, of cut stones. Angles in degrees, 0 = east, 90 = north.</summary>
    static void Arc(Shape s, Vector3 centre, float inner, float outer, float low, float high, float from, float to, int stones, float gap = .02f)
    {
        for (int i = 0; i < stones; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)stones) + gap * 57f / outer, b = Mathf.Lerp(from, to, (i + 1f) / stones) - gap * 57f / outer, rise = high + .012f * ((i * 7) % 3 - 1);
            Vector3 At(float turn, float r, float y) => centre + new Vector3(Mathf.Cos(turn * Mathf.Deg2Rad) * r, y, Mathf.Sin(turn * Mathf.Deg2Rad) * r);
            int cuts = Mathf.Max(1, Mathf.CeilToInt((b - a) / 14f));
            for (int c = 0; c < cuts; c++)
            {
                float p = Mathf.Lerp(a, b, c / (float)cuts), q = Mathf.Lerp(a, b, (c + 1f) / cuts); Vector3 inside = At((p + q) * .5f, (inner + outer) * .5f, (low + rise) * .5f);
                void Side(Vector3 w, Vector3 x, Vector3 y, Vector3 z, float shade)
                {
                    int k = s.at.Count; s.at.AddRange(new[] { w, x, y, z }); float u = (i * .37f) % 1f;
                    s.uv.AddRange(new[] { new Vector2(u, shade), new Vector2(u, shade + .04f), new Vector2(u + .06f, shade + .04f), new Vector2(u + .06f, shade) });
                    s.Face(k, k + 1, k + 2, inside); s.Face(k, k + 2, k + 3, inside);
                }
                Side(At(p, inner, rise), At(p, outer, rise), At(q, outer, rise), At(q, inner, rise), .74f + .06f * ((i * 5) % 4) / 4f);
                if (inner > .01f) Side(At(p, inner, low), At(p, inner, rise), At(q, inner, rise), At(q, inner, low), .4f);
                Side(At(p, outer, low), At(p, outer, rise), At(q, outer, rise), At(q, outer, low), .4f);
                if (c == 0) Side(At(p, inner, low), At(p, inner, rise), At(p, outer, rise), At(p, outer, low), .42f);
                if (c == cuts - 1) Side(At(q, inner, low), At(q, inner, rise), At(q, outer, rise), At(q, outer, low), .42f);
            }
        }
    }

    /// <summary>A bending limb through the given points, thick at the first and thin at the last.</summary>
    static void Limb(Shape s, Vector3[] keys, float thick, float thin, int sides = 8)
    {
        var line = new List<Vector3>();
        for (int i = 0; i + 1 < keys.Length; i++)
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = keys[Mathf.Max(0, i - 1)], b = keys[i], c = keys[i + 1], d = keys[Mathf.Min(keys.Length - 1, i + 2)]; float t = k / 4f;
                line.Add(.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
            }
        line.Add(keys[^1]);
        int first = s.at.Count; float run = 0f; Vector3 x = Vector3.right;
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 way = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
            x = Vector3.ProjectOnPlane(x, way); if (x.sqrMagnitude < .01f) x = Vector3.Cross(way, Vector3.forward); x.Normalize();
            Vector3 y = Vector3.Cross(way, x); float r = Mathf.Lerp(thick, thin, Mathf.Pow(i / (line.Count - 1f), .75f));
            if (i > 0) run += (line[i] - line[i - 1]).magnitude;
            for (int k = 0; k <= sides; k++)
            {
                float t = k * Mathf.PI * 2f / sides, knot = 1f + .16f * Mathf.Sin(k % sides * 2.4f + i * .5f);
                s.at.Add(line[i] + (x * Mathf.Cos(t) + y * Mathf.Sin(t)) * r * knot); s.uv.Add(new(k / (float)sides * Mathf.Max(1f, Mathf.Round(thick * 2f)), run * .4f));
                if (k == sides) s.seam.Add((s.at.Count - 1, s.at.Count - 1 - sides));
                if (i > 0 && k > 0) { int c = s.at.Count - 1, w = sides + 1; Vector3 middle = (line[i] + line[i - 1]) * .5f; s.Face(c, c - 1, c - w, middle); s.Face(c - 1, c - w - 1, c - w, middle); }
            }
        }
    }

    static void ShrinePlace(Transform island)
    {
        Material stone = Granite(true);
        var floor = new Shape(); Vector3 c = InWorld(Circle, 0f);
        const float low = ShrineHigh - .4f, high = ShrineHigh + .03f;
        Arc(floor, c, 0f, 1.75f, low, high + .02f, 0f, 360f, 1); Arc(floor, c, 1.8f, 2.25f, low, high + .06f, 0f, 360f, 14); Arc(floor, c, 2.3f, 3.35f, low, high, 0f, 360f, 16); Arc(floor, c, 3.4f, 4.75f, low, high - .01f, 0f, 360f, 20);
        // Flat stones over the water to the tree, and a ring round its foot.
        Vector3 isle = InWorld(Pool, 0f);
        Arc(floor, isle, 1.9f, 2.5f, low, high + .02f, 0f, 360f, 15); Arc(floor, isle, 2.55f, 3.3f, low - .2f, high - .05f, 0f, 360f, 18);
        foreach (float turn in new[] { 205f, 335f, 90f }) { Vector3 o = isle + new Vector3(Mathf.Cos(turn * Mathf.Deg2Rad), 0f, Mathf.Sin(turn * Mathf.Deg2Rad)) * 3.7f; Arc(floor, o, 0f, .34f, low, high + .16f, 0f, 360f, 1); Arc(floor, o, .38f, .58f, low, high + .1f, 0f, 360f, 1); Arc(floor, o, .62f, .85f, low, high + .16f, 0f, 360f, 1); }
        floor.Put("Lantai_Sesembahan", island, Paving(), false);
        for (int i = 0; i < 3; i++) FlatStone(new Vector2(724f + (i - 1) * 2.4f, 197f - i * 5.2f), 5f, ShrineHigh + .02f, 40 + i);
        // Benches in two steps, open towards the stairs and towards the tree.
        var seats = new Shape();
        foreach (float side in new[] { 0f, 180f }) { Arc(seats, c, 3.45f, 4.1f, low, ShrineHigh + .36f, side - 46f, side + 46f, 6); Arc(seats, c, 4.12f, 4.85f, low, ShrineHigh + .72f, side - 50f, side + 50f, 7); }
        seats.Put("Bangku_Batu_Sesembahan", island, stone, true);

        // The old tree.
        var tree = new Shape(); Vector3 o0 = isle + Vector3.up * (ShrineHigh - .15f);
        Limb(tree, new[] { o0, o0 + new Vector3(.1f, 1.2f, .05f), o0 + new Vector3(-.25f, 2.5f, .1f), o0 + new Vector3(-.1f, 3.7f, .2f) }, 1.15f, .62f, 12);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 40f + 12f * Mathf.Sin(i * 5f), r = 1.75f + .5f * Mathf.Sin(i * 3.1f); Vector3 way = new(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)), turn = new(-way.z, 0f, way.x);
            Limb(tree, new[] { o0 + way * .55f + Vector3.up * 1f, o0 + way * 1.05f + Vector3.up * .42f, o0 + way * r + turn * .25f + Vector3.up * .2f, o0 + way * (r + .75f) - turn * .15f - Vector3.up * .1f }, .34f, .08f, 7);
        }
        var tips = new List<Vector3>();
        for (int i = 0; i < 7; i++)
        {
            float a = i * 51.4f + 20f; Vector3 way = new(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)), turn = new(-way.z, 0f, way.x), start = o0 + new Vector3(-.1f, 3.2f + .12f * (i % 3), .2f);
            float reach = 2.5f + .5f * Mathf.Sin(i * 2.3f), up = 1.3f + .5f * (i % 3);
            Vector3 elbow = start + way * reach * .5f + Vector3.up * up * .45f + turn * .35f, end = start + way * reach + Vector3.up * up;
            Limb(tree, new[] { start, elbow, end - turn * .2f, end + way * .5f + Vector3.up * .4f }, .36f, .07f, 7);
            Limb(tree, new[] { elbow, elbow + turn * .8f + Vector3.up * .6f, elbow + turn * 1.4f + way * .4f + Vector3.up * 1.2f }, .17f, .05f, 6);
            tips.Add(end); tips.Add(elbow + turn * 1.3f + way * .3f + Vector3.up * 1.1f);
        }
        tree.Put("Pohon_Tua", island, Bark(), false);
        var leaves = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/Meadow/Semak Hijau 2.prefab");
        for (int i = 0; i < tips.Count; i++) Leaf(island, leaves, tips[i] - Vector3.up * .5f, 1.9f + .5f * (i % 3), i * 77f);
        // A rope of straw round the trunk, with its knot to the front.
        var rope = new Shape(); var ring = new List<Vector3>();
        for (int k = 0; k <= 12; k++) { float a = k * Mathf.PI / 6f - Mathf.PI / 2f; ring.Add(o0 + new Vector3(-.06f + Mathf.Cos(a) * .94f, 1.95f + .07f * Mathf.Sin(a * 2f), .08f + Mathf.Sin(a) * .94f)); }
        Limb(rope, ring.ToArray(), .085f, .085f, 6);
        foreach (float x in new[] { -.16f, .16f }) Limb(rope, new[] { ring[0], ring[0] + new Vector3(x, -.3f, -.08f), ring[0] + new Vector3(x * 1.5f, -.75f, -.02f) }, .06f, .045f, 6);
        rope.Put("Tali_Pohon_Tua", island, Paint("M_Tali_Jerami", null, new Color(.86f, .79f, .6f)), false);
        // The offering stone in front of the tree.
        var altar = new Shape(); Vector3 front = isle + new Vector3(0f, ShrineHigh, -1.62f);
        altar.Box(front + Vector3.up * .16f, Vector3.right * .62f, Vector3.up * .18f, Vector3.forward * .36f, 5f); altar.Box(front + Vector3.up * .42f, Vector3.right * .74f, Vector3.up * .08f, Vector3.forward * .44f, 5f);
        altar.Put("Altar_Batu", island, stone, true);
        foreach (var (x, name) in new[] { (-.42f, "Bunga Pink"), (.42f, "Daisy") }) Leaf(island, AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/Meadow/" + name + ".prefab"), front + new Vector3(x, .48f, 0f), .5f, x * 200f);
        var trunk = new GameObject("Batang (tidak terlihat)"); trunk.transform.SetParent(island, false); trunk.transform.position = o0 + Vector3.up * 1.5f;
        var body = trunk.AddComponent<CapsuleCollider>(); body.radius = 1.15f; body.height = 4f;

        // Clear water round it, fed by two falls from the wall.
        var kit = AssetDatabase.LoadAssetAtPath<HighFallsKit>(Root + "/Resources/World/High Falls.asset");
        string clear = Home + "/M_Kolam_Jernih.mat"; var water = AssetDatabase.LoadAssetAtPath<Material>(clear);
        if (water == null) { water = new Material(kit.poolMaterial); AssetDatabase.CreateAsset(water, clear); }
        // The same clear water as under the high falls of Pulau C.
        foreach (var (name, v) in new[] { ("_ShoreAlpha", .03f), ("_ClearDepth", 7.5f), ("_DeepAt", 4.5f), ("_RippleStrength", .34f), ("_WaveSize", 9f), ("_DriftSpeed", .7f), ("_CausticStrength", .12f), ("_Glint", .25f), ("_Sparkle", .2f), ("_CausticDepth", 2.6f), ("_CausticSize", 1.3f), ("_RingStrength", 1f), ("_RimStrength", .3f) }) if (water.HasFloat(name)) water.SetFloat(name, v);
        water.SetVector("_Absorption", new Vector4(.32f, .06f, .05f, 0f)); water.SetColor("_ShallowColor", new Color(.42f, .86f, .82f)); water.SetColor("_DeepColor", new Color(.16f, .55f, .66f)); EditorUtility.SetDirty(water);
        var sheet = new Shape(); const int around = 48, rings = 8;
        for (int i = 0; i <= rings; i++)
            for (int k = 0; k < around; k++)
            {
                float e = i / (float)rings, a = k * Mathf.PI * 2f / around; Vector2 p = Pool + new Vector2(Mathf.Cos(a) * PoolSize.x, Mathf.Sin(a) * PoolSize.y) * e;
                sheet.at.Add(InWorld(p, PoolHigh)); sheet.uv.Add(p * .1f);
                sheet.tone.Add(new Color(Mathf.Clamp01((1f - e) * 3.5f), 0f, 1f, Mathf.Clamp01((PoolHigh - High(p)) / 6f)));
            }
        for (int i = 1; i <= rings; i++)
            for (int k = 0; k < around; k++)
            {
                int n = (k + 1) % around, q = i * around, r = q - around; Vector3 under = sheet.at[0] - Vector3.up * 9f;
                sheet.Face(r + k, q + n, q + k, under); sheet.Face(r + k, r + n, q + n, under);
            }
        Quiet(sheet.Put("Air_Sesembahan", island, water, false));
        var lily = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/WaterPlants/TerataiMobile.prefab");
        if (lily != null) foreach (var (x, y) in new[] { (-34f, 8f), (-29f, 13f), (31f, 10f), (36f, 2f), (-38f, -2f) }) Leaf(island, lily, InWorld(Pool + new Vector2(x, y), PoolHigh + .02f), .9f, x * 9f);
        foreach (float x in new[] { -27f, 25f })
        {
            // Just in front of the rock face, from its rim.
            float lip = 118f, rim = High(new Vector2(Pool.x + x, 112f)); for (float y = 112f; y < 150f; y += .5f) if (High(new Vector2(Pool.x + x, y)) < rim - 1f) { lip = y; break; }
            Fall(island, x < 0f ? "Air_Terjun_Barat" : "Air_Terjun_Timur", new Vector2(Pool.x + x, lip + 4f), High(new Vector2(Pool.x + x, lip - 2f)), PoolHigh, 2f, lip - 14f);
        }
        foreach (int side in new[] { -1, 1 }) StreetLamp(island, "Lampu_Desa", InWorld(new Vector2(724f + side * 30f, 233f), High(new Vector2(724f + side * 30f, 233f))), side < 0 ? 0f : 180f);
    }

    static void Leaf(Transform island, GameObject prefab, Vector3 at, float wide, float turn)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, island); Bounds b = go.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
        go.transform.localScale *= wide / Mathf.Max(.1f, Mathf.Max(b.size.x, b.size.z)); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    static void QuayPlace(Transform island)
    {
        // The stones, walls and flowers: QuayLook, once the materials of the square are there.
        // The pier.
        var pier = new Shape(); Vector3 p0 = InWorld(new Vector2(Pier.center.x, Pier.yMin - 1f), QuayHigh), p1 = InWorld(new Vector2(Pier.center.x, Pier.yMax), QuayHigh); float wide = Pier.width * .5f * Metre; int planks = Mathf.RoundToInt((p0.z - p1.z) / .24f); var deckRoot = new GameObject("Papan Dermaga").transform; deckRoot.SetParent(island, false);
        for (int i = 0; i < planks; i++) Plank(deckRoot, Vector3.Lerp(p0, p1, (i + .5f) / planks) + Vector3.up * (.012f * (i % 3) - .05f), Vector3.right * (wide + .04f * (i * 7 % 3)), .112f, i);
        foreach (int side in new[] { -1, 1 })
        {
            Log(pier, p0 + new Vector3(side * wide * .8f, -.24f, 0f), p1 + new Vector3(side * wide * .8f, -.24f, .1f), .12f);
            for (int i = 0; i < 4; i++) { Vector3 at = Vector3.Lerp(p0, p1, (i + .35f) / 3.4f) + Vector3.right * side * (wide + .08f); if (at.z > p1.z - .1f) Log(pier, at - Vector3.up * 3f, at + Vector3.up * (i == 3 ? .75f : .35f), .14f); }
        }
        pier.Put("Tiang_Dermaga", island, Bark(), false);
        var deck = new GameObject("Lantai Dermaga (tidak terlihat)"); deck.transform.SetParent(island, false); deck.transform.position = (p0 + p1) * .5f - Vector3.up * .1f;
        deck.AddComponent<BoxCollider>().size = new Vector3(wide * 2f, .2f, p0.z - p1.z + .6f);

        // Lamps, a bench and bushes, as along the roads of Pulau C.
        StreetLamp(island, "Lampu_Laut", InWorld(new Vector2(907f, 985f), QuayHigh), 0f); StreetLamp(island, "Lampu_Laut", InWorld(new Vector2(988f, 1004f), QuayHigh), 180f);
        for (int i = 0; i < 6; i++) Leaf(island, Model(i % 2 == 0 ? "Semak Limau 1" : "Semak Hijau 2"), InWorld(new Vector2(906f + i * 8f, 961f - i % 2 * 3f), High(new Vector2(906f + i * 8f, 961f - i % 2 * 3f)) - .05f), 1.5f + .4f * (i % 3), i * 70f);
    }
}
