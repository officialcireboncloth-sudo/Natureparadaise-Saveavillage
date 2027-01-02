using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public enum CompanionSpecies { Dog, Cat, Horse, Other }
public enum CompanionCommand { Follow, Stay, GoHome }

[Serializable]
public sealed class PersonalAnimalSaveData
{
    public string companionId;
    public string displayName;
    public string economyId;
    public CompanionSpecies species;
    public CompanionCommand command;
    public bool tamed;
    public bool activeCompanion;
    public int heartPoints;
    public string homeScene;
    public float homeX, homeY, homeZ;
    public float x, y, z;
    // Anjing penjaga: HP dan sekarat. Save lama tidak punya data ini, jadi anjingnya sehat.
    public bool hasGuardHealth, wounded;
    public float guardHealth;
    // Hewan liar yang dirawat (maksimal tiga): dibuat ulang saat memuat. None untuk anjing, kucing, dan kuda.
    public WildKind wildKind;
    public int wildLevel;
    public float wildSize, wildMost;
}

/// <summary>Hewan pribadi yang merespons whistle. Jangan pasang pada ternak Barn/Coop.</summary>
[DisallowMultipleComponent]
public sealed partial class PersonalAnimal : MonoBehaviour
{
    static readonly List<PersonalAnimal> Registry = new();
    static readonly RaycastHit[] MountedGroundHits = new RaycastHit[32];
    static readonly RaycastHit[] MountedCollisionHits = new RaycastHit[32];

    [Header("Identity")]
    [SerializeField] string companionId;
    [SerializeField] string displayName = "Companion";
    [SerializeField] CompanionSpecies species = CompanionSpecies.Dog;
    [Tooltip("ID Animal Roster, mis. animal.husky_companion. Kosong memakai default Dog/Cat/Horse.")]
    [SerializeField] string economyId;
    public AnimalRosterEntry Economy=>AnimalRosterCatalog.Load()?.Find(!string.IsNullOrEmpty(economyId)?economyId:
        species==CompanionSpecies.Horse?"animal.horse_riding":species==CompanionSpecies.Cat?"animal.cat_house":
        species==CompanionSpecies.Dog?"animal.dog_guard":null);
    public int ListedBuyPrice=>Economy?.hasBuyPrice==true?Economy.buyPrice:-1;
    public int ListedAdultSellPrice=>Economy?.hasAdultSellPrice==true?Economy.adultSellPrice:-1;
    [SerializeField] bool tamed = true;
    [SerializeField] bool activeCompanion = true;
    [SerializeField, Range(0, 1000)] int heartPoints;

    [Header("Home")]
    [SerializeField] Transform homePoint;
    [SerializeField] Vector3 homePosition;
    [SerializeField] string homeScene;

    [Header("Movement")]
    [SerializeField, Min(0.5f)] float normalSpeed = 3.2f;
    [SerializeField, Min(0.5f)] float highHeartSpeed = 5.2f;
    [SerializeField, Min(0.5f)] float followDistance = 1.8f;
    [SerializeField, Min(1f)] float farArrivalDistance = 35f;
    [SerializeField, Min(0.1f)] float farArrivalDelay = 1.25f;
    [SerializeField, Min(0.1f)] float repathInterval = 0.7f;
    [SerializeField] bool persistBetweenScenes = true;

    [Header("Animation (Optional)")]
    [SerializeField] Animator animator;
    [Tooltip("Controller Blend Tree idle/walk/trot/gallop. Jika tersedia, controller lama tidak lagi ditukar mendadak.")]
    [SerializeField] RuntimeAnimatorController locomotionController;
    [SerializeField] string locomotionSpeedParameter = "HorseSpeed";
    [SerializeField] RuntimeAnimatorController idleController;
    [SerializeField] RuntimeAnimatorController moveController;
    [SerializeField] RuntimeAnimatorController runController;

    [Header("Horse Mount")]
    [SerializeField] HorseRiderTransitionProfile riderTransitionProfile;
    [SerializeField, Min(0.1f), Tooltip("Ukuran cadangan jika prefab memiliki scale nol. Ukuran horse yang dibuat artist tetap dipertahankan.")]
    float adultHorseScale = .6330591f;
    [SerializeField] Transform mountPoint;
    [SerializeField] Vector3 mountLocalPosition = new(0f, 1.25f, 0f);
    [Tooltip("Koreksi posisi pantat terhadap saddle dalam world unit. Tidak ikut dikalikan scale kuda supaya rider tidak tenggelam saat ukuran horse berubah.")]
    [SerializeField] Vector3 riderSeatOffset = new(0f, 0.05f, 0f);
    [Tooltip("Posisi awal animasi naik relatif terhadap horse, dalam world unit. X negatif = sisi kiri horse.")]
    [SerializeField] Vector3 mountStartOffset = new(-0.65f, 0f, 0f);
    [Tooltip("Posisi akhir animasi turun relatif terhadap horse, dalam world unit.")]
    [SerializeField] Vector3 dismountEndOffset = new(-0.65f, 0f, 0f);
    [Header("Horse Transition Frames")]
    [Tooltip("Frame source FBX saat script mulai menggeser player mendatar menuju horse.")]
    [SerializeField, HideInInspector, Range(0,75)] int mountMoveStartFrame = 0;
    [Tooltip("Frame source FBX saat posisi horizontal player sudah tepat di pelana.")]
    [SerializeField, HideInInspector, Range(0,75)] int mountSeatFrame = 18;
    [Tooltip("Frame source FBX saat script mulai menggeser player mendatar menjauhi horse.")]
    [SerializeField, HideInInspector, Range(0,90)] int dismountMoveStartFrame = 0;
    [Tooltip("Frame source FBX saat posisi horizontal player sudah berada di sisi horse.")]
    [SerializeField, HideInInspector, Range(0,90)] int dismountGroundFrame = 30;
    [Tooltip("Kecepatan lari saat Shift ditahan; kecepatan jalan dihitung dari Walk Speed player.")]
    [SerializeField, Min(1f)] float mountedSpeed = 7f;
    [SerializeField, Range(1.05f, 1.5f)] float mountedWalkSpeedMultiplier = 1.25f;
    [SerializeField, Min(0.1f)] float mountedAcceleration = 10f;
    [SerializeField, Min(0.1f)] float mountedDeceleration = 14f;
    [SerializeField, Min(0.1f)] float riderSeatFollowSharpness = 22f;
    [Tooltip("Seberapa kuat rider mengikuti pitch/roll tulang punggung kuda.")]
    [SerializeField, Range(0f, 1f)] float riderSpineRotationFollow = 0.6f;
    [SerializeField, Min(0.1f)] float mountedJumpHeight = 1.35f;
    [SerializeField, Min(1f)] float mountedGravity = 22f;
    [SerializeField, Min(0f)] float mountedJumpCooldown = 0.25f;
    [SerializeField] RuntimeAnimatorController jumpController;
    [SerializeField, Min(0.01f)] float mountedCollisionSkin = 0.08f;
    [SerializeField, Min(1f)] float mountedFallRecoveryDistance = 6f;
    [SerializeField, Min(0.5f)] float mountedFallRecoveryDelay = 3f;
    [SerializeField, Min(0f)] float mountActionDuration = 1.25f;
    [SerializeField, Min(0f)] float dismountActionDuration = 1.5f;

    CompanionCommand command = CompanionCommand.Stay;
    Transform followTarget;
    List<Vector3> path;
    int waypoint;
    float nextPathTime;
    float pathFailedSince = -1f;
    Coroutine arrivalRoutine;
    PlayerController mountedPlayer;
    Transform mountedOriginalParent;
    readonly Dictionary<Collider, bool> mountedPlayerColliders = new();
    RuntimeAnimatorController appliedController;
    float mountedVerticalVelocity;
    float mountedCurrentSpeed;
    Vector3 mountedMoveDirection;
    float nextMountedJumpTime;
    bool mountedGrounded = true;
    float mountedAirborneSince;
    Vector3 mountedLastSafePosition;
    bool mountTransitionBusy;
    bool playerAttachedToMount;
    Transform mountedPlayerHips;
    Renderer saddleRenderer;
    Transform animatedSeatBone;
    Vector3 animatedSeatLocalOffset;
    Quaternion animatedSeatRestRelativeRotation = Quaternion.identity;
    bool hasAnimatedSeatCalibration;
    RiderTransition riderTransition;
    Vector3 riderTransitionStartHips;
    Vector3 riderTransitionEndRoot;
    Vector3 standingHipsLocalOffset;
    Quaternion riderTransitionRotation = Quaternion.identity;
    float riderSideSign = -1f;
    Vector3 riderWorldScale = Vector3.one;
    float riderTransitionPhase;
    bool riderTransitionEntered, riderAnimatorPaused;
    float riderAnimatorSpeed;
    static readonly Collider[] ExitColliders = new Collider[32];

    enum RiderTransition { None, Mounting, Dismounting }
    const string HorseMountMirrorParameter = "HorseMountMirror";

    public string Id => companionId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? species.ToString() : displayName;
    public CompanionSpecies Species => species;
    public CompanionCommand Command => command;
    public string CompanionId => companionId;
    public bool IsTamed => tamed;
    public bool IsActiveCompanion => activeCompanion;
    public int HeartPoints => heartPoints;
    public bool IsMounted => mountedPlayer != null;
    public static IReadOnlyList<PersonalAnimal> Active => Registry;

    /// <summary>Includes mounting and dismounting, when tools and normal player actions must remain suspended.</summary>
    /// <summary>The animal this player rides now, or null.</summary>
    public static PersonalAnimal MountOf(PlayerController player)
    {
        foreach (var animal in Registry) if (animal != null && player != null && animal.mountedPlayer == player) return animal;
        return null;
    }

    public static bool HasRider(PlayerController player)
    {
        if(player==null)return false;
        foreach(var animal in Registry)if(animal!=null&&animal.mountedPlayer==player)return true;
        return false;
    }

    float MoveSpeed => Mathf.Lerp(normalSpeed, highHeartSpeed, Mathf.Clamp01(heartPoints / 1000f));

    void Awake()
    {
        if (string.IsNullOrWhiteSpace(companionId))
            companionId = $"{gameObject.scene.name}/{gameObject.name}/{transform.position.x:0.##}/{transform.position.z:0.##}";
        if (homePoint != null) homePosition = homePoint.position;
        else if (homePosition == Vector3.zero) homePosition = transform.position;
        if (string.IsNullOrWhiteSpace(homeScene)) homeScene = gameObject.scene.name;
        if (species == CompanionSpecies.Horse && transform.localScale.sqrMagnitude < .0001f)
            transform.localScale = Vector3.one * Mathf.Max(0.1f, adultHorseScale);
        if (riderTransitionProfile == null) riderTransitionProfile = Resources.Load<HorseRiderTransitionProfile>("Profiles/Horse Rider Transitions");
        if (animator == null && wild == null) animator = GetComponentInChildren<Animator>();
        ResolveSeatReferences();
        ApplyAnimation(false, false);
        foreach (PersonalAnimal existing in Registry)
            if (existing != null && existing != this && existing.companionId == companionId)
            { Destroy(gameObject); return; }
        if (persistBetweenScenes)
        {
            transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
        }
    }

    void OnEnable()
    {
        foreach (PersonalAnimal existing in Registry)
            if (existing != null && existing != this && existing.companionId == companionId)
            { enabled = false; return; }
        if (!Registry.Contains(this)) Registry.Add(this);
    }

    void OnDisable()
    {
        RestoreRiderAnimator();
        ForgetGuard();
        StopAllCoroutines();
        CancelSafeArrival();
        Registry.Remove(this);
        if (mountedPlayer != null) DismountImmediate();
    }

    void Update()
    {
        if (!tamed || Time.timeScale <= 0 || (TimeManager.Instance != null && TimeManager.Instance.IsPaused)) return;
        if (mountedPlayer != null)
        {
            if(!mountTransitionBusy) UpdateMounted();
            return;
        }
        ShowCommandPrompt();
        if (CanGuard && GuardStep(Time.deltaTime)) return;
        if (wild != null && WildStep(Time.deltaTime)) return;
        if (command == CompanionCommand.Stay) { if (!TreadWater()) ApplyAnimation(false, false); return; }

        Vector3 destination;
        float stopDistance;
        if (command == CompanionCommand.GoHome)
        {
            destination = homePoint != null ? homePoint.position : homePosition;
            stopDistance = 0.65f;
        }
        else
        {
            if (followTarget == null)
            {
                PlayerController player = FindFirstObjectByType<PlayerController>();
                if (player == null) return;
                followTarget = player.transform;
            }
            destination = followTarget.position - followTarget.forward * followDistance;
            stopDistance = followDistance;
        }

        float distance = Vector3.Distance(transform.position, destination);
        if (distance <= stopDistance)
        {
            path = null;
            pathFailedSince = -1f;
            CancelSafeArrival();
            if (command == CompanionCommand.GoHome) command = CompanionCommand.Stay;
            if (!TreadWater()) ApplyAnimation(false, false);
            return;
        }
        MoveTo(destination, distance);
    }

    void LateUpdate()
    {
        ShowGuardBar();
        if (mountedPlayer != null && mountTransitionBusy && riderTransition != RiderTransition.None)
            UpdateRiderTransitionPose();
        // Animator dapat menggeser hips setelah Update. Koreksi di LateUpdate membuat
        // pantat rider tetap menempel pada dudukan meski ukuran/scale horse berubah.
        else if (mountedPlayer != null && playerAttachedToMount)
            SnapRiderToSeat();
    }

    void MoveTo(Vector3 destination, float remainingDistance)
    {
        if (Time.time >= nextPathTime && (path == null || waypoint >= path.Count))
        {
            nextPathTime = Time.time + repathInterval;
            // Fallback grid AnimalWalkingPath mempunyai radius terbatas. Untuk tujuan jauh,
            // pecah perjalanan menjadi beberapa segmen supaya companion tetap berjalan.
            Vector3 pathDestination = destination;
            Vector3 flatDelta = destination - transform.position;
            flatDelta.y = 0f;
            float segmentDistance = Mathf.Clamp(farArrivalDistance * 0.65f, 12f, 24f);
            if (flatDelta.magnitude > segmentDistance)
                pathDestination = transform.position + flatDelta.normalized * segmentDistance;

            path = AnimalWalkingPath.Find(transform.position, pathDestination, transform);
            waypoint = 0;
            if (path == null)
            {
                if (pathFailedSince < 0f) pathFailedSince = Time.time;
                if (Time.time - pathFailedSince >= 6f) ScheduleSafeArrival(destination);
                ApplyAnimation(false, false);
                return;
            }
            CancelSafeArrival();
            pathFailedSince = -1f;
        }
        if (path == null || waypoint >= path.Count) return;
        float speed = MoveSpeed;
        Vector3 next = Vector3.MoveTowards(transform.position, path[waypoint], speed * Time.deltaTime);
        if (!AnimalWalkingPath.Ground(next, transform, out Vector3 ground)) { path = null; return; }
        Vector3 direction = ground - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 8f);
        transform.position = InWater(ground, true);
        // Swimming or wading puts the body below the waypoint's height, so compare on the ground plane.
        Vector3 toWaypoint = path[waypoint] - transform.position;
        if (new Vector2(toWaypoint.x, toWaypoint.z).magnitude < 0.15f && Mathf.Abs(toWaypoint.y) < 1.5f) waypoint++;
        ApplyAnimation(true, remainingDistance > 8f || heartPoints >= 700);
    }

    // --- Water: the ground search can land on the water surface collider (layer Water), which left the
    // companion standing on top of rivers and the sea. In shallow water it now walks on the bed (wading);
    // deeper than about half its height it swims: body sunk so only head and back show, a gentle bob,
    // paddling with the walk cycle and rings on the surface.
    static readonly RaycastHit[] WaterBedHits = new RaycastHit[16];
    bool swimming;
    float bodyHeight = -1f, lastSwimRipple;

    float BodyHeight
    {
        get
        {
            if (bodyHeight > 0f) return bodyHeight;
            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return bodyHeight = 0.6f;
            Bounds bounds = renderers[0].bounds;
            foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
            return bodyHeight = Mathf.Clamp(bounds.size.y, 0.3f, 2.5f);
        }
    }

    Vector3 InWater(Vector3 point, bool moving)
    {
        swimming = false;
        if (!Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit water, 6f,
                PlayerWadingLimit.WaterLayerMask, QueryTriggerInteraction.Collide))
            return point;
        float waterY = water.point.y;
        float bedY = waterY - 30f;
        // The ground search starts well above both the animal and the water: the sea plane runs on under the
        // islands, so the ground there lies above the "water" and the animal is on land, not swimming.
        float top = Mathf.Max(point.y, waterY) + 6f;
        int count = Physics.RaycastNonAlloc(new Vector3(point.x, top, point.z), Vector3.down, WaterBedHits, top - bedY,
            ~PlayerWadingLimit.WaterLayerMask, QueryTriggerInteraction.Ignore);
        float landY = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = WaterBedHits[i];
            if (hit.normal.y <= 0.15f || hit.transform.IsChildOf(transform) || hit.collider is CharacterController) continue;
            // Only ground within reach of the feet counts (not a roof or tree canopy high overhead).
            if (hit.point.y > point.y + 1.5f && !(hit.collider is TerrainCollider)) continue;
            if (hit.point.y <= waterY + 0.02f) bedY = Mathf.Max(bedY, hit.point.y);
            else landY = Mathf.Max(landY, hit.point.y);
        }
        if (landY > float.NegativeInfinity)
            // On land above the water. An animal left sunk below the ground is lifted back onto it.
            return point.y < landY - 0.3f ? new Vector3(point.x, landY, point.z) : point;
        float depth = waterY - bedY;
        if (depth <= 0.02f) return point;
        Vector3 surface = new(point.x, waterY + 0.01f, point.z);
        float height = BodyHeight;
        if (depth <= height * 0.45f)
        {
            if (moving && Time.time - lastSwimRipple > 0.35f)
            {
                lastSwimRipple = Time.time;
                WaterRipples.Emit(surface, 0.45f);
            }
            return new Vector3(point.x, bedY, point.z);
        }
        swimming = true;
        if (Time.time - lastSwimRipple > (moving ? 0.3f : 0.9f))
        {
            lastSwimRipple = Time.time;
            WaterRipples.Emit(surface, moving ? 0.7f : 0.4f);
            if (moving) FarmActionEffects.Burst(FarmEffect.Wade, surface, Vector3.zero, 0.18f, 1, false);
        }
        float bob = Mathf.Sin(Time.time * 3.2f + GetInstanceID() * 0.37f) * 0.025f;
        // Capped so the next ground search (which starts 1.2 m above and accepts 0.65 m of difference) still
        // finds the surface from a sunken body, even for a large animal.
        return new Vector3(point.x, waterY - Mathf.Min(height * 0.55f, 0.55f) + bob, point.z);
    }

    // While waiting in deep water the companion keeps paddling in place instead of standing idle.
    bool TreadWater()
    {
        Vector3 position = InWater(transform.position, false);
        if (!swimming)
        {
            if (position.y > transform.position.y + 0.25f) transform.position = position;
            return false;
        }
        transform.position = position;
        ApplyAnimation(true, false);
        return true;
    }

    void ShowCommandPrompt()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player == null || !PlayerInteractionTarget.Contains(player.transform, transform)) return;
        string label = species == CompanionSpecies.Horse ? "E: mengurus kuda" :
            species == CompanionSpecies.Dog ? wounded ? "E: mengobati anjing" : "E: memberi perintah ke anjing" : $"E: memberi perintah ke {DisplayName}";
        WorldInteractionPrompt.Request(this, transform, label, Vector3.Distance(player.transform.position, transform.position), 1.2f);
        if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E))
            CompanionCommandPanel.Show(this, player);
    }

    public void Call(Transform player)
    {
        if (!tamed || player == null || NeedsMedicine) return;
        SetActiveCompanion();
        followTarget = player;
        command = CompanionCommand.Follow;
        CancelSafeArrival();
        path = null;
        pathFailedSince = -1f;
        nextPathTime = 0f;
        // Too far to walk (another island, the other end of the map): after a moment it comes running in
        // from its own direction, just out of the player's way, instead of trekking for minutes.
        Vector3 flat = transform.position - player.position;
        flat.y = 0f;
        if (runInRoutine != null) StopCoroutine(runInRoutine);
        runInRoutine = null;
        if (flat.magnitude > WhistleRunInDistance)
            runInRoutine = StartCoroutine(RunInFromAfar(player, flat.normalized));
    }

    const float WhistleRunInDistance = 70f;
    // Separate from arrivalRoutine: walking (which cancels the safe arrival) must not cancel the run-in.
    Coroutine runInRoutine;

    IEnumerator RunInFromAfar(Transform player, Vector3 fromDirection)
    {
        float wait = Mathf.Max(farArrivalDelay, 1.6f);
        while (wait > 0f)
        {
            if (TimeManager.Instance == null || !TimeManager.Instance.IsPaused) wait -= Time.deltaTime;
            yield return null;
        }
        runInRoutine = null;
        if (player == null || command != CompanionCommand.Follow || mountedPlayer != null) yield break;
        // Try a few spots on its side of the player (then a bit around it) for dry, walkable ground.
        for (int attempt = 0; attempt < 9; attempt++)
        {
            float turn = (attempt + 1) / 2 * 35f * (attempt % 2 == 0 ? 1f : -1f);
            Vector3 direction = Quaternion.Euler(0f, turn, 0f) * fromDirection;
            Vector3 spot = player.position + direction * 18f;
            if (!TryGround(spot, out Vector3 ground) || Mathf.Abs(ground.y - player.position.y) > 6f) continue;
            Vector3 placed = InWater(ground, false);
            if (swimming) { swimming = false; continue; }
            transform.SetPositionAndRotation(placed, Quaternion.LookRotation(-direction));
            path = null;
            pathFailedSince = -1f;
            nextPathTime = 0f;
            SaveLoadFeedback.Instance?.ShowMessage($"{DisplayName} berlari datang mendengar siulan!");
            yield break;
        }
        // No open ground nearby: fall back to the normal safe arrival behind the player.
        ScheduleSafeArrival(player.position - player.forward * followDistance);
    }

    public void SetCommand(CompanionCommand value, Transform player = null)
    {
        if (!tamed || NeedsMedicine) return;
        if (value == CompanionCommand.Follow) SetActiveCompanion();
        command = value;
        if (player != null) followTarget = player;
        CancelSafeArrival();
        path = null;
        pathFailedSince = -1f;
        nextPathTime = 0f;
        SaveLoadFeedback.Instance?.ShowMessage($"{DisplayName}: {CommandLabel(value)}");
    }

    public void SetActiveCompanion()
    {
        foreach (PersonalAnimal other in Registry)
            if (other != null) other.activeCompanion = other == this;
    }

    public void SetTamed(bool value)
    {
        tamed = value;
        if (value) { SetActiveCompanion(); command = CompanionCommand.Stay; }
    }

    public void AddHeart(int amount) => heartPoints = Mathf.Clamp(heartPoints + amount, 0, 1000);

    public bool TryMount(PlayerController player)
    {
        if (!tamed || species != CompanionSpecies.Horse || player == null || mountedPlayer != null ||
            mountTransitionBusy || Vector3.Distance(player.transform.position, transform.position) > 3f) return false;
        PlayerAnimalCarry animalCarry = player.GetComponent<PlayerAnimalCarry>();
        if (animalCarry != null && animalCarry.HasAnimal)
        {
            SaveLoadFeedback.Instance?.ShowMessage("Turunkan hewan yang dibawa sebelum naik kuda.");
            return false;
        }
        SetActiveCompanion();
        mountedPlayer = player;
        mountedOriginalParent = player.transform.parent;
        riderWorldScale = player.transform.lossyScale;
        player.AcquireMovementLock(this);
        DisableMountedPlayerColliders();
        mountTransitionBusy=true;
        playerAttachedToMount=false;
        riderSideSign=Vector3.Dot(player.transform.position-transform.position,transform.right)>=0f?1f:-1f;
        Vector3 sideOffset=mountStartOffset;
        sideOffset.x=Mathf.Abs(sideOffset.x)*riderSideSign;
        PlacePlayerAtHorseOffset(player, sideOffset);
        player.transform.rotation=RiderFacing(0,true);
        CacheMountedPlayerHips(player);
        Vector3 standingPoint = player.CharacterAnimator != null && riderTransitionProfile != null
            ? player.CharacterAnimator.transform.TransformPoint(riderTransitionProfile.standingHipModelLocal)
            : mountedPlayerHips != null ? mountedPlayerHips.position : player.transform.position + Vector3.up * .9f;
        standingHipsLocalOffset = Quaternion.Inverse(player.transform.rotation) * (standingPoint - player.transform.position);
        player.SetRidingAnimation(false);
        SetHorseAnimationMirror(player,riderSideSign>0f);
        player.PlayMountHorseAnimation();
        BeginRiderTransition(RiderTransition.Mounting,GetSeatWorldPosition());
        StartCoroutine(MountRoutine());
        return true;
    }

    IEnumerator MountRoutine()
    {
        yield return WaitForRiderAnimation(true);
        if(mountedPlayer==null)
        {
            mountTransitionBusy=false;
            riderTransition=RiderTransition.None;
            yield break;
        }
        riderTransition=RiderTransition.None;
        AttachRiderToSeat();
        SnapRiderToSeat(true);
        mountedPlayer.SetRidingAnimation(true);
        SetHorseAnimationMirror(mountedPlayer,false);
        SnapRiderToSeat();
        mountTransitionBusy=false;
        SaveLoadFeedback.Instance?.ShowMessage($"Mounted {DisplayName} — WASD jalan, Shift lari, Space lompat, E turun");
    }

    void AttachRiderToSeat()
    {
        if (mountedPlayer == null || playerAttachedToMount)
            return;

        Transform seat = mountPoint != null ? mountPoint : transform;
        mountedPlayer.transform.SetParent(seat, true);
        mountedPlayer.transform.localRotation = Quaternion.identity;
        PreserveRiderScale();
        CacheMountedPlayerHips(mountedPlayer);
        SnapRiderToSeat();
        playerAttachedToMount=true;
        mountedVerticalVelocity = 0f;
        mountedCurrentSpeed = 0f;
        mountedMoveDirection = transform.forward;
        mountedGrounded = true;
        mountedAirborneSince = 0f;
        LeaveDeepWater();
        mountedLastSafePosition = transform.position;
        command = CompanionCommand.Stay;
    }

    public void Dismount()
    {
        if (mountedPlayer == null || mountTransitionBusy) return;
        PlayerController player=mountedPlayer;
        if(!TryDismountPosition(player,out Vector3 destination,out float side))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Sisi kuda terhalang. Pindah ke area yang lebih lapang untuk turun.");
            return;
        }
        mountTransitionBusy=true;riderSideSign=side;
        riderTransitionEndRoot=destination;
        riderTransitionRotation=transform.rotation;
        if(playerAttachedToMount)
        {
            player.transform.SetParent(mountedOriginalParent,true);
            playerAttachedToMount=false;
        }
        CacheMountedPlayerHips(player);
        BeginRiderTransition(RiderTransition.Dismounting,riderTransitionEndRoot);
        mountedPlayer.SetRidingAnimation(false);
        SetHorseAnimationMirror(mountedPlayer,riderSideSign>0f);
        mountedPlayer.PlayDismountHorseAnimation();
        StartCoroutine(DismountRoutine());
    }

    IEnumerator DismountRoutine()
    {
        PlayerController player=mountedPlayer;
        yield return WaitForRiderAnimation(false);
        if(player==null || mountedPlayer!=player)
        {
            mountTransitionBusy=false;
            riderTransition=RiderTransition.None;
            yield break;
        }
        riderTransition=RiderTransition.None;
        // X/Z sudah selesai dikontrol selama animasi. Jangan menimpanya lagi di akhir
        // karena itulah yang sebelumnya terlihat sebagai snap setelah klip selesai.
        Vector3 groundedPosition=player.transform.position;
        groundedPosition.y=riderTransitionEndRoot.y;
        player.transform.SetPositionAndRotation(groundedPosition,RiderFacing(1,false));
        RestoreMountedPlayerColliders();
        mountedPlayerHips=null;
        mountedVerticalVelocity=0f;
        mountedCurrentSpeed=0f;
        mountedGrounded=true;
        mountedAirborneSince=0f;
        player.ReleaseMovementLock(this);
        SetHorseAnimationMirror(player,false);
        mountedPlayer=null;
        mountTransitionBusy=false;
        SaveLoadFeedback.Instance?.ShowMessage($"Turun dari {DisplayName}");
    }

    void DetachMountedPlayer(PlayerController player)
    {
        if(playerAttachedToMount)
        {
            player.transform.SetParent(mountedOriginalParent, true);
            playerAttachedToMount=false;
        }
        if(TryDismountPosition(player,out var destination,out _))player.transform.SetPositionAndRotation(destination,transform.rotation);
        else PlacePlayerAtHorseOffset(player,dismountEndOffset);
        RestoreMountedPlayerColliders();
        riderTransition=RiderTransition.None;
        mountedPlayerHips=null;
        mountedVerticalVelocity = 0f;
        mountedCurrentSpeed = 0f;
        mountedGrounded = true;
        mountedAirborneSince = 0f;
    }

    void PlacePlayerAtHorseOffset(PlayerController player, Vector3 localOffset)
    {
        if (player == null) return;
        player.transform.SetPositionAndRotation(GetHorseOffsetGroundPosition(localOffset),transform.rotation);
    }

    Vector3 GetHorseOffsetGroundPosition(Vector3 localOffset)
    {
        // Offset memakai world unit agar tidak ikut membesar saat scale horse berubah.
        Vector3 candidate=transform.position+transform.rotation*localOffset;
        return TryGround(candidate,out Vector3 ground)?ground:candidate;
    }

    void CacheMountedPlayerHips(PlayerController player)
    {
        Animator riderAnimator=player!=null?player.CharacterAnimator:null;
        mountedPlayerHips=riderAnimator!=null&&riderAnimator.isHuman
            ?riderAnimator.GetBoneTransform(HumanBodyBones.Hips)
            :null;
        if(mountedPlayerHips!=null || riderAnimator==null) return;
        // Player.fbx uses a Generic Mixamo rig. Resolve its animated pelvis too,
        // so seating and transitions use the pose rather than capsule dimensions.
        foreach(Transform bone in riderAnimator.GetComponentsInChildren<Transform>(true))
        {
            string boneName=bone.name;
            int separator=boneName.LastIndexOf(':');
            if(separator>=0) boneName=boneName.Substring(separator+1);
            if(!string.Equals(boneName,"Hips",StringComparison.OrdinalIgnoreCase)) continue;
            mountedPlayerHips=bone;
            break;
        }
    }

    void BeginRiderTransition(RiderTransition transition,Vector3 endRoot)
    {
        riderTransition=transition;
        riderTransitionPhase=0;riderTransitionEntered=false;
        riderTransitionRotation=transform.rotation;
        riderTransitionEndRoot=endRoot;
        riderTransitionStartHips=mountedPlayerHips!=null
            ?mountedPlayerHips.position
            :mountedPlayer.transform.position;
    }

    void UpdateRiderTransitionPose()
    {
        if(mountedPlayer==null) return;
        bool mounting=riderTransition==RiderTransition.Mounting;
        if(HorseRiderTransitionProfile.TryPhase(mountedPlayer.CharacterAnimator,mounting,out float actual))riderTransitionPhase=actual;
        float phase=riderTransitionPhase;
        Vector3 endHips=mounting?GetSeatWorldPosition():riderTransitionEndRoot+RiderFacing(1,false)*standingHipsLocalOffset;
        float horizontal=riderTransitionProfile!=null?riderTransitionProfile.Horizontal(phase,mounting):Mathf.SmoothStep(0,1,phase);
        float vertical=riderTransitionProfile!=null?riderTransitionProfile.Vertical(phase,mounting):Mathf.SmoothStep(0,1,phase);
        Vector3 desiredHips=Vector3.Lerp(riderTransitionStartHips,endHips,horizontal);
        desiredHips.y=Mathf.Lerp(riderTransitionStartHips.y,endHips.y,vertical)+(riderTransitionProfile!=null?riderTransitionProfile.Lift(phase,mounting):0);
        if(riderTransitionProfile!=null)desiredHips+=riderTransitionRotation*Vector3.forward*riderTransitionProfile.ForwardOffset(phase,mounting);
        mountedPlayer.transform.rotation=RiderFacing(phase,mounting);
        PreserveRiderScale();
        if(mountedPlayerHips!=null)mountedPlayer.transform.position+=desiredHips-mountedPlayerHips.position;
        else mountedPlayer.transform.position=desiredHips-Vector3.up*.9f;
    }

    Quaternion RiderFacing(float phase,bool mounting)
    {
        float yaw=riderTransitionProfile!=null?riderTransitionProfile.Yaw(phase,mounting):0;
        return transform.rotation*Quaternion.Euler(0,yaw*(riderSideSign>0?-1:1),0);
    }

    IEnumerator WaitForRiderAnimation(bool mounting)
    {
        float elapsed=0;Animator animator=mountedPlayer!=null?mountedPlayer.CharacterAnimator:null;
        float fallback=mounting?mountActionDuration:dismountActionDuration;
        float timeout=riderTransitionProfile!=null?riderTransitionProfile.actionTimeout:8;
        while(mountedPlayer!=null && elapsed<timeout)
        {
            if(TimeManager.Instance!=null && TimeManager.Instance.IsPaused)
            {
                if(animator!=null&&!riderAnimatorPaused){riderAnimatorSpeed=animator.speed;animator.speed=0;riderAnimatorPaused=true;}
                yield return null;continue;
            }
            RestoreRiderAnimator();elapsed+=Time.deltaTime;
            if(HorseRiderTransitionProfile.TryPhase(animator,mounting,out float phase))
            {
                riderTransitionEntered=true;riderTransitionPhase=phase;if(phase>=.9999f)break;
            }
            else if(riderTransitionEntered){riderTransitionPhase=1;break;}
            else if(animator==null || animator.runtimeAnimatorController==null || !animator.HasState(0,Animator.StringToHash("Base Layer."+(mounting?"Mount Horse":"Dismount Horse"))))
            {
                riderTransitionPhase=Mathf.Clamp01(elapsed/Mathf.Max(.01f,fallback));if(riderTransitionPhase>=1)break;
            }
            yield return null;
        }
        RestoreRiderAnimator();riderTransitionPhase=1;
        if(mountedPlayer!=null)UpdateRiderTransitionPose();
    }
    void RestoreRiderAnimator()
    {
        if(!riderAnimatorPaused)return;
        if(mountedPlayer!=null&&mountedPlayer.CharacterAnimator!=null)mountedPlayer.CharacterAnimator.speed=riderAnimatorSpeed;
        riderAnimatorPaused=false;
    }
    void PreserveRiderScale()
    {
        if(mountedPlayer==null)return;
        Vector3 parentScale=mountedPlayer.transform.parent!=null?mountedPlayer.transform.parent.lossyScale:Vector3.one;
        mountedPlayer.transform.localScale=new Vector3(riderWorldScale.x/Mathf.Max(.001f,Mathf.Abs(parentScale.x)),riderWorldScale.y/Mathf.Max(.001f,Mathf.Abs(parentScale.y)),riderWorldScale.z/Mathf.Max(.001f,Mathf.Abs(parentScale.z)));
    }
    bool TryDismountPosition(PlayerController player,out Vector3 destination,out float side)
    {
        var capsule=player.GetComponent<CharacterController>();
        float radius=capsule!=null?capsule.radius*Mathf.Max(riderWorldScale.x,riderWorldScale.z):.28f;
        float height=capsule!=null?capsule.height*riderWorldScale.y:1.4f;
        float halfWidth=0;
        foreach(var collider in GetComponentsInChildren<Collider>())
            if(collider.enabled&&!collider.isTrigger){var b=collider.bounds;halfWidth=Mathf.Max(halfWidth,Mathf.Abs(Vector3.Dot(b.center-transform.position,transform.right))+Mathf.Abs(transform.right.x)*b.extents.x+Mathf.Abs(transform.right.z)*b.extents.z);}
        float offset=Mathf.Max(Mathf.Abs(dismountEndOffset.x),halfWidth+radius+.1f);
        foreach(float candidateSide in new[]{riderSideSign,-riderSideSign})
            foreach(float forward in new[]{0f,.45f,-.45f})
            {
                Vector3 point=transform.position+transform.rotation*new Vector3(candidateSide*offset,dismountEndOffset.y,dismountEndOffset.z+forward);
                if(!TryMountedGround(point,out point))continue;
                if (player.WadingLimit != null && !player.WadingLimit.CanStandAt(point)) continue;
                // A roof or tall prop beside the horse is not a safe standing spot.
                float step=capsule!=null?capsule.stepOffset*riderWorldScale.y:.3f;
                if(point.y-transform.position.y>Mathf.Max(.35f,step+.1f)||transform.position.y-point.y>.6f)continue;
                int count=Physics.OverlapCapsuleNonAlloc(point+Vector3.up*(radius+.04f),point+Vector3.up*Mathf.Max(radius+.04f,height-radius),radius*.95f,ExitColliders,MountedSurfaceLayers,QueryTriggerInteraction.Ignore);
                if(count==ExitColliders.Length)continue;
                bool blocked=false;
                for(int i=0;i<count;i++){var hit=ExitColliders[i];if(hit==null||hit.transform.IsChildOf(transform)||hit.transform.IsChildOf(player.transform)||hit.bounds.max.y<=point.y+.05f)continue;blocked=true;break;}
                if(blocked)continue;destination=point;side=candidateSide;return true;
            }
        // On a hillside neither side is level: any free ground around the horse will do, so nobody is stuck in the saddle.
        for(float reach=offset;reach<=offset+2f;reach+=.5f)
            for(int i=0;i<12;i++)
            {
                Vector3 point=transform.position+Quaternion.Euler(0f,i*30f,0f)*transform.right*(riderSideSign*reach);
                if(!TryMountedGround(point,out point)||Mathf.Abs(point.y-transform.position.y)>reach*1.7f)continue;
                if(player.WadingLimit!=null&&!player.WadingLimit.CanStandAt(point))continue;
                int count=Physics.OverlapCapsuleNonAlloc(point+Vector3.up*(radius+.3f),point+Vector3.up*Mathf.Max(radius+.3f,height-radius),radius*.8f,ExitColliders,MountedSurfaceLayers,QueryTriggerInteraction.Ignore);
                bool blocked=count==ExitColliders.Length;
                for(int k=0;k<count&&!blocked;k++){var hit=ExitColliders[k];blocked=hit!=null&&hit is not TerrainCollider&&!hit.transform.IsChildOf(transform)&&!hit.transform.IsChildOf(player.transform);}
                if(blocked)continue;
                destination=point;side=i<=3||i>=9?riderSideSign:-riderSideSign;return true;
            }
        destination=default;side=riderSideSign;return false;
    }
    static void SetHorseAnimationMirror(PlayerController player,bool mirrored)
    {
        Animator riderAnimator=player!=null?player.CharacterAnimator:null;
        if(riderAnimator==null) return;
        foreach(AnimatorControllerParameter parameter in riderAnimator.parameters)
        {
            if(parameter.name!=HorseMountMirrorParameter) continue;
            riderAnimator.SetBool(HorseMountMirrorParameter,mirrored);
            return;
        }
    }

    void RestoreMountedPlayerColliders()
    {
        foreach(var pair in mountedPlayerColliders)
            if(pair.Key!=null) pair.Key.enabled=pair.Value;
        mountedPlayerColliders.Clear();
    }

    void DisableMountedPlayerColliders()
    {
        mountedPlayerColliders.Clear();
        foreach(var collider in mountedPlayer.GetComponents<Collider>())
        {
            mountedPlayerColliders[collider]=collider.enabled;
            collider.enabled=false;
        }
    }

    Vector3 GetSeatWorldPosition()
    {
        Transform seat=mountPoint!=null?mountPoint:transform;
        Vector3 seatPosition=mountPoint!=null?mountPoint.position:transform.TransformPoint(mountLocalPosition);
        if(hasAnimatedSeatCalibration&&animatedSeatBone!=null)
            seatPosition=animatedSeatBone.TransformPoint(animatedSeatLocalOffset);
        else if(mountPoint==null&&saddleRenderer!=null&&saddleRenderer.gameObject.activeInHierarchy&&saddleRenderer.enabled)
            seatPosition.y=saddleRenderer.bounds.center.y;
        else if(animatedSeatBone!=null)
            seatPosition.y=animatedSeatBone.position.y;
        return seatPosition+seat.rotation*riderSeatOffset;
    }

    void SnapRiderToSeat(bool immediate = false)
    {
        if (mountedPlayer == null)
            return;

        Transform seat = mountPoint != null ? mountPoint : transform;
        Vector3 seatPosition = mountPoint != null
            ? mountPoint.position
            : transform.TransformPoint(mountLocalPosition);
        // Offset ini milik anatomi rider (ukurannya tetap), bukan anatomi horse.
        // Rotasi mengikuti dudukan, tetapi scale root horse tidak boleh menggandakan
        // koreksi vertikal karena akan menarik hips masuk ke badan horse adult.
        Vector3 seatOffset = seat.rotation * riderSeatOffset;
        Quaternion desiredSeatLocalRotation = Quaternion.identity;

        if (hasAnimatedSeatCalibration && animatedSeatBone != null)
        {
            // Posisi ini bergerak bersama Def_Spine, bukan bounds renderer yang relatif
            // statis. Karena itu rider ikut naik-turun dan maju-mundur bersama gait kuda.
            seatPosition = animatedSeatBone.TransformPoint(animatedSeatLocalOffset);
            Quaternion currentRelativeRotation = Quaternion.Inverse(transform.rotation) * animatedSeatBone.rotation;
            Quaternion animationDelta = currentRelativeRotation * Quaternion.Inverse(animatedSeatRestRelativeRotation);
            Quaternion followedDelta = Quaternion.Slerp(Quaternion.identity, animationDelta, riderSpineRotationFollow);
            Quaternion desiredWorldRotation = transform.rotation * followedDelta;
            desiredSeatLocalRotation = Quaternion.Inverse(seat.rotation) * desiredWorldRotation;
        }
        // Gunakan pusat pelana sebagai baseline. Offset kecil di Inspector menjadi
        // kalibrasi akhir terhadap pose Riding Idle milik player.
        else if (mountPoint == null && saddleRenderer != null && saddleRenderer.gameObject.activeInHierarchy && saddleRenderer.enabled)
            seatPosition.y = saddleRenderer.bounds.center.y;
        else if (animatedSeatBone != null)
            seatPosition.y = animatedSeatBone.position.y;
        seatPosition += seatOffset;

        float followBlend=immediate||mountTransitionBusy?1f:1f-Mathf.Exp(-riderSeatFollowSharpness*Time.deltaTime);
        PreserveRiderScale();
        mountedPlayer.transform.localRotation=Quaternion.Slerp(mountedPlayer.transform.localRotation,desiredSeatLocalRotation,followBlend);
        if(mountedPlayerHips!=null)
        {
            mountedPlayer.transform.position+=GetSeatWorldPosition()-mountedPlayerHips.position;
            return;
        }
        // Fallback untuk avatar non-Humanoid: perkirakan jarak root-ke-pantat dari
        // CharacterController sehingga root/kaki tidak ditempelkan ke atas saddle.
        CharacterController controller = mountedPlayer.GetComponent<CharacterController>();
        float approximateHipHeight = controller != null ? controller.height * 0.52f : 0.9f;
        Vector3 fallbackRoot = seatPosition - seat.up * approximateHipHeight;
        mountedPlayer.transform.position = Vector3.Lerp(mountedPlayer.transform.position, fallbackRoot, followBlend);
    }

    void ResolveSeatReferences()
    {
        saddleRenderer = null;
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer candidate = renderers[i];
            if (candidate != null && candidate.gameObject.activeInHierarchy && candidate.enabled &&
                candidate.name.IndexOf("saddle", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                saddleRenderer = candidate;
                break;
            }
        }

        animatedSeatBone = null;
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform candidate = children[i];
            if (candidate != null && string.Equals(candidate.name, "Def_Spine", StringComparison.OrdinalIgnoreCase))
            {
                animatedSeatBone = candidate;
                break;
            }
        }

        foreach(Transform candidate in children)
            if(candidate.name=="SaddleSeatAnchor"&&(mountPoint==null||mountPoint.parent==transform)){mountPoint=candidate;break;}
        if(animatedSeatBone!=null && (mountPoint==null || mountPoint.parent==transform))
        {
            Vector3 position=mountPoint!=null?mountPoint.position:transform.TransformPoint(mountLocalPosition);
            var marker=new GameObject("SaddleSeatAnchor").transform;marker.SetParent(animatedSeatBone,false);marker.SetPositionAndRotation(position,transform.rotation);mountPoint=marker;
        }
        hasAnimatedSeatCalibration = animatedSeatBone != null;
        if (hasAnimatedSeatCalibration)
        {
            Vector3 calibratedSeatPosition = mountPoint != null
                ? mountPoint.position
                : transform.TransformPoint(mountLocalPosition);
            // The authored marker represents the sitting surface. Saddle bounds
            // also include hanging straps/stirrups and place their centre too low.
            if (mountPoint == null && saddleRenderer != null && saddleRenderer.gameObject.activeInHierarchy && saddleRenderer.enabled)
                calibratedSeatPosition.y = saddleRenderer.bounds.center.y;
            animatedSeatLocalOffset = animatedSeatBone.InverseTransformPoint(calibratedSeatPosition);
            animatedSeatRestRelativeRotation = Quaternion.Inverse(transform.rotation) * animatedSeatBone.rotation;
        }
    }

    void DismountImmediate()
    {
        PlayerController player=mountedPlayer;
        if(player==null) return;
        player.SetRidingAnimation(false);
        DetachMountedPlayer(player);
        SetHorseAnimationMirror(player,false);
        var riderAnimator=player.CharacterAnimator;
        if(riderAnimator!=null&&riderAnimator.isActiveAndEnabled&&riderAnimator.runtimeAnimatorController!=null)
        {
            riderAnimator.ResetTrigger("MountHorse");riderAnimator.ResetTrigger("DismountHorse");
            if(riderAnimator.HasState(0,Animator.StringToHash("Base Layer.Locomotion")))riderAnimator.CrossFadeInFixedTime("Locomotion",.08f,0);
        }
        player.ReleaseMovementLock(this);
        mountedPlayer=null;
        mountTransitionBusy=false;
    }

    /// <summary>Test helper: jumps in the next frame.</summary>
    public static bool DebugJump;

    void UpdateMounted()
    {
        WorldInteractionPrompt.RequestClean(this, transform, "E: turun dari " + CompanionCommandPanel.LocalizedName(this), 0f, 1.8f);
        if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E)) { Dismount(); return; }
        bool blocked=GameplayInput.BlocksMovement;
        UpdateMountedMovement(blocked?Vector3.zero:mountedPlayer.ReadWorldMovementDirection(),
            !blocked&&mountedPlayer.IsSprintInputHeld,GameplayInput.GetKeyDown(KeyCode.Space)||DebugJump);
        DebugJump=false;
    }

    // Keyboard and touch share the same movement/jump step; Shift is held, never toggled.
    void UpdateMountedMovement(Vector3 direction, bool running, bool jumpPressed)
    {
        direction.y=0;direction=Vector3.ClampMagnitude(direction,1f);
        float inputMagnitude=direction.magnitude;
        if (direction.sqrMagnitude > 0.0001f)
        {
            direction.Normalize();
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 360f * Time.deltaTime);
            mountedMoveDirection = direction;
        }

        float walkSpeed=Mathf.Max(.1f,mountedPlayer.WalkingSpeed)*Mathf.Clamp(mountedWalkSpeedMultiplier,1.05f,1.5f);
        float runSpeed=Mathf.Max(walkSpeed+.1f,mountedSpeed);
        float targetSpeed = (running?runSpeed:walkSpeed) * inputMagnitude;
        float speedChange = targetSpeed > mountedCurrentSpeed ? mountedAcceleration : mountedDeceleration;
        mountedCurrentSpeed = Mathf.MoveTowards(mountedCurrentSpeed, targetSpeed, speedChange * Time.deltaTime);
        if (mountedMoveDirection.sqrMagnitude < 0.0001f)
            mountedMoveDirection = transform.forward;
        Vector3 horizontalDelta = mountedMoveDirection.normalized * mountedCurrentSpeed * Time.deltaTime;
        Vector3 horizontalTarget = ResolveMountedHorizontalTarget(horizontalDelta);
        PlayerWadingLimit limit = mountedPlayer.WadingLimit;
        if (limit != null)
            horizontalTarget = transform.position + limit.LimitTravel(transform.position,
                horizontalTarget - transform.position, PlayerDimensions.StepOffset, transform, MountedDepth);
        // The horse is long: its chest must have footing too, or it walks off a cliff edge or a pier and its front
        // half hangs over the water. Probe ahead of the body for ground at most a step-down below, not under deep water.
        if (horizontalDelta.sqrMagnitude > 0.000001f && !MountedFrontHasFooting(horizontalTarget, mountedMoveDirection.normalized, limit))
            horizontalTarget = new Vector3(transform.position.x, horizontalTarget.y, transform.position.z);
        horizontalTarget = PushOut(horizontalTarget);
        bool hasGround = TryMountedGround(horizontalTarget, out Vector3 ground);
        if (hasGround && transform.position.y <= ground.y + (mountedGrounded ? 0.35f : 0.08f) && mountedVerticalVelocity <= 0f)
        {
            mountedGrounded = true;
            mountedVerticalVelocity = 0f;
            horizontalTarget.y = ground.y;
            if (limit == null || limit.CanStandAt(horizontalTarget, MountedDepth)) mountedLastSafePosition = horizontalTarget;
            mountedAirborneSince = 0f;
        }
        else
        {
            if (mountedGrounded) mountedAirborneSince = Time.time;
            mountedGrounded = false;
            horizontalTarget.y = transform.position.y;
        }

        if (mountedGrounded && jumpPressed && Time.time >= nextMountedJumpTime)
        {
            mountedVerticalVelocity = Mathf.Sqrt(2f * mountedGravity * mountedJumpHeight);
            mountedGrounded = false;
            mountedAirborneSince = Time.time;
            nextMountedJumpTime = Time.time + mountedJumpCooldown;
        }

        if (!mountedGrounded)
        {
            mountedVerticalVelocity -= mountedGravity * Time.deltaTime;
            horizontalTarget.y = transform.position.y + mountedVerticalVelocity * Time.deltaTime;
            if (hasGround && horizontalTarget.y <= ground.y && mountedVerticalVelocity <= 0f)
            {
                horizontalTarget.y = ground.y;
                mountedVerticalVelocity = 0f;
                mountedGrounded = true;
                if (limit == null || limit.CanStandAt(horizontalTarget, MountedDepth)) mountedLastSafePosition = horizontalTarget;
                mountedAirborneSince = 0f;
            }
        }

        transform.position = horizontalTarget;
        if (limit != null && mountedGrounded && limit.WaterDepth(horizontalTarget) > MountedDepth + .3f)
        {
            // Slid or jumped in after all: back to where the horse could last stand.
            if (mountedDeepSince <= 0f) mountedDeepSince = Time.time;
            else if (Time.time - mountedDeepSince > .4f)
            {
                mountedDeepSince = 0f;
                transform.position = mountedLastSafePosition;
                LeaveDeepWater();
                mountedLastSafePosition = transform.position;
                mountedCurrentSpeed = 0f;
            }
        }
        else mountedDeepSince = 0f;
        if (!mountedGrounded && mountedVerticalVelocity <= 0f &&
            (transform.position.y < mountedLastSafePosition.y - mountedFallRecoveryDistance ||
             (!hasGround && mountedAirborneSince > 0f && Time.time - mountedAirborneSince >= mountedFallRecoveryDelay)))
        {
            transform.position = mountedLastSafePosition;
            mountedVerticalVelocity = 0f;
            mountedGrounded = true;
            mountedAirborneSince = 0f;
            SaveLoadFeedback.Instance?.ShowMessage($"{DisplayName} kembali ke posisi aman.");
        }
        if (!mountedGrounded && jumpController != null)
            ApplyController(jumpController);
        else
            // The existing tree's Walk clip is at .28; using speed/runSpeed here
            // would blend slow walking with Idle and visibly slide the feet.
            ApplyLocomotion(mountedCurrentSpeed<=walkSpeed
                ?.28f*Mathf.Clamp01(mountedCurrentSpeed/walkSpeed)
                :Mathf.Lerp(.28f,1f,Mathf.InverseLerp(walkSpeed,runSpeed,mountedCurrentSpeed)));
    }

    void ScheduleSafeArrival(Vector3 destination)
    {
        if (arrivalRoutine == null) arrivalRoutine = StartCoroutine(SafeArrival(destination));
    }

    IEnumerator SafeArrival(Vector3 destination)
    {
        float remaining = farArrivalDelay;
        while (remaining > 0f)
        {
            if (TimeManager.Instance == null || !TimeManager.Instance.IsPaused)
                remaining -= Time.deltaTime;
            yield return null;
        }

        if (command == CompanionCommand.Stay)
        {
            arrivalRoutine = null;
            yield break;
        }
        if (command == CompanionCommand.Follow && followTarget != null)
            destination = followTarget.position - followTarget.forward * followDistance;
        else if (command == CompanionCommand.GoHome)
            destination = homePoint != null ? homePoint.position : homePosition;

        if (TryGround(destination, out Vector3 ground)) transform.position = ground;
        else transform.position = destination;
        path = null;
        pathFailedSince = -1f;
        arrivalRoutine = null;
        SaveLoadFeedback.Instance?.ShowMessage($"{DisplayName} datang setelah mendengar siulan.");
    }

    void CancelSafeArrival()
    {
        if (arrivalRoutine == null) return;
        StopCoroutine(arrivalRoutine);
        arrivalRoutine = null;
    }

    bool TryGround(Vector3 point, out Vector3 ground)
    {
        // AnimalWalkingPath mengabaikan collider milik companion sendiri. Ini mencegah
        // horse perlahan naik karena raycast mengenai collider tubuhnya saat ditunggangi.
        if (AnimalWalkingPath.Ground(point, transform, out ground)) return true;
        if (NavMesh.SamplePosition(point, out NavMeshHit navHit, 4f, NavMesh.AllAreas))
        { ground = navHit.position; return true; }
        ground = point; return false;
    }

    int MountedSurfaceLayers => mountedPlayer != null && mountedPlayer.WadingLimit != null
        ? ~PlayerWadingLimit.WaterLayerMask : ~0;

    /// <summary>
    /// Ground check khusus mount. Berbeda dari pathfinding, collider di samping tidak
    /// membatalkan terrain yang valid sehingga kuda tetap bisa mendarat dekat object.
    /// </summary>
    // The water may reach the horse's belly, not its back: the rider's legs stay dry.
    const float MountedDepth = 0.6f;
    float mountedDeepSince;

    /// <summary>A horse that was swimming when it was mounted is brought to the nearest bank.</summary>
    void LeaveDeepWater()
    {
        PlayerWadingLimit limit = mountedPlayer != null ? mountedPlayer.WadingLimit : null;
        if (limit == null || SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior) return;
        Vector3 at = transform.position;
        if (TryMountedGround(at, out Vector3 here) && limit.CanStandAt(here, MountedDepth)) return;
        for (float radius = 1f; radius <= 30f; radius += 1f)
            for (int i = 0; i < 20; i++)
            {
                Vector3 point = at + Quaternion.Euler(0f, i * 18f, 0f) * Vector3.forward * radius;
                if (!TryMountedGround(point, out Vector3 ground) || ground.y - at.y > 5f || limit.WaterDepth(ground) > .25f) continue;
                if (Physics.CheckSphere(ground + Vector3.up * 1.1f, .55f, MountedSurfaceLayers & ~(1 << gameObject.layer | 1 << mountedPlayer.gameObject.layer), QueryTriggerInteraction.Ignore)) continue;
                transform.position = ground;
                return;
            }
    }

    const float MountedFrontReach = 0.85f, MountedMaxStepDown = 0.9f, MountedHillStep = 1.55f;

    bool MountedFrontHasFooting(Vector3 target, Vector3 direction, PlayerWadingLimit limit)
    {
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior) return true;
        Vector3 front = target + direction * MountedFrontReach;
        // In the air the drop counts from where it jumped off, or the horse stopped dead over every slope.
        float feet = mountedGrounded ? transform.position.y : Mathf.Min(transform.position.y, mountedLastSafePosition.y);
        Vector3 origin = new(front.x, feet + 1.5f, front.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, MountedGroundHits, 1.5f + MountedHillStep, MountedSurfaceLayers,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = MountedGroundHits[i];
            if (hit.collider == null || hit.transform.IsChildOf(transform) ||
                (mountedPlayer != null && hit.transform.IsChildOf(mountedPlayer.transform)))
                continue;
            // A hillside may fall away faster than a ledge or a pier: it is ridden down, not stepped off.
            if (hit.distance > 1.5f + MountedMaxStepDown && hit.collider is not TerrainCollider) continue;
            if (Trunk(hit)) continue;
            if (limit == null || limit.CanStandAt(hit.point, MountedDepth)) return true;
        }
        return false;
    }

    bool TryMountedGround(Vector3 point, out Vector3 ground)
    {
        ground = point;
        Vector3 origin = point + Vector3.up * 3f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, MountedGroundHits, 10f, MountedSurfaceLayers,
            QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        RaycastHit selected = default;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = MountedGroundHits[i];
            if (hit.collider == null || hit.distance >= nearest || hit.normal.y < (hit.collider is TerrainCollider ? 0.25f : 0.65f) ||
                hit.transform.IsChildOf(transform) ||
                (mountedPlayer != null && hit.transform.IsChildOf(mountedPlayer.transform)))
                continue;
            if (!Carries(hit, point.y)) continue;
            nearest = hit.distance;
            selected = hit;
        }
        // Terrain always carries, however steep: without this the horse fell through the bank beside the water.
        bool outside = SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsInsideInterior;
        float land = outside ? FishingWaterSurface.GroundHeight(point) : float.NegativeInfinity;
        if (float.IsPositiveInfinity(nearest))
        {
            if (float.IsNegativeInfinity(land) || land < point.y - 7f) return false;
            ground = new Vector3(point.x, land, point.z);
            return true;
        }
        ground = selected.point;
        if (land > ground.y) ground.y = land;
        return true;
    }

    /// <summary>The top of a trunk is no floor, and nothing that begins above the horse's knees is either: otherwise a
    /// jump beside a tree ended on top of it.</summary>
    static bool Carries(RaycastHit hit, float feet)
    {
        if (Trunk(hit)) return false;
        return hit.collider is TerrainCollider || hit.point.y <= feet + MountedLowStep + .2f;
    }

    // A standing tree, either as its own object or as one the terrain draws (those answer as the terrain itself).
    static bool Trunk(RaycastHit hit)
    {
        if (hit.collider is TerrainCollider) return hit.point.y > FishingWaterSurface.GroundHeight(hit.point) + .5f;
        var tree = hit.collider.GetComponentInParent<WorldTree>();
        return tree != null && tree.GrowthState == TreeGrowthState.Standing;
    }

    static readonly Collider[] MountedOverlaps = new Collider[16];

    /// <summary>The horse turned or landed inside a trunk or a prop: it is moved out sideways, quickly but not in one jump.</summary>
    Vector3 PushOut(Vector3 at)
    {
        Collider body = GetComponent<Collider>();
        if (body == null) return at;
        Bounds bounds = body.bounds;
        float radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * .9f, .15f, .85f);
        Vector3 middle = bounds.center + (at - transform.position);
        Vector3 up = Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
        int count = Physics.OverlapCapsuleNonAlloc(middle - up, middle + up, radius, MountedOverlaps, MountedSurfaceLayers, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < count; i++)
        {
            Collider other = MountedOverlaps[i];
            Bounds size = other.bounds;
            // Only things one can get out of: no walls, floors or ground, nothing low enough to stand on.
            if (other is TerrainCollider or CharacterController || other is MeshCollider { convex: false } || size.size.x > 4f || size.size.z > 4f || size.max.y < at.y + MountedLowStep + .2f ||
                other.transform.IsChildOf(transform) || mountedPlayer != null && other.transform.IsChildOf(mountedPlayer.transform) || other.GetComponentInParent<FieldArea>() != null) continue;
            Vector3 axis = new(middle.x, Mathf.Clamp(size.center.y, middle.y - up.y, middle.y + up.y), middle.z), away = axis - other.ClosestPoint(axis);
            away.y = 0f;
            float gap = away.magnitude;
            if (gap >= radius) continue;
            if (gap < .01f)
            {
                away = middle - size.center;
                away.y = 0f;
                if (away.sqrMagnitude < .0001f) away = -transform.forward;
            }
            push += away.normalized * (radius - gap + .02f);
        }
        return at + Vector3.ClampMagnitude(push, 5f * Time.deltaTime);
    }

    // Steep ground is a wall only when it rises higher than the horse can climb within its own length.
    bool HillAhead(Vector3 direction) => TryMountedGround(transform.position + direction * MountedFrontReach, out Vector3 ahead) && ahead.y - transform.position.y <= MountedHillStep;

    const float MountedLowStep = 0.4f;

    // The edge of a bridge deck or a plank: low, nothing standing on it, and ground at that height behind it.
    bool LowStep(RaycastHit hit, Vector3 feet, Vector3 direction)
    {
        if (hit.collider is TerrainCollider || hit.point.y - feet.y > MountedLowStep) return false;
        Vector3 above = new Vector3(hit.point.x, feet.y + MountedLowStep + .05f, hit.point.z) - direction * .5f;
        if (hit.collider.Raycast(new Ray(above, direction), out _, 1f)) return false;
        return TryMountedGround(feet + direction * MountedFrontReach, out Vector3 ahead) && ahead.y - feet.y <= MountedLowStep + .2f;
    }

    /// <summary>Menahan gerak horizontal mount sebelum capsule memasuki dinding atau prop.</summary>
    Vector3 ResolveMountedHorizontalTarget(Vector3 delta)
    {
        Vector3 start = transform.position;
        delta.y = 0f;
        float distanceToMove = delta.magnitude;
        if (distanceToMove <= 0.0001f) return start;

        Collider body = GetComponent<Collider>();
        Vector3 desiredTarget = start + delta;
        if (body == null) return desiredTarget;
        Bounds bounds = body.bounds;
        float radius = Mathf.Clamp(Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f, 0.15f, 0.85f);
        Vector3 bottom = bounds.center - Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
        Vector3 top = bounds.center + Vector3.up * Mathf.Max(0f, bounds.extents.y - radius);
        Vector3 moveDirection = delta / distanceToMove;
        int count = Physics.CapsuleCastNonAlloc(bottom, top, radius, moveDirection,
            MountedCollisionHits, distanceToMove + mountedCollisionSkin, MountedSurfaceLayers, QueryTriggerInteraction.Ignore);
        float nearestWall = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = MountedCollisionHits[i];
            if (hit.collider == null || hit.transform.IsChildOf(transform) || hit.normal.y >= 0.65f ||
                hit.distance <= 0.001f ||
                hit.collider is TerrainCollider && !Trunk(hit) && HillAhead(moveDirection) ||
                LowStep(hit, start, moveDirection) ||
                hit.collider.GetComponentInParent<FieldArea>() != null ||
                (mountedPlayer != null && hit.transform.IsChildOf(mountedPlayer.transform)))
                continue;
            nearestWall = Mathf.Min(nearestWall, hit.distance);
        }
        if (!float.IsPositiveInfinity(nearestWall))
            distanceToMove = Mathf.Max(0f, nearestWall - mountedCollisionSkin);
        return start + moveDirection * distanceToMove;
    }

    void ApplyAnimation(bool moving, bool running)
    {
        // It looks at the ground it covers by itself; only swimming on the spot has to be told.
        if (wild != null) { wild.Alert = false; wild.Paddling = moving && swimming; return; }
        if (animator == null) return;
        if (locomotionController != null)
        {
            ApplyLocomotion(moving ? running ? 1f : 0.45f : 0f);
            return;
        }
        RuntimeAnimatorController desired = moving ? running && runController != null ? runController : moveController : idleController;
        ApplyController(desired);
    }

    void ApplyLocomotion(float normalizedSpeed)
    {
        if (animator == null) return;
        if (locomotionController == null)
        {
            ApplyAnimation(normalizedSpeed > 0.03f, normalizedSpeed > 0.62f);
            return;
        }
        ApplyController(locomotionController);
        animator.SetFloat(locomotionSpeedParameter, Mathf.Clamp01(normalizedSpeed), 0.16f, Time.deltaTime);
    }

    void ApplyController(RuntimeAnimatorController desired)
    {
        if (animator != null && desired != null && desired != appliedController)
        { animator.runtimeAnimatorController = desired; appliedController = desired; }
    }

    public PersonalAnimalSaveData Capture() => new()
    {
        companionId = companionId, displayName = displayName, species = species, command = command,
        economyId=economyId,
        tamed = tamed, activeCompanion = activeCompanion, heartPoints = heartPoints,
        homeScene = homeScene, homeX = homePosition.x, homeY = homePosition.y, homeZ = homePosition.z,
        x = transform.position.x, y = transform.position.y, z = transform.position.z,
        hasGuardHealth = CanGuard, guardHealth = GuardHealth, wounded = wounded,
        wildKind = wild != null ? wild.Kind : WildKind.None, wildLevel = WildLevel, wildSize = wild != null ? wild.Size : 0f, wildMost = wildMost
    };

    public void Restore(PersonalAnimalSaveData data)
    {
        if (data == null) return;
        displayName = data.displayName; species = data.species; command = data.command; tamed = data.tamed;
        if(!string.IsNullOrEmpty(data.economyId))economyId=data.economyId;
        activeCompanion = data.activeCompanion; heartPoints = Mathf.Clamp(data.heartPoints, 0, 1000);
        homeScene = data.homeScene; homePosition = new Vector3(data.homeX, data.homeY, data.homeZ);
        transform.position = new Vector3(data.x, data.y, data.z); path = null; nextPathTime = 0f;
        ForgetGuard();
        guardHealth = data.hasGuardHealth && data.guardHealth < GuardMaxHealth ? Mathf.Max(1f, data.guardHealth) : -1f;
        wounded = data.hasGuardHealth && data.wounded && species == CompanionSpecies.Dog;
        guardHurtAt = -100f;
        // Saved while it was still running off: it has arrived by now.
        runOffUntil = wounded && Vector3.Distance(transform.position, homePosition) > 2f ? .01f : -1f;
    }

    public static List<PersonalAnimalSaveData> CaptureAll()
    {
        List<PersonalAnimalSaveData> result = new();
        foreach (PersonalAnimal animal in Registry) if (animal != null) result.Add(animal.Capture());
        return result;
    }

    public static void RestoreAll(List<PersonalAnimalSaveData> data)
    {
        RaiseSaved(data);
        if (data == null) return;
        foreach (PersonalAnimalSaveData saved in data)
            foreach (PersonalAnimal animal in Registry)
                if (animal != null && animal.companionId == saved.companionId) { animal.Restore(saved); break; }
    }

    static string CommandLabel(CompanionCommand value) => value switch
    { CompanionCommand.Follow => "Ikuti Saya", CompanionCommand.GoHome => "Pulang", _ => "Tunggu" };
}
