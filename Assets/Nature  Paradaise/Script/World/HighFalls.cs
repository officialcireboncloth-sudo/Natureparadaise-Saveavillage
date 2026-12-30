using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The tall waterfall at the spring of the wild island's river (Pulau C): grassy cliffs around the pool, water falling
/// thirty metres, a rope bridge across in front of it, a grassy hill with a footpath up to it on the south side and a bench to look from.
/// Built while playing by <see cref="WildRoads"/>; neither Map.unity nor the terrain is changed.
/// Local space of <see cref="Root"/>: origin on the water below the fall, +z towards the camera, +x to the south.
/// </summary>
public sealed class HighFalls : MonoBehaviour
{
    static readonly Vector3 Origin = new(30.9f, 48.9f, 814.2f);
    static readonly Quaternion Facing = Quaternion.LookRotation(new Vector3(.96f, 0f, .28f).normalized);
    const float Top = 30f, Deck = 12.15f, BridgeZ = 12f, BridgeNorth = -17.5f, BridgeSouth = 20f, Sag = 1.5f, HalfDeck = 1.05f;

    struct Cliff { public int mesh; public float x, z, radius, top, tall, yaw; }
    static readonly Cliff[] Cliffs =
    {
        new() { mesh = 1, x = 0f, z = -12.5f, radius = 14f, top = Top, tall = 40f, yaw = 20f },     // the water comes over this one
        new() { mesh = 0, x = -20f, z = -9f, radius = 14.5f, top = 18f, tall = 27f, yaw = 75f },    // joins the ridge in the north
        new() { mesh = 0, x = 18.5f, z = -9f, radius = 12.5f, top = 21.5f, tall = 32f, yaw = 200f },
        new() { mesh = 1, x = 29f, z = .5f, radius = 9f, top = 13.4f, tall = 22f, yaw = 130f },
        new() { mesh = 0, x = 25.5f, z = 12f, radius = 6.8f, top = Deck, tall = 18f, yaw = 300f },  // south end of the bridge
        new() { mesh = 1, x = -23f, z = 12.5f, radius = 7f, top = Deck, tall = 30f, yaw = 250f },   // north end of the bridge
    };

    // The footpath up to the bridge, from the pool to the southern cliff top; a hill of earth is raised under it.
    static readonly Vector3[] PathKeys =
    {
        new(29f, Deck - .1f, 12f), new(33.5f, Deck - .25f, 12.3f), new(39f, 9.9f, 14.5f), new(43.5f, 7.1f, 20f), new(42.5f, 4.1f, 27f),
        new(37f, 1.1f, 31.5f), new(31f, -1.6f, 32f), new(25.8f, -3.6f, 30.4f), new(22f, -3.95f, 28.4f)
    };
    static Vector3[] path, earth, flat;

    // The side way down to the island's road by the coast; it leaves the footpath half way.
    static readonly Vector3[] BranchKeys = { default, new(45f, .6f, 31.6f), new(51f, -1.4f, 30f), new(56f, -3.5f, 27f), new(61.5f, -5.5f, 23.5f) };
    // Only trodden, without earth under it: on to the bench at the pool.
    static readonly Vector3[] BenchKeys = { new(22f, 0f, 28.4f), new(17f, 0f, 27f), new(12f, 0f, 27.2f), new(9f, 0f, 27f) };
    static readonly Vector3[] NorthKeys = { new(-28f, 0f, 10.6f), new(-31f, 0f, 9.6f), new(-34.5f, 0f, 8.6f) };

    /// <summary>The footpath from top to foot (local), about every half metre.</summary>
    public static Vector3[] Footpath
    {
        get
        {
            if (path != null) return path;
            return path = Smooth(PathKeys);
        }
    }

    // Everything the hill is raised under: the footpath and its branch.
    static Vector3[] Earth
    {
        get
        {
            if (earth != null) return earth;
            BranchKeys[0] = Footpath[54];
            return earth = Footpath.Concat(Smooth(BranchKeys)).ToArray();
        }
    }
    static Vector3[] Flat => flat ??= Smooth(BenchKeys).Concat(Smooth(NorthKeys)).ToArray();

    static Vector3[] Smooth(Vector3[] keys)
    {
        const int per = 12;
        var p = new Vector3[(keys.Length - 1) * per + 1];
        Vector3 Key(int i) => keys[Mathf.Clamp(i, 0, keys.Length - 1)];
        for (int i = 0; i < p.Length; i++)
        {
            int k = Mathf.Min(i / per, keys.Length - 2);
            float u = i / (float)per - k;
            Vector3 a = Key(k - 1), b = Key(k), c = Key(k + 1), d = Key(k + 2);
            p[i] = .5f * (2f * b + (c - a) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (3f * b - a - 3f * c + d) * u * u * u);
            p[i].y = Mathf.Lerp(b.y, c.y, u);
        }
        return p;
    }

    // How high the hill stands here, and how far the footpath is.
    static float Hill(float x, float z, out float away, out float pathHeight)
    {
        float high = -99f, near = float.MaxValue;
        pathHeight = 0f;
        foreach (Vector3 p in Earth)
        {
            float d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
            if (d < near) { near = d; pathHeight = p.y; }
            if (d > 900f) continue;
            float down = Mathf.Max(0f, Mathf.Sqrt(d) - 1.8f);
            high = Mathf.Max(high, p.y - down * down / (down + 2.4f) * 1.12f);
        }
        away = Mathf.Sqrt(near);
        return high;
    }

    static bool OnHill(Vector3 l)
    {
        foreach (Vector3 p in Earth)
        {
            float r = Mathf.Max(2.4f, (p.y + 4f) * .95f + 2f);
            if ((p.x - l.x) * (p.x - l.x) + (p.z - l.z) * (p.z - l.z) < r * r) return true;
        }
        return false;
    }

    /// <summary>On the footpath up to the bridge: no grass there.</summary>
    public static bool OnFootpath(float x, float z)
    {
        Vector3 l = Local(new Vector3(x, Origin.y, z));
        return Mathf.Abs(l.x) < 66f && l.z > 4f && l.z < 40f && Trodden(l.x, l.z) < 1.8f;
    }

    // Metres to the middle of the nearest path.
    static float Trodden(float x, float z)
    {
        float near = float.MaxValue;
        foreach (Vector3 p in Earth) near = Mathf.Min(near, (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z));
        foreach (Vector3 p in Flat) near = Mathf.Min(near, (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z));
        return Mathf.Sqrt(near);
    }

    // The plunge pool: an uneven oval that the big fall and both veils land in and the river leaves.
    const float PoolX = 14.2f, PoolZ = 10f, PoolBack = 15f, PoolAt = 8f, PoolDeep = 2.6f, Outlet = 18.6f;
    float level = -1f; // of the water, below the origin

    // 0 in the middle of the pool, 1 at its shore. At the back it runs in under the cliffs, so all three falls drop
    // into water however close to the wall they hang.
    static float Pool(float x, float z)
    {
        float a = Mathf.Atan2(z - PoolAt, x);
        return new Vector2(x / PoolX, (z - PoolAt) / (z < PoolAt ? PoolBack : PoolZ)).magnitude / (1f + Mathf.Sin(a * 3f + .6f) * .055f + Mathf.Sin(a * 5f + 2f) * .04f);
    }

    /// <summary>Inside the plunge pool: no meadow grows there.</summary>
    public static bool InPool(float x, float z)
    {
        Vector3 l = Local(new Vector3(x, Origin.y, z));
        return Pool(l.x, l.z) < 1.04f;
    }

    static HighFalls instance;
    public static Transform Root => instance != null ? instance.transform : null;
    public static Vector3 World(float x, float y, float z) => Origin + Facing * new Vector3(x, y, z);
    static Vector3 Local(Vector3 p) => Quaternion.Inverse(Facing) * (p - Origin);

    /// <summary>The river beginning that this waterfall feeds.</summary>
    public static bool Feeds(Vector3 spring) => instance != null && (spring - Origin).sqrMagnitude < 700f;

    /// <summary>Inside one of the cliffs or under the raised hill: anything standing on the ground there is buried.</summary>
    public static bool Buried(Vector3 p, float margin = 0f)
    {
        Vector3 l = Local(p);
        foreach (Cliff c in Cliffs)
            if ((l.x - c.x) * (l.x - c.x) + (l.z - c.z) * (l.z - c.z) < (c.radius + margin) * (c.radius + margin)) return true;
        return OnHill(l);
    }

    /// <summary>On the way between the bridge and the summit trail, or at the foot of the hill path: no fence there.</summary>
    public static bool Gateway(Vector3 p)
    {
        Vector2 q = new(p.x, p.z), a = new(32f, 846f), leg = new Vector2(9f, 861f) - a;
        Vector3 l = Local(p);
        return (q - a - leg * Mathf.Clamp01(Vector2.Dot(q - a, leg) / leg.sqrMagnitude)).magnitude < 3.2f || new Vector2(l.x - 22f, l.z - 28.4f).magnitude < 5f;
    }

    /// <summary>Where a tree would stand in the picture or in the way.</summary>
    public static bool KeepsClear(Vector3 p)
    {
        Vector3 l = Local(p);
        if (Mathf.Abs(l.x) > 60f || Mathf.Abs(l.z) > 60f) return false;
        return Buried(p, 3.5f) || Mathf.Abs(l.x) < 17f && l.z > 0f && l.z < 30f;
    }

    /// <summary>How far back along its view the camera must stay so that no cliff (or tree on it) is cut open.</summary>
    public static float Clearance(Vector3 focus, Vector3 forward)
    {
        if (instance == null || (focus - Origin).sqrMagnitude > 80f * 80f) return 0f;
        float need = 0f;
        Vector3 level = new Vector3(forward.x, 0f, forward.z).normalized;
        foreach (Cliff c in Cliffs) need = Mathf.Max(need, Vector3.Dot(focus - (World(c.x, c.top + 7f, c.z) - level * c.radius), forward) + 3f);
        return need;
    }

    HighFallsKit kit;
    Transform dressing, ledges, sway, player;
    Material mistMaterial, bowMaterial, cliff, stone, falling;
    AudioSource roar;
    ParticleSystem mist;
    float nextRipple, nextSearch, lean, still, since;
    Vector3 stood;
    readonly List<Collider> tops = new();

    public static void Build(Transform parent, WildRoadPlan plan, Terrain island)
    {
        var kit = Resources.Load<HighFallsKit>(HighFallsKit.ResourcePath);
        if (kit == null || kit.fall == null) return;
        var go = new GameObject("Air Terjun Tinggi");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(Origin, Facing);
        instance = go.AddComponent<HighFalls>();
        instance.kit = kit;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        instance.Shape(island);
        instance.Raise(plan);
        if (Application.isEditor) Debug.Log($"[HighFalls] dibangun dalam {clock.ElapsedMilliseconds} ms");
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        TopDownCameraFollow.Vista = Vector2.zero;
        foreach (Object o in made) if (o != null) Destroy(o);
    }

    readonly List<Object> made = new();
    T Own<T>(T o) where T : Object { made.Add(o); return o; }

    GameObject Part(string name, Mesh mesh, bool shadows, params Material[] materials) => Part(name, mesh, transform, shadows, materials);
    static GameObject Part(string name, Mesh mesh, Transform parent, bool shadows, params Material[] materials)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = materials;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.receiveShadows = shadows;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    TerrainData land;
    Vector3 landAt;

    // On one of the dirt roads.
    bool OnRoad(Vector3 p)
    {
        if (land == null) return false;
        int dirt = System.Array.FindIndex(land.terrainLayers, a => a != null && a.name.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0);
        if (dirt < 0) return false;
        int x = Mathf.Clamp((int)((p.x - landAt.x) / land.size.x * land.alphamapWidth), 1, land.alphamapWidth - 2), z = Mathf.Clamp((int)((p.z - landAt.z) / land.size.z * land.alphamapHeight), 1, land.alphamapHeight - 2);
        float[,,] around = land.GetAlphamaps(x - 1, z - 1, 3, 3);
        for (int i = 0; i < 9; i++) if (around[i / 3, i % 3, dirt] > .12f) return true;
        return false;
    }

    // On the terrain copy that exists only while playing: a basin for the pool, and slopes of earth against the cliffs
    // so that they grow out of the hill instead of standing on it.
    void Shape(Terrain island)
    {
        bool found = false;
        for (float z = Outlet; z > 12f && !found; z -= 1f)
            for (int i = 0; i <= 16 && !found; i++)
                if (FishingWaterSurface.TrySample(World((i + 1) / 2 * (i % 2 == 0 ? 1 : -1), 0f, z), out float y, out _)) { level = y - Origin.y; found = true; }
        level = Mathf.Clamp(level, -1.8f, -.3f);
        var host = island.GetComponent<TerrainRuntimeDataHost>();
        if (host == null || !host.EnsureInitialized()) return;
        TerrainData data = host.RuntimeData;
        land = data; landAt = island.GetPosition();
        Vector3 o = island.GetPosition(), size = data.size;
        const float Reach = 64f;
        int res = data.heightmapResolution;
        int Index(float metres, float all, int n) => Mathf.Clamp(Mathf.RoundToInt(metres / all * (n - 1)), 0, n - 1);
        int x0 = Index(Origin.x - Reach - o.x, size.x, res), x1 = Index(Origin.x + Reach - o.x, size.x, res), z0 = Index(Origin.z - Reach - o.z, size.z, res), z1 = Index(Origin.z + Reach - o.z, size.z, res);
        float[,] heights = data.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                Vector3 l = Local(new Vector3(o.x + (x + x0) / (res - 1f) * size.x, Origin.y, o.z + (z + z0) / (res - 1f) * size.z));
                float before = o.y + heights[z, x] * size.y - Origin.y, h = before, e = Pool(l.x, l.z), rough = Mathf.PerlinNoise(l.x * .16f + 40f, l.z * .16f + 40f);
                // The hill under the footpath, let into the ground softly; it ends just under the turf of the cliff top.
                if (l.x > 8f && l.z > -8f && l.z < 56f)
                {
                    float hill = Hill(l.x, l.z, out float away, out float pathHeight) + (rough - .5f) * Mathf.Clamp(away - 2f, 0f, 4f) * .5f;
                    float soft = Mathf.Clamp01(.5f + (hill - h) / 3f);
                    h = Mathf.Max(h, Mathf.Lerp(h, hill, soft) + soft * (1f - soft) * .75f);
                    h = Mathf.Lerp(h, pathHeight, 1f - Mathf.SmoothStep(0f, 1f, (away - 1.5f) / 1.8f));
                    float inCliff = new Vector2(l.x - 25.5f, l.z - 12f).magnitude;
                    h = Mathf.Min(h, Mathf.Lerp(Deck - 1.6f, Deck + 1f, Mathf.Clamp01((inCliff - 5.4f) / .8f)));
                }
                float slope = 0f;
                foreach (Cliff c in Cliffs)
                {
                    float d = new Vector2(l.x - c.x, l.z - c.z).magnitude - c.radius * .94f, wide = 3.2f + rough * 3.4f;
                    if (d > wide) continue;
                    float k = 1f - Mathf.Clamp01(d / wide);
                    slope = Mathf.Max(slope, Mathf.Clamp(c.top - 1.5f - h, 0f, (1.4f + rough * 2.8f) * k * k));
                }
                h += slope * Mathf.SmoothStep(0f, 1f, (e - 1.05f) / .5f);
                bool outlet = Mathf.Abs(l.x) < 6f && l.z > PoolAt;
                if (e < 1f) h = Mathf.Min(h, level - PoolDeep * Mathf.SmoothStep(0f, 1f, (1f - e) / .62f) - .02f);
                else if (e < 1.9f && !outlet)
                {
                    float metres = (e - 1f) * (PoolX + PoolZ) * .5f;
                    h = Mathf.Clamp(h, level + Mathf.Min(.22f, metres * .3f), level + .08f + metres * .55f + metres * metres * .06f);
                }
                heights[z, x] = Mathf.Clamp01((h + Origin.y - o.y) / size.y);
            }
        data.SetHeights(x0, z0, heights);

        TerrainLayer[] layers = data.terrainLayers;
        PaintHill(data, layers, o, size);

        // Sand on the bottom.
        int sand = System.Array.FindIndex(layers, a => a != null && a.name.IndexOf("Sand", System.StringComparison.OrdinalIgnoreCase) >= 0);
        if (sand < 0) return;
        int w = data.alphamapWidth, tall = data.alphamapHeight;
        x0 = Index(Origin.x - 12f - o.x, size.x, w); x1 = Index(Origin.x + 46f - o.x, size.x, w); z0 = Index(Origin.z - 22f - o.z, size.z, tall); z1 = Index(Origin.z + 24f - o.z, size.z, tall);
        float[,,] maps = data.GetAlphamaps(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        for (int z = 0; z < maps.GetLength(0); z++)
            for (int x = 0; x < maps.GetLength(1); x++)
            {
                Vector3 l = Local(new Vector3(o.x + (x + x0 + .5f) / w * size.x, Origin.y, o.z + (z + z0 + .5f) / tall * size.z));
                float amount = Mathf.SmoothStep(1f, 0f, (Pool(l.x, l.z) - .97f) / .1f);
                // And on the river bed just below it, or the clear water would show grass there.
                if (amount < 1f && l.z > PoolAt && l.z < 44f && Mathf.Abs(l.x) < 14f && FishingWaterSurface.TrySample(World(l.x, 0f, l.z), out _, out _))
                    amount = Mathf.Max(amount, Mathf.SmoothStep(1f, 0f, (l.z - 30f) / 14f));
                if (amount <= 0f) continue;
                for (int k = 0; k < layers.Length; k++) maps[z, x, k] = maps[z, x, k] * (1f - amount) + (k == sand ? amount : 0f);
            }
        data.SetAlphamaps(x0, z0, maps);
    }

    // Grass over the raised earth and a trodden path on it.
    void PaintHill(TerrainData data, TerrainLayer[] layers, Vector3 o, Vector3 size)
    {
        int dirt = System.Array.FindIndex(layers, a => a != null && a.name.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0);
        int w = data.alphamapWidth, tall = data.alphamapHeight;
        int X(float x) => Mathf.Clamp((int)((x - o.x) / size.x * w), 0, w - 1);
        int Z(float z) => Mathf.Clamp((int)((z - o.z) / size.z * tall), 0, tall - 1);
        // The grass that already grows where the hill comes to stand.
        Vector3 middle = World(38f, 0f, 24f);
        float[,,] here = data.GetAlphamaps(Mathf.Min(X(middle.x), w - 4), Mathf.Min(Z(middle.z), tall - 4), 4, 4);
        int grass = 0;
        float most = -1f;
        for (int k = 0; k < layers.Length; k++)
        {
            float sum = 0f;
            for (int i = 0; i < 16; i++) sum += here[i / 4, i % 4, k];
            if (sum > most && k != dirt) { most = sum; grass = k; }
        }
        int x0 = X(Origin.x - 6f), x1 = X(Origin.x + 72f), z0 = Z(Origin.z - 66f), z1 = Z(Origin.z + 40f);
        float[,,] maps = data.GetAlphamaps(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
        for (int z = 0; z < maps.GetLength(0); z++)
            for (int x = 0; x < maps.GetLength(1); x++)
            {
                Vector3 l = Local(new Vector3(o.x + (x + x0 + .5f) / w * size.x, Origin.y, o.z + (z + z0 + .5f) / tall * size.z));
                if (l.z < 0f || l.z > 60f) continue;
                float hill = Hill(l.x, l.z, out _, out _), away = Trodden(l.x, l.z);
                float green = Mathf.Clamp01((hill - Ground(l.x, l.z) + 1.2f) / .8f), uneven = (Mathf.PerlinNoise(l.x * .55f + 5f, l.z * .55f + 9f) - .5f) * .9f;
                float trodden = dirt < 0 ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (away + uneven - 1.2f) / .8f);
                if (dirt >= 0) green *= 1f - maps[z, x, dirt]; // the roads that are there stay
                if (green <= 0f && trodden <= 0f) continue;
                for (int k = 0; k < layers.Length; k++)
                {
                    float m = Mathf.Lerp(maps[z, x, k], k == grass ? 1f : 0f, green);
                    maps[z, x, k] = Mathf.Lerp(m, k == dirt ? 1f : 0f, trodden);
                }
            }
        data.SetAlphamaps(x0, z0, maps);
    }

    // Clear still water over the basin; the river's own surface is taken away there, and runs clearer from here on.
    void FillPool()
    {
        const int rings = 12, around = 56;
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
        for (int i = 0; i <= rings; i++)
            for (int j = 0; j < around; j++)
            {
                float e = i / (float)rings * 1.1f, a = j * Mathf.PI * 2f / around;
                Vector2 unit = new(Mathf.Cos(a) * PoolX, Mathf.Sin(a) * PoolZ);
                float reach = 1f / Mathf.Max(.01f, Pool(unit.x, PoolAt + unit.y));
                var p = new Vector3(unit.x * reach * e, level, PoolAt + unit.y * reach * e);
                v.Add(p);
                // Metres to the shore / 2, sea, distance from the river, depth / 6: what the lake's shader expects.
                c.Add(new Color(Mathf.Clamp01((1f - e) * 12f * .5f), 0f, 1f, Mathf.Clamp01((level - Ground(p.x, p.z)) / 6f)));
                if (i == 0) continue;
                int n = (j + 1) % around, q = i * around, r = q - around;
                t.AddRange(new[] { r + j, q + n, q + j, r + j, r + n, q + n });
            }
        var mesh = Own(new Mesh { name = "Kolam Air Terjun" });
        mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var water = Own(new Material(kit.poolMaterial) { name = "Kolam Jernih" });
        void Set(Material m, string name, float x) { if (m.HasFloat(name)) m.SetFloat(name, x); }
        Set(water, "_ShoreAlpha", .03f); Set(water, "_ClearDepth", 7.5f); Set(water, "_DeepAt", 4.5f); Set(water, "_RippleStrength", .34f); Set(water, "_WaveSize", 9f); Set(water, "_DriftSpeed", .7f);
        Set(water, "_CausticStrength", .12f); Set(water, "_Glint", .25f); Set(water, "_Sparkle", .2f); Set(water, "_CausticDepth", 2.6f); Set(water, "_CausticSize", 1.3f); Set(water, "_RingStrength", 1f); Set(water, "_RimStrength", .3f);
        if (water.HasVector("_Absorption")) water.SetVector("_Absorption", new Vector4(.32f, .06f, .05f, 0f));
        if (water.HasColor("_ShallowColor")) water.SetColor("_ShallowColor", new Color(.42f, .86f, .82f));
        if (water.HasColor("_DeepColor")) water.SetColor("_DeepColor", new Color(.16f, .55f, .66f));
        Part("Kolam Air Terjun", mesh, false, water);

        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.bounds.Contains(World(0f, level, 13f)) && !r.bounds.Intersects(new Bounds(World(0f, level, 13f), Vector3.one * 6f))) continue;
            Material[] materials = r.sharedMaterials;
            int river = System.Array.FindIndex(materials, m => m != null && m.shader != null && m.shader.name.Contains("River"));
            var filter = r.GetComponent<MeshFilter>();
            if (river < 0 || filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
            Mesh cut = Own(Instantiate(filter.sharedMesh));
            cut.name = filter.sharedMesh.name;
            Vector3[] points = cut.vertices;
            Matrix4x4 to = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            for (int s = 0; s < cut.subMeshCount; s++)
            {
                int[] all = cut.GetTriangles(s);
                var keep = new List<int>(all.Length);
                for (int i = 0; i + 2 < all.Length; i += 3)
                {
                    Vector3 m = to.MultiplyPoint3x4((points[all[i]] + points[all[i + 1]] + points[all[i + 2]]) / 3f);
                    if (Mathf.Abs(m.x) < 18f && m.z < 21f && m.z > -12f && Pool(m.x, m.z) < .97f) continue;
                    keep.Add(all[i]); keep.Add(all[i + 1]); keep.Add(all[i + 2]);
                }
                if (keep.Count < all.Length) cut.SetTriangles(keep, s);
            }
            filter.sharedMesh = cut;
            Material clear = Own(new Material(materials[river]) { name = materials[river].name });
            Set(clear, "_ShoreAlpha", .04f); Set(clear, "_ChannelAlpha", .13f); Set(clear, "_RippleStrength", .22f); Set(clear, "_FoamStrength", .4f); Set(clear, "_CausticStrength", .1f);
            if (clear.HasColor("_DeepColor")) clear.SetColor("_DeepColor", new Color(.3f, .7f, .72f));
            if (clear.HasVector("_Absorption")) clear.SetVector("_Absorption", new Vector4(.38f, .07f, .06f, 0f));
            materials[river] = clear;
            r.sharedMaterials = materials;
        }
        FishingWaterSurface.Invalidate();
    }

    // Weed, stones and lilies in the clear water.
    void Underwater(WildRoadPlan plan, System.Random random)
    {
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        float share = PhoneView.Active ? .55f : 1f;
        var weed = plan.models.FindAll(m => m.prefab != null && (m.prefab.name.StartsWith("Rumput") || m.prefab.name.StartsWith("Tanaman"))).ConvertAll(m => m.prefab).ToArray();
        // The marsh plants are painted dark; brighter copies suit the clear pool.
        var bright = new Dictionary<Material, Material>();
        Material Bright(Material m)
        {
            if (m == null || !m.HasColor("_BaseColor")) return m;
            if (!bright.TryGetValue(m, out Material copy))
            {
                bright[m] = copy = Own(new Material(m) { name = m.name + " Kolam" });
                copy.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(2.3f, 2.3f, 1.7f, 1f));
            }
            return copy;
        }
        void Plant(GameObject[] kinds, Vector3 at, float scale)
        {
            if (kinds == null || kinds.Length == 0) return;
            GameObject go = Instantiate(kinds[random.Next(kinds.Length)], dressing);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, R(0f, 360f), 0f) * go.transform.localRotation;
            go.transform.localScale *= scale;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (kinds == weed) continue;
                Material[] own = r.sharedMaterials;
                for (int k = 0; k < own.Length; k++) own[k] = Bright(own[k]);
                r.sharedMaterials = own;
            }
        }
        for (int i = 0, tries = 0; i < 95 * share && tries < 1600; tries++)
        {
            // Weed in clumps on the bottom, off the spot where the water comes down.
            float x = R(-PoolX, PoolX), z = R(PoolAt - PoolZ, PoolAt + PoolZ), e = Pool(x, z), ground = Ground(x, z), deep = level - ground;
            if (e > .9f || deep < .55f || Mathf.Abs(x) < 3.6f && z < landZ + 5f || Mathf.PerlinNoise(x * .35f + 9f, z * .35f + 3f) < .42f || OnTop(x, z, out Vector3 rock) && rock.y > level) continue;
            i++;
            Plant(weed, new Vector3(x, ground - .03f, z), Mathf.Clamp(deep * R(.55f, .85f), .5f, 1.5f));
        }
        for (int i = 0, tries = 0; i < 30 && tries < 300; tries++)
        {
            float x = R(-PoolX, PoolX), z = R(PoolAt - PoolZ, PoolAt + PoolZ);
            if (Pool(x, z) > .97f) continue;
            i++;
            Boulder(random, new Vector3(x, Ground(x, z) - .1f, z), R(.3f, .95f), false);
        }
        for (int i = 0, tries = 0; i < 26 * share && tries < 600; tries++)
        {
            float a = R(0f, Mathf.PI * 2f), x = Mathf.Cos(a) * PoolX, z = PoolAt + Mathf.Sin(a) * PoolZ, k = R(.86f, .98f) / Pool(x, z);
            x *= k; z = PoolAt + (z - PoolAt) * k;
            if (Mathf.Abs(x) < 5f || OnTop(x, z, out Vector3 rock) && rock.y > level) continue;
            i++;
            Plant(kit.shorePlants, new Vector3(x, Ground(x, z) - .03f, z), R(.8f, 1.25f));
        }
        for (int i = 0, tries = 0; i < 13 * share && tries < 400; tries++)
        {
            float x = R(-PoolX, PoolX), z = R(PoolAt - 1f, PoolAt + PoolZ), e = Pool(x, z);
            if (e > .86f || e < .5f || Mathf.Abs(x) < 4.6f || OnTop(x, z, out Vector3 rock) && rock.y > level) continue;
            i++;
            Plant(kit.floatingPlants, new Vector3(x, level + .03f, z), R(.8f, 1.2f));
        }
    }

    void Raise(WildRoadPlan plan)
    {
        var random = new System.Random(77);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        // Warmer than the pack's blue grey, to sit with the meadow.
        cliff = Own(new Material(kit.cliffMaterial) { name = "Tebing Air Terjun" });
        if (cliff.HasFloat("_TopLayer_Blend_Offset")) cliff.SetFloat("_TopLayer_Blend_Offset", .3f);
        if (cliff.HasFloat("_Moss")) cliff.SetFloat("_Moss", 1f);
        // The rock of the mountain itself.
        if (kit.mountainRock != null && cliff.HasTexture("_Rock_Texture")) { cliff.SetTexture("_Rock_Texture", kit.mountainRock); if (cliff.HasFloat("_Rock_Scale")) cliff.SetFloat("_Rock_Scale", 7.5f); }
        if (cliff.HasFloat("_Moss_Offset")) cliff.SetFloat("_Moss_Offset", -.04f);
        if (cliff.HasColor("_Rock_Tint")) cliff.SetColor("_Rock_Tint", new Color(1.3f, 1.2f, 1.04f, 1f));
        stone = Own(new Material(kit.rockMaterial) { name = "Batu Air Terjun" });
        if (stone.HasColor("_Rock_Tint")) stone.SetColor("_Rock_Tint", new Color(1.35f, 1.22f, 1.02f, 1f));
        foreach (Cliff c in Cliffs) tops.Add(Rock(kit.cliffs[c.mesh], c.x, c.z, c.radius, c.top, c.tall, c.yaw, "Tebing"));
        // Fallen blocks of the same stone around the pool.
        foreach (var (x, z, r, top) in new[] { (-6.2f, 2.8f, 1.7f, 1.3f), (6.4f, 2.2f, 2.1f, 1.7f), (-7.6f, 5.6f, 1.2f, .8f), (8.4f, 5f, 1.4f, .9f), (3.4f, 8.2f, .8f, .35f), (-3.6f, 7.2f, .65f, .3f), (-9f, 1f, 2.4f, 3.2f), (10f, .6f, 2.6f, 3.9f) })
        {
            // Pushed out to the shore, half in the water.
            float outward = z < PoolAt - 1.5f ? 1f : Mathf.Max(1f, .97f / Mathf.Max(.2f, Pool(x, z)));
            var foot = new Vector3(x * outward, 0f, PoolAt + (z - PoolAt) * outward);
            // Not in front of the veils: their splash should be seen.
            if (foot.z < PoolAt) foreach (float veil in new[] { -7.6f, 8.2f }) if (Mathf.Abs(foot.x - veil) < 3.4f) foot = new Vector3(veil + Mathf.Sign(veil) * (4.2f + r * .5f), 0f, foot.z + 1.4f);
            foot.y = Mathf.Max(Ground(foot.x, foot.z) - .5f, level - r * .55f);
            Boulder(random, foot, r * 1.25f, true);
        }
        Physics.SyncTransforms();
        FillPool();
        Ledges(plan, random);
        ClearView();

        Water(random);
        dressing = new GameObject("Hiasan").transform;
        dressing.SetParent(transform, false);
        Underwater(plan, random);
        Bridge(random, plan);
        Dress(plan, random);
    }

    Collider Rock(Mesh mesh, float x, float z, float radius, float top, float tall, float yaw, string name)
    {
        Bounds b = mesh.bounds;
        GameObject go = Part(name, mesh, true, cliff);
        float across = radius / ((b.extents.x + b.extents.z) * .5f), up = tall / b.size.y;
        go.transform.localScale = new Vector3(across, up, across);
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localPosition = new Vector3(x, top - b.max.y * up, z);
        var c = go.AddComponent<MeshCollider>();
        c.sharedMesh = mesh;
        return c;
    }

    void Boulder(System.Random random, Vector3 foot, float width, bool solid)
    {
        Mesh mesh = kit.rocks[random.Next(kit.rocks.Length)];
        Bounds b = mesh.bounds;
        float s = width / Mathf.Max(b.size.x, b.size.z);
        GameObject go = Part("Batu", mesh, true, stone);
        Quaternion turn = Quaternion.Euler(0f, random.Next(360), 0f);
        go.transform.localScale = Vector3.one * s;
        go.transform.localRotation = turn;
        go.transform.localPosition = foot - turn * new Vector3(b.center.x, b.min.y, b.center.z) * s;
        if (solid) go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // The front of the rock wall at this height, seen from the camera's side.
    bool Face(float x, float y, out float z)
    {
        z = float.NegativeInfinity;
        var ray = new Ray(World(x, y, 40f), Facing * Vector3.back);
        foreach (Collider c in tops) if (c.name == "Tebing" && c.Raycast(ray, out RaycastHit hit, 70f)) z = Mathf.Max(z, Local(hit.point).z);
        return z > -30f;
    }

    // Stones that stick out of the bare walls, with green on them.
    void Ledges(WildRoadPlan plan, System.Random random)
    {
        var green = plan.models.FindAll(m => m.prefab != null && (m.prefab.name.StartsWith("Semak") || m.prefab.name.StartsWith("Tanaman") || m.prefab.name.StartsWith("Rambat")));
        ledges = new GameObject("Tumbuhan Dinding").transform;
        ledges.SetParent(transform, false);
        foreach (var (x, y, w) in new[] { (-7.4f, 23f, 4.2f), (-5.4f, 9f, 3.4f), (-10.5f, 14.5f, 4.6f), (-12.5f, 6f, 3.6f), (-17f, 11f, 4.8f), (-23f, 14f, 3.8f), (6.2f, 25f, 3.8f), (5.6f, 13f, 3.2f), (9.6f, 19f, 4.4f), (11f, 8f, 4.4f), (15f, 14.5f, 5f), (18.5f, 6.5f, 4f), (21f, 17f, 3.6f), (27f, 4f, 3.4f) })
        {
            // None where the bridge comes in.
            if (!Face(x, y, out float z) || Mathf.Abs(y - Deck) < 6f && z > 5f && Mathf.Abs(x) < 21f) continue;
            Boulder(random, new Vector3(x, y - w * .45f, z - w * .12f), w, false);
            if (green.Count == 0) continue;
            for (int i = 0; i < 2; i++)
            {
                GameObject go = Instantiate(green[random.Next(green.Count)].prefab, ledges);
                go.transform.localPosition = new Vector3(x + (i - .5f) * w * .45f, y + .05f, z + w * .16f);
                go.transform.localRotation = Quaternion.Euler(random.Next(-8, 8), random.Next(360), 0f);
                go.transform.localScale = Vector3.one * (.7f + (float)random.NextDouble() * .5f);
                foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            }
        }
    }

    // Palms and the like set down by hand in the pool: gone while playing, the scene keeps them.
    void ClearView()
    {
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Vector3 p = r.transform.position;
            if ((p - Origin).sqrMagnitude > 4200f || r.transform.IsChildOf(transform) || r.bounds.size.x > 25f) continue;
            Vector3 l = Local(p);
            if (Mathf.Abs(l.x) < 11f && l.z > -4f && l.z < 24f || Buried(p))
            {
                if (Application.isEditor) Debug.Log($"[HighFalls] sembunyi {(r.transform.parent != null ? r.transform.parent.name + "/" : "")}{r.name} {l:0}");
                r.enabled = false;
                foreach (Collider c in r.GetComponents<Collider>()) c.enabled = false;
            }
        }
    }

    // Straight down onto the cliffs; false beside them.
    bool OnTop(float x, float z, out Vector3 local)
    {
        local = new Vector3(x, float.NegativeInfinity, z);
        var ray = new Ray(World(x, 50f, z), Vector3.down);
        foreach (Collider c in tops)
            if (c.Raycast(ray, out RaycastHit hit, 80f) && hit.normal.y > .6f) local.y = Mathf.Max(local.y, hit.point.y - Origin.y);
        return local.y > -20f;
    }

    // ---- Water ----

    void Water(System.Random random)
    {
        // Turquoise all the way with plenty of white, and quicker than the low falls of the pack.
        falling = Own(new Material(kit.fallMaterial) { name = "Air Jatuh" });
        void Tone(string name, Color c) { if (falling.HasColor(name)) falling.SetColor(name, c); }
        void Set(string name, float v) { if (falling.HasFloat(name)) falling.SetFloat(name, v); }
        Tone("_Top_Color", new Color(.34f, .72f, .86f, 0f)); Tone("_Bottom_Color", new Color(.52f, .88f, .92f, 0f));
        Set("_Fall_Speed", .26f); Set("_Noise_Threshold", .5f); Set("_Emissive", .2f); Set("_Opacity_Top", .58f); Set("_Opacity_Bottom", .42f);
        // The rock face right under the rim, so the curtain hangs just in front of it.
        float rim = 1.2f, rimHeight = Top;
        for (float z = 4f; z > -8f; z -= .1f) if (OnTop(0f, z, out Vector3 at) && at.y > Top - 1.5f) { rim = z - .5f; rimHeight = OnTop(0f, rim, out Vector3 edge) ? edge.y : at.y; break; }
        rimZ = rim;
        Curtain(0f, rim, 1.55f, rimHeight + .12f, 1.15f);
        // Two thin veils beside the main fall.
        foreach (float x in new[] { -7.6f, 8.2f })
        {
            float edge = float.NaN;
            float height = 0f;
            for (float z = 5f; z > -10f; z -= .1f) if (OnTop(x, z, out Vector3 at) && at.y > 12f) { edge = z; height = at.y; break; }
            if (!float.IsNaN(edge)) Curtain(x, edge, .34f, height + .05f, .55f);
        }

        // The stream on top, laid over the ground it runs on.
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var colours = new List<Color>(); var t = new List<int>();
        const int rows = 22, columns = 6;
        for (int i = 0; i <= rows; i++)
        {
            float k = i / (float)rows, z = Mathf.Lerp(rim - 17f, rim + .55f, k), middle = Mathf.Sin(k * 4.4f) * 1.6f * (1f - k), half = Mathf.Lerp(1.1f, 3.1f, k);
            for (int j = 0; j <= columns; j++)
            {
                float u = j / (float)columns, x = middle + (u - .5f) * 2f * half;
                float y = z < rim && OnTop(x, z, out Vector3 at) ? at.y : rimHeight;
                v.Add(new Vector3(x, y + .09f, z)); uv.Add(new Vector2(u, k)); colours.Add(new Color(1f, 1f, 1f, Mathf.Clamp01(k * 6f)));
                if (i == 0 || j == 0) continue;
                int a = v.Count - 1, b = a - 1, c = a - columns - 1, d = c - 1;
                t.AddRange(new[] { a, c, b, b, c, d });
            }
        }
        var mesh = Own(new Mesh { name = "Aliran Atas" });
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(colours); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Shader own = Shader.Find("Nature Paradise/Waterfall");
        var stream = Own(new Material(own) { name = "Aliran Atas" });
        stream.SetFloat("_Mode", 0f); stream.SetFloat("_Length", 17f); stream.SetFloat("_Width", 3f); stream.SetFloat("_Speed", .8f);
        stream.SetColor("_Color", new Color(.36f, .74f, .82f, .9f));
        Part("Aliran Atas", mesh, false, stream);
        foreach (var (x, z, r) in new[] { (-1.6f, -17.6f, 1.5f), (.6f, -18.4f, 1.9f), (2.2f, -17f, 1.2f), (-3.2f, -15f, .8f), (3.4f, -3.4f, .7f), (-3.6f, -2f, .8f) })
            Boulder(random, new Vector3(x, Top - r * .5f, rim + z), r * 2.2f, true);

        // Foam where it lands, spray and a rainbow.
        var foam = Own(new Material(own) { name = "Busa Air Terjun Tinggi" });
        foam.SetFloat("_Mode", 1f);
        GameObject disc = Part("Busa", Own(Disc(5.2f)), false, foam);
        disc.transform.localPosition = new Vector3(0f, level + .06f, landZ + 1.6f);
        mistMaterial = Own(new Material(own) { name = "Kabut Air Terjun Tinggi", renderQueue = 3010 });
        mistMaterial.SetFloat("_Mode", 2f);
        // Where the pool runs over into the river: a line of low stones.
        for (float x = -6.5f; x <= 6.5f; x += 1.15f)
        {
            float z = PoolAt + 4f;
            while (z < 24f && Pool(x, z) < .99f) z += .15f;
            if (level - Ground(x, z) < -.15f) continue;
            float size = .55f + Mathf.PerlinNoise(x * 1.7f, 3f) * .75f;
            Boulder(random, new Vector3(x, level - size * .42f, z + Mathf.PerlinNoise(x * 2.3f, 8f) - .5f), size, false);
        }
        foreach (Vector3 end in veilEnds)
        {
            GameObject splash = Part("Busa Kecil", Own(Disc(2.1f)), false, foam);
            splash.transform.localPosition = new Vector3(end.x, level + .055f, end.z + .4f);
            if (Application.isEditor) Debug.Log($"[HighFalls] air terjun kecil x {end.x}: jatuh di z {end.z:0.0}, kolam {Pool(end.x, end.z):0.00} (di bawah 1 = di dalam), dalam air {level - Ground(end.x, end.z):0.0} m");
        }
        Spray(landZ);
        // A small puff of the same mist under each veil.
        foreach (Vector3 end in veilEnds)
        {
            ParticleSystem puff = Instantiate(mist, mist.transform.parent);
            puff.name = "Kabut Kecil";
            puff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            puff.transform.localPosition = new Vector3(end.x, level + .1f, end.z + .4f);
            var main = puff.main; main.startSize = new ParticleSystem.MinMaxCurve(.9f, 2.2f); main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3f); main.maxParticles = PhoneView.Active ? 8 : 16;
            var emission = puff.emission; emission.rateOverTime = PhoneView.Active ? 3.5f : 7f;
            var shape = puff.shape; shape.scale = new Vector3(1.6f, .3f, .9f);
            var drift = puff.velocityOverLifetime; drift.x = new ParticleSystem.MinMaxCurve(-.12f, .12f); drift.y = new ParticleSystem.MinMaxCurve(.05f, .3f); drift.z = new ParticleSystem.MinMaxCurve(.05f, .3f);
            var thin = puff.colorOverLifetime;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.38f, .3f), new GradientAlphaKey(0f, 1f) });
            thin.color = g;
            puff.Play();
            puffs.Add(puff.gameObject);
        }
        Rainbow(landZ);

        roar = gameObject.AddComponent<AudioSource>();
        roar.clip = RiverSources.Roar();
        roar.loop = true; roar.spatialBlend = 0f; roar.volume = 0f; roar.pitch = .9f;
        roar.Play();
    }

    float rimZ, landZ;
    readonly List<Vector3> veilEnds = new();
    readonly List<GameObject> puffs = new();

    void Curtain(float x, float rim, float across, float height, float deep)
    {
        // The pack's curtain hangs straight; this copy is pushed out by whatever the rock below the rim does.
        Vector3[] v = kit.fall.vertices;
        float tall = (height - level) / kit.fall.bounds.max.y, landing = rim;
        for (float y = height - .8f; y > level; y -= .5f)
            for (int side = -1; side <= 1; side++)
                if (Face(x + side * 1.9f * across, y, out float z) && z < rim + 6f) landing = Mathf.Max(landing, z);
        for (int i = 0; i < v.Length; i++)
        {
            float y = level + v[i].y * tall, push = 0f;
            for (float up = Mathf.Max(y - .8f, .3f); up < height - .8f; up += .5f)
                if (Face(x + v[i].x * across, up, out float z) && z < rim + 6f) push = Mathf.Max(push, z - rim);
            v[i] = new Vector3(v[i].x * across, y, (v[i].z - kit.fallLip) * deep + push);
        }
        Mesh mesh = Own(Instantiate(kit.fall));
        mesh.name = "Tirai Air"; mesh.vertices = v; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        Part("Tirai Air", mesh, false, falling).transform.localPosition = new Vector3(x, 0f, rim + .3f);
        if (across > 1f) landZ = landing;
        else veilEnds.Add(new Vector3(x, level, landing + .3f));
    }

    static Mesh Disc(float radius)
    {
        const int n = 28;
        var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new(.5f, .5f) }; var t = new List<int>(); var c = new List<Color> { Color.white };
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            v.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius * .7f)); uv.Add(new Vector2(.5f + Mathf.Cos(a) * .5f, .5f + Mathf.Sin(a) * .5f)); c.Add(Color.white);
            if (i > 0) t.AddRange(new[] { 0, i + 1, i });
        }
        var mesh = new Mesh { name = "Busa" };
        mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    void Spray(float rim)
    {
        var go = new GameObject("Kabut");
        go.SetActive(false);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, level + .1f, rim + 1.8f);
        mist = go.AddComponent<ParticleSystem>();
        var main = mist.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(2.4f, 5.5f);
        main.startRotation = 0f; // round anyway, and turned puffs would hang below the water
        main.maxParticles = PhoneView.Active ? 16 : 34;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.prewarm = true; main.loop = true;
        var emission = mist.emission; emission.rateOverTime = PhoneView.Active ? 3.5f : 8f;
        var shape = mist.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(8f, .6f, 2.6f);
        var velocity = mist.velocityOverLifetime; velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-.5f, .5f); velocity.y = new ParticleSystem.MinMaxCurve(.05f, .45f); velocity.z = new ParticleSystem.MinMaxCurve(.1f, .9f);
        var grow = mist.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 1.5f));
        var fade = mist.colorOverLifetime; fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.75f, .25f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mistMaterial; r.pivot = new Vector3(0f, .43f, 0f); // stands on the water: the surface would cut a puff that reaches below it
        r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
        go.SetActive(true);
    }

    void Rainbow(float rim)
    {
        const int n = 36, bands = 6;
        Color[] hue = { new(1f, .35f, .3f), new(1f, .65f, .25f), new(1f, .95f, .4f), new(.4f, .9f, .5f), new(.35f, .65f, 1f), new(.65f, .45f, .95f) };
        var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
        for (int i = 0; i <= n; i++)
            for (int b = 0; b <= bands; b++)
            {
                float a = Mathf.Lerp(.12f, .88f, i / (float)n) * Mathf.PI, r = 8.4f - b * .2f;
                v.Add(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * .8f, 0f));
                Color colour = hue[Mathf.Min(b, bands - 1)];
                colour.a = b == 0 || b == bands ? 0f : Mathf.Sin(i / (float)n * Mathf.PI);
                c.Add(colour);
                if (i == 0 || b == 0) continue;
                int p = v.Count - 1, q = p - bands - 1;
                t.AddRange(new[] { p, q, p - 1, p - 1, q, q - 1 });
            }
        var mesh = Own(new Mesh { name = "Pelangi" });
        mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        bowMaterial = Own(new Material(Shader.Find("Sprites/Default")) { name = "Pelangi", renderQueue = 3012 });
        GameObject bow = Part("Pelangi", mesh, false, bowMaterial);
        bow.transform.localPosition = new Vector3(2.5f, level + .4f, rim + 5f);
        bow.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
    }

    // ---- Bridge ----

    static float DeckY(float k) => Deck + .12f - Sag * 4f * k * (1f - k);

    /// <summary>The middle of the walkway, 0 at its northern end and 1 at the southern (local).</summary>
    public static Vector3 OnBridge(float k) => new(Mathf.Lerp(BridgeNorth, BridgeSouth, k), DeckY(k), BridgeZ);

    void Bridge(System.Random random, WildRoadPlan plan)
    {
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        Material wood = Own(LowPolyMeshBuilder.MakeMaterial("Papan Jembatan", new Color(.62f, .43f, .26f), .08f)), dark = Own(LowPolyMeshBuilder.MakeMaterial("Tiang Jembatan", new Color(.5f, .34f, .22f), .08f)), rope = Own(LowPolyMeshBuilder.MakeMaterial("Tali Jembatan", new Color(.84f, .72f, .5f), .05f));
        float length = BridgeSouth - BridgeNorth;
        Vector3 At(float k, float side, float up) => new(Mathf.Lerp(BridgeNorth, BridgeSouth, k), DeckY(k) + up, BridgeZ + side);

        var planks = new LowPolyMeshBuilder(3);
        int count = Mathf.RoundToInt(length / .46f);
        for (int i = 0; i < count; i++)
        {
            float k = (i + .5f) / count;
            Vector3 along = At(k + .01f, 0f, 0f) - At(k - .01f, 0f, 0f);
            Quaternion turn = Quaternion.LookRotation(Vector3.forward, Vector3.Cross(Vector3.forward, along)) * Quaternion.Euler(R(-1.5f, 1.5f), R(-2.5f, 2.5f), 0f);
            planks.Box(At(k, R(-.05f, .05f), -.05f), new Vector3(.36f, .08f, HalfDeck * 2f + R(-.1f, .15f)), turn, random.Next(4) == 0 ? 1 : 0);
        }
        const int spans = 26;
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < spans; i++)
            {
                float a = i / (float)spans, b = (i + 1f) / spans, s = side * (HalfDeck + .02f);
                planks.Limb(At(a, s, 1.05f), At(b, s, 1.05f), .055f, 2);
                planks.Limb(At(a, s, .52f), At(b, s, .52f), .035f, 2);
                planks.Limb(At(a, s * .82f, -.12f), At(b, s * .82f, -.12f), .06f, 2);
                if (i > 0) planks.Limb(At(a, s, -.1f), At(a, s, 1.07f), .03f, 2);
            }
        Mesh mesh = Own(planks.Build("Jembatan Tali"));
        // Hangs from the line between its ends, so it can lean a little under a walker.
        sway = new GameObject("Jembatan Tali").transform;
        sway.SetParent(transform, false);
        sway.localPosition = new Vector3(0f, Deck + 1f, BridgeZ);
        Part("Papan dan Tali", mesh, sway, true, wood, dark, rope).transform.localPosition = -sway.localPosition;

        // The same creepers as on the roadside fences, along the ropes; thinner on the camera's side so the walker stays in sight.
        var creepers = plan.models.FindAll(m => m.prefab != null && m.prefab.name.StartsWith("Rambat Pagar"));
        if (creepers.Count > 0)
            for (int side = -1; side <= 1; side += 2)
                for (float x = 1.2f; x < length - 1f; x += side < 0 ? 1.75f : 2.2f)
                {
                    float k = (x + R(-.2f, .2f)) / length, s = side < 0 ? R(.8f, .95f) : R(.58f, .7f);
                    Vector3 along = At(k + .01f, 0f, 0f) - At(k - .01f, 0f, 0f);
                    GameObject go = Instantiate(creepers[random.Next(creepers.Count)].prefab, sway);
                    go.name = "Rambat Jembatan";
                    go.transform.localPosition = At(k, side * (HalfDeck + .14f), side < 0 ? -.08f : -.16f) - sway.localPosition;
                    go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up).normalized * -side, Vector3.Cross(Vector3.forward, along) * (along.x > 0f ? 1f : -1f));
                    go.transform.localScale = new Vector3(s, s, s * .62f);
                    foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
                }

        var posts = new LowPolyMeshBuilder(2);
        foreach (float x in new[] { BridgeNorth - .15f, BridgeSouth + .15f })
            for (int side = -1; side <= 1; side += 2)
            {
                var foot = new Vector3(x, Deck, BridgeZ + side * (HalfDeck + .02f));
                posts.Box(foot + Vector3.up * .35f, new Vector3(.26f, 2.3f, .26f), Quaternion.Euler(0f, 8f * side, 0f));
                posts.Box(foot + Vector3.up * 1.52f, new Vector3(.34f, .1f, .34f), Quaternion.Euler(0f, 8f * side, 0f));
                posts.Limb(foot + Vector3.up * 1.05f, foot + new Vector3(Mathf.Sign(x) * 2.1f, -.1f, side * .5f), .05f, 1);
            }
        Part("Tiang Jembatan", Own(posts.Build("Tiang Jembatan")), true, dark, rope);

        // Floor and side walls in one smooth strip, reaching over both ends.
        const int steps = 30;
        var v = new List<Vector3>(); var t = new List<int>();
        for (int i = -1; i <= steps + 1; i++)
        {
            float k = Mathf.Clamp01(i / (float)steps), beyond = i < 0 ? -1.1f : i > steps ? 1.1f : 0f, wall = beyond == 0f ? 1.15f : 0f;
            Vector3 m = At(k, 0f, 0f) + new Vector3(beyond, beyond == 0f ? 0f : -.28f, 0f);
            v.Add(m + new Vector3(0f, wall, -HalfDeck)); v.Add(m + Vector3.back * HalfDeck); v.Add(m + Vector3.forward * HalfDeck); v.Add(m + new Vector3(0f, wall, HalfDeck));
            Strip(v, t);
        }
        Walk("Lantai Jembatan", v, t);
    }

    static void Strip(List<Vector3> v, List<int> t)
    {
        int b = v.Count - 4, a = b - 4;
        if (a < 0) return;
        for (int k = 0; k < 3; k++) t.AddRange(new[] { a + k, a + k + 1, b + k, b + k, a + k + 1, b + k + 1 });
    }

    void Walk(string name, List<Vector3> v, List<int> t)
    {
        // Seen from above and below, whichever way the strip runs.
        int n = t.Count;
        for (int i = 0; i < n; i += 3) t.AddRange(new[] { t[i], t[i + 2], t[i + 1] });
        var mesh = Own(new Mesh { name = name });
        mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static float Ground(float x, float z) => FishingWaterSurface.GroundHeight(World(x, 0f, z)) - Origin.y;

    // ---- Greenery, lamps, bench ----

    readonly List<(RenderParams look, Mesh mesh, Matrix4x4[] places)> fields = new();

    // Flowers on the cliff tops in loose, natural drifts. Thousands of tufts, so they are drawn in groups instead of being
    // objects of their own.
    void FlowerFields(List<WildRoadPlan.Model> models, System.Func<float, float, bool> free)
    {
        const int Pink = 0, White = 1, Violet = 2, Yellow = 3, Blue = 4, Orange = 5, Tall = 6, Leaf = 7;
        var random = new System.Random(77);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        var kinds = new List<(Mesh mesh, Material material)>();
        foreach (string name in new[] { "Bunga Pink", "Daisy", "Bunga Ungu", "Bunga Kuning", "Bunga Biru", "Bunga Oranye", "Rumput Tinggi", "Rumput Daun" })
        {
            GameObject prefab = models.Find(m => m.prefab != null && m.prefab.name == name).prefab;
            MeshFilter filter = prefab != null ? prefab.GetComponentInChildren<MeshFilter>() : null;
            Material material = filter != null ? filter.GetComponent<MeshRenderer>().sharedMaterial : null;
            kinds.Add(material != null && material.enableInstancing ? (filter.sharedMesh, material) : (null, null));
        }
        if (!SystemInfo.supportsInstancing) return;
        // The colours that go together on each cliff; the first leads.
        int[][] palettes = { new[] { White, Pink, Yellow }, new[] { Violet, Blue, White }, new[] { Pink, White, Violet }, new[] { Yellow, White, Orange }, new[] { Blue, White, Violet }, new[] { Orange, Yellow, White } };
        float step = PhoneView.Active ? .76f : .54f;
        int total = 0;
        var sorted = new List<Matrix4x4>[kinds.Count];
        for (int k = 0; k < sorted.Length; k++) sorted[k] = new List<Matrix4x4>();
        void Plant(int kind, Vector3 at) => sorted[kind].Add(transform.localToWorldMatrix * Matrix4x4.TRS(at + Vector3.down * .04f, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(.8f, 1.25f)));
        void Finish()
        {
            for (int k = 0; k < sorted.Length; k++)
            {
                for (int from = 0; from < sorted[k].Count; from += 500)
                {
                    Matrix4x4[] places = sorted[k].GetRange(from, Mathf.Min(500, sorted[k].Count - from)).ToArray();
                    total += places.Length;
                    var bounds = new Bounds(places[0].GetColumn(3), Vector3.one * 2f);
                    foreach (Matrix4x4 m in places) bounds.Encapsulate(new Bounds(m.GetColumn(3), Vector3.one * 2f));
                    fields.Add((new RenderParams(kinds[k].material) { worldBounds = bounds, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, layer = gameObject.layer }, kinds[k].mesh, places));
                }
                sorted[k].Clear();
            }
        }
        for (int i = 0; i < Cliffs.Length; i++)
        {
            Cliff c = Cliffs[i];
            float reach = c.radius * .9f;
            int[] palette = palettes[i];
            for (float z = -reach; z <= reach; z += step)
                for (float x = -reach; x <= reach; x += step)
                {
                    float far = Mathf.Sqrt(x * x + z * z) / reach;
                    if (far > 1f) continue;
                    float px = c.x + x + R(-.3f, .3f) * step / .54f, pz = c.z + z + R(-.3f, .3f) * step / .54f, chance = R(0f, 1f);
                    float drift = Mathf.PerlinNoise(px * .13f + 31f + i * 7f, pz * .17f + 11f), other = Mathf.PerlinNoise(px * .1f + 90f, pz * .13f + 60f + i * 5f), fade = 1f - Mathf.SmoothStep(0f, 1f, (far - .6f) / .4f);
                    int kind = -1;
                    // Broad drifts that run into each other, with tall grass between.
                    float thick = Mathf.SmoothStep(0f, 1f, (drift - (c.radius < 10f ? .3f : .36f)) / .2f);
                    if (chance < thick * (.4f + .55f * fade)) kind = palette[Mathf.Clamp((int)((other + R(-.07f, .07f) - .25f) * 6f), 0, 2)];
                    else if (chance > .88f) kind = R(0f, 1f) < .6f ? Tall : Leaf;
                    if (kind < 0 || kinds[kind].mesh == null || !free(px, pz) || !OnTop(px, pz, out Vector3 top) || top.y < c.top - 4.5f || top.y > c.top + 1.2f) continue;
                    Plant(kind, top);
                }
            Finish();
        }
        // The slopes of the hill below the bridge, the same way.
        int[] slope = { White, Yellow, Pink };
        for (float z = 4f; z < 50f; z += step)
            for (float x = 14f; x < 60f; x += step)
            {
                float px = x + R(-.3f, .3f) * step / .54f, pz = z + R(-.3f, .3f) * step / .54f, chance = R(0f, 1f);
                float drift = Mathf.PerlinNoise(px * .12f + 140f, pz * .12f + 23f), other = Mathf.PerlinNoise(px * .09f + 17f, pz * .09f + 70f);
                float thick = Mathf.SmoothStep(0f, 1f, (drift - .42f) / .2f) * .85f;
                int kind = chance < thick ? slope[Mathf.Clamp((int)((other + R(-.07f, .07f) - .25f) * 6f), 0, 2)] : chance > .95f ? Tall : -1;
                if (kind < 0 || kinds[kind].mesh == null || Pool(px, pz) < 1.15f) continue;
                float hill = Hill(px, pz, out _, out _), away = Trodden(px, pz), ground = Ground(px, pz);
                if (away < 2.2f || hill < ground - 1f || OnTop(px, pz, out Vector3 rock) && rock.y > ground - .2f) continue;
                Plant(kind, new Vector3(px, ground, pz));
            }
        Finish();
        if (Application.isEditor) Debug.Log($"[HighFalls] padang bunga: {total} rumpun, {fields.Count} kelompok gambar");
    }

    void DrawFlowers()
    {
        float far = PhoneView.Active ? 95f : 160f;
        if (player == null || fields.Count == 0) return;
        Vector3 from = player.position; // the camera itself hangs far back when looking from above
        foreach (var (look, mesh, places) in fields)
            if (look.worldBounds.SqrDistance(from) < far * far) Graphics.RenderMeshInstanced(look, mesh, 0, places);
    }

    void LateUpdate() => DrawFlowers();

    readonly List<Material> dirtLooks = new();

    // The island gives its road a warmer tint after this is built; the strips on the rock follow it.
    void MatchDirt()
    {
        if (land == null || dirtLooks.Count == 0) return;
        foreach (TerrainLayer layer in land.terrainLayers)
        {
            if (layer == null || layer.name.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            foreach (Material m in dirtLooks) m.SetVector("_Tint", layer.diffuseRemapMax); // plain numbers, as the terrain uses them
            return;
        }
    }

    // A strip of the road's dirt draped over rock and ground.
    void DirtOver(Vector3[] keys)
    {
        TerrainLayer dirt = land != null ? System.Array.Find(land.terrainLayers, a => a != null && a.name.IndexOf("Dirt", System.StringComparison.OrdinalIgnoreCase) >= 0) : null;
        Shader shader = Shader.Find("Nature Paradise/World/Footpath");
        if (dirt == null || shader == null) return;
        Vector3[] way = Smooth(keys);
        const int across = 7;
        float outer = Mathf.Max(Mathf.Abs(keys[0].x), Mathf.Abs(keys[^1].x)); // melts into the painted path there
        var v = new List<Vector3>(); var colours = new List<Color>(); var t = new List<int>();
        for (int i = 0; i < way.Length; i++)
        {
            Vector3 ahead = way[Mathf.Min(i + 1, way.Length - 1)] - way[Mathf.Max(i - 1, 0)], side = new Vector3(ahead.z, 0f, -ahead.x).normalized;
            for (int j = 0; j < across; j++)
            {
                float s = j / (across - 1f) * 2f - 1f;
                Vector3 p = way[i] + side * (s * 1.9f);
                p.y = Mathf.Max(Ground(p.x, p.z), OnTop(p.x, p.z, out Vector3 rock) ? rock.y : -99f) + .03f;
                v.Add(p); colours.Add(new Color(1f, 1f, 1f, (1f - Mathf.Clamp01((Mathf.Abs(s) - .4f) / .6f)) * Mathf.Clamp01((outer - Mathf.Abs(p.x)) / 2.5f)));
                if (i == 0 || j == 0) continue;
                int a = v.Count - 1, b = a - 1, c = a - across, d = c - 1;
                // Not down over the edge of the cliff.
                if (Mathf.Max(v[a].y, v[b].y, v[c].y, v[d].y) - Mathf.Min(v[a].y, v[b].y, v[c].y, v[d].y) < 1.2f) t.AddRange(new[] { a, b, c, b, d, c });
            }
        }
        var mesh = Own(new Mesh { name = "Jalan Tanah Tebing" });
        mesh.SetVertices(v); mesh.SetColors(colours); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        if (mesh.normals[mesh.vertexCount / 2].y < 0f) { t.Reverse(); mesh.SetTriangles(t, 0); mesh.RecalculateNormals(); }
        var look = Own(new Material(shader) { name = "Jalan Tanah Tebing" });
        look.mainTexture = dirt.diffuseTexture;
        dirtLooks.Add(look);
        MatchDirt();
        look.SetFloat("_Tile", dirt.tileSize.x);
        Part("Jalan Tanah Tebing", mesh, false, look).GetComponent<MeshRenderer>().receiveShadows = true;
    }

    void Dress(WildRoadPlan plan, System.Random random)
    {
        float R(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        WildRoadPlan.Model Find(string start) => plan.models.Find(m => m.prefab != null && m.prefab.name.StartsWith(start));
        GameObject Put(WildRoadPlan.Model model, Vector3 local, float yaw, float scale, Transform parent)
        {
            if (model.prefab == null) return null;
            GameObject go = Instantiate(model.prefab, parent);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                if (model.small || model.flower) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go;
        }
        void Block(Vector3 local, float yaw, Vector3 size, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var box = go.AddComponent<BoxCollider>(); box.size = size; box.center = Vector3.up * size.y * .5f;
        }
        bool Free(float x, float z) =>
            !(Mathf.Abs(x) < 4.6f && z < rimZ + 2f && z > rimZ - 20f) &&       // the stream
            !(x < -12f && z > -2.5f && z < 3f) && !(Mathf.Abs(z - BridgeZ) < 2.2f); // the paths

        // Lamps at the bridge and by the bench: they join the island's night lights.
        WildRoadPlan.Model lamp = Find("Lampu"), bench = Find("TFP_Wooden_Bench"), sign = Find("TFP_Signpost");
        foreach (var (x, z) in new[] { (BridgeNorth - 1.4f, BridgeZ - 2.1f), (BridgeSouth + 1.6f, BridgeZ - 2.1f) })
            if (OnTop(x, z, out Vector3 at)) { Put(lamp, at, 90f, 1f, transform); Block(at, 0f, new Vector3(.3f, 2f, .3f), "Tiang Lampu"); }
        foreach (var (model, x, z, yaw, box) in new[] { (lamp, 12.6f, 24.4f, 0f, new Vector3(.3f, 2f, .3f)), (bench, 9.6f, 25.4f, 180f, new Vector3(1.8f, .8f, .7f)), (sign, 20.4f, 30.2f, 0f, new Vector3(.3f, 2f, .3f)) })
        {
            var at = new Vector3(x, Ground(x, z), z);
            Put(model, at, yaw, 1f, transform);
            Block(at, yaw, box, "Penghalang");
        }

        var bushes = plan.models.FindAll(m => m.prefab != null && m.prefab.name.StartsWith("Semak"));
        var flowers = plan.models.FindAll(m => m.prefab != null && (m.prefab.name.StartsWith("Bunga") || m.prefab.name == "Daisy"));
        var leaves = plan.models.FindAll(m => m.prefab != null && (m.prefab.name.StartsWith("Rumput") || m.prefab.name.StartsWith("Tanaman")));
        var trees = plan.models.FindAll(m => m.prefab != null && m.tree);
        if (bushes.Count == 0 || flowers.Count == 0 || leaves.Count == 0) return;
        // Bushes thick along the rims, flowers and grass over the tops.
        float share = PhoneView.Active ? .5f : 1f;
        foreach (Cliff c in Cliffs)
        {
            int around = Mathf.RoundToInt(c.radius * 2.4f * share), inside = 0; // FlowerFields does the tops
            for (int i = 0; i < around + inside; i++)
            {
                bool edge = i < around;
                float angle = R(0f, Mathf.PI * 2f), r = c.radius * (edge ? R(.8f, .93f) : Mathf.Sqrt(R(0f, .62f)));
                float x = c.x + Mathf.Cos(angle) * r, z = c.z + Mathf.Sin(angle) * r;
                if (!Free(x, z) || !OnTop(x, z, out Vector3 at) || at.y < c.top - 1.6f || at.y > c.top + .8f) continue;
                var kind = edge ? (random.Next(3) == 0 ? leaves : bushes) : (random.Next(5) < 3 ? leaves : flowers);
                Put(kind[random.Next(kind.Count)], at + Vector3.down * .05f, R(0f, 360f), edge ? R(.75f, 1.15f) : R(.85f, 1.2f), dressing);
            }
        }
        FlowerFields(plan.models, Free);
        // Ferns and flowers on the banks of the pool.
        for (int i = 0; i < Mathf.RoundToInt(46 * share); i++)
        {
            float x = R(-17f, 18f), z = R(1f, 24f);
            Vector3 p = World(x, 0f, z);
            if (Pool(x, z) < 1.12f || Mathf.Abs(x) < 5f || FishingWaterSurface.TrySample(p, out _, out _) || Buried(p, .4f)) continue;
            var kind = random.Next(3) == 0 ? flowers : random.Next(3) == 0 ? bushes : leaves;
            Put(kind[random.Next(kind.Count)], new Vector3(x, Ground(x, z) - .04f, z), R(0f, 360f), R(.7f, 1.05f), dressing);
        }
        // Shrubs and ferns along the feet of the cliffs, where rock would meet the grass in a bare line.
        foreach (Cliff c in Cliffs)
            for (float a = -.35f; a < Mathf.PI + .35f; a += R(1.1f, 2.1f) / c.radius / Mathf.Max(.5f, share))
            {
                float x = 0f, z = 0f, ground = 0f;
                bool open = false;
                // Outward until the rock is behind.
                for (float d = c.radius * .8f; d < c.radius + 4f && !open; d += .4f)
                {
                    x = c.x + Mathf.Cos(a) * d; z = c.z + Mathf.Sin(a) * d; ground = Ground(x, z);
                    open = !(OnTop(x, z, out Vector3 rock) && rock.y > ground + .3f);
                }
                if (!open || Pool(x, z) < 1.12f || Gateway(World(x, 0f, z)) || OnRoad(World(x, 0f, z))) continue;
                var kind = random.Next(5) < 3 ? bushes : random.Next(3) > 0 ? leaves : flowers;
                Put(kind[random.Next(kind.Count)], new Vector3(x, ground - .06f, z), R(0f, 360f), R(.7f, 1.25f), dressing);
            }
        // The same dirt over the two cliff tops, between the hill, the bridge and the road in the north.
        DirtOver(new[] { new Vector3(34f, 0f, 12.4f), new Vector3(29f, 0f, 12f), new Vector3(24f, 0f, 12.2f), new Vector3(BridgeSouth - .2f, 0f, BridgeZ) });
        DirtOver(new[] { new Vector3(BridgeNorth + .2f, 0f, BridgeZ), new Vector3(-21.5f, 0f, 12.1f), new Vector3(-26f, 0f, 11.2f), new Vector3(-31f, 0f, 9.6f) });
        // Shrubs, stones and lamps along the footpath over the hill.
        Vector3 Beside(int i, float side)
        {
            Vector3 p = Footpath[i], ahead = Footpath[Mathf.Min(i + 1, Footpath.Length - 1)] - Footpath[Mathf.Max(i - 1, 0)];
            Vector3 q = p + new Vector3(ahead.z, 0f, -ahead.x).normalized * side;
            q.y = Ground(q.x, q.z);
            return q;
        }
        for (int i = 14; i < Footpath.Length - 4; i += Mathf.RoundToInt(R(2f, 4f) / Mathf.Max(.6f, share)))
        {
            Vector3 q = Beside(i, (random.Next(2) == 0 ? -1f : 1f) * (random.Next(3) == 0 ? R(2.8f, 3.5f) : R(4f, 9f)));
            if (Pool(q.x, q.z) < 1.15f || OnTop(q.x, q.z, out Vector3 rock) && rock.y > q.y || OnRoad(World(q.x, 0f, q.z))) continue;
            if (random.Next(6) == 0) Boulder(random, q + Vector3.down * .15f, R(.5f, 1.1f), false);
            else { var kind = random.Next(3) < 2 ? bushes : leaves; Put(kind[random.Next(kind.Count)], q + Vector3.down * .06f, R(0f, 360f), R(.75f, 1.2f), dressing); }
        }
        foreach (int i in new[] { 22, 50, 80 })
        {
            Vector3 q = Beside(i, -2.6f);
            Put(lamp, q, 90f, 1f, transform); Block(q, 0f, new Vector3(.3f, 2f, .3f), "Tiang Lampu");
        }
        if (trees.Count > 0)
            foreach (var (x, z) in new[] { (35.5f, 23f), (50f, 25f), (47f, 13f) })
            {
                var at = new Vector3(x, Ground(x, z), z);
                TreeVeil.Add(Put(trees[random.Next(trees.Count)], at + Vector3.down * .1f, R(0f, 360f), R(.9f, 1.1f), transform).transform);
                Block(at, 0f, new Vector3(.5f, 2f, .5f), "Batang");
            }
        // A few trees to frame the picture.
        if (trees.Count > 0)
            foreach (var (x, z, s) in new[] { (-10f, -13f, 1f), (-25f, -13f, 1.1f), (9.5f, -14f, .95f), (18f, -11f, 1.05f), (25f, -5f, .9f), (30.5f, 1f, .85f) })
                if (OnTop(x, z, out Vector3 at))
                {
                    GameObject tree = Put(trees[random.Next(trees.Count)], at + Vector3.down * .1f, R(0f, 360f), s, transform);
                    TreeVeil.Add(tree.transform);
                    Block(at, 0f, new Vector3(.5f, 2f, .5f), "Batang");
                }
    }

    // ---- Life ----

    void Update()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        Vector3 at = Local(player.position);
        float away = new Vector2(at.x, at.z - 4f).magnitude;
        bool near = !inside && away < 75f;
        if (dressing.gameObject.activeSelf != near) dressing.gameObject.SetActive(near);
        if (mist.gameObject.activeSelf != near) { mist.gameObject.SetActive(near); foreach (GameObject puff in puffs) puff.SetActive(near); }

        // Loud at the pool, gone some sixty metres off; measured from the player, not from the camera high above.
        float loud = inside ? 0f : Mathf.Clamp01(1f - away / 75f);
        roar.volume = Mathf.MoveTowards(roar.volume, loud * loud * .55f * GameAudio.AmbientVolume, Time.deltaTime * .5f);

        // Step back for the view: from the bank in front of the pool and from the bridge.
        float bank = Mathf.Clamp01(1.4f - new Vector2(at.x - 5f, (at.z - 22f) * .9f).magnitude / 15f) * Mathf.Clamp01(1f - Mathf.Abs(at.y) / 7f);
        float bridge = Mathf.Clamp01((24f - Mathf.Abs(at.x)) / 6f) * Mathf.Clamp01(1f - (Mathf.Abs(at.z - BridgeZ) - 2f) / 3f) * Mathf.Clamp01((at.y - 8f) / 2f);
        // Standing by the bench for a moment shows the whole fall.
        bool rests = near && new Vector2(at.x - 9f, at.z - 23.5f).magnitude < 5.5f && (player.position - stood).sqrMagnitude < .01f;
        if (!rests) { stood = player.position; since = Time.time; }
        still = Mathf.MoveTowards(still, rests && Time.time > since + .8f ? 1f : 0f, Time.deltaTime);
        TopDownCameraFollow.Vista = inside ? Vector2.zero : Vector2.Max(Vector2.Max(new Vector2(6f, 7f) * bank, new Vector2(14f, 18f) * still), new Vector2(7.5f, 6f) * bridge);
        if (!near) return;

        float hour = DaylightNow();
        Shade();
        if (Time.frameCount % 90 == 0) MatchDirt();
        bowMaterial.color = new Color(1f, 1f, 1f, .3f * hour);
        // The bridge leans towards the walker and rocks a little.
        float walker = bridge > .5f ? 1f : .25f;
        lean = Mathf.Lerp(lean, bridge > .5f ? (at.z - BridgeZ) * -.8f : 0f, Time.deltaTime * 2f);
        sway.localRotation = Quaternion.Euler(lean + Mathf.Sin(Time.time * 1.3f) * .5f * walker, 0f, 0f);
        if (Time.time < nextRipple) return;
        nextRipple = Time.time + .22f;
        // Rings from the big fall, now and then from the two veils and from drops further out.
        Vector2 spot = Random.insideUnitCircle * 3f;
        float pick = Random.value;
        Vector3 ring = pick < .6f ? new Vector3(spot.x, 0f, landZ + 2f + Mathf.Abs(spot.y)) : pick < .85f ? Veil() + new Vector3(spot.x * .15f, 0f, .8f + spot.y * .15f) : new Vector3(spot.x * 2.6f, 0f, PoolAt + 1f + spot.y * 1.6f);
        WaterRipples.Emit(World(ring.x, level + .02f, ring.z), pick < .6f ? 1.2f : .7f);
    }

    float shaded = -1f;

    // The pack's stone, its grass and the falling water hardly darken by themselves when night comes.
    void Shade()
    {
        TimeManager time = TimeManager.Instance;
        float hour = time != null ? time.hour + time.minute / 60f : 12f;
        float day = Mathf.Clamp01((hour - 5f) / 2f) * Mathf.Clamp01((19.5f - hour) / 2f);
        if (Mathf.Abs(day - shaded) < .01f) return;
        shaded = day;
        Color night = new(.4f, .46f, .62f, 1f);
        void Tint(Material m, string name, Color c) { if (m.HasColor(name)) m.SetColor(name, Color.Lerp(c * night, c, day)); }
        Tint(cliff, "_Rock_Tint", new Color(1.04f, 1.08f, .99f, 1f)); Tint(cliff, "_Grass_Tint", new Color(1.08f, .9f, .7f) * Mathf.Lerp(1.6f, 1f, day)); Tint(cliff, "_Moss_Color", new Color(.66f, .82f, .33f, 1f) * Mathf.Lerp(1.35f, 1f, day)); Tint(cliff, "_Moss_Color_2", new Color(.5f, .68f, .22f, 1f) * Mathf.Lerp(1.35f, 1f, day));
        Tint(stone, "_Rock_Tint", new Color(.94f, .95f, .83f, 1f)); Tint(stone, "_Grass_Tint", new Color(.96f, .94f, .68f));
        Color water = Color.Lerp(new Color(.55f, .62f, .75f), Color.white, day);
        foreach (var (name, c) in new[] { ("_Top_Color", new Color(.34f, .72f, .86f, 0f)), ("_Bottom_Color", new Color(.52f, .88f, .92f, 0f)), ("_Foam_Color", new Color(.69f, .925f, .886f, 0f)) })
            if (falling.HasColor(name)) falling.SetColor(name, c * water);
    }

    Vector3 Veil() => veilEnds.Count > 0 ? veilEnds[Random.Range(0, veilEnds.Count)] : new Vector3(0f, level, landZ);

    static float DaylightNow()
    {
        TimeManager time = TimeManager.Instance;
        if (time == null) return 1f;
        float hour = time.hour + time.minute / 60f;
        return Mathf.Clamp01((hour - 7f) / 1.5f) * Mathf.Clamp01((17f - hour) / 1.5f);
    }
}
