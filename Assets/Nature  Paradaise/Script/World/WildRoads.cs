using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Puts the <see cref="WildRoadPlan"/> of the wild island (Pulau C) into the world while playing: the bridges always,
/// lamps, benches, flowers and stones only around the player, from pools. No scene or terrain edits.
/// The objects live in the island's own scene, so <see cref="OutdoorNightLighting"/> lights the lamps at night within
/// its lamp budget.
/// </summary>
public sealed partial class WildRoads : MonoBehaviour
{
    const float Cell = 12f;
    static bool Mobile => PhoneView.Active;
    static float ShowRadius => Mobile ? 34f : 42f;
    static float HideRadius => ShowRadius + 9f;
    static int PiecesPerFrame => Mobile ? 6 : 16;

    const float PhoneLod = 1.7f; // how much sooner a phone takes the simpler model

    static WildRoads instance;

    WildRoadPlan plan;
    Terrain island;
    Transform root, player;
    float nextSearch, nextScan;
    readonly Dictionary<Vector2Int, List<int>> cells = new();
    readonly Dictionary<Vector2Int, List<(int model, GameObject go)>> shown = new();
    readonly Queue<Vector2Int> wanted = new();
    readonly List<Vector2Int> far = new();
    readonly Dictionary<int, Stack<GameObject>> pools = new();
    readonly List<Vector3> flowers = new(), tips = new();
    Vector2Int filling;
    int filled = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Wild Roads");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WildRoads>();
    }

    /// <summary>True on the wild island (Pulau C).</summary>
    public static bool OnIsland(Vector3 p)
    {
        if (instance == null || instance.island == null) return false;
        Vector3 o = instance.island.GetPosition(), s = instance.island.terrainData.size;
        return p.x > o.x && p.z > o.z && p.x < o.x + s.x && p.z < o.z + s.z;
    }

    /// <summary>A blossom (or a tip of grass) within reach that a butterfly can sit on, if there is one.</summary>
    public static bool TryPerch(Vector3 near, float reach, System.Random random, bool grass, out Vector3 perch)
    {
        perch = near;
        if (instance == null) return false;
        List<Vector3> list = grass && instance.tips.Count > 0 ? instance.tips : instance.flowers;
        for (int i = 0; i < 30 && list.Count > 0; i++)
        {
            Vector3 f = list[random.Next(list.Count)];
            if ((f - near).sqrMagnitude < reach * reach) { perch = f; return true; }
        }
        return false;
    }

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; Begin(); }
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Begin();

    /// <summary>Bridges stand as soon as the island is loaded: a save may have been made on one of them.</summary>
    void Begin()
    {
        if (root != null) return;
        island = null;
        foreach (Terrain t in Terrain.activeTerrains) if (t.name == "Terrain_C") island = t;
        if (island == null) return;
        if (plan == null)
        {
            plan = Resources.Load<WildRoadPlan>(WildRoadPlan.ResourcePath);
            if (plan == null) { enabled = false; return; }
            for (int i = 0; i < plan.pieces.Count; i++)
            {
                WildRoadPlan.Model model = plan.models[plan.pieces[i].model];
                if (model.prefab == null || HighFalls.Buried(plan.pieces[i].position, 3.5f) || HighFalls.InPool(plan.pieces[i].position.x, plan.pieces[i].position.z) || model.tree && HighFalls.KeepsClear(plan.pieces[i].position) || (model.fence || model.box || model.post) && HighFalls.Gateway(plan.pieces[i].position) || (Mobile && model.small && i % 2 == 1)) continue;
                Vector2Int cell = CellOf(plan.pieces[i].position);
                if (!cells.TryGetValue(cell, out List<int> list)) cells[cell] = list = new List<int>();
                list.Add(i);
            }
        }
        shown.Clear(); wanted.Clear(); pools.Clear(); flowers.Clear(); tips.Clear();
        filled = -1; player = null;
        root = new GameObject("Hiasan Jalan Pulau C (saat main)").transform;
        SceneManager.MoveGameObjectToScene(root.gameObject, island.gameObject.scene);
        ShapeGround();
        ClearStones();
        HighFalls.Build(root, plan, island);
        WildRockPlan.Build(root);
        if (plan.bridgePrefab == null) return;
        foreach (WildRoadPlan.Bridge bridge in plan.bridges)
        {
            GameObject go = Instantiate(plan.bridgePrefab, bridge.position, bridge.rotation, root);
            go.name = "Jembatan Jalan Pulau C";
            go.transform.localScale = bridge.scale;
            BridgeWalkways.Rimba(go.transform);
        }
    }

    void Update()
    {
        if (root == null) return;
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
        }
        if (Time.time >= nextScan) { nextScan = Time.time + .4f; Scan(player.position); }
        Fill();
        ShowStones(player.position);
    }

    void Scan(Vector3 centre)
    {
        far.Clear();
        foreach (var pair in shown) if (Distance(pair.Key, centre) > HideRadius) far.Add(pair.Key);
        foreach (Vector2Int cell in far)
        {
            if (filled >= 0 && cell == filling) filled = -1;
            foreach (var (model, go) in shown[cell]) Give(model, go);
            shown.Remove(cell);
        }
        if (far.Count > 0)
        {
            flowers.RemoveAll(f => Distance(CellOf(f), centre) > HideRadius);
            tips.RemoveAll(f => Distance(CellOf(f), centre) > HideRadius);
        }

        wanted.Clear();
        Vector2Int middle = CellOf(centre);
        int reach = Mathf.CeilToInt(ShowRadius / Cell);
        // From the middle outwards, so the nearest pieces come first.
        for (int ring = 0; ring <= reach; ring++)
        for (int x = -ring; x <= ring; x++)
        for (int z = -ring; z <= ring; z++)
        {
            if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != ring) continue;
            var cell = new Vector2Int(middle.x + x, middle.y + z);
            if (cells.ContainsKey(cell) && !shown.ContainsKey(cell) && Distance(cell, centre) <= ShowRadius) wanted.Enqueue(cell);
        }
    }

    void Fill()
    {
        for (int budget = PiecesPerFrame; budget > 0; budget--)
        {
            if (filled < 0)
            {
                if (wanted.Count == 0) return;
                filling = wanted.Dequeue();
                if (shown.ContainsKey(filling)) continue;
                shown[filling] = new List<(int, GameObject)>();
                filled = 0;
            }
            List<int> list = cells[filling];
            if (filled >= list.Count) { filled = -1; continue; }
            WildRoadPlan.Piece piece = plan.pieces[list[filled++]];
            GameObject go = Take(piece.model);
            go.transform.SetPositionAndRotation(piece.position, piece.rotation);
            go.transform.localScale = Vector3.one * piece.scale;
            go.SetActive(true);
            shown[filling].Add((piece.model, go));
            WildRoadPlan.Model kind = plan.models[piece.model];
            if (kind.perches != null)
                foreach (Vector3 p in kind.perches) (kind.flower ? flowers : tips).Add(piece.position + piece.rotation * (p * piece.scale));
        }
    }

    // Trees share one material that does not bend when the player brushes past.
    readonly Dictionary<(Material, bool), Material> stiff = new();

    Material Stiff(Material from, bool blossom)
    {
        if (from == null || !from.HasFloat("_TouchSway")) return from;
        if (!stiff.TryGetValue((from, blossom), out Material made) || made == null)
        {
            made = new Material(from) { name = from.name + " Pohon", hideFlags = HideFlags.HideAndDontSave };
            made.SetFloat("_TouchSway", 0f);
            if (blossom) made.SetFloat("_Blossom", 1f);
            stiff[(from, blossom)] = made;
        }
        return made;
    }

    GameObject Take(int index)
    {
        if (pools.TryGetValue(index, out Stack<GameObject> pool) && pool.Count > 0) return pool.Pop();
        WildRoadPlan.Model model = plan.models[index];
        GameObject go = Instantiate(model.prefab, root);
        go.name = model.prefab.name;
        // The packs bring their own colliders; only posts and benches should stop the player.
        if (!model.fence) foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        var bounds = new Bounds();
        bool any = false;
        foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (model.small || Mobile && !model.tree && !model.fence && !model.post && !model.box) r.shadowCastingMode = ShadowCastingMode.Off;
            if (model.tree) r.sharedMaterial = Stiff(r.sharedMaterial, model.blossom);
            if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
        }
        if (Mobile)
            foreach (LODGroup group in go.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] levels = group.GetLODs();
                for (int i = 0; i < levels.Length - 1; i++) levels[i].screenRelativeTransitionHeight = Mathf.Min(.99f - i * .01f, levels[i].screenRelativeTransitionHeight * PhoneLod);
                group.SetLODs(levels);
            }
        if (model.tree) TreeVeil.Add(go.transform);
        if (model.post)
        {
            var post = go.AddComponent<CapsuleCollider>();
            post.radius = .16f; post.height = 2f; post.center = Vector3.up;
        }
        else if (model.box && any)
        {
            // Freshly made: unrotated at the prefab's own size, so world bounds are local ones.
            var box = go.AddComponent<BoxCollider>();
            Vector3 scale = go.transform.lossyScale;
            box.center = go.transform.InverseTransformPoint(bounds.center);
            box.size = new Vector3(bounds.size.x / scale.x, bounds.size.y / scale.y, bounds.size.z / scale.z);
        }
        return go;
    }

    void Give(int model, GameObject go)
    {
        if (go == null) return;
        go.SetActive(false);
        if (!pools.TryGetValue(model, out Stack<GameObject> pool)) pools[model] = pool = new Stack<GameObject>();
        pool.Push(go);
    }

    static Vector2Int CellOf(Vector3 p) => new(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

    static float Distance(Vector2Int cell, Vector3 p) =>
        new Vector2((cell.x + .5f) * Cell - p.x, (cell.y + .5f) * Cell - p.z).magnitude;
}
