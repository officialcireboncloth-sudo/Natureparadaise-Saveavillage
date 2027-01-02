using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The farm goes wild where nobody looks after it. Every plot counts the days since it was last hoed, watered or planted; a plot that
/// lies idle long enough may be taken, at random, by grass, weeds, a stone, fallen wood or a young tree. Now and then the wind brings
/// plastic litter. A plot with a crop on it is never taken. Hoeing clears grass and weeds, the rest needs its own tool.
/// </summary>
public sealed class FieldOvergrowth : MonoBehaviour
{
    public enum Growth { Grass, Weed, Rock, Wood, Tree, Litter }

    [Serializable] public sealed class Rule
    {
        public Growth kind;
        [Tooltip("Hari petak dibiarkan sebelum benda ini boleh muncul.")] [Min(0)] public int idleDays = 7;
        [Tooltip("Rata-rata jumlah yang muncul per hari di setiap 1000 petak yang boleh ditumbuhi.")] [Min(0f)] public float perDay = 2f;
        [Tooltip("Jumlah saat permainan pertama kali dimulai.")] [Min(0)] public int atStart;
        [Tooltip("Jumlah paling banyak di seluruh ladang.")] [Min(0)] public int most = 60;
        [Tooltip("Model yang dipakai. Batu memakai model batu pulau jika kosong.")] public GameObject[] models;
        public ItemSO[] items;
    }

    public List<Rule> rules = new()
    {
        new Rule { kind = Growth.Grass, idleDays = 4, perDay = 7f, atStart = 120, most = 260 },
        new Rule { kind = Growth.Weed, idleDays = 7, perDay = 3f, atStart = 46, most = 110 },
        new Rule { kind = Growth.Rock, idleDays = 7, perDay = 1.6f, atStart = 40, most = 80 },
        new Rule { kind = Growth.Wood, idleDays = 7, perDay = 1.2f, atStart = 26, most = 50 },
        new Rule { kind = Growth.Tree, idleDays = 30, perDay = .5f, atStart = 15, most = 34 },
        new Rule { kind = Growth.Litter, idleDays = 0, perDay = .35f, atStart = 4, most = 12 },
    };
    public ItemSO grass;
    public TreeDefinition wildTree;
    [Tooltip("Tempat yang bersih saat permainan dimulai (x, z tengah; lebar, panjang).")] public List<Rect> clearAtStart = new();
    [Tooltip("0 = acak setiap main.")] public int seed;
    [Tooltip("Bahan batu liar; kosong = bahan batu asli.")] public Material rockLook;

    sealed class Thing { public Growth kind; public GameObject go; public WorldGatherable loose; public WorldTree tree; }
    sealed class Plot { public FieldArea field; public int[] idle; public Thing[] on; }
    readonly Dictionary<FieldArea, Plot> plots = new();
    readonly int[] many = new int[6];
    System.Random dice;
    WildRockPlan stones;
    int made;
    static FieldOvergrowth active;

    public int Count(Growth kind) => many[(int)kind];

    /// <summary>Something lies on this plot that has to be cleared away with its own tool (or picked up) before the ground can be used.</summary>
    public static bool Blocks(FieldArea field, int x, int z)
    {
        if (active == null || !active.plots.TryGetValue(field, out var plot) || x < 0 || z < 0 || x >= field.Columns || z >= field.Rows) return false;
        var thing = plot.on[z * field.Columns + x];
        return active.Standing(thing) && thing.kind is not (Growth.Grass or Growth.Weed);
    }

    void OnEnable() { active = this; TimeManager.OnDay += Tomorrow; FieldArea.TileTouched += Cared; WorldGatherable.Touched += Taken; }
    void OnDisable() { if (active == this) active = null; TimeManager.OnDay -= Tomorrow; FieldArea.TileTouched -= Cared; WorldGatherable.Touched -= Taken; }

    void Start()
    {
        dice = seed == 0 ? new System.Random() : new System.Random(seed);
        stones = Resources.Load<WildRockPlan>(WildRockPlan.ResourcePath);
        foreach (var field in GetComponentsInParent<Transform>(true)[^1].GetComponentsInChildren<FieldArea>())
        {
            var plot = new Plot { field = field, idle = new int[field.Columns * field.Rows], on = new Thing[field.Columns * field.Rows] };
            // Not all at once on the fourth day.
            for (int i = 0; i < plot.idle.Length; i++) plot.idle[i] = dice.Next(0, 3);
            plots[field] = plot;
        }
        if (plots.Count == 0 || CoopSession.IsGuest) return;
        foreach (var rule in Ordered()) for (int i = 0, left = rule.atStart; left > 0 && i < rule.atStart * 12; i++) if (Somewhere(out var plot, out int x, out int z) && !ClearAtStart(plot.field.GridToWorld(x, z)) && Grow(rule, plot, x, z)) left -= 1 + Spread(rule, plot, x, z, left - 1, true);
    }

    // What needs most room chooses first.
    IEnumerable<Rule> Ordered()
    {
        foreach (var kind in new[] { Growth.Tree, Growth.Rock, Growth.Wood, Growth.Litter, Growth.Weed, Growth.Grass })
            foreach (var rule in rules) if (rule.kind == kind) yield return rule;
    }

    bool ClearAtStart(Vector3 at) { foreach (var r in clearAtStart) if (r.Contains(new Vector2(at.x, at.z))) return true; return false; }

    bool Somewhere(out Plot plot, out int x, out int z)
    {
        int n = dice.Next(plots.Count); plot = null; foreach (var p in plots.Values) if (n-- == 0) { plot = p; break; }
        x = dice.Next(plot.field.Columns); z = dice.Next(plot.field.Rows); return plot.field != null;
    }

    /// <summary>The player has worked this plot: the count begins anew, and grass under the hoe is gone.</summary>
    void Cared(FieldArea field, int x, int z)
    {
        if (!plots.TryGetValue(field, out var plot)) return;
        int i = z * field.Columns + x; plot.idle[i] = 0;
        if (Standing(plot.on[i]) && plot.on[i].kind is Growth.Grass or Growth.Weed && field.TryGetSnapshot(x, z, out var tile) && tile.State == TileState.Hoed) Clear(plot, i, 0f);
    }

    void Taken(WorldGatherable loose)
    {
        if (loose == null || loose.IsAvailable) return;
        foreach (var plot in plots.Values) for (int i = 0; i < plot.on.Length; i++)
            if (plot.on[i] != null && plot.on[i].loose == loose) { plot.idle[i] = 0; Clear(plot, i, 2f); return; }
    }

    bool Standing(Thing t) => t != null && t.go != null && (t.loose == null || t.loose.IsAvailable) && (t.tree == null || t.tree.IsAvailable);

    void Clear(Plot plot, int i, float later)
    {
        var t = plot.on[i]; plot.on[i] = null; if (t == null) return;
        many[(int)t.kind]--; if (t.go != null) Destroy(t.go, later);
    }

    /// <summary>One day passes over the farm.</summary>
    public void Tomorrow()
    {
        if (plots.Count == 0 || CoopSession.IsGuest) return;
        int total = 0;
        foreach (var plot in plots.Values)
        {
            var field = plot.field; if (field == null) continue;
            for (int i = 0; i < plot.idle.Length; i++)
            {
                total++;
                if (plot.on[i] != null && !Standing(plot.on[i])) { Clear(plot, i, 0f); plot.idle[i] = 0; }
                bool used = field.TryGetSnapshot(i % field.Columns, i / field.Columns, out var tile) && tile.State is TileState.Planted or TileState.Building;
                plot.idle[i] = used ? 0 : plot.idle[i] + 1;
            }
        }
        foreach (var rule in Ordered())
        {
            // So many throws, each at a random plot: ground that is looked after is simply missed.
            float throws = rule.perDay * total / 1000f; int n = (int)throws + (dice.NextDouble() < throws - (int)throws ? 1 : 0);
            for (int k = 0; k < n; k++) if (Somewhere(out var plot, out int x, out int z) && Ripe(rule, plot, x, z) && Grow(rule, plot, x, z)) Spread(rule, plot, x, z, 2, false);
        }
    }

    bool Ripe(Rule rule, Plot plot, int x, int z) => plot.idle[z * plot.field.Columns + x] >= rule.idleDays;

    /// <summary>Grass and weeds come in patches.</summary>
    int Spread(Rule rule, Plot plot, int x, int z, int most, bool start)
    {
        if (rule.kind is not (Growth.Grass or Growth.Weed)) return 0;
        int more = 0, tries = start ? 9 : 3;
        for (int k = 0; k < tries && more < most; k++)
        {
            int a = x + dice.Next(-2, 3), b = z + dice.Next(-2, 3);
            if (a < 0 || b < 0 || a >= plot.field.Columns || b >= plot.field.Rows || !start && !Ripe(rule, plot, a, b)) continue;
            if (start && ClearAtStart(plot.field.GridToWorld(a, b))) continue;
            if (Grow(rule, plot, a, b)) more++;
        }
        return more;
    }

    bool Grow(Rule rule, Plot plot, int x, int z)
    {
        var field = plot.field; int i = z * field.Columns + x;
        if (many[(int)rule.kind] >= rule.most || plot.on[i] != null) return false;
        if (!field.TryGetSnapshot(x, z, out var tile) || tile.State is not (TileState.Empty or TileState.Hoed)) return false;
        if (FarmPlacement.Occupied(field, x, z)) return false;
        Vector3 at = field.GridToWorld(x, z);
        var player = Me();
        if (player != null && (player.position - at).sqrMagnitude < 4f) return false;
        // Trees need room round them; stones and wood leave at least one plot to walk.
        int room = rule.kind == Growth.Tree ? 4 : rule.kind is Growth.Rock or Growth.Wood ? 1 : 0;
        for (int b = -room; b <= room; b++) for (int a = -room; a <= room; a++)
        {
            int p = x + a, q = z + b; if (p < 0 || q < 0 || p >= field.Columns || q >= field.Rows) continue;
            var near = plot.on[q * field.Columns + p]; if (near == null) continue;
            if (near.kind == Growth.Tree && Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) < 4 || rule.kind != Growth.Tree && near.kind is Growth.Rock or Growth.Wood) return false;
        }
        var thing = Make(rule, at); if (thing == null) return false;
        if (tile.State == TileState.Hoed) field.LetGoWild(x, z);
        plot.on[i] = thing; many[(int)rule.kind]++; return true;
    }

    PlayerController me;
    Transform Me() { if (me == null) me = FindFirstObjectByType<PlayerController>(); return me != null ? me.transform : null; }

    float Dice(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());

    Thing Make(Rule rule, Vector3 at)
    {
        string id = $"ladang-liar:{rule.kind}:{made++}"; var thing = new Thing { kind = rule.kind };
        Vector3 shift = rule.kind == Growth.Tree ? Vector3.zero : new Vector3(Dice(-.14f, .14f), 0f, Dice(-.14f, .14f)); Quaternion turn = Quaternion.Euler(0f, Dice(0f, 360f), 0f);
        if (rule.kind == Growth.Tree)
        {
            if (rule.models == null || rule.models.Length == 0) return null;
            var tree = Instantiate(rule.models[dice.Next(rule.models.Length)], at + Vector3.down * .05f, turn, transform); tree.name = "Pohon Liar"; tree.SetActive(true);
            tree.transform.localScale *= Dice(.46f, .62f);
            thing.go = tree; thing.tree = tree.GetComponentInChildren<WorldTree>(); if (thing.tree == null) { Destroy(tree); return null; }
            // A young tree, just big enough for the axe; it goes on growing when it is left alone.
            thing.tree.InitializeSelfSown(id, wildTree); return thing;
        }
        var go = new GameObject(rule.kind switch { Growth.Grass => "Rumput Liar", Growth.Weed => "Gulma Liar", Growth.Rock => "Batu Liar", Growth.Wood => "Kayu Tumbang", _ => "Sampah Plastik" });
        go.SetActive(false); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(at + shift, turn); thing.go = go; var box = go.AddComponent<BoxCollider>();
        Transform look; Vector3 size;
        if (rule.kind == Growth.Rock)
        {
            if (stones == null || stones.models.Count == 0) { Destroy(go); return null; }
            var model = stones.models[dice.Next(stones.models.Count)]; if (model.mesh == null) { Destroy(go); return null; }
            bool big = dice.Next(7) == 0; float wide = big ? Dice(1.15f, 1.3f) : Dice(.66f, 1f);
            look = new GameObject("Rupa", typeof(MeshFilter), typeof(MeshRenderer)).transform; look.SetParent(go.transform, false); look.localScale = Vector3.one * wide;
            look.localPosition = -Vector3.Scale(new Vector3(model.box.center.x, model.box.min.y, model.box.center.z), look.localScale) + Vector3.down * .05f;
            look.GetComponent<MeshFilter>().sharedMesh = model.mesh; look.GetComponent<MeshRenderer>().sharedMaterial = rockLook != null ? rockLook : model.material;
            size = model.box.size * wide; box.size = new Vector3(size.x * .82f, size.y, size.z * .82f); box.center = Vector3.up * size.y * .5f;
            thing.loose = WorldGatherable.CreateRock(go, id, big ? GatherableRockSize.Medium : GatherableRockSize.Small, look, size.y + .35f); thing.loose.OnceOnly();
            go.SetActive(true); return thing;
        }
        if (rule.models == null || rule.models.Length == 0) { Destroy(go); return null; }
        int which = dice.Next(rule.models.Length); var shape = Instantiate(rule.models[which], go.transform); look = shape.transform; look.localPosition = Vector3.zero; look.localRotation = Quaternion.identity;
        foreach (var c in shape.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var b in shape.GetComponentsInChildren<Rigidbody>(true)) Destroy(b);
        if (rule.kind is Growth.Grass or Growth.Weed)
        {
            look.localScale *= rule.kind == Growth.Grass ? Dice(.95f, 1.35f) : which == 2 ? Dice(.34f, .5f) : Dice(1.3f, 1.8f); box.isTrigger = true; box.center = Vector3.up * .35f; box.size = new Vector3(.9f, .8f, .9f);
            go.SetActive(true); thing.loose = go.AddComponent<WorldGatherable>(); thing.loose.ConfigureRuntimeGrass(id, grass, true); thing.loose.OnceOnly(); return thing;
        }
        // Wood and litter are brought to a fitting size, whatever their models measure.
        go.SetActive(true); Bounds all = default; bool any = false; foreach (var r in shape.GetComponentsInChildren<Renderer>()) { if (any) all.Encapsulate(r.bounds); else { all = r.bounds; any = true; } } go.SetActive(false);
        float longest = Mathf.Max(.01f, Mathf.Max(all.size.x, Mathf.Max(all.size.y, all.size.z))), fit = (rule.kind == Growth.Wood ? Dice(.95f, 1.3f) : Dice(.42f, .52f)) / longest;
        look.localScale *= fit; Vector3 middle = go.transform.InverseTransformPoint(new Vector3(all.center.x, all.min.y, all.center.z)) * fit; look.localPosition = -middle + Vector3.down * (rule.kind == Growth.Wood ? .03f : .01f);
        float high = Mathf.Max(.2f, all.size.y * fit);
        ItemSO gives = rule.items != null && rule.items.Length > 0 ? rule.items[Mathf.Min(which, rule.items.Length - 1)] : null;
        if (rule.kind == Growth.Wood) { box.size = new Vector3(.72f, high, .72f); box.center = Vector3.up * high * .5f; }
        else { box.isTrigger = true; box.size = new Vector3(.7f, .6f, .7f); box.center = Vector3.up * .3f; }
        thing.loose = WorldGatherable.CreateDebris(go, id, gives, rule.kind == Growth.Wood ? 2 : 1, rule.kind == Growth.Wood, look, high + .4f); go.SetActive(true); return thing;
    }
}
