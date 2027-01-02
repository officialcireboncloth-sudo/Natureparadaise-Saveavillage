using System.Collections.Generic;
using UnityEngine;

public enum FishingState : byte { Idle, WaitingForBite, Bite, Minigame, Charging, Casting, Catching, Result }

[DisallowMultipleComponent]
// Draw the line after the presentation has positioned/bent the hand-attached rod this frame.
[DefaultExecutionOrder(1300)]
/// <summary>Orkestrator cast, bite, hook, minigame, reward, stamina, visual, dan audio fishing.</summary>
public sealed class FishingSystem : MonoBehaviour
{
    const float ReelPracticeDuration = 1.2f;

    [Header("Input")]
    [SerializeField] KeyCode reelKey = KeyCode.F;
    [SerializeField] bool allowLeftMouse = true;

    [Header("Player")]
    [SerializeField, HideInInspector, Min(0f)] float castStaminaCost = 0.5f;
    [SerializeField, Min(0.05f)] float lineStressGain = 0.55f;
    [SerializeField, Min(0.05f)] float lineStressRecovery = 0.8f;

    [Header("Bait & Fishing Progress")]
    [SerializeField] ItemSO equippedBait;
    [SerializeField, Min(1)] int fishingLevel = 1;
    [SerializeField, Min(0)] int fishingExperience;

    [Header("Animation (Optional)")]
    [SerializeField] Animator animator;
    [SerializeField] string castTrigger = "Cast";
    [SerializeField] string hookTrigger = "Hook";
    [SerializeField] string catchTrigger = "Catch";
    [SerializeField] string fishingActiveParameter = "FishingActive";

    [Header("Audio / Visual Slots")]
    [SerializeField] AudioClip castSound;
    [SerializeField] AudioClip biteSound;
    [SerializeField] AudioClip reelSound;
    [SerializeField] AudioClip catchSound;
    [SerializeField] GameObject fishingRodVisual;
    [SerializeField] Transform lineOrigin;

    [Header("Power Cast & Catch Presentation")]
    [SerializeField, Min(0.1f)] float chargeDuration = 1.8f;
    [SerializeField, Min(0.1f)] float bobberFlightDuration = 0.7f;
    [SerializeField, Range(0f,1f)] float castReleaseNormalizedTime = 0.45f;
    [SerializeField, Min(0.1f)] float resultDisplayDuration = 3f;
    [SerializeField, Min(0.1f)] float catchAnimationDuration = 2.5f;
    float chargeElapsed, castElapsed, swingDuration, castReach;
    float activeSizeCapKg = float.MaxValue, activeSizeBias = 1f;
    bool chargeWithMouse, chargeWithTouch, bobberReleased, landed;
    bool catchSplashShown;
    Vector3 catchSplashPoint;
    Vector3 castTarget, flightOrigin;
    FishingPresentation presentation;
    bool usesGeneratedRod;
    int presentedRodLevel;
    ItemSO pendingItem;
    int pendingQuality;
    float pendingSize;
    public float CastPower { get; private set; }
    public float CastDistance { get; private set; }
    public bool HasCastPreview { get; private set; }
    public Vector3 CastPreviewPoint { get; private set; }
    public float PreviewCastDistance { get; private set; }
    public string CastBand => CastPower < 0.34f ? "LOW" : CastPower < 0.67f ? "MEDIUM" : CastPower < 0.99f ? "HIGH" : "MAX";
    public string CatchLocation { get; private set; }
    public ItemSO ResultItem => pendingItem;
    public bool ResultIsJunk => pendingItem != null && pendingItem.category != ItemCategory.Fish;
    public FishRarity ResultRarity => activeFish != null && !ResultIsJunk ? activeFish.rarity : FishRarity.Common;
    public bool HasCatchDisplay => presentation != null && presentation.HasCatchDisplay;
    public Vector3 CatchLabelPoint => presentation != null ? presentation.CatchLabelPoint : transform.position + Vector3.up * 2.4f;
    public Vector3 BodyPoint => presentation != null ? presentation.BodyPoint : transform.position + Vector3.up * 1.1f;
    /// <summary>The catch waits in the hand until the player keeps or releases it (or the card times out: kept).</summary>
    public bool AwaitingCatchDecision => State == FishingState.Result && pendingItem != null;
    public int ResultPrice
    {
        get
        {
            ItemSO item = pendingItem;
            if (item == null) return 0;
            int stars = Mathf.Max(0, pendingQuality);
            return item.sellPricesByStars != null && stars < item.sellPricesByStars.Length && item.sellPricesByStars[stars] > 0
                ? item.sellPricesByStars[stars] : item.sellPrice;
        }
    }
    public string ResultDescription => pendingItem != null ? pendingItem.inventoryDescription : "";

    public void KeepCatch()
    {
        if (State == FishingState.Result) CleanupSession(true);
    }

    /// <summary>Lets the fish go (or throws the junk back): nothing goes into the bag.</summary>
    public void ReleaseCatch()
    {
        if (!AwaitingCatchDecision) return;
        bool junk = ResultIsJunk;
        pendingItem = null;
        Vector3 water = castTarget;
        FarmActionEffects.Burst(FarmEffect.FishCast, water, sound: true);
        WaterRipples.Emit(water, 1f);
        SaveLoadFeedback.Instance?.ShowMessage(junk ? "Sampah dibuang." : "Ikan dilepas kembali ke air.");
        CleanupSession(true);
    }
    public Vector3 HeadPoint => presentation != null ? presentation.HeadPoint : transform.position + Vector3.up * 2.1f;
    public float ResultSize => pendingSize;
    public int ResultQuality => pendingQuality;
    public float ResultTimeRemaining => State == FishingState.Result ? stateTimer : 0f;

    [Header("Rod Grip")]
    [Tooltip("Local grip rotation for the right-hand bone during fishing.")]
    [SerializeField] Vector3 rodGripEuler = new(0f, -90f, 90f);
    [SerializeField, Range(0f, 85f)] float carryRodElevation = 55f;
    public Quaternion RodGripRotation => Quaternion.Euler(rodGripEuler);
    public Vector3 RodFacing => movement != null ? movement.FacingDirection : transform.forward;
    public float CarryRodElevation => carryRodElevation;

    PlayerController movement;
    PlayerToolHotbar hotbar;
    PlayerStatusSystem status;
    Inventory inventory;
    PlayerGatheringTool gathering;
    PlayerAnimalCarry animalCarry;
    InventoryHotbarUI hotbarUI;
    FishingMinigameUI ui;
    AudioSource audioSource;
    FishingSpot activeSpot;
    FishingSpot aimedSpot;
    Camera worldCamera;
    FishDefinitionSO activeFish;
    FishDefinitionSO junkMinigameProfile;
    ItemSO activeJunk;
    ItemSO activeCastBait;
    int activeCastBaitRemaining;
    GameObject bobber;
    LineRenderer fishingLine;
    Material fishingLineMaterial;
    float stateTimer;
    float catchProgress;
    // Tarik-ulur: the fish alternates calm (reel in) and struggling (let go). The hooked fish is a real model in the water.
    bool struggling;
    float phaseTimer;
    // The fight: the fish rests (reel in), runs to one side (hold the opposite way, don't reel) or leaps (let go).
    // It tires as the player fights it; a tired fish comes in fast. Heavier fish pull harder and longer.
    enum FightPhase : byte { Calm, Run, Jump }
    FightPhase fightPhase;
    int runDirection;
    float fishStamina = 1f, fishStrength = 1f, jumpDuration;
    // The hooked fish fights as a shadow; its real body shows when it leaps and when it is pulled up close.
    GameObject hookedModel;
    /// <summary>Test hook: forces the counter input (an automated test cannot press keys).</summary>
    internal bool CounterOverride;
    GameObject hookedFish;
    Vector3 fishPoint, fishPullDirection;
    float fishStartDistance, fishLateral;
    // The fish that swims to the bobber before it bites (or only looks and leaves).
    const float ApproachDuration = 2.8f;
    bool approachStarted, teaseOnly;
    Vector3 approachFrom;
    Quaternion approachRotation;
    bool hookedIsShadow;
    ItemSO approachItem;
    float bobberDip;
    float lineStress;
    float minigameElapsed;
    float successfulContactTime;
    bool reelStarted, waitingForHookRelease;
    float reelPracticeRemaining;
    Vector3 bobberBasePosition;

    public FishingState State { get; private set; }
    internal bool GuaranteeRareFishForTesting { get; set; }
    public KeyCode ReelKey => reelKey;
    public FishDefinitionSO ActiveFish => activeFish;
    public string ActiveCatchLabel => activeJunk != null ? activeJunk.itemName : activeFish != null ? activeFish.item.itemName : "Fishing";
    public float CatchProgress => catchProgress;
    public float LineStress => lineStress;
    internal bool ReelStarted => reelStarted;
    internal bool NeedsHookRelease => waitingForHookRelease && IsReeling;
    internal bool CanReelWithMouse => allowLeftMouse;
    /// <summary>The hooked fish is thrashing: reeling now builds line tension fast.</summary>
    public bool FishStruggling => State == FishingState.Minigame && reelStarted && reelPracticeRemaining <= 0f && struggling;
    /// <summary>A short warning before the fish starts to thrash.</summary>
    public bool StruggleWarning => State == FishingState.Minigame && reelStarted && !struggling && phaseTimer < 0.5f;
    bool Fighting => State == FishingState.Minigame && reelStarted && reelPracticeRemaining <= 0f;
    /// <summary>The fish is running to one side: hold the opposite way.</summary>
    public bool FishRunning => Fighting && fightPhase == FightPhase.Run;
    /// <summary>The fish leaps out of the water: let go of the reel or the line snaps.</summary>
    public bool FishJumping => Fighting && fightPhase == FightPhase.Jump;
    public bool FishTired => State == FishingState.Minigame && fishStamina < 0.25f;
    public float FishStamina => fishStamina;
    /// <summary>Flat world direction the player must pull the rod while the fish runs (zero otherwise).</summary>
    public Vector3 CounterDirection => FishRunning ? -Vector3.Cross(Vector3.up, fishPullDirection) * runDirection : Vector3.zero;
    /// <summary>Line out to the fish, in metres.</summary>
    public float LineMeters
    {
        get
        {
            if (State != FishingState.Minigame) return 0f;
            Vector3 d = fishPoint - transform.position;
            d.y = 0f;
            return d.magnitude;
        }
    }
    /// <summary>The player holds the rod against the running fish (keys in camera space, or the on-screen arrow).</summary>
    public bool Countering
    {
        get
        {
            if (!FishRunning) return false;
            if (CounterOverride || (ui != null && ui.MobileCounterHeld)) return true;
            Vector3 steer = SteerInput();
            return steer.sqrMagnitude > 0.1f && Vector3.Dot(steer.normalized, CounterDirection) > 0.45f;
        }
    }
    /// <summary>Sideways lean of the rod (degrees): pulled against the fish, or dragged along by it.</summary>
    public float RodLean => !FishRunning ? 0f : Countering ? -runDirection * 32f : runDirection * 18f;

    Vector3 SteerInput()
    {
        float x = 0f, y = 0f;
        if (GameplayInput.GetKey(KeyCode.A) || GameplayInput.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (GameplayInput.GetKey(KeyCode.D) || GameplayInput.GetKey(KeyCode.RightArrow)) x += 1f;
        if (GameplayInput.GetKey(KeyCode.W) || GameplayInput.GetKey(KeyCode.UpArrow)) y += 1f;
        if (GameplayInput.GetKey(KeyCode.S) || GameplayInput.GetKey(KeyCode.DownArrow)) y -= 1f;
        if (x == 0f && y == 0f) return Vector3.zero;
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        Vector3 right = worldCamera != null ? worldCamera.transform.right : Vector3.right;
        Vector3 forward = worldCamera != null ? worldCamera.transform.forward : Vector3.forward;
        right.y = forward.y = 0f;
        return right.normalized * x + forward.normalized * y;
    }

    public float HookTimeRemaining => State == FishingState.Bite && activeFish != null ? Mathf.Clamp(stateTimer / activeFish.hookWindow, 0f, 1f) : 0f;
    internal Vector3 BiteWorldPoint => State == FishingState.Minigame && hookedFish != null ? fishPoint : bobberBasePosition;
    /// <summary>0 = slack line, 1 = rod fully loaded by a fighting fish.</summary>
    public float RodLoad => State switch
    {
        FishingState.Minigame => FishJumping ? 0.15f :
            FishRunning ? (Countering ? 0.85f : 1f) :
            IsReeling ? (FishTired ? 0.5f : 0.65f) : 0.25f,
        FishingState.Bite => 0.45f,
        FishingState.WaitingForBite => 0.05f + bobberDip * 2f,
        _ => 0f
    };
    public bool IsReeling => State == FishingState.Minigame &&
        (GameplayInput.GetKey(reelKey) || (!Application.isMobilePlatform && allowLeftMouse && GameplayInput.GetMouseButton(0)) ||
         (ui != null && ui.MobileReelHeld));
    public ItemSO EquippedBait => ResolveEquippedBait();
    bool HasAnyBait
    {
        get
        {
            if (inventory == null) return false;
            for (int i = 0; i < inventory.Capacity; i++)
            {
                ItemStack stack = inventory.GetSlot(i);
                if (stack != null && stack.item != null && stack.count > 0 && stack.item.IsFishingBait) return true;
            }
            return false;
        }
    }
    public ItemSO ActiveCastBait => activeCastBait;
    public int EquippedBaitCount => EquippedBait != null && inventory != null ? inventory.GetCount(EquippedBait) : 0;
    public int ActiveCastBaitRemaining => activeCastBaitRemaining;
    public int FishingLevel => fishingLevel;
    public int FishingExperience => fishingExperience;
    public int ExperienceToNextLevel => Mathf.Max(1, fishingLevel * 100);
    public string EquippedBaitLabel => EquippedBait != null ? $"{EquippedBait.itemName} x{EquippedBaitCount}" : "No Bait";

    void Awake()
    {
        movement = GetComponent<PlayerController>();
        hotbar = GetComponent<PlayerToolHotbar>();
        status = GetComponent<PlayerStatusSystem>();
        inventory = GetComponent<Inventory>();
        gathering = GetComponent<PlayerGatheringTool>();
        animalCarry = GetComponent<PlayerAnimalCarry>();
        hotbarUI = GetComponent<InventoryHotbarUI>();
        if (animator == null && movement != null) animator = movement.CharacterAnimator;
        // Source khusus fishing agar loop reel tidak menghentikan footstep/tool audio player.
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (castSound == null) castSound = HuntSounds.Recorded("Fishing/Lempar");
        if (reelSound == null) reelSound = HuntSounds.Recorded("Fishing/Gulung Senar");
        ui = GetComponent<FishingMinigameUI>();
        if (ui == null) ui = gameObject.AddComponent<FishingMinigameUI>();
        ui.Bind(this);
        presentation = gameObject.AddComponent<FishingPresentation>();
        presentation.Bind(this, animator);
        usesGeneratedRod = fishingRodVisual == null;
        if (usesGeneratedRod) UpdateGeneratedRod();
    }

    void OnEnable() => TimeManager.OnBeforeDayChange += CancelForDayChange;
    void OnDisable()
    {
        TimeManager.OnBeforeDayChange -= CancelForDayChange;
        foreach (var spot in FishingSpot.All) spot.HideCue();
        CleanupSession(false);
    }

    void Update()
    {
        aimedSpot = null;
        if (hotbar == null) return;
        UpdateRodVisual();
        if (State != FishingState.Idle && hotbar.SelectedTool != PlayerToolType.FishingRod)
        {
            if (pendingItem != null) CleanupSession(true);
            else Fail("Memancing dibatalkan karena pancing dilepas.");
            return;
        }

        ItemSO selectedItem = hotbarUI != null ? hotbarUI.SelectedItem : null;
        if (State == FishingState.Idle && selectedItem != null && selectedItem.IsFishingBait &&
            !WorldInteractionPrompt.IsSuppressed)
        {
            string action = EquippedBait == selectedItem ? "F: lepas umpan" : $"F: pasang {selectedItem.itemName}";
            WorldInteractionPrompt.Request(this, transform, action, 0f, 1.9f);
            if (hotbar.IsUsePressed(PlayerToolType.None, this)) ToggleBait(selectedItem);
            return;
        }
        if (State == FishingState.Idle && selectedItem != null && !selectedItem.IsFishingBait &&
            selectedItem.equippedTool == PlayerToolType.None && !WorldInteractionPrompt.IsSuppressed && TryOffer(selectedItem))
            return;
        if (State == FishingState.Catching || State == FishingState.Result)
        {
            stateTimer -= Time.deltaTime;
            bool catchContact=stateTimer<=catchAnimationDuration*.6f;
            if(animator!=null&&animator.isActiveAndEnabled&&animator.runtimeAnimatorController!=null)
            {
                var pose=animator.GetCurrentAnimatorStateInfo(0);
                catchContact=pose.IsName("Fishing Catch")&&pose.normalizedTime>=.3f || stateTimer<=.1f;
            }
            if(State==FishingState.Catching&&!catchSplashShown&&catchContact)
            {
                catchSplashShown=true;
                FarmActionEffects.Burst(FarmEffect.FishCatch,catchSplashPoint,sound:false);WaterRipples.Emit(catchSplashPoint,1f);
                GameAudio.PlayOneShot(audioSource,catchSound!=null?catchSound:HuntSounds.Recorded("Fishing/Ikan Terangkat"),GameAudioBus.Main,.8f);
            }
            if (State == FishingState.Catching && stateTimer <= 0f)
            {
                State = FishingState.Result;
                stateTimer = Mathf.Max(resultDisplayDuration, 20f);
            }
            else if (State == FishingState.Result && (stateTimer <= 0f || stateTimer < 19.4f && GameplayInput.GetKeyDown(reelKey))) CleanupSession(true);
            return;
        }
        if (WorldInteractionPrompt.IsSuppressed) return;
        if (hotbar.SelectedTool != PlayerToolType.FishingRod)
        {
            var nearby = FishingSpot.FindNearby(transform.position);
            if (nearby != null)
                GameplayInfoPanel.RequestHint(this, $"Spot mancing · {nearby.LocationName} · Pilih joran di hotbar", 18);
            return;
        }

        switch (State)
        {
            case FishingState.Idle:
                if (movement != null && FishingSpot.TryFindCastPoint(transform, movement.FacingDirection, out aimedSpot, out _))
                    WorldInteractionPrompt.Request(this, transform, CastPrompt(aimedSpot), 0f, 1.9f, holdToAct: true);
                else
                {
                    var nearby = FishingSpot.FindNearby(transform.position);
                    string guide = nearby != null
                        ? $"Spot mancing · {nearby.LocationName} · Hadap ke riak di air"
                        : "Hadap ke laut, sungai, atau danau untuk memancing";
                    GameplayInfoPanel.RequestHint(this, guide, 18);
                }
                if (hotbar.IsUsePressed(PlayerToolType.FishingRod, this) || WorldInteractionPrompt.IsHeldFor(this))
                    BeginCharge();
                break;
            case FishingState.Charging:
                chargeElapsed += Time.deltaTime;
                CastPower = Mathf.Clamp01(chargeElapsed / chargeDuration);
                UpdateCastPreview();
                SetFloatIfPresent("CastPower", CastPower);
                string release = chargeWithTouch || chargeWithMouse ? "Lepas untuk melempar" : $"Lepas {reelKey}: melempar";
                WorldInteractionPrompt.Request(this, transform,
                    $"{release}\nKekuatan {Mathf.RoundToInt(CastPower * 100f)}%",
                    0f, 1.9f, holdToAct: true);
                bool held = chargeWithTouch ? WorldInteractionPrompt.IsHeldFor(this) :
                    chargeWithMouse ? GameplayInput.GetMouseButton(0) : GameplayInput.GetKey(reelKey);
                if (!held) TryCast();
                break;
            case FishingState.Casting:
                UpdateCastFlight();
                break;
            case FishingState.WaitingForBite:
                stateTimer -= Time.deltaTime;
                UpdateApproach();
                UpdateLine();
                if (stateTimer <= 0f)
                {
                    if (activeFish != null) BeginBite();
                    else
                    {
                        if (hookedFish != null) { FishSwimAway.Begin(hookedFish, bobberBasePosition - fishPullDirection); hookedFish = null; }
                        Fail(teaseOnly ? "Ikannya cuma mencicipi umpan lalu pergi." : "Tidak ada yang menyambar kail.");
                    }
                }
                else if (hotbar.IsUsePressed(PlayerToolType.FishingRod, this)) Fail("Kail ditarik terlalu cepat.");
                break;
            case FishingState.Bite:
                if ((GameplayInput.GetKeyDown(reelKey) || hotbar.IsUsePressed(PlayerToolType.FishingRod, this)) && TryHook())
                    break;
                stateTimer -= Time.deltaTime;
                AnimateBobber();
                if (stateTimer <= 0f) Fail("Ikan lepas. Kait saat pelampung menyentak.");
                break;
            case FishingState.Minigame:
                UpdateMinigame(Time.deltaTime);
                UpdateLine();
                break;
        }
    }

    string CastPrompt(FishingSpot spot)
    {
        string input = Application.isMobilePlatform ? "Tahan untuk melempar" : $"Tahan {reelKey}: melempar kail";
        string bait = EquippedBait != null ? $"Umpan: {EquippedBaitLabel}" :
            HasAnyBait ? "Tanpa umpan, pilih umpan di tas" : "Tanpa umpan, hanya ikan kecil";
        string action = $"{input}\n{bait}";
        string hint = spot.GetLegendaryHint(TimeManager.Instance != null ? TimeManager.Instance.day : 1);
        return string.IsNullOrEmpty(hint)
            ? $"{spot.LocationName}\n{action}"
            : $"{spot.LocationName}\n{action}\n<color=#F5C261>Ikan legendaris</color>: {hint}";
    }

    // Sesajen legendary: with the wanted item selected and facing its water, F drops it in. Valid until the day ends.
    bool TryOffer(ItemSO item)
    {
        if (movement == null || inventory == null ||
            !FishingSpot.TryFindCastPoint(transform, movement.FacingDirection, 0.5f, out FishingSpot spot, out Vector3 point, out _))
            return false;
        int day = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        FishDefinitionSO wanted = spot.LegendaryWanting(item, day);
        if (wanted == null) return false;
        WorldInteractionPrompt.Request(this, transform, $"F: persembahkan {item.itemName}", 0f, 1.9f);
        if (!hotbar.IsUsePressed(PlayerToolType.None, this)) return true;
        if (!inventory.Remove(item, 1)) return true;
        FishingOffering.Give(wanted.fishId, day);
        FarmActionEffects.Burst(FarmEffect.FishCatch, point, sound: true);
        WaterRipples.Emit(point, 1f);
        SaveLoadFeedback.Instance?.ShowMessage($"Sesajen diterima di {spot.LocationName}. Air terasa bergetar... (berlaku hari ini)");
        return true;
    }

    void BeginCharge()
    {
        if (movement == null || movement.IsMovementLocked ||
            (gathering != null && gathering.IsCarrying) || (animalCarry != null && animalCarry.HasAnimal)) return;
        if (!FishingSpot.TryFindCastPoint(transform, movement.FacingDirection, out _, out _))
        { SaveLoadFeedback.Instance?.ShowMessage("Dekati tepi air dan arahkan pancing ke air."); return; }
        chargeElapsed = 0f;
        CastPower = 0f;
        UpdateCastPreview();
        bool keyboardHeld = GameplayInput.GetKey(reelKey);
        chargeWithTouch = !keyboardHeld && WorldInteractionPrompt.IsHeldFor(this);
        chargeWithMouse = !keyboardHeld && !chargeWithTouch && allowLeftMouse && GameplayInput.GetMouseButton(0);
        movement.AcquireMovementLock(this);
        SetBoolIfPresent(fishingActiveParameter, true);
        SetFloatIfPresent("CastPower", 0f);
        TriggerIfPresent("FishingCharge");
        State = FishingState.Charging;
    }

    void TryCast()
    {
        if (movement == null || status == null || inventory == null) return;
        if ((gathering != null && gathering.IsCarrying) || (animalCarry != null && animalCarry.HasAnimal))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Turunkan barang atau hewan sebelum memancing.");
            return;
        }
        Vector3 facing = movement.FacingDirection;
        if (!FishingSpot.TryFindCastPoint(transform, facing, CastPower, out activeSpot, out Vector3 castPoint, out castReach))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Arahkan pancing ke air yang terjangkau.");
            CleanupSession(true);
            return;
        }
        int rodLevel = Mathf.Max(1, status.GetToolLevel(PlayerToolType.FishingRod));
        int day = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        int hour = TimeManager.Instance != null ? TimeManager.Instance.hour : 12;
        WeatherType weather = WeatherSystem.Instance != null ? WeatherSystem.Instance.CurrentWeather : WeatherType.Sunny;
        ItemSO castBait = ResolveEquippedBait();
        bool guaranteeRare = TestingDebugMenu.Available && GuaranteeRareFishForTesting;
        if (guaranteeRare)
        {
            activeJunk = null;
            activeFish = FishingCatchTable.PickFish(activeSpot.GetRareFishForTesting(), castBait, fishingLevel, Random.value);
            if (activeFish == null)
            {
                SaveLoadFeedback.Instance?.ShowMessage($"Debug Fishing: tidak ada ikan Rare atau Legendary di {activeSpot.LocationName}.");
                CleanupSession(true);
                return;
            }
        }
        else
        {
            (activeFish, activeJunk) = activeSpot.RollCatch(day, hour, weather, rodLevel, castBait, castReach, fishingLevel);
            if (activeJunk != null)
            {
                junkMinigameProfile ??= Resources.Load<FishDefinitionSO>("Fishing/Tilapia");
                activeFish = junkMinigameProfile;
            }
        }
        if (!status.BeginFishing(this, FishingStaminaCost("cast_fishing_line")))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Stamina tidak cukup untuk memancing.");
            activeFish = null;
            activeJunk = null;
            activeSpot = null;
            CleanupSession(true);
            return;
        }

        activeCastBait = castBait;
        activeSizeCapKg = FishingRules.WeightCapKg(castBait, rodLevel);
        activeSizeBias = FishingRules.SizeBiasFor(castBait);
        if (activeCastBait != null)
        {
            if (!inventory.Remove(activeCastBait, 1)) activeCastBait = null;
            activeCastBaitRemaining = activeCastBait != null ? inventory.GetCount(activeCastBait) : 0;
            if (activeCastBaitRemaining <= 0) equippedBait = null;
        }
        else activeCastBaitRemaining = 0;

        movement.AcquireMovementLock(this);
        SetBoolIfPresent(fishingActiveParameter, true);
        // A quick tap can set Charge and Cast in the same Animator update.
        if(animator!=null) animator.ResetTrigger("FishingCharge");
        TriggerIfPresent(CastPower < 0.34f ? "CastLow" : CastPower < 0.67f ? castTrigger : "CastHigh");
        GameAudio.PlayOneShot(audioSource, castSound, GameAudioBus.Main);
        castTarget = castPoint;
        CastDistance = Vector3.Distance(new Vector3(transform.position.x, castPoint.y, transform.position.z), castPoint);
        staminaResultPending=true;
        CatchLocation = activeSpot.LocationName;
        HasCastPreview = false;
        swingDuration = 1.6f / (CastPower >= 0.67f ? 1.25f : 1f);
        castElapsed = 0f;
        bobberReleased = landed = false;
        State = FishingState.Casting;
    }

    void UpdateCastFlight()
    {
        castElapsed += Time.deltaTime;
        float release = swingDuration * castReleaseNormalizedTime;
        if (!bobberReleased && castElapsed >= release)
        {
            flightOrigin = lineOrigin != null ? lineOrigin.position : presentation != null ? presentation.RodTip : transform.position + Vector3.up * 2f;
            CreateBobber(flightOrigin);
            bobberBasePosition = castTarget;
            bobberReleased = true;
        }
        if (bobberReleased && !landed)
        {
            float t = Mathf.Clamp01((castElapsed - release) / bobberFlightDuration);
            bobber.transform.position = Vector3.Lerp(flightOrigin, castTarget, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(1f, 2.5f, CastPower));
            if (t >= 1f)
            {
                landed = true;
                presentation?.Splash(castTarget);
            }
        }
        UpdateLine();
        if (!landed || castElapsed < swingDuration) return;
        float weatherSpeed = Mathf.Max(0.25f, WeatherSystem.CurrentFishingMultiplier);
        float baitSpeed = 1f + (activeCastBait != null ? Mathf.Clamp01(activeCastBait.baitBiteSpeedBonus) : 0f);
        float wait = activeFish != null
            ? Random.Range(activeFish.minimumBiteWait, activeFish.maximumBiteWait)
            : Random.Range(3f, 6f);
        // Casting right onto a circling school gets a bite sooner.
        float schoolDistance = FishSchools.DistanceToSchool(castTarget);
        float schoolSpeed = schoolDistance <= 0f ? 1.6f : schoolDistance < 4f ? 1.25f : 1f;
        stateTimer = Mathf.Max(ApproachDuration + 0.4f, wait / (weatherSpeed * baitSpeed * schoolSpeed));
        approachStarted = false;
        approachItem = null;
        hookedIsShadow = false;
        teaseOnly = false;
        bobberDip = 0f;
        Vector3 toBobber = castTarget - transform.position;
        toBobber.y = 0f;
        fishPullDirection = toBobber.sqrMagnitude > 0.01f ? toBobber.normalized : transform.forward;
        if (activeJunk == null)
        {
            if (activeFish != null) approachItem = activeFish.item;
            else if (Random.value < 0.6f)
            {
                // Nothing will bite, but a fish may still come to look: the player cannot tell early.
                FishDefinitionSO looker = FishSchools.SpeciesNear(castTarget, 30f);
                if (looker != null) { approachItem = looker.item; teaseOnly = true; }
            }
        }
        State = FishingState.WaitingForBite;
    }

    // The fish swims from its school (or from deeper water) to the bobber and nibbles 1-3 times before the bite.
    void UpdateApproach()
    {
        bobberDip = Mathf.MoveTowards(bobberDip, 0f, Time.deltaTime * 0.5f);
        if (bobber != null)
        {
            Vector3 floating = bobberBasePosition + Vector3.up * (Mathf.Sin(Time.time * 2.3f) * 0.018f) + Vector3.down * bobberDip;
            bobber.transform.position = floating;
        }
        if (approachItem == null || stateTimer > ApproachDuration) return;
        FishDefinitionSO definition = FishMeasurement.FindDefinition(approachItem);
        float length = FishVisual.DisplayLength(FishVisual.AverageSizeCm(definition) * 2.2f, 0.9f, 1.9f);
        if (!approachStarted)
        {
            approachStarted = true;
            if (!FishSchools.TakeFish(approachItem, castTarget, 22f, out approachFrom, out approachRotation))
            {
                // From deeper water, away from the shore.
                Vector3 side = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * fishPullDirection;
                approachFrom = castTarget + side * (3f + length);
                approachFrom.y = castTarget.y + 0.03f;
                if (!FishingWaterSurface.TrySample(approachFrom, out _, out _)) approachFrom = castTarget + fishPullDirection * 2f + Vector3.up * 0.03f;
                approachRotation = Quaternion.LookRotation(castTarget - approachFrom, Vector3.up);
            }
            if (hookedFish != null) Destroy(hookedFish);
            // Coming in as a shadow under the water; the real fish shows once it is hooked.
            hookedFish = FishShadow.Create(null, length);
            hookedIsShadow = true;
            hookedFish.transform.SetPositionAndRotation(approachFrom, approachRotation);
        }
        if (hookedFish == null) return;
        float t = 1f - Mathf.Clamp01(stateTimer / ApproachDuration);
        float travel = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.7f));
        Vector3 toBobber = castTarget - approachFrom;
        toBobber.y = 0f;
        Vector3 mouthStop = castTarget - (toBobber.sqrMagnitude > 0.01f ? toBobber.normalized : fishPullDirection) * (length * 0.5f + 0.05f);
        mouthStop.y = castTarget.y + 0.03f;
        Vector3 position = Vector3.Lerp(approachFrom, mouthStop, travel);
        // Nibbles: short darts at the bait in the last part of the approach.
        if (t > 0.7f)
        {
            float nibble = Mathf.Max(0f, Mathf.Sin((t - 0.7f) / 0.3f * Mathf.PI * 3f));
            position += (castTarget - mouthStop).normalized * (nibble * 0.22f);
            if (nibble > 0.85f && bobberDip < 0.05f)
            {
                bobberDip = 0.11f;
                WaterRipples.Emit(castTarget, 0.45f);
            }
        }
        Vector3 heading = castTarget - position;
        heading.y = 0f;
        Quaternion look = heading.sqrMagnitude > 0.001f ? Quaternion.LookRotation(heading, Vector3.up) : hookedFish.transform.rotation;
        hookedFish.transform.SetPositionAndRotation(position, Quaternion.Slerp(hookedFish.transform.rotation, look, Time.deltaTime * 5f));
    }


    void BeginBite()
    {
        State = FishingState.Bite;
        stateTimer = activeFish.hookWindow;
        AnimateBobber();
        if (biteSound == null) biteSound = Resources.Load<AudioClip>("Audio/Fishing/Fishing Bite");
        FarmActionEffects.Burst(FarmEffect.FishBite, BiteWorldPoint, sound: false);
        if (biteSound != null) GameAudio.PlayOneShot(audioSource, biteSound, GameAudioBus.Main, .85f);
        else FarmActionEffects.PlaySound(FarmEffect.FishCatch, BiteWorldPoint);
    }

    internal bool TryHook()
    {
        if (State != FishingState.Bite || stateTimer <= 0f || hotbar == null ||
            hotbar.SelectedTool != PlayerToolType.FishingRod || GameplayInput.BlocksMovement ||
            WorldInteractionPrompt.IsSuppressed || (movement != null && movement.HasMovementLockOtherThan(this)))
            return false;
        BeginMinigame();
        GameplayInput.ConsumeCurrentFrame();
        return true;
    }

    void BeginMinigame()
    {
        State = FishingState.Minigame;
        TriggerIfPresent(hookTrigger);
        catchProgress = 0.15f;
        lineStress = 0f;
        minigameElapsed = 0f;
        successfulContactTime = 0f;
        reelStarted = false;
        waitingForHookRelease = true;
        reelPracticeRemaining = ReelPracticeDuration;
        struggling = false;
        phaseTimer = 1.6f;
        fishLateral = 0f;
        fightPhase = FightPhase.Calm;
        runDirection = 1;
        fishStamina = 1f;
        // Big fish pull harder, run longer and leap.
        fishStrength = activeFish != null ? Mathf.Clamp(FishVisual.AverageSizeCm(activeFish) / 55f, 0.6f, 2.2f) : 0.6f;
        Vector3 shadowAt = bobberBasePosition;
        Quaternion shadowRotation = Quaternion.LookRotation(-fishPullDirection, Vector3.up);
        if (hookedFish != null && hookedIsShadow)
        {
            shadowAt = hookedFish.transform.position;
            shadowRotation = Quaternion.Euler(0f, hookedFish.transform.eulerAngles.y, 0f);
        }
        ItemSO shown = activeJunk != null ? activeJunk : activeFish != null ? activeFish.item : null;
        float length = activeJunk != null ? 0.5f : FishVisual.DisplayLength(FishVisual.AverageSizeCm(activeFish) * 2.2f, 0.9f, 1.9f);
        if (activeJunk != null)
        {
            // Junk is dragged in as itself.
            if (hookedFish != null) Destroy(hookedFish);
            hookedFish = null;
            hookedIsShadow = false;
            if (shown != null) hookedFish = FishVisual.Create(shown, null, length, false);
        }
        else
        {
            // A fish keeps fighting as the dark shadow under the water that took the bait.
            if (hookedFish == null || !hookedIsShadow) { if (hookedFish != null) Destroy(hookedFish); hookedFish = FishShadow.Create(null, length); }
            hookedIsShadow = true;
            if (hookedModel != null) Destroy(hookedModel);
            hookedModel = shown != null ? FishVisual.Create(shown, null, length, true) : null;
            if (hookedModel != null) hookedModel.SetActive(false);
        }
        if (hookedFish != null) hookedFish.transform.SetPositionAndRotation(shadowAt, shadowRotation);
        Vector3 start = hookedFish != null ? hookedFish.transform.position : bobberBasePosition;
        fishPoint = start;
        Vector3 flat = start - transform.position;
        flat.y = 0f;
        fishStartDistance = Mathf.Max(1.6f, flat.magnitude);
        FarmActionEffects.Burst(FarmEffect.FishCatch, start, sound: false);
        WaterRipples.Emit(start, 1f);
    }

    // Tarik-ulur: hold to reel while the fish is calm, let go while it thrashes. Reeling a thrashing fish breaks the line;
    // letting a calm fish run loses ground.
    void UpdateMinigame(float deltaTime)
    {
        if (activeFish == null) { Fail("Data ikan tidak tersedia."); return; }
        bool reeling = IsReeling;
        if (!reelStarted)
        {
            // The press that hooked the fish must not spend the time for learning the reel.
            if (!reeling) waitingForHookRelease = false;
            UpdateHookedFish(deltaTime, false);
            if (waitingForHookRelease || !reeling) return;
            reelStarted = true;
        }
        UpdateReelSound(reeling);

        float rarity = (int)activeFish.rarity;
        float agility = Mathf.Clamp(activeFish.fishMoveSpeed / 0.35f, 0.7f, 1.8f);
        float weatherFactor = Mathf.Max(0.5f, WeatherSystem.CurrentFishingMultiplier);
        if (reelPracticeRemaining > 0f)
        {
            // Learning time: the fish stays calm.
            reelPracticeRemaining -= deltaTime;
            if (reeling) catchProgress = Mathf.Clamp01(catchProgress + activeFish.progressGainPerSecond * 0.5f * deltaTime);
            UpdateHookedFish(deltaTime, reeling);
            return;
        }

        minigameElapsed += deltaTime;
        // Keep the phase in step with `struggling` (tests set it directly).
        if (struggling && fightPhase == FightPhase.Calm) { fightPhase = FightPhase.Run; runDirection = Random.value < 0.5f ? -1 : 1; }
        else if (!struggling && fightPhase != FightPhase.Calm) fightPhase = FightPhase.Calm;
        phaseTimer -= deltaTime;
        if (phaseTimer <= 0f) NextFightPhase(rarity, agility);

        float pull = Mathf.Sqrt(fishStrength);
        float gain = activeFish.progressGainPerSecond * weatherFactor * (FishTired ? 1.7f : 1f);
        bool countering = Countering;
        switch (fightPhase)
        {
            case FightPhase.Calm:
                // Resting fish: reel it in.
                if (reeling)
                {
                    catchProgress += gain * deltaTime;
                    lineStress -= lineStressRecovery * 0.35f * deltaTime;
                    successfulContactTime += deltaTime;
                }
                else
                {
                    catchProgress -= activeFish.progressLossPerSecond * 0.4f * deltaTime;
                    lineStress -= lineStressRecovery * deltaTime;
                }
                fishStamina += 0.03f * deltaTime;
                break;
            case FightPhase.Run:
                if (countering)
                {
                    // Rod held against the run: the fish tires and stays where it is.
                    fishStamina -= 0.2f / pull * deltaTime;
                    lineStress -= lineStressRecovery * 0.25f * deltaTime;
                    successfulContactTime += deltaTime;
                    if (reeling)
                    {
                        catchProgress += gain * 0.35f * deltaTime;
                        lineStress += lineStressGain * 0.9f * pull * deltaTime;
                    }
                }
                else
                {
                    // The fish takes line: it backs off, and reeling against a free run snaps the line.
                    catchProgress -= activeFish.progressLossPerSecond * 1.2f * pull * deltaTime;
                    fishStamina -= 0.03f * deltaTime;
                    lineStress += lineStressGain * (reeling ? 2.2f * (1f + rarity * 0.15f) * pull : 0.2f) * deltaTime;
                }
                break;
            case FightPhase.Jump:
                // In the air the line goes slack, then snaps tight: never reel during a leap.
                if (reeling) lineStress += lineStressGain * 4.5f * pull * deltaTime;
                else { lineStress -= lineStressRecovery * 0.5f * deltaTime; successfulContactTime += deltaTime * 0.5f; }
                fishStamina -= 0.08f * deltaTime;
                break;
        }
        fishStamina = Mathf.Clamp01(fishStamina);
        catchProgress = Mathf.Clamp01(catchProgress);
        lineStress = Mathf.Clamp01(lineStress);
        UpdateHookedFish(deltaTime, reeling);

        if (lineStress >= 1f)
        {
            Fail(fightPhase == FightPhase.Jump ? "Senar putus! Jangan menggulung saat ikan melompat." :
                 fightPhase == FightPhase.Run ? "Senar putus! Tahan arah berlawanan saat ikan lari." :
                 "Senar putus!");
            return;
        }
        if (catchProgress >= 1f) { CompleteCatch(); return; }
        if (minigameElapsed >= activeFish.timeLimit || catchProgress <= 0f)
            Fail("Ikan berhasil melepaskan diri.");
    }

    void NextFightPhase(float rarity, float agility)
    {
        if (fightPhase == FightPhase.Calm)
        {
            bool tired = fishStamina < 0.25f;
            bool canLeap = fishStrength >= 1.1f || rarity >= 2f;
            if (canLeap && !tired && Random.value < 0.28f)
            {
                fightPhase = FightPhase.Jump;
                jumpDuration = phaseTimer = Mathf.Lerp(0.8f, 1.15f, Mathf.InverseLerp(1f, 2.2f, fishStrength));
                if (hookedFish != null) FarmActionEffects.Burst(FarmEffect.FishCast, fishPoint, sound: true);
                WaterRipples.Emit(fishPoint, 1.2f);
            }
            else
            {
                fightPhase = FightPhase.Run;
                // Away from the side it already went to, so it zig-zags across the water.
                runDirection = Mathf.Abs(fishLateral) > 0.8f ? -(int)Mathf.Sign(fishLateral) : Random.value < 0.5f ? -1 : 1;
                phaseTimer = Random.Range(1.1f, 2f) * (1f + rarity * 0.15f) * Mathf.Lerp(0.85f, 1.3f, fishStrength / 2.2f) * (tired ? 0.5f : 1f);
                FarmActionEffects.Burst(FarmEffect.FishCatch, fishPoint, sound: true);
                WaterRipples.Emit(fishPoint, 1f);
            }
            struggling = true;
        }
        else
        {
            if (fightPhase == FightPhase.Jump)
            {
                FarmActionEffects.Burst(FarmEffect.FishCatch, fishPoint, sound: true);
                WaterRipples.Emit(fishPoint, 1.3f);
            }
            fightPhase = FightPhase.Calm;
            struggling = false;
            phaseTimer = Random.Range(1.1f, 2.3f) / (agility * (1f + rarity * 0.2f)) * (fishStamina < 0.25f ? 1.8f : 1f);
        }
    }

    // The hooked fish fights in the water as a shadow: it backs away when it takes line, runs far to one side, leaps out
    // as its real body, and shows itself once it is pulled up close.
    void UpdateHookedFish(float deltaTime, bool reeling)
    {
        float distance = Mathf.Lerp(fishStartDistance, 1.4f, catchProgress);
        Vector3 side = Vector3.Cross(Vector3.up, fishPullDirection);
        float maxLateral = Mathf.Clamp(distance * 0.55f, 0.8f, 4f);
        bool fighting = reelPracticeRemaining <= 0f && reelStarted;
        bool running = fighting && fightPhase == FightPhase.Run;
        bool jumping = fighting && fightPhase == FightPhase.Jump;
        bool countering = running && Countering;
        float lateralTarget = running
            ? (countering ? Mathf.MoveTowards(fishLateral, 0f, 0.6f) : runDirection * maxLateral)
            : jumping ? fishLateral : Mathf.Sin(Time.time * 1.4f) * 0.35f;
        float lateralSpeed = running && !countering ? 1.6f + fishStrength * 0.6f : countering ? 0.7f : 1.2f;
        fishLateral = Mathf.MoveTowards(fishLateral, lateralTarget, deltaTime * lateralSpeed);
        Vector3 target = transform.position + fishPullDirection * distance + side * fishLateral;
        if (!FishingWaterSurface.TrySample(target, out float surface, out _))
        {
            // The run would reach the shore: it turns back into open water.
            fishLateral *= 0.9f;
            target = transform.position + fishPullDirection * distance + side * fishLateral;
            if (!FishingWaterSurface.TrySample(target, out surface, out _)) surface = bobberBasePosition.y;
        }
        target.y = surface + 0.03f;
        fishPoint = Vector3.Lerp(fishPoint, target, deltaTime * 5f);

        // Heading: along its run, otherwise away from the player (it always pulls against the line).
        Vector3 away = fishPoint - transform.position;
        away.y = 0f;
        Vector3 facing = away.sqrMagnitude > 0.01f ? away.normalized : fishPullDirection;
        if (running && !countering) facing = (facing * 0.4f + side * runDirection).normalized;
        float thrash = running ? Mathf.Sin(Time.time * (countering ? 26f : 14f)) * (countering ? 30f : 14f) : Mathf.Sin(Time.time * 6f) * 8f;
        Quaternion heading = Quaternion.LookRotation(facing, Vector3.up) * Quaternion.Euler(0f, thrash, 0f);

        // The real body shows during a leap and once the fish is pulled up close.
        bool showBody = hookedModel != null && (jumping || catchProgress >= 0.85f);
        if (hookedModel != null && hookedModel.activeSelf != showBody) hookedModel.SetActive(showBody);
        if (hookedFish != null)
        {
            // The shadow stays on the water under a leaping fish.
            if (!hookedFish.activeSelf) hookedFish.SetActive(true);
            hookedFish.transform.SetPositionAndRotation(fishPoint, heading);
        }
        if (showBody)
        {
            Vector3 body = fishPoint;
            Quaternion bodyRotation = heading;
            if (jumping)
            {
                float t = 1f - Mathf.Clamp01(phaseTimer / Mathf.Max(0.1f, jumpDuration));
                body.y += Mathf.Sin(t * Mathf.PI) * (0.7f + fishStrength * 0.45f);
                bodyRotation = heading * Quaternion.Euler(Mathf.Lerp(-55f, 55f, t), 0f, Mathf.Sin(t * Mathf.PI * 3f) * 25f);
            }
            else body.y -= 0.12f;   // just under the surface
            hookedModel.transform.SetPositionAndRotation(body, bodyRotation);
        }
        float pullDown = jumping ? -0.02f : running ? (countering ? 0.09f : 0.06f) : reeling ? 0.04f : 0.02f;
        if (bobber != null) bobber.transform.position = new Vector3(fishPoint.x, surface - pullDown, fishPoint.z);
        // In a leap the line goes up with the fish (the hook is in its mouth).
        if (bobber != null && showBody && jumping) bobber.transform.position = hookedModel.transform.position + hookedModel.transform.forward * 0.35f;
        // Wake behind a running fish; small boils while it is held.
        if (running && Random.value < deltaTime * (countering ? 6f : 9f)) WaterRipples.Emit(fishPoint, countering ? 0.5f : 0.7f);
        else if (!running && !jumping && Random.value < deltaTime * 1.5f) WaterRipples.Emit(fishPoint, 0.3f);
    }

    void UpdateReelSound(bool reeling)
    {
        if (reelSound == null || audioSource == null) return;
        if (reeling && (!audioSource.isPlaying || audioSource.clip != reelSound))
        {
            audioSource.clip = reelSound;
            audioSource.loop = true;
            audioSource.volume = GameAudio.Volume(GameAudioBus.Main);
            audioSource.Play();
        }
        else if (!reeling && audioSource.loop && audioSource.clip == reelSound && audioSource.isPlaying) audioSource.Pause();
    }

    bool staminaResultPending;
    /// <summary>Fishing is free in fair weather; only bad weather (storms, blizzard) costs stamina, at the table's
    /// cost times the weather multiplier the status system applies.</summary>
    static float FishingStaminaCost(string action)
    {
        var weather = WeatherSystem.Instance;
        bool badWeather = weather != null && WeatherSystem.IsPlayerOutdoors() && WeatherSystem.GetOutdoorStaminaMultiplier(weather.CurrentWeather) > 1f;
        return badWeather ? StaminaBalance.Current.Cost(action) : 0f;
    }

    void SettleStaminaResult(bool success)
    {
        if(!staminaResultPending) return;
        staminaResultPending=false;
        status?.SpendStaminaOutcome(FishingStaminaCost(success?"catch_fish":"fail_fishing"));
    }

    void CompleteCatch()
    {
        SettleStaminaResult(activeJunk==null);
        float contactRatio = successfulContactTime / Mathf.Max(0.01f, minigameElapsed);
        int qualityStars = Mathf.Clamp(Mathf.FloorToInt(contactRatio * 5f), 0, 4);
        float sizeCm = activeFish.RollSizeForCast(activeFish.rarity == FishRarity.Legendary ? float.MaxValue : activeSizeCapKg, activeSizeBias);
        bool caughtJunk = activeJunk != null;
        ItemSO item = caughtJunk ? activeJunk : activeFish.item;
        if (!caughtJunk) FishCollectionService.Record(activeFish, sizeCm);
        if (!caughtJunk) LegendaryFishQuota.ReportCaught(activeFish);
        if (caughtJunk) { qualityStars = 0; sizeCm = 0f; }
        int earnedExperience = caughtJunk ? 2 : ExperienceFor(activeFish.rarity);
        AddFishingExperience(earnedExperience);
        TriggerIfPresent(catchTrigger);
        StopReelLoop();
        catchSplashShown=false;
        catchSplashPoint=hookedFish!=null?fishPoint:bobber!=null?bobber.transform.position:castTarget;

        pendingItem = item;
        pendingQuality = qualityStars;
        pendingSize = sizeCm;
        // The fish leaps out of the water to over the player's head, the rod is twirled, then the catch is shown off.
        presentation?.ShowCatch(item, catchSplashPoint, sizeCm, caughtJunk ? FishRarity.Common : activeFish.rarity, caughtJunk);
        if (hookedModel != null) Destroy(hookedModel);
        hookedModel = null;
        if (hookedFish != null) Destroy(hookedFish);
        hookedFish = null;
        if (bobber != null) Destroy(bobber);
        bobber = null;
        if (fishingLine != null) Destroy(fishingLine.gameObject);
        fishingLine = null;
        if (fishingLineMaterial != null) Destroy(fishingLineMaterial);
        fishingLineMaterial = null;
        State = FishingState.Catching;
        stateTimer = catchAnimationDuration;
    }

    void DeliverCatch()
    {
        if (pendingItem == null) return;
        ItemSO item = pendingItem;
        pendingItem = null; // Commit once, including tool switch / day change / disable.
        if (inventory != null && inventory.Add(item, 1, pendingQuality, pendingSize))
        {
            PlayerPickupNotification.ShowItem(inventory, item, 1);
            QuestEventHub.Publish(QuestObjectiveType.Collect, item.name, 1, item);
        }
        else WorldGatherable.SpawnLoosePickup(item, 1, transform.position + transform.forward + Vector3.up * 0.3f, pendingQuality, pendingSize);
    }


    void Fail(string message)
    {
        SaveLoadFeedback.Instance?.ShowMessage(message);
        CleanupSession(true);
    }

    /// <summary>Puts the rod away and settles an existing session through its normal cleanup path.</summary>
    public void CancelToolUse()
    {
        if (State != FishingState.Idle) CleanupSession(false);
    }

    void CleanupSession(bool keepRodVisible)
    {
        SettleStaminaResult(false);
        HasCastPreview = false;
        DeliverCatch();
        presentation?.HideCatch();
        StopReelLoop();
        if (hookedFish != null)
        {
            // A fish that got away swims off instead of vanishing.
            if (State == FishingState.Minigame || State == FishingState.Bite || State == FishingState.WaitingForBite)
                FishSwimAway.Begin(hookedFish, transform.position);
            else Destroy(hookedFish);
        }
        if (hookedModel != null) Destroy(hookedModel);
        hookedModel = null;
        fightPhase = FightPhase.Calm;
        CounterOverride = false;
        hookedFish = null;
        approachItem = null;
        hookedIsShadow = false;
        struggling = false;
        if (bobber != null) Destroy(bobber);
        bobber = null;
        if (fishingLine != null) Destroy(fishingLine.gameObject);
        fishingLine = null;
        if (fishingLineMaterial != null) Destroy(fishingLineMaterial);
        fishingLineMaterial = null;
        movement?.ReleaseMovementLock(this);
        SetBoolIfPresent(fishingActiveParameter, false);
        if(animator!=null) foreach(var parameter in animator.parameters)
            if(parameter.type==AnimatorControllerParameterType.Trigger &&
               (parameter.name=="FishingCharge" || parameter.name=="CastLow" || parameter.name=="CastHigh" || parameter.name==castTrigger || parameter.name==hookTrigger || parameter.name==catchTrigger)) animator.ResetTrigger(parameter.name);
        status?.EndFishing(this);
        activeSpot = null;
        activeFish = null;
        activeJunk = null;
        activeCastBait = null;
        activeCastBaitRemaining = 0;
        State = FishingState.Idle;
        if (!keepRodVisible && fishingRodVisual != null) fishingRodVisual.SetActive(false);
    }

    void CreateBobber(Vector3 point)
    {
        bobber = presentation != null ? presentation.CreateBobber() : GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bobber.name = "FishingBobber_Runtime";
        bobber.transform.position = point;
        bobberBasePosition = point;
        if (presentation == null) bobber.transform.localScale = Vector3.one * 0.18f;
        foreach (Collider collider in bobber.GetComponentsInChildren<Collider>()) collider.enabled = false;
        GameObject lineObject = new("FishingLine_Runtime");
        fishingLine = lineObject.AddComponent<LineRenderer>();
        fishingLine.positionCount = LineSegments;
        fishingLine.startWidth = 0.022f;
        fishingLine.endWidth = 0.014f;
        fishingLine.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) { fishingLineMaterial = new Material(shader); fishingLine.sharedMaterial = fishingLineMaterial; }
        fishingLine.startColor = fishingLine.endColor = Color.white;
        UpdateLine();
    }

    void LateUpdate()
    {
        UpdateLine();
        bool hidden = WorldInteractionPrompt.IsSuppressed ||
            (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior);
        if (worldCamera == null || !worldCamera.isActiveAndEnabled) worldCamera = Camera.main;
        foreach (var spot in FishingSpot.All)
        {
            if (hidden || spot == activeSpot) spot.HideCue();
            else spot.ShowCue(worldCamera, transform.position, spot == aimedSpot, State == FishingState.Idle);
        }
    }

    void UpdateCastPreview()
    {
        HasCastPreview = false;
        if (movement == null || !FishingSpot.TryFindCastPoint(transform, movement.FacingDirection,
            CastPower, out aimedSpot, out Vector3 point, out _)) return;
        HasCastPreview = true;
        CastPreviewPoint = point;
        PreviewCastDistance = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), new Vector2(point.x, point.z));
    }

    void StopReelLoop()
    {
        if (audioSource == null || !audioSource.loop) return;
        audioSource.Stop();
        audioSource.loop = false;
        audioSource.clip = null;
    }

    void AnimateBobber()
    {
        if (bobber == null) return;
        Vector3 position = bobberBasePosition;
        float elapsed = activeFish.hookWindow - stateTimer;
        float firstPull = Mathf.Clamp01(1f - elapsed / .24f);
        // Pulled under, then dragged away from the player by the fish that took it.
        float drag = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.6f)) * 0.45f;
        position += fishPullDirection * drag;
        position.y -= 0.14f + firstPull * .2f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(elapsed * 21f)), 2f) * .13f;
        bobber.transform.position = position;
        // The fish has the bait: it turns away and shakes its head, towing the bobber.
        if (hookedFish != null)
        {
            Vector3 heading = fishPullDirection;
            heading.y = 0f;
            Vector3 at = new(position.x, bobberBasePosition.y + 0.03f, position.z);
            hookedFish.transform.SetPositionAndRotation(Vector3.Lerp(hookedFish.transform.position, at + fishPullDirection * 0.25f, Time.deltaTime * 8f),
                Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(0f, Mathf.Sin(elapsed * 26f) * 22f, 0f));
            if (Random.value < Time.deltaTime * 6f) WaterRipples.Emit(position, 0.45f);
        }
        UpdateLine();
    }

    const int LineSegments = 14;

    // The line hangs slack while waiting and pulls straight when the fish fights.
    void UpdateLine()
    {
        if (fishingLine == null || bobber == null) return;
        Vector3 start = lineOrigin != null ? lineOrigin.position : presentation != null ? presentation.RodTip : transform.position + Vector3.up * 2f + transform.forward * 0.4f;
        Vector3 end = bobber.transform.position;
        float tension = State == FishingState.Casting ? 0.6f : Mathf.Clamp01(RodLoad);
        float sag = (1f - tension) * Mathf.Clamp(Vector3.Distance(start, end) * 0.12f, 0.08f, 1.1f);
        if (fishingLine.positionCount != LineSegments) fishingLine.positionCount = LineSegments;
        for (int i = 0; i < LineSegments; i++)
        {
            float t = i / (LineSegments - 1f);
            Vector3 point = Vector3.Lerp(start, end, t) + Vector3.down * (sag * 4f * t * (1f - t));
            if (struggling && State == FishingState.Minigame) point += Vector3.Cross(Vector3.up, fishPullDirection) * (Mathf.Sin(Time.time * 40f + t * 9f) * 0.015f * t);
            fishingLine.SetPosition(i, point);
        }
    }

    void UpdateGeneratedRod()
    {
        int level = status != null ? status.GetToolLevel(PlayerToolType.FishingRod) : 1;
        if (fishingRodVisual != null && presentedRodLevel == level) return;
        fishingRodVisual = presentation.CreateRod(level);
        presentedRodLevel = level;
    }

    void UpdateRodVisual()
    {
        // Merely equipping the rod keeps normal idle / walk / run animations.
        if (State == FishingState.Idle)
        {
            SetBoolIfPresent(fishingActiveParameter, false);
            if (usesGeneratedRod && hotbar.SelectedTool == PlayerToolType.FishingRod) UpdateGeneratedRod();
        }
        if (fishingRodVisual != null)
            fishingRodVisual.SetActive(hotbar != null && hotbar.SelectedTool == PlayerToolType.FishingRod &&
                                       (gathering == null || !gathering.IsCarrying) && (animalCarry == null || !animalCarry.HasAnimal) &&
                                       (movement == null || !movement.IsRiding) && AnimalController.CurrentCareAction == null);
    }

    void TriggerIfPresent(string parameter)
    {
        if (animator == null || string.IsNullOrWhiteSpace(parameter)) return;
        foreach (AnimatorControllerParameter candidate in animator.parameters)
            if (candidate.type == AnimatorControllerParameterType.Trigger && candidate.name == parameter)
            { animator.SetTrigger(parameter); return; }
    }

    void SetFloatIfPresent(string parameter, float value)
    {
        if (animator == null) return;
        foreach (var candidate in animator.parameters)
            if (candidate.type == AnimatorControllerParameterType.Float && candidate.name == parameter)
            { animator.SetFloat(parameter, value); return; }
    }

    void SetBoolIfPresent(string parameter, bool value)
    {
        if (animator == null || string.IsNullOrWhiteSpace(parameter)) return;
        foreach (AnimatorControllerParameter candidate in animator.parameters)
            if (candidate.type == AnimatorControllerParameterType.Bool && candidate.name == parameter)
            { animator.SetBool(parameter, value); return; }
    }

    void ToggleBait(ItemSO bait)
    {
        if (bait == null || !bait.IsFishingBait || inventory == null || inventory.GetCount(bait) <= 0) return;
        if (equippedBait == bait)
        {
            equippedBait = null;
            InventoryHotbarUI.TryShowTemporaryMessage("Fishing bait dilepas.", 1.5f);
            return;
        }
        int villageLevel = VillageProgressionService.Instance != null ? VillageProgressionService.Instance.VillageLevel : 1;
        if (!ProgressionRequirementSettings.MeetsFishingLevel(fishingLevel, bait.requiredFishingLevel) ||
            !ProgressionRequirementSettings.MeetsVillageLevel(villageLevel, bait.requiredVillageLevel))
        {
            InventoryHotbarUI.TryShowTemporaryMessage(
                $"Butuh Fishing Lv.{bait.requiredFishingLevel} dan Village Lv.{bait.requiredVillageLevel}.", 2f);
            return;
        }
        equippedBait = bait;
        InventoryHotbarUI.TryShowTemporaryMessage($"{bait.itemName} dipasang — tersisa {inventory.GetCount(bait)}.", 1.8f);
    }

    ItemSO ResolveEquippedBait()
    {
        if (equippedBait != null && equippedBait.IsFishingBait && inventory != null && inventory.GetCount(equippedBait) > 0)
            return equippedBait;
        equippedBait = null;
        return null;
    }

    static int ExperienceFor(FishRarity rarity) => rarity switch
    {
        FishRarity.Uncommon => 25,
        FishRarity.Rare => 45,
        FishRarity.Legendary => 90,
        _ => 15
    };

    void AddFishingExperience(int amount)
    {
        fishingExperience += Mathf.Max(0, amount);
        while (fishingExperience >= ExperienceToNextLevel)
        {
            fishingExperience -= ExperienceToNextLevel;
            fishingLevel++;
            SaveLoadFeedback.Instance?.ShowMessage($"Fishing Level naik menjadi Lv.{fishingLevel}!");
        }
    }

    public void CommitPendingCatchForSave()
    {
        if(pendingItem != null) CleanupSession(true);
    }

    public void RestoreProgress(string baitItemId, int level, int experience)
    {
        pendingItem = null; // Loading restores the saved inventory rather than the abandoned session.
        CleanupSession(false);
        fishingLevel = Mathf.Max(1, level);
        fishingExperience = Mathf.Clamp(experience, 0, ExperienceToNextLevel - 1);
        equippedBait = string.IsNullOrWhiteSpace(baitItemId)
            ? null
            : ItemCatalog.Resolve(baitItemId, null, null);
        ResolveEquippedBait();
    }

    void CancelForDayChange()
    {
        if (State != FishingState.Idle) CleanupSession(true);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInstalled()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null && player.GetComponent<FishingSystem>() == null)
            player.gameObject.AddComponent<FishingSystem>();
    }
}
