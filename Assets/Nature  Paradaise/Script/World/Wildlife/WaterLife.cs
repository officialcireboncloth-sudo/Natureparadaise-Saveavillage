using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Small life and dressing along the water, made only near the player and pooled (no scene edits, light on phones):
/// crabs scuttling sideways on sea beaches, frogs on river banks and swimming in rivers, lily pads on calm fresh water
/// and reeds along river and lake banks. Placement is decided by a fixed hash per 6 m cell, so the same bank always
/// has the same reeds when the player comes back.
/// </summary>
public sealed partial class WaterLife : MonoBehaviour
{
    const float Cell = 6f, ShowRadius = 34f, HideRadius = 42f;
    const int CellsPerFrame = 20;
    const int MaxCrabs = 12, MaxFrogs = 10, MaxPads = 36, MaxReeds = 44;

    enum Kind { Crab, Frog, Pads, Reeds }

    sealed class Creature
    {
        public Kind kind;
        public Transform root;
        public Vector3 home, position;
        public float heading, nextDecision, moveUntil, moveSpeed, sideways, hopStart = -1f, hopLength, hiddenUntil, sinkStart = -1f, seed;
        public Vector3 hopFrom, hopTo;
        public bool swimming;
        public int cellX, cellZ;
        public float toHeading, pace;
    }

    sealed class Decor
    {
        public Kind kind;
        public Transform root;
        public Vector3 position;
        public float yaw, seed;
    }

    sealed class Patch
    {
        public readonly List<Creature> creatures = new();
        public readonly List<Decor> decor = new();
    }

    static WaterLife instance;
    readonly Dictionary<long, Patch> patches = new();
    readonly Queue<(int x, int z)> toVisit = new();
    readonly HashSet<long> queued = new();
    readonly List<long> farKeys = new();
    readonly Dictionary<Kind, Stack<GameObject>> pools = new();
    readonly Dictionary<Kind, int> counts = new() { { Kind.Crab, 0 }, { Kind.Frog, 0 }, { Kind.Pads, 0 }, { Kind.Reeds, 0 } };
    Mesh crabMesh, frogMesh;
    Mesh[] padMeshes, reedMeshes;
    Material[] crabMaterials, frogMaterials, padMaterials, reedMaterials;
    Transform player, near;
    int crowd = 1, cellX, cellZ;
    Vector3 lastScanCentre = new(float.MaxValue, 0f, 0f);
    float nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Water Life");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WaterLife>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ClearAll();

    void ClearAll()
    {
        foreach (var pair in patches) Release(pair.Value);
        ForgetOwners();
        patches.Clear();
        toVisit.Clear();
        queued.Clear();
        lastScanCentre = new Vector3(float.MaxValue, 0f, 0f);
    }

    void Update()
    {
        if (player == null)
        {
            var controller = FindFirstObjectByType<PlayerController>();
            player = controller != null ? controller.transform : null;
            if (player == null) return;
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (shownWorld != WildShare.World) { shownWorld = WildShare.World; ClearAll(); }
        var people = WildShare.Gather(player, inside);
        crowd = people.Count;
        if (crowd == 0) { if (patches.Count > 0 || owners.Count > 0) ClearAll(); return; }

        Vector3 centre = people[0].position;
        if (Time.time >= nextScan && (crowd > 1 || Flat(centre - lastScanCentre) > 4f))
        {
            nextScan = Time.time + .5f;
            lastScanCentre = centre;
            foreach (Transform one in people) QueueCells(one.position);
            DropFarPatches();
        }
        for (int i = 0; i < CellsPerFrame && toVisit.Count > 0; i++)
        {
            var (x, z) = toVisit.Dequeue();
            long key = Key(x, z);
            queued.Remove(key);
            if (patches.ContainsKey(key)) continue;
            Vector3 cellCentre = new((x + .5f) * Cell, 0f, (z + .5f) * Cell);
            if (WildShare.NearestDistance(cellCentre) > ShowRadius + Cell) continue;
            patches[key] = Populate(x, z);
        }

        float now = Time.time, dt = Time.deltaTime;
        if (WildShare.Following) ShowOwners(now, dt);
        foreach (var pair in patches)
        {
            foreach (Creature creature in pair.Value.creatures)
            {
                near = WildShare.Nearest(creature.position, null);
                if (creature.kind == Kind.Crab) UpdateCrab(creature, now, dt);
                else UpdateFrog(creature, now, dt);
            }
            foreach (Decor decor in pair.Value.decor) Sway(decor, now);
        }
    }

    // ---- Which cells exist ----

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
        foreach (var (x, z, _) in order)
        {
            toVisit.Enqueue((x, z));
            queued.Add(Key(x, z));
        }
    }

    void DropFarPatches()
    {
        farKeys.Clear();
        foreach (var pair in patches)
        {
            int x = (int)(pair.Key >> 32), z = (int)(uint)pair.Key;
            if (WildShare.NearestDistance(new Vector3((x + .5f) * Cell, 0f, (z + .5f) * Cell)) > HideRadius) farKeys.Add(pair.Key);
        }
        foreach (long key in farKeys)
        {
            Release(patches[key]);
            patches.Remove(key);
        }
    }

    Patch Populate(int cx, int cz)
    {
        var patch = new Patch();
        cellX = cx; cellZ = cz;
        uint h = Hash(cx, cz);
        Vector3 p = new((cx + Unit(h, 0)) * Cell, 0f, (cz + Unit(h, 8)) * Cell);
        float ground = FishingWaterSurface.GroundHeight(p);
        if (float.IsNegativeInfinity(ground)) return patch;

        if (FishingWaterSurface.TrySample(p, out float surface, out FishingWaterType type))
        {
            if (type == FishingWaterType.Ocean) return patch;
            float depth = surface - ground;
            bool flowing = FishingWaterSurface.TrySampleCurrent(p, out Vector3 current, out _);
            bool calm = !flowing || current.magnitude < 1.1f;
            float padChance = type == FishingWaterType.River ? .28f : .5f;
            if (calm && depth > .15f && depth < 1.8f && Unit(h, 16) < padChance && counts[Kind.Pads] < MaxPads * crowd)
                AddDecor(patch, Kind.Pads, new Vector3(p.x, surface + .012f, p.z), h);
            if (type == FishingWaterType.River && calm && depth > .2f && depth < 1.4f && Unit(h, 24) < .14f && counts[Kind.Frog] < MaxFrogs * crowd)
                AddCreature(patch, Kind.Frog, new Vector3(p.x, surface, p.z), h, swimming: true);
            return patch;
        }

        // Land: look a few metres around for a bank or a beach.
        bool fresh = false, sea = false;
        float freshY = 0f, seaY = 0f;
        Vector3 toWater = Vector3.zero;
        float start = Unit(h, 4) * 90f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, start + i * 90f, 0f) * Vector3.forward;
            Vector3 q = p + dir * 3f;
            if (!FishingWaterSurface.TrySample(q, out float s, out FishingWaterType t)) continue;
            if (t == FishingWaterType.Ocean) { sea = true; seaY = s; }
            else if (!fresh) { fresh = true; freshY = s; toWater = dir; }
        }
        if (fresh && ground - freshY < .8f)
        {
            if (Unit(h, 12) < .62f && counts[Kind.Reeds] < MaxReeds * crowd)
            {
                Vector3 at = p + toWater * Mathf.Lerp(.4f, 1.6f, Unit(h, 20));
                float g = FishingWaterSurface.GroundHeight(at);
                if (!float.IsNegativeInfinity(g)) AddDecor(patch, Kind.Reeds, new Vector3(at.x, Mathf.Max(g, freshY - .25f) - .03f, at.z), h);
            }
            if (Unit(h * 2654435761u, 16) < .16f && counts[Kind.Frog] < MaxFrogs * crowd)
                AddCreature(patch, Kind.Frog, new Vector3(p.x, ground, p.z), h ^ 0x9E3779B9u, swimming: false);
        }
        if (sea && ground - seaY > -.05f && ground - seaY < 1.4f && Unit(h, 2) < .38f && counts[Kind.Crab] < MaxCrabs * crowd)
            AddCreature(patch, Kind.Crab, new Vector3(p.x, ground, p.z), h, swimming: false);
        return patch;
    }

    void AddDecor(Patch patch, Kind kind, Vector3 at, uint h)
    {
        GameObject go = Take(kind, (int)(h % 4u));
        var decor = new Decor { kind = kind, root = go.transform, position = at, yaw = Unit(h, 6) * 360f, seed = Unit(h, 10) * 10f };
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, decor.yaw, 0f));
        float scale = Mathf.Lerp(.85f, 1.2f, Unit(h, 14));
        go.transform.localScale = Vector3.one * scale;
        patch.decor.Add(decor);
        counts[kind]++;
    }

    void AddCreature(Patch patch, Kind kind, Vector3 at, uint h, bool swimming)
    {
        if (WildShare.Following) return; // the owner's are shown instead
        GameObject go = Take(kind, 0);
        var creature = new Creature
        {
            kind = kind, root = go.transform, home = at, position = at, swimming = swimming, cellX = cellX, cellZ = cellZ,
            heading = Unit(h, 6) * 360f, seed = Unit(h, 10) * 10f,
            nextDecision = Time.time + Random.Range(.5f, 3f)
        };
        go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, creature.heading, 0f));
        go.transform.localScale = Vector3.one * (kind == Kind.Crab ? Mathf.Lerp(.8f, 1.25f, Unit(h, 14)) : Mathf.Lerp(.85f, 1.15f, Unit(h, 14)));
        patch.creatures.Add(creature);
        counts[kind]++;
    }

    void Release(Patch patch)
    {
        foreach (Creature c in patch.creatures) Give(c.kind, c.root.gameObject);
        foreach (Decor d in patch.decor) Give(d.kind, d.root.gameObject);
        patch.creatures.Clear();
        patch.decor.Clear();
    }

    // ---- Crabs: scuttle sideways, freeze, flee from the player and dig into the sand when cornered ----

    void UpdateCrab(Creature crab, float now, float dt)
    {
        if (crab.hiddenUntil > now) return;
        if (crab.hiddenUntil > 0f && crab.hiddenUntil <= now && !crab.root.gameObject.activeSelf)
        {
            crab.position = crab.home;
            crab.root.gameObject.SetActive(true);
        }
        Vector3 toPlayer = near.position - crab.position;
        toPlayer.y = 0f;
        float playerDistance = toPlayer.magnitude;
        if (crab.sinkStart >= 0f)
        {
            float t = (now - crab.sinkStart) / .6f;
            crab.root.position = crab.position + Vector3.down * (.16f * Mathf.Clamp01(t));
            if (t >= 1f)
            {
                crab.sinkStart = -1f;
                crab.hiddenUntil = now + Random.Range(20f, 40f);
                crab.root.gameObject.SetActive(false);
            }
            return;
        }
        if (playerDistance < 1.2f) { crab.sinkStart = now; return; }

        Vector3 right = Quaternion.Euler(0f, crab.heading, 0f) * Vector3.right;
        if (playerDistance < 3.4f)
        {
            // Run sideways, away from the player.
            crab.sideways = Vector3.Dot(right, toPlayer) > 0f ? -1f : 1f;
            crab.moveSpeed = 1.7f;
            crab.moveUntil = now + .3f;
        }
        else if (now >= crab.nextDecision)
        {
            crab.nextDecision = now + Random.Range(1.2f, 3.6f);
            if (Random.value < .55f)
            {
                crab.sideways = Random.value < .5f ? -1f : 1f;
                crab.moveSpeed = Random.Range(.35f, .7f);
                crab.moveUntil = now + Random.Range(.5f, 1.4f);
                Vector3 toHome = crab.home - crab.position;
                toHome.y = 0f;
                if (toHome.magnitude > 3f) crab.sideways = Vector3.Dot(right, toHome) > 0f ? 1f : -1f;
            }
            else crab.heading += Random.Range(-35f, 35f);
        }

        bool moving = now < crab.moveUntil;
        if (moving)
        {
            Vector3 next = crab.position + right * (crab.sideways * crab.moveSpeed * dt);
            float g = FishingWaterSurface.GroundHeight(next);
            bool onSand = !float.IsNegativeInfinity(g) && !FishingWaterSurface.TrySample(next, out _, out _) &&
                          Mathf.Abs(g - crab.home.y) < 1.2f && Flat(next - crab.home) < 5f;
            if (onSand) crab.position = new Vector3(next.x, g, next.z);
            else { crab.moveUntil = now; crab.heading += 180f; }
        }
        float bob = moving ? Mathf.Abs(Mathf.Sin(now * 28f + crab.seed)) * .012f : 0f;
        float roll = moving ? Mathf.Sin(now * 28f + crab.seed) * 5f : 0f;
        crab.root.SetPositionAndRotation(crab.position + Vector3.up * bob, Quaternion.Euler(0f, crab.heading, roll));
    }

    // ---- Frogs: sit on the bank, hop, jump into the water when startled; swim with small kicks and drift ----

    void UpdateFrog(Creature frog, float now, float dt)
    {
        if (frog.hiddenUntil > now) return;
        if (frog.hiddenUntil > 0f && !frog.root.gameObject.activeSelf)
        {
            frog.hiddenUntil = 0f;
            frog.position = frog.home;
            frog.root.gameObject.SetActive(true);
        }
        Vector3 toPlayer = near.position - frog.position;
        toPlayer.y = 0f;
        float playerDistance = toPlayer.magnitude;

        if (Hop(frog, now)) return;

        if (frog.swimming)
        {
            if (!FishingWaterSurface.TrySample(frog.position, out float surface, out _))
            {
                frog.heading += 180f;
                frog.position = frog.home;
                return;
            }
            if (playerDistance < 2.6f)
            {
                // Dive: gone for a while, back near home.
                WaterRipples.Emit(new Vector3(frog.position.x, surface, frog.position.z), .45f);
                frog.hiddenUntil = now + Random.Range(6f, 12f);
                frog.root.gameObject.SetActive(false);
                return;
            }
            Vector3 forward = Quaternion.Euler(0f, frog.heading, 0f) * Vector3.forward;
            if (now >= frog.nextDecision)
            {
                frog.nextDecision = now + Random.Range(.8f, 1.8f);
                frog.moveUntil = now + .35f;
                frog.heading += Random.Range(-40f, 40f);
                Vector3 toHome = frog.home - frog.position;
                toHome.y = 0f;
                if (toHome.magnitude > 3.5f) frog.heading = Mathf.Atan2(toHome.x, toHome.z) * Mathf.Rad2Deg;
                if (playerDistance < 16f) WaterRipples.Emit(new Vector3(frog.position.x, surface, frog.position.z), .25f);
            }
            float kick = now < frog.moveUntil ? .8f : .08f;
            Vector3 drift = FishingWaterSurface.TrySampleCurrent(frog.position, out Vector3 current, out _) ? current * .25f : Vector3.zero;
            Vector3 next = frog.position + (forward * kick + drift) * dt;
            if (FishingWaterSurface.TrySample(next, out float nextSurface, out _)) { frog.position = next; surface = nextSurface; }
            else frog.heading += 150f;
            frog.position.y = surface - .035f;
            float legs = now < frog.moveUntil ? Mathf.Sin(now * 30f) * 6f : 0f;
            frog.root.SetPositionAndRotation(frog.position, Quaternion.Euler(legs, frog.heading, 0f));
            return;
        }

        // Sitting on the bank.
        if (playerDistance < 3f)
        {
            // Startled: leap into the nearest water, or away from the player if none is close.
            Vector3 target = frog.position - toPlayer.normalized * 1.2f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
                Vector3 q = frog.position + dir * 1.6f;
                if (FishingWaterSurface.TrySample(q, out float s, out FishingWaterType t) && t != FishingWaterType.Ocean)
                {
                    target = new Vector3(q.x, s - .035f, q.z);
                    frog.swimming = true;
                    frog.home = target;
                    break;
                }
            }
            if (!frog.swimming)
            {
                float g = FishingWaterSurface.GroundHeight(target);
                target.y = float.IsNegativeInfinity(g) ? frog.position.y : g;
            }
            BeginHop(frog, target, now);
            return;
        }
        if (now >= frog.nextDecision)
        {
            frog.nextDecision = now + Random.Range(3f, 8f);
            if (Random.value < .4f)
            {
                frog.heading += Random.Range(-60f, 60f);
                Vector3 dir = Quaternion.Euler(0f, frog.heading, 0f) * Vector3.forward;
                Vector3 target = frog.position + dir * Random.Range(.4f, .9f);
                float g = FishingWaterSurface.GroundHeight(target);
                if (!float.IsNegativeInfinity(g) && Flat(target - frog.home) < 2.5f && !FishingWaterSurface.TrySample(target, out _, out _))
                {
                    target.y = g;
                    BeginHop(frog, target, now);
                    return;
                }
            }
        }
        // Breathing: the throat swells now and then.
        float breath = 1f + Mathf.Max(0f, Mathf.Sin(now * 3f + frog.seed)) * .05f;
        frog.root.position = frog.position;
        frog.root.rotation = Quaternion.Euler(0f, frog.heading, 0f);
        frog.root.localScale = new Vector3(frog.root.localScale.x, frog.root.localScale.x * breath, frog.root.localScale.x);
    }

    /// <summary>The leap itself; false when it sits.</summary>
    bool Hop(Creature frog, float now)
    {
        if (frog.hopStart < 0f) return false;
        float t = Mathf.Clamp01((now - frog.hopStart) / frog.hopLength);
        Vector3 at = Vector3.Lerp(frog.hopFrom, frog.hopTo, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * .28f);
        frog.root.SetPositionAndRotation(at, Quaternion.Euler(-25f * Mathf.Sin(t * Mathf.PI), frog.heading, 0f));
        if (t >= 1f)
        {
            frog.hopStart = -1f;
            frog.position = frog.hopTo;
            if (frog.swimming)
            {
                WaterRipples.Emit(frog.hopTo, .55f);
                FarmActionEffects.Burst(FarmEffect.FishCast, frog.hopTo, sound: player != null && Flat(player.position - frog.hopTo) < 12f);
            }
        }
        return true;
    }

    static void BeginHop(Creature frog, Vector3 target, float now)
    {
        Vector3 dir = target - frog.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > .0001f) frog.heading = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        frog.hopFrom = frog.position;
        frog.hopTo = target;
        frog.hopStart = now;
        frog.hopLength = .38f + dir.magnitude * .08f;
        frog.root.localScale = Vector3.one * frog.root.localScale.x;
    }

    static void Sway(Decor decor, float now)
    {
        if (decor.kind == Kind.Reeds)
        {
            float x = Mathf.Sin(now * 1.3f + decor.seed) * 3.5f, z = Mathf.Sin(now * .9f + decor.seed * 1.7f) * 2.5f;
            decor.root.rotation = Quaternion.Euler(x, decor.yaw, z);
        }
        else
        {
            decor.root.SetPositionAndRotation(decor.position + Vector3.up * (Mathf.Sin(now * .8f + decor.seed) * .006f),
                Quaternion.Euler(0f, decor.yaw + Mathf.Sin(now * .2f + decor.seed) * 4f, 0f));
        }
    }

    // ---- Pools and low-poly models ----

    GameObject Take(Kind kind, int variant)
    {
        if (!pools.TryGetValue(kind, out Stack<GameObject> pool)) pools[kind] = pool = new Stack<GameObject>();
        GameObject go = pool.Count > 0 ? pool.Pop() : Make(kind);
        EnsureModels();
        var filter = go.GetComponent<MeshFilter>();
        switch (kind)
        {
            case Kind.Pads: filter.sharedMesh = padMeshes[variant % padMeshes.Length]; break;
            case Kind.Reeds: filter.sharedMesh = reedMeshes[variant % reedMeshes.Length]; break;
        }
        go.SetActive(true);
        return go;
    }

    void Give(Kind kind, GameObject go)
    {
        if (go == null) return;
        go.SetActive(false);
        counts[kind] = Mathf.Max(0, counts[kind] - 1);
        if (!pools.TryGetValue(kind, out Stack<GameObject> pool)) pools[kind] = pool = new Stack<GameObject>();
        pool.Push(go);
    }

    GameObject Make(Kind kind)
    {
        EnsureModels();
        var go = new GameObject(kind.ToString());
        go.transform.SetParent(transform, false);
        var filter = go.AddComponent<MeshFilter>();
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = kind == Kind.Reeds ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.receiveShadows = true;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        switch (kind)
        {
            case Kind.Crab: filter.sharedMesh = crabMesh; renderer.sharedMaterials = crabMaterials; break;
            case Kind.Frog: filter.sharedMesh = frogMesh; renderer.sharedMaterials = frogMaterials; break;
            case Kind.Pads: filter.sharedMesh = padMeshes[0]; renderer.sharedMaterials = padMaterials; break;
            default: filter.sharedMesh = reedMeshes[0]; renderer.sharedMaterials = reedMaterials; break;
        }
        return go;
    }

    void EnsureModels()
    {
        if (crabMesh != null) return;
        crabMaterials = new[]
        {
            LowPolyMeshBuilder.MakeMaterial("Crab Shell", new Color(.86f, .36f, .22f), .35f),
            LowPolyMeshBuilder.MakeMaterial("Crab Eye", new Color(.08f, .06f, .06f), .6f)
        };
        frogMaterials = new[]
        {
            LowPolyMeshBuilder.MakeMaterial("Frog Skin", new Color(.42f, .62f, .24f), .45f),
            LowPolyMeshBuilder.MakeMaterial("Frog Belly", new Color(.86f, .84f, .58f), .3f),
            LowPolyMeshBuilder.MakeMaterial("Frog Eye", new Color(.10f, .08f, .05f), .7f)
        };
        padMaterials = new[]
        {
            LowPolyMeshBuilder.MakeMaterial("Lily Pad", new Color(.26f, .50f, .22f), .35f, doubleSided: true),
            LowPolyMeshBuilder.MakeMaterial("Lily Flower", new Color(.98f, .74f, .82f), .2f, doubleSided: true),
            LowPolyMeshBuilder.MakeMaterial("Lily Heart", new Color(.98f, .84f, .30f), .2f)
        };
        reedMaterials = new[]
        {
            LowPolyMeshBuilder.MakeMaterial("Reed Blade", new Color(.44f, .58f, .26f), .1f, doubleSided: true),
            LowPolyMeshBuilder.MakeMaterial("Cattail", new Color(.42f, .27f, .16f), .1f)
        };
        crabMesh = BuildCrab();
        frogMesh = BuildFrog();
        padMeshes = new Mesh[4];
        reedMeshes = new Mesh[4];
        for (int i = 0; i < 4; i++)
        {
            padMeshes[i] = BuildPads(i);
            reedMeshes[i] = BuildReeds(i);
        }
    }

    static Mesh BuildCrab()
    {
        var b = new LowPolyMeshBuilder(2);
        // Shell, wider than long, a little domed.
        b.Ellipsoid(new Vector3(0f, .07f, 0f), new Vector3(.15f, .055f, .11f), Quaternion.identity, 8, 4);
        // Claws held forward.
        for (int side = -1; side <= 1; side += 2)
        {
            b.Limb(new Vector3(side * .11f, .07f, .06f), new Vector3(side * .17f, .08f, .15f), .025f);
            b.Ellipsoid(new Vector3(side * .17f, .085f, .19f), new Vector3(.045f, .03f, .055f), Quaternion.Euler(0f, side * 20f, 0f), 6, 3);
            // Three walking legs a side, bent down to the sand.
            for (int leg = 0; leg < 3; leg++)
            {
                float z = .04f - leg * .055f;
                Vector3 hip = new(side * .13f, .065f, z);
                Vector3 knee = new(side * .23f, .1f, z - .015f);
                Vector3 foot = new(side * .28f, 0f, z - .03f);
                b.Limb(hip, knee, .018f);
                b.Limb(knee, foot, .015f);
            }
            // Eyes on short stalks.
            b.Limb(new Vector3(side * .035f, .11f, .09f), new Vector3(side * .045f, .15f, .1f), .012f);
            b.Box(new Vector3(side * .045f, .155f, .1f), Vector3.one * .022f, Quaternion.identity, 1);
        }
        return b.Build("Crab (low poly)");
    }

    static Mesh BuildFrog()
    {
        var b = new LowPolyMeshBuilder(3);
        // Body leaning forward, head merged in front.
        b.Ellipsoid(new Vector3(0f, .05f, -.01f), new Vector3(.055f, .04f, .075f), Quaternion.Euler(-12f, 0f, 0f), 7, 4);
        b.Ellipsoid(new Vector3(0f, .065f, .06f), new Vector3(.048f, .03f, .04f), Quaternion.identity, 7, 3);
        b.Ellipsoid(new Vector3(0f, .03f, .02f), new Vector3(.042f, .02f, .05f), Quaternion.identity, 6, 3, 1);
        for (int side = -1; side <= 1; side += 2)
        {
            // Folded back legs and small front legs.
            b.Ellipsoid(new Vector3(side * .055f, .03f, -.045f), new Vector3(.025f, .022f, .05f), Quaternion.Euler(0f, side * 25f, 0f), 6, 3);
            b.Limb(new Vector3(side * .07f, .015f, -.08f), new Vector3(side * .05f, .005f, -.01f), .014f);
            b.Limb(new Vector3(side * .035f, .035f, .055f), new Vector3(side * .05f, .003f, .075f), .012f);
            // Bulging eyes.
            b.Ellipsoid(new Vector3(side * .028f, .093f, .07f), Vector3.one * .013f, Quaternion.identity, 6, 3, 2);
        }
        return b.Build("Frog (low poly)");
    }

    static Mesh BuildPads(int variant)
    {
        var b = new LowPolyMeshBuilder(3);
        var random = new System.Random(101 + variant * 37);
        float R() => (float)random.NextDouble();
        int count = 3 + variant % 3;
        b.FlatFacing(Vector3.up);
        for (int i = 0; i < count; i++)
        {
            float angle = R() * Mathf.PI * 2f, distance = i == 0 ? 0f : .25f + R() * .45f;
            Vector3 centre = new(Mathf.Cos(angle) * distance, .002f * i, Mathf.Sin(angle) * distance);
            float radius = .16f + R() * .14f, notch = R() * 360f;
            const int segments = 11;
            for (int s = 0; s < segments; s++)
            {
                // A wedge cut out of each pad, like a real lily leaf.
                float a0 = notch + 30f + s * (330f / segments), a1 = notch + 30f + (s + 1) * (330f / segments);
                Vector3 p0 = centre + Quaternion.Euler(0f, a0, 0f) * Vector3.forward * radius;
                Vector3 p1 = centre + Quaternion.Euler(0f, a1, 0f) * Vector3.forward * radius;
                b.Triangle(centre, p0, p1, 0);
            }
        }
        b.FlatFacing(null);
        if (variant % 2 == 0)
        {
            // One water lily on the cluster.
            Vector3 flower = new(.05f, .03f, .04f);
            for (int petal = 0; petal < 7; petal++)
            {
                Quaternion turn = Quaternion.Euler(0f, petal * (360f / 7f), 0f);
                Vector3 tip = flower + turn * new Vector3(0f, .055f, .07f);
                Vector3 l = flower + turn * new Vector3(-.025f, 0f, .02f), r = flower + turn * new Vector3(.025f, 0f, .02f);
                b.Triangle(l, tip, r, 1);
            }
            b.Ellipsoid(flower + Vector3.up * .02f, new Vector3(.02f, .015f, .02f), Quaternion.identity, 6, 3, 2);
        }
        return b.Build($"Lily pads {variant}");
    }

    static Mesh BuildReeds(int variant)
    {
        var b = new LowPolyMeshBuilder(2);
        var random = new System.Random(733 + variant * 53);
        float R() => (float)random.NextDouble();
        int blades = 9 + variant * 2;
        for (int i = 0; i < blades; i++)
        {
            float angle = R() * 360f, distance = R() * .35f;
            Vector3 root = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * distance;
            float height = .7f + R() * .8f, width = .035f + R() * .02f;
            Vector3 lean = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward * (R() * .25f);
            Vector3 across = Quaternion.Euler(0f, R() * 180f, 0f) * Vector3.right * width;
            Vector3 mid = root + Vector3.up * height * .55f + lean * .4f;
            Vector3 tip = root + Vector3.up * height + lean;
            b.FlatFacing(Vector3.Cross(across, Vector3.up));
            b.Quad(root - across, root + across, mid + across * .7f, mid - across * .7f, 0);
            b.Triangle(mid - across * .7f, mid + across * .7f, tip, 0);
            b.FlatFacing(null);
            if (i % 4 == 0)
            {
                // Cattail head on a stiff stem.
                Vector3 stemTop = root + Vector3.up * (height + .15f) + lean * .6f;
                b.Limb(root, stemTop, .012f, 0);
                b.Ellipsoid(stemTop + Vector3.down * .08f, new Vector3(.022f, .075f, .022f), Quaternion.identity, 6, 3, 1);
            }
        }
        return b.Build($"Reeds {variant}");
    }

    // ---- Helpers ----

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    static long Key(int x, int z) => ((long)x << 32) | (uint)z;
    static float Unit(uint hash, int shift) => ((hash >> shift) & 0xFF) / 255f;

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 92837111u ^ (uint)z * 689287499u ^ 0x5F356495u;
            h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
            return h;
        }
    }
}
