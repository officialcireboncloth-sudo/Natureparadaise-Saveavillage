using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The part of a wild animal that can be hunted: level, HP, the body that arrows meet, the bar over its head and what it
/// leaves behind. The animal's own script (<see cref="HostileWildlife"/>, <see cref="AmbientWildlife"/>,
/// <see cref="WolfPack"/>) moves it, reads <see cref="HurtAt"/> to react, and hands over to <see cref="Carcass"/> when
/// it is down. No colliders: hits are measured against the body line, so nothing is added to the physics.
/// </summary>
public sealed class Quarry
{
    public const int MaxLevel = 15;
    /// <summary>0..1 from the weakest to the strongest; everything an animal can do grows along this.</summary>
    public static float SkillOf(int level) => (level - 1) / (MaxLevel - 1f);
    const float LieSeconds = 60f, CollectReach = 1.7f, BarSeconds = 6f;

    /// <summary>Every animal around the player that can be hit now.</summary>
    public static readonly List<Quarry> All = new();
    /// <summary>The animal the player is aiming at, and since when (Time.time).</summary>
    public static Quarry AimedAt { get; private set; }
    public static float AimedSince { get; private set; }

    // The hunted places of the own wilderness and those of the farm being visited are kept apart.
    static readonly Dictionary<long, int> killedAtHome = new(), killedAway = new();
    static Dictionary<long, int> killedOn => WildShare.World == 2 ? killedAway : killedAtHome;
    public static void BeginVisit() => killedAway.Clear();
    static int lastId;
    public static int NextId() => ++lastId;
    /// <summary>The same in the owner's game and in that of the guests.</summary>
    public int Id { get; private set; }
    /// <summary>Lives in the owner's game: hits are told there, and it does what that game says.</summary>
    public bool Remote { get; private set; }
    static Vector3 noiseAt;
    static float noiseUntil, noiseReach;

    public string Name { get; private set; }
    public int Level { get; private set; } = 1;
    public float MaxHealth { get; private set; }
    public float Health { get; private set; }
    public bool Dead => Health <= 0f;
    public float Share => Health / Mathf.Max(1f, MaxHealth);
    /// <summary>When it was last hit (Time.time), and from where.</summary>
    public float HurtAt { get; private set; } = -100f;
    public Vector3 HurtFrom { get; private set; }
    public Vector3 Velocity { get; private set; }
    /// <summary>1 = open target; an animal under water sets this lower.</summary>
    public float Cover = 1f;
    /// <summary>Shows name, level and HP now (a predator that is after the player).</summary>
    public bool Roused;

    // ---- No strength left: it lies down for a while and the player can nurse or end it (MercyPrompt) ----

    /// <summary>At this share of its HP an animal that can be nursed gives in, once.</summary>
    public const float WeakShare = .35f;
    const float WeakSeconds = 18f;
    public WildKind Kind { get; private set; }
    float weakUntil = -1f;
    bool gaveIn, rise;
    string weakName;
    static bool explained;
    public bool Weak => weakUntil > Time.time && !Dead && !Gone;
    /// <summary>1..0: how much of the time to decide is left.</summary>
    public float WeakLeft => Mathf.Clamp01((weakUntil - Time.time) / WeakSeconds);
    /// <summary>Became a companion: its own script puts it away.</summary>
    public bool Gone { get; private set; }
    public void Take() { Gone = true; Roused = false; bar?.Hide(); }
    /// <summary>True once when it was left alone and has got up again.</summary>
    public bool Rose()
    {
        if (!rise || Weak || Dead) return false;
        rise = false;
        Health = Mathf.Max(Health, Mathf.Round(MaxHealth * .5f));
        return true;
    }

    /// <summary>A companion is barking at it: until then it goes for that one instead of the player.</summary>
    float luredUntil;
    public void Lure(float seconds, PersonalAnimal by) { luredUntil = Mathf.Max(luredUntil, Time.time + seconds); Decoy = by; }
    /// <summary>The companion that draws it away.</summary>
    public PersonalAnimal Decoy { get; private set; }
    public bool Lured => Time.time < luredUntil && Decoy != null && Decoy.Guards;
    /// <summary>What a predator is after now: the player, or the dog that draws it away.</summary>
    public Vector3 Prey(Transform player) => Lured ? Decoy.transform.position : player.position;

    readonly Transform root;
    float length, height, diedAt, fallSide, lastMove;
    Vector3 lastPosition;
    Quaternion fallFrom;
    int meat, hide, fang;
    bool told, collected;
    HeadBar bar;

    public Quarry(Transform root) => this.root = root;

    public Transform Root => root;
    float Scale => root.lossyScale.y;
    public Vector3 Centre => root.position + root.up * (height * .55f * Scale);
    /// <summary>Half the body's length in metres.</summary>
    public float Radius => length * .5f * Scale;

    /// <summary>Alive and well again, for an animal that has just been put into the world. Length and height are unscaled metres.</summary>
    public void Begin(string name, int level, float health, float bodyLength, float bodyHeight, int meatCount, int hideCount, int fangCount, WildKind kind = WildKind.None)
    {
        Level = Mathf.Clamp(level, 1, MaxLevel);
        Name = Level >= 13 ? "Raja " + name : Level >= 9 ? name + " Buas" : name;
        MaxHealth = Health = Mathf.Round(health * (1f + .14f * (Level - 1)));
        length = bodyLength; height = bodyHeight;
        int more = Level / 5;
        meat = meatCount + (meatCount > 0 ? more : 0);
        hide = hideCount + (hideCount > 0 ? more : 0);
        fang = Level >= 3 && fangCount > 0 ? fangCount + more : 0;
        HurtAt = luredUntil = -100f;
        Cover = 1f;
        Roused = told = collected = gaveIn = rise = Gone = false;
        Kind = kind;
        Id = NextId();
        Remote = false;
        weakUntil = -1f;
        weakName = null;
        Decoy = null;
        lastPosition = root.position;
        lastMove = Time.time;
        Velocity = Vector3.zero;
        if (!All.Contains(this)) All.Add(this);
    }

    public void Lead(int id) { Id = id; Remote = true; }

    /// <summary>How it is in the owner's game.</summary>
    public void Follow(WildShare.Note note)
    {
        if (Dead) return;
        if (note.health <= 0f)
        {
            Health = 0f;
            diedAt = Time.time;
            fallFrom = root.rotation;
            fallSide = Id % 2 == 0 ? 1f : -1f;
            weakUntil = -1f;
            Roused = false;
            if (Time.time - HurtAt < 2f) HuntSounds.Play(HuntSounds.Kind.Down, Centre, .6f);
            return;
        }
        if (note.health < Health) HurtAt = Time.time;
        // The own hit is still on its way there.
        if (note.health <= Health || Time.time - struckAt > .7f) Health = note.health;
        weakUntil = note.weak ? Time.time + 2f : -1f;
        gaveIn |= note.weak;
        Roused = note.roused;
        Cover = note.under ? 0f : 1f;
    }
    float struckAt = -100f;

    /// <summary>The animal leaves the world (put back in its pool).</summary>
    public void End()
    {
        All.Remove(this);
        if (AimedAt == this) AimedAt = null;
        if (Dead) bar?.Empty(); else bar?.Hide();
        HuntingWeapons.Release(root);
    }

    // ---- Hits ----

    /// <summary>The first animal a flying thing meets between two points. head: it hit the front of the body.</summary>
    public static bool Sweep(Vector3 from, Vector3 to, float radius, out Quarry quarry, out float along, out bool head)
    {
        quarry = null; along = 1f; head = false;
        foreach (Quarry q in All)
        {
            if (q.Dead || q.Cover <= 0f || q.root == null) continue;
            Vector3 centre = q.Centre;
            float scale = q.Scale, reach = q.length * scale;
            if ((Closest(from, to, centre) - centre).sqrMagnitude > (reach + radius) * (reach + radius)) continue;
            Vector3 axis = q.root.forward * (q.length * .4f * scale);
            float body = Mathf.Clamp(q.height * .34f, .14f, .6f) * scale + radius;
            float distance = Segments(from, to, centre - axis, centre + axis, out float s, out float t);
            if (distance > body || s >= along && quarry != null) continue;
            quarry = q; along = s; head = t > .82f;
        }
        return quarry != null;
    }

    /// <summary>The animal nearest to a line of sight, within an angle (degrees) and range; for aiming without a mouse.</summary>
    public static Quarry InSight(Vector3 from, Vector3 direction, float angle, float range)
    {
        Quarry best = null;
        float least = float.MaxValue;
        foreach (Quarry q in All)
        {
            if (q.Dead || q.Cover <= 0f || q.root == null) continue;
            Vector3 to = q.Centre - from;
            float distance = to.magnitude, off = Vector3.Angle(new Vector3(to.x, 0f, to.z), new Vector3(direction.x, 0f, direction.z));
            if (distance > range || off > angle) continue;
            float cost = off * .4f + distance;
            if (cost < least) { least = cost; best = q; }
        }
        return best;
    }

    public static void SetAim(Quarry quarry)
    {
        if (quarry == AimedAt) return;
        AimedAt = quarry;
        AimedSince = Time.time;
    }

    /// <summary>Takes HP. Returns what was really taken.</summary>
    public float Hit(float damage, Vector3 from, Vector3 point, bool head)
    {
        if (Dead) return 0f;
        float raw = damage;
        damage = Mathf.Max(1f, Mathf.Round(damage * (head ? 1.35f : 1f) * Cover));
        Health = Mathf.Max(0f, Health - damage);
        HurtAt = Time.time;
        HurtFrom = from;
        if (Remote)
        {
            struckAt = Time.time;
            Health = Mathf.Max(1f, Health);
            CoopSession.Struck(this, raw, point, head);
            return damage;
        }
        Noise(root.position, 9f);
        if (Health > 0f)
        {
            if (Kind == WildKind.None || gaveIn || Share > WeakShare) return damage;
            gaveIn = rise = true;
            weakUntil = Time.time + WeakSeconds;
            Roused = false;
            if (!explained) { explained = true; GameplayInfoPanel.Notify($"{Name} lemah! Dekati untuk merawatnya jadi hewanmu, atau habisi.", 4f); }
            return damage;
        }
        diedAt = Time.time;
        fallFrom = root.rotation;
        fallSide = Vector3.Dot(root.right, root.position - from) >= 0f ? -1f : 1f;
        Noise(root.position, 16f);
        return damage;
    }

    // ---- Noise: an arrow landing close by scares animals that have not seen the player ----

    public static void Noise(Vector3 at, float reach)
    {
        if (Time.time < noiseUntil && reach < noiseReach) return;
        noiseAt = at; noiseReach = reach; noiseUntil = Time.time + .3f;
    }

    public static bool Heard(Vector3 at, out Vector3 from)
    {
        from = noiseAt;
        return Time.time < noiseUntil && (at - noiseAt).sqrMagnitude < noiseReach * noiseReach;
    }

    // ---- Hunted places stay empty until the next day ----

    static int Today => TimeManager.Instance != null ? TimeManager.Instance.day : 0;
    /// <summary>kind keeps the grids of the different animals apart.</summary>
    public static bool HuntedToday(int kind, long cell) => killedOn.TryGetValue(cell * 7 + kind, out int day) && day == Today;
    /// <summary>False while one wilderness is put away for another.</summary>
    public static bool Marking = true;
    public static void MarkHunted(int kind, long cell)
    {
        if (!Marking) return;
        if (killedOn.Count > 400) killedOn.Clear();
        killedOn[cell * 7 + kind] = Today;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { explained = false; All.Clear(); killedAtHome.Clear(); killedAway.Clear(); Marking = true; AimedAt = null; noiseUntil = 0f; }

    /// <summary>How dangerous a place is, 1..15: every spot has its own animal, another one each day. Weak ones are common,
    /// the strongest rare; the swamp and the night add to it.</summary>
    public static int LevelAt(Vector3 at, float chance)
    {
        chance = Mathf.Repeat(chance + Today * .618034f, 1f);
        int level = 1 + Mathf.FloorToInt(Mathf.Pow(chance, 2f) * 12.99f);
        if (WetlandDecor.InSwamp(at)) level += 2;
        if (Night) level += 2;
        return Mathf.Clamp(level, 1, MaxLevel);
    }

    /// <summary>Stronger ones are bigger too, so they can be told apart from afar.</summary>
    public static float SizeOf(int level) => Mathf.Lerp(.94f, 1.22f, SkillOf(level));

    public static bool Night
    {
        get { int hour = TimeManager.Instance != null ? TimeManager.Instance.hour : 12; return hour >= 19 || hour < 5; }
    }

    // ---- Down: it lies there until the player comes to collect ----

    /// <summary>Runs instead of the animal's own moves once it is dead. False when it can be taken away.</summary>
    public bool Carcass(Transform player)
    {
        float t = Time.time - diedAt;
        float ground = FishingWaterSurface.GroundHeight(root.position);
        bool wet = FishingWaterSurface.TrySample(root.position, out float surface, out _);
        float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .45f));
        root.rotation = fallFrom * Quaternion.Euler(0f, 0f, 86f * fallSide * fall);
        Vector3 at = root.position;
        float rest = Mathf.Max(float.IsNegativeInfinity(ground) ? at.y : ground, wet ? surface - .12f : float.MinValue);
        // Lying on its side the body is about a third of its height thick.
        at.y = Mathf.Lerp(at.y, rest + height * Scale * .16f * fall, 1f - Mathf.Exp(-10f * Time.deltaTime));
        root.position = at;
        if (Remote) return true; // who gets it is decided in the owner's game
        if (collected) return Shrink(diedAt);
        Vector3 to = player.position - at;
        bool near = Mathf.Abs(to.y) < 2.5f && new Vector2(to.x, to.z).magnitude < CollectReach + length * Scale * .3f + (wet ? 2.5f : 0f);
        if (t > .8f && near && Collect(player)) { collected = true; diedAt = Time.time; return true; }
        return t < LieSeconds;
    }

    bool Shrink(float since)
    {
        float k = (Time.time - since) / .25f;
        root.localScale *= Mathf.Clamp01(1f - Time.deltaTime * 14f);
        return k < 1f;
    }

    bool Collect(Transform player)
    {
        if (WildShare.Guest(player) is { } guest)
        {
            CoopSession.GiveLoot(guest, meat, hide, fang);
            meat = hide = fang = 0;
            return true;
        }
        var bag = player.GetComponent<Inventory>();
        if (bag == null) return false;
        HuntingItems items = HuntingItems.Load();
        if (items == null) return true;
        bool Take(ItemSO item, ref int count)
        {
            if (item == null || count <= 0) return true;
            if (!bag.CanAdd(item, count) || !bag.Add(item, count)) return false;
            GameplayInfoPanel.NotifyItem(bag, item, count);
            count = 0;
            return true;
        }
        bool all = Take(items.meat, ref meat) & Take(items.hide, ref hide) & Take(items.fang, ref fang);
        if (all) { HuntSounds.Play(HuntSounds.Kind.Collect, root.position, .5f); FarmActionEffects.Burst(FarmEffect.Harvest, Centre, sound: false); }
        else if (!told) { told = true; GameplayInfoPanel.Notify("Tas penuh. Kosongkan dulu untuk mengambil hasil buruan.", 2.5f); }
        return all;
    }

    // ---- Name, level and HP over the head ----

    public void Track(Camera view)
    {
        float dt = Time.time - lastMove;
        if (dt > .1f)
        {
            Velocity = Vector3.ClampMagnitude((root.position - lastPosition) / dt, 12f);
            lastPosition = root.position;
            lastMove = Time.time;
        }
        bool show = view != null && !Dead && !Gone && Cover > 0f && (Roused || Weak || Time.time - HurtAt < BarSeconds || AimedAt == this);
        if (!show) { if (Dead) bar?.Empty(); else bar?.Hide(); return; }
        bar ??= new HeadBar(false);
        bar.Show(view, root.position + Vector3.up * (height * Scale + .2f), Health, MaxHealth, Level, Weak ? weakName ??= Name + " · lemah" : Name, Kind != WildKind.None && !gaveIn ? WeakShare : 0f, Weak);
    }

    // ---- Geometry ----

    static Vector3 Closest(Vector3 a, Vector3 b, Vector3 p)
    {
        Vector3 ab = b - a;
        return a + ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
    }

    // Shortest distance between two line pieces; s and t say where along each (0..1).
    static float Segments(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float s, out float t)
    {
        Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
        float a = Mathf.Max(1e-6f, d1.sqrMagnitude), e = Mathf.Max(1e-6f, d2.sqrMagnitude), f = Vector3.Dot(d2, r);
        float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), denominator = a * e - b * b;
        s = denominator > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denominator) : 0f;
        t = (b * s + f) / e;
        if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
        else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
        return Vector3.Distance(p1 + d1 * s, p2 + d2 * t);
    }
}
