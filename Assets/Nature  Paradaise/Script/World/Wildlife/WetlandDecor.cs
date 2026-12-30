using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Dresses the lake, the rivers and the swamp with the models in <see cref="WetlandCatalog"/>: mangroves, dead trees,
/// hollow stumps, pitcher plants and duckweed in the swamp (rawa); mossy rocks, irises and lotus on the lake (danau);
/// stacked stones, horsetail and drifting twigs along the rivers (sungai). Like <see cref="WaterLife"/> it works near
/// the player only, pooled, with no scene edits: a fixed hash per 5 m cell picks the same models in the same places
/// every time the player comes back.
/// </summary>
public sealed class WetlandDecor : MonoBehaviour
{
    const float Cell = 5f;
    // Phones get a smaller ring (the top-down camera shows ~35 m anyway), fewer pieces and shadows on trees only.
    static readonly bool Mobile = Application.isMobilePlatform;
    static readonly float ShowRadius = Mobile ? 40f : 52f, HideRadius = Mobile ? 48f : 62f, ShadowHeight = Mobile ? 2.5f : 1.2f;
    static readonly int CellsPerFrame = Mobile ? 12 : 24, MaxPieces = Mobile ? 260 : 420, BobEvery = Mobile ? 3 : 1;

    enum Zone { None, Swamp, Lake, River }

    sealed class Placed
    {
        public GameObject prefab;
        public Transform root;
        public Vector3 position;
        public float yaw, seed;
        public bool floating, soft;
        public Vector2 lean, leanSpeed; // swing after the player brushed past
    }

    static WetlandDecor instance;
    readonly Dictionary<long, List<Placed>> patches = new();
    readonly Queue<(int x, int z)> toVisit = new();
    readonly HashSet<long> queued = new();
    readonly List<long> farKeys = new();
    readonly Dictionary<GameObject, Stack<GameObject>> pools = new();
    readonly Collider[] overlap = new Collider[8];
    readonly List<Bounds> swamps = new();
    WetlandCatalog catalog;
    Transform player;
    Vector3 lastScanCentre = new(float.MaxValue, 0f, 0f);
    float nextScan;
    int placedCount;
    bool zonesFound;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Wetland Decor");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WetlandDecor>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { ClearAll(); zonesFound = false; player = null; }

    /// <summary>True when this point lies in the swamp (the still water painted with the Rawa material, plus its banks).</summary>
    public static bool InSwamp(Vector3 point)
    {
        if (instance == null) return false;
        instance.FindZones();
        foreach (Bounds b in instance.swamps)
            if (point.x >= b.min.x && point.x <= b.max.x && point.z >= b.min.z && point.z <= b.max.z) return true;
        return false;
    }

    void FindZones()
    {
        if (zonesFound) return;
        zonesFound = true;
        swamps.Clear();
        swamps.AddRange(FindSwamps());
    }

    /// <summary>Boxes around the swamp water of the open scenes; also used by the road planner in the editor.</summary>
    public static List<Bounds> FindSwamps()
    {
        var found = new List<Bounds>();
        foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            // The swamp may be one submesh of a bigger water mesh (Sungai_Pulau_C: river + M_Rawa), so test each material.
            Material[] materials = r.sharedMaterials;
            var filter = r.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            for (int i = 0; i < materials.Length; i++)
            {
                Material m = materials[i];
                if (m == null || m.name.IndexOf("Rawa", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!FishingWaterSurface.TryGetWaterType(m, out _)) continue;
                Bounds b = mesh != null && i < mesh.subMeshCount ? ToWorld(mesh.GetSubMesh(i).bounds, r.transform) : r.bounds;
                b.Expand(new Vector3(16f, 0f, 16f));
                found.Add(b);
            }
        }
        return found;
    }

    /// <summary>World-space boxes around the swamp water (with its banks), for tests and spawners.</summary>
    public static List<Bounds> SwampAreas()
    {
        if (instance == null) return new List<Bounds>();
        instance.FindZones();
        return new List<Bounds>(instance.swamps);
    }

    static Bounds ToWorld(Bounds local, Transform t)
    {
        Vector3 c = local.center, e = local.extents;
        var b = new Bounds(t.TransformPoint(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
            b.Encapsulate(t.TransformPoint(c + Vector3.Scale(e, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
        return b;
    }

    void ClearAll()
    {
        foreach (var pair in patches) Release(pair.Value);
        patches.Clear();
        toVisit.Clear();
        queued.Clear();
        lastScanCentre = new Vector3(float.MaxValue, 0f, 0f);
    }

    void Update()
    {
        if (catalog == null && (catalog = WetlandCatalog.Load()) == null) return;
        if (player == null)
        {
            var controller = FindFirstObjectByType<PlayerController>();
            player = controller != null ? controller.transform : null;
            if (player == null) return;
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (inside) { if (patches.Count > 0) ClearAll(); return; }
        FindZones();

        Vector3 centre = player.position;
        if (Time.time >= nextScan && Flat(centre - lastScanCentre) > 4f)
        {
            nextScan = Time.time + .5f;
            lastScanCentre = centre;
            QueueCells(centre);
            DropFarPatches(centre);
        }
        for (int i = 0; i < CellsPerFrame && toVisit.Count > 0; i++)
        {
            var (x, z) = toVisit.Dequeue();
            long key = Key(x, z);
            queued.Remove(key);
            if (patches.ContainsKey(key)) continue;
            if (Flat(new Vector3((x + .5f) * Cell, 0f, (z + .5f) * Cell) - player.position) > ShowRadius + Cell) continue;
            patches[key] = Populate(x, z);
        }

        Sway(centre, Mathf.Min(Time.deltaTime, .04f));

        // Floating plants ride the ripples a little (on phones every third frame: the motion is tiny).
        if (Time.frameCount % BobEvery != 0) return;
        float now = Time.time;
        foreach (var pair in patches)
            foreach (Placed p in pair.Value)
                if (p.floating)
                    p.root.SetPositionAndRotation(p.position + Vector3.up * (Mathf.Sin(now * .8f + p.seed) * .008f),
                        Quaternion.Euler(0f, p.yaw + Mathf.Sin(now * .25f + p.seed) * 5f, 0f));
    }

    /// <summary>Swamp plants lean away from the legs and swing back (their material has no vertex bending).</summary>
    void Sway(Vector3 legs, float dt)
    {
        const float Reach = 1.15f;
        foreach (var pair in patches)
            foreach (Placed p in pair.Value)
            {
                if (!p.soft) continue;
                Vector2 away = new(p.position.x - legs.x, p.position.z - legs.z);
                float d = away.magnitude;
                bool near = d < Reach && Mathf.Abs(p.position.y - legs.y) < 1.2f;
                if (!near && p.lean == Vector2.zero) continue;
                Vector2 want = near ? (away / Mathf.Max(d, .1f) + new Vector2(PlantTouch.Along.x, PlantTouch.Along.z)) * (24f * (1f - d / Reach)) : Vector2.zero;
                p.leanSpeed += ((want - p.lean) * 95f - p.leanSpeed * 5.5f) * dt;
                p.lean += p.leanSpeed * dt;
                if (!near && p.lean.sqrMagnitude < .02f && p.leanSpeed.sqrMagnitude < .5f) p.lean = p.leanSpeed = Vector2.zero;
                p.root.rotation = Quaternion.Euler(p.lean.y, 0f, -p.lean.x) * Quaternion.Euler(0f, p.yaw, 0f);
            }
    }

    void QueueCells(Vector3 centre)
    {
        int cx = Mathf.FloorToInt(centre.x / Cell), cz = Mathf.FloorToInt(centre.z / Cell);
        int reach = Mathf.CeilToInt(ShowRadius / Cell);
        var order = new List<(int, int, float)>();
        for (int x = cx - reach; x <= cx + reach; x++)
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                long key = Key(x, z);
                if (patches.ContainsKey(key) || queued.Contains(key)) continue;
                float d = Flat(new Vector3((x + .5f) * Cell, 0f, (z + .5f) * Cell) - centre);
                if (d <= ShowRadius) order.Add((x, z, d));
            }
        order.Sort((a, b) => a.Item3.CompareTo(b.Item3));
        foreach (var (x, z, _) in order) { toVisit.Enqueue((x, z)); queued.Add(Key(x, z)); }
    }

    void DropFarPatches(Vector3 centre)
    {
        farKeys.Clear();
        foreach (var pair in patches)
        {
            int x = (int)(pair.Key >> 32), z = (int)(uint)pair.Key;
            if (Flat(new Vector3((x + .5f) * Cell, 0f, (z + .5f) * Cell) - centre) > HideRadius) farKeys.Add(pair.Key);
        }
        foreach (long key in farKeys) { Release(patches[key]); patches.Remove(key); }
    }

    List<Placed> Populate(int cx, int cz)
    {
        var placed = new List<Placed>();
        uint h = Hash(cx, cz);
        // Two tries per cell: the second one only in the swamp, which is dressed more densely.
        for (int attempt = 0; attempt < 2; attempt++, h = h * 2654435761u + 0x9E3779B9u)
        {
            Vector3 p = new((cx + Unit(h, 0)) * Cell, 0f, (cz + Unit(h, 8)) * Cell);
            bool swamp = InSwamp(p);
            if (attempt == 1 && !swamp) break;
            TryPlace(p, h, swamp, placed);
        }
        return placed;
    }

    void TryPlace(Vector3 p, uint h, bool swamp, List<Placed> placed)
    {
        if (placedCount >= MaxPieces) return;
        float ground = FishingWaterSurface.GroundHeight(p);
        if (float.IsNegativeInfinity(ground)) return;
        float roll = Unit(h, 16);

        if (FishingWaterSurface.TrySample(p, out float surface, out FishingWaterType type))
        {
            if (type == FishingWaterType.Ocean || type == FishingWaterType.Pond) return;
            Zone zone = swamp ? Zone.Swamp : type == FishingWaterType.River ? Zone.River : Zone.Lake;
            float depth = surface - ground;
            bool calm = !FishingWaterSurface.TrySampleCurrent(p, out Vector3 current, out _) || current.magnitude < .8f;
            float chance = zone == Zone.Swamp ? .75f : zone == Zone.Lake ? .3f : .14f;
            if (roll > chance) return;
            List<WetlandPiece> list = zone == Zone.Swamp ? (Unit(h, 20) < .22f ? catalog.swampTrees : catalog.swampWater)
                : zone == Zone.Lake ? catalog.lakeWater : catalog.riverWater;
            WetlandPiece piece = Pick(list, h, wp => wp.floating ? depth > .15f && calm : depth > .05f && depth <= wp.maxDepth);
            if (piece == null) return;
            Place(piece, new Vector3(p.x, piece.floating ? surface + .01f : ground - .04f, p.z), h, placed);
            return;
        }

        // Land: is there fresh water a few metres away?
        bool nearWater = false;
        float waterY = 0f;
        FishingWaterType waterType = FishingWaterType.Lake;
        float start = Unit(h, 4) * 90f;
        for (int i = 0; i < 4 && !nearWater; i++)
        {
            Vector3 q = p + Quaternion.Euler(0f, start + i * 90f, 0f) * Vector3.forward * 3.5f;
            if (FishingWaterSurface.TrySample(q, out float s, out FishingWaterType t) && t != FishingWaterType.Ocean && t != FishingWaterType.Pond)
            { nearWater = true; waterY = s; waterType = t; }
        }
        bool bank = nearWater && ground - waterY < 1.4f;
        List<WetlandPiece> landList = null;
        if (swamp)
        {
            if (bank || roll < .5f) landList = Unit(h, 20) < (bank ? .3f : .2f) ? catalog.swampTrees : catalog.swampLand;
            if (roll > (bank ? .7f : .4f)) landList = null;
        }
        else if (bank)
        {
            bool lake = waterType != FishingWaterType.River;
            if (roll < (lake ? .55f : .42f)) landList = lake ? catalog.lakeBank : catalog.riverBank;
        }
        if (landList == null) return;
        WetlandPiece landPiece = Pick(landList, h, wp => !wp.floating);
        if (landPiece == null || Steep(p)) return;
        Place(landPiece, new Vector3(p.x, ground - .05f, p.z), h, placed);
    }

    static bool Steep(Vector3 p)
    {
        float a = FishingWaterSurface.GroundHeight(p + new Vector3(.8f, 0f, 0f)), b = FishingWaterSurface.GroundHeight(p - new Vector3(.8f, 0f, 0f));
        float c = FishingWaterSurface.GroundHeight(p + new Vector3(0f, 0f, .8f)), d = FishingWaterSurface.GroundHeight(p - new Vector3(0f, 0f, .8f));
        if (float.IsNegativeInfinity(a + b + c + d)) return true;
        return Mathf.Max(Mathf.Abs(a - b), Mathf.Abs(c - d)) > 1.1f;
    }

    static WetlandPiece Pick(List<WetlandPiece> list, uint h, System.Predicate<WetlandPiece> fits)
    {
        if (list == null || list.Count == 0) return null;
        float total = 0f;
        foreach (var wp in list) if (wp?.prefab != null && fits(wp)) total += wp.weight;
        if (total <= 0f) return null;
        float pick = Unit(h, 24) * total;
        foreach (var wp in list)
        {
            if (wp?.prefab == null || !fits(wp)) continue;
            pick -= wp.weight;
            if (pick <= 0f) return wp;
        }
        return null;
    }

    void Place(WetlandPiece piece, Vector3 at, uint h, List<Placed> placed)
    {
        // Keep clear of bridges, docks, buildings and fishing platforms (anything solid that is not the terrain).
        int hits = Physics.OverlapSphereNonAlloc(at + Vector3.up * .8f, .9f, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
            if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) &&
                (player == null || !overlap[i].transform.IsChildOf(player))) return;

        GameObject go = Take(piece);
        float yaw = Unit(h, 6) * 360f;
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * Mathf.Lerp(piece.minScale, piece.maxScale, Unit(h, 14));
        placed.Add(new Placed { prefab = piece.prefab, root = go.transform, position = at, yaw = yaw, seed = Unit(h, 10) * 10f, floating = piece.floating, soft = !piece.solid && !piece.floating });
        placedCount++;
    }

    GameObject Take(WetlandPiece piece)
    {
        if (!pools.TryGetValue(piece.prefab, out Stack<GameObject> pool)) pools[piece.prefab] = pool = new Stack<GameObject>();
        GameObject go;
        if (pool.Count > 0) go = pool.Pop();
        else
        {
            go = Instantiate(piece.prefab, transform);
            go.name = piece.prefab.name;
            TreeVeil.Add(go.transform);
            Bounds local = default;
            bool any = false;
            foreach (var filter in go.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                Bounds b = filter.sharedMesh.bounds;
                if (!any) { local = b; any = true; } else local.Encapsulate(b);
                var renderer = filter.GetComponent<MeshRenderer>();
                if (renderer == null) continue;
                renderer.shadowCastingMode = b.size.y > ShadowHeight ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            if (piece.solid && any)
            {
                if (local.size.y > 2.5f)
                {
                    // Trees: only the trunk blocks, so the player can still walk under the canopy.
                    var trunk = go.AddComponent<CapsuleCollider>();
                    trunk.radius = .35f;
                    trunk.height = Mathf.Min(local.size.y, 3f);
                    trunk.center = new Vector3(local.center.x, trunk.height * .5f, local.center.z);
                }
                else
                {
                    var box = go.AddComponent<BoxCollider>();
                    box.center = local.center;
                    box.size = new Vector3(local.size.x * .75f, local.size.y, local.size.z * .75f);
                }
            }
        }
        go.SetActive(true);
        return go;
    }

    void Release(List<Placed> list)
    {
        foreach (Placed p in list)
        {
            if (p.root == null) continue;
            p.root.gameObject.SetActive(false);
            if (!pools.TryGetValue(p.prefab, out Stack<GameObject> pool)) pools[p.prefab] = pool = new Stack<GameObject>();
            pool.Push(p.root.gameObject);
            placedCount = Mathf.Max(0, placedCount - 1);
        }
        list.Clear();
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    static long Key(int x, int z) => ((long)x << 32) | (uint)z;
    static float Unit(uint hash, int shift) => ((hash >> shift) & 0xFF) / 255f;

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 73856093u ^ (uint)z * 19349663u ^ 0x2C1B3C6Du;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return h;
        }
    }
}
