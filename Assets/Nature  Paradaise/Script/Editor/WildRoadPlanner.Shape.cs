using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The shape of the roads: straight on to every bridge, a trail up to the summit, stone steps and the savanna. Everything
// goes into the plan; WildRoads applies it to the terrain copy used while playing. The terrain asset is only read.
internal static partial class WildRoadPlanner
{
    static readonly List<(Vector2 end, Vector2 outward, Vector2 tip)> decks = new();
    const float RoadHalf = 1.9f, TrailHalf = 1.45f;
    static readonly Vector2 SummitNear = new(-103f, 860f);

    static bool LiesFlat(Kind kind) => kind.prefabs.Any(p => p.Contains("Rocks") || p.Contains("Serasah") || p.Contains("Batu"));

    static Vector2 Cell => new(data.size.x / data.alphamapWidth, data.size.z / data.alphamapHeight);

    // Plans a repaint and applies it to our copy of the paint, so lamps and flowers follow the new road.
    static void Stroke(List<Vector2> points, float halfWidth, bool erase)
    {
        var stroke = new WildRoadPlan.Stroke { points = points.ToList(), halfWidth = halfWidth, erase = erase };
        plan.strokes.Add(stroke);
        plan.Paint(splat, 0, 0, new Vector2(origin.x, origin.z), Cell, stroke);
    }

    // ---- Straight on to the bridge ----

    static void Straighten(List<List<Vector2>> roads, Vector2 end, Vector2 outward, Vector2 tip)
    {
        List<Vector2> road = roads.OrderBy(r => Mathf.Min((r[0] - tip).magnitude, (r[^1] - tip).magnitude)).First();
        if ((road[0] - tip).magnitude > (road[^1] - tip).magnitude) road.Reverse();
        // Where the new line joins the old road: far enough for a gentle curve.
        float wanted = Mathf.Min(24f, Length(road) * .6f), travelled = 0f;
        int join = 1;
        while (join < road.Count - 2 && travelled < wanted) { travelled += (road[join] - road[join - 1]).magnitude; join++; }
        Vector2 meet = road[join], along = (road[Mathf.Min(join + 6, road.Count - 1)] - meet).normalized;
        float span = (meet - end).magnitude;
        Vector2 p1 = end + outward * Mathf.Min(10f, span * .55f), p2 = meet - along * Mathf.Min(7f, span * .35f);
        var curve = new List<Vector2>();
        int steps = Mathf.CeilToInt(span * 1.2f);
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1f - t;
            curve.Add(u * u * u * end + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * meet);
        }
        var old = road.Take(join + 1).ToList();
        old.Insert(0, tip + (tip - road[Mathf.Min(6, road.Count - 1)]).normalized * 3f);
        Stroke(old, RoadHalf + 1f, true);
        var paint = curve.ToList();
        paint.Insert(0, end - outward * .8f);
        // Some of the old road again behind the join, which the round end of the erased part has nibbled at.
        for (int i = join + 1; i < road.Count && (road[i] - meet).magnitude < 6f; i++) paint.Add(road[i]);
        Stroke(paint, RoadHalf, false);
        road.RemoveRange(0, join);
        road.InsertRange(0, curve.Take(curve.Count - 1));
        log.AppendLine($"lurus {end} arah {outward} bertemu jalan {meet} ({span:0} m)");
    }

    // ---- The trail to the summit ----

    static float Raw(Vector2 p) => terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + origin.y;

    /// <summary>From the highest road end to the summit: the cheapest line that is never too steep and passes no cliff rocks or trees.</summary>
    static List<Vector2> Trail(List<(Vector2 at, Vector2 outward)> ends)
    {
        Vector2 start = ends.Where(e => (e.at - SummitNear).magnitude < 170f).OrderByDescending(e => Raw(e.at)).First().at;
        const float Step = 1.5f;
        var min = new Vector2(Mathf.Min(start.x, SummitNear.x) - 30f, Mathf.Min(start.y, SummitNear.y) - 45f);
        int w = Mathf.CeilToInt((Mathf.Abs(start.x - SummitNear.x) + 60f) / Step), h = Mathf.CeilToInt((Mathf.Abs(start.y - SummitNear.y) + 90f) / Step);
        Vector2 At(int i) => min + new Vector2(i % w + .5f, i / w + .5f) * Step;
        var ground = new float[w * h];
        var solid = new bool[w * h];
        for (int i = 0; i < ground.Length; i++)
        {
            Vector2 p = At(i);
            ground[i] = Raw(p);
            solid[i] = Wet(p) || Physics.Raycast(new Vector3(p.x, 300f, p.y), Vector3.down, out RaycastHit hit, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore) && hit.collider is not TerrainCollider && hit.point.y > ground[i] + .25f
                || trees.Any(t => (t - p).sqrMagnitude < 2.4f * 2.4f);
        }
        var tight = new bool[w * h];
        for (int i = 0; i < ground.Length; i++)
        {
            int x = i % w, z = i / w;
            tight[i] = x < 3 || z < 3 || x > w - 4 || z > h - 4;
            for (int dx = -2; dx <= 2 && !tight[i]; dx++) for (int dz = -2; dz <= 2; dz++) if (dx * dx + dz * dz <= 5 && solid[i + dx + dz * w]) { tight[i] = true; break; }
        }
        // The summit: highest free, fairly level spot of the ridge.
        int goal = Enumerable.Range(0, ground.Length).Where(i => !tight[i] && (At(i) - SummitNear).magnitude < 22f)
            .OrderByDescending(i => ground[i] - Slope(i) * 6f).DefaultIfEmpty(-1).First();
        if (goal < 0) { log.AppendLine("PUNCAK: tidak ada tempat bebas"); return null; }
        float Slope(int i) => Mathf.Max(Mathf.Abs(ground[i + 1] - ground[i - 1]), Mathf.Abs(ground[i + w] - ground[i - w])) / (2f * Step);
        int from = Enumerable.Range(0, ground.Length).Where(i => !tight[i]).OrderBy(i => (At(i) - start).sqrMagnitude).First();
        var cost = Enumerable.Repeat(float.MaxValue, ground.Length).ToArray();
        var came = Enumerable.Repeat(-1, ground.Length).ToArray();
        var open = new SortedSet<(float f, int i)>();
        cost[from] = 0f; open.Add((0f, from));
        (int x, int z)[] moves = { (1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1), (2, 1), (1, 2), (-1, 2), (-2, 1), (-2, -1), (-1, -2), (1, -2), (2, -1) };
        while (open.Count > 0)
        {
            var (_, i) = open.Min; open.Remove(open.Min);
            if (i == goal) break;
            foreach (var (dx, dz) in moves)
            {
                int j = i + dx + dz * w;
                if (j < 0 || j >= tight.Length || tight[j]) continue;
                float length = Mathf.Sqrt(dx * dx + dz * dz) * Step, grade = Mathf.Abs(ground[j] - ground[i]) / length;
                if (grade > .72f) continue;
                float over = Mathf.Max(0f, grade - .28f), side = Mathf.Max(0f, Slope(j) - .5f);
                float c = cost[i] + length * (1f + over * over * 45f + side * side * 5f);
                if (c >= cost[j]) continue;
                if (cost[j] < float.MaxValue) open.Remove((cost[j] + (At(j) - At(goal)).magnitude, j));
                cost[j] = c; came[j] = i;
                open.Add((c + (At(j) - At(goal)).magnitude, j));
            }
        }
        if (came[goal] < 0) { log.AppendLine($"PUNCAK: tidak ada jalur dari {start} ke {At(goal)}"); return null; }
        var line = new List<Vector2>();
        for (int i = goal; i >= 0; i = came[i]) line.Add(At(i));
        line.Add(start);
        line.Reverse();
        line = Smooth(Smooth(line));
        var points = new List<Vector2> { line[0] };
        points.AddRange(Walk(line, 1.2f).Select(p => p.at));
        points.Add(line[^1]);
        for (int i = points.Count - 2; i > 0; i--) if ((points[i] - points[i + 1]).magnitude < .7f || (points[i] - points[i - 1]).magnitude < .7f) points.RemoveAt(i);
        // Even out the climb: never steeper than about 28 degrees where the ground allows it.
        float[] y = points.Select(Raw).ToArray();
        // The last metres are one level place, or the edge of the wide top would be a ledge across the path.
        bool Top(int i) => (points[i] - points[^1]).magnitude < 4.9f;
        float plateau = Enumerable.Range(0, y.Length).Where(Top).Average(i => y[i]);
        for (int pass = 0; pass < 260; pass++)
        {
            float[] next = y.ToArray();
            for (int i = 1; i < y.Length - 1; i++)
            {
                next[i] = Mathf.Lerp(y[i], (y[i - 1] + y[i + 1]) * .5f, .5f);
                next[i] = Mathf.Lerp(next[i], Raw(points[i]), .012f);
            }
            for (int i = 0; i < y.Length; i++) if (Top(i)) next[i] = plateau;
            y = next;
        }
        float steepest = 0f, cut = 0f, length2 = 0f;
        for (int i = 1; i < y.Length; i++)
        {
            float run = (points[i] - points[i - 1]).magnitude;
            length2 += run;
            steepest = Mathf.Max(steepest, Mathf.Abs(y[i] - y[i - 1]) / Mathf.Max(.1f, run));
            cut = Mathf.Max(cut, Mathf.Abs(y[i] - Raw(points[i])));
        }
        for (int i = 0; i < y.Length; i++)
        {
            bool top = (points[i] - points[^1]).magnitude < 1.5f;
            plan.trail.Add(new Vector4(points[i].x, y[i], points[i].y, top ? 4.2f : TrailHalf));
        }
        Stroke(points, TrailHalf, false);
        Stroke(new List<Vector2> { points[^1], points[^1] + Vector2.right * .1f }, 3.6f, false);
                log.AppendLine($"PUNCAK {start} ({y[0]:0.0} m) -> {points[^1]} ({y[^1]:0.0} m) panjang {length2:0} m, tanjakan terbesar {Mathf.Atan(steepest) * Mathf.Rad2Deg:0} derajat, gali/timbun terbesar {cut:0.0} m");
        return points;
    }

    /// <summary>A place to rest and look around on top.</summary>
    static void Summit()
    {
        if (plan.trail.Count < 3) return;
        Vector4 top = plan.trail[^1], before = plan.trail[^4];
        var centre = new Vector2(top.x, top.z);
        Vector2 ahead = (centre - new Vector2(before.x, before.z)).normalized, side = new(-ahead.y, ahead.x);
        Put(Lamp, centre + side * 3f, Mathf.Atan2(side.y, -side.x) * Mathf.Rad2Deg, .8f);
        Put(Lamp, centre - side * 3f, Mathf.Atan2(-side.y, side.x) * Mathf.Rad2Deg, .8f);
        Put(Bench, centre + ahead * 1.7f, YawTo(ahead) + 90f, 1.2f);
        Vector4 foot = plan.trail[2];
        var start = new Vector2(foot.x, foot.z);
        Vector2 along = (new Vector2(plan.trail[6].x, plan.trail[6].z) - start).normalized;
        Put(Sign, start + new Vector2(-along.y, along.x) * (TrailHalf + .7f), YawTo(-along), .8f);
    }

    // ---- Stones ----

    static void Stones(List<List<Vector2>> roads)
    {
        // The look comes from the swamp's stepping stones: same material, and points on their part of the atlas.
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/DekorRawa/BatuSusun.prefab");
        plan.stoneMaterial = source.GetComponentInChildren<MeshRenderer>().sharedMaterial;
        Vector2[] uv = source.GetComponentInChildren<MeshFilter>().sharedMesh.uv;
        plan.stoneUvs.Clear();
        // Only its pale stone colours: the dark cracks and the moss would look like holes at this size.
        var atlas = new Texture2D(2, 2);
        string image = plan.stoneMaterial.mainTexture != null ? AssetDatabase.GetAssetPath(plan.stoneMaterial.mainTexture) : null;
        bool read = image != null && (image.EndsWith(".png") || image.EndsWith(".jpg")) && atlas.LoadImage(File.ReadAllBytes(image));
        var pale = uv.Distinct().Select(q => (q, c: read ? atlas.GetPixelBilinear(q.x, q.y) : Color.gray)).Where(e => e.c.g < (e.c.r + e.c.b) * .5f + .03f && e.c.b <= e.c.r + .005f && e.c.r - e.c.b < .2f).OrderByDescending(e => e.c.grayscale).ToList(); // warm greys and beige: no blue, no moss
        for (int i = 0; i < 12; i++) plan.stoneUvs.Add(pale[i * (pale.Count - 1) / 24].q);
        log.AppendLine("warna batu " + read + " " + pale[0].c + " .. " + pale[(pale.Count - 1) * 11 / 24].c);
        Object.DestroyImmediate(atlas);

        List<Vector2> trail = plan.trail.Count > 0 ? roads[^1] : null;
        // Stone steps where the trail climbs.
        int steps = 0;
        if (trail != null)
            foreach (var (at, along, _) in Walk(trail, .62f))
            {
                float grade = (Ground(at + along * .8f).y - Ground(at - along * .8f).y) / 1.6f;
                if (grade < .2f) continue;
                steps++;
                var across = new Vector2(along.y, -along.x);
                for (int k = -1; k <= 1; k++)
                {
                    Vector2 p = at + across * (k * .82f + (Next() - .5f) * .12f) + along * ((Next() - .5f) * .1f);
                    plan.stones.Add(new WildRoadPlan.Stone { position = Ground(p), yaw = YawTo(along) + (Next() - .5f) * 14f, size = Mathf.Lerp(.84f, .98f, Next()), kind = WildRoadPlan.StoneKind.Step });
                }
            }
        log.AppendLine($"batu {plan.stones.Count}, anak tangga {steps}");
    }

    /// <summary>The highest points of a plant, spread over it: blossoms and tips to sit on.</summary>
    static List<Vector3> Perches(GameObject prefab)
    {
        var points = new List<Vector3>();
        if (prefab == null) return points;
        var lod = prefab.GetComponentInChildren<LODGroup>();
        Renderer[] shown = lod != null ? lod.GetLODs()[0].renderers : prefab.GetComponentsInChildren<Renderer>();
        var all = new List<Vector3>();
        foreach (Renderer r in shown)
        {
            var filter = r != null ? r.GetComponent<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null) continue;
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            all.AddRange(filter.sharedMesh.vertices.Select(v => toRoot.MultiplyPoint3x4(v)));
        }
        // "Up" in the prefab: some of these models lie on their side until the prefab turns them.
        Vector3 up = Quaternion.Inverse(prefab.transform.rotation) * Vector3.up;
        if (all.Count == 0) return points;
        float top = all.Max(v => Vector3.Dot(v, up));
        foreach (Vector3 v in all.Where(v => Vector3.Dot(v, up) > top * .6f).OrderByDescending(v => Vector3.Dot(v, up)))
        {
            if (points.Any(p => Vector3.ProjectOnPlane(p - v, up).magnitude < .22f)) continue;
            points.Add(v);
            if (points.Count == 6) break;
        }
        return points;
    }


    // ---- Savanna: the open, level land in the east that the main road runs through ----

    // Blossom trees: small groves on the meadow and a pair at both ends of every bridge. The trees that stand already stay.
    static void Grove()
    {
        plan.blossoms.Clear();
        System.Random others = random;
        random = new System.Random(77); // the flowers and grass keep the places they have
        int meadow = 0, bridges = 0;
        var centres = new List<Vector2>();
        for (int n = 0; n < 4000 && centres.Count < 7; n++)
        {
            Vector2 c = new Vector2(219f, 928f) + new Vector2((Next() * 2f - 1f) * 40f, (Next() * 2f - 1f) * 72f);
            if (centres.Any(o => (o - c).magnitude < 21f)) continue;
            int planted = 0;
            for (int k = 0; k < 80 && planted < 3 + centres.Count % 2; k++)
            {
                Vector2 p = c + new Vector2(Next() * 2f - 1f, Next() * 2f - 1f) * 8.5f;
                if (Tree(planted < 2 ? Blossom : planted == 2 ? Rosy : Fresh, p)) planted++;
            }
            if (planted == 0) continue;
            centres.Add(c); meadow += planted;
        }
        foreach (var deck in decks)
        {
            Vector2 side = new Vector2(-deck.outward.y, deck.outward.x);
            foreach (int s in new[] { -1, 1 })
                for (int k = 0; k < 40; k++)
                    if (Tree(k < 25 || s > 0 ? Blossom : Rosy, deck.end + deck.outward * Mathf.Lerp(-1f, 7f, Next()) + side * s * Mathf.Lerp(3.6f, 7.5f, Next()))) { bridges++; break; }
        }
        // Strewn at random: in the swamp near its water, then over the whole island, never two close together.
        List<Bounds> swamps = WetlandDecor.FindSwamps();
        bool Swamp(Vector2 p) => swamps.Any(b => p.x > b.min.x && p.x < b.max.x && p.y > b.min.z && p.y < b.max.z);
        int[] sand = Enumerable.Range(0, data.terrainLayers.Length).Where(i => data.terrainLayers[i].name.IndexOf("Sand", System.StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
        int Strew(int want, float apart, System.Func<Vector2, bool> here)
        {
            int count = 0;
            for (int n = 0; n < 20000 && count < want; n++)
            {
                var p = new Vector2(origin.x + Next() * data.size.x, origin.z + Next() * data.size.z);
                if (!here(p) || Raw(p) < 14f || plan.blossoms.Any(b => new Vector2(b.x - p.x, b.z - p.y).sqrMagnitude < apart * apart)) continue;
                int x = Mathf.Clamp(Mathf.FloorToInt((p.x - origin.x) / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1), z = Mathf.Clamp(Mathf.FloorToInt((p.y - origin.z) / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
                if (sand.Sum(i => splat[z, x, i]) > .3f) continue;
                if (Tree(Next() < .75f ? Blossom : Rosy, p)) count++;
            }
            return count;
        }
        int marsh = Strew(18, 7f, p => Swamp(p) && Enumerable.Range(0, 8).Any(k => Wet(p + new Vector2(Mathf.Cos(k * .785f), Mathf.Sin(k * .785f)) * 9f)));
        int wild = Strew(75, 14f, p => !Swamp(p));
        random = others;
        log.AppendLine($"pohon berbunga: padang {meadow} di {centres.Count} kelompok, dekat jembatan {bridges}, rawa {marsh}, seluruh pulau {wild}, ketinggian {plan.blossoms.Min(b => b.y):0} - {plan.blossoms.Max(b => b.y):0} m");
    }

    static bool Tree(Kind kind, Vector2 p)
    {
        // The crown stays off the road, other trees, water and slopes.
        if (!Free(p, 1.7f, 4.6f) || Raw(p) > 48f) return false;
        for (int k = 0; k < 16; k++)
        {
            var round = new Vector2(Mathf.Cos(k * .3927f), Mathf.Sin(k * .3927f));
            if (Dirt(p + round * 2.4f) > .2f || Dirt(p + round * 1.2f) > .2f || Wet(p + round * 1.2f)) return false;
        }
        if (plan.strokes.Any(s => !s.erase && s.points.Any(q => (q - p).magnitude < s.halfWidth + 2.2f))) return false;
        Put(kind, p, Next() * 360f, 1.2f, false, -.06f);
        trees.Add(p);
        if (kind == Blossom || kind == Rosy) plan.blossoms.Add(Ground(p));
        return true;
    }

    static void Savanna()
    {
        plan.savannaCentre = new Vector2(219f, 928f);
        plan.savannaSize = new Vector2(47f, 82f);
        float lowest = float.MaxValue, highest = float.MinValue;
        int inside = 0;
        for (float x = plan.savannaCentre.x - 50f; x < plan.savannaCentre.x + 50f; x += 4f)
        for (float z = plan.savannaCentre.y - 85f; z < plan.savannaCentre.y + 85f; z += 4f)
        {
            var p = new Vector2(x, z);
            if (plan.Savanna(p) < .5f) continue;
            inside++;
            float y = Raw(p);
            lowest = Mathf.Min(lowest, y); highest = Mathf.Max(highest, y);
        }
        plan.herds.Clear();
        Herd("Kuda", "Horse", "Horses/TFP_Horse_01", "ACEB", "TFP_Horse_01", "Galop_Regular", new Vector2(212f, 958f), 4, 1f, 1.3f, 6.2f, 6f, 2f);
        Herd("Banteng", "Bull", "Cows/TFP_Bull_01", "BDA", "TFP_Bull", "Trot_Regular", new Vector2(232f, 900f), 3, 1f, .9f, 3.2f, 4f, 2.2f);
        Herd("Kambing", "Goat", "Goats/TFP_Goat_01", "ACBD", "TFP_Goat_01", "Trot_Regular", new Vector2(208f, 893f), 4, 1f, .8f, 3.4f, 4.5f, 1.3f);
        Herd("Angsa", "Goose", "Geese/TFP_Goose_01", "ABCD", "TFP_Goose_01", "RunWingFlap_Regular", new Vector2(228f, 984f), 4, 1f, .5f, 2.8f, 3.5f, .8f);
        log.AppendLine("kawanan " + string.Join(" ", plan.herds.Select(h => h.kind + "x" + h.count + "/" + h.prefabs.Count(q => q != null) + " klip " + (h.idle != null) + (h.eat != null) + (h.walk != null) + (h.run != null) + " savana " + plan.Savanna(h.home).ToString("0.0"))));
        log.AppendLine($"savana {inside * 16} m2, tinggi {lowest:0} - {highest:0} m, pohon di dalam {trees.Count(t => plan.Savanna(t) > .5f)}");
    }

    static void Herd(string kind, string folder, string prefab, string letters, string clip, string run, Vector2 home, int count, float scale, float walkSpeed, float runSpeed, float shy, float width)
    {
        AnimationClip Load(string name)
        {
            var c = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>($"{Root}/Pack/Toon Series/Toon Farm Pack/Animations/Animal Animations/{folder}/{clip}_{name}.controller");
            return c != null ? c.animationClips.FirstOrDefault() : null;
        }
        plan.herds.Add(new WildRoadPlan.Herd
        {
            kind = kind, prefabs = letters.Select(l => AssetDatabase.LoadAssetAtPath<GameObject>($"{Toon}Animals/{prefab}{l}.prefab")).ToList(),
            idle = Load("Idle_01_Regular"), eat = Load("Eating_01_Regular"), walk = Load("Walk_Regular"), run = Load(run),
            home = home, count = count, scale = scale, walkSpeed = walkSpeed, runSpeed = runSpeed, shy = shy, width = width,
        });
    }
}
