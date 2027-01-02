using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// <summary>
/// Wolves on Pulau C, in packs of two or three around the player only (no scene edits): seldom by day, often at night.
/// They notice the player, growl, spread out and circle, then leap one at a time after a crouch with a red "!", so every
/// leap can be sidestepped or answered with a shot. The level (1..15) sets size, HP and damage, how clever they are and how
/// far they follow: 1-4 slow to act, run away when badly hurt; from 5 they leap at where the player is going and may jump
/// aside when aimed at; from 8 a shorter crouch, two attack together, and they grow fiercer when hurt; from 12 all three.
/// The members of a pack differ. When the leader falls, a weak pack flees. They do not enter water and give up when the
/// player gets far enough away: soon for the weak, after more than a hundred metres for the strongest. A guarding dog can
/// draw them away. Hunted as <see cref="Quarry"/>.
/// </summary>
public sealed partial class WolfPack : MonoBehaviour
{
    const float Cell = 44f, ShowRadius = 72f, HideRadius = 92f, NearestSpawn = 34f;
    const int MostWolves = 5;
    const float Damage = 9f;
    const int HorseLove = 20;
    enum State { Rest, Walk, Watch, Circle, Crouch, Leap, Recover, Flee }

    sealed class Pack
    {
        public readonly List<Wolf> wolves = new();
        public Vector3 home;
        public long cell;
        public bool hunting;
        public float calmUntil, nextLeap, lastSeen;
        public int turn = 1;
    }

    sealed class Wolf
    {
        public Transform root;
        public Quarry quarry;
        public TextMeshPro mark;
        public PlayableGraph graph;
        public AnimationMixerPlayable mixer;
        public readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[6];
        public readonly float[] weights = new float[6];
        public Pack pack;
        public State state;
        public Vector3 position, target, leap;
        public float heading, scale, since, until, speed, seed, lastHurt, nextDodge, dodgeUntil, dodgeSide, hop, pitch, lean, low, turned, slope, stalk;
        public Leg[] legs;
        public Transform neck, head;
        public readonly double[] time = new double[6];
        public float[] pace = new float[6];
        public bool bitten, leader, backwards;
        // Shown for the owner's game (WolfPack.Share.cs).
        public Vector3 told;
        public float toldHeading;
        public float Skill => Quarry.SkillOf(quarry.Level);
        public bool Furious => quarry.Level >= 8 && quarry.Share < .5f;
    }

    static WolfPack instance;
    readonly List<Pack> packs = new();
    readonly HashSet<long> occupied = new(), examined = new();
    readonly Stack<Wolf> pool = new();
    readonly Collider[] overlap = new Collider[6];
    HuntingItems items;
    // self: the player of this game. player: whom the pack being moved has to do with, which can be a guest.
    Transform self, player;
    PlayerController ownWalker;
    PlayerStatusSystem ownStatus;
    PlayerController walker => player == self ? ownWalker : null;
    PlayerStatusSystem status => player == self ? ownStatus : null;
    int world;
    Camera view;
    float nextScan, nextHowl;
    bool night;

    /// <summary>Test helper: while true the wolves do not notice the player.</summary>
    public static bool DebugCalm;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Kawanan Serigala");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<WolfPack>();
        DebugCalm = false;
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { ClearAll(); self = player = null; }
    void OnDestroy()
    {
        foreach (Pack p in packs) foreach (Wolf w in p.wolves) if (w.graph.IsValid()) w.graph.Destroy();
        foreach (Wolf w in pool) if (w.graph.IsValid()) w.graph.Destroy();
    }

    void ClearAll()
    {
        foreach (Pack p in packs) foreach (Wolf w in p.wolves) Give(w);
        packs.Clear(); occupied.Clear(); examined.Clear(); shown.Clear();
    }

    void Update()
    {
        if (items == null && (items = HuntingItems.Load()) == null || items.wolf == null) return;
        if (self == null)
        {
            ownWalker = FindFirstObjectByType<PlayerController>();
            if (ownWalker == null) return;
            self = player = ownWalker.transform;
            ownStatus = ownWalker.GetComponent<PlayerStatusSystem>();
        }
        if (view == null) view = Camera.main;
        float now = Time.time, dt = Time.deltaTime;
        if (world != WildShare.World) { Quarry.Marking = world == 0 && WildShare.World == 1; ClearAll(); Quarry.Marking = true; world = WildShare.World; }
        if (WildShare.Following) { if (dt > 0f) ShowOwners(now, dt); return; }
        var people = WildShare.Gather(self, SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior);
        if (people.Count == 0) { if (packs.Count > 0) ClearAll(); return; }
        if (now >= nextScan)
        {
            nextScan = now + 1.3f;
            if (night != Quarry.Night) { night = !night; examined.Clear(); }
            Despawn();
            foreach (Transform one in people) Spawn(one.position);
        }
        if (dt <= 0f) return;
        for (int i = packs.Count - 1; i >= 0; i--)
        {
            Pack p = packs[i];
            player = WildShare.Nearest(p.wolves.Count > 0 ? Leader(p).position : p.home, player);
            Think(p, now);
            for (int k = p.wolves.Count - 1; k >= 0; k--)
            {
                Wolf w = p.wolves[k];
                if (w.quarry.Dead)
                {
                    if (w.mark.gameObject.activeSelf) w.mark.gameObject.SetActive(false);
                    if (w.leader) LeaderDown(p, w, now);
                    if (w.quarry.Carcass(WildShare.Nearest(w.root.position, player))) continue;
                    Quarry.MarkHunted(2, p.cell);
                    Give(w);
                    p.wolves.RemoveAt(k);
                    continue;
                }
                if (w.quarry.Gone)
                {
                    if (w.leader) LeaderDown(p, w, now);
                    Quarry.MarkHunted(2, p.cell);
                    Give(w);
                    p.wolves.RemoveAt(k);
                    continue;
                }
                if (w.quarry.Weak)
                {
                    // Lies there, whatever the others do.
                    if (w.state != State.Rest) Enter(w, State.Rest, now, 1f);
                    w.speed = w.turned = 0f;
                    w.hop = Mathf.MoveTowards(w.hop, 0f, dt * 3f);
                    w.quarry.Roused = false;
                    w.lastHurt = w.quarry.HurtAt;
                    Settle(w);
                    Animate(w, dt);
                    Mark(w, now);
                    continue;
                }
                if (w.quarry.Rose()) Enter(w, State.Flee, now, 8f);
                Act(p, w, k, now, dt);
                Animate(w, dt);
                w.quarry.Roused = p.hunting && w.state != State.Flee;
                Mark(w, now);
            }
            if (p.wolves.Count > 0) continue;
            occupied.Remove(p.cell);
            packs.RemoveAt(i);
        }
    }

    // ---- Where they live ----

    void Spawn(Vector3 centre)
    {
        int count = 0;
        foreach (Pack p in packs) foreach (Wolf w in p.wolves) if (Flat(w.position - centre).magnitude < HideRadius) count++;
        int cx = Mathf.FloorToInt(centre.x / Cell), cz = Mathf.FloorToInt(centre.z / Cell), reach = Mathf.CeilToInt(ShowRadius / Cell);
        for (int x = cx - reach; x <= cx + reach && count <= MostWolves - 2; x++)
            for (int z = cz - reach; z <= cz + reach && count <= MostWolves - 2; z++)
            {
                long key = ((long)x << 32) | (uint)z;
                if (occupied.Contains(key) || examined.Contains(key) || Quarry.HuntedToday(2, key)) continue;
                uint h = Hash(x, z);
                Vector3 p = new((x + .2f + Unit(h, 0) * .6f) * Cell, 0f, (z + .2f + Unit(h, 8) * .6f) * Cell);
                float d = Flat(p - centre).magnitude;
                if (d > ShowRadius || WildShare.NearestDistance(p) < NearestSpawn) continue;
                examined.Add(key);
                if (Unit(h, 16) > (night ? .5f : .16f) || !OnWildIsland(p)) continue;
                p.y = FishingWaterSurface.GroundHeight(p);
                if (float.IsNegativeInfinity(p.y) || !Free(p)) continue;
                int size = 2 + (Unit(h, 12) > .6f && count <= MostWolves - 3 ? 1 : 0);
                count += Raise(p, size, Quarry.LevelAt(p, Unit(h, 20)), key).wolves.Count;
            }
    }

    Pack Raise(Vector3 at, int size, int level, long key)
    {
        var pack = new Pack { home = at, cell = key };
        for (int i = 0; i < size; i++)
        {
            Vector3 q = at + Quaternion.Euler(0f, i * 125f, 0f) * Vector3.forward * (i == 0 ? 0f : 2.4f);
            float g = FishingWaterSurface.GroundHeight(q);
            if (float.IsNegativeInfinity(g) || i > 0 && !Free(new Vector3(q.x, g, q.z))) continue;
            q.y = g;
            bool leader = i == 0;
            Join(pack, q, Random.value * 360f, (leader ? 1.12f : .98f) * Random.Range(.97f, 1.04f) * Quarry.SizeOf(level), leader, leader ? level : Mathf.Max(1, level - Random.Range(1, 4)));
        }
        occupied.Add(key);
        packs.Add(pack);
        return pack;
    }

    Wolf Join(Pack pack, Vector3 at, float heading, float scale, bool leader, int level)
    {
        Wolf w = pool.Count > 0 ? pool.Pop() : Create();
        w.pack = pack;
        w.leader = leader;
        w.position = w.target = at;
        w.heading = heading;
        w.scale = scale;
        w.seed = Random.value * 10f;
        w.speed = w.hop = 0f;
        w.lastHurt = -100f;
        w.nextDodge = w.dodgeUntil = 0f;
        w.root.localScale = Vector3.one * scale;
        w.root.gameObject.SetActive(true);
        w.root.SetPositionAndRotation(at, Quaternion.Euler(0f, heading, 0f));
        w.quarry.Begin(leader ? "Serigala Pemimpin" : "Serigala", level, leader ? 42f : 35f, 1.05f, .72f, 0, 1, 1, WildKind.Wolf);
        Enter(w, State.Rest, Time.time, Random.Range(1f, 4f));
        if (!w.graph.IsPlaying()) w.graph.Play();
        pack.wolves.Add(w);
        return w;
    }

    Wolf Create()
    {
        var root = new GameObject("Serigala").transform;
        root.SetParent(transform, false);
        GameObject model = Instantiate(items.wolf, root);
        model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var part in model.GetComponentsInChildren<Collider>(true)) part.enabled = false;
        foreach (var part in model.GetComponentsInChildren<Renderer>(true)) if (items.wolfMaterial != null) part.sharedMaterial = items.wolfMaterial;
        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var w = new Wolf { root = root, quarry = new Quarry(root) };
        w.graph = PlayableGraph.Create("Serigala");
        w.mixer = AnimationMixerPlayable.Create(w.graph, 6);
        AnimationClip[] clips = { items.wolfIdle, items.wolfWalk, items.wolfTrot, items.wolfRun, items.wolfBark, items.dogLie != null && items.dogLie.animationClips.Length > 0 ? items.dogLie.animationClips[0] : null };
        for (int i = 0; i < 6; i++)
        {
            AnimationClip clip = clips[i] != null ? clips[i] : items.wolfIdle;
            w.clips[i] = AnimationClipPlayable.Create(w.graph, clip);
            w.time[i] = Random.value * clip.length;
            // The clock is kept here (Animate): Unity does not advance a clip whose time is set every frame.
            w.clips[i].SetSpeed(0);
            w.graph.Connect(w.clips[i], 0, w.mixer, i);
        }
        w.weights[0] = w.pace[0] = 1f;
        FindBones(w);
        AnimationPlayableOutput.Create(w.graph, "Gerak", animator).SetSourcePlayable(w.mixer);
        w.graph.Play();

        var mark = new GameObject("Alert !");
        mark.transform.SetParent(transform, false);
        w.mark = mark.AddComponent<TextMeshPro>();
        w.mark.text = "!";
        w.mark.fontSize = 8f;
        w.mark.fontStyle = FontStyles.Bold;
        w.mark.alignment = TextAlignmentOptions.Center;
        w.mark.color = new Color(.92f, .16f, .14f);
        w.mark.outlineWidth = .25f;
        w.mark.outlineColor = new Color32(255, 248, 235, 255);
        w.mark.rectTransform.sizeDelta = new Vector2(2f, 2f);
        mark.SetActive(false);
        return w;
    }

    void Give(Wolf w)
    {
        if (w.root == null) return;
        w.quarry.End();
        w.mark.gameObject.SetActive(false);
        w.graph.Stop();
        w.root.gameObject.SetActive(false);
        pool.Push(w);
    }

    void Despawn()
    {
        examined.RemoveWhere(k => WildShare.NearestDistance(new Vector3(((int)(k >> 32) + .5f) * Cell, 0f, ((int)k + .5f) * Cell)) > HideRadius + Cell);
        for (int i = packs.Count - 1; i >= 0; i--)
        {
            Pack p = packs[i];
            bool near = false;
            foreach (Wolf w in p.wolves) near |= WildShare.NearestDistance(w.root.position) < HideRadius;
            if (near) continue;
            foreach (Wolf w in p.wolves) Give(w);
            occupied.Remove(p.cell);
            packs.RemoveAt(i);
        }
    }

    // ---- What the pack wants ----

    bool Reachable()
    {
        if (WildShare.Guest(player) is { } guest && !guest.Awake) return false;
        if (DebugCalm || player == null || !player.gameObject.activeInHierarchy || status != null && status.IsFainted) return false;
        // Standing in water the player is safe from them.
        return !(FishingWaterSurface.TrySample(player.position, out float surface, out _) && surface - player.position.y > .45f);
    }

    void Think(Pack p, float now)
    {
        bool reachable = Reachable();
        float nearest = float.MaxValue;
        bool struck = false;
        int level = 1;
        foreach (Wolf w in p.wolves)
        {
            if (w.quarry.Dead || w.quarry.Weak) continue;
            nearest = Mathf.Min(nearest, Flat(player.position - w.position).magnitude);
            struck |= now - w.quarry.HurtAt < .2f;
            level = Mathf.Max(level, w.quarry.Level);
        }
        if (!p.hunting)
        {
            // Eyes and ears: farther at night, and running is heard from farther away.
            float speed = walker != null ? walker.CurrentSpeed : 0f;
            float notice = 8.5f + Quarry.SkillOf(level) * 6f + (night ? 2.5f : 0f) + (speed > 2.8f ? 3f : speed < .3f ? -2f : 0f);
            if (!reachable || !struck && (now < p.calmUntil || nearest > notice)) return;
            p.hunting = true;
            p.lastSeen = now;
            p.nextLeap = now + Mathf.Lerp(3.2f, 1.6f, Quarry.SkillOf(level));
            foreach (Wolf w in p.wolves) if (!w.quarry.Dead) Enter(w, State.Watch, now, Random.Range(.7f, 1.3f) * (struck ? .4f : 1f));
            HuntSounds.Play(HuntSounds.Kind.Growl, player.position + Flat(p.home - player.position).normalized * 8f, .5f);
            if (now > nextHowl) { nextHowl = now + 40f; HuntSounds.Play("Suasana/Serigala", player.position, .22f); }
            return;
        }
        float grit = Quarry.SkillOf(level);
        if (reachable && nearest < Mathf.Lerp(18f, 45f, grit)) p.lastSeen = now;
        bool far = Flat(player.position - p.home).magnitude > Mathf.Lerp(40f, 160f, grit);
        if (now - p.lastSeen < Mathf.Lerp(3.5f, 14f, grit) && !far) return;
        p.hunting = false;
        p.calmUntil = now + 9f;
        foreach (Wolf w in p.wolves)
        {
            if (w.quarry.Dead || w.state == State.Flee) continue;
            w.target = p.home;
            Enter(w, State.Walk, now, 12f);
        }
    }

    void LeaderDown(Pack p, Wolf leader, float now)
    {
        leader.leader = false;
        if (leader.quarry.Level > 7) return;
        foreach (Wolf w in p.wolves) if (!w.quarry.Dead) Enter(w, State.Flee, now, 7f);
        p.calmUntil = now + 20f;
        p.hunting = false;
        if (p.wolves.Count > 1) GameplayInfoPanel.Notify(leader.quarry.Gone ? "Pemimpin kawanan ikut kamu. Sisanya lari!" : "Pemimpin kawanan tumbang. Sisanya lari!", 2.4f);
    }

    int Attackers(Pack p)
    {
        int n = 0;
        foreach (Wolf w in p.wolves) if (!w.quarry.Dead && w.state is State.Crouch or State.Leap) n++;
        return n;
    }

    // ---- What one wolf does ----

    static void Enter(Wolf w, State state, float now, float seconds)
    {
        w.state = state;
        w.since = now;
        w.until = now + seconds;
        w.bitten = false;
    }

    void Act(Pack p, Wolf w, int index, float now, float dt)
    {
        // The player, or the dog that is barking at it.
        bool dog = w.quarry.Lured;
        Vector3 prey = w.quarry.Prey(player), to = Flat(prey - w.position);
        float distance = to.magnitude, skill = w.Skill, t = now - w.since;
        Vector3 toward = distance > .01f ? to / distance : Forward(w);
        bool hurt = w.quarry.HurtAt > w.lastHurt;
        if (hurt)
        {
            w.lastHurt = w.quarry.HurtAt;
            // The timid run; a hit in the crouch spoils the leap of a young wolf.
            if (w.quarry.Level <= 4 && w.quarry.Share < .4f) Enter(w, State.Flee, now, 6f);
            else if (w.state == State.Crouch && w.quarry.Level <= 6) Enter(w, State.Recover, now, .9f);
        }
        float goal = 0f, turn = 260f;
        Vector3 way = Forward(w), face = Vector3.zero;
        switch (w.state)
        {
            case State.Rest:
            case State.Walk:
                if (now >= w.until || w.state == State.Walk && Flat(w.target - w.position).magnitude < .6f)
                {
                    if (w.state == State.Rest)
                    {
                        Vector2 r = Random.insideUnitCircle * (w.leader ? 9f : 3.5f);
                        w.target = (w.leader ? p.home : Leader(p).position) + new Vector3(r.x, 0f, r.y);
                        Enter(w, State.Walk, now, 9f);
                    }
                    else Enter(w, State.Rest, now, Random.Range(2f, 7f));
                }
                if (w.state == State.Walk)
                {
                    way = Flat(w.target - w.position).normalized;
                    goal = Flat(w.target - w.position).magnitude > 9f ? 2.4f : .8f;
                    turn = 130f;
                }
                break;

            case State.Watch:
                face = toward;
                if (now >= w.until) Enter(w, State.Circle, now, 0f);
                break;

            case State.Circle:
            {
                // Each keeps its own side of the player, so they come from different directions.
                int alive = 0, place = 0;
                for (int i = 0; i < p.wolves.Count; i++) { if (p.wolves[i].quarry.Dead) continue; if (i < index) place++; alive++; }
                float ring = Mathf.Lerp(5.6f, 4.3f, skill) + Mathf.Sin(now * .7f + w.seed) * .5f;
                float angle = now * Mathf.Lerp(16f, 30f, skill) * p.turn + place * 360f / Mathf.Max(1, alive);
                Vector3 spot = prey + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * ring;
                Vector3 gap = Flat(spot - w.position);
                // Never straight through the player to the other side.
                if (distance < ring + 2f && Vector3.Dot(gap.normalized, toward) > .55f) gap = Vector3.Cross(Vector3.up, toward) * (p.turn * 3f);
                float quick = Mathf.Lerp(2.7f, 3.9f, skill) * (w.Furious ? 1.15f : 1f);
                bool aimedAt = Quarry.AimedAt == w.quarry && now - Quarry.AimedSince > Mathf.Lerp(.9f, .45f, skill);
                if (w.quarry.Level >= 5 && aimedAt && now > w.nextDodge)
                {
                    // It knows what a drawn bow means: sometimes a quick jump aside.
                    w.nextDodge = now + Mathf.Lerp(3.4f, 1.9f, skill);
                    if (Random.value < Mathf.Lerp(.35f, .65f, skill)) { w.dodgeUntil = now + .38f; w.dodgeSide = Random.value < .5f ? -1f : 1f; }
                }
                if (now < w.dodgeUntil) { gap = Vector3.Cross(Vector3.up, toward) * w.dodgeSide; quick = 6.2f; w.hop = .16f; }
                way = gap.sqrMagnitude > .01f ? gap.normalized : toward;
                // Left behind it runs: the weak lose a sprinting player, the strong do not.
                goal = distance > 8f ? Mathf.Max(quick, Mathf.Lerp(3f, 5.6f, skill)) : Mathf.Min(quick, gap.magnitude * 2.2f);
                if (goal < .5f) face = toward;
                turn = 420f;
                int most = w.quarry.Level >= 12 ? 3 : w.quarry.Level >= 8 ? 2 : 1;
                if (now >= p.nextLeap && t > .8f && distance < 6.6f && distance > 1.6f && Attackers(p) < most && (dog || Reachable()))
                {
                    Enter(w, State.Crouch, now, Mathf.Lerp(.95f, .55f, skill));
                    p.nextLeap = now + Mathf.Lerp(3.3f, 1.5f, skill) * (w.Furious ? .7f : 1f);
                    if (Random.value < .4f) p.turn = -p.turn;
                    HuntSounds.Play(HuntSounds.Kind.Growl, w.position, .42f, 1.15f);
                }
                break;
            }

            case State.Crouch:
                face = toward;
                turn = 380f;
                if (now < w.until) break;
                // The clever leap at where the player will be.
                Vector3 lead = w.quarry.Level >= 5 && !dog && walker != null ? Flat(walker.PlanarVelocity) * (.45f * Mathf.Lerp(.6f, 1f, skill)) : Vector3.zero;
                w.leap = Flat(prey + lead - w.position);
                w.leap = w.leap.normalized * Mathf.Clamp(w.leap.magnitude + .9f, 2.5f, Mathf.Lerp(5.2f, 6.8f, skill));
                w.heading = Mathf.Atan2(w.leap.x, w.leap.z) * Mathf.Rad2Deg;
                Enter(w, State.Leap, now, .52f);
                break;

            case State.Leap:
            {
                float k = Mathf.Clamp01(t / .52f);
                w.hop = Mathf.Sin(k * Mathf.PI) * .55f;
                w.speed = w.leap.magnitude / .52f;
                if (!Step(w, w.leap * (dt / .52f))) w.until = 0f;
                Vector3 mouth = w.position + Forward(w) * (.55f * w.scale);
                if (!w.bitten && k > .3f && Flat(prey - mouth).magnitude < (!dog && walker != null && walker.IsRiding ? 1.5f : .85f) && Mathf.Abs(prey.y - w.position.y) < 1.6f)
                {
                    w.bitten = true;
                    HuntSounds.Play("Hewan/Serigala Gigit", w.position, .6f);
                    float bite = Damage * (1f + 1.5f * skill);
                    if (dog) w.quarry.Decoy.TakeBite(bite, w.position);
                    else HostileWildlife.HurtPlayer(bite, HorseLove, Forward(w), "Digigit serigala!", "digigit serigala", player);
                }
                if (now >= w.until) Enter(w, State.Recover, now, Mathf.Lerp(1.25f, .6f, skill));
                return;
            }

            case State.Recover:
                // Backs off to its place in the ring; the best moment to hit it.
                way = -toward;
                face = toward;
                goal = distance < 3f && t > .35f ? 1.6f : 0f;
                if (now >= w.until) Enter(w, p.hunting ? State.Circle : State.Rest, now, 2f);
                break;

            case State.Flee:
                way = -toward;
                goal = Mathf.Lerp(4.2f, 5f, skill);
                turn = 420f;
                if (now >= w.until || distance > 34f)
                {
                    w.target = w.position;
                    if (!p.hunting) p.home = w.position;
                    Enter(w, p.hunting && w.quarry.Share >= .4f ? State.Circle : State.Rest, now, 5f);
                }
                break;
        }
        w.hop = w.state == State.Circle && now < w.dodgeUntil ? Mathf.Sin(Mathf.Clamp01(1f - (w.dodgeUntil - now) / .38f) * Mathf.PI) * .2f : Mathf.MoveTowards(w.hop, 0f, dt * 2f);
        // Gathers speed and brakes with some weight.
        w.speed = Mathf.MoveTowards(w.speed, goal, dt * (now < w.dodgeUntil ? 30f : goal > w.speed ? 7f : 9f));
        float before = w.heading;
        if (face == Vector3.zero && w.speed > .05f) face = way;
        if (face.sqrMagnitude > .01f)
        {
            // Eases into the new direction instead of turning like a turret.
            float gapAngle = Mathf.DeltaAngle(w.heading, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg);
            w.turned = Mathf.MoveTowards(w.turned, Mathf.Clamp(gapAngle * 7f, -turn, turn), dt * 2200f);
            float step = w.turned * dt;
            w.heading += Mathf.Abs(step) > Mathf.Abs(gapAngle) ? gapAngle : step;
        }
        else w.turned = 0f;
        w.backwards = w.speed > .05f && Vector3.Dot(way, Forward(w)) < -.3f;
        w.lean = Mathf.Lerp(w.lean, dt > 0f ? Mathf.Clamp(-Mathf.DeltaAngle(before, w.heading) / dt * .035f * Mathf.Clamp01(w.speed / 2.5f), -11f, 11f) : 0f, 1f - Mathf.Exp(-9f * dt));
        if (w.speed > .02f && !Step(w, way * (w.speed * dt)) && !Around(w, way, dt)) { w.speed = 0f; if (w.state == State.Walk) w.until = 0f; }
        Settle(w);
    }

    Wolf Leader(Pack p)
    {
        foreach (Wolf w in p.wolves) if (w.leader && !w.quarry.Dead) return w;
        foreach (Wolf w in p.wolves) if (!w.quarry.Dead) { w.leader = true; return w; }
        return p.wolves[0];
    }

    bool Around(Wolf w, Vector3 way, float dt)
    {
        for (int turn = 35; turn <= 105; turn += 35)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 dir = Quaternion.Euler(0f, turn * side, 0f) * way;
                if (!Step(w, dir * (w.speed * dt))) continue;
                w.heading = Mathf.MoveTowardsAngle(w.heading, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 420f * dt);
                return true;
            }
        return false;
    }

    bool Step(Wolf w, Vector3 delta)
    {
        if (delta.sqrMagnitude < 1e-8f) return true;
        Vector3 next = w.position + delta;
        float ground = FishingWaterSurface.GroundHeight(next);
        if (float.IsNegativeInfinity(ground) || Mathf.Abs(ground - w.position.y) > .6f) return false;
        if (FishingWaterSurface.TrySample(next, out float surface, out _) && surface - ground > .2f) return false;
        if (!Clear(next + delta.normalized * .35f + Vector3.up * .5f, .28f)) return false;
        // They do not stand inside each other.
        foreach (Wolf other in w.pack.wolves)
            if (other != w && !other.quarry.Dead && Flat(other.position - next).sqrMagnitude < .8f && Flat(other.position - next).sqrMagnitude < Flat(other.position - w.position).sqrMagnitude) return false;
        w.position = new Vector3(next.x, ground, next.z);
        if (w.state == State.Leap) Settle(w);
        return true;
    }

    bool Clear(Vector3 at, float radius)
    {
        int hits = Physics.OverlapSphereNonAlloc(at, radius, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
            if (!(overlap[i] is TerrainCollider) && !overlap[i].transform.IsChildOf(transform) && !overlap[i].transform.IsChildOf(self)) return false;
        return true;
    }

    bool Free(Vector3 at)
    {
        for (int i = 0; i < 6; i++)
            if (FishingWaterSurface.TrySample(at + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 3f, out _, out _)) return false;
        return Clear(at + Vector3.up * .7f, .8f);
    }

    void Settle(Wolf w)
    {
        Vector3 f = Forward(w) * .5f;
        float front = FishingWaterSurface.GroundHeight(w.position + f), back = FishingWaterSurface.GroundHeight(w.position - f);
        float pitch = float.IsNegativeInfinity(front + back) ? 0f : Mathf.Clamp(Mathf.Atan2(back - front, 1f) * Mathf.Rad2Deg, -24f, 24f);
        w.slope = pitch;
        // Down on its front legs before the leap, nose up as it takes off, the front gives way where it lands.
        float t = Time.time - w.since, low = 0f, dt = Time.deltaTime, quick = 11f;
        if (w.state == State.Crouch) { low = 1f; pitch += 7f; quick = 9f; }
        else if (w.state == State.Leap) { pitch += Mathf.Lerp(-20f, 15f, Mathf.SmoothStep(0f, 1f, t / LeapSeconds)); quick = 20f; }
        else if (w.state == State.Recover && t < .22f) { low = Mathf.Sin(t / .22f * Mathf.PI) * .9f; pitch += 7f * low; quick = 16f; }
        float ease = 1f - Mathf.Exp(-quick * dt);
        w.pitch = Mathf.Lerp(w.pitch, pitch, ease);
        w.low = Mathf.Lerp(w.low, low, ease);
        w.stalk = Mathf.MoveTowards(w.stalk, w.state is State.Circle or State.Watch ? .55f : 0f, dt * 2f);
        w.root.SetPositionAndRotation(w.position + Vector3.up * (w.hop - CrouchDepth * w.low * w.scale), Quaternion.Euler(w.pitch, w.heading, w.lean));
    }

    const float LeapSeconds = .52f;

    void Animate(Wolf w, float dt)
    {
        float s = w.speed / w.scale;
        // The leap is posed on the standing legs (WolfPack.Pose.cs), so it always has the same long shape.
        int playing = w.quarry.Weak ? 5 : w.state == State.Leap ? 0 : w.state == State.Watch && Time.time - w.since > .25f ? 4 : s > 3.2f ? 3 : s > 1.3f ? 2 : s > .12f ? 1 : 0;
        // Turning on the spot it steps round instead of sliding.
        bool stepping = playing == 0 && Mathf.Abs(w.turned) > 45f;
        if (stepping) playing = 1;
        for (int i = 0; i < 6; i++)
        {
            // Quicker into the leap, softer between the paces.
            w.pace[i] = Mathf.MoveTowards(w.pace[i], i == playing ? 1f : 0f, dt * (w.state == State.Leap ? 9f : 4.5f));
            w.weights[i] = Mathf.SmoothStep(0f, 1f, w.pace[i]);
        }
        float sum = 0f;
        for (int i = 0; i < 6; i++) sum += w.weights[i];
        float way = w.backwards ? -1f : 1f;
        Tick(w, 0, dt);
        Tick(w, 4, dt);
        Tick(w, 5, dt);
        // Walk, trot and run keep the same phase while they blend, so the legs never cross.
        int main = 1;
        for (int i = 2; i < 4; i++) if (w.weights[i] > w.weights[main]) main = i;
        // One stretched bound for the whole leap.
        Tick(w, main, dt * (main == 1 ? stepping ? 1.1f : way * Mathf.Clamp(s / .8f, .6f, 1.8f)
            : main == 2 ? way * Mathf.Clamp(s / 2.1f, .7f, 1.5f)
            : w.state == State.Leap ? .5f : way * Mathf.Clamp(s / 4.2f, .75f, 1.4f)));
        double phase = w.time[main] / w.clips[main].GetAnimationClip().length;
        for (int i = 0; i < 6; i++)
        {
            if (i is > 0 and < 4) w.time[i] = phase * w.clips[i].GetAnimationClip().length;
            w.clips[i].SetTime(w.time[i]);
            w.mixer.SetInputWeight(i, sum > .001f ? w.weights[i] / sum : i == 0 ? 1f : 0f);
        }
    }

    static void Tick(Wolf w, int clip, float step)
    {
        double length = w.clips[clip].GetAnimationClip().length;
        w.time[clip] = (w.time[clip] + step) % length;
        if (w.time[clip] < 0) w.time[clip] += length;
    }

    void Mark(Wolf w, float now)
    {
        bool show = w.state == State.Crouch || w.state == State.Leap && now - w.since < .2f;
        if (w.mark.gameObject.activeSelf != show) w.mark.gameObject.SetActive(show);
        if (!show || view == null) return;
        float t = now - w.since, pop = t < .15f ? Mathf.Lerp(.2f, 1.35f, t / .15f) : Mathf.Lerp(1.35f, 1f, Mathf.Clamp01((t - .15f) / .15f));
        Vector3 at = w.root.position + Vector3.up * (1.5f * w.scale);
        w.mark.transform.SetPositionAndRotation(at, view.transform.rotation);
        w.mark.transform.localScale = Vector3.one * (pop * (view.orthographic ? 1f : Mathf.Clamp(Vector3.Distance(view.transform.position, at) / 11f, .3f, 1.4f)));
    }

    // ---- Tests ----

    /// <summary>Test helper: a pack right here.</summary>
    public static bool DebugSpawn(Vector3 at, int size, int level)
    {
        if (instance == null || instance.self == null || instance.items == null || instance.items.wolf == null) return false;
        at.y = FishingWaterSurface.GroundHeight(at);
        if (float.IsNegativeInfinity(at.y)) return false;
        return instance.Raise(at, size, level, long.MinValue / 16 + instance.packs.Count).wolves.Count == size;
    }

    public static Transform DebugNearest()
    {
        Transform best = null;
        float least = float.MaxValue;
        if (instance != null)
            foreach (Pack p in instance.packs)
                foreach (Wolf w in p.wolves)
                    if (!w.quarry.Dead && Flat(w.position - instance.self.position).sqrMagnitude < least) { least = Flat(w.position - instance.self.position).sqrMagnitude; best = w.root; }
        return best;
    }

    public static string DebugReport()
    {
        if (instance == null || instance.self == null) return "tidak aktif";
        var text = new System.Text.StringBuilder();
        foreach (Pack p in instance.packs)
            foreach (Wolf w in p.wolves)
                text.Append($"{w.quarry.Name} Lv.{w.quarry.Level} HP {w.quarry.Health:0}/{w.quarry.MaxHealth:0} {(w.quarry.Dead ? "tumbang" : w.state.ToString())} {Flat(w.position - instance.self.position).magnitude:0.0} m; ");
        return text.Length > 0 ? text.ToString() : "tidak ada serigala";
    }

    static Vector3 Forward(Wolf w) => Quaternion.Euler(0f, w.heading, 0f) * Vector3.forward;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    static float Unit(uint hash, int shift) => ((hash >> shift) & 0xFF) / 255f;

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

    static uint Hash(int x, int z)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u ^ (uint)z * 668265263u ^ 0x3C6EF372u;
            h ^= h >> 15; h *= 0x85EBCA77u; h ^= h >> 13;
            return h;
        }
    }
}
