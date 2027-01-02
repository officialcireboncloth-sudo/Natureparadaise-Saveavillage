using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dangerous animals on Pulau C, made near the player only (no scene edits):
/// - Wild boars (babi hutan) roam the forest. When the player comes close a red "!" pops up over the boar, it scrapes
///   the ground for a moment, then charges in a straight line. Running away or stepping aside during the warning
///   avoids it; a hit costs HP and knocks the player back. After a charge the boar rests, and gives up when the player
///   is far away.
/// - Crocodiles (buaya) lie hidden in the swamp and the rivers with only their eyes above the water. When the player
///   walks near the water's edge a "!" appears, the crocodile rises, then lunges with its jaws open and snaps; then it
///   slides back and hides again.
/// Every animal has a level (1..15) that sets its size, HP, damage, speed and cunning. A boar: up to 4 it runs away when
/// badly hurt, from 4 it keeps after the player, from 6 it aims ahead and steers its charge, from 8 it charges again and
/// again; the strongest hunt for over a hundred metres. A crocodile: from 7 it bites twice, from 8 it comes after the
/// player on land. A dog that guards the player (PersonalAnimal.Guard.cs) can draw them away.
/// They can be hunted (<see cref="Quarry"/>). The animals are rigged at runtime by <see cref="ProceduralRig"/>.
/// </summary>
public sealed partial class HostileWildlife : MonoBehaviour
{
    const float Cell = 22f, ShowRadius = 70f, HideRadius = 88f;
    const int MaxBoars = 4, MaxCrocodiles = 6;
    const float BoarDamage = 15f, CrocodileDamage = 25f;
    // When the player rides a horse the animal hits the horse instead: its love (heart points, 0..1000) drops.
    const int BoarHorseLove = 30, CrocodileHorseLove = 60;
    const float HiddenSink = .3f;

    enum Species { Boar, Crocodile }
    enum State { Idle, Walk, Alert, Attack, Recover, Return, Hidden, Bask, Flee, Chase }

    sealed class Animal
    {
        public Species species;
        public Transform root;
        public ProceduralRig rig;
        public TextMeshPro mark;
        public Vector3 home, position, target, attackDirection;
        public float heading, scale, stateSince, gait, nextThink, seed, cooldownUntil, surface, slope;
        public State state;
        public bool hitDone, basker;
        public Quarry quarry;
        public float diveUntil, seenHurt, chaseUntil;
        public int charges;
        // Shown for the owner's game (HostileWildlife.Share.cs).
        public Vector3 told;
        public float toldHeading, pace;
        public float Skill => Quarry.SkillOf(quarry.Level);
        public bool JustHurt { get { if (quarry.HurtAt <= seenHurt) return false; seenHurt = quarry.HurtAt; return true; } }
        public bool Provoked => Time.time - quarry.HurtAt < 12f;
        public long cell;
    }

    static HostileWildlife instance;
    readonly List<Animal> animals = new();
    readonly HashSet<long> occupied = new();
    // Cells already looked at while the player stays around: each is tested once, not every second.
    readonly HashSet<long> examined = new();
    readonly Stack<Animal>[] pools = { new(), new() };
    readonly Collider[] overlap = new Collider[6];
    WetlandCatalog catalog;
    // self: the player of this game. player: whoever the animal being moved has to do with, which can be a guest.
    Transform self, player;
    PlayerStatusSystem ownStatus;
    CharacterController playerBody;
    PlayerController ownWalker;
    PlayerStatusSystem status => player == self ? ownStatus : null;
    PlayerController walker => player == self ? ownWalker : null;
    int world;
    Camera view;
    Vector3 knockback;
    float knockbackUntil, nextScan;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Hostile Wildlife");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HostileWildlife>();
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
            ownWalker = controller;
            ownStatus = controller.GetComponent<PlayerStatusSystem>();
            playerBody = controller.GetComponent<CharacterController>();
        }
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (view == null) view = Camera.main;
        if (world != WildShare.World) { Quarry.Marking = world == 0 && WildShare.World == 1; ClearAll(); Quarry.Marking = true; world = WildShare.World; }
        if (WildShare.Following) { player = self; ShowOwners(Time.time, Time.deltaTime); ApplyKnockback(Time.deltaTime); return; }
        var people = WildShare.Gather(self, inside);
        if (people.Count == 0) { if (animals.Count > 0) ClearAll(); return; }

        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 1f;
            Despawn();
            foreach (Transform one in people) Spawn(one.position);
        }
        float now = Time.time, dt = Time.deltaTime;
        for (int i = animals.Count - 1; i >= 0; i--)
        {
            Animal a = animals[i];
            player = WildShare.Nearest(a.position, player);
            if (a.quarry.Dead)
            {
                if (a.mark.gameObject.activeSelf) a.mark.gameObject.SetActive(false);
                if (a.quarry.Carcass(player)) continue;
                occupied.Remove(a.cell);
                Give(a);
                animals.RemoveAt(i);
                continue;
            }
            if (a.quarry.Gone)
            {
                occupied.Remove(a.cell);
                Give(a);
                animals.RemoveAt(i);
                continue;
            }
            if (a.quarry.Weak) { LieDown(a, now, dt); UpdateMark(a, now); continue; }
            if (a.quarry.Rose()) { a.cooldownUntil = now + 14f; Enter(a, a.species == Species.Boar ? State.Flee : State.Return, now); }
            if (a.species == Species.Boar) UpdateBoar(a, now, dt);
            else UpdateCrocodile(a, now, dt);
            a.quarry.Roused = a.state is State.Alert or State.Attack or State.Recover or State.Chase;
            UpdateMark(a, now);
        }
        ApplyKnockback(dt);
    }

    // ---- Spawning ----

    void Spawn(Vector3 centre)
    {
        int cx = Mathf.FloorToInt(centre.x / Cell), cz = Mathf.FloorToInt(centre.z / Cell);
        int reach = Mathf.CeilToInt(ShowRadius / Cell);
        int boars = 0, crocs = 0;
        foreach (Animal a in animals) if (Flat(a.position - centre) > HideRadius) continue; else if (a.species == Species.Boar) boars++; else crocs++;
        if (boars >= MaxBoars && crocs >= MaxCrocodiles) return;
        for (int x = cx - reach; x <= cx + reach; x++)
            for (int z = cz - reach; z <= cz + reach; z++)
            {
                long key = ((long)x << 32) | (uint)z;
                if (occupied.Contains(key) || examined.Contains(key) || Quarry.HuntedToday(0, key)) continue;
                Vector3 cellCentre = new((x + .5f) * Cell, 0f, (z + .5f) * Cell);
                float d = Flat(cellCentre - centre);
                // Never pop in right next to the player.
                if (d > ShowRadius || WildShare.NearestDistance(cellCentre) < 26f) continue;
                // Remember the cell only when no cap could have hidden an animal there.
                if (boars < MaxBoars && crocs < MaxCrocodiles) examined.Add(key);
                uint h = Hash(x, z);
                Vector3 p = new((x + .2f + Unit(h, 0) * .6f) * Cell, 0f, (z + .2f + Unit(h, 8) * .6f) * Cell);
                bool wild = OnWildIsland(p);
                float ground = FishingWaterSurface.GroundHeight(p);
                if (float.IsNegativeInfinity(ground)) continue;
                bool water = FishingWaterSurface.TrySample(p, out float surface, out FishingWaterType type);
                if (water)
                {
                    // Crocodiles live in the swamp and the lakes on every island, and in the rivers of the wild island.
                    if (crocs >= MaxCrocodiles || catalog.crocodile == null || type == FishingWaterType.Ocean) continue;
                    bool swamp = WetlandDecor.InSwamp(p);
                    float chance = swamp ? .6f : type == FishingWaterType.River ? (wild ? .22f : 0f) : .3f;
                    if (Unit(h, 16) >= chance || surface - ground < .45f || NearFishingSpot(p)) continue;
                    if (FishingWaterSurface.TrySampleCurrent(p, out Vector3 current, out _) && current.magnitude > 1.2f) continue;
                    occupied.Add(key);
                    animals.Add(Make(Species.Crocodile, new Vector3(p.x, surface, p.z), h, key, surface));
                    crocs++;
                }
                else if (Unit(h, 24) < .35f && crocs < MaxCrocodiles && catalog.crocodile != null
                         && BankOfFreshWater(p, wild, out Vector3 bank, out Vector3 waterSide)
                         && !NearFishingSpot(bank) && !Blocked(bank))
                {
                    // Some crocodiles bask on the bank, mouth shut, tail to the water so they can slide back in.
                    occupied.Add(key);
                    Animal a = Make(Species.Crocodile, bank, h, key, 0f);
                    Vector3 face = waterSide - bank;
                    a.heading = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg + 180f + (Unit(h, 4) - .5f) * 60f;
                    a.state = State.Bask;
                    a.basker = true;
                    animals.Add(a);
                    crocs++;
                }
                else
                {
                    if (!wild || boars >= MaxBoars || catalog.boar == null || Unit(h, 16) > .12f) continue;
                    if (NearWater(p, 5f) || Blocked(new Vector3(p.x, ground, p.z))) continue;
                    occupied.Add(key);
                    animals.Add(Make(Species.Boar, new Vector3(p.x, ground, p.z), h, key, 0f));
                    boars++;
                }
            }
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

    // The forest island; the village and farm islands stay safe.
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

    /// <summary>
    /// A dry, fairly flat spot near p (within the cell) right next to swamp, lake or (wild island) river water,
    /// and the water point beside it.
    /// </summary>
    static bool BankOfFreshWater(Vector3 p, bool wild, out Vector3 bank, out Vector3 water)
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
                    if (type == FishingWaterType.River && !wild && !WetlandDecor.InSwamp(w)) continue;
                    if (g - s > .9f || s - FishingWaterSurface.GroundHeight(w) < .4f) continue;
                    bank = new Vector3(q.x, g, q.z);
                    water = new Vector3(w.x, s, w.z);
                    return true;
                }
            }
        return false;
    }

    // Fishing piers and docks stay calm: no crocodile within reach of them.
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
            if (Flat(s - p) < 18f) return true;
        return false;
    }

    static bool NearWater(Vector3 p, float radius)
    {
        for (int i = 0; i < 8; i++)
            if (FishingWaterSurface.TrySample(p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * radius, out _, out _)) return true;
        return FishingWaterSurface.TrySample(p, out _, out _);
    }

    bool Blocked(Vector3 at)
    {
        int hits = Physics.OverlapSphereNonAlloc(at + Vector3.up * .7f, .8f, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
            if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) && !overlap[i].transform.IsChildOf(self)) return true;
        return false;
    }

    Animal Make(Species species, Vector3 at, uint h, long key, float surface)
    {
        Animal a = pools[(int)species].Count > 0 ? pools[(int)species].Pop() : Create(species);
        a.cell = key;
        a.home = a.position = a.target = at;
        a.surface = surface;
        a.heading = Unit(h, 6) * 360f;
        a.seed = Unit(h, 10) * 10f;
        a.scale = species == Species.Boar ? Mathf.Lerp(.85f, 1.05f, Unit(h, 14)) : Mathf.Lerp(.7f, .85f, Unit(h, 14));
        a.state = species == Species.Boar ? State.Idle : State.Hidden;
        a.stateSince = Time.time;
        a.nextThink = Time.time + Random.Range(1f, 4f);
        a.cooldownUntil = 0f;
        a.basker = false;
        a.root.gameObject.SetActive(true);
        a.mark.gameObject.SetActive(false);
        a.diveUntil = 0f;
        a.seenHurt = -100f;
        a.charges = 0;
        a.chaseUntil = 0f;
        int level = debugLevel > 0 ? debugLevel : Quarry.LevelAt(at, Unit(h, 20));
        a.scale *= Quarry.SizeOf(level);
        a.root.localScale = Vector3.one * a.scale;
        Begin(a, level);
        Place(a);
        return a;
    }

    static void Begin(Animal a, int level)
    {
        float length = a.rig != null ? a.rig.Length : 1.4f, height = a.rig != null ? a.rig.Height : .8f;
        if (a.species == Species.Boar) a.quarry.Begin("Babi Hutan", level, 42f, length, height, 2, 1, 1, WildKind.Boar);
        else a.quarry.Begin("Buaya", level, 44f, length, height, 1, 2, 1, WildKind.Crocodile);
    }

    Animal Create(Species species)
    {
        GameObject prefab = species == Species.Boar ? catalog.boar : catalog.crocodile;
        var root = new GameObject(species == Species.Boar ? "Babi Hutan" : "Buaya").transform;
        root.SetParent(transform, false);
        GameObject model = Instantiate(prefab, root);
        model.name = prefab.name;
        var rig = ProceduralRig.Build(model, species == Species.Boar ? ProceduralRig.Kind.Boar : ProceduralRig.Kind.Crocodile);
        // The model's body lies along X; turn it so the head points along the root's +Z.
        if (rig != null) model.transform.localRotation = Quaternion.Euler(0f, rig.HeadSign > 0f ? -90f : 90f, 0f);
        return new Animal { species = species, root = root, rig = rig, mark = MakeMark(root), quarry = new Quarry(root) };
    }

    static TextMeshPro MakeMark(Transform parent)
    {
        var go = new GameObject("Alert !");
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
        if (a.quarry.Dead || a.quarry.Gone) Quarry.MarkHunted(0, a.cell);
        a.quarry.End();
        a.root.gameObject.SetActive(false);
        pools[(int)a.species].Push(a);
    }

    // No strength left: down where it is, breathing hard, until the player decides or it gets up again.
    void LieDown(Animal a, float now, float dt)
    {
        bool boar = a.species == Species.Boar;
        State still = boar ? State.Idle : a.basker ? State.Bask : State.Return;
        if (a.state != still) Enter(a, still, now);
        a.stateSince = now;
        a.seenHurt = a.quarry.HurtAt;
        a.quarry.Roused = false;
        a.quarry.Cover = 1f;
        if (a.rig != null) { a.rig.Paw = 0f; a.rig.Kneel = 1f; }
        a.rig?.Pose(a.gait, 0f, boar ? 24f + Mathf.Sin(now * 3.4f) * 4f : 0f, 0f, boar ? 0f : .12f + Mathf.Sin(now * 2.6f) * .06f, Mathf.Sin(now * .8f + a.seed) * .15f, now * .9f + a.seed);
        if (boar) Place(a); else Float(a, 0f);
    }

    // ---- Wild boar ----

    void UpdateBoar(Animal a, float now, float dt)
    {
        // The player, or the dog that is barking at it.
        bool dog = a.quarry.Lured;
        Vector3 prey = a.quarry.Prey(player), toPlayer = prey - a.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        // An arrow from afar gives the hunter away.
        bool angry = a.Provoked;
        float skill = a.Skill;
        bool available = dog || PlayerAvailable();
        bool canHunt = available && distance < (angry ? Mathf.Lerp(34f, 50f, skill) : Mathf.Lerp(8f, 16f, skill)) && Flat(prey - a.home) < (angry ? Mathf.Lerp(45f, 90f, skill) : Mathf.Lerp(26f, 50f, skill)) && (angry || now >= a.cooldownUntil);
        // Once it is after somebody it does not let go so soon.
        bool keepsOn = available && a.quarry.Level >= 4 && now < a.chaseUntil && distance < Mathf.Lerp(18f, 50f, skill) && Flat(prey - a.home) < Mathf.Lerp(32f, 150f, skill);
        if (a.JustHurt)
        {
            HuntSounds.Play("Hewan/Babi Hutan Jerit", a.position, .55f);
            a.chaseUntil = now + Mathf.Lerp(6f, 45f, skill);
            if (a.state != State.Flee && a.quarry.Level <= 4 && a.quarry.Share < .35f) Enter(a, State.Flee, now);
        }
        float stride = 0f, headPitch = 0f;
        float t = now - a.stateSince;

        if (a.rig != null) a.rig.Paw = a.rig.Kneel = 0f;
        switch (a.state)
        {
            case State.Idle:
            case State.Walk:
                if (canHunt)
                {
                    a.chaseUntil = now + Mathf.Lerp(5f, 45f, skill);
                    Enter(a, distance > ChargeFrom && a.quarry.Level >= 4 ? State.Chase : State.Alert, now);
                    break;
                }
                if (now >= a.nextThink)
                {
                    a.nextThink = now + Random.Range(3f, 7f);
                    if (Random.value < .55f)
                    {
                        Vector2 r = Random.insideUnitCircle * 9f;
                        a.target = a.home + new Vector3(r.x, 0f, r.y);
                        Enter(a, State.Walk, now);
                    }
                    else Enter(a, State.Idle, now);
                }
                if (a.state == State.Walk && !MoveTowards(a, a.target, 1.1f, dt)) Enter(a, State.Idle, now);
                stride = a.state == State.Walk ? .45f : 0f;
                // Grazing: snout down to the ground now and then.
                headPitch = a.state == State.Idle ? 18f + Mathf.Sin(now * .7f + a.seed) * 14f : 4f;
                break;

            case State.Alert:
                // Face the player, scrape the ground with a front hoof, then go.
                Turn(a, toPlayer, 420f, dt);
                headPitch = 15f + Mathf.Sin(t * 7f) * 5f;
                if (a.rig != null) a.rig.Paw = 1f;
                if (t > Mathf.Lerp(1.15f, .5f, skill) * (a.charges > 0 ? .55f : 1f))
                {
                    // The cunning ones charge at where the player will be.
                    Vector3 ahead = a.quarry.Level >= 6 && !dog && walker != null ? walker.PlanarVelocity * (distance / BoarSpeed(skill) * .8f) : Vector3.zero;
                    ahead.y = 0f;
                    a.attackDirection = (toPlayer + ahead).sqrMagnitude > .01f ? (toPlayer + ahead).normalized : Forward(a);
                    a.hitDone = false;
                    Enter(a, State.Attack, now);
                }
                break;

            case State.Chase:
                // At a run behind the player, round trees, until it is close enough for the next charge.
                stride = .85f;
                headPitch = 6f;
                if (!keepsOn) { a.charges = 0; a.cooldownUntil = now + 7f; Enter(a, State.Return, now); break; }
                if (distance < ChargeFrom) { Enter(a, State.Alert, now); break; }
                Turn(a, toPlayer, 200f, dt);
                float pace = Mathf.Lerp(2.4f, 5f, skill) * Mathf.SmoothStep(.4f, 1f, t / .5f);
                if (!MoveTowards(a, prey, pace, dt) && !Sidestep(a, toPlayer / Mathf.Max(.1f, distance), pace, dt)) { stride = 0f; if (t > 3f) { a.cooldownUntil = now + 7f; Enter(a, State.Return, now); } }
                break;

            case State.Attack:
                // Straight charge: a young boar does not turn at all, so stepping aside works; a strong one steers a little.
                if (a.quarry.Level >= 6 && t < .7f && Vector3.Dot(toPlayer, a.attackDirection) > 0f)
                    a.attackDirection = Vector3.RotateTowards(a.attackDirection, toPlayer.normalized, 60f * skill * Mathf.Deg2Rad * dt, 0f);
                a.heading = Mathf.Atan2(a.attackDirection.x, a.attackDirection.z) * Mathf.Rad2Deg;
                stride = 1f;
                headPitch = 14f;
                // Pushes off instead of being at full speed at once.
                bool moved = Step(a, a.attackDirection * (BoarSpeed(skill) * Mathf.SmoothStep(.35f, 1.08f, t / .3f) * dt));
                Vector3 snout = a.position + Forward(a) * (.75f * a.scale);
                if (!a.hitDone && available && Flat(prey - snout) < (dog ? 1f : HitReach(1f)))
                {
                    a.hitDone = true;
                    float blow = BoarDamage * (.8f + 1.4f * skill);
                    if (dog) a.quarry.Decoy.TakeBite(blow, a.position);
                    else Hurt(blow, BoarHorseLove, a.attackDirection, "Diseruduk babi hutan!", "diseruduk babi hutan");
                }
                if (!moved || a.hitDone || t > (distance > 12f ? 2.6f : 1.45f)) Enter(a, State.Recover, now);
                break;

            case State.Recover:
                // Out of breath for a moment; then hunt again, or give up when the player got away.
                headPitch = 10f + Mathf.Sin(t * 9f) * 3f;
                // It cannot stop on the spot.
                if (!a.hitDone && t < .4f) { stride = .7f * (1f - t / .4f); Step(a, a.attackDirection * (BoarSpeed(skill) * .7f * (1f - t / .4f) * dt)); }
                // A hit satisfies it for a moment: time to get up and away.
                if (a.quarry.Level >= 8 && !a.hitDone && a.charges < (a.quarry.Level >= 12 ? 2 : 1) && t > .45f && canHunt && distance < 12f) { a.charges++; Enter(a, State.Alert, now); break; }
                if (t > Mathf.Lerp(2.6f, a.hitDone ? 2f : 1f, skill))
                {
                    a.charges = 0;
                    if (keepsOn) { Enter(a, distance > ChargeFrom ? State.Chase : State.Alert, now); break; }
                    a.cooldownUntil = distance > 12f ? now + 6f : 0f;
                    Enter(a, Flat(a.position - a.home) > 14f ? State.Return : State.Idle, now);
                }
                break;

            case State.Flee:
                // Badly hurt and not brave: away, limping a little.
                stride = .85f;
                headPitch = -4f;
                Vector3 off = distance > .1f ? -toPlayer / distance : Forward(a);
                if (!MoveTowards(a, a.position + off * 4f, 4.2f, dt) && !Sidestep(a, off, 4.2f, dt) && t > 1.5f || t > 7f || distance > 32f)
                {
                    a.home = a.position;
                    a.cooldownUntil = now + 14f;
                    Enter(a, State.Idle, now);
                }
                break;

            case State.Return:
                if (canHunt && (distance < 6f || angry)) { Enter(a, State.Alert, now); break; }
                stride = .5f;
                if (!MoveTowards(a, a.home, 1.4f, dt)) Enter(a, State.Idle, now);
                break;
        }
        a.gait += dt * (2f + stride * 13f);
        a.rig?.Pose(a.gait, stride, headPitch, 0f, 0f, Mathf.Sin(now * 5f + a.seed) * .4f, now * .4f + a.seed);
        Place(a);
    }

    const float ChargeFrom = 8f;
    static float BoarSpeed(float skill) => Mathf.Lerp(5.2f, 8f, skill);

    // Something in the way while running off: the first open line to either side.
    bool Sidestep(Animal a, Vector3 way, float speed, float dt)
    {
        for (int turn = 35; turn <= 105; turn += 35)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 dir = Quaternion.Euler(0f, turn * side, 0f) * way;
                if (!Step(a, dir * (speed * dt))) continue;
                Turn(a, dir, 400f, dt);
                return true;
            }
        return false;
    }

    // ---- Crocodile ----

    void UpdateCrocodile(Animal a, float now, float dt)
    {
        Vector3 head = a.position + Forward(a) * (1.4f * a.scale);
        bool dog = a.quarry.Lured, available = dog || PlayerAvailable();
        Vector3 prey = a.quarry.Prey(player), toPlayer = prey - head;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        float t = now - a.stateSince;
        float jaw = 0f, stride = 0f, tail = Mathf.Sin(now * .9f + a.seed) * .35f;
        float sink = 0f, skill = a.Skill, reach = Mathf.Lerp(3f, 4.9f, skill);
        // Hit from out of reach: it goes under for a while, where no arrow gets to it.
        if (a.JustHurt && a.state is State.Hidden or State.Bask && distance > reach + 1.5f)
        {
            if (!a.basker) a.diveUntil = now + 6f;
            WaterRipples.Emit(new Vector3(a.position.x, a.surface, a.position.z), 1f);
        }
        bool under = now < a.diveUntil && a.state == State.Hidden;
        a.quarry.Cover = under ? 0f : a.state == State.Hidden ? .6f : 1f;

        switch (a.state)
        {
            case State.Hidden:
                // Only the eyes and the ridge of the back show above the water; drifting slowly near home.
                sink = under ? 1.1f : HiddenSink;
                if (!under && available && distance < reach + .9f && now >= a.cooldownUntil && OnWaterOrBank(prey))
                {
                    a.charges = 0;
                    Enter(a, State.Alert, now);
                    WaterRipples.Emit(new Vector3(a.position.x, a.surface, a.position.z), .9f);
                    break;
                }
                if (now >= a.nextThink)
                {
                    a.nextThink = now + Random.Range(5f, 10f);
                    Vector2 r = Random.insideUnitCircle * 2.5f;
                    Vector3 drift = a.home + new Vector3(r.x, 0f, r.y);
                    if (FishingWaterSurface.TrySample(drift, out _, out _)) a.target = drift;
                }
                MoveTowards(a, a.target, .25f, dt);
                break;

            case State.Bask:
                // Lying still on the bank, mouth shut; strikes when the player walks too close.
                tail = Mathf.Sin(now * .5f + a.seed) * .15f;
                if (available && distance < (a.Provoked ? reach + 3f : reach + 1.4f) && now >= a.cooldownUntil) { a.charges = 0; Enter(a, State.Alert, now); }
                break;

            case State.Chase:
                // Up the bank and after the player for a few metres, low and fast.
                stride = 1f;
                tail = Mathf.Sin(now * 13f) * .8f;
                jaw = .15f;
                if (distance < reach * .75f) { Enter(a, State.Alert, now); break; }
                Turn(a, toPlayer, 200f, dt);
                if (!available || t > Mathf.Lerp(2f, 6f, skill) || distance > Mathf.Lerp(6f, 12f, skill) || !MoveTowards(a, prey, Mathf.Lerp(2.2f, 4.4f, skill), dt)) Enter(a, State.Return, now);
                break;

            case State.Alert:
                // Rises from the water, turning to the player.
                sink = Mathf.Lerp(a.basker ? 0f : HiddenSink, .12f, Mathf.Clamp01(t / .5f));
                Turn(a, toPlayer, 260f, dt);
                // The mouth only starts to open once it is about to bite.
                jaw = Mathf.Clamp01((t - .5f) / .3f) * .45f;
                tail = Mathf.Sin(t * 14f) * .8f;
                if (t > Mathf.Lerp(.95f, .45f, skill))
                {
                    a.attackDirection = toPlayer.sqrMagnitude > .01f ? toPlayer.normalized : Forward(a);
                    a.target = a.position + a.attackDirection * Mathf.Min(reach, distance + .6f);
                    a.hitDone = false;
                    Enter(a, State.Attack, now);
                }
                break;

            case State.Attack:
                // Lunge with the jaws wide open, snap shut at the end.
                float k = Mathf.Clamp01(t / .42f);
                sink = Mathf.Lerp(.12f, 0f, k);
                stride = 1f;
                tail = Mathf.Sin(t * 30f);
                jaw = k < .3f ? Mathf.Lerp(.45f, 1f, k / .3f) : k < .75f ? 1f : Mathf.Clamp01(1f - (k - .75f) / .1f);
                Vector3 next = Vector3.Lerp(a.position, a.target, Mathf.Clamp01(dt * 9f));
                Step(a, next - a.position);
                if (!a.hitDone && k > .75f)
                {
                    a.hitDone = true;
                    HuntSounds.Play("Hewan/Buaya Gigit", a.position, .65f);
                    if (available && Flat(prey - (a.position + Forward(a) * (1.4f * a.scale))) < (dog ? 1.5f : HitReach(1.5f)))
                    {
                        float bite = CrocodileDamage * (.7f + .9f * skill);
                        if (dog) a.quarry.Decoy.TakeBite(bite, a.position);
                        else Hurt(bite, CrocodileHorseLove, a.attackDirection, "Digigit buaya!", "diterkam buaya");
                    }
                }
                if (t <= .6f) break;
                // The old ones are not content with one snap.
                bool again = a.quarry.Level >= 7 && a.charges < (a.quarry.Level >= 12 ? 2 : 1) && available;
                if (again) a.charges++;
                Enter(a, again && distance < reach ? State.Alert : again && a.quarry.Level >= 8 && distance < 9f ? State.Chase : State.Return, now);
                break;

            case State.Return:
                // Slide back into the water and hide again.
                stride = .6f;
                tail = Mathf.Sin(now * 8f) * .6f;
                sink = Mathf.Lerp(0f, a.basker ? 0f : HiddenSink, Mathf.Clamp01(t / 1.4f));
                bool moving = MoveTowards(a, a.home, 2.2f, dt, backwards: true);
                if (!moving && t > 1.4f)
                {
                    a.cooldownUntil = now + Mathf.Lerp(7f, 4f, skill);
                    Enter(a, a.basker ? State.Bask : State.Hidden, now);
                    if (!a.basker) WaterRipples.Emit(new Vector3(a.position.x, a.surface, a.position.z), .7f);
                }
                break;
        }
        if (DebugJaw >= 0f) { jaw = DebugJaw; sink = 0f; }
        a.gait += dt * (1.5f + stride * 10f);
        a.rig?.Pose(a.gait, stride * .6f, -jaw * 6f, 0f, jaw, tail, now * .3f + a.seed);

        Float(a, sink);
    }

    void Float(Animal a, float sink)
    {
        // In the water it floats at the surface (sunk to hide); on the bank it walks on the ground.
        float ground = FishingWaterSurface.GroundHeight(a.position);
        bool inWater = FishingWaterSurface.TrySample(a.position, out float surface, out _);
        if (inWater) a.surface = surface;
        float bodyTop = (a.rig != null ? a.rig.Height : .8f) * a.scale;
        float y = inWater ? Mathf.Max(ground, surface - bodyTop * .55f - sink * bodyTop) : ground;
        a.root.SetPositionAndRotation(new Vector3(a.position.x, y, a.position.z), Quaternion.Euler(0f, a.heading, 0f));
    }

    bool OnWaterOrBank(Vector3 p) => FishingWaterSurface.TrySample(p, out _, out _) || NearWater(p, 2.2f);

    // ---- Shared movement ----

    static void Enter(Animal a, State state, float now)
    {
        a.state = state;
        a.stateSince = now;
        // It is heard before it comes: the boar grunts, the crocodile hisses and bursts out of the water.
        if (a.species == Species.Boar) { if (state == State.Alert) HuntSounds.Play("Hewan/Babi Hutan", a.position, .6f); }
        else if (state == State.Alert) HuntSounds.Play("Hewan/Buaya Desis", a.position, .6f);
        else if (state == State.Attack) HuntSounds.Play("Hewan/Buaya Ciprat", a.position, .55f);
    }

    static Vector3 Forward(Animal a) => Quaternion.Euler(0f, a.heading, 0f) * Vector3.forward;

    static void Turn(Animal a, Vector3 direction, float degreesPerSecond, float dt)
    {
        if (direction.sqrMagnitude < .0001f) return;
        float want = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        a.heading = Mathf.MoveTowardsAngle(a.heading, want, degreesPerSecond * dt);
    }

    bool MoveTowards(Animal a, Vector3 goal, float speed, float dt, bool backwards = false)
    {
        Vector3 to = goal - a.position;
        to.y = 0f;
        if (to.magnitude < .25f) return false;
        if (!backwards) Turn(a, to, 140f, dt);
        Vector3 dir = backwards ? to.normalized : Forward(a);
        return Step(a, dir * Mathf.Min(speed * dt, to.magnitude));
    }

    /// <summary>Moves on the ground; boars stop at water and obstacles, crocodiles may cross the water edge.</summary>
    bool Step(Animal a, Vector3 delta)
    {
        delta.y = 0f;
        if (delta.sqrMagnitude < 1e-8f) return false;
        Vector3 next = a.position + delta;
        float ground = FishingWaterSurface.GroundHeight(next);
        if (float.IsNegativeInfinity(ground)) return false;
        if (a.species == Species.Boar)
        {
            if (FishingWaterSurface.TrySample(next, out _, out _)) return false;
            if (Mathf.Abs(ground - a.position.y) > .6f) return false;
            Vector3 probe = next + delta.normalized * .6f * a.scale + Vector3.up * .5f;
            int hits = Physics.OverlapSphereNonAlloc(probe, .35f, overlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) && !overlap[i].transform.IsChildOf(self)) return false;
        }
        // Only the big ones leave their water, and not far; the way home is always open.
        else if (Flat(next - a.home) > (a.quarry.Level >= 8 ? Mathf.Lerp(8f, 15f, a.Skill) : 5.5f) && Flat(next - a.home) > Flat(a.position - a.home)) return false;
        a.position = new Vector3(next.x, ground, next.z);
        return true;
    }

    void Place(Animal a)
    {
        if (a.species != Species.Boar) return;
        // Follow the slope a little so the boar does not float on hillsides.
        Vector3 f = Forward(a) * .6f;
        float front = FishingWaterSurface.GroundHeight(a.position + f), back = FishingWaterSurface.GroundHeight(a.position - f);
        float pitch = float.IsNegativeInfinity(front + back) ? 0f : Mathf.Clamp(Mathf.Atan2(back - front, 1.2f) * Mathf.Rad2Deg, -20f, 20f);
        a.slope = Mathf.Lerp(a.slope, pitch, 1f - Mathf.Exp(-10f * Time.deltaTime));
        a.root.SetPositionAndRotation(a.position, Quaternion.Euler(a.slope, a.heading, 0f));
    }

    // ---- "!" warning over the head ----

    void UpdateMark(Animal a, float now)
    {
        bool show = a.state == State.Alert || a.state == State.Attack && now - a.stateSince < .3f;
        if (a.mark.gameObject.activeSelf != show) a.mark.gameObject.SetActive(show);
        if (!show) return;
        float t = now - a.stateSince;
        float pop = a.state == State.Alert ? (t < .15f ? Mathf.Lerp(.2f, 1.35f, t / .15f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((t - .15f) / .15f))) : 1f;
        float height = (a.rig != null ? a.rig.Height : 1f) + (a.species == Species.Boar ? .55f : .9f);
        Vector3 over = a.root.position + Forward(a) * (a.species == Species.Boar ? .45f : 1.2f) * a.scale + Vector3.up * (height * a.scale + Mathf.Sin(now * 9f) * .05f);
        a.mark.transform.position = over;
        if (view != null) a.mark.transform.rotation = Quaternion.LookRotation(a.mark.transform.position - view.transform.position, view.transform.up);
        a.mark.transform.localScale = Vector3.one * (pop / Mathf.Max(.01f, a.scale));
    }

    // ---- Damage ----

    // The horse the player is riding (or getting on/off), if any.
    static PersonalAnimal Mount()
    {
        foreach (PersonalAnimal animal in PersonalAnimal.Active)
            if (animal != null && animal.IsMounted) return animal;
        return null;
    }

    bool PlayerAvailable()
    {
        if (player == null || !player.gameObject.activeInHierarchy) return false;
        if (WildShare.Guest(player) is { } guest) return guest.Awake;
        if (status != null && status.IsFainted) return false;
        // Riding locks the player's own movement, but a rider is still a target: the horse takes the hit.
        if (Mount() != null) return true;
        var controller = player.GetComponent<PlayerController>();
        return controller == null || !controller.IsMovementLocked;
    }

    // A horse is a bigger target than a person on foot.
    float HitReach(float onFoot) => (WildShare.Guest(player) is { } guest ? guest.Riding : Mount() != null) ? onFoot + .7f : onFoot;

    /// <summary>
    /// Lets other animals (the python in <see cref="AmbientWildlife"/>) hurt the player the same way: HP and a knock back,
    /// or the horse's love when riding. False when the player cannot be hit right now (fainted, in a cutscene).
    /// </summary>
    public static bool HurtPlayer(float amount, int horseLove, Vector3 direction, string message, string horseVerb, Transform who = null)
    {
        if (instance == null || instance.self == null) return false;
        instance.player = who != null ? who : instance.self;
        if (!instance.PlayerAvailable()) return false;
        instance.Hurt(amount, horseLove, direction, message, horseVerb);
        return true;
    }

    void Hurt(float amount, int horseLove, Vector3 direction, string message, string horseVerb)
    {
        if (WildShare.Guest(player) is { } guest) { CoopSession.Bite(guest, amount, horseLove, direction, message, horseVerb); return; }
        PersonalAnimal horse = Mount();
        if (horse != null)
        {
            horse.AddHeart(-horseLove);
            GameplayInfoPanel.Notify($"{horse.DisplayName} {horseVerb}! <color=#FF6B5E>−{horseLove} Kasih Sayang</color>", 2.8f);
            FarmActionEffects.Burst(FarmEffect.Axe, horse.transform.position + Vector3.up * .9f, sound: false);
            HuntSounds.Play("Hewan/Kuda Ringkik", horse.transform.position, .5f);
            return;
        }
        status?.TakeDamage(amount);
        GameplayInfoPanel.Notify($"{message} <color=#FF6B5E>−{amount:0} HP</color>", 2.5f);
        FarmActionEffects.Burst(FarmEffect.Axe, player.position + Vector3.up * .8f, sound: false); // the blow itself is heard from LifeSounds
        direction.y = 0f;
        knockback = (direction.sqrMagnitude > .01f ? direction.normalized : -player.forward) * 9f;
        knockbackUntil = Time.time + .22f;
    }

    /// <summary>Test helper: counts of hidden, basking and other crocodiles, and the nearest one.</summary>
    public static string DebugCrocodiles()
    {
        if (instance == null || instance.self == null) return "tidak aktif";
        int hidden = 0, bask = 0, other = 0;
        float nearest = float.MaxValue;
        foreach (Animal a in instance.animals)
        {
            if (a.species != Species.Crocodile) continue;
            if (a.state == State.Hidden) hidden++; else if (a.state == State.Bask) bask++; else other++;
            nearest = Mathf.Min(nearest, Flat(a.position - instance.self.position));
        }
        return $"buaya: {hidden} sembunyi di air, {bask} berjemur di darat, {other} lain; terdekat {(nearest < float.MaxValue ? nearest.ToString("0") + " m" : "-")}";
    }

    void ApplyKnockback(float dt)
    {
        if (Time.time >= knockbackUntil || playerBody == null || !playerBody.enabled) return;
        playerBody.Move(knockback * dt);
        knockback = Vector3.Lerp(knockback, Vector3.zero, dt * 8f);
    }

    // ---- Debug / tests ----

    /// <summary>Test helper: 0..1 holds every crocodile's jaw at that opening and keeps it surfaced; -1 is normal play.</summary>
    public static float DebugJaw = -1f;

    /// <summary>Test helper: the head bone of the crocodile nearest to a point, and that animal's root.</summary>
    public static Transform DebugCrocodileHead(Vector3 near, out Transform body)
    {
        body = null;
        if (instance == null) return null;
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (Animal a in instance.animals)
        {
            if (a.species != Species.Crocodile || a.rig == null) continue;
            float d = Flat(a.position - near);
            if (d < bestDistance) { bestDistance = d; best = a.rig.HeadBone; body = a.root; }
        }
        return best;
    }

    static int debugLevel;
    /// <summary>Test helper: puts a boar (on land) or a crocodile (in water) right here, ignoring the usual rules. level 0 = as it comes.</summary>
    public static bool DebugSpawn(bool boar, Vector3 at, float facing, int level = 0)
    {
        if (instance == null || instance.catalog == null || instance.self == null) return false;
        Species species = boar ? Species.Boar : Species.Crocodile;
        float surface = 0f;
        if (!boar && !FishingWaterSurface.TrySample(at, out surface, out _)) return false;
        if (boar) at.y = FishingWaterSurface.GroundHeight(at);
        debugLevel = level;
        Animal a = instance.Make(species, boar ? at : new Vector3(at.x, surface, at.z), (uint)Random.Range(1, int.MaxValue), long.MinValue + instance.animals.Count, surface);
        debugLevel = 0;
        a.heading = facing;
        a.nextThink = Time.time + 30f;
        instance.animals.Add(a);
        return true;
    }

    /// <summary>Test helper: one line per animal with its state and distance to the player.</summary>
    public static string DebugReport()
    {
        if (instance == null) return "tidak aktif";
        var lines = new System.Text.StringBuilder();
        foreach (Animal a in instance.animals)
            lines.Append($"{a.species} Lv.{a.quarry.Level} HP {a.quarry.Health:0}/{a.quarry.MaxHealth:0} {a.state} jarak {Flat(a.position - instance.self.position):0.0} m, tanda ! {(a.mark.gameObject.activeSelf ? "tampil" : "-")}, rig {(a.rig != null ? "ok" : "TIDAK")}; ");
        return lines.Length > 0 ? lines.ToString() : "tidak ada hewan";
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
    static float Unit(uint hash, int shift) => ((hash >> shift) & 0xFF) / 255f;

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 2246822519u ^ (uint)z * 3266489917u ^ 0x27D4EB2Fu;
            h ^= h >> 15; h *= 0x85EBCA77u; h ^= h >> 13;
            return h;
        }
    }
}
