using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Where the rocks go: outcrops with one large rock and smaller ones round it, and loose small and medium rocks between.
// Off the road (bare roadside stones looked bad), dry, not steep, clear of trees, bushes, fences, bridges and buildings.
internal static partial class WildRockPlanner
{
    const string PlanPath = Root + "/Resources/World/Wild Rocks.asset", Clumps = Root + "/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClump";
    const int Outcrops = 32, LooseSmall = 110, LooseMedium = 60;

    static Terrain terrain;
    static TerrainData data;
    static Vector3 origin;
    static float[,,] splat;
    static int dirt;
    static System.Random random;
    static WildRoadPlan roads;
    static List<Bounds> swamps;
    static readonly List<(Vector2 at, float radius)> taken = new();
    static readonly Dictionary<Vector2Int, List<(Vector2 at, float radius)>> grown = new();

    static float Next() => (float)random.NextDouble();

    static void Spread()
    {
        terrain = Terrain.activeTerrains.First(t => t.name == "Terrain_C");
        data = terrain.terrainData;
        origin = terrain.GetPosition();
        splat = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        dirt = System.Array.FindIndex(data.terrainLayers, l => l.name == "TL_Dirt");
        random = new System.Random(7301);
        roads = Resources.Load<WildRoadPlan>(WildRoadPlan.ResourcePath);
        swamps = WetlandDecor.FindSwamps();
        taken.Clear(); grown.Clear();
        foreach (TreeInstance t in data.treeInstances) Grown(new Vector2(origin.x + t.position.x * data.size.x, origin.z + t.position.z * data.size.z), .8f);
        foreach (var piece in roads.pieces) if (!roads.models[piece.model].small) Grown(new Vector2(piece.position.x, piece.position.z), 1f);
        foreach (var step in roads.stones) Grown(new Vector2(step.position.x, step.position.z), 1f);
        foreach (var bridge in roads.bridges) Grown(new Vector2(bridge.position.x, bridge.position.z), 9f);
        Physics.SyncTransforms();

        var plan = AssetDatabase.LoadAssetAtPath<WildRockPlan>(PlanPath);
        if (plan == null) { plan = ScriptableObject.CreateInstance<WildRockPlan>(); AssetDatabase.CreateAsset(plan, PlanPath); }
        plan.models.Clear(); plan.rocks.Clear();
        // Two shapes for every size.
        Material stone = Stone();
        foreach (string name in new[] { "B01", "B02", "B02", "C02", "C02 Rendah", "B01 Rendah" }) plan.models.Add(Model(name, stone));

        int[] made = new int[4];
        bool Put(GatherableRockSize size, Vector2 p)
        {
            float width = size switch { GatherableRockSize.Small => Mathf.Lerp(.7f, .95f, Next()), GatherableRockSize.Medium => Mathf.Lerp(1.35f, 1.7f, Next()), _ => Mathf.Lerp(2.4f, 3f, Next()) };
            int model = ((int)size - 1) * 2 + random.Next(2);
            float yaw = Next() * 360f;
            if (!Free(p, width * .5f, size)) return false;
            taken.Add((p, width * .5f));
            plan.rocks.Add(new WildRockPlan.Rock { id = $"{size.ToString().ToLowerInvariant()[0]}{++made[(int)size]:000}", size = size, model = model, position = Ground(p, width * .3f), yaw = yaw, width = width });
            return true;
        }

        var centres = new List<Vector2>();
        for (int tries = 0; tries < 6000 && centres.Count < Outcrops; tries++)
        {
            Vector2 p = Somewhere();
            if (centres.Any(c => (c - p).magnitude < 28f) || !Put(GatherableRockSize.Large, p)) continue;
            centres.Add(p);
            for (int i = 0, medium = 1 + random.Next(2), small = 2 + random.Next(3), put = 0; i < 40 && put < medium + small; i++)
            {
                Vector2 q = p + Turned(Next() * 360f) * Mathf.Lerp(2.4f, 6f, Next());
                if (Put(put < medium ? GatherableRockSize.Medium : GatherableRockSize.Small, q)) put++;
            }
        }
        foreach (var (size, count, space) in new[] { (GatherableRockSize.Medium, LooseMedium, 12f), (GatherableRockSize.Small, LooseSmall, 7f) })
            for (int tries = 0, put = 0; tries < 8000 && put < count; tries++)
            {
                Vector2 p = Somewhere();
                if (!taken.Any(t => (t.at - p).magnitude < space) && Put(size, p)) put++;
            }
        EditorUtility.SetDirty(plan);
        AssetDatabase.SaveAssetIfDirty(plan);
        log.AppendLine($"batu kecil {made[1]}, sedang {made[2]}, besar {made[3]}, gugus {centres.Count}, rawa {swamps.Count}");
        var start = new Vector2(230f, 931f);
        foreach (var size in new[] { GatherableRockSize.Small, GatherableRockSize.Medium, GatherableRockSize.Large })
            log.AppendLine($"{size} terdekat dari titik Play: " + string.Join(", ", plan.rocks.Where(r => r.size == size).OrderBy(r => (new Vector2(r.position.x, r.position.z) - start).magnitude).Take(3)
                .Select(r => string.Format(CultureInfo.InvariantCulture, "{0} ({1:0.0} {2:0.0}) {3:0} m", r.id, r.position.x, r.position.z, (new Vector2(r.position.x, r.position.z) - start).magnitude))));
    }

    static Material Stone()
    {
        const string path = Root + "/Material/World/Batu Pulau C.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Material/World/WildRock.shader")) { enableInstancing = true };
        material.SetTexture("_Grain", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Pack/SoStylized/Textures/Noise/T_NoiseStylized.PNG"));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // The pack's shape, one metre wide and standing on its foot, with how open every spot is and where edges wear pale.
    static Mesh Baked(string name, MeshFilter from)
    {
        const string folder = Root + "/mesh/World/BatuPulauC";
        System.IO.Directory.CreateDirectory(folder);
        string path = $"{folder}/Batu {name}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh();
        mesh.Clear();
        Matrix4x4 turn = from.transform.localToWorldMatrix;
        Vector3[] v = from.sharedMesh.vertices.Select(p => turn.MultiplyPoint3x4(p)).ToArray(), n = from.sharedMesh.normals.Select(p => turn.MultiplyVector(p).normalized).ToArray();
        int[] triangles = from.sharedMesh.triangles;
        var box = new Bounds(v[0], Vector3.zero);
        foreach (Vector3 p in v) box.Encapsulate(p);
        float widest = Mathf.Max(box.size.x, box.size.z);
        for (int i = 0; i < v.Length; i++) v[i] = (v[i] - new Vector3(box.center.x, box.min.y, box.center.z)) / widest;
        // The large ones lie low and broad, so they never hide the player.
        if (name.EndsWith("Rendah"))
            for (int i = 0; i < v.Length; i++) { v[i].y *= .62f; n[i] = new Vector3(n[i].x, n[i].y / .62f, n[i].z).normalized; }
        mesh.vertices = v; mesh.normals = n; mesh.triangles = triangles;
        mesh.RecalculateBounds();

        // Rays from every spot against the rock itself, far away from everything else.
        var stage = new Vector3(0f, 4000f, 0f);
        var go = new GameObject("Batu Sinar") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.position = stage;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        bool back = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        Physics.SyncTransforms();
        var spots = new Dictionary<Vector3Int, (Vector3 normal, List<int> points)>();
        for (int i = 0; i < v.Length; i++)
        {
            var key = Vector3Int.RoundToInt(v[i] * 2000f);
            if (!spots.TryGetValue(key, out var spot)) spot = (Vector3.zero, new List<int>());
            spot.normal += n[i]; spot.points.Add(i);
            spots[key] = spot;
        }
        // Edges: neighbours that fall away on all sides.
        var bend = new float[v.Length]; var links = new int[v.Length];
        for (int i = 0; i < triangles.Length; i++)
        {
            int a = triangles[i], b = triangles[i / 3 * 3 + (i + 1) % 3];
            Vector3 leg = (v[b] - v[a]).normalized;
            bend[a] -= Vector3.Dot(leg, n[a]); bend[b] += Vector3.Dot(leg, n[b]);
            links[a]++; links[b]++;
        }
        var colours = new Color[v.Length];
        const int Rays = 96;
        foreach (var spot in spots.Values)
        {
            Vector3 up = spot.normal.normalized, at = stage + v[spot.points[0]] + up * .012f;
            float open = 0f, sum = 0f;
            for (int i = 0; i < Rays; i++)
            {
                float y = 1f - 2f * (i + .5f) / Rays, r = Mathf.Sqrt(1f - y * y), angle = i * 2.399963f;
                var dir = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
                float weight = Vector3.Dot(dir, up);
                if (weight <= .05f) continue;
                sum += weight;
                if (dir.y < -.05f) { open += weight * Mathf.Clamp01((at.y - stage.y) * 1.6f); continue; } // the ground
                if (Physics.Raycast(at, dir, out RaycastHit hit, .7f)) open += weight * Mathf.Clamp01(hit.distance / .7f) * .6f; else open += weight;
            }
            float edge = Mathf.Clamp01((spot.points.Sum(i => bend[i] / Mathf.Max(1, links[i])) / spot.points.Count - .16f) * 3.2f);
            foreach (int i in spot.points) colours[i] = new Color(Mathf.Clamp01(open / Mathf.Max(.001f, sum)), edge, 0f, 1f);
        }
        Physics.queriesHitBackfaces = back;
        Object.DestroyImmediate(go);
        mesh.colors = colours;
        log.AppendLine($"{name}: terbuka {colours.Min(c => c.r):0.00}..{colours.Average(c => c.r):0.00}..{colours.Max(c => c.r):0.00}, tepi rata {colours.Average(c => c.g):0.00}, titik {v.Length}");
        mesh.UploadMeshData(false);
        if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return mesh;
    }

    static WildRockPlan.Model Model(string name, Material stone)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Clumps + name.Split(' ')[0] + ".fbx");
        var filter = prefab.GetComponentInChildren<MeshFilter>();
        Mesh mesh = Baked(name, filter);
        return new WildRockPlan.Model { mesh = mesh, material = stone, box = mesh.bounds };
    }

    static Vector2 Turned(float degrees) => new(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));
    static Vector2 Somewhere() => new(origin.x + Next() * data.size.x, origin.z + Next() * data.size.z);
    static float Height(Vector2 p) => terrain.SampleHeight(new Vector3(p.x, 0f, p.y)) + origin.y;

    // The lowest ground under it, so no side hangs in the air.
    static Vector3 Ground(Vector2 p, float reach)
    {
        float y = Height(p);
        for (int i = 0; i < 6; i++) y = Mathf.Min(y, Height(p + Turned(i * 60f) * reach));
        return new Vector3(p.x, y, p.y);
    }

    static void Grown(Vector2 at, float radius)
    {
        var cell = new Vector2Int(Mathf.FloorToInt(at.x / 12f), Mathf.FloorToInt(at.y / 12f));
        if (!grown.TryGetValue(cell, out var list)) grown[cell] = list = new List<(Vector2, float)>();
        list.Add((at, radius));
    }

    static bool Free(Vector2 p, float radius, GatherableRockSize size)
    {
        float u = (p.x - origin.x) / data.size.x, v = (p.y - origin.z) / data.size.z;
        if (u < .01f || v < .01f || u > .99f || v > .99f || data.GetSteepness(u, v) > (size == GatherableRockSize.Small ? 24f : 17f)) return false;
        if (taken.Any(t => (t.at - p).magnitude < t.radius + radius + .35f)) return false;
        if (roads.Savanna(p) > .2f && size != GatherableRockSize.Small) return false;
        if (swamps.Any(b => p.x > b.min.x && p.x < b.max.x && p.y > b.min.z && p.y < b.max.z)) return false;
        var cell = new Vector2Int(Mathf.FloorToInt(p.x / 12f), Mathf.FloorToInt(p.y / 12f));
        for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
            if (grown.TryGetValue(cell + new Vector2Int(x, z), out var list) && list.Any(t => (t.at - p).magnitude < t.radius + radius)) return false;
        // Dry all round, and nothing of the road (old or repainted) within reach.
        float away = radius + (size == GatherableRockSize.Small ? 1.6f : 2.6f);
        for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < 12; i++)
            {
                Vector2 q = p + Turned(i * 30f) * (away * ring / 2f);
                if (FishingWaterSurface.TrySample(new Vector3(q.x, 0f, q.y), out _, out _)) return false;
                int x = Mathf.Clamp((int)((q.x - origin.x) / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1), z = Mathf.Clamp((int)((q.y - origin.z) / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
                if (splat[z, x, dirt] > .2f) return false;
                if (ring == 0) break;
            }
        foreach (var stroke in roads.strokes)
            for (int i = 1; i < stroke.points.Count; i++)
            {
                Vector2 a = stroke.points[i - 1], leg = stroke.points[i] - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, leg) / Mathf.Max(.0001f, leg.sqrMagnitude));
                if (!stroke.erase && (p - a - leg * t).magnitude < stroke.halfWidth + away) return false;
            }
        for (int i = 1; i < roads.trail.Count; i++)
        {
            Vector2 a = new(roads.trail[i - 1].x, roads.trail[i - 1].z), leg = new Vector2(roads.trail[i].x, roads.trail[i].z) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, leg) / Mathf.Max(.0001f, leg.sqrMagnitude));
            if ((p - a - leg * t).magnitude < 5f + radius) return false;
        }
        var at = new Vector3(p.x, Height(p), p.y);
        return Physics.OverlapSphere(at + Vector3.up * .8f, radius + .4f, ~0, QueryTriggerInteraction.Ignore).All(c => c is TerrainCollider);
    }
}
