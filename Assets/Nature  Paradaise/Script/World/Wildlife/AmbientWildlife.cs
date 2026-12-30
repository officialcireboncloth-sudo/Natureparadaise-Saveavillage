using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The peaceful wild animals, made near the player only (no scene edits), each where it lives:
/// - Deer (rusa) and tapirs graze in the forest of the wild island (Pulau C), away from the water, and run off when
///   the player comes close; deer often in twos or threes.
/// - Monitor lizards (biawak) and reticulated pythons (sanca) lie on the banks of the swamp and of the wild island's
///   fresh water. The lizard scuttles into the water when disturbed; the python coils still, rears with a red "!"
///   when the player steps right next to it, and strikes once (a little HP, or the horse's love when riding).
/// - Turtles (kura-kura) crawl along fresh-water banks on every island and slide into the water when disturbed.
/// - Herons (bangau) wade in shallow lake and swamp water and fly off when the player walks up.
/// - Otters (berang-berang) swim in rivers and lakes and dive when the player comes near.
/// Deer, lizards and pythons can be hunted (<see cref="Quarry"/>); tapirs, otters, herons and turtles are protected and
/// only take fright. Walking slowly or standing still lets the player come closer; running and arrows scare them.
/// Models come from Resources/Wildlife/Wetland Catalog; deer, tapirs and lizards are rigged by <see cref="ProceduralRig"/>.
/// </summary>
public sealed partial class AmbientWildlife : MonoBehaviour
{
    const float Cell = 20f, ShowRadius = 60f, HideRadius = 76f, NearestSpawn = 24f;
    const float PythonDamage = 8f;
    const int PythonHorseLove = 15;

    public enum Species { Deer, Tapir, MonitorLizard, Python, Heron, Otter, Turtle }
    const int SpeciesCount = 7;
    static readonly int[] Caps = { 6, 3, 3, 3, 5, 3, 4 };
    static readonly string[] Names = { "Rusa", "Tapir", "Biawak", "Ular Sanca", "Bangau", "Berang-berang", "Kura-kura" };
    static readonly float[] ScaleMin = { .85f, .9f, .6f, .8f, .65f, .85f, .9f };
    static readonly float[] ScaleMax = { 1f, 1.05f, .75f, 1f, .75f, 1f, 1.1f };

    enum State { Idle, Walk, Flee, Alert, Strike, Hide, Return, Fly }

    sealed class Animal
    {
        public Species species;
        public Transform root, body;
        public ProceduralRig rig;
        /// <summary>Null for protected animals.</summary>
        public Quarry quarry;
        public TextMeshPro mark;
        public Vector3 home, position, target, water;
        public float length, heading, scale, height, stateSince, nextThink, seed, cooldownUntil, gait, sink, pitch, lunge, rear;
        public State state;
        public bool hitDone, hasWater;
        public long cell;
        public int id;
        // Shown for the owner's game (AmbientWildlife.Share.cs).
        public Vector3 told;
        public float toldHeading, toldPitch, pace;
    }

    /// <summary>Test helper: while true the animals ignore the player (no fleeing, no strikes).</summary>
    public static bool DebugCalm;

    static AmbientWildlife instance;
    readonly List<Animal> animals = new();
    readonly HashSet<long> occupied = new();
    // Cells already looked at while the player stays around: each is tested once, not every scan.
    readonly HashSet<long> examined = new();
    readonly Stack<Animal>[] pools = new Stack<Animal>[SpeciesCount];
    readonly int[] counts = new int[SpeciesCount];
    readonly Collider[] overlap = new Collider[6];
    WetlandCatalog catalog;
    // self: the player of this game. player: the person nearest to the animal being moved, which can be a guest.
    Transform self, player;
    int world;
    Camera view;
    float nextScan, steps = 1f;
    Vector3 lastSeen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Ambient Wildlife");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AmbientWildlife>();
    }

    void Awake()
    {
        for (int i = 0; i < SpeciesCount; i++) pools[i] = new Stack<Animal>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { ClearAll(); self = player = null; }

    void ClearAll()
    {
        foreach (Animal a in animals) Give(a);
        animals.Clear();
        occupied.Clear();
        examined.Clear();
        shown.Clear();
    }

    void Update()
    {
        if (catalog == null && (catalog = WetlandCatalog.Load()) == null) return;
        if (self == null)
        {
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            self = player = controller.transform;
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (view == null) view = Camera.main;
        if (world != WildShare.World) { Quarry.Marking = world == 0 && WildShare.World == 1; ClearAll(); Quarry.Marking = true; world = WildShare.World; }
        if (WildShare.Following) { ShowOwners(Time.time, Time.deltaTime); return; }
        var people = WildShare.Gather(self, inside);
        if (people.Count == 0) { if (animals.Count > 0) ClearAll(); return; }

        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 1.2f;
            Despawn();
            foreach (Transform one in people) Spawn(one.position);
        }
        float now = Time.time, dt = Time.deltaTime;
        if (dt > 0f)
        {
            Vector3 moved = self.position - lastSeen;
            lastSeen = self.position;
            moved.y = 0f;
            float speed = Mathf.Min(8f, moved.magnitude / dt);
            steps = Mathf.Lerp(steps, speed < .3f ? .65f : speed < 1.6f ? .82f : speed < 2.8f ? 1.05f : 1.3f, 1f - Mathf.Exp(-3f * dt));
        }
        for (int i = animals.Count - 1; i >= 0; i--)
        {
            Animal a = animals[i];
            player = WildShare.Nearest(a.position, player);
            if (a.quarry != null && a.quarry.Dead ? Lying(a) : a.quarry != null && a.quarry.Gone ? false : a.quarry != null && a.quarry.Weak ? Faint(a, now) : UpdateAnimal(a, now, dt)) { UpdateMark(a, now); continue; }
            // Gone for good (a heron that flew off): its cell stays examined, so it does not come straight back.
            occupied.Remove(a.cell);
            Give(a);
            animals.RemoveAt(i);
        }
    }

    bool Lying(Animal a)
    {
        a.state = State.Hide;
        return a.quarry.Carcass(player);
    }

    // No strength left: down where it is until the player decides or it gets up and runs.
    bool Faint(Animal a, float now)
    {
        a.state = State.Idle;
        a.stateSince = now;
        a.home = a.target = a.position;
        a.sink = a.pitch = a.lunge = 0f;
        if (a.rig != null) a.rig.Kneel = 1f;
        a.rig?.Pose(a.gait, 0f, a.species == Species.Deer ? 20f + Mathf.Sin(now * 3.2f) * 4f : 0f, 0f, 0f, 0f, now * .9f + a.seed);
        Place(a);
        return true;
    }

    bool UpdateAnimal(Animal a, float now, float dt)
    {
        a.quarry?.Rose();
        if (a.rig != null) a.rig.Kneel = 0f;
        switch (a.species)
        {
            case Species.Deer:
            case Species.Tapir: UpdateGrazer(a, now, dt); return true;
            case Species.MonitorLizard:
            case Species.Turtle: UpdateCrawler(a, now, dt); return true;
            case Species.Python: UpdatePython(a, now, dt); return true;
            case Species.Heron: return UpdateHeron(a, now, dt);
            default: UpdateOtter(a, now, dt); return true;
        }
    }

    // ---- Spawning ----

    GameObject Prefab(Species species) => species switch
    {
        Species.Deer => catalog.deer,
        Species.Tapir => catalog.tapir,
        Species.MonitorLizard => catalog.monitorLizard,
        Species.Python => catalog.python,
        Species.Heron => catalog.heron,
        Species.Otter => catalog.otter,
        _ => catalog.turtle,
    };

    static bool OnLand(Species s) => s == Species.Deer || s == Species.Tapir || s == Species.Python
                                     || s == Species.MonitorLizard || s == Species.Turtle;

    void Spawn(Vector3 centre)
    {
        int cx = Mathf.FloorToInt(centre.x / Cell), cz = Mathf.FloorToInt(centre.z / Cell);
        int reach = Mathf.CeilToInt(ShowRadius / Cell);
        System.Array.Clear(counts, 0, SpeciesCount);
        foreach (Animal a in animals) if (Flat(a.position - centre) <= HideRadius) counts[(int)a.species]++;
        for (int x = cx - reach; x <= cx + reach; x++)
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                long key = ((long)x << 32) | (uint)z;
                if (occupied.Contains(key) || examined.Contains(key) || Quarry.HuntedToday(1, key)) continue;
                Vector3 cellCentre = new((x + .5f) * Cell, 0f, (z + .5f) * Cell);
                float d = Flat(cellCentre - centre);
                // Never pop in right next to the player.
                if (d > ShowRadius || WildShare.NearestDistance(cellCentre) < NearestSpawn) continue;
                examined.Add(key);
                uint h = Hash(x, z);
                Vector3 p = new((x + .2f + Unit(h, 0) * .6f) * Cell, 0f, (z + .2f + Unit(h, 8) * .6f) * Cell);
                float ground = FishingWaterSurface.GroundHeight(p);
                if (float.IsNegativeInfinity(ground) || NearFishingSpot(p)) continue;
                if (!Choose(p, ground, h, out Species species, out Vector3 at, out Vector3 water, out bool hasWater)) continue;
                if (counts[(int)species] >= Caps[(int)species] || Prefab(species) == null) continue;
                if (OnLand(species) && Blocked(at)) continue;
                occupied.Add(key);
                Add(species, at, h, key, water, hasWater);
                // Deer come in small groups.
                if (species != Species.Deer) continue;
                for (int k = 0; k < 2 && counts[(int)species] < Caps[(int)species]; k++)
                {
                    if (Unit(h, 18 + k * 3) > .55f) continue;
                    Vector3 q = at + Quaternion.Euler(0f, Unit(h, 4 + k * 5) * 360f, 0f) * Vector3.forward * (2.5f + k * 1.5f);
                    float g = FishingWaterSurface.GroundHeight(q);
                    if (float.IsNegativeInfinity(g) || Mathf.Abs(g - at.y) > 1.2f || FishingWaterSurface.TrySample(q, out _, out _)) continue;
                    q.y = g;
                    if (!Blocked(q)) Add(species, q, h * 2654435761u + (uint)k, key, default, false);
                }
            }
    }

    // What lives at this spot, if anything.
    bool Choose(Vector3 p, float ground, uint h, out Species species, out Vector3 at, out Vector3 water, out bool hasWater)
    {
        species = Species.Deer;
        at = water = default;
        hasWater = false;
        float roll = Unit(h, 16);
        bool wild = OnWildIsland(p);
        if (FishingWaterSurface.TrySample(p, out float surface, out FishingWaterType type))
        {
            if (type == FishingWaterType.Ocean) return false;
            float depth = surface - ground;
            bool still = type != FishingWaterType.River || WetlandDecor.InSwamp(p);
            if (depth > .06f && depth < .45f && still && roll < .45f)
            {
                species = Species.Heron;
                at = new Vector3(p.x, ground, p.z);
                return true;
            }
            if (depth > .7f && roll < .22f && !FastWater(p))
            {
                species = Species.Otter;
                at = new Vector3(p.x, ground, p.z);
                return true;
            }
            return false;
        }
        if (BankOfFreshWater(p, out Vector3 bank, out water))
        {
            bool swamp = WetlandDecor.InSwamp(bank);
            hasWater = true;
            at = bank;
            if ((swamp || wild) && roll < .14f) species = Species.Python;
            else if ((swamp || wild) && roll < .32f) species = Species.MonitorLizard;
            else if (roll < .5f) species = Species.Turtle;
            else return false;
            return true;
        }
        if (!wild || NearWater(p, 6f)) return false;
        at = new Vector3(p.x, ground, p.z);
        if (roll < .2f) species = Species.Deer;
        else if (roll < .29f) species = Species.Tapir;
        else return false;
        return true;
    }

    void Add(Species species, Vector3 at, uint h, long key, Vector3 water, bool hasWater)
    {
        Animal a = Make(species, at, h, key);
        a.water = water;
        a.hasWater = hasWater;
        // Bank dwellers lie facing away from the water, so they can turn and slip in.
        if (hasWater && species != Species.Python)
        {
            Vector3 face = at - water;
            a.heading = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg + (Unit(h, 4) - .5f) * 70f;
        }
        animals.Add(a);
        counts[(int)species]++;
        Place(a);
    }

    void Despawn()
    {
        examined.RemoveWhere(k => WildShare.NearestDistance(new Vector3(((int)(k >> 32) + .5f) * Cell, 0f, ((int)k + .5f) * Cell)) > HideRadius);
        for (int i = animals.Count - 1; i >= 0; i--)
        {
            Animal a = animals[i];
            if (WildShare.NearestDistance(a.position) <= HideRadius) continue;
            occupied.Remove(a.cell);
            Give(a);
            animals.RemoveAt(i);
        }
    }

    // The forest island; the village and farm islands have no deer or tapirs.
    static bool OnWildIsland(Vector3 p)
    {
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 o = t.GetPosition(), s = t.terrainData.size;
            if (p.x < o.x || p.x > o.x + s.x || p.z < o.z || p.z > o.z + s.z) continue;
            return t.name.EndsWith("_C") || t.name.Contains("Pulau_C");
        }
        return false;
    }

    /// <summary>A dry, fairly flat spot near p right next to fresh (not sea) water, and the water point beside it.</summary>
    static bool BankOfFreshWater(Vector3 p, out Vector3 bank, out Vector3 water)
    {
        bank = water = default;
        for (int ring = 0; ring <= 4; ring++)
            for (int i = 0; i < (ring == 0 ? 1 : 8); i++)
            {
                Vector3 q = p + Quaternion.Euler(0f, i * 45f + ring * 17f, 0f) * Vector3.forward * (ring * 2.2f);
                if (FishingWaterSurface.TrySample(q, out _, out _)) continue;
                float g = FishingWaterSurface.GroundHeight(q);
                if (float.IsNegativeInfinity(g)) continue;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 w = q + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * 2.6f;
                    if (!FishingWaterSurface.TrySample(w, out float s, out FishingWaterType type) || type == FishingWaterType.Ocean) continue;
                    if (g - s > .9f || s - FishingWaterSurface.GroundHeight(w) < .3f) continue;
                    bank = new Vector3(q.x, g, q.z);
                    water = new Vector3(w.x, s, w.z);
                    return true;
                }
            }
        return false;
    }

    static bool FastWater(Vector3 p) => FishingWaterSurface.TrySampleCurrent(p, out Vector3 current, out _) && current.magnitude > 1.2f;

    static bool NearWater(Vector3 p, float radius)
    {
        for (int i = 0; i < 8; i++)
            if (FishingWaterSurface.TrySample(p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * radius, out _, out _)) return true;
        return FishingWaterSurface.TrySample(p, out _, out _);
    }

    // Fishing piers and docks stay calm.
    static readonly List<Vector3> fishingSpots = new();
    static int fishingSpotsScene = -1;

    static bool NearFishingSpot(Vector3 p)
    {
        int scene = SceneManager.GetActiveScene().handle;
        if (fishingSpotsScene != scene)
        {
            fishingSpotsScene = scene;
            fishingSpots.Clear();
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.StartsWith("Pijakan_Mancing") || t.name.StartsWith("Dermaga")) fishingSpots.Add(t.position);
        }
        foreach (Vector3 s in fishingSpots)
            if (Flat(s - p) < 14f) return true;
        return false;
    }

    bool Blocked(Vector3 at)
    {
        int hits = Physics.OverlapSphereNonAlloc(at + Vector3.up * .7f, .8f, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
            if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) && !overlap[i].transform.IsChildOf(self)) return true;
        return false;
    }

    Animal Make(Species species, Vector3 at, uint h, long key)
    {
        int s = (int)species;
        Animal a = pools[s].Count > 0 ? pools[s].Pop() : Create(species);
        a.cell = key;
        a.home = a.position = a.target = at;
        a.heading = Unit(h, 6) * 360f;
        a.seed = Unit(h, 10) * 10f;
        a.scale = Mathf.Lerp(ScaleMin[s], ScaleMax[s], Unit(h, 14));
        a.state = State.Idle;
        a.stateSince = Time.time;
        a.nextThink = Time.time + Random.Range(1f, 4f);
        a.cooldownUntil = 0f;
        a.sink = a.pitch = a.lunge = a.rear = 0f;
        a.hitDone = false;
        a.root.localScale = Vector3.one * a.scale;
        a.body.localScale = Vector3.one;
        a.root.gameObject.SetActive(true);
        a.mark.gameObject.SetActive(false);
        if (a.quarry == null) { a.id = Quarry.NextId(); return a; }
        Begin(a, Quarry.LevelAt(at, Unit(h, 20)));
        a.id = a.quarry.Id;
        return a;
    }

    static void Begin(Animal a, int level)
    {
        float length = a.rig != null ? a.rig.Length : a.length;
        if (a.species == Species.Deer) a.quarry.Begin("Rusa", level, 36f, length, a.height, 2, 1, 0);
        else if (a.species == Species.MonitorLizard) a.quarry.Begin("Biawak", level, 33f, length, a.height, 0, 1, 0);
        else a.quarry.Begin("Ular Sanca", level, 34f, length, a.height, 0, 1, 1);
    }

    Animal Create(Species species)
    {
        GameObject prefab = Prefab(species);
        var root = new GameObject(Names[(int)species]).transform;
        root.SetParent(transform, false);
        // root (position, heading, slope) > body (peck / rear) > model (turned so the head points along +Z).
        var body = new GameObject("Body").transform;
        body.SetParent(root, false);
        GameObject model = Instantiate(prefab, body);
        model.name = prefab.name;
        ProceduralRig rig = species switch
        {
            Species.Deer or Species.Tapir => ProceduralRig.Build(model, ProceduralRig.Kind.Boar),
            Species.MonitorLizard => ProceduralRig.Build(model, ProceduralRig.Kind.Lizard),
            _ => null,
        };
        float sign, height, length = 1f;
        if (rig != null) { sign = rig.HeadSign; height = rig.Height; }
        else
        {
            var filter = model.GetComponentInChildren<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            sign = ProceduralRig.HeadSignOf(mesh);
            height = mesh != null ? mesh.bounds.size.y : .5f;
            if (mesh != null) length = mesh.bounds.size.x;
        }
        model.transform.localRotation = Quaternion.Euler(0f, sign > 0f ? -90f : 90f, 0f);
        return new Animal { species = species, root = root, body = body, rig = rig, height = height, length = length, mark = MakeMark(root),
            quarry = species is Species.Deer or Species.MonitorLizard or Species.Python ? new Quarry(root) : null };
    }

    static TextMeshPro MakeMark(Transform parent)
    {
        var go = new GameObject("Warning");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        text.text = "!";
        text.fontSize = 9f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(.92f, .16f, .14f);
        text.outlineWidth = .25f;
        text.outlineColor = new Color32(255, 248, 235, 255);
        text.rectTransform.sizeDelta = new Vector2(2f, 2f);
        go.SetActive(false);
        return text;
    }

    void Give(Animal a)
    {
        if (a.root == null) return;
        if (a.quarry != null)
        {
            if (a.quarry.Dead || a.quarry.Gone) Quarry.MarkHunted(1, a.cell);
            a.quarry.End();
        }
        a.root.gameObject.SetActive(false);
        pools[(int)a.species].Push(a);
    }

    // ---- Deer and tapir ----

    void UpdateGrazer(Animal a, float now, float dt)
    {
        bool deer = a.species == Species.Deer;
        // An old deer is warier and faster.
        float skill = a.quarry != null ? Quarry.SkillOf(a.quarry.Level) : 0f, flight = deer ? Mathf.Lerp(5.4f, 7.6f, skill) : 2.6f;
        Vector3 away = a.position - player.position;
        away.y = 0f;
        float distance = away.magnitude, t = now - a.stateSince;
        float stride = 0f, headPitch = 0f;
        bool struck = a.quarry != null && now - a.quarry.HurtAt < .1f;
        if (struck || a.state != State.Flee && Disturbed(a, distance, deer ? 8.5f + skill * 4.5f : 6f))
        {
            a.target = a.position + (away.sqrMagnitude > .01f ? away.normalized : -Forward(a)) * (struck ? 30f : deer ? 20f : 10f);
            Enter(a, State.Flee, now);
            t = 0f;
        }
        switch (a.state)
        {
            case State.Flee:
                stride = deer ? 1f : .7f;
                headPitch = -8f;
                if (Flat(a.target - a.position) < .6f) { Calm(a, now); break; }
                if (!MoveTowards(a, a.target, flight, dt, 420f) && !Veer(a, flight, dt) && t > 4f) Calm(a, now);
                if (t > 6f && distance > 14f) Calm(a, now);
                break;
            default:
                Wander(a, now, dt, 8f, deer ? 1f : .7f);
                stride = a.state == State.Walk ? .4f : 0f;
                // Grazing: head down to the grass now and then.
                headPitch = a.state == State.Idle ? (deer ? 9f : 16f) + Mathf.Sin(now * .6f + a.seed) * (deer ? 9f : 12f) : 4f;
                break;
        }
        a.gait += dt * (2f + stride * (deer ? 14f : 11f));
        a.rig?.Pose(a.gait, stride, headPitch, 0f, 0f, Mathf.Sin(now * (deer ? 3f : 2f) + a.seed) * (deer ? .3f : .08f), now * .35f + a.seed);
        Place(a);
    }

    // Something in the way while running: take the first open line within 100 degrees of the old one.
    bool Veer(Animal a, float speed, float dt)
    {
        Vector3 want = a.target - a.position;
        want.y = 0f;
        float length = Mathf.Max(6f, want.magnitude);
        foreach (float turn in Veers)
        {
            Vector3 dir = Quaternion.Euler(0f, turn, 0f) * want.normalized;
            if (!Step(a, dir * (speed * dt))) continue;
            a.heading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            a.target = a.position + dir * length;
            return true;
        }
        return false;
    }

    static readonly float[] Veers = { 35f, -35f, 70f, -70f, 100f, -100f };

    static void Calm(Animal a, float now)
    {
        a.home = a.position;
        a.nextThink = now + Random.Range(2f, 4f);
        Enter(a, State.Idle, now);
    }

    void Wander(Animal a, float now, float dt, float radius, float speed)
    {
        if (now >= a.nextThink)
        {
            a.nextThink = now + Random.Range(3f, 8f);
            if (Random.value < .5f)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                a.target = a.home + new Vector3(r.x, 0f, r.y);
                Enter(a, State.Walk, now);
            }
            else Enter(a, State.Idle, now);
        }
        if (a.state == State.Walk && !MoveTowards(a, a.target, speed, dt)) Enter(a, State.Idle, now);
    }

    // ---- Monitor lizard and turtle ----

    void UpdateCrawler(Animal a, float now, float dt)
    {
        bool lizard = a.species == Species.MonitorLizard;
        float distance = Flat(player.position - a.position), t = now - a.stateSince;
        float stride = 0f;
        if ((a.state == State.Idle || a.state == State.Walk) && Disturbed(a, distance, lizard ? 5f : 3.5f))
        {
            Vector3 away = a.position - player.position;
            away.y = 0f;
            // Into the water if it is close by; otherwise away from the player.
            a.target = a.hasWater ? a.water + (a.water - a.home).normalized * 1.5f : a.position + away.normalized * 5f;
            Enter(a, State.Flee, now);
            t = 0f;
        }
        switch (a.state)
        {
            case State.Flee:
                stride = 1f;
                if (!MoveTowards(a, a.target, lizard ? 3.2f : .7f, dt, 360f) || t > (lizard ? 3f : 6f)) Enter(a, State.Hide, now);
                break;
            case State.Hide:
                // Under the surface in the water; a turtle on land just keeps still in its shell.
                a.sink = Mathf.MoveTowards(a.sink, Wet(a.position) ? 1f : 0f, dt * .8f);
                if (distance > 12f && t > 6f) Enter(a, State.Return, now);
                break;
            case State.Return:
                stride = .5f;
                a.sink = Mathf.MoveTowards(a.sink, 0f, dt * .8f);
                if (!MoveTowards(a, a.home, lizard ? .6f : .25f, dt) && a.sink <= 0f) Enter(a, State.Idle, now);
                break;
            default:
                Wander(a, now, dt, lizard ? 5f : 3f, lizard ? .6f : .22f);
                stride = a.state == State.Walk ? .5f : 0f;
                break;
        }
        a.gait += dt * (1.5f + stride * 9f);
        if (lizard)
        {
            float tail = Mathf.Sin(now * (stride > 0f ? 9f : 1.2f) + a.seed) * (stride > 0f ? .7f : .2f);
            // Tongue-flicking head: small quick turns while it lies still.
            float look = stride > 0f ? 0f : Mathf.Sin(now * .8f + a.seed) * 12f;
            a.rig?.Pose(a.gait, stride * .7f, 0f, look, 0f, tail, now * .3f + a.seed);
        }
        else a.pitch = stride > 0f ? Mathf.Sin(a.gait * 2f) * 2f : 0f;
        Place(a);
    }

    // ---- Python ----

    void UpdatePython(Animal a, float now, float dt)
    {
        Vector3 toPlayer = player.position - a.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude, t = now - a.stateSince;
        switch (a.state)
        {
            case State.Alert:
                // Head up and hissing towards the player.
                Turn(a, toPlayer, 300f, dt);
                a.rear = Mathf.MoveTowards(a.rear, 1f, dt * 3.5f);
                if (distance > 5f) Enter(a, State.Idle, now);
                else if (t > .9f) { a.hitDone = false; Enter(a, State.Strike, now); }
                break;
            case State.Strike:
            {
                float k = Mathf.Clamp01(t / .45f);
                a.lunge = (k < .4f ? k / .4f : 1f - (k - .4f) / .6f) * 1.1f;
                if (!a.hitDone && k >= .4f)
                {
                    a.hitDone = true;
                    Vector3 mouth = a.position + Forward(a) * (1.1f * a.scale);
                    if (Flat(player.position - mouth) < 1.4f)
                        HostileWildlife.HurtPlayer(PythonDamage * (1f + 1.2f * Quarry.SkillOf(a.quarry != null ? a.quarry.Level : 1)), PythonHorseLove, Forward(a), "Dipatuk ular sanca!", "dipatuk ular sanca", player);
                }
                if (t > .45f) { a.lunge = 0f; a.cooldownUntil = now + 6f; Enter(a, State.Idle, now); }
                break;
            }
            default:
                a.rear = Mathf.MoveTowards(a.rear, 0f, dt * 1.5f);
                if (now >= a.cooldownUntil && Disturbed(a, distance, 3.2f)) Enter(a, State.Alert, now);
                break;
        }
        // Coiled: a slow breath, or rising up when it is about to strike.
        a.body.localScale = new Vector3(1f, 1f + Mathf.Sin(now * 1.3f + a.seed) * .025f + a.rear * .3f, 1f);
        Place(a);
    }

    // ---- Heron ----

    bool UpdateHeron(Animal a, float now, float dt)
    {
        Vector3 away = a.position - player.position;
        away.y = 0f;
        float distance = away.magnitude, t = now - a.stateSince;
        if (a.state != State.Fly && Disturbed(a, distance, 7f))
        {
            a.target = new Vector3(away.sqrMagnitude > .01f ? away.normalized.x : Forward(a).x, a.position.y,
                                   away.sqrMagnitude > .01f ? away.normalized.z : Forward(a).z);
            Enter(a, State.Fly, now);
            t = 0f;
        }
        if (a.state == State.Fly)
        {
            // Up and away from the player, then gone.
            Turn(a, new Vector3(a.target.x, 0f, a.target.z), 400f, dt);
            float climb = Mathf.Lerp(1.5f, 4f, Mathf.Clamp01(t / 1.5f));
            a.sink += climb * dt;
            a.position += new Vector3(a.target.x, 0f, a.target.z) * (Mathf.Lerp(2f, 7f, Mathf.Clamp01(t / 1.2f)) * dt);
            a.pitch = -12f;
            // Wingbeats: the body bobs with each beat.
            a.body.localPosition = Vector3.up * (Mathf.Sin(t * 14f) * .08f);
            Place(a, a.target.y + a.sink);
            return t < 4.5f;
        }
        Wander(a, now, dt, 4f, .35f);
        // Fishing: a quick stab into the water every few seconds while standing.
        float phase = (now + a.seed * 3f) % 5f;
        a.pitch = a.state == State.Idle && phase < .6f ? Mathf.Sin(phase / .6f * Mathf.PI) * 55f : 0f;
        a.body.localPosition = Vector3.zero;
        Place(a);
        return true;
    }

    // ---- Otter ----

    void UpdateOtter(Animal a, float now, float dt)
    {
        float distance = Flat(player.position - a.position), t = now - a.stateSince;
        if (a.state != State.Hide && Disturbed(a, distance, 6f)) { Enter(a, State.Hide, now); t = 0f; }
        if (a.state == State.Hide)
        {
            // Dives and stays down until the player has gone.
            a.sink = Mathf.MoveTowards(a.sink, 1.6f, dt * 2f);
            a.pitch = Mathf.MoveTowards(a.pitch, a.sink < 1.5f ? 30f : 0f, dt * 90f);
            if (distance > 12f && t > 5f) Enter(a, State.Idle, now);
        }
        else
        {
            a.sink = Mathf.MoveTowards(a.sink, 0f, dt);
            Wander(a, now, dt, 6f, .9f);
            a.pitch = Mathf.Sin(now * 2.2f + a.seed) * 4f;
        }
        Place(a);
    }

    // ---- Shared movement ----

    // Shot at, an arrow landing close by, or the player too near: quiet steps get closer than running does.
    bool Disturbed(Animal a, float distance, float radius)
    {
        if (a.quarry != null && Time.time - a.quarry.HurtAt < .4f) return true;
        if (DebugCalm || !player.gameObject.activeInHierarchy) return false;
        if (Quarry.Heard(a.position, out _)) return true;
        return distance < radius * (player == self ? steps : 1f);
    }

    static bool Wet(Vector3 p) => FishingWaterSurface.TrySample(p, out _, out _);

    static void Enter(Animal a, State state, float now) { a.state = state; a.stateSince = now; }

    static Vector3 Forward(Animal a) => Quaternion.Euler(0f, a.heading, 0f) * Vector3.forward;

    static void Turn(Animal a, Vector3 direction, float degreesPerSecond, float dt)
    {
        if (direction.sqrMagnitude < .0001f) return;
        float want = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        a.heading = Mathf.MoveTowardsAngle(a.heading, want, degreesPerSecond * dt);
    }

    bool MoveTowards(Animal a, Vector3 goal, float speed, float dt, float turnRate = 160f)
    {
        Vector3 to = goal - a.position;
        to.y = 0f;
        if (to.magnitude < .25f) return false;
        Turn(a, to, turnRate, dt);
        return Step(a, Forward(a) * Mathf.Min(speed * dt, to.magnitude));
    }

    /// <summary>Moves along the ground, keeping each animal in its own place: land, bank and shallows, or water.</summary>
    bool Step(Animal a, Vector3 delta)
    {
        delta.y = 0f;
        if (delta.sqrMagnitude < 1e-8f) return false;
        Vector3 next = a.position + delta;
        float ground = FishingWaterSurface.GroundHeight(next);
        if (float.IsNegativeInfinity(ground)) return false;
        bool wet = FishingWaterSurface.TrySample(next, out float surface, out FishingWaterType type);
        switch (a.species)
        {
            case Species.Deer:
            case Species.Tapir:
                if (wet || Mathf.Abs(ground - a.position.y) > .5f) return false;
                Vector3 probe = next + delta.normalized * .7f * a.scale + Vector3.up * .6f;
                int hits = Physics.OverlapSphereNonAlloc(probe, .35f, overlap, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                    if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) && !overlap[i].transform.IsChildOf(self)) return false;
                break;
            case Species.MonitorLizard:
            case Species.Turtle:
                if (Flat(next - a.home) > 9f || wet && type == FishingWaterType.Ocean) return false;
                if (!wet && Mathf.Abs(ground - a.position.y) > .5f) return false;
                break;
            case Species.Otter:
                if (!wet || type == FishingWaterType.Ocean || surface - ground < .5f) return false;
                break;
            case Species.Heron:
                if (!wet || surface - ground > .55f) return false;
                break;
            default:
                return false;
        }
        a.position = new Vector3(next.x, ground, next.z);
        return true;
    }

    void Place(Animal a, float flyY = float.NaN)
    {
        float y = a.position.y, slope = 0f;
        bool wet = FishingWaterSurface.TrySample(a.position, out float surface, out _);
        float size = a.height * a.scale;
        switch (a.species)
        {
            case Species.Deer:
            case Species.Tapir:
            {
                // Follow the slope a little so it does not float on hillsides.
                Vector3 f = Forward(a) * .7f;
                float front = FishingWaterSurface.GroundHeight(a.position + f), back = FishingWaterSurface.GroundHeight(a.position - f);
                slope = float.IsNegativeInfinity(front + back) ? 0f : Mathf.Clamp(Mathf.Atan2(back - front, 1.4f) * Mathf.Rad2Deg, -18f, 18f);
                break;
            }
            case Species.MonitorLizard:
            case Species.Turtle:
                if (wet) y = Mathf.Max(y, surface - size * (.55f + a.sink));
                break;
            case Species.Otter:
                if (wet) y = Mathf.Max(y, surface - size * (.6f + a.sink));
                break;
        }
        if (!float.IsNaN(flyY)) y = flyY;
        Vector3 at = new(a.position.x, y, a.position.z);
        if (a.lunge > 0f) at += Forward(a) * (a.lunge * a.scale);
        a.root.SetPositionAndRotation(at, Quaternion.Euler(slope, a.heading, 0f));
        a.body.localRotation = Quaternion.Euler(a.pitch, 0f, 0f);
    }

    // ---- "!" warning over the python ----

    void UpdateMark(Animal a, float now)
    {
        bool show = a.state == State.Alert || a.state == State.Strike && now - a.stateSince < .3f;
        if (a.mark.gameObject.activeSelf != show) a.mark.gameObject.SetActive(show);
        if (!show) return;
        float t = now - a.stateSince;
        float pop = a.state == State.Alert ? (t < .15f ? Mathf.Lerp(.2f, 1.35f, t / .15f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((t - .15f) / .15f))) : 1f;
        a.mark.transform.position = a.root.position + Vector3.up * ((a.height * 1.3f + .7f) * a.scale + Mathf.Sin(now * 9f) * .05f);
        if (view != null) a.mark.transform.rotation = Quaternion.LookRotation(a.mark.transform.position - view.transform.position, view.transform.up);
        a.mark.transform.localScale = Vector3.one * (pop / Mathf.Max(.01f, a.scale));
    }

    // ---- Debug / tests ----

    /// <summary>Test helper: puts an animal right here, ignoring the usual rules. water: the water beside a bank, if any.</summary>
    public static bool DebugSpawn(Species species, Vector3 at, float facing, Vector3? water = null)
    {
        if (instance == null || instance.catalog == null || instance.self == null || instance.Prefab(species) == null) return false;
        float ground = FishingWaterSurface.GroundHeight(at);
        if (float.IsNegativeInfinity(ground)) return false;
        at.y = ground;
        Animal a = instance.Make(species, at, (uint)Random.Range(1, int.MaxValue), long.MinValue + instance.animals.Count);
        a.heading = facing;
        a.hasWater = water.HasValue;
        a.water = water ?? default;
        a.nextThink = Time.time + 30f;
        instance.animals.Add(a);
        instance.Place(a);
        return true;
    }

    /// <summary>Test helper: the root of the animal of this kind nearest to a point.</summary>
    public static Transform DebugFind(Species species, Vector3 near)
    {
        if (instance == null) return null;
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Animal a in instance.animals)
        {
            if (a.species != species) continue;
            float d = Flat(a.position - near);
            if (d < bestDistance) { bestDistance = d; best = a.root; }
        }
        return best;
    }

    /// <summary>Test helper: one entry per animal with its kind, state and distance to the player.</summary>
    public static string DebugReport()
    {
        if (instance == null || instance.self == null) return "tidak aktif";
        var lines = new System.Text.StringBuilder();
        foreach (Animal a in instance.animals)
            lines.Append($"{a.species} {a.state} {Flat(a.position - instance.self.position):0} m{(a.rig != null ? " rig" : "")}; ");
        return lines.Length > 0 ? lines.ToString() : "tidak ada hewan";
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    static float Unit(uint hash, int shift) => ((hash >> shift) & 0xFF) / 255f;

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 3266489917u ^ (uint)z * 668265263u ^ 0x5BD1E995u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12;
            return h;
        }
    }
}
