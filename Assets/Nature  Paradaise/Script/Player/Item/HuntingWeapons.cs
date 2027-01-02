using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bow, spear and slingshot, used with F, the left mouse button or the one mobile button. A tap is the quick attack: the
/// bow and slingshot snap off a weak short shot, the spear stabs. Holding is the strong one: the longer the draw, the
/// farther and harder, and a full draw hits hardest of all. Nothing aims by itself: from above the shot goes to the mouse
/// cursor, or where the mobile button is dragged to; in third person to the middle of the screen, where the right mouse
/// button aims without drawing. Only a finger that did not drag gets help: it shoots at the animal in front. A running
/// animal has to be led by the player. Arrows and spears are used up one by one; those that miss or stick in an animal can
/// be picked up again. Wild animals only (<see cref="Quarry"/>):
/// farm animals, pets and people are never hit. The arms are posed by PlayerHeldTools.Weapon.cs.
/// </summary>
[DefaultExecutionOrder(-40)]
public sealed class HuntingWeapons : MonoBehaviour
{
    sealed class Kind
    {
        public float drawSeconds, leastDamage, mostDamage, leastSpeed, mostSpeed, gravity, rest;
        public string cost;
    }

    // A full shot does 12 (bow) or 11 (slingshot): three or four of them for any animal of level 1 (33..44 HP, see Begin
    // in Quarry's animals), five or six quick taps. The spear does 34, but it is heavy: slow to draw, slow and steep in
    // the air, tiring, and the arm only stays steady for SteadySeconds at full draw.
    static readonly Kind Bow = new() { drawSeconds = .85f, leastDamage = 7f, mostDamage = 9.3f, leastSpeed = 14f, mostSpeed = 34f, gravity = 7f, cost = "hunt_bow", rest = .35f };
    static readonly Kind Spear = new() { drawSeconds = 1.1f, leastDamage = 14f, mostDamage = 26f, leastSpeed = 8f, mostSpeed = 17f, gravity = 11f, cost = "hunt_spear", rest = .9f };
    static readonly Kind Sling = new() { drawSeconds = .5f, leastDamage = 6.3f, mostDamage = 8.5f, leastSpeed = 14f, mostSpeed = 28f, gravity = 8f, cost = "hunt_sling", rest = .22f };
    const float StabDamage = 16f, StabReach = 1.7f, StabSeconds = .5f, StabRest = .75f, StabContact = .17f;
    const float SteadySeconds = .8f, TiredSeconds = 1f;
    /// <summary>The spear leaves the hand this long after letting go; the whole throw takes CastSeconds.</summary>
    public const float CastDelay = .13f, CastSeconds = .55f;
    const float TapSeconds = .2f, StuckSeconds = 60f, PickReach = 1.5f;
    // A tap draws only this far, but quickly; a full draw is worth more than the time it takes.
    const float QuickDraw = .36f, QuickSeconds = .16f, FullBonus = 1.3f;
    const int MostStuck = 14;
    // Energy (StaminaActions.csv) follows the draw: a tap costs half of a full shot, and an animal brought down gives some back.
    const float KillReturn = 1.5f;
    static float Energy(Kind kind, float draw) => StaminaBalance.Current.Cost(kind.cost) * Mathf.Lerp(.5f, 1f, Mathf.InverseLerp(QuickDraw, 1f, draw));
    void Reward() { if (!Free) status?.RestoreStamina(KillReturn); }

    sealed class Shot
    {
        public Transform body;
        public TrailRenderer trail;
        public PlayerToolType tool;
        public Vector3 velocity;
        public float damage, gravity, born, stuckAt;
        public bool stuck, live, full;
        public float nextSpark;
        public Transform holder;
    }

    static HuntingWeapons instance;
    readonly List<Shot> shots = new();
    readonly RaycastHit[] hits = new RaycastHit[10];

    PlayerToolHotbar hotbar;
    PlayerController player;
    PlayerHeldTools hands;
    PlayerStatusSystem status;
    Inventory bag;
    Camera view;
    // 0 = the arm holds the spear still, 1 = it shakes: held at full draw for too long.
    float shaky;
    bool fullTold;
    Vector3 Tip => Shoulder + aim * .8f;
    float nextSearch, heldSince, draw, restUntil, stabAt = -10f, shotAt = -10f, castAt = -10f, nextGripe;
    bool drawing, casting, quick, stabHit, byMouse, mobileHeld, mobileDragged, inReach = true;
    // A thrown spear leaves the bag when the throwing arm has come down, so the last one does not cut the move short.
    int owed, owedSlot = -1;
    float owedAt, spearAwayUntil = -10f;
    Vector2 mobileDrag;
    float hitAt = -10f;
    bool hitHead;
    Vector3 aimPoint, aim = Vector3.forward;
    Quarry target;

    /// <summary>A hunting weapon is in the hand and can be used.</summary>
    public static bool Equipped { get; private set; }
    /// <summary>Drawing, or aiming in third person: the body faces the target.</summary>
    public static bool Aiming { get; private set; }
    public static bool IsWeapon(PlayerToolType tool) => tool is PlayerToolType.Bow or PlayerToolType.Spear or PlayerToolType.Slingshot;

    // For the arms (PlayerHeldTools.Weapon.cs).
    public static float Draw => instance != null ? instance.draw : 0f;
    public static float Raised { get; private set; }
    public static Vector3 Aim => instance != null ? instance.aim : Vector3.forward;
    public static float SinceShot => instance != null ? Time.time - instance.shotAt : 10f;
    public static float SinceCast => instance != null ? Time.time - instance.castAt : 10f;
    /// <summary>0..1 through a stab, -1 when there is none.</summary>
    public static float Stab => instance != null && Time.time - instance.stabAt < StabSeconds ? (Time.time - instance.stabAt) / StabSeconds : -1f;
    /// <summary>The spear has just been thrown; the hand is empty until the next one is taken.</summary>
    public static bool SpearAway => instance != null && Time.time < instance.spearAwayUntil;
    /// <summary>Something is laid on the string: there is ammunition and it is being drawn.</summary>
    public static bool Loaded => instance != null && instance.drawing;

    // Test helpers.
    public static bool DebugHold, DebugFree;
    static bool lent;
    static bool Free => DebugFree || lent;
    /// <summary>In the arena arrows and energy are free. Given back, what was lent disappears from the ground.</summary>
    public static void Lend(bool on)
    {
        if (lent && !on && instance != null) for (int i = instance.shots.Count - 1; i >= 0; i--) instance.Remove(i);
        lent = on;
    }

    public static Vector3? DebugTarget;
    /// <summary>Stands in for the mouse (screen pixels).</summary>
    public static Vector2? DebugPointer;
    public static string DebugReport => instance == null ? "-" : $"alat {instance.hotbar?.SelectedTool} siap {Equipped} bidik {Aiming} tarik {instance.draw:0.00} terbang {instance.Flying()} menancap {instance.shots.Count - instance.Flying()} tombak lepas {SpearAway}";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Senjata Berburu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HuntingWeapons>();
        DebugHold = DebugFree = lent = false;
        DebugTarget = null;
        DebugPointer = null;
    }

    void OnDisable() { HideCursor(false); Equipped = Aiming = false; Raised = 0f; if (player != null) player.AimDirection = Vector3.zero; }

    int Flying() { int n = 0; foreach (Shot s in shots) if (!s.stuck) n++; return n; }

    static Kind Of(PlayerToolType tool) => tool == PlayerToolType.Bow ? Bow : tool == PlayerToolType.Spear ? Spear : Sling;
    static ItemSO Ammo(PlayerToolType tool)
    {
        HuntingItems items = HuntingItems.Load();
        return items == null ? null : tool == PlayerToolType.Bow ? items.arrow : tool == PlayerToolType.Slingshot ? items.stone : items.spear;
    }

    int AmmoLeft(PlayerToolType tool)
    {
        if (Free) return 99;
        ItemSO ammo = Ammo(tool);
        int left = ammo != null && bag != null ? bag.GetCount(ammo) : 0;
        return tool == PlayerToolType.Spear ? Mathf.Max(0, left - owed) : left;
    }

    void Settle(bool now)
    {
        if (owed <= 0 || !now && Time.time < owedAt) return;
        ItemSO item = Ammo(PlayerToolType.Spear);
        // The place in the hotbar is kept for the one that is picked up again.
        owedSlot = -1;
        for (int i = 0; i < bag.HotbarSlotCount; i++) if (bag.GetSlot(i)?.item == item) owedSlot = i;
        bag.Remove(item, Mathf.Min(owed, bag.GetCount(item)));
        owed = 0;
    }

    void Update()
    {
        if (player == null)
        {
            Equipped = Aiming = drawing = false;
            Raised = 0f;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
            hotbar = player.GetComponent<PlayerToolHotbar>();
            hands = player.GetComponent<PlayerHeldTools>();
            status = player.GetComponent<PlayerStatusSystem>();
            bag = player.GetComponent<Inventory>();
        }
        if (hotbar == null || hands == null) return;
        Settle(false);
        if (view == null || !view.isActiveAndEnabled) view = Camera.main;
        float dt = Time.deltaTime, now = Time.time;
        foreach (Quarry q in Quarry.All) q.Track(view);

        PlayerToolType tool = hotbar.SelectedTool;
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        Equipped = IsWeapon(tool) && !inside && view != null && hands.ActiveVisual != null && hotbar.isActiveAndEnabled &&
            !player.IsRiding && !player.IsCarrying && (status == null || !status.IsFainted);
        bool blocked = GameplayInput.BlocksMovement || player.IsMovementLocked;
        if (!Equipped || blocked)
        {
            // Put away or a menu opened: the string is let down, nothing is shot.
            drawing = Aiming = casting = quick = false;
            HuntSounds.StopDraw();
            draw = 0f;
            mobileHeld = mobileDragged = false;
        }
        else Use(tool, now, dt);
        if (!Equipped || !Aiming && !drawing) { target = null; Quarry.SetAim(null); }

        // Up quickly, down without haste, after the follow-through.
        // A tap with the spear is a stab: it does not go up over the shoulder first.
        bool busy = drawing && (tool != PlayerToolType.Spear || now - heldSince > TapSeconds) || Aiming || casting || now - shotAt < .42f || now - castAt < CastSeconds || Stab >= 0f;
        Raised = Mathf.MoveTowards(Raised, Equipped && busy ? 1f : 0f, dt / (!busy ? .38f : Stab >= 0f ? .1f : .24f));
        Vector3 level = new(aim.x, 0f, aim.z);
        player.AimDirection = Equipped && !blocked && (Aiming || drawing || casting || Stab >= 0f || now - shotAt < .35f) && level.sqrMagnitude > .001f ? level.normalized : Vector3.zero;
        if (dt > 0f) { Fly(dt, now); Fetch(now); }
        Sights(tool);
    }

    // ---- Drawing and letting go ----

    bool Pressed(out bool mouse)
    {
        mouse = false;
        if (DebugHold || mobileHeld) return true;
        if (GameplayInput.GetKeyDown(KeyCode.F) && WorldInteractionPrompt.AllowsAction(this)) return true;
        if (Application.isMobilePlatform || Input.touchCount > 0 || !GameplayInput.GetMouseButtonDown(0)) return false;
        if (Cursor.lockState != CursorLockMode.Locked && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
        mouse = true;
        return true;
    }

    bool Held() => DebugHold || mobileHeld || (byMouse ? GameplayInput.GetMouseButton(0) : GameplayInput.GetKey(KeyCode.F));

    void Use(PlayerToolType tool, float now, float dt)
    {
        Kind kind = Of(tool);
        if (stabHit && now >= stabAt + StabContact) { stabHit = false; Strike(); }
        if (casting)
        {
            TakeAim(kind, TopDownCameraFollow.ThirdPersonActive);
            if (tool != PlayerToolType.Spear) casting = false;
            else if (now >= castAt + CastDelay) { casting = false; Shoot(tool, kind, now); }
            return;
        }
        bool third = TopDownCameraFollow.ThirdPersonActive;
        if (!drawing && now >= restUntil && Pressed(out bool mouse))
        {
            if (AmmoLeft(tool) <= 0) Gripe(tool, now);
            else if (status != null && !Free && !status.CanSpendStamina(Energy(kind, 0f))) { if (now > nextGripe) { nextGripe = now + 2f; GameplayInfoPanel.Notify("Terlalu lelah untuk membidik.", 2f); } }
            else
            {
                drawing = true;
                quick = false;
                byMouse = mouse;
                heldSince = now;
                draw = shaky = 0f;
                fullTold = false;
                if (tool != PlayerToolType.Spear) HuntSounds.StartDraw(tool == PlayerToolType.Bow ? HuntSounds.Kind.Draw : HuntSounds.Kind.DrawSling, tool == PlayerToolType.Bow ? .34f : .22f);
            }
        }
        Aiming = drawing && (tool != PlayerToolType.Spear || now - heldSince > TapSeconds) || third && !Application.isMobilePlatform && GameplayInput.GetMouseButton(1);
        if (drawing || Aiming) TakeAim(kind, third);
        if (!drawing) { draw = Mathf.MoveTowards(draw, 0f, dt / .12f); return; }

        // Second thoughts: the right button (from above) lets the string down, on a phone sliding back to the middle.
        if (!third && !Touch && GameplayInput.GetMouseButtonDown(1)) { drawing = false; HuntSounds.StopDraw(); restUntil = now + .2f; return; }
        if (quick)
        {
            // Tapped: the string still goes back a little by itself, then the shot is off.
            draw = Mathf.MoveTowards(draw, QuickDraw, dt * QuickDraw / QuickSeconds);
            if (draw < QuickDraw || Raised < .85f) return;
            drawing = quick = false;
            Shoot(tool, kind, now);
            return;
        }
        float since = now - heldSince - (tool == PlayerToolType.Spear ? TapSeconds : 0f);
        draw = Mathf.Clamp01(since / kind.drawSeconds);
        if (tool == PlayerToolType.Spear) shaky = Mathf.Clamp01((since - kind.drawSeconds - SteadySeconds) / TiredSeconds);
        if (draw > 0f)
        {
            if (shaky <= 0f) HuntEffects.Gather(Tip, draw, tool);
            if (draw >= 1f && !fullTold) { fullTold = true; HuntEffects.Full(Tip, tool); HuntSounds.Play(HuntSounds.Kind.Ready, player.transform.position, .2f); }
        }
        if (Held()) return;
        if (Cancelling) { drawing = false; HuntSounds.StopDraw(); restUntil = now + .2f; return; }
        if (tool == PlayerToolType.Spear && draw < .12f) { drawing = false; StartStab(now); return; }
        if (tool != PlayerToolType.Spear && now - heldSince <= TapSeconds) { quick = true; return; }
        drawing = false;
        // The arm swings first, then the spear flies.
        if (tool == PlayerToolType.Spear) { casting = true; castAt = now; restUntil = now + CastSeconds; return; }
        Shoot(tool, kind, now);
    }

    void Gripe(PlayerToolType tool, float now)
    {
        if (now < nextGripe) return;
        nextGripe = now + 2.5f;
        GameplayInfoPanel.Notify(tool switch
        {
            PlayerToolType.Bow => "Anak panah habis. Beli di Pandai Besi, atau pungut yang menancap di tanah.",
            PlayerToolType.Slingshot => "Batu habis. Pecahkan batu dengan palu untuk mendapat peluru ketapel.",
            _ => "Tombak habis. Beli di Pandai Besi, atau pungut yang tergeletak."
        }, 2.6f);
    }

    Vector3 Shoulder => player.transform.position + Vector3.up * 1.08f;

    static bool Touch => !DebugPointer.HasValue && (PhoneView.Active || Input.touchCount > 0);
    static Vector2 Pointer => DebugPointer ?? (Vector2)Input.mousePosition;
    // How far the finger must slide (in button widths) before it steers, and how near the middle it lets go again.
    const float DragSteers = .3f, DragLetsGo = .2f, NearAim = 3f, FarAim = 22f;
    bool Cancelling => mobileDragged && mobileDrag.magnitude < DragLetsGo && !TopDownCameraFollow.ThirdPersonActive;

    void TakeAim(Kind kind, bool third)
    {
        Vector3 from = Shoulder;
        Quarry found = null;
        if (DebugTarget.HasValue) aimPoint = DebugTarget.Value;
        else if (third)
        {
            // Whatever is exactly in the middle of the screen, from beside the player onwards.
            Transform eye = view.transform;
            float skip = Mathf.Max(0f, Vector3.Dot(from - eye.position, eye.forward)) + .4f;
            Vector3 origin = eye.position + eye.forward * skip;
            float free = World(origin, eye.forward, 60f, out RaycastHit hit) ? hit.distance : 60f;
            aimPoint = origin + eye.forward * free;
            if (Quarry.Sweep(origin, aimPoint, .02f, out found, out float along, out _)) aimPoint = origin + eye.forward * (free * along);
        }
        else if (!Touch) aimPoint = UnderPointer(out found);
        else
        {
            // Like a joystick: the way the finger was dragged from the button is the way, how far is how far.
            Vector3 way = player.FacingDirection;
            float reach = 10f;
            // A tap or a hold without steering has no way to aim: it takes the animal in front, if there is one.
            Quarry ahead = mobileDragged ? null : Quarry.InSight(from, way, 55f, 15f);
            if (mobileDrag.magnitude > DragSteers)
            {
                Vector3 right = Flat(view.transform.right).normalized, up = Flat(view.transform.up).normalized;
                way = right * mobileDrag.x + up * mobileDrag.y;
                reach = Mathf.Lerp(NearAim, FarAim, Mathf.InverseLerp(DragSteers, 1.5f, mobileDrag.magnitude));
            }
            aimPoint = ahead != null ? ahead.Centre : Lift(from + way.normalized * reach);
            found = ahead;
        }
        target = found;
        Quarry.SetAim(found);
        Vector3 to = aimPoint - from;
        if (Flat(to).magnitude > .3f) aim = Arc(to, Speed(kind), kind.gravity, out inReach);
    }

    // Body height above the ground (or the water) there.
    static Vector3 Lift(Vector3 at)
    {
        float ground = FishingWaterSurface.GroundHeight(at);
        if (FishingWaterSurface.TrySample(at, out float surface, out _)) ground = Mathf.Max(ground, surface);
        if (!float.IsNegativeInfinity(ground)) at.y = ground + .4f;
        return at;
    }

    /// <summary>The place under the cursor, seen from above: on the animal the cursor touches, else at body height over
    /// the ground. Worked out from the ground itself, so tree tops and roofs do not make the aim jump.</summary>
    Vector3 UnderPointer(out Quarry found)
    {
        Ray ray = view.ScreenPointToRay(Pointer);
        float down = Mathf.Min(ray.direction.y, -.05f), height = player.transform.position.y + .4f;
        Vector3 at = ray.origin;
        for (int i = 0; i < 6; i++)
        {
            at = ray.origin + ray.direction * ((height - ray.origin.y) / down);
            float next = Lift(at).y;
            if (Mathf.Abs(next - height) < .02f) break;
            height = Mathf.Lerp(height, next, .8f);
        }
        if (Quarry.Sweep(ray.origin, at + ray.direction * 1.2f, .02f, out found, out float along, out _))
            at = Vector3.Lerp(ray.origin, at + ray.direction * 1.2f, along);
        return at;
    }

    float Speed(Kind kind) => Mathf.Lerp(kind.leastSpeed, kind.mostSpeed, Mathf.Max(draw, .12f));

    /// <summary>The nearest thing that stops a shot: ground, trees, houses. Not people, animals or pets.</summary>
    bool World(Vector3 origin, Vector3 direction, float range, out RaycastHit nearest)
    {
        nearest = default;
        int count = Physics.RaycastNonAlloc(origin, direction, hits, range, ~(1 << 2), QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.distance >= best || hit.collider is CharacterController || hit.rigidbody != null || hit.transform.IsChildOf(player.transform)) continue;
            if (hit.collider.GetComponentInParent<AnimalController>() != null || hit.collider.GetComponentInParent<PersonalAnimal>() != null) continue;
            best = hit.distance;
            nearest = hit;
        }
        return best < float.MaxValue;
    }

    /// <summary>The direction to shoot so that the flat curve ends at the point; 40 degrees up when it is out of reach.</summary>
    static Vector3 Arc(Vector3 to, float speed, float gravity, out bool reaches)
    {
        Vector3 flat = Flat(to);
        float x = flat.magnitude, v2 = speed * speed, root = v2 * v2 - gravity * (gravity * x * x + 2f * to.y * v2);
        reaches = root >= 0f;
        float pitch = reaches ? Mathf.Atan2(v2 - Mathf.Sqrt(root), gravity * x) : 40f * Mathf.Deg2Rad;
        return flat / x * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    // ---- Shots ----

    /// <summary>How far (degrees) a shot may stray now.</summary>
    float Waver(PlayerToolType tool) => tool == PlayerToolType.Spear ? 4f * (1f - draw) + 5f * shaky : 1.6f * (1f - draw);

    void Shoot(PlayerToolType tool, Kind kind, float now)
    {
        restUntil = now + kind.rest;
        shotAt = now;
        if (!Free)
        {
            if (AmmoLeft(tool) <= 0) return;
            if (tool == PlayerToolType.Spear) { Settle(true); owed = 1; owedAt = now + CastSeconds - CastDelay; }
            else if (!bag.Remove(Ammo(tool), 1)) return;
            // Never more than there is: the shot is already off.
            float energy = Energy(kind, draw);
            if (status != null && !status.TrySpendStamina(energy)) status.TrySpendStamina(Energy(kind, 0f));
        }
        if (tool == PlayerToolType.Spear) spearAwayUntil = now + CastSeconds;
        bool full = draw >= .999f && shaky <= 0f;
        kick = 1f;
        HuntSounds.StopDraw();
        Vector3 from = Shoulder + aim * .45f;
        // A half-drawn shot wavers, a heavy spear more, and most of all from a tired arm.
        Quaternion waver = Quaternion.Euler(Random.insideUnitCircle * Waver(tool));
        Vector3 way = Quaternion.LookRotation(aim) * waver * Vector3.forward;
        Transform body = Body(tool);
        if (body == null) return;
        body.SetPositionAndRotation(from, Quaternion.LookRotation(way));
        var shot = new Shot { body = body, tool = tool, velocity = way * Speed(kind), damage = Mathf.Lerp(kind.leastDamage, kind.mostDamage, draw) * (full ? FullBonus : 1f), gravity = kind.gravity, born = now, live = true, full = full, trail = body.GetComponent<TrailRenderer>() };
        shot.trail.Clear();
        // A quick shot leaves a pale thread, a full one a bright ribbon in the colour of the weapon.
        Color ribbon = full ? HuntEffects.ColourOf(tool) : new Color(1f, .98f, .92f);
        shot.trail.time = full ? .26f : .16f;
        shot.trail.startWidth = (tool == PlayerToolType.Spear ? .2f : .13f) * (full ? 1.25f : .7f);
        shot.trail.startColor = Fade(ribbon, full ? .95f : .6f);
        shot.trail.endColor = Fade(ribbon, 0f);
        HuntEffects.Leave(Tip, way, tool, full);
        shots.Add(shot);
        HuntSounds.Play(tool == PlayerToolType.Bow ? HuntSounds.Kind.Bow : tool == PlayerToolType.Slingshot ? HuntSounds.Kind.Sling : HuntSounds.Kind.Throw, from, .5f, Mathf.Lerp(.85f, 1.1f, draw));
        if (view != null && view.TryGetComponent(out TopDownCameraFollow follow)) follow.AddImpulse(full ? .05f : .03f, .09f);
    }

    readonly Dictionary<PlayerToolType, Stack<Transform>> spare = new();
    static Material trailMaterial;

    // The load shown on the weapon itself ("Load": arrow, pebble) is what flies; the spear flies whole.
    Transform Body(PlayerToolType tool)
    {
        if (spare.TryGetValue(tool, out var stack))
            while (stack.Count > 0)
            {
                Transform old = stack.Pop();
                if (old == null) continue;
                old.gameObject.SetActive(true);
                return old;
            }
        var entry = hands.Catalog != null ? hands.Catalog.Find(tool) : null;
        if (entry == null) return null;
        GameObject source = entry.prefab;
        if (tool != PlayerToolType.Spear) source = entry.prefab.transform.Find("Load")?.gameObject;
        if (source == null) return null;
        var go = Instantiate(source, transform);
        go.name = "Tembakan " + tool;
        go.transform.localScale = Vector3.one * entry.scale;
        go.SetActive(true);
        var trail = go.AddComponent<TrailRenderer>();
        if (trailMaterial == null) trailMaterial = HuntArt.Material(HuntArt.Ribbon, .4f, false);
        trail.sharedMaterial = trailMaterial;
        trail.endWidth = 0f;
        trail.minVertexDistance = .08f;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    void Remove(int i)
    {
        Shot shot = shots[i];
        shots.RemoveAt(i);
        if (shot.body == null) return;
        shot.body.SetParent(transform, true);
        shot.body.localScale = Vector3.one;
        shot.body.gameObject.SetActive(false);
        if (!spare.TryGetValue(shot.tool, out var stack)) spare[shot.tool] = stack = new Stack<Transform>();
        stack.Push(shot.body);
    }

    /// <summary>An animal is taken out of the world: what sticks in it falls to the ground there.</summary>
    public static void Release(Transform animal)
    {
        if (instance == null) return;
        foreach (Shot shot in instance.shots)
        {
            if (shot.holder != animal || shot.body == null) continue;
            shot.holder = null;
            shot.body.SetParent(instance.transform, true);
            shot.body.localScale = Vector3.one;
            Vector3 at = shot.body.position;
            float ground = FishingWaterSurface.GroundHeight(at);
            if (!float.IsNegativeInfinity(ground)) at.y = ground + .05f;
            shot.body.SetPositionAndRotation(at, Quaternion.Euler(4f, shot.body.eulerAngles.y, 0f));
        }
    }

    void Fly(float dt, float now)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot s = shots[i];
            if (s.body == null) { shots.RemoveAt(i); continue; }
            if (s.stuck) continue;
            Vector3 from = s.body.position;
            s.velocity += Vector3.down * (s.gravity * dt);
            Vector3 step = s.velocity * dt, to = from + step;
            float free = 1f;
            bool wall = World(from, step.normalized, step.magnitude, out RaycastHit hit);
            if (wall) free = hit.distance / Mathf.Max(.0001f, step.magnitude);
            if (Quarry.Sweep(from, from + step * free, s.tool == PlayerToolType.Spear ? .05f : .1f, out Quarry quarry, out float along, out bool head))
            {
                Vector3 point = from + step * free * along;
                quarry.Hit(s.damage, player.transform.position, point, head);
                hitAt = now; hitHead = head; hitDown = quarry.Dead;
                Landed(quarry, s.tool, point, step.normalized, s.full, head);
                if (s.tool == PlayerToolType.Slingshot) { Remove(i); continue; }
                // Stays in the animal and is found again beside it.
                s.stuck = true;
                s.stuckAt = now;
                s.holder = quarry.Root;
                s.body.position = point + step.normalized * (s.tool == PlayerToolType.Spear ? -.35f : -.12f);
                s.body.SetParent(quarry.Root, true);
                continue;
            }
            if (FishingWaterSurface.TrySample(from + step * free, out float surface, out _) && (from + step * free).y < surface)
            {
                Vector3 splash = from + step * free;
                splash.y = surface;
                WaterRipples.Emit(splash, .8f);
                Quarry.Noise(splash, 6f);
                if (s.tool != PlayerToolType.Spear) { Remove(i); continue; }
                // The spear floats.
                s.stuck = true; s.stuckAt = now;
                s.body.SetPositionAndRotation(splash, Quaternion.Euler(0f, s.body.eulerAngles.y, 0f));
                continue;
            }
            if (wall)
            {
                bool rock = hit.collider.GetComponentInParent<WorldGatherable>() != null, soil = !rock && hit.collider is TerrainCollider;
                HuntSounds.Play(rock || s.tool == PlayerToolType.Slingshot && !soil ? HuntSounds.Kind.StoneClack : soil ? HuntSounds.Kind.Thud : HuntSounds.Kind.StickWood, hit.point, s.tool == PlayerToolType.Spear ? .6f : .45f, s.tool == PlayerToolType.Spear ? .84f : 1f);
                HuntEffects.Stop(hit.point, hit.normal, rock ? new Color(.8f, .78f, .74f) : soil ? new Color(.72f, .58f, .4f) : new Color(.86f, .7f, .48f));
                Quarry.Noise(hit.point, 7f);
                if (s.tool == PlayerToolType.Slingshot) { Remove(i); continue; }
                s.stuck = true;
                s.stuckAt = now;
                // The point goes in, the shaft stays out.
                float tip = s.tool == PlayerToolType.Spear ? .62f : .24f;
                s.body.position = hit.point - step.normalized * tip;
                continue;
            }
            s.body.SetPositionAndRotation(to, Quaternion.LookRotation(s.velocity));
            if (s.full && now >= s.nextSpark) { s.nextSpark = now + .028f; HuntEffects.Wake(to, step.normalized, s.tool); }
            if (now - s.born > 5f) Remove(i);
        }
    }

    // Picking up what lies about, just by walking there.
    void Fetch(float now)
    {
        int stuck = 0;
        Vector3 at = player.transform.position;
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot s = shots[i];
            if (!s.stuck) continue;
            Vector3 to = s.body.position - at;
            float distance = Flat(to).magnitude;
            bool near = distance < PickReach && Mathf.Abs(to.y) < 2.2f && now - s.stuckAt > .5f;
            stuck++;
            if (near)
            {
                ItemSO arrow = Ammo(s.tool);
                if (s.tool == PlayerToolType.Spear) Settle(true);
                if (Free || arrow != null && PutBack(s.tool, arrow))
                {
                    if (!Free) GameplayInfoPanel.NotifyItem(bag, arrow, 1);
                    HuntSounds.Play(HuntSounds.Kind.Collect, at, .25f, 1.2f);
                    Remove(i);
                    stuck--;
                }
                continue;
            }
            if (now - s.stuckAt > StuckSeconds || stuck > MostStuck) Remove(i);
        }
    }

    // The last spear comes back to the place in the hotbar it was thrown from.
    bool PutBack(PlayerToolType tool, ItemSO item)
    {
        if (!bag.CanAdd(item, 1)) return false;
        if (tool == PlayerToolType.Spear && owedSlot >= 0 && bag.GetCount(item) == 0 && bag.GetSlot(owedSlot)?.item == null && bag.TrySetSlot(owedSlot, item, 1)) return true;
        return bag.Add(item, 1);
    }

    // ---- Stab ----

    void StartStab(float now)
    {
        stabAt = now;
        restUntil = now + StabRest;
        if (!Free) status?.TrySpendStamina(StaminaBalance.Current.Cost("hunt_stab"));
        // Where the player points, not at whatever happens to be near.
        Vector3 way = Flat(aim);
        if (way.sqrMagnitude < .001f) way = player.FacingDirection;
        way = way.normalized;
        aim = (way - Vector3.up * .22f).normalized;
        stabHit = true;
        HuntSounds.Play(HuntSounds.Kind.Stab, player.transform.position, .5f);
    }

    void Strike()
    {
        Vector3 way = Flat(aim).normalized;
        HuntEffects.Thrust(player.transform.position + Vector3.up * .8f, way, StabReach);
        // Generous sideways: everything a step in front of the player.
        Vector3 low = player.transform.position + Vector3.up * .55f;
        if (!Quarry.Sweep(low + way * .1f, low + way * StabReach, .45f, out Quarry quarry, out float along, out bool head)) return;
        Vector3 point = low + way * (StabReach * along);
        quarry.Hit(StabDamage, player.transform.position, point, head);
        hitAt = Time.time; hitHead = head; hitDown = quarry.Dead;
        Landed(quarry, PlayerToolType.Spear, point, way, false, head);
    }

    // What a hit sounds, looks and feels like.
    void Landed(Quarry quarry, PlayerToolType tool, Vector3 point, Vector3 way, bool full, bool head)
    {
        HuntSounds.Play(tool == PlayerToolType.Spear ? HuntSounds.Kind.HitSpear : tool == PlayerToolType.Slingshot ? HuntSounds.Kind.HitStone : HuntSounds.Kind.Hit, point, full ? .75f : .6f);
        if (head) HuntSounds.Play(HuntSounds.Kind.Crit, point, .34f);
        if (quarry.Dead) { HuntSounds.Play(HuntSounds.Kind.Down, point, .6f); Reward(); }
        HuntEffects.Impact(point, way, tool == PlayerToolType.Spear ? 1f : full ? .7f : .3f, head, quarry.Dead);
        HuntEffects.Flash(quarry.Root);
        if (view != null && view.TryGetComponent(out TopDownCameraFollow follow)) follow.AddImpulse(quarry.Dead ? .12f : head ? .09f : .06f, .12f);
    }

    // ---- Sight on the screen, ammunition and the mobile button ----

    RectTransform canvasRect, sight, button;
    readonly Image[] cross = new Image[2], petals = new Image[4];
    Image centre, buttonFace, buttonFill;
    TextMeshProUGUI ammoText, buttonText;
    LineRenderer path;
    const float PathWidth = .15f;
    readonly Gradient pathGradient = new();
    readonly GradientColorKey[] pathTint = new GradientColorKey[2];
    readonly GradientAlphaKey[] pathFade = new GradientAlphaKey[4];
    readonly Vector3[] bends = new Vector3[22];
    float kick, fullSince = -1f, onTarget;
    bool hitDown;
    bool cursorHidden;
    static Texture2D noCursor;
    static readonly Color Light = new(1f, .99f, .95f, 1f), Gold = new(1f, .82f, .36f, 1f), Red = new(1f, .36f, .28f, 1f);

    void BuildSights()
    {
        var go = new GameObject("Bidikan", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 215;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = .5f;
        canvasRect = (RectTransform)go.transform;
        RectTransform Box(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }
        sight = Box("Bidik", canvasRect, Vector2.zero);
        Image Mark(string name, Vector2 size)
        {
            var image = Box(name, sight, size).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }
        // A dot and four petals around it that close in while the string goes back: white, red on an animal, golden at full power.
        for (int i = 0; i < petals.Length; i++) { petals[i] = Mark("Kelopak " + i, new Vector2(19f, 28.5f)); petals[i].sprite = HuntArt.Petal; }
        centre = Mark("Titik", Vector2.one * 15f);
        centre.sprite = HuntArt.Dot;
        for (int i = 0; i < 2; i++)
        {
            cross[i] = Mark("Kena " + i, new Vector2(8f, 34f));
            cross[i].sprite = Bar(8, 34, 1.6f);
            cross[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
        }
        ammoText = Box("Amunisi", sight, new Vector2(120f, 34f)).gameObject.AddComponent<TextMeshProUGUI>();
        ammoText.rectTransform.anchoredPosition = new Vector2(94f, -26f);
        ammoText.fontSize = 17f;
        ammoText.alignment = TextAlignmentOptions.Left;
        ammoText.raycastTarget = false;
        ammoText.fontStyle = FontStyles.Bold;
        HeadBar.Outline(ammoText);

        button = Box("Tombol Berburu", canvasRect, new Vector2(170f, 170f));
        button.anchorMin = button.anchorMax = new Vector2(1f, 0f);
        button.anchoredPosition = new Vector2(-190f, 330f);
        var face = buttonFace = button.gameObject.AddComponent<Image>();
        face.color = new Color(.99f, .95f, .88f, .82f);
        face.sprite = Round();
        // Fills up while the finger holds, so quick and strong are told apart without looking at the sight.
        buttonFill = Box("Isi", button, new Vector2(170f, 170f)).gameObject.AddComponent<Image>();
        buttonFill.sprite = face.sprite;
        buttonFill.type = Image.Type.Filled;
        buttonFill.fillMethod = Image.FillMethod.Vertical;
        buttonFill.raycastTarget = false;
        TextMeshProUGUI Word(string name, float y, float size, FontStyles style)
        {
            var text = Box(name, button, new Vector2(160f, 60f)).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.anchoredPosition = new Vector2(0f, y);
            text.font = ConnectStyle.Sans;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = new Color(.36f, .23f, .16f);
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            return text;
        }
        buttonText = Word("Teks", 14f, 28f, FontStyles.Bold);
        buttonText.text = "SERANG";
        Word("Petunjuk", -22f, 17f, FontStyles.Normal).text = "ketuk: cepat\ntahan: kuat";
        var trigger = button.gameObject.AddComponent<EventTrigger>();
        void On(EventTriggerType type, System.Action<PointerEventData> act)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(data => act((PointerEventData)data));
            trigger.triggers.Add(entry);
        }
        // Dragging off the button keeps the draw: the same finger steers the shot, or turns the view in third person.
        On(EventTriggerType.PointerDown, _ => { mobileHeld = true; mobileDragged = false; mobileDrag = Vector2.zero; });
        On(EventTriggerType.Drag, data =>
        {
            mobileDrag = (data.position - data.pressPosition) / (button.rect.width * canvasRect.localScale.x);
            mobileDragged |= mobileDrag.magnitude > DragSteers;
        });
        On(EventTriggerType.PointerUp, _ => mobileHeld = false);

        // The way the shot will take, seen from above: a plain line.
        path = new GameObject("Lintasan").AddComponent<LineRenderer>();
        path.transform.SetParent(transform, false);
        path.sharedMaterial = HuntArt.Material(HuntArt.Flight, 0f, true, 3600);
        path.textureMode = LineTextureMode.Stretch;
        path.numCornerVertices = 2;
        path.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        path.receiveShadows = false;
        path.startWidth = path.endWidth = PathWidth;
        path.enabled = false;
    }


    static Sprite Round()
    {
        const int Size = 128;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                pixels[y * Size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Size * .5f - 1f - new Vector2(x - Size * .5f + .5f, y - Size * .5f + .5f).magnitude));
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f));
    }

    /// <summary>A white shape with a soft dark rim, so it shows on snow and in the dark. outside: how far a point (in units,
    /// from the lower left) lies outside the shape, negative within it. Four pixels to a unit.</summary>
    static Sprite Shape(int width, int height, System.Func<Vector2, float> outside)
    {
        const int Fine = 4;
        var texture = new Texture2D(width * Fine, height * Fine, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[texture.width * texture.height];
        for (int y = 0; y < texture.height; y++)
            for (int x = 0; x < texture.width; x++)
            {
                float d = outside(new Vector2(x + .5f, y + .5f) / Fine), white = Mathf.Clamp01(.5f - d * Fine * .5f);
                float alpha = Mathf.Max(white, .55f * Mathf.Clamp01(1f - Mathf.Max(0f, d) / 2.2f)), shade = alpha > 0f ? white / alpha : 0f;
                pixels[y * texture.width + x] = new Color(shade, shade, shade, alpha);
            }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
    }

    static float Outside(Vector2 at, Vector2 middle, Vector2 half)
    {
        Vector2 d = new(Mathf.Abs(at.x - middle.x) - half.x, Mathf.Abs(at.y - middle.y) - half.y);
        return Vector2.Max(d, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
    }

    static Sprite Bar(int width, int height, float half) =>
        Shape(width, height, p => Outside(p, new Vector2(width, height) * .5f, width == height ? Vector2.one * half : new Vector2(half, height * .5f - 2.5f)));

    // An empty picture instead of Cursor.visible: menus remember and restore that one.
    void HideCursor(bool hide)
    {
        if (hide == cursorHidden) return;
        cursorHidden = hide;
        if (noCursor == null)
        {
            noCursor = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            noCursor.SetPixels32(new Color32[32 * 32]);
            noCursor.Apply();
        }
        Cursor.SetCursor(hide ? noCursor : null, Vector2.zero, CursorMode.Auto);
    }

    /// <summary>The camera may be turned with the finger that holds the shoot button.</summary>
    public static bool FingerOnButton(Vector2 screen) => instance != null && instance.button != null && instance.button.gameObject.activeInHierarchy &&
        RectTransformUtility.RectangleContainsScreenPoint(instance.button, screen, null);

    void Sights(PlayerToolType tool)
    {
        if (!Equipped)
        {
            if (canvasRect != null && canvasRect.gameObject.activeSelf) canvasRect.gameObject.SetActive(false);
            if (path != null) path.enabled = false;
            HideCursor(false);
            return;
        }
        if (canvasRect == null) BuildSights();
        if (!canvasRect.gameObject.activeSelf) canvasRect.gameObject.SetActive(true);
        bool third = TopDownCameraFollow.ThirdPersonActive, menu = GameplayInput.BlocksMovement;
        if (button.gameObject.activeSelf != (PhoneView.Active && !menu)) button.gameObject.SetActive(PhoneView.Active && !menu);
        bool pointer = !third && !Touch;
        bool overButton = pointer && !drawing && !DebugPointer.HasValue && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool show = !menu && !overButton && (third || pointer || Aiming);
        if (sight.gameObject.activeSelf != show) sight.gameObject.SetActive(show);
        HideCursor(show && pointer);
        if (PhoneView.Active)
        {
            string word = drawing && Cancelling ? "BATAL" : drawing && shaky > 0f ? "GOYAH" : drawing && draw >= 1f ? "LEPAS!" : drawing && draw > .3f ? "KUAT" : "SERANG";
            if (buttonText.text != word) buttonText.text = word;
            buttonFace.color = new Color(.99f, .95f, .88f, drawing ? .95f : .82f);
            buttonFill.fillAmount = drawing && !quick ? draw : 0f;
            buttonFill.color = draw >= 1f ? new Color(1f, .74f, .3f, .95f) : new Color(1f, .84f, .55f, .8f);
        }
        ShowPath(tool, !menu && !third && drawing && !quick && draw > 0f);
        if (!show) return;
        Vector2 at = third ? new Vector2(Screen.width * .5f, Screen.height * .5f) : pointer ? Pointer : (Vector2)view.WorldToScreenPoint(aimPoint);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, at, null, out Vector2 local);
        sight.anchoredPosition = local;

        // Faint when the shot would fall short of that place.
        bool pulling = drawing && draw > 0f && !quick, full = pulling && draw >= .999f && shaky <= 0f;
        float dt = Time.unscaledDeltaTime, clock = Time.unscaledTime;
        kick = Mathf.MoveTowards(kick, 0f, dt / .22f);
        onTarget = Mathf.MoveTowards(onTarget, target != null && !target.Dead ? 1f : 0f, dt / .12f);
        if (!full) fullSince = -1f; else if (fullSince < 0f) fullSince = clock;
        // The moment of full power is felt: the petals jump once and turn golden. A tired arm trembles.
        float snap = full ? Mathf.Clamp01(1f - (clock - fullSince) / .2f) : 0f;
        float strength = !Aiming && !drawing ? .85f : drawing && !inReach ? .45f : 1f;
        Vector2 shake = new Vector2(Mathf.Sin(clock * 41f), Mathf.Sin(clock * 53f + 1f)) * (shaky * 4f);
        Color tone = shaky > 0f ? Color.Lerp(Gold, Red, shaky * 3f) : full ? Gold : Color.Lerp(Light, Red, onTarget);
        centre.rectTransform.anchoredPosition = shake;
        centre.color = Fade(tone, strength);
        float gap = Mathf.Lerp(29f, 20f, pulling ? draw : 0f) + 6f * snap + 7f * kick * kick + 6f * shaky;
        for (int i = 0; i < petals.Length; i++)
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, i * 90f);
            petals[i].rectTransform.localRotation = turn;
            petals[i].rectTransform.anchoredPosition = shake + (Vector2)(turn * Vector3.up * gap);
            petals[i].color = Fade(tone, strength);
        }
        // A hit is answered with a short cross: golden on the head, red when the animal goes down.
        float gone = (Time.time - hitAt) / (hitDown ? .5f : .28f);
        for (int i = 0; i < 2; i++)
        {
            cross[i].enabled = gone < 1f;
            cross[i].color = Fade(hitDown ? Red : hitHead ? Gold : Light, 1f - gone * gone);
            cross[i].rectTransform.localScale = Vector3.one * (hitDown ? 1.4f : 1f) * Mathf.Lerp(.7f, 1.1f, Mathf.Sqrt(Mathf.Clamp01(gone)));
        }
        string count = AmmoLeft(tool).ToString();
        if (ammoText.text != count) ammoText.text = count;
        // Not over the body of the animal.
        ammoText.color = Fade(count == "0" ? Red : Light, 1f - onTarget);
    }

    void ShowPath(PlayerToolType tool, bool show)
    {
        if (path == null) return;
        if (path.enabled != show) path.enabled = show;
        if (!show) return;
        Kind kind = Of(tool);
        Vector3 at = Shoulder + aim * .7f, velocity = aim * Speed(kind);
        float step = Mathf.Max(.02f, Flat(aimPoint - at).magnitude / Mathf.Max(1f, Flat(velocity).magnitude) * 1.15f / (bends.Length - 1));
        int count = 0;
        float length = 0f;
        for (; count < bends.Length; count++)
        {
            bends[count] = at;
            if (count > 0) length += Vector3.Distance(bends[count - 1], at);
            Vector3 next = at + velocity * step + Vector3.down * (.5f * kind.gravity * step * step);
            velocity += Vector3.down * (kind.gravity * step);
            float ground = FishingWaterSurface.GroundHeight(next);
            // Not past the place that is aimed at.
            if (inReach && Flat(next - Shoulder).sqrMagnitude > Flat(aimPoint - Shoulder).sqrMagnitude) { bends[count++] = aimPoint; break; }
            if (next.y <= ground) { bends[count++] = new Vector3(next.x, ground + .03f, next.z); break; }
            at = next;
        }
        path.positionCount = count;
        path.SetPositions(bends);
        Color colour = shaky > 0f ? Red : draw >= 1f ? Gold : Light;
        float seen = Mathf.Clamp01(draw * 3f) * (inReach ? 1f : .5f);
        // Clear of the hands at the start, and of the animal at the end.
        float clear = Mathf.Clamp(.5f / Mathf.Max(1f, length), .02f, .3f);
        pathTint[0] = new GradientColorKey(colour, 0f); pathTint[1] = new GradientColorKey(colour, 1f);
        pathFade[0] = new GradientAlphaKey(0f, 0f); pathFade[1] = new GradientAlphaKey(.6f * seen, clear);
        pathFade[2] = new GradientAlphaKey(.95f * seen, 1f - clear); pathFade[3] = new GradientAlphaKey(0f, 1f);
        pathGradient.SetKeys(pathTint, pathFade);
        path.colorGradient = pathGradient;
    }

    static Color Fade(Color colour, float alpha) { colour.a = alpha; return colour; }
}
