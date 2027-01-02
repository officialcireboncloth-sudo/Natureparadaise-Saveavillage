using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ikan hidup di seluruh perairan: seluruh laut, sungai dan danau dipindai menjadi ribuan titik ikan, masing-masing
/// dengan jenis ikan yang cocok (ikan dominan zona di zonanya, ikan laut di laut, dst.). Hanya ikan di sekitar pemain
/// yang benar-benar dibuat (model asli + animasi renang), berenang di bawah air dengan gerak bebas dan halus.
/// Ikan yang menghampiri pelampung diambil dari ikan terdekat yang sejenis.
/// </summary>
[DefaultExecutionOrder(900)]
public sealed partial class FishSchools : MonoBehaviour
{
    const float Cell = 9f;                       // one fish spot per ~9 m of water
    const float ShowRadius = 32f, HideRadius = 40f;
    const int MaxActive = 60;
    // Size classes of the shadows: small school fish, medium, large loners, jumbo (shark-like, open sea only).
    const int Small = 0, Medium = 1, Large = 2, Jumbo = 3;
    static readonly Vector2[] ClassLength = { new(0.35f, 0.55f), new(0.65f, 1.0f), new(1.3f, 1.9f), new(2.8f, 4.2f) };
    static readonly float[] ClassRoam = { 2.4f, 3f, 5f, 9f };
    static readonly Vector2[] ClassSpeed = { new(0.5f, 0.85f), new(0.4f, 0.7f), new(0.35f, 0.55f), new(0.3f, 0.45f) };
    // Sea fish keep this far from the beach and only swim where the sea is at least this deep.
    const float SeaShoreGap = 3.5f, SeaMinDepth = 0.85f, SeaSwimDepth = 0.55f;
    const int SamplesPerFrame = 1500;
    static readonly Rect World = Rect.MinMaxRect(-260f, -40f, 720f, 1420f);

    sealed class Spot
    {
        public Vector3 home;          // on the water surface
        public float waterDepth;      // surface to bottom
        public FishingWaterType type;
        public FishDefinitionSO species;
        public int id, count, sizeClass;
        public float roam;
        public Fish[] fish;
        public bool Active => fish != null;
    }

    sealed class Fish
    {
        public Spot spot;
        public Transform visual;
        public ItemSO item;
        public float length, depth, speed, heading, turn, nextTurn, dartUntil, fleeUntil, jumpStart = -1f, hiddenUntil, nextCoverCheck;
        public bool covered;
        public Vector3 position;
        public Vector3 told, drift; // on a visit: where the owner's game last had it, and where it was going
        public float toldAt, toldHeading, splashedAt;
    }

    static FishSchools instance;
    readonly List<Spot> spots = new();
    readonly List<Spot> active = new();
    FishDefinitionSO[] definitions;
    int scanX, scanZ, builtFor = -1;
    bool scanning;
    float nextRefresh, nextJump;
    Transform player;

    public static int SpotCount => instance != null ? instance.spots.Count : 0;
    public static int ActiveFishCount => instance != null ? instance.active.Sum(s => s.fish.Length) : 0;
    // Debug: spots per size class (all water / sea) and the nearest jumbo shadow.
    public static string Summary
    {
        get
        {
            if (instance == null) return string.Empty;
            var all = new int[4]; var sea = new int[4];
            foreach (Spot s in instance.spots) { all[s.sizeClass]++; if (s.type == FishingWaterType.Ocean) sea[s.sizeClass]++; }
            Spot jumbo = instance.player == null ? null : instance.spots.Where(s => s.sizeClass == Jumbo).OrderBy(s => Flat(s.home - instance.player.position)).FirstOrDefault();
            return $"titik kecil/sedang/besar/jumbo {all[0]}/{all[1]}/{all[2]}/{all[3]} (laut {sea[0]}/{sea[1]}/{sea[2]}/{sea[3]})" +
                   (jumbo != null ? $" jumbo terdekat ({jumbo.home.x:0},{jumbo.home.z:0})" : "");
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Fish Schools");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FishSchools>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Clear();

    void Clear()
    {
        foreach (Spot spot in active) Despawn(spot);
        active.Clear();
        spots.Clear();
        byId.Clear();
        builtFor = -1;
        scanning = false;
    }

    void Update()
    {
        if (builtFor != FishingArea.All.Count && !scanning) BeginScan();
        if (scanning) { Scan(); return; }
        Changeover();
        bool following = WildShare.Following;
        if (Time.time >= nextRefresh)
        {
            nextRefresh = Time.time + 0.4f;
            RefreshActive();
        }
        float dt = Time.deltaTime;
        if (player != null) WildShare.Gather(player, false);
        foreach (Spot spot in active)
            foreach (Fish fish in spot.fish) { if (following) Trail(fish, dt); else Swim(fish, dt); }
        if (!following && Time.time >= nextJump && active.Count > 0)
        {
            nextJump = Time.time + Random.Range(4f, 9f);
            Spot spot = active[Random.Range(0, active.Count)];
            Fish jumper = spot.fish[Random.Range(0, spot.fish.Length)];
            if (jumper.hiddenUntil <= Time.time && jumper.jumpStart < 0f && spot.waterDepth > 0.6f && spot.sizeClass < Jumbo)
            {
                jumper.jumpStart = Time.time;
                Vector3 at = new(jumper.position.x, spot.home.y, jumper.position.z);
                FarmActionEffects.Burst(FarmEffect.FishCast, at, sound: player != null && Flat(player.position - at) < 18f);
                WaterRipples.Emit(at, 0.6f);
            }
        }
    }

    // ---- Scan the water once per scene, a slice per frame ----

    void BeginScan()
    {
        Clear();
        builtFor = FishingArea.All.Count;
        definitions = Resources.LoadAll<FishDefinitionSO>("Fishing")
            .Where(f => f != null && f.rarity != FishRarity.Legendary && f.item != null && f.item.worldPrefab != null).ToArray();
        scanX = scanZ = 0;
        scanning = definitions.Length > 0;
    }

    void Scan()
    {
        int columns = Mathf.CeilToInt(World.width / Cell), rows = Mathf.CeilToInt(World.height / Cell);
        for (int n = 0; n < SamplesPerFrame; n++)
        {
            if (scanZ >= rows) { scanning = false; return; }
            int x = scanX, z = scanZ;
            if (++scanX >= columns) { scanX = 0; scanZ++; }
            // Deterministic jitter inside the cell so spots don't sit on a visible grid.
            uint hash = Hash(x, z);
            float jx = (hash & 0xFF) / 255f, jz = ((hash >> 8) & 0xFF) / 255f;
            Vector3 point = new(World.xMin + (x + jx) * Cell, 0f, World.yMin + (z + jz) * Cell);
            if (!FishingWaterSurface.TrySample(point, out float surface, out FishingWaterType type)) continue;
            float ground = FishingWaterSurface.GroundHeight(point);
            float depth = float.IsNegativeInfinity(ground) ? 3f : surface - ground;
            if (depth < 0.35f) continue;
            bool sea = type == FishingWaterType.Ocean;
            if (sea && depth < SeaMinDepth) continue;
            // Spread out, with some crowded patches: a slow noise picks the patches, the rest stay sparse.
            float roll = ((hash >> 16) & 0xFF) / 255f;
            uint hash2 = Hash(x + 911, z - 377);
            float pick = (hash2 & 0xFFFF) / 65535f;
            bool crowd = Mathf.PerlinNoise(x * 0.11f + 31.7f, z * 0.11f + 12.3f) > 0.62f;
            float keep = sea ? (crowd ? 0.45f : 0.07f) : (crowd ? 0.75f : 0.35f);
            if (roll > keep) continue;
            // Sea fish stay well off the beach: open, deep water all around.
            if (sea && !OpenWaterAround(point, SeaShoreGap, 0.45f)) continue;
            if (!sea && !OpenWaterAround(point, 1.6f, 0.3f)) continue;
            point.y = surface;
            FishDefinitionSO species = PickSpecies(point, type, hash);
            if (species == null) continue;
            int sizeClass, count;
            uint c = hash >> 24;
            if (sea && crowd)
            {
                if (pick < 0.65f) { sizeClass = Small; count = 4 + (int)(c % 4u); }
                else { sizeClass = Medium; count = 2 + (int)(c % 2u); }
            }
            else if (sea)
            {
                if (pick < 0.25f && depth >= 2.5f) { sizeClass = Jumbo; count = 1; }
                else if (pick < 0.6f) { sizeClass = Large; count = 1 + (int)(c % 2u); }
                else { sizeClass = Medium; count = 2 + (int)(c % 2u); }
            }
            else if (type == FishingWaterType.River)
            {
                if (pick < 0.45f) { sizeClass = Small; count = 2 + (int)(c % 3u); }
                else if (pick < 0.9f) { sizeClass = Medium; count = 1 + (int)(c % 3u); }
                else { sizeClass = Large; count = 1; }
            }
            else
            {
                if (pick < 0.4f) { sizeClass = Small; count = 3 + (int)(c % 3u); }
                else if (pick < 0.85f) { sizeClass = Medium; count = 2 + (int)(c % 2u); }
                else { sizeClass = Large; count = 1; }
            }
            spots.Add(new Spot
            {
                id = z * columns + x,
                home = point, waterDepth = Mathf.Min(depth, 4f), type = type, species = species,
                count = count, sizeClass = sizeClass, roam = ClassRoam[sizeClass]
            });
            byId[spots[^1].id] = spots[^1];
        }
    }

    // Water of at least minDepth all around the point, out to radius (8 directions, two rings).
    static bool OpenWaterAround(Vector3 point, float radius, float minDepth)
    {
        for (int ring = 1; ring <= 2; ring++)
        {
            float r = radius * ring * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f;
                Vector3 p = point + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (!FishingWaterSurface.TrySample(p, out float surface, out _)) return false;
                float ground = FishingWaterSurface.GroundHeight(p);
                if (!float.IsNegativeInfinity(ground) && surface - ground < minDepth) return false;
            }
        }
        return true;
    }

    // Water deep enough for this fish to swim at p (sea fish keep off the shallows by the beach).
    static bool CanSwimAt(Fish fish, Vector3 p)
    {
        if (!FishingWaterSurface.TrySample(p, out float surface, out _)) return false;
        float ground = FishingWaterSurface.GroundHeight(p);
        if (float.IsNegativeInfinity(ground)) return true;
        float need = fish.spot.type == FishingWaterType.Ocean ? SeaSwimDepth + fish.length * 0.15f : fish.depth + 0.08f;
        return surface - ground > need;
    }

    FishDefinitionSO PickSpecies(Vector3 point, FishingWaterType type, uint hash)
    {
        FishingArea area = FishingArea.Find(point, type);
        string island = FishingArea.IslandAt(point);
        float total = 0f;
        var weights = new List<(FishDefinitionSO, float)>();
        foreach (FishDefinitionSO fish in definitions)
        {
            if (!fish.CanSpawnIn(type)) continue;
            float chance = fish.baseChance > 0f ? fish.baseChance : 0.05f;
            float w;
            if (area != null && fish.IsHome(area.ZoneId)) w = chance * 4f;                     // dominant here
            else if (string.IsNullOrWhiteSpace(fish.homeZones)) w = fish.LivesOnIsland(island) ? chance * 0.6f : 0f;
            else w = fish.LivesOnIsland(island) ? chance * 0.5f : fish.roamsAllIslands ? chance * 0.15f : 0f;
            if (w <= 0f) continue;
            weights.Add((fish, w));
            total += w;
        }
        if (total <= 0f) return null;
        float roll = (Hash((int)hash, 17) & 0xFFFF) / 65535f * total;
        foreach (var (fish, w) in weights)
        {
            roll -= w;
            if (roll <= 0f) return fish;
        }
        return weights[weights.Count - 1].Item1;
    }

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 73856093u ^ (uint)z * 19349663u;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return h;
        }
    }

    // ---- Only the fish near the player exist ----

    void RefreshActive()
    {
        if (player == null)
        {
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            player = controller != null ? controller.transform : null;
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (player == null) return;
        var people = WildShare.Gather(player, inside);
        bool nobody = people.Count == 0;
        for (int i = active.Count - 1; i >= 0; i--)
            if (nobody || !WildShare.Following && WildShare.NearestDistance(active[i].home) > HideRadius) { Despawn(active[i]); active.RemoveAt(i); }
        if (nobody || WildShare.Following) return; // the owner's game says which fish are here
        int alive = active.Sum(s => s.fish.Length);
        foreach (Spot spot in spots.Where(s => !s.Active && WildShare.NearestDistance(s.home) <= ShowRadius).OrderBy(s => WildShare.NearestDistance(s.home)))
        {
            if (alive >= MaxActive + GuestActive * (people.Count - 1)) break;
            Spawn(spot);
            active.Add(spot);
            alive += spot.fish.Length;
        }
    }

    void Spawn(Spot spot)
    {
        spot.fish = new Fish[spot.count];
        for (int i = 0; i < spot.count; i++)
        {
            // Shadow size by the spot's class: small school fish up to shark-like jumbo shadows in the open sea.
            Vector2 range = ClassLength[spot.sizeClass];
            float length = Mathf.Lerp(range.x, range.y, Same(spot.id, i));
            var fish = new Fish
            {
                spot = spot,
                item = spot.species.item,
                length = length,
                depth = Mathf.Clamp(Random.Range(0.05f, 0.12f) * spot.waterDepth + length * 0.1f, 0.06f, 0.2f),
                speed = Random.Range(ClassSpeed[spot.sizeClass].x, ClassSpeed[spot.sizeClass].y),
                heading = Random.Range(0f, 360f),
                nextTurn = Time.time + Random.Range(0.5f, 3f),
                position = spot.home + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * (spot.roam * 0.5f)
            };
            if (!CanSwimAt(fish, fish.position)) fish.position = spot.home;
            // Seen from above as a dark silhouette on the surface (as fish under the water look from a boat or pier).
            GameObject visual = FishShadow.Create(transform, length);
            fish.visual = visual.transform;
            spot.fish[i] = fish;
            if (!WildShare.Following) Swim(fish, 0f);
        }
    }

    static void Despawn(Spot spot)
    {
        if (spot.fish == null) return;
        foreach (Fish fish in spot.fish)
            if (fish.visual != null) Destroy(fish.visual.gameObject);
        spot.fish = null;
    }

    // False while it is gone for a while. The shadow hides under a bridge or boat.
    static bool Visible(Fish fish, float now)
    {
        // Under a bridge, pier or boat: no shadow (some bridge materials are see-through and would show it).
        if (now >= fish.nextCoverCheck)
        {
            fish.nextCoverCheck = now + Random.Range(0.25f, 0.4f);
            Vector3 top = new(fish.position.x, fish.spot.home.y + 12f, fish.position.z);
            fish.covered = Physics.SphereCast(top, fish.length * 0.35f, Vector3.down, out RaycastHit cover, 11.85f, ~0, QueryTriggerInteraction.Ignore) &&
                           cover.point.y > fish.spot.home.y + 0.1f;
        }
        bool hidden = fish.hiddenUntil > now;
        bool showShadow = !hidden && !fish.covered;
        if (fish.visual.gameObject.activeSelf != showShadow) fish.visual.gameObject.SetActive(showShadow);
        return !hidden;
    }

    // Free swimming: cruise, turn smoothly now and then, dart sometimes, stay in the water near home.
    void Swim(Fish fish, float dt)
    {
        float now = Time.time;
        if (!Visible(fish, now)) return;
        bool fleeing = Flee(fish, now, dt);
        if (!fleeing && now >= fish.nextTurn)
        {
            fish.nextTurn = now + Random.Range(1.2f, 4f);
            fish.turn = Random.Range(-70f, 70f);
            Vector3 toHome = fish.spot.home - fish.position;
            toHome.y = 0f;
            if (toHome.magnitude > fish.spot.roam) fish.turn = Mathf.DeltaAngle(fish.heading, Mathf.Atan2(toHome.x, toHome.z) * Mathf.Rad2Deg);
            if (Random.value < 0.12f) fish.dartUntil = now + Random.Range(0.4f, 0.8f);
        }
        float turnRate = fleeing ? 420f : 90f;
        float turnStep = Mathf.Clamp(fish.turn, -turnRate * dt, turnRate * dt);
        fish.heading += turnStep;
        fish.turn -= turnStep;
        float speed = fish.speed * (fleeing ? 4.5f : now < fish.dartUntil ? 3.2f : 1f);
        Vector3 forward = Quaternion.Euler(0f, fish.heading, 0f) * Vector3.forward;
        Vector3 next = fish.position + forward * (speed * dt);
        // Keep away from the shore: turn back instead of swimming onto land or into the shallows.
        if (dt > 0f)
        {
            Vector3 probe = next + forward * (0.6f + fish.length);
            if (!CanSwimAt(fish, probe))
            {
                fish.turn = Random.Range(140f, 220f);
                next = fish.position;
            }
        }
        fish.position = next;
        // The shadow lies just on the surface (drawn after the water).
        Vector3 at = new(next.x, fish.spot.home.y + 0.03f, next.z);
        float sway = Mathf.Sin(now * (now < fish.dartUntil ? 16f : 6f) + fish.length * 10f) * 6f;
        Quaternion rotation = Quaternion.Euler(0f, fish.heading + sway, 0f);
        if (fish.jumpStart >= 0f)
        {
            float t = (now - fish.jumpStart) / 0.9f;
            if (t >= 1f)
            {
                fish.jumpStart = -1f;
                FarmActionEffects.Burst(FarmEffect.FishCast, new Vector3(at.x, fish.spot.home.y, at.z), sound: false);
                WaterRipples.Emit(new Vector3(at.x, fish.spot.home.y, at.z), 0.5f);
            }
            else
            {
                // The shadow darts while the splash shows the jump.

                fish.position += forward * (dt * 2.5f);
            }
        }
        fish.visual.SetPositionAndRotation(at, rotation);
    }

    // Startled by the player: walking up to the edge scatters the closest fish; wading or jumping in scatters the whole school.
    bool Flee(Fish fish, float now, float dt)
    {
        if (dt <= 0f) return now < fish.fleeUntil;
        Transform near = WildShare.Nearest(fish.position, null);
        if (near == null) return now < fish.fleeUntil;
        Vector3 away = fish.position - near.position;
        away.y = 0f;
        bool wading = near.position.y < fish.spot.home.y - 0.05f;
        float radius = wading ? 7.5f : 3.5f;
        float distance = away.magnitude;
        if (distance < radius && now >= fish.fleeUntil - 0.5f)
        {
            if (now >= fish.fleeUntil && distance < radius * 0.6f)
                WaterRipples.Emit(new Vector3(fish.position.x, fish.spot.home.y, fish.position.z), 0.3f + fish.length * 0.2f);
            float yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg + Random.Range(-30f, 30f);
            fish.turn = Mathf.DeltaAngle(fish.heading, yaw);
            fish.fleeUntil = now + Random.Range(1.2f, 2.2f);
            fish.nextTurn = fish.fleeUntil + Random.Range(0.5f, 1.5f);
        }
        return now < fish.fleeUntil;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    // ---- Used by the fishing system ----

    /// <summary>Distance from a point to the nearest visible fish (bites come sooner near fish).</summary>
    public static float DistanceToSchool(Vector3 point)
    {
        if (instance == null) return float.PositiveInfinity;
        float best = float.PositiveInfinity;
        foreach (Spot spot in instance.active)
            foreach (Fish fish in spot.fish)
                if (fish.hiddenUntil <= Time.time) best = Mathf.Min(best, Flat(fish.position - point));
        return Mathf.Max(0f, best - 1.5f);
    }

    /// <summary>
    /// Takes the nearest visible fish of this kind (it comes back after a while) and returns where it was, so the fish
    /// that swims to the bobber is one the player could see.
    /// </summary>
    public static bool TakeFish(ItemSO item, Vector3 near, float maxDistance, out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = Quaternion.identity;
        if (instance == null || item == null) return false;
        Fish best = null;
        float bestDistance = maxDistance;
        foreach (Spot spot in instance.active)
            foreach (Fish fish in spot.fish)
            {
                if (fish.item != item || fish.spot.sizeClass == Jumbo || fish.hiddenUntil > Time.time || fish.jumpStart >= 0f) continue;
                float distance = Flat(fish.position - near);
                if (distance >= bestDistance) continue;
                best = fish;
                bestDistance = distance;
            }
        if (best == null) return false;
        position = best.visual.position;
        rotation = best.visual.rotation;
        best.hiddenUntil = Time.time + 25f;
        best.visual.gameObject.SetActive(false);
        CoopSession.FishTaken(best.spot.id, System.Array.IndexOf(best.spot.fish, best));
        return true;
    }

    /// <summary>A species living around this point, for a fish that only comes to look.</summary>
    public static FishDefinitionSO SpeciesNear(Vector3 point, float maxDistance)
    {
        if (instance == null) return null;
        Spot best = null;
        float bestDistance = maxDistance;
        foreach (Spot spot in instance.spots)
        {
            float distance = Flat(point - spot.home);
            if (distance >= bestDistance) continue;
            best = spot;
            bestDistance = distance;
        }
        return best?.species;
    }
}
