using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bow, spear and slingshot. Hold F, the left mouse button or the mobile button to draw, let go to shoot: the longer the
/// draw, the farther and harder. A short tap with the spear stabs instead of throwing it. Nothing aims by itself: from above
/// the shot goes to the mouse cursor, or where the mobile button is dragged to; in third person to the middle of the
/// screen, where the right mouse button aims without drawing. A running animal has to be led by the player. Arrows that miss stick in the ground and can be picked up again; the spear lies where it fell until it is
/// fetched, or comes back by itself after a while so it can never be lost. Wild animals only (<see cref="Quarry"/>):
/// farm animals, pets and people are never hit. The arms are posed by PlayerHeldTools.Weapon.cs.
/// </summary>
[DefaultExecutionOrder(-40)]
public sealed class HuntingWeapons : MonoBehaviour
{
    sealed class Kind
    {
        public float drawSeconds, leastDamage, mostDamage, leastSpeed, mostSpeed, gravity, stamina, rest;
    }

    static readonly Kind Bow = new() { drawSeconds = .85f, leastDamage = 9f, mostDamage = 27f, leastSpeed = 14f, mostSpeed = 34f, gravity = 7f, stamina = 1.2f, rest = .35f };
    static readonly Kind Spear = new() { drawSeconds = .6f, leastDamage = 18f, mostDamage = 38f, leastSpeed = 11f, mostSpeed = 21f, gravity = 9.5f, stamina = 2.5f, rest = .4f };
    static readonly Kind Sling = new() { drawSeconds = .5f, leastDamage = 5f, mostDamage = 12f, leastSpeed = 14f, mostSpeed = 28f, gravity = 8f, stamina = .6f, rest = .22f };
    const float StabDamage = 20f, StabReach = 1.9f, StabSeconds = .5f, StabRest = .58f, StabContact = .17f;
    /// <summary>The spear leaves the hand this long after letting go; the whole throw takes CastSeconds.</summary>
    public const float CastDelay = .13f, CastSeconds = .55f;
    const float TapSeconds = .2f, SpearHome = 25f, SpearFar = 40f, StuckSeconds = 60f, PickReach = 1.5f;
    const int MostStuck = 14;

    sealed class Shot
    {
        public Transform body;
        public TrailRenderer trail;
        public PlayerToolType tool;
        public Vector3 velocity;
        public float damage, gravity, born, stuckAt;
        public bool stuck, live;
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
    float nextSearch, heldSince, draw, restUntil, stabAt = -10f, shotAt = -10f, castAt = -10f, nextGripe;
    bool drawing, casting, stabHit, byMouse, mobileHeld, mobileDragged, inReach = true;
    Vector2 mobileDrag;
    float hitAt = -10f;
    bool hitHead;
    Vector3 aimPoint, aim = Vector3.forward;
    Quarry target;
    Shot spear;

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
    public static bool SpearAway => instance != null && instance.spear != null;
    /// <summary>Something is laid on the string: there is ammunition and it is being drawn.</summary>
    public static bool Loaded => instance != null && instance.drawing;

    // Test helpers.
    public static bool DebugHold, DebugFree;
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
        DebugHold = DebugFree = false;
        DebugTarget = null;
        DebugPointer = null;
    }

    void OnDisable() { HideCursor(false); Equipped = Aiming = false; Raised = 0f; if (player != null) player.AimDirection = Vector3.zero; }

    int Flying() { int n = 0; foreach (Shot s in shots) if (!s.stuck) n++; return n; }

    static Kind Of(PlayerToolType tool) => tool == PlayerToolType.Bow ? Bow : tool == PlayerToolType.Spear ? Spear : Sling;
    static ItemSO Ammo(PlayerToolType tool)
    {
        HuntingItems items = HuntingItems.Load();
        return items == null ? null : tool == PlayerToolType.Bow ? items.arrow : tool == PlayerToolType.Slingshot ? items.stone : null;
    }

    int AmmoLeft(PlayerToolType tool)
    {
        if (DebugFree) return 99;
        ItemSO ammo = Ammo(tool);
        return tool == PlayerToolType.Spear ? spear == null ? 1 : 0 : ammo != null && bag != null ? bag.GetCount(ammo) : 0;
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
            drawing = Aiming = casting = false;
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
            else if (status != null && !DebugFree && !status.CanSpendStamina(kind.stamina)) { if (now > nextGripe) { nextGripe = now + 2f; GameplayInfoPanel.Notify("Terlalu lelah untuk membidik.", 2f); } }
            else
            {
                drawing = true;
                byMouse = mouse;
                heldSince = now;
                draw = 0f;
                if (tool != PlayerToolType.Spear) HuntSounds.Play(HuntSounds.Kind.Draw, player.transform.position, tool == PlayerToolType.Bow ? .32f : .2f);
            }
        }
        Aiming = drawing && (tool != PlayerToolType.Spear || now - heldSince > TapSeconds) || third && !Application.isMobilePlatform && GameplayInput.GetMouseButton(1);
        if (drawing || Aiming) TakeAim(kind, third);
        if (!drawing) { draw = Mathf.MoveTowards(draw, 0f, dt / .12f); return; }

        // Second thoughts: the right button (from above) lets the string down, on a phone sliding back to the middle.
        if (!third && !Touch && GameplayInput.GetMouseButtonDown(1)) { drawing = false; restUntil = now + .2f; return; }
        float since = now - heldSince - (tool == PlayerToolType.Spear ? TapSeconds : 0f);
        draw = Mathf.Clamp01(since / kind.drawSeconds);
        if (Held()) return;
        drawing = false;
        if (Cancelling) { restUntil = now + .2f; return; }
        if (tool == PlayerToolType.Spear && now - heldSince <= TapSeconds) { StartStab(now); return; }
        // A twitch of the finger is no shot; the arrow stays.
        if (draw < .12f) { restUntil = now + .1f; return; }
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
            _ => "Tombak masih tergeletak. Dekati untuk mengambilnya."
        }, 2.6f);
    }

    Vector3 Shoulder => player.transform.position + Vector3.up * 1.08f;

    static bool Touch => !DebugPointer.HasValue && (Application.isMobilePlatform || Input.touchCount > 0);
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
            if (mobileDrag.magnitude > DragSteers)
            {
                Vector3 right = Flat(view.transform.right).normalized, up = Flat(view.transform.up).normalized;
                way = right * mobileDrag.x + up * mobileDrag.y;
                reach = Mathf.Lerp(NearAim, FarAim, Mathf.InverseLerp(DragSteers, 1.5f, mobileDrag.magnitude));
            }
            aimPoint = Lift(from + way.normalized * reach);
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

    void Shoot(PlayerToolType tool, Kind kind, float now)
    {
        restUntil = now + kind.rest;
        shotAt = now;
        if (!DebugFree)
        {
            ItemSO ammo = Ammo(tool);
            if (ammo != null && !bag.Remove(ammo, 1)) return;
            status?.TrySpendStamina(kind.stamina);
        }
        Vector3 from = Shoulder + aim * .45f;
        // A half-drawn shot wavers.
        Quaternion waver = Quaternion.Euler(Random.insideUnitCircle * (1.6f * (1f - draw)));
        Vector3 way = Quaternion.LookRotation(aim) * waver * Vector3.forward;
        Transform body = Body(tool);
        if (body == null) return;
        body.SetPositionAndRotation(from, Quaternion.LookRotation(way));
        var shot = new Shot { body = body, tool = tool, velocity = way * Speed(kind), damage = Mathf.Lerp(kind.leastDamage, kind.mostDamage, draw), gravity = kind.gravity, born = now, live = true, trail = body.GetComponent<TrailRenderer>() };
        shot.trail.Clear();
        shots.Add(shot);
        if (tool == PlayerToolType.Spear) spear = shot;
        HuntSounds.Play(tool == PlayerToolType.Bow ? HuntSounds.Kind.Bow : tool == PlayerToolType.Slingshot ? HuntSounds.Kind.Sling : HuntSounds.Kind.Throw, from, .5f, Mathf.Lerp(.85f, 1.1f, draw));
        if (view != null && view.TryGetComponent(out TopDownCameraFollow follow)) follow.AddImpulse(.03f, .09f);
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
        if (trailMaterial == null) trailMaterial = new Material(Shader.Find("Sprites/Default"));
        trail.sharedMaterial = trailMaterial;
        trail.time = .16f;
        trail.startWidth = tool == PlayerToolType.Spear ? .05f : .035f;
        trail.endWidth = 0f;
        trail.startColor = new Color(1f, .98f, .9f, .5f);
        trail.endColor = new Color(1f, .98f, .9f, 0f);
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    void Remove(int i)
    {
        Shot shot = shots[i];
        shots.RemoveAt(i);
        if (spear == shot) spear = null;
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
            if (s.body == null) { shots.RemoveAt(i); if (spear == s) spear = null; continue; }
            if (s.stuck) continue;
            Vector3 from = s.body.position;
            s.velocity += Vector3.down * (s.gravity * dt);
            Vector3 step = s.velocity * dt, to = from + step;
            float free = 1f;
            bool wall = World(from, step.normalized, step.magnitude, out RaycastHit hit);
            if (wall) free = hit.distance / Mathf.Max(.0001f, step.magnitude);
            if (Quarry.Sweep(from, from + step * free, .1f, out Quarry quarry, out float along, out bool head))
            {
                Vector3 point = from + step * free * along;
                quarry.Hit(s.damage, player.transform.position, point, head);
                hitAt = now; hitHead = head;
                HuntSounds.Play(HuntSounds.Kind.Hit, point, .55f);
                FarmActionEffects.Burst(FarmEffect.Axe, point, -step.normalized, .12f, 1, false);
                if (view != null && view.TryGetComponent(out TopDownCameraFollow follow)) follow.AddImpulse(.05f, .1f);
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
                HuntSounds.Play(HuntSounds.Kind.Thud, hit.point, .4f, s.tool == PlayerToolType.Slingshot ? 1.6f : 1f);
                FarmActionEffects.Burst(FarmEffect.Hoe, hit.point, hit.normal, .08f, 1, false);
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
            bool isSpear = s.tool == PlayerToolType.Spear;
            Vector3 to = s.body.position - at;
            float distance = Flat(to).magnitude;
            bool near = distance < PickReach && Mathf.Abs(to.y) < 2.2f && now - s.stuckAt > .5f;
            if (isSpear)
            {
                if (near || now - s.stuckAt > SpearHome || distance > SpearFar)
                {
                    Remove(i);
                    if (near) HuntSounds.Play(HuntSounds.Kind.Collect, at, .35f);
                    GameplayInfoPanel.Notify(near ? "Tombak diambil kembali." : "Tombak sudah kembali ke tanganmu.", 1.8f);
                }
                continue;
            }
            stuck++;
            if (near)
            {
                ItemSO arrow = Ammo(s.tool);
                if (DebugFree || arrow != null && bag.CanAdd(arrow, 1) && bag.Add(arrow, 1))
                {
                    if (!DebugFree) GameplayInfoPanel.NotifyItem(bag, arrow, 1);
                    HuntSounds.Play(HuntSounds.Kind.Collect, at, .25f, 1.2f);
                    Remove(i);
                    stuck--;
                }
                continue;
            }
            if (now - s.stuckAt > StuckSeconds || stuck > MostStuck) Remove(i);
        }
    }

    // ---- Stab ----

    void StartStab(float now)
    {
        stabAt = now;
        restUntil = now + StabRest;
        if (!DebugFree) status?.TrySpendStamina(1.2f);
        HuntSounds.Play(HuntSounds.Kind.Throw, player.transform.position, .35f, 1.25f);
        // Where the player points, not at whatever happens to be near.
        Vector3 way = Flat(aim);
        if (way.sqrMagnitude < .001f) way = player.FacingDirection;
        way = way.normalized;
        aim = (way - Vector3.up * .22f).normalized;
        stabHit = true;
    }

    void Strike()
    {
        Vector3 way = Flat(aim).normalized;
        // Generous sideways: everything a step in front of the player.
        Vector3 low = player.transform.position + Vector3.up * .55f;
        if (!Quarry.Sweep(low + way * .1f, low + way * StabReach, .45f, out Quarry quarry, out float along, out bool head)) return;
        Vector3 point = low + way * (StabReach * along);
        quarry.Hit(StabDamage, player.transform.position, point, head);
        hitAt = Time.time; hitHead = head;
        HuntSounds.Play(HuntSounds.Kind.Hit, point, .55f);
        FarmActionEffects.Burst(FarmEffect.Axe, point, -way, .12f, 1, false);
        if (view != null && view.TryGetComponent(out TopDownCameraFollow follow)) follow.AddImpulse(.05f, .1f);
    }

    // ---- Sight on the screen, ammunition and the mobile button ----

    RectTransform canvasRect, sight, button;
    readonly Image[] cross = new Image[2];
    Image dot, ring, power, buttonFace;
    TextMeshProUGUI ammoText, buttonText;
    float spread = 1f;
    bool cursorHidden;
    static Texture2D noCursor;
    static readonly Color Light = new(1f, .99f, .95f, 1f), Gold = new(1f, .82f, .36f, 1f);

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
        // A thin ring that closes while the string is drawn, over it the power as a brighter arc, a dot in the middle.
        Sprite thin = Circle(.86f, .92f), thick = Circle(.82f, .95f);
        ring = Mark("Lingkaran", Vector2.one * 60f);
        ring.sprite = thin;
        power = Mark("Tenaga", Vector2.one * 60f);
        power.sprite = thick;
        power.type = Image.Type.Filled;
        power.fillMethod = Image.FillMethod.Radial360;
        power.fillOrigin = (int)Image.Origin360.Top;
        dot = Mark("Titik", Vector2.one * 9f);
        dot.sprite = Circle(-1f, .62f);
        for (int i = 0; i < 2; i++)
        {
            cross[i] = Mark("Kena " + i, new Vector2(3.5f, 30f));
            cross[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i == 0 ? 45f : -45f);
        }
        ammoText = Box("Amunisi", sight, new Vector2(120f, 34f)).gameObject.AddComponent<TextMeshProUGUI>();
        ammoText.rectTransform.anchoredPosition = new Vector2(98f, -30f);
        ammoText.fontSize = 24f;
        ammoText.alignment = TextAlignmentOptions.Left;
        ammoText.raycastTarget = false;
        GameplayInfoPanel.StyleMinimalText(ammoText);

        button = Box("Tombol Berburu", canvasRect, new Vector2(170f, 170f));
        button.anchorMin = button.anchorMax = new Vector2(1f, 0f);
        button.anchoredPosition = new Vector2(-190f, 330f);
        var face = buttonFace = button.gameObject.AddComponent<Image>();
        face.color = new Color(.99f, .95f, .88f, .82f);
        face.sprite = Round();
        var label = buttonText = Box("Teks", button, new Vector2(150f, 60f)).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = "BIDIK";
        label.fontSize = 30f;
        label.fontStyle = FontStyles.Bold;
        label.color = new Color(.36f, .23f, .16f);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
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

    /// <summary>A white ring between two radii (1 = edge of the picture) with a soft dark rim, so it shows on snow and in the dark.</summary>
    static Sprite Circle(float inner, float outer)
    {
        const int Size = 128;
        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear };
        var pixels = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float r = new Vector2(x - Size * .5f + .5f, y - Size * .5f + .5f).magnitude / (Size * .5f);
                float outside = Mathf.Max(inner - r, r - outer), white = Mathf.Clamp01(.5f - outside * Size * .4f);
                float rim = .5f * Mathf.Clamp01(1f - Mathf.Max(0f, outside) / Mathf.Min(.3f, 1f - outer)), alpha = Mathf.Max(white, rim);
                float shade = alpha > 0f ? white / alpha : 0f;
                pixels[y * Size + x] = new Color(shade, shade, shade, alpha);
            }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(.5f, .5f));
    }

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
            HideCursor(false);
            return;
        }
        if (canvasRect == null) BuildSights();
        if (!canvasRect.gameObject.activeSelf) canvasRect.gameObject.SetActive(true);
        bool third = TopDownCameraFollow.ThirdPersonActive, menu = GameplayInput.BlocksMovement;
        if (button.gameObject.activeSelf != (Application.isMobilePlatform && !menu)) button.gameObject.SetActive(Application.isMobilePlatform && !menu);
        bool pointer = !third && !Touch;
        bool overButton = pointer && !drawing && !DebugPointer.HasValue && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool show = !menu && !overButton && (third || pointer || Aiming);
        if (sight.gameObject.activeSelf != show) sight.gameObject.SetActive(show);
        HideCursor(show && pointer);
        if (Application.isMobilePlatform)
        {
            string word = drawing && Cancelling ? "BATAL" : drawing ? "LEPAS" : "BIDIK";
            if (buttonText.text != word) buttonText.text = word;
            buttonFace.color = new Color(.99f, .95f, .88f, drawing ? .95f : .82f);
        }
        if (!show) return;
        Vector2 at = third ? new Vector2(Screen.width * .5f, Screen.height * .5f) : pointer ? Pointer : (Vector2)view.WorldToScreenPoint(aimPoint);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, at, null, out Vector2 local);
        sight.anchoredPosition = local;

        // Wide while the shot still wavers, closed at full power. Faint when the shot would fall short of that place.
        bool pulling = drawing && draw > 0f;
        spread = Mathf.Lerp(spread, pulling ? 1f - draw : Aiming ? .75f : 1f, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        float size = Mathf.Lerp(46f, 78f, spread), strength = !Aiming ? .5f : drawing && !inReach ? .35f : 1f;
        ring.rectTransform.sizeDelta = power.rectTransform.sizeDelta = Vector2.one * size;
        ring.color = Fade(Light, (pulling ? .4f : .7f) * strength);
        power.enabled = pulling;
        power.fillAmount = draw;
        power.color = Fade(Light, strength);
        dot.color = Fade(Light, Mathf.Max(.6f, strength));
        // A hit is answered with a short cross, golden on the head.
        float gone = (Time.time - hitAt) / .28f;
        for (int i = 0; i < 2; i++)
        {
            cross[i].enabled = gone < 1f;
            cross[i].color = Fade(hitHead ? Gold : Light, 1f - gone * gone);
            cross[i].rectTransform.sizeDelta = new Vector2(3.5f, Mathf.Lerp(20f, 34f, Mathf.Sqrt(Mathf.Clamp01(gone))));
        }
        string count = tool == PlayerToolType.Spear ? "" : AmmoLeft(tool).ToString();
        if (ammoText.text != count) ammoText.text = count;
    }

    static Color Fade(Color colour, float alpha) { colour.a = alpha; return colour; }
}
