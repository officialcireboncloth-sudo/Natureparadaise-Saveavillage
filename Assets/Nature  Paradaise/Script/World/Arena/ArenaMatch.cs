using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// The arena: two against two, everybody with up to three animals. The player and a villager stand against two villagers.
/// The player's nursed animals fight as copies with HP of their own, so nobody is ever lost here: whoever has no HP left is
/// only out until the end of the match. Without animals of one's own the arena lends some. Bow, spear and slingshot work as in
/// the wild, arrows and energy are free. A side has lost when both its fighters are out; at the end of the time more HP wins.
/// </summary>
[DefaultExecutionOrder(-20), DisallowMultipleComponent]
public sealed class ArenaMatch : MonoBehaviour
{
    public const int MostAnimals = 3;
    const float MatchSeconds = 180f, CountSeconds = 3.4f, PlayerHealth = 130f, FighterHealth = 115f, PromptReach = 2.4f;

    [Tooltip("From the middle to the inside of the wall, in metres.")] public float radius = 10f;
    [Tooltip("Where one asks for a match.")] public Transform gate;
    [Tooltip("Closed while they fight.")] public GameObject barrier;
    [Tooltip("The villagers: first the player's partner, then the two opponents.")] public ArenaFighter[] fighters;
    [Tooltip("Things that stand in the ring: x, z from the middle, and how wide (radius).")] public Vector3[] covers = Array.Empty<Vector3>();

    public struct Pick { public PersonalAnimal own; public WildKind kind; public bool None => own == null && kind == WildKind.None; }
    public readonly struct Grade
    {
        public readonly string name; public readonly int level; public readonly float hp, rest, stray, hurt;
        public Grade(string name, int level, float hp, float rest, float stray, float hurt) { this.name = name; this.level = level; this.hp = hp; this.rest = rest; this.stray = stray; this.hurt = hurt; }
    }
    public static readonly Grade[] Grades = { new("Pemula", 2, .8f, 3.1f, 1.2f, .7f), new("Mahir", 6, 1f, 2.4f, .75f, .95f), new("Juara", 11, 1.18f, 1.8f, .45f, 1.2f) };

    static readonly WildKind[] Kinds = { WildKind.Wolf, WildKind.Boar, WildKind.Deer, WildKind.Crocodile, WildKind.Lizard };
    // Longer than in the wild: many of them bite at once.
    static float HealthOf(WildKind kind) => kind switch { WildKind.Crocodile => 112f, WildKind.Boar => 100f, WildKind.Wolf => 80f, WildKind.Deer => 78f, _ => 70f };
    static (float length, float height) SizeOf(WildKind kind) => kind switch { WildKind.Crocodile => (2.5f, .55f), WildKind.Boar => (1.25f, .8f), WildKind.Wolf => (1.05f, .75f), WildKind.Deer => (1.4f, 1.3f), _ => (1.5f, .42f) };
    const float BiteShare = .42f;

    public enum Phase { Idle, Choosing, Count, Fight, Over }
    public static ArenaMatch Instance { get; private set; }
    /// <summary>A match is going on: guard dogs and followers wait outside.</summary>
    public static bool Busy => Instance != null && Instance.phase is Phase.Count or Phase.Fight or Phase.Over;
    public Phase phase { get; private set; }
    public bool Fighting => phase == Phase.Fight;
    public Vector3 Middle => transform.position;
    public readonly List<ArenaUnit> units = new();
    public readonly Pick[] picks = new Pick[MostAnimals];
    public int grade = 0;
    public float Left { get; private set; }
    /// <summary>1 won, -1 lost, 0 even.</summary>
    public int Result { get; private set; }
    public ArenaUnit Hero { get; private set; }

    PlayerController player;
    PlayerBedSitPose sit;
    ArenaHud hud;
    float searched = -9f, since, called = -10f;
    ArenaUnit marked;
    bool chosen, lentTool;
    int zoom = -1;
    TopDownCameraFollow follow;
    readonly List<(PersonalAnimal pet, CompanionCommand command)> waiting = new();
    readonly List<Renderer> hidden = new();

    void OnEnable() { Instance = this; if (barrier != null) barrier.SetActive(false); }
    void OnDisable() { Finish(); if (Instance == this) Instance = null; }

    // ---- Before ----

    bool Find()
    {
        if (player != null) return true;
        if (Time.unscaledTime - searched < 1f) return false;
        searched = Time.unscaledTime;
        player = FindFirstObjectByType<PlayerController>();
        return player != null;
    }

    void Update()
    {
        if (!Find()) return;
        if (phase == Phase.Idle)
        {
            if (gate == null || player.IsRiding || player.IsCarrying || player.IsMovementLocked) return;
            Vector3 to = player.transform.position - gate.position; to.y = 0f;
            if (to.magnitude > PromptReach) return;
            WorldInteractionPrompt.Request(this, gate, "E: bertanding 2 lawan 2", to.magnitude, 1.5f, Choose);
            if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E)) Choose();
            return;
        }
        if (phase == Phase.Choosing) return;
        since += Time.deltaTime;
        // Asleep, fainted, taken elsewhere.
        Vector3 off = player.transform.position - Middle; off.y = 0f;
        if (!player.isActiveAndEnabled || off.magnitude > radius + 4f) { Finish(); return; }
        if (phase == Phase.Count)
        {
            hud?.Count(CountSeconds - since);
            if (since >= CountSeconds) { phase = Phase.Fight; since = 0f; player.ReleaseMovementLock(this); HuntSounds.Play(HuntSounds.Kind.Ready, Middle, .6f, .8f); }
        }
        else if (phase == Phase.Fight) Round();
        Camera view = Camera.main;
        float dt = Time.deltaTime;
        foreach (ArenaUnit u in units) { u.Tick(dt); u.Bar(view); }
        Fly(dt);
        hud?.Refresh();
    }

    /// <summary>Opens the choice of opponents and animals.</summary>
    public void Choose()
    {
        if (phase != Phase.Idle || player == null || !player.isActiveAndEnabled || player.IsMovementLocked || CoopSession.IsGuest) return;
        Suggest();
        phase = Phase.Choosing;
        player.GetComponent<PlayerToolHotbar>()?.CancelCurrentAction();
        player.AcquireMovementLock(this);
        WorldInteractionPrompt.AcquireSuppression(this);
        GameplayInput.ConsumeCurrentFrame();
        hud = ArenaHud.Create(this);
        hud.ShowChoice();
    }

    /// <summary>The own animals first, then borrowed ones. What was chosen before stays.</summary>
    void Suggest()
    {
        var own = Own();
        for (int i = 0; i < picks.Length; i++) if (picks[i].own == null && picks[i].kind == WildKind.None && !chosen || picks[i].own is not null && picks[i].own == null) picks[i] = default;
        if (chosen) return;
        chosen = true;
        for (int i = 0; i < picks.Length; i++) picks[i] = i < own.Count ? new Pick { own = own[i], kind = own[i].Wild.Kind } : new Pick { kind = Kinds[i] };
    }

    static List<PersonalAnimal> Own()
    {
        var list = new List<PersonalAnimal>();
        foreach (PersonalAnimal a in FindObjectsByType<PersonalAnimal>(FindObjectsSortMode.InstanceID)) if (a.isActiveAndEnabled && a.IsWildPet && a.Wild.Kind != WildKind.None) list.Add(a);
        return list;
    }

    /// <summary>The next choice for a place: own animals not used yet, the borrowed kinds, nobody.</summary>
    public void Next(int slot)
    {
        var all = new List<Pick>();
        foreach (PersonalAnimal a in Own())
        {
            bool used = false;
            for (int i = 0; i < picks.Length; i++) if (i != slot && picks[i].own == a) used = true;
            if (!used) all.Add(new Pick { own = a, kind = a.Wild.Kind });
        }
        foreach (WildKind k in Kinds) all.Add(new Pick { kind = k });
        all.Add(default);
        int at = all.FindIndex(p => p.own == picks[slot].own && p.kind == picks[slot].kind);
        picks[slot] = all[(at + 1) % all.Count];
    }

    public int Count { get { int n = 0; foreach (Pick p in picks) if (!p.None) n++; return n; } }

    public void Cancel()
    {
        if (phase != Phase.Choosing) return;
        phase = Phase.Idle;
        Free();
    }

    void Free()
    {
        if (player != null) player.ReleaseMovementLock(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        GameplayInput.ConsumeCurrentFrame();
        if (hud != null) Destroy(hud.gameObject);
        hud = null;
    }

    // ---- The match ----

    static readonly Vector3[] Beside = { new(1.9f, 0f, 0f), new(1.1f, 0f, 1.5f), new(1.1f, 0f, -1.5f) };

    public void Begin()
    {
        if (phase is not (Phase.Choosing or Phase.Over) || player == null) return;
        if (phase == Phase.Over) Clean();
        WorldInteractionPrompt.ReleaseSuppression(this);
        player.AcquireMovementLock(this);
        if (barrier != null) barrier.SetActive(true);
        SendAway();
        Grade g = Grades[grade];
        // West the player's side, east the opponents.
        Hero = Add(new ArenaUnit(this, 0, "Kamu", 0, true) { root = player.transform, length = .5f, height = PlayerDimensions.Height }, PlayerHealth);
        Put(Spot(0, 0));
        int count = Count;
        ArenaUnit[] four = { Hero, null, null, null };
        for (int i = 0; i < 3 && i < fighters.Length; i++)
        {
            ArenaFighter f = fighters[i];
            if (f == null) continue;
            int team = i == 0 ? 0 : 1;
            var u = new ArenaUnit(this, team, f.who, 0, false) { root = f.transform, fighter = f, length = .55f, height = 1.45f };
            f.Join(u, this, Spot(team, i == 1 ? 0 : 1), Quaternion.LookRotation(team == 0 ? Vector3.right : Vector3.left));
            four[i + 1] = Add(u, FighterHealth * (team == 1 ? g.hp : 1f));
        }
        for (int i = 0; i < four.Length; i++)
        {
            if (four[i] == null) continue;
            for (int k = 0, n = 0; k < picks.Length; k++)
            {
                if (picks[k].None) continue;
                Pick p = i == 0 ? picks[k] : new Pick { kind = Kinds[(i * 2 + k + Random.Range(0, 2)) % Kinds.Length] };
                Animal(four[i], p, n++, g);
            }
        }
        var hotbar = player.GetComponent<PlayerToolHotbar>();
        lentTool = hotbar != null && !HuntingWeapons.IsWeapon(hotbar.SelectedTool);
        if (lentTool) hotbar.ToggleTool(PlayerToolType.Bow);
        HuntingWeapons.Lend(true);
        follow = FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null) { if (zoom < 0) zoom = follow.ZoomIndex; follow.LookFrom(2); }
        Left = MatchSeconds; since = 0f; marked = null; Result = 0;
        phase = Phase.Count;
        hud.ShowMatch();
    }

    Vector3 Spot(int team, int place) => Middle + new Vector3((team == 0 ? -1f : 1f) * radius * .66f, 0f, place == 0 ? -radius * .24f : radius * .3f);

    ArenaUnit Add(ArenaUnit u, float hp) { units.Add(u); u.Arm(hp); return u; }

    void Animal(ArenaUnit owner, Pick p, int place, Grade g)
    {
        int level = p.own != null ? Mathf.Max(1, p.own.WildLevel) : g.level;
        var go = new GameObject("Petarung " + WildPet.Of(p.kind).name);
        Vector3 off = Beside[place]; if (owner.team == 1) off.x = -off.x;
        go.transform.SetPositionAndRotation(Inside(owner.At + off, .5f), Quaternion.LookRotation(owner.team == 0 ? Vector3.right : Vector3.left));
        var body = go.AddComponent<WildPet>();
        if (!body.Build(p.kind, level, p.own != null ? p.own.Wild.Size : Quarry.SizeOf(level))) { Destroy(go); return; }
        var (length, height) = SizeOf(p.kind);
        WildPet.Trait n = body.Nature;
        float grown = 1f + .06f * (level - 1);
        var u = new ArenaUnit(this, owner.team, p.own != null ? p.own.DisplayName : n.name, level, false)
        {
            root = go.transform, pet = body, kind = p.kind, owner = owner, length = length * body.Size, height = height * body.Size,
            bite = n.bite * BiteShare * grown * (owner.team == 1 ? g.hurt : 1f), pause = n.pause, run = n.run * .72f, reach = n.reach * .4f
        };
        Add(u, HealthOf(p.kind) * grown * (owner.team == 1 ? g.hp : 1f));
    }

    void Round()
    {
        Left -= Time.deltaTime;
        // Whom the player has just hit is the one the own animals go for.
        foreach (ArenaUnit u in units)
            if (u.quarry != null && Time.time - u.quarry.HurtAt < .1f && (u.quarry.HurtFrom - player.transform.position).sqrMagnitude < .2f) { marked = u; called = Time.time; }
        bool[] stands = new bool[2]; float[] sum = new float[2];
        foreach (ArenaUnit u in units)
        {
            if (u.Out) { if (!gone.Contains(u)) { gone.Add(u); Down(u); } continue; }
            if (u.pet == null) stands[u.team] = true;
            sum[u.team] += u.Share * (u.pet == null ? 2f : 1f);
        }
        if (stands[0] && stands[1] && Left > 0f) return;
        End(stands[0] != stands[1] ? stands[0] ? 1 : -1 : Mathf.Abs(sum[0] - sum[1]) < .05f ? 0 : sum[0] > sum[1] ? 1 : -1);
    }
    readonly HashSet<ArenaUnit> gone = new();

    void Down(ArenaUnit u)
    {
        u.Fallen();
        if (u.fighter != null) { HeadWord.Show(u.At + Vector3.up * u.height, "Menyerah!"); u.fighter.Leave(); }
        if (!u.player) return;
        // The player sits down and watches the rest.
        HeadWord.Show(u.At + Vector3.up * u.height, "Kehabisan tenaga!");
        player.AcquireMovementLock(this);
        sit = player.GetComponent<PlayerBedSitPose>(); if (sit == null) sit = player.gameObject.AddComponent<PlayerBedSitPose>();
        if (!sit.Begin(player.CharacterAnimator, player.transform.position + Vector3.up * .14f, .6f, new PlayerBedSitPose.Lean { back = 12f, thighs = 4f, shins = 78f })) sit = null;
    }

    void End(int result)
    {
        Result = result; phase = Phase.Over; since = 0f;
        HuntSounds.Play(result > 0 ? HuntSounds.Kind.Crit : HuntSounds.Kind.Ready, Middle, .7f);
        for (int i = arrows.Count - 1; i >= 0; i--) Destroy(arrows[i].body.gameObject);
        arrows.Clear();
        foreach (ArenaUnit u in units) { if (u.pet != null) u.pet.Alert = false; if (u.fighter != null) u.fighter.Leave(); if (!u.Out) u.quarry?.End(); }
        player.AcquireMovementLock(this);
        hud?.ShowResult();
    }

    /// <summary>The player gives up.</summary>
    public void GiveUp() { if (phase is Phase.Fight or Phase.Count) End(-1); }

    void Clean()
    {
        foreach (ArenaUnit u in units) { u.Clear(); if (u.pet != null) Destroy(u.pet.gameObject); if (u.fighter != null) u.fighter.Leave(); }
        units.Clear(); gone.Clear(); marked = null; Hero = null;
        for (int i = arrows.Count - 1; i >= 0; i--) if (arrows[i].body != null) Destroy(arrows[i].body.gameObject);
        arrows.Clear();
        if (sit != null && sit.IsActive) sit.End();
        sit = null;
        HuntingWeapons.Lend(false);
    }

    /// <summary>Everything as it was before.</summary>
    public void Finish()
    {
        if (phase == Phase.Idle) return;
        bool played = phase != Phase.Choosing;
        phase = Phase.Idle;
        Clean();
        if (barrier != null) barrier.SetActive(false);
        foreach (Renderer r in hidden) if (r != null) r.forceRenderingOff = false;
        hidden.Clear();
        foreach (var (pet, command) in waiting) if (pet != null && player != null) pet.SetCommand(command, player.transform);
        waiting.Clear();
        if (played && player != null && lentTool) player.GetComponent<PlayerToolHotbar>()?.ToggleTool(PlayerToolType.None);
        lentTool = false;
        if (follow != null && zoom >= 0) follow.LookFrom(zoom);
        zoom = -1;
        Free();
    }

    // The followers wait; those that fight as a copy are not seen meanwhile. They stay registered, so saving goes on as ever.
    void SendAway()
    {
        if (waiting.Count > 0) return;
        foreach (PersonalAnimal a in FindObjectsByType<PersonalAnimal>(FindObjectsSortMode.None))
        {
            if (!a.isActiveAndEnabled || !a.IsTamed || a.IsMounted || !a.CanGuard) continue;
            waiting.Add((a, a.Command));
            a.SetCommand(CompanionCommand.Stay, player.transform);
            foreach (Pick p in picks) if (p.own == a) foreach (Renderer r in a.GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; hidden.Add(r); }
        }
    }

    void Put(Vector3 at)
    {
        var body = player.GetComponent<CharacterController>(); bool on = body != null && body.enabled;
        if (on) body.enabled = false;
        player.transform.SetPositionAndRotation(at + Vector3.up * .06f, Quaternion.LookRotation(Vector3.right));
        if (on) body.enabled = true;
    }

    public void PlayerHurt(float damage)
    {
        hud?.Hurt();
        if (follow != null) follow.AddImpulse(.05f, .1f);
    }

    // ---- What everybody asks ----

    /// <summary>Whom to go for: the nearest, rather the same one as before, one that hurt it, or one that few are after.</summary>
    public ArenaUnit Prey(ArenaUnit who, ArenaUnit now, ArenaUnit struck)
    {
        if (who.team == 0 && who.pet != null && marked != null && !marked.Out && Time.time - called < 6f) return marked;
        ArenaUnit best = null; float least = float.MaxValue;
        foreach (ArenaUnit u in units)
        {
            if (u.team == who.team || u.Out) continue;
            float cost = (u.At - who.At).magnitude + (u == now ? -1.6f : 0f) + (u == struck ? -1.2f : 0f);
            foreach (ArenaUnit o in units) if (o != who && !o.Out && o.team == who.team && o.Target == u) cost += 1.4f;
            if (cost < least) { least = cost; best = u; }
        }
        return best;
    }

    /// <summary>Away from the others, so that they do not stand in one another.</summary>
    public Vector3 Apart(ArenaUnit who)
    {
        Vector3 sum = Vector3.zero;
        foreach (ArenaUnit u in units)
        {
            if (u == who || u.Out) continue;
            Vector3 d = who.At - u.At; d.y = 0f;
            float far = d.magnitude, want = who.Radius + u.Radius + .25f;
            if (far < want) sum += (far > .01f ? d / far : who.root.right) * (1f - far / want) * 1.6f;
        }
        return Vector3.ClampMagnitude(sum, 1.6f);
    }

    /// <summary>A place in the ring, not in one of the covers.</summary>
    public Vector3 Inside(Vector3 p, float room)
    {
        Vector3 d = p - Middle; d.y = 0f;
        foreach (Vector3 c in covers)
        {
            Vector3 o = d - new Vector3(c.x, 0f, c.y);
            float want = c.z + room;
            if (o.sqrMagnitude < want * want) d += (o.sqrMagnitude > .0001f ? o.normalized : Vector3.forward) * (want - o.magnitude);
        }
        d = Vector3.ClampMagnitude(d, radius - room);
        return Middle + d;
    }

    /// <summary>Nothing between them that stops an arrow.</summary>
    public bool Open(Vector3 from, Vector3 to)
    {
        foreach (Vector3 c in covers) if (Away(Middle + new Vector3(c.x, 0f, c.y), from, to) < c.z) return false;
        return true;
    }

    static float Away(Vector3 p, Vector3 a, Vector3 b)
    {
        p.y = a.y = b.y = 0f;
        Vector3 ab = b - a;
        return (a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(.0001f, ab.sqrMagnitude)) - p).magnitude;
    }

    public float RestOf(ArenaUnit who) => who.team == 1 ? Grades[grade].rest : Grades[1].rest;

    // ---- The villagers' arrows ----

    sealed class Arrow { public Transform body; public Vector3 speed; public ArenaUnit by; public float born; }
    readonly List<Arrow> arrows = new();
    const float ArrowSpeed = 15f, ArrowDrop = 5f, ArrowHurt = 11f;
    static Material trail;

    public void Loose(ArenaUnit by, ArenaUnit at, Vector3 from)
    {
        Transform like = by.fighter.Arrow;
        if (like == null) return;
        // Ahead of somebody who runs, and not always right.
        Vector3 aim = at.Centre; float time = (aim - from).magnitude / ArrowSpeed;
        float stray = by.team == 1 ? Grades[grade].stray : Grades[1].stray;
        aim += at.Pace * time * .8f + new Vector3(Random.Range(-stray, stray), Random.Range(-.15f, .2f), Random.Range(-stray, stray));
        Vector3 speed = (aim - from) / time + Vector3.up * (ArrowDrop * time * .5f);
        var body = Instantiate(like.gameObject).transform;
        body.localScale = like.lossyScale;
        body.gameObject.SetActive(true);
        body.SetPositionAndRotation(from, Quaternion.LookRotation(speed));
        var tail = body.gameObject.AddComponent<TrailRenderer>();
        if (trail == null) trail = HuntArt.Material(HuntArt.Ribbon, .4f, false);
        tail.sharedMaterial = trail; tail.time = .16f; tail.startWidth = .09f; tail.endWidth = 0f; tail.minVertexDistance = .1f;
        Color c = Colour(by.team); tail.startColor = new Color(c.r, c.g, c.b, .8f); tail.endColor = new Color(c.r, c.g, c.b, 0f);
        tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        arrows.Add(new Arrow { body = body, speed = speed, by = by, born = Time.time });
        HuntSounds.Play(HuntSounds.Kind.Bow, from, .28f);
    }

    void Fly(float dt)
    {
        for (int i = arrows.Count - 1; i >= 0; i--)
        {
            Arrow a = arrows[i];
            Vector3 from = a.body.position;
            a.speed += Vector3.down * (ArrowDrop * dt);
            Vector3 to = from + a.speed * dt;
            bool done = to.y < Middle.y || Time.time - a.born > 2.5f || !Open(from, to) && to.y < Middle.y + 1f;
            foreach (ArenaUnit u in units)
            {
                if (done || u.team == a.by.team || u.Out) continue;
                if (Away(u.At, from, to) > u.Radius + .14f || to.y > u.At.y + u.height + .1f) continue;
                u.Hurt(ArrowHurt * (a.by.team == 1 ? Grades[grade].hurt : 1f), a.by, Vector3.Lerp(from, to, .5f));
                done = true;
            }
            if (done) { if (to.y < Middle.y) HuntEffects.Stop(new Vector3(to.x, Middle.y, to.z), Vector3.up, new Color(.86f, .7f, .48f)); Destroy(a.body.gameObject); arrows.RemoveAt(i); }
            else a.body.SetPositionAndRotation(to, Quaternion.LookRotation(a.speed));
        }
    }

    // ---- The coloured ring under everybody ----

    public static Color Colour(int team) => team == 0 ? new Color(.2f, .72f, .86f) : new Color(.98f, .42f, .32f);
    static readonly Mesh[] rings = new Mesh[2];
    static Material ringMaterial;

    public static Transform Ring(Transform under, int team, float wide)
    {
        if (ringMaterial == null) ringMaterial = HuntArt.Material(HuntArt.Hoop.texture, .15f, false, 3000);
        if (rings[team] == null)
        {
            Color c = Colour(team); c.a = .85f;
            rings[team] = new Mesh { name = "Lingkar Tim", vertices = new Vector3[] { new(-.5f, 0f, -.5f), new(-.5f, 0f, .5f), new(.5f, 0f, .5f), new(.5f, 0f, -.5f) }, uv = new Vector2[] { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) }, colors = new[] { c, c, c, c }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
        }
        var go = new GameObject("Lingkar Tim", typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = rings[team];
        var look = go.GetComponent<MeshRenderer>();
        look.sharedMaterial = ringMaterial; look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.position = under.position + Vector3.up * .05f;
        go.transform.localScale = Vector3.one * wide;
        return go.transform;
    }
}
