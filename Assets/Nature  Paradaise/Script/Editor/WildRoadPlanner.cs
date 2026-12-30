using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-jalanpulauc" in Temp/WaterPreview: reads the dirt road painted on Terrain_C in the open Map scene, finds its
// centre lines, and writes Resources/World/Wild Road Plan.asset: a bridge where a road stops at a river, lamps, signs,
// benches, flowers and stones along the way. Reads the scene only; terrain and scene stay as they are.
// Report: jalanpulauc.txt. Deterministic: the same map gives the same plan.
[InitializeOnLoad]
internal static partial class WildRoadPlanner
{
    const string Root = "Assets/Nature  Paradaise", PlanPath = Root + "/Resources/World/Wild Road Plan.asset";
    const string Toon = Root + "/Pack/Toon Series/Toon Farm Pack/Prefabs/", Meadow = Root + "/Art/StylizedMeadow/Prefabs/", Swamp = Root + "/mesh/World/DekorRawa/";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    sealed class Kind
    {
        public string[] prefabs;
        public float size, vary = .2f;      // widest side in metres; 0 keeps the prefab's own size
        public float near, reach;           // distance from the road edge
        public float chance;                // per metre of road and side
        public float space;                 // free distance to other pieces
        public float cluster;               // 0 = even, 1 = only in patches
        public bool small = true, flower, post, box;
        public bool own, fades;             // keeps the model's own colliders; see-through in front of the player
        public int first;
    }

    static readonly Kind Lamp = new() { prefabs = new[] { Root + "/Prefabs/World/Lampu Jalan Kayu.prefab" }, post = true, small = false };
    static readonly Kind Sign = new() { prefabs = new[] { Toon + "Props/Farming Props/TFP_Signpost_02A.prefab" }, post = true, small = false };
    static readonly Kind Bench = new() { prefabs = new[] { Toon + "Props/Exterior Props/TFP_Wooden_Bench_01A.prefab" }, box = true, small = false };
    static readonly Kind Slab = new() { prefabs = new[] { Swamp + "BatuPijakan.prefab" }, size = 1.5f, vary = .15f, small = false };
    static readonly Kind[] Edge =
    {
        new() { prefabs = new[] { KitPath("Rumput Tinggi"), KitPath("Rumput Daun") }, vary = .2f, near = .1f, reach = 1.6f, chance = .22f, space = .6f, cluster = .5f },
        new() { prefabs = new[] { KitPath("Tanaman Daun A"), KitPath("Tanaman Daun B") }, vary = .2f, near = .6f, reach = 2.4f, chance = .07f, space = .9f, cluster = .4f },
    };

    // Trees with colour, from the same farm pack as the rest: mostly blossom, a little plain pink and fresh green between.
    static readonly Kind Blossom = new() { prefabs = new[] { Toon + "Vegetation/Trees/TFP_Orchard_Tree_01A_Stage_1.prefab" }, vary = .14f, size = 5.8f, post = true, small = false };
    static readonly Kind Rosy = new() { prefabs = new[] { Toon + "Vegetation/Trees/TFP_Orchard_Tree_01A_Stage_2.prefab" }, vary = .14f, size = 5.4f, post = true, small = false };
    static readonly Kind Fresh = new() { prefabs = new[] { Toon + "Vegetation/Trees/TFP_Beech_Tree_02D.prefab", Toon + "Vegetation/Trees/TFP_Beech_Tree_03D.prefab" }, vary = .12f, size = 5.2f, post = true, small = false };

    static string[] Letters(string path, string letters) => letters.Select(l => $"{path}{l}.prefab").ToArray();

    static WildRoadPlanner() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-jalanpulauc");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        log = new StringBuilder();
        try { Build(); } catch (System.Exception e) { log.AppendLine(e.ToString()); }
        File.WriteAllText(Path.Combine(Folder, "jalanpulauc.txt"), log + "DONE\n");
    }

    static StringBuilder log;
    static Terrain terrain;
    static TerrainData data;
    static Vector3 origin;
    static float[,,] splat;
    static int dirt;
    static WildRoadPlan plan;
    static System.Random random;
    static readonly List<(Vector2 at, float radius)> taken = new();
    static List<Vector2> trees;
    static List<(string name, Vector2 at)> sceneTrees;
    static readonly Dictionary<GameObject, Bounds> sizes = new();

    static void Build()
    {
        terrain = Terrain.activeTerrains.First(t => t.name == "Terrain_C");
        data = terrain.terrainData;
        origin = terrain.GetPosition();
        splat = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        dirt = System.Array.FindIndex(data.terrainLayers, l => l.name == "TL_Dirt");
        random = new System.Random(4811);
        taken.Clear(); sizes.Clear();
        trees = data.treeInstances.Select(t => new Vector2(origin.x + t.position.x * data.size.x, origin.z + t.position.z * data.size.z)).ToList();
        // Trees that stand in the scene itself, such as the palms in the rivers.
        sceneTrees = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(r => r.bounds.size.y > 2.5f && !r.name.Contains("Leafy_Plant") && r.bounds.size.x < 14f && r.bounds.size.z < 14f && r.GetComponentInParent<Terrain>() == null)
            .Select(r => (r.name, new Vector2(r.transform.position.x, r.transform.position.z)))
            .OrderBy(t => t.Item2.x).ThenBy(t => t.Item2.y).ThenBy(t => t.name, System.StringComparer.Ordinal).ToList(); // found in any order; the layout must not depend on it
        trees.AddRange(sceneTrees.Select(t => t.at));
        Physics.SyncTransforms();

        BuildKit();
        plan = AssetDatabase.LoadAssetAtPath<WildRoadPlan>(PlanPath);
        if (plan == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PlanPath));
            plan = ScriptableObject.CreateInstance<WildRoadPlan>();
            AssetDatabase.CreateAsset(plan, PlanPath);
        }
        plan.bridges.Clear(); plan.models.Clear(); plan.pieces.Clear(); plan.strokes.Clear(); plan.trail.Clear(); plan.stones.Clear();
        plan.dirtLayer = dirt; plan.grassLayer = 0; decks.Clear();
        foreach (Kind kind in new[] { Lamp, Sign, Bench, Slab, Blossom, Rosy, Fresh, Fence, Bush, Toadstool, Wood, Vine, Board, Pebble }.Concat(Edge).Concat(Bunches).Concat(Shrubs))
        {
            kind.first = plan.models.Count;
            foreach (string path in kind.prefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) log.AppendLine("TIDAK ADA " + path);
                else log.AppendLine($"{prefab.name}: ukuran {SizeOf(prefab).size}, skala {prefab.transform.localScale}, putar {prefab.transform.eulerAngles}");
                plan.models.Add(new WildRoadPlan.Model { prefab = prefab, small = kind.small, flower = kind.flower, blossom = kind == Blossom || kind == Rosy, tree = kind.fades || kind == Blossom || kind == Rosy || kind == Fresh, fence = kind.own, post = kind.post, box = kind.box, perches = kind.flower || kind == Edge[0] ? Perches(prefab) : null });
            }
        }

        List<List<Vector2>> roads = Trace(out List<Vector2> junctions, out List<(Vector2 at, Vector2 outward)> ends);
        log.AppendLine($"jalan {roads.Count}, panjang {roads.Sum(Length):0} m, simpang {junctions.Count}, ujung {ends.Count}");
        Bridges(ends);
        foreach (var deck in decks) Straighten(roads, deck.end, deck.outward, deck.tip);
        List<Vector2> trail = Trail(ends);
        if (trail != null) roads.Add(trail);
        foreach (Vector2 j in junctions) Signpost(j);
        foreach (var road in roads) Lamps(road);
        Summit();
        Grove();
        plan.trees = trees.Select(Ground).ToList();
        Fences(roads, junctions);
        Boards(roads);
        foreach (var road in roads) Dress(road);
        Forest(roads);
        Stones(roads);
        Savanna();
        Drifts(roads);
        Cover();
        EditorUtility.SetDirty(plan);
        AssetDatabase.SaveAssetIfDirty(plan);
        foreach (var g in plan.pieces.GroupBy(p => plan.models[p.model].prefab.name)) log.AppendLine($"  {g.Key} x{g.Count()}");
    }

    // ---- Reading the road ----

    static float Dirt(Vector2 p)
    {
        int x = Mathf.FloorToInt((p.x - origin.x) / data.size.x * data.alphamapWidth), z = Mathf.FloorToInt((p.y - origin.z) / data.size.z * data.alphamapHeight);
        return x < 0 || z < 0 || x >= data.alphamapWidth || z >= data.alphamapHeight ? 0f : splat[z, x, dirt];
    }

    /// <summary>Centre lines of the painted road: the mask is thinned to one cell wide (Zhang-Suen) and walked from node to node.</summary>
    static List<List<Vector2>> Trace(out List<Vector2> junctions, out List<(Vector2, Vector2)> ends)
    {
        int w = Mathf.CeilToInt(data.size.x), h = Mathf.CeilToInt(data.size.z);
        Vector2 At(int i) => new(origin.x + i % w + .5f, origin.z + i / w + .5f);
        var on = new bool[w * h];
        for (int i = 0; i < on.Length; i++)
        {
            int x = i % w, z = i / w;
            on[i] = x > 1 && z > 1 && x < w - 2 && z < h - 2 && Dirt(At(i)) > .45f && !Wet(At(i));
        }
        int[] ring = { w, w + 1, 1, 1 - w, -w, -w - 1, -1, w - 1 };
        var remove = new List<int>();
        for (bool changed = true; changed;)
        {
            changed = false;
            for (int pass = 0; pass < 2; pass++)
            {
                remove.Clear();
                for (int i = 0; i < on.Length; i++)
                {
                    if (!on[i]) continue;
                    int count = 0, steps = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        if (on[i + ring[k]]) count++;
                        if (!on[i + ring[k]] && on[i + ring[(k + 1) % 8]]) steps++;
                    }
                    if (count < 2 || count > 6 || steps != 1) continue;
                    bool n = on[i + ring[0]], e = on[i + ring[2]], s = on[i + ring[4]], o = on[i + ring[6]];
                    if (pass == 0 ? (n && e && s) || (e && s && o) : (n && e && o) || (n && s && o)) continue;
                    remove.Add(i);
                }
                foreach (int i in remove) on[i] = false;
                changed |= remove.Count > 0;
            }
        }
        List<int> Next(int i) => ring.Where(r => on[i + r]).Select(r => i + r).ToList();
        int Branches(int i)
        {
            int steps = 0;
            for (int k = 0; k < 8; k++) if (!on[i + ring[k]] && on[i + ring[(k + 1) % 8]]) steps++;
            return steps;
        }

        var roads = new List<List<Vector2>>();
        var joints = new List<Vector2>();
        var tips = new List<(Vector2, Vector2)>();
        var used = new HashSet<(int, int)>();
        for (int start = 0; start < on.Length; start++)
        {
            if (!on[start] || Branches(start) == 2) continue;
            foreach (int step in Next(start))
            {
                if (used.Contains((start, step))) continue;
                var line = new List<int> { start };
                int before = start, here = step;
                while (true)
                {
                    line.Add(here);
                    if (Branches(here) != 2 || line.Count > 5000) break;
                    List<int> next = Next(here).Where(n => n != before && !line.Contains(n)).ToList();
                    if (next.Count == 0) break;
                    // Straight neighbours before diagonal ones, so corners are not cut into two lines.
                    int chosen = next.OrderBy(n => Mathf.Abs(n - here) == 1 || Mathf.Abs(n - here) == w ? 0 : 1).First();
                    before = here; here = chosen;
                }
                used.Add((start, step));
                used.Add((here, line[^2]));
                bool tipA = Branches(start) <= 1, tipB = Branches(here) <= 1;
                if (line.Count < 9 && (tipA || tipB)) continue; // a bump on the road's edge, not a road
                List<Vector2> smooth = Smooth(line.Select(At).ToList());
                // Dirt is also painted as a thin rim along the swamp banks; a real road is a few metres wide.
                if (HalfWidth(smooth) < 1.15f) continue;
                if (line.Count >= 4) roads.Add(smooth);
                if (tipA) tips.Add((smooth[0], (smooth[0] - smooth[Mathf.Min(7, smooth.Count - 1)]).normalized));
                if (tipB) tips.Add((smooth[^1], (smooth[^1] - smooth[Mathf.Max(0, smooth.Count - 8)]).normalized));
                foreach (int node in new[] { start, here })
                    if (Branches(node) > 2 && line.Count > 12 && joints.All(j => (j - At(node)).magnitude > 12f)) joints.Add(At(node));
            }
        }
        // The same road can come out twice where nodes touch each other.
        for (int i = roads.Count - 1; i > 0; i--)
            if (roads.Take(i).Any(o => Same(o, roads[i]))) roads.RemoveAt(i);
        // An end is where no other road goes on; small forks at a road's tip were dropped above and do not count.
        joints.Clear(); tips.Clear();
        foreach (var road in roads)
        foreach (bool last in new[] { false, true })
        {
            Vector2 tip = last ? road[^1] : road[0], inner = last ? road[Mathf.Max(0, road.Count - 10)] : road[Mathf.Min(9, road.Count - 1)];
            int meeting = roads.Count(o => o != road && Mathf.Min((o[0] - tip).magnitude, (o[^1] - tip).magnitude) < 5f);
            if (meeting == 0) tips.Add((tip, (tip - inner).normalized));
            else if (meeting >= 2 && joints.All(j => (j - tip).magnitude > 12f)) joints.Add(tip);
        }
        junctions = joints; ends = tips;
        return roads;
    }

    static bool Same(List<Vector2> a, List<Vector2> b) => Mathf.Abs(Length(a) - Length(b)) < 6f + Length(a) * .1f &&
        ((a[0] - b[0]).magnitude < 4f && (a[^1] - b[^1]).magnitude < 4f || (a[0] - b[^1]).magnitude < 4f && (a[^1] - b[0]).magnitude < 4f) &&
        (a[a.Count / 2] - b[b.Count / 2]).magnitude < 8f;

    static List<Vector2> Smooth(List<Vector2> line)
    {
        for (int pass = 0; pass < 6; pass++)
        {
            var next = new List<Vector2>(line);
            for (int i = 1; i < line.Count - 1; i++) next[i] = (line[i - 1] + line[i] * 2f + line[i + 1]) * .25f;
            line = next;
        }
        return line;
    }

    static float Length(List<Vector2> line)
    {
        float sum = 0f;
        for (int i = 1; i < line.Count; i++) sum += (line[i] - line[i - 1]).magnitude;
        return sum;
    }

    /// <summary>Points every "step" metres along a line, with the direction of travel.</summary>
    static IEnumerable<(Vector2 at, Vector2 along, float distance)> Walk(List<Vector2> line, float step)
    {
        float travelled = 0f, next = step * .5f;
        for (int i = 1; i < line.Count; i++)
        {
            Vector2 leg = line[i] - line[i - 1];
            float length = leg.magnitude;
            if (length < .001f) continue;
            Vector2 along = (line[Mathf.Min(i + 2, line.Count - 1)] - line[Mathf.Max(i - 3, 0)]).normalized;
            for (; next <= travelled + length; next += step) yield return (Vector2.Lerp(line[i - 1], line[i], (next - travelled) / length), along, next);
            travelled += length;
        }
    }

    static float HalfWidth(List<Vector2> line)
    {
        var widths = Walk(line, 2f).Select(w => (EdgeFrom(w.at, new Vector2(w.along.y, -w.along.x)) + EdgeFrom(w.at, new Vector2(-w.along.y, w.along.x))) * .5f).OrderBy(w => w).ToList();
        return widths.Count == 0 ? 0f : widths[widths.Count / 2];
    }

    static float EdgeFrom(Vector2 centre, Vector2 side)
    {
        float d = .6f;
        while (d < 4f && Dirt(centre + side * d) > .4f) d += .2f;
        return d;
    }

    // ---- The world ----

    static Vector3 Ground(Vector2 p)
    {
        var at = new Vector3(p.x, 0f, p.y);
        at.y = plan.Shaped(p, terrain.SampleHeight(at) + origin.y);
        return at;
    }

    static bool Wet(Vector2 p) => FishingWaterSurface.TrySample(new Vector3(p.x, 0f, p.y), out _, out _);

    static bool Free(Vector2 p, float radius, float treeSpace = .9f)
    {
        if (taken.Any(t => (t.at - p).magnitude < t.radius + radius)) return false;
        if (trees.Any(t => (t - p).sqrMagnitude < treeSpace * treeSpace)) return false;
        if (Wet(p)) return false;
        float u = (p.x - origin.x) / data.size.x, v = (p.y - origin.z) / data.size.z;
        if (data.GetSteepness(u, v) > 32f) return false;
        Collider[] hits = Physics.OverlapSphere(Ground(p) + Vector3.up * .9f, Mathf.Max(.3f, radius), ~0, QueryTriggerInteraction.Ignore);
        return hits.All(c => c is TerrainCollider);
    }

    static Bounds SizeOf(GameObject prefab)
    {
        if (sizes.TryGetValue(prefab, out Bounds known)) return known;
        var go = Object.Instantiate(prefab);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.transform.position = Vector3.zero;
        var b = new Bounds();
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<MeshRenderer>())
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        Object.DestroyImmediate(go);
        return sizes[prefab] = b;
    }

    static float Next() => (float)random.NextDouble();

    static void Put(Kind kind, Vector2 p, float yaw, float space, bool lean = false, float lift = -.02f)
    {
        int model = kind.first + random.Next(kind.prefabs.Length);
        GameObject prefab = plan.models[model].prefab;
        if (prefab == null) return;
        Vector3 at = Ground(p), size = SizeOf(prefab).size;
        float factor = kind.size <= 0f ? 1f : kind.size * Mathf.Lerp(1f - kind.vary, 1f + kind.vary, Next()) / Mathf.Max(.05f, Mathf.Max(size.x, size.z));
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.rotation;
        if (lean)
            turn = Quaternion.FromToRotation(Vector3.up, data.GetInterpolatedNormal((p.x - origin.x) / data.size.x, (p.y - origin.z) / data.size.z)) * turn;
        plan.pieces.Add(new WildRoadPlan.Piece { model = model, position = at + Vector3.up * lift, rotation = turn, scale = prefab.transform.localScale.x * factor });
        if (space > 0f) taken.Add((p, space));
    }

    static float YawTo(Vector2 direction) => Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;

    // ---- Placing ----

    /// <summary>Moves the ends of a bridge sideways, as little as needed, so no tree grows through the deck.</summary>
    static (Vector2 a, Vector2 b) BetweenTrees(Vector2 a, Vector2 b)
    {
        Vector2 d = (b - a).normalized, side = new(-d.y, d.x);
        (Vector2 a, Vector2 b) best = (a, b);
        float cost = float.MaxValue;
        for (float s = -4f; s <= 4f; s += .25f)
        for (float e = -4f; e <= 4f; e += .25f)
        {
            Vector2 p = a + side * s, q = b + side * e, along = (q - p).normalized;
            float length = (q - p).magnitude, near = float.MaxValue;
            foreach (Vector2 tree in trees)
            {
                float t = Mathf.Clamp(Vector2.Dot(tree - p, along), -3f, length + 3f);
                near = Mathf.Min(near, (tree - p - along * t).magnitude);
            }
            // Half the deck is 2.1 m wide; a trunk needs a little room beside it.
            float c = Mathf.Abs(s) + Mathf.Abs(e) + Mathf.Max(0f, 2.8f - near) * 40f;
            if (c < cost) { cost = c; best = (p, q); }
        }
        foreach (var (name, at) in sceneTrees)
            if ((at - (a + b) * .5f).magnitude < (b - a).magnitude * .5f + 4f) log.AppendLine($"pohon dekat jembatan {name} {at}");
        log.AppendLine($"geser jembatan {(best.a - a).magnitude:0.00} / {(best.b - b).magnitude:0.00} m, nilai {cost:0.0}");
        return best;
    }

    /// <summary>Two road ends that look at each other over fresh water become one bridge, joined to the road with slabs.</summary>
    static void Bridges(List<(Vector2 at, Vector2 outward)> ends)
    {
        plan.bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/Bridges/Rimba/Jembatan.prefab");
        var filter = plan.bridgePrefab.GetComponentInChildren<MeshFilter>();
        Matrix4x4 m = plan.bridgePrefab.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        var mesh = new Bounds(m.MultiplyPoint3x4(filter.sharedMesh.bounds.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
            mesh.Encapsulate(m.MultiplyPoint3x4(filter.sharedMesh.bounds.center + Vector3.Scale(filter.sharedMesh.bounds.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one)));
        log.AppendLine($"jembatan mesh {mesh.center} {mesh.size}");
        // Nearest pairs first; every road end carries one bridge at most.
        var pairs = new List<(int i, int j)>();
        for (int i = 0; i < ends.Count; i++) for (int j = i + 1; j < ends.Count; j++) pairs.Add((i, j));
        var joined = new HashSet<int>();
        foreach (var (i, j) in pairs.OrderBy(p => (ends[p.i].at - ends[p.j].at).sqrMagnitude))
        {
            if (joined.Contains(i) || joined.Contains(j)) continue;
            Vector2 a = ends[i].at, b = ends[j].at, d = (b - a).normalized;
            float gap = (b - a).magnitude;
            if (gap < 5f || gap > 34f || !Wet((a + b) * .5f)) continue;
            if (Vector2.Dot(ends[i].outward, d) < .3f || Vector2.Dot(ends[j].outward, -d) < .3f) continue;
            joined.Add(i); joined.Add(j);
            (a, b) = BetweenTrees(a, b);
            d = (b - a).normalized; gap = (b - a).magnitude;
            // From the water's edges a little way up both banks.
            float first = float.NaN, last = float.NaN;
            for (float t = -4f; t <= gap + 4f; t += .25f)
                if (Wet(a + d * t)) { if (float.IsNaN(first)) first = t; last = t; }
            Vector3 from = Ground(a + d * (first - 2f)), to = Ground(a + d * (last + 2f));
            Vector3 flat = to - from; flat.y = 0f;
            float span = flat.magnitude, longer = span / mesh.size.x;
            var scale = new Vector3(longer, Mathf.Clamp(Mathf.Sqrt(longer), .8f, 1.2f), 4.2f / mesh.size.z);
            Quaternion turn = Quaternion.LookRotation(Vector3.Cross(flat.normalized, Vector3.up), Vector3.up);
            if (Vector3.Dot(turn * Vector3.right, flat) < 0f) turn *= Quaternion.Euler(0f, 180f, 0f);
            turn = Quaternion.FromToRotation(flat.normalized, (to - from).normalized) * turn;
            Vector3 middle = (from + to) * .5f + Vector3.up * .03f;
            plan.bridges.Add(new WildRoadPlan.Bridge { position = middle - turn * Vector3.Scale(new Vector3(mesh.center.x, 0f, mesh.center.z), scale), rotation = turn, scale = scale });
            for (float t = first - 2f; t <= last + 2f; t += 1f) taken.Add((a + d * t, 2.9f));
            decks.Add((a + d * (first - 2f), -d, ends[i].at));
            decks.Add((a + d * (last + 2f), d, ends[j].at));
            log.AppendLine($"JEMBATAN {from} -> {to} bentang {span:0.0} skala {scale}");
        }
        foreach (var end in ends) log.AppendLine($"ujung jalan {end.at} arah {end.outward}");
    }

    static void Slabs(Vector2 p, Vector2 along)
    {
        var side = new Vector2(along.y, -along.x);
        Put(Slab, p + side * (Next() - .5f) * .5f, Next() * 360f, 0f, true, .01f);
    }

    static void Signpost(Vector2 junction)
    {
        for (int k = 0; k < 24; k++)
        {
            float angle = k * 15f * Mathf.Deg2Rad;
            for (float r = 2.6f; r < 5f; r += .4f)
            {
                Vector2 p = junction + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
                if (Dirt(p) > .15f || !Free(p, .5f)) continue;
                Put(Sign, p, YawTo(junction - p), .8f);
                log.AppendLine($"papan {p}");
                return;
            }
        }
    }

    static void Lamps(List<Vector2> road)
    {
        float next = 5f, nextBench = 30f + Next() * 20f;
        int side = random.Next(2) * 2 - 1;
        foreach (var (at, along, distance) in Walk(road, 1f))
        {
            if (distance < next) continue;
            var out2 = new Vector2(along.y, -along.x) * side;
            Vector2 p = at + out2 * (EdgeFrom(at, out2) + .55f);
            if (Dirt(p) > .3f || !Free(p, .6f, 1.3f)) continue; // try again one metre further
            // The lantern hangs on the lamp's +X side: turn that over the road.
            Vector2 toRoad = -out2;
            Put(Lamp, p, Mathf.Atan2(-toRoad.y, toRoad.x) * Mathf.Rad2Deg, 1f);
            next = distance + 17f;
            side = -side;
            if (distance < nextBench) continue;
            Vector2 seat = p + along * 2.1f;
            if (Dirt(seat) > .3f || !Free(seat, 1f, 1.4f)) continue;
            Put(Bench, seat, YawTo(toRoad) + 90f, 1.2f); // the seat is long along its Z axis
            nextBench = distance + 75f;
        }
    }

    static void Dress(List<Vector2> road)
    {
        foreach (var (at, along, _) in Walk(road, 1f))
        for (int side = -1; side <= 1; side += 2)
        {
            var out2 = new Vector2(along.y, -along.x) * side;
            float edge = EdgeFrom(at, out2);
            for (int k = 0; k < Edge.Length; k++)
            {
                Kind kind = Edge[k];
                float patch = Mathf.PerlinNoise(at.x * .06f + k * 17.3f + 200f, at.y * .06f + k * 5.1f + 200f);
                float chance = kind.chance * Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.4f, .65f, patch)) * 2f, kind.cluster);
                if (Next() > chance) continue;
                Vector2 p = at + out2 * (edge + Mathf.Lerp(kind.near, kind.reach, Next())) + along * (Next() - .5f);
                if ((kind.near >= 0f && Dirt(p) > .4f) || !Free(p, kind.space * .5f)) continue;
                Put(kind, p, Next() * 360f, kind.space * .5f, LiesFlat(kind)); // plants grow upright, only stones and litter follow the slope
            }
        }
    }
}
