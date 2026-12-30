using System.Collections.Generic;
using TMPro;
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

    static readonly Dictionary<long, int> killedOn = new();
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

    /// <summary>A dog is barking at it: until then it goes for the dog instead of the player.</summary>
    float luredUntil;
    public void Lure(float seconds) => luredUntil = Mathf.Max(luredUntil, Time.time + seconds);
    public bool Lured => Time.time < luredUntil && PersonalAnimal.Guardian != null;
    /// <summary>What a predator is after now: the player, or the dog that draws it away.</summary>
    public Vector3 Prey(Transform player) => Lured ? PersonalAnimal.Guardian.transform.position : player.position;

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
    public void Begin(string name, int level, float health, float bodyLength, float bodyHeight, int meatCount, int hideCount, int fangCount)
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
        Roused = told = collected = false;
        lastPosition = root.position;
        lastMove = Time.time;
        Velocity = Vector3.zero;
        if (!All.Contains(this)) All.Add(this);
    }

    /// <summary>The animal leaves the world (put back in its pool).</summary>
    public void End()
    {
        All.Remove(this);
        if (AimedAt == this) AimedAt = null;
        bar?.Hide();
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
        damage = Mathf.Max(1f, Mathf.Round(damage * (head ? 1.35f : 1f) * Cover));
        Health = Mathf.Max(0f, Health - damage);
        HurtAt = Time.time;
        HurtFrom = from;
        Noise(root.position, 9f);
        HitNumbers.Show(point + Vector3.up * .25f, head ? $"Tepat! {damage:0}" : damage.ToString("0"), head);
        if (Health > 0f) return damage;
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
    public static void MarkHunted(int kind, long cell)
    {
        if (killedOn.Count > 400) killedOn.Clear();
        killedOn[cell * 7 + kind] = Today;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { All.Clear(); killedOn.Clear(); AimedAt = null; noiseUntil = 0f; }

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
        bool show = view != null && !Dead && Cover > 0f && (Roused || Time.time - HurtAt < BarSeconds || AimedAt == this);
        if (!show) { bar?.Hide(); return; }
        // Not under the animal: it must not turn or scale with it.
        bar ??= new HeadBar(root.parent, new Color(.88f, .31f, .27f));
        bar.Show(view, root.position + Vector3.up * (height * Scale + .32f), Share, Level, Name);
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

/// <summary>Name, level and HP over a head: wild animals (<see cref="Quarry"/>) and the dog that guards the player.</summary>
public sealed class HeadBar
{
    const float BarWidth = .9f;
    static string LevelColour(int level) => level switch { < 4 => "#BFE8A0", < 7 => "#F4E08A", < 10 => "#FFC06B", < 13 => "#FF8F5E", _ => "#FF6B6B" };

    readonly Transform bar;
    Transform fill, plaque;
    TextMeshPro label;
    int shownLevel = -1;
    string shownName;

    public void Hide() { if (bar != null && bar.gameObject.activeSelf) bar.gameObject.SetActive(false); }

    /// <summary>level 0 shows only the name.</summary>
    public void Show(Camera view, Vector3 at, float share, int level, string name)
    {
        if (bar == null) return;
        if (!bar.gameObject.activeSelf) bar.gameObject.SetActive(true);
        if (shownLevel != level || shownName != name)
        {
            shownLevel = level; shownName = name;
            label.text = level > 0 ? $"<color={LevelColour(level)}>Lv.{level}</color> {name}" : name;
            plaque.localScale = new Vector3(label.GetPreferredValues(label.text).x + .12f, .22f, 1f);
        }
        // About the same size on the screen near and far in the third person view.
        float size = view.orthographic ? view.orthographicSize / 5f : Mathf.Clamp(Vector3.Distance(view.transform.position, at) / 9f, .35f, 2.2f);
        bar.SetPositionAndRotation(at, view.transform.rotation);
        bar.localScale = Vector3.one * size;
        fill.localScale = new Vector3(BarWidth * share, .07f, 1f);
        fill.localPosition = new Vector3(-BarWidth * .5f * (1f - share), 0f, -.01f);
    }

    static Sprite white;
    static Material above;
    // Tall grass must not hide the bar.
    static Material Above()
    {
        if (above != null) return above;
        above = new Material(Shader.Find("UI/Default")) { renderQueue = 3900 };
        above.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
        return above;
    }
    public HeadBar(Transform parent, Color colour)
    {
        if (white == null)
        {
            var texture = Texture2D.whiteTexture;
            white = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), texture.width);
        }
        bar = new GameObject("HP").transform;
        bar.SetParent(parent, false);
        Transform Plate(string name, Color colour, Vector3 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bar, false);
            go.transform.localScale = scale;
            var plate = go.AddComponent<SpriteRenderer>();
            plate.sprite = white; plate.color = colour; plate.sortingOrder = order; plate.sharedMaterial = Above();
            return go.transform;
        }
        Plate("Back", new Color(.13f, .1f, .09f, .82f), new Vector3(BarWidth + .05f, .12f, 1f), 40);
        fill = Plate("Fill", colour, new Vector3(BarWidth, .07f, 1f), 41);
        var text = new GameObject("Name");
        text.transform.SetParent(bar, false);
        text.transform.localPosition = new Vector3(0f, .19f, 0f);
        plaque = Plate("Name Back", new Color(.13f, .1f, .09f, .62f), Vector3.one, 40);
        plaque.localPosition = new Vector3(0f, .19f, .01f);
        label = text.AddComponent<TextMeshPro>();
        label.fontSize = 1.7f;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.font = ConnectStyle.Sans;
        label.fontStyle = FontStyles.Bold;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.sortingOrder = 42;
        label.fontMaterial.SetFloat("unity_GUIZTestMode", (float)UnityEngine.Rendering.CompareFunction.Always);
        // After its plaque, whatever the two are sorted by.
        label.fontMaterial.renderQueue = 3950;
        label.GetComponent<MeshRenderer>().sortingOrder = 42;
        label.rectTransform.sizeDelta = new Vector2(3f, .3f);
    }
}
