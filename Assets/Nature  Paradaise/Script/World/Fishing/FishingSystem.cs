using System.Collections.Generic;
using UnityEngine;

public enum FishingState : byte { Idle, WaitingForBite, Bite, Minigame, Charging, Casting, Catching, Result }

[DisallowMultipleComponent]
// Draw the line after the presentation has positioned/bent the hand-attached rod this frame.
[DefaultExecutionOrder(1300)]
/// <summary>Orkestrator cast, bite, hook, minigame, reward, stamina, visual, dan audio fishing.</summary>
public sealed class FishingSystem : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] KeyCode reelKey = KeyCode.F;
    [SerializeField] bool allowLeftMouse = true;

    [Header("Player")]
    [SerializeField, HideInInspector, Min(0f)] float castStaminaCost = 0.5f;
    [SerializeField, Min(0.05f)] float reelRiseSpeed = 0.62f;
    [SerializeField, Min(0.05f)] float reelFallSpeed = 0.48f;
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
    FishDefinitionSO activeFish;
    ItemSO activeJunk;
    ItemSO activeCastBait;
    int activeCastBaitRemaining;
    GameObject bobber;
    LineRenderer fishingLine;
    Material fishingLineMaterial;
    float stateTimer;
    float fishPosition = 0.5f;
    float fishDirection = 1f;
    float nextFishTurn;
    float reelPosition = 0.5f;
    float catchProgress;
    float lineStress;
    float minigameElapsed;
    float successfulContactTime;
    Vector3 bobberBasePosition;

    public FishingState State { get; private set; }
    internal bool GuaranteeRareFishForTesting { get; set; }
    public KeyCode ReelKey => reelKey;
    public FishDefinitionSO ActiveFish => activeFish;
    public string ActiveCatchLabel => activeJunk != null ? activeJunk.itemName : activeFish != null ? activeFish.item.itemName : "Fishing";
    public float FishPosition => fishPosition;
    public float ReelPosition => reelPosition;
    public float CatchProgress => catchProgress;
    public float LineStress => lineStress;
    public float HookTimeRemaining => State == FishingState.Bite && activeFish != null ? Mathf.Clamp(stateTimer / activeFish.hookWindow, 0f, 1f) : 0f;
    public bool IsReeling => State == FishingState.Minigame && (GameplayInput.GetKey(reelKey) || (allowLeftMouse && GameplayInput.GetMouseButton(0)) || (ui != null && ui.MobileReelHeld));
    public ItemSO EquippedBait => ResolveEquippedBait();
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
        CleanupSession(false);
    }

    void Update()
    {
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
            string action = EquippedBait == selectedItem ? "F: Lepas bait" : $"F: Pasang {selectedItem.itemName}";
            WorldInteractionPrompt.Request(this, transform, action, 0f, 1.9f);
            if (hotbar.IsUsePressed(PlayerToolType.None, this)) ToggleBait(selectedItem);
            return;
        }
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
                FarmActionEffects.Burst(FarmEffect.FishCatch,catchSplashPoint,sound:catchSound==null);WaterRipples.Emit(catchSplashPoint,1f);
                GameAudio.PlayOneShot(audioSource,catchSound,GameAudioBus.Main);
            }
            if (State == FishingState.Catching && stateTimer <= 0f)
            {
                State = FishingState.Result;
                stateTimer = resultDisplayDuration;
                presentation.ShowCatch(pendingItem);
            }
            else if (State == FishingState.Result && stateTimer <= 0f) CleanupSession(true);
            return;
        }
        if (hotbar.SelectedTool != PlayerToolType.FishingRod || WorldInteractionPrompt.IsSuppressed) return;

        switch (State)
        {
            case FishingState.Idle:
                WorldInteractionPrompt.Request(this, transform, $"F - Hold to Cast  |  Bait: {EquippedBaitLabel}", 0f, 1.9f);
                if (hotbar.IsUsePressed(PlayerToolType.FishingRod, this) || (ui != null && ui.MobileCastHeld && WorldInteractionPrompt.IsDisplayedFor(this))) BeginCharge();
                break;
            case FishingState.Charging:
                chargeElapsed += Time.deltaTime;
                CastPower = Mathf.Clamp01(chargeElapsed / chargeDuration);
                UpdateCastPreview();
                SetFloatIfPresent("CastPower", CastPower);
                bool held = chargeWithTouch ? ui != null && ui.MobileCastHeld : chargeWithMouse ? GameplayInput.GetMouseButton(0) : GameplayInput.GetKey(reelKey);
                if (!held) TryCast();
                break;
            case FishingState.Casting:
                UpdateCastFlight();
                break;
            case FishingState.WaitingForBite:
                stateTimer -= Time.deltaTime;
                UpdateLine();
                if (hotbar.IsUsePressed(PlayerToolType.FishingRod, this)) Fail("Kail ditarik terlalu cepat.");
                else if (stateTimer <= 0f) BeginBite();
                break;
            case FishingState.Bite:
                stateTimer -= Time.deltaTime;
                AnimateBobber();
                WorldInteractionPrompt.Request(this, transform, "BITE! F: HOOK", 0f, 2.15f);
                if (hotbar.IsUsePressed(PlayerToolType.FishingRod, this)) BeginMinigame();
                else if (stateTimer <= 0f) Fail("Ikan lepas — hook terlambat.");
                break;
            case FishingState.Minigame:
                UpdateMinigame(Time.deltaTime);
                UpdateLine();
                break;
        }
    }

    void BeginCharge()
    {
        if (movement == null || movement.IsMovementLocked ||
            (gathering != null && gathering.IsCarrying) || (animalCarry != null && animalCarry.HasAnimal)) return;
        if (!FishingSpot.TryFindCastPoint(transform, movement.FacingDirection, out _, out _))
        { SaveLoadFeedback.Instance?.ShowMessage("Dekati zona mancing dan arahkan pancing ke lingkarannya."); return; }
        chargeElapsed = 0f;
        CastPower = 0f;
        UpdateCastPreview();
        chargeWithMouse = allowLeftMouse && GameplayInput.GetMouseButton(0) && !GameplayInput.GetKey(reelKey);
        chargeWithTouch = ui != null && ui.MobileCastHeld && !GameplayInput.GetKey(reelKey) && !chargeWithMouse;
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
            SaveLoadFeedback.Instance?.ShowMessage("Arahkan pancing ke lingkaran spot yang terjangkau.");
            CleanupSession(true);
            return;
        }
        int rodLevel = Mathf.Max(1, status.GetToolLevel(PlayerToolType.FishingRod));
        int day = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        int hour = TimeManager.Instance != null ? TimeManager.Instance.hour : 12;
        WeatherType weather = WeatherSystem.Instance != null ? WeatherSystem.Instance.CurrentWeather : WeatherType.Sunny;
        ItemSO castBait = ResolveEquippedBait();
        bool guaranteeRare = TestingDebugMenu.Available && GuaranteeRareFishForTesting;
        List<FishDefinitionSO> candidates;
        if (guaranteeRare)
        {
            candidates = activeSpot.GetRareFishForTesting();
            activeJunk = null;
        }
        else
        {
            candidates = activeSpot.GetEligibleFish(day, hour, weather, rodLevel);
            candidates.RemoveAll(fish => castReach + 0.001f < fish.minimumCastPower);
            activeSpot.TryRollJunk(castBait, out activeJunk);
        }
        activeFish = PickWeighted(candidates, castBait, fishingLevel);
        // Junk uses an existing fish's minigame balance even when no species is eligible.
        if(activeFish==null && activeJunk!=null) activeFish=Resources.Load<FishDefinitionSO>("Fishing/Tilapia");
        if (activeFish == null)
        {
            SaveLoadFeedback.Instance?.ShowMessage(guaranteeRare
                ? $"Debug Fishing: tidak ada ikan Rare atau Legendary di {activeSpot.LocationName}."
                : "Tidak ada ikan aktif untuk lokasi, waktu, dan jarak ini.");
            CleanupSession(true);
            return;
        }
        if (!status.BeginFishing(this, StaminaBalance.Current.Cost("cast_fishing_line")))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Stamina tidak cukup untuk memancing.");
            activeFish = null;
            activeJunk = null;
            activeSpot = null;
            CleanupSession(true);
            return;
        }

        activeCastBait = castBait;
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
        stateTimer = Random.Range(activeFish.minimumBiteWait, activeFish.maximumBiteWait) / (weatherSpeed * baitSpeed);
        State = FishingState.WaitingForBite;
    }


    void BeginBite()
    {
        State = FishingState.Bite;
        stateTimer = activeFish.hookWindow;
        GameAudio.PlayOneShot(audioSource, biteSound, GameAudioBus.Main);
    }

    void BeginMinigame()
    {
        State = FishingState.Minigame;
        TriggerIfPresent(hookTrigger);
        fishPosition = Random.Range(0.25f, 0.75f);
        reelPosition = 0.5f;
        catchProgress = 0.12f;
        lineStress = 0f;
        minigameElapsed = 0f;
        successfulContactTime = 0f;
        nextFishTurn = 0f;
        if (reelSound != null)
        {
            audioSource.clip = reelSound;
            audioSource.loop = true;
            audioSource.volume = GameAudio.Volume(GameAudioBus.Main);
            audioSource.Play();
        }
    }

    void UpdateMinigame(float deltaTime)
    {
        if (activeFish == null) { Fail("Data ikan tidak tersedia."); return; }
        minigameElapsed += deltaTime;
        nextFishTurn -= deltaTime;
        if (nextFishTurn <= 0f)
        {
            float rarityTurnRate = 1f + (int)activeFish.rarity * 0.35f;
            nextFishTurn = Random.Range(0.35f, 1.15f) / rarityTurnRate;
            if (Random.value < 0.72f) fishDirection *= -1f;
        }
        fishPosition += fishDirection * activeFish.fishMoveSpeed * deltaTime;
        if (fishPosition <= 0f || fishPosition >= 1f)
        {
            fishPosition = Mathf.Clamp01(fishPosition);
            fishDirection *= -1f;
        }

        bool reeling = IsReeling;
        reelPosition = Mathf.Clamp01(reelPosition + (reeling ? reelRiseSpeed : -reelFallSpeed) * deltaTime);
        float halfZone = activeFish.catchZoneSize * 0.5f;
        bool touchingFish = Mathf.Abs(reelPosition - fishPosition) <= halfZone;
        float weatherFactor = Mathf.Max(0.5f, WeatherSystem.CurrentFishingMultiplier);
        if (touchingFish)
        {
            catchProgress += activeFish.progressGainPerSecond * weatherFactor * deltaTime;
            successfulContactTime += deltaTime;
        }
        else catchProgress -= activeFish.progressLossPerSecond * deltaTime;
        catchProgress = Mathf.Clamp01(catchProgress);

        bool stressing = reeling && reelPosition >= 0.985f;
        lineStress = Mathf.Clamp01(lineStress + (stressing ? lineStressGain : -lineStressRecovery) * deltaTime);
        if (lineStress >= 1f) { Fail("Tali pancing putus."); return; }
        if (catchProgress >= 1f) { CompleteCatch(); return; }
        if (minigameElapsed >= activeFish.timeLimit || catchProgress <= 0f)
            Fail("Ikan berhasil melepaskan diri.");
    }

    bool staminaResultPending;
    void SettleStaminaResult(bool success)
    {
        if(!staminaResultPending) return;
        staminaResultPending=false;
        status?.SpendStaminaOutcome(StaminaBalance.Current.Cost(success?"catch_fish":"fail_fishing"));
    }

    void CompleteCatch()
    {
        SettleStaminaResult(activeJunk==null);
        float contactRatio = successfulContactTime / Mathf.Max(0.01f, minigameElapsed);
        int qualityStars = Mathf.Clamp(Mathf.FloorToInt(contactRatio * 5f), 0, 4);
        float sizeCm = activeFish.RollSize(castReach);
        bool caughtJunk = activeJunk != null;
        ItemSO item = caughtJunk ? activeJunk : activeFish.item;
        if (!caughtJunk) FishCollectionService.Record(activeFish, sizeCm);
        if (caughtJunk) { qualityStars = 0; sizeCm = 0f; }
        int earnedExperience = caughtJunk ? 2 : ExperienceFor(activeFish.rarity);
        AddFishingExperience(earnedExperience);
        TriggerIfPresent(catchTrigger);
        StopReelLoop();
        catchSplashShown=false;
        catchSplashPoint=bobber!=null?bobber.transform.position:castTarget;

        pendingItem = item;
        pendingQuality = qualityStars;
        pendingSize = sizeCm;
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
        bobber = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bobber.name = "FishingBobber_Runtime";
        bobber.transform.position = point;
        bobberBasePosition = point;
        bobber.transform.localScale = Vector3.one * 0.18f;
        presentation?.StyleBobber(bobber);
        Collider collider = bobber.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        GameObject lineObject = new("FishingLine_Runtime");
        fishingLine = lineObject.AddComponent<LineRenderer>();
        fishingLine.positionCount = 2;
        fishingLine.startWidth = fishingLine.endWidth = 0.025f;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) { fishingLineMaterial = new Material(shader); fishingLine.sharedMaterial = fishingLineMaterial; }
        fishingLine.startColor = fishingLine.endColor = Color.white;
        UpdateLine();
    }

    void LateUpdate() => UpdateLine();

    void UpdateCastPreview()
    {
        HasCastPreview = false;
        if (movement == null || !FishingSpot.TryFindCastPoint(transform, movement.FacingDirection,
            CastPower, out _, out Vector3 point, out _)) return;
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
        position.y += Mathf.Sin(Time.time * 22f) * 0.045f;
        bobber.transform.position = position;
        UpdateLine();
    }

    void UpdateLine()
    {
        if (fishingLine == null || bobber == null) return;
        fishingLine.SetPosition(0, lineOrigin != null ? lineOrigin.position : presentation != null ? presentation.RodTip : transform.position + Vector3.up * 2f + transform.forward * 0.4f);
        fishingLine.SetPosition(1, bobber.transform.position);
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
                                       (movement == null || !movement.IsRiding) && AnimalController.CurrentCareAction == null && State != FishingState.Result);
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

    static FishDefinitionSO PickWeighted(List<FishDefinitionSO> candidates, ItemSO bait, int level)
    {
        if (candidates == null || candidates.Count == 0) return null;
        float total = 0f;
        foreach (FishDefinitionSO fish in candidates) total += WeightedChance(fish, bait, level);
        float roll = Random.value * total;
        foreach (FishDefinitionSO fish in candidates)
        {
            roll -= WeightedChance(fish, bait, level);
            if (roll <= 0f) return fish;
        }
        return candidates[^1];
    }

    static float WeightedChance(FishDefinitionSO fish, ItemSO bait, int level)
    {
        float baitMultiplier = bait != null ? bait.GetBaitRarityMultiplier(fish.rarity) : 1f;
        float levelMultiplier = 1f + Mathf.Max(0, level - 1) * 0.015f * (int)fish.rarity;
        return Mathf.Max(0.01f, fish.encounterWeight) * baitMultiplier * levelMultiplier;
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
