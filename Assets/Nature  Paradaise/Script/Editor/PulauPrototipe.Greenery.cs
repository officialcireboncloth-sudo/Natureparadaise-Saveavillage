using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Groups of plants with open grass between them, trees, flowers that hang from the cliffs, and lamps, benches and pots.
internal static partial class PulauPrototipe
{
    static readonly List<Vector2> stands = new(); // bushes
    static readonly (string name, float size, float perSquare)[] TallPlants = { ("Rumput Tinggi", 1.6f, 9f), ("Rumput Daun", 1.6f, 7f), ("Tanaman Daun A", 1.1f, 3f), ("Tanaman Daun B", 1.1f, 3f) };

    /// <summary>How thick one of the tall plants grows here: patches, each mostly of one kind, never on the edge of a road.</summary>
    static float Tall(Vector2 p, float closed, int kind)
    {
        if ((p - new Vector2(Pond.x, 460f)).sqrMagnitude < 30f * 30f) return 0f; // the waterfall
        float patch = Smooth(.12f, .3f, Noise(p + Vector2.one * 900f, 30f) + .35f * Noise(p, 9f)) * Smooth(5.5f, 8f, closed) * (1f - Smooth(46f, 70f, closed));
        if (patch <= 0f || Wall(p, out _) > .3f && closed > 12f) return 0f;
        float which = Noise(p + Vector2.one * 350f, 48f); bool leafy = which > .16f;
        if (kind < 2) return leafy ? 0f : patch * (kind == 0 ? 1f : .5f);
        return leafy ? patch * ((which > .34f) == (kind == 2) ? 1f : .25f) : 0f;
    }

    /// <summary>No plant in the stream above the pond, and no shadows of vines and flowers: they cost more than they show.</summary>
    static void ClearFall(Transform island)
    {
        foreach (var t in island.GetComponentsInChildren<Transform>().Where(t => t != null && UnityEditor.PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).ToList())
        {
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject); if (!path.Contains("/Meadow/")) continue;
            Vector2 p = new(t.position.x / Metre - Margin, Sheet.y - Margin - t.position.z / Metre);
            if (Mathf.Abs(p.x - Pond.x) < 11f && p.y > 434f && p.y < FallLine + 8f) { Object.DestroyImmediate(t.gameObject); continue; }
            if (!path.Contains("Semak")) foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    /// <summary>The same plant in the yellow-green of the lawn it stands in; on Pulau C it is bluer.</summary>
    static GameObject Sunny(string name)
    {
        string path = $"{Home}/{name} Cerah.prefab"; var copy = (GameObject)Object.Instantiate(Meadowy(name)); bool leaf = name.StartsWith("Tanaman");
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = r.sharedMaterials.Select(from =>
            {
                string at = $"{Home}/M_{from.name} Cerah.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(at);
                if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, at); }
                m.CopyPropertiesFromMaterial(from);
                if (leaf) { m.SetColor("_Root", new Color(1.2f, 1f, .6f)); m.SetColor("_Tip", new Color(1.75f, 1.3f, .65f)); m.SetColor("_TipB", new Color(1.55f, 1.25f, .6f)); }
                else { m.SetColor("_Tip", new Color(.5f, .69f, .23f)); m.SetColor("_TipB", new Color(.4f, .6f, .2f)); }
                EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
            }).ToArray();
        var made = PrefabUtility.SaveAsPrefabAsset(copy, path); Object.DestroyImmediate(copy); return made;
    }

    static GameObject Meadowy(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/Meadow/" + name + ".prefab");

    static void Greenery(Transform island, StringBuilder log)
    {
        tall.Clear(); var parent = new GameObject("Pohon dan Hiasan").transform; parent.SetParent(island, false);
        var random = new System.Random(977); float R() => (float)random.NextDouble();
        bool Free(Vector2 p, float reach) => coast[p] > 26f && sand[p] < -14f && Wet(p) > RiverHalf + 9f && Closed(p) > reach && Outside(p, Quay) > 14f && PlacesAway(p) > reach + 6f && Clear(p, reach * .8f) && RidgeAway(p) > reach * .5f;

        // ---- Trees: north of the roads, or far enough south of one not to hide it ----
        var island_c = AssetDatabase.LoadAssetAtPath<TerrainData>(Root + "/Map/TerrainData/Pulau_C/Terrain_Pulau_C_R10.asset").treePrototypes.Select(t => t.prefab).Concat(roadPlan.models.Select(m => m.prefab)).Where(p => p != null).ToList();
        GameObject Tree(string name) => island_c.First(p => p.name == name);
        var kinds = new (GameObject prefab, float size)[] { (Tree("P_OakTree_07_Summer"), .66f), (Tree("P_BirchTree_06_Summer"), .72f), (Tree("P_BirchTree_02_Summer"), .66f), (Tree("P_BirchTree_07_Summer"), .6f), (LimeTree(), .6f), (PinkTree(), .5f) };
        var edgeOfWood = Field2.Area(Thicket.ToList(), 60f);
        var trees = new List<Vector2>();
        void Grow(Vector2 p, int kind, float size)
        {
            trees.Add(p); var (prefab, own) = kinds[kind]; (kind == 5 ? pinks : crowns).Add(InWorld(p, High(p)));
            var go = Stand(parent, prefab, InWorld(p, High(p) - .08f), R() * 360f, Vector3.one * own * size); tall.Add(go.transform);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.On;
        }
        // Rows: evenly along the streets that run to the south, and on the far side of those that run across.
        bool Room(Vector2 p, float reach, float gap) => Free(p, reach) && Wall(p, out _) < .2f && Spot(p, 5f) && !HidesNook(p) && trees.All(t => (t - p).sqrMagnitude > gap * gap);
        // Right beside a street, between it and the hedges of the houses.
        bool Verge(Vector2 p, float gap) => coast[p] > 20f && sand[p] < -8f && Wall(p, out _) < .2f && PlacesAway(p) > 8f && (p - Square).magnitude > SquareRadius + 12f && Spot(p, 4f) && Clear(p, 3f) && trees.All(t => (t - p).sqrMagnitude > gap * gap);
        void Row(int road, float from, float to, float step, float off, bool both, params int[] kind)
        {
            var line = Even(Curve(Roads[road], false), 1f); int n = 0;
            for (float s = from; s <= Mathf.Min(to, line.Count - 3f); s += step, n++)
            {
                int i = Mathf.Clamp((int)s, 2, line.Count - 3); Vector2 way = (line[i + 2] - line[i - 2]).normalized, side = new(-way.y, way.x); if (side.y > .01f) side = -side; // the north side first
                foreach (int w in both ? new[] { 1, -1 } : new[] { 1 }) { Vector2 p = line[i] + side * (w * off); if (Verge(p, step * .6f)) Grow(p, kind[n % kind.Length], .86f + R() * .08f); }
            }
        }
        Row(5, 18f, 400f, 36f, 18.5f, true, 4);           // the main street: lime trees
        Row(13, 34f, 400f, 38f, 18.5f, true, 3);          // the eastern street
        Row(1, 190f, 900f, 74f, 25f, false, 3, 2);      // the road along the coast
        Row(11, 420f, 760f, 66f, 25f, false, 3, 2);     // above the beach
        foreach (float x in new[] { 868f, 906f, 944f }) { Vector2 p = new(x, 474f); if (Room(p, 6f, 20f)) Grow(p, 5, .72f); } // blossom across from the shops
        int rows = trees.Count;
        // Groves: one big tree in the middle, smaller ones round it.
        foreach (var (x, y, n) in new[] { (812f, 480f, 4), (640f, 604f, 3), (802f, 606f, 3), (958f, 790f, 6), (1016f, 786f, 4), (770f, 860f, 4), (1168f, 768f, 5), (1250f, 752f, 4), (1310f, 560f, 3), (1100f, 742f, 3), (640f, 1022f, 4), (790f, 1016f, 4), (470f, 770f, 5), (452f, 870f, 5), (180f, 750f, 4), (280f, 800f, 4), (560f, 430f, 4), (590f, 470f, 3), (880f, 300f, 4), (870f, 348f, 3), (1030f, 320f, 3), (1310f, 420f, 3), (1230f, 310f, 3), (620f, 330f, 3), (510f, 700f, 3) })
        {
            int kind = random.Next(3), other = random.Next(2) == 0 ? 3 : 4; bool first = true; int grown = 0;
            for (int k = 0; k < n * 5; k++)
            {
                float a = k * 2.4f + x, far = first ? 0f : 15f + 3.2f * k; Vector2 p = new Vector2(x, y) + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * .7f) * far; if (far > 46f) break; if (!Room(p, 8f, 14f)) continue;
                bool hides = false; for (float up = 6f; up <= 26f && !hides; up += 4f) hides = roads[p - Vector2.up * up] < RoadWidth * .5f; if (hides) continue;
                Grow(p, first ? kind : other, first ? 1.05f : .8f + .2f * R()); first = false; if (++grown >= n) break;
            }
        }
        int low = trees.Count;
        // On top of the wall in the north.
        for (int i = 0; i < 3000 && trees.Count < low + 26; i++)
        {
            Vector2 p = new(wallWest + R() * (wallEast - wallWest), 40f + R() * 260f);
            if (coast[p] < 14f || Wall(p, out float top) < .95f || High(p) < top - .4f || Closed(p) < 34f || Mathf.Abs(p.x - Pool.x) < 60f || trees.Any(t => (t - p).sqrMagnitude < 28f * 28f)) continue;
            Grow(p, i % 3, .7f + R() * .25f);
        }
        log.AppendLine($"pohon {low} di bawah ({rows} berbaris), {trees.Count - low} di atas tebing");

        // ---- Bushes in groups at the foot of trees, walls and boulders ----
        var bushes = new[] { "Semak Hijau 1", "Semak Hijau 2", "Semak Hijau 3", "Semak Hijau 5", "Semak Limau 1", "Semak Limau 2", "Semak Limau 3", "Semak Limau 5", "Semak Biru", "Semak Putih" }.Select(Meadowy).ToArray();
        var widths = bushes.Select(b => { var one = Object.Instantiate(b); Vector3 s = Box(one).size; Object.DestroyImmediate(one); return Mathf.Max(s.x, s.z); }).ToArray(); int groups = 0, planted = 0;
        void Group(Vector2 middle, int most)
        {
            int kind = random.Next(8), other = random.Next(4) == 0 ? 8 + random.Next(2) : random.Next(8);
            for (int k = 0; k < most; k++)
            {
                float a = R() * Mathf.PI * 2f; Vector2 p = middle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k == 0 ? 0f : 6f + R() * 6f); int which = k % 3 == 2 ? other : kind;
                // As wide as on Pulau C: one big bush, smaller ones leaning against it.
                float wide = which > 7 ? 1.1f + R() * .4f : k == 0 ? 2.3f + R() * .7f : 1.4f + R() * .7f, size = wide / widths[which]; if (!Free(p, 3f + wide * 2.5f) || North(p) > .6f && Closed(p) < 10f + wide * 4f || !Spot(p, wide * 2.5f)) continue; stands.Add(p); planted++;
                Stand(parent, bushes[which], InWorld(p, High(p) - .05f), R() * 360f, Vector3.one * size);
            }
            groups++;
        }
        for (int i = rows; i < low; i++) if (R() < .6f) Group(trees[i] + new Vector2(R() - .5f, .4f + R() * .4f) * 11f, 3 + random.Next(3));
        for (int i = 0; i < 9000 && groups < 110; i++)
        {
            Vector2 p = new(40f + R() * 1370f, 120f + R() * 900f); float closed = Closed(p);
            if (closed < 9.5f || closed > 26f || Wall(p, out _) > .2f || !Free(p, 9f) || Noise(p, 33f) < .02f || stands.Any(b => (b - p).sqrMagnitude < 16f * 16f)) continue;
            Group(p, 3 + random.Next(4)); i += 12;
        }
        log.AppendLine($"semak {planted} dalam {groups} kelompok");

        // ---- Flowers that hang over the edges of the cliff ----
        GameObject[] hanging = { Meadowy("Rambat Pagar A"), Meadowy("Rambat Pagar B") }; int hung = 0;
        for (float x = wallWest; x < wallEast; x += 3.6f)
        {
            if (Noise(new Vector2(x, 40f), 30f) < -.2f) continue;
            for (float y = 50f; y < 420f; y += 1.5f)
            {
                Vector2 p = new(x + 3f * (R() - .5f), y); if (Wall(p, out _) < .5f) continue;
                float h = High(p); if (h - High(p + Vector2.up * 5f) < 2.2f || Mathf.Abs(High(p - Vector2.up * 4f) - h) > .5f) continue;
                float left = High(p - Vector2.right * 5f), right = High(p + Vector2.right * 5f); if (Mathf.Abs(left - right) > 3f) { y += 8f; continue; }
                float tall = 1f + R() * .9f;
                Stand(parent, hanging[hung % 2], InWorld(p + Vector2.up * 2.6f, h - 1.5f * tall + .35f), 180f * random.Next(2) + (R() - .5f) * 20f, new Vector3(1f + R() * .4f, tall, 1.1f));
                hung++; y += 12f;
            }
        }
        log.AppendLine($"rambat tebing {hung}");

        // ---- Lamps, benches, pots ----
        villageLamps.Clear(); GameObject bench = Model("TFP_Wooden_Bench_01A");
        string[] beside = { "Bunga Pink", "Daisy", "Bunga Kuning", "Bunga Ungu" };
        var lamps = new List<Vector2>(); int seats = 0;
        foreach (var road in Roads)
        {
            List<Vector2> line = Even(Curve(road, false), 6f);
            for (int i = 4; i < line.Count - 4; i++)
            {
                Vector2 way = (line[i + 1] - line[i - 1]).normalized, side = new(-way.y, way.x); if (side.y > 0f) side = -side; // the north side
                Vector2 p = line[i] + side * (RoadWidth * .5f + 3.6f);
                if (Mathf.Abs(way.x) < .35f || Closed(p) < 3f || !Free(p, 3f) || lamps.Any(l => (l - p).sqrMagnitude < 74f * 74f) || Stairs.Any(s => Away(p, s.top, s.foot) < s.width * .5f + 8f) || flights.Any(f => f.kind == Climb.Stone && f.Nearest(p, out float at) < 20f && at > f.from - 6f && at < f.to + 6f)) continue;
                lamps.Add(p); villageLamps.Add(p); StreetLamp(parent, lamps.Count % 3 == 0 ? "Lampu_Desa_Bunga" : "Lampu_Desa", InWorld(p, High(p) - .02f), way.x > 0f ? 180f : 0f);
                Vector2 q = p + way * 9f; if (lamps.Count % 2 != 0 || Closed(q) < 2.8f || Closed(q) > 5f) continue;
                Stand(parent, bench, InWorld(q, High(q)), 90f - Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg * -1f, Vector3.one * 1.15f); seats++;
                Vector2 o = q + way * 5.6f; if (Closed(o) > 2.8f && Closed(o) < 5f) for (int k = 0; k < 2; k++) Stand(parent, Meadowy(beside[(lamps.Count / 2 + k) % 4]), InWorld(o + way * k * 3f, High(o) - .03f), R() * 360f, Vector3.one * .9f);
            }
        }
        log.AppendLine($"lampu {lamps.Count}, bangku {seats}");
    }
}
