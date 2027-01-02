using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)]
/// <summary>
/// Orkestrator interaksi resource di depan player: mencabut weed, menyabit rumput,
/// memukul batu, menebang pohon, membawa hasil, dan memakai stamina/tool level.
/// </summary>
public sealed partial class PlayerGatheringTool : MonoBehaviour
{
    [Header("Target")]
    [SerializeField, Min(0.5f)] float interactionRange = 2.5f;
    [SerializeField, Range(-1f, 1f)] float minimumFacingDot = 0.2f;
    [SerializeField, Min(0.02f)] float scanInterval = 0.08f;

    [Header("Input")]
    [SerializeField] KeyCode pullOrStoreKey = KeyCode.E;
    [SerializeField] KeyCode dropCarriedKey = KeyCode.Q;

    [Header("Stamina")]
    [SerializeField, Min(0f)] float pullCost = 0.05f;
    [SerializeField, HideInInspector, Min(0f)] float sickleCost = 0.1f;
    [SerializeField, HideInInspector, Min(0f)] float hammerCost = 0.1f;
    [SerializeField, HideInInspector, Min(0f)] float axeCost = 0.1f;

    [Header("Tool Levels")]
    [SerializeField, Min(1)] int sickleLevel = 1;
    [SerializeField, Min(1)] int hammerLevel = 1;
    [SerializeField, Min(1)] int axeLevel = 1;

    [Header("Tool Feedback Slots")]
    [SerializeField] Animator animator;
    [SerializeField] string pullTrigger = "Pull";
    [SerializeField] string sickleTrigger = "Sickle";
    [SerializeField] string hammerTrigger = "Hammer";
    [SerializeField] string axeTrigger = "Axe";
    [SerializeField] AudioClip sickleSwish;
    [SerializeField] AudioClip hammerImpact;
    [SerializeField] AudioClip axeImpact;
    [SerializeField] ParticleSystem grassParticles;
    [SerializeField] ParticleSystem stoneParticles;
    [SerializeField] GameObject sickleVisual;
    [SerializeField] GameObject hammerVisual;
    [SerializeField] GameObject axeVisual;

    [Header("Animation Impact Timing")]
    [SerializeField, Min(0f)] float pullImpactDelay = 1.05f;
    [SerializeField, Tooltip("Shared timing, blade path and forward cutting fan.")]
    SickleSweepProfile sickleSweepProfile;
    [SerializeField, Min(0f), Tooltip("Saat kepala palu mencapai bagian bawah ayunan Hammering Rock (detik).")]
    float hammerImpactDelay = 0.68f;
    [SerializeField, Min(0f)] float axeImpactDelay = 0.55f;

    PlayerController movement;
    PlayerToolHotbar hotbar;
    PlayerStatusSystem status;
    Inventory inventory;
    AudioSource audioSource;
    TopDownCameraFollow cameraFollow;
    WorldGatherable target;
    WorldTree treeTarget;
    float nextScan;

    ItemSO carriedItem;
    int carriedAmount;
    int carriedQualityStars;
    float carriedFishSizeCm;
    GameObject carriedVisual;
    bool actionBusy;
    SickleSweepAction sickleSweep;
    readonly List<SickleCutTarget> sickleCandidates=new(32);

    int SickleLevel => status != null ? status.GetToolLevel(PlayerToolType.Sickle) : sickleLevel;
    int AxeLevel => status != null ? status.GetToolLevel(PlayerToolType.Axe) : axeLevel;
    public int HammerLevel => status != null ? status.GetToolLevel(PlayerToolType.Hammer) : hammerLevel;
    public bool IsCarrying => carriedItem != null;

    void Awake()
    {
        movement = GetComponent<PlayerController>();
        hotbar = GetComponent<PlayerToolHotbar>();
        if (hotbar == null) hotbar = gameObject.AddComponent<PlayerToolHotbar>();
        status = GetComponent<PlayerStatusSystem>();
        if (status != null)
        {
            if (sickleLevel > 1) status.SetToolLevel(PlayerToolType.Sickle, sickleLevel);
            if (hammerLevel > 1) status.SetToolLevel(PlayerToolType.Hammer, hammerLevel);
            if (axeLevel > 1) status.SetToolLevel(PlayerToolType.Axe, axeLevel);
        }
        inventory = GetComponent<Inventory>();
        if (animator == null) animator = movement!=null?movement.CharacterAnimator:GetComponentInChildren<Animator>();
        if(sickleSweepProfile==null)sickleSweepProfile=Resources.Load<SickleSweepProfile>("Profiles/Sickle Sweep");
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        cameraFollow = Camera.main != null ? Camera.main.GetComponent<TopDownCameraFollow>() : null;
        // PlayerHeldTools presents the imported models; keep legacy scene visuals hidden.
        if (sickleVisual != null) sickleVisual.SetActive(false);
        if (hammerVisual != null) hammerVisual.SetActive(false);
        if (axeVisual != null) axeVisual.SetActive(false);
        hotbar.SelectionChanged += UpdateToolVisuals;
        UpdateToolVisuals(hotbar.SelectedTool);
    }

    void OnDestroy()
    {
        if (hotbar != null) hotbar.SelectionChanged -= UpdateToolVisuals;
        if(carriedVisual!=null)Destroy(carriedVisual.transform.parent.gameObject);
        GetComponent<HeldItemPlacementSystem>()?.SetExternalActionSuppressed(this,false);
    }

    void Update()
    {
        if(GetComponent<PlayerToolApproach>()?.IsActive==true)return;
        // Target scan diberi interval untuk menghindari pencarian collider setiap frame,
        // tetapi input tool tetap diperiksa setiap frame agar kontrol terasa responsif.
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + scanInterval;
            RefreshTarget();
        }

        if (actionBusy) return;

        if (carriedItem != null)
        {
            WorldInteractionPrompt.Request(this, transform, $"{pullOrStoreKey}: simpan | {dropCarriedKey}: jatuhkan", 0f, 1.65f);
            if (PlayerInteractionTarget.PressPrompt(this, transform, pullOrStoreKey)) StoreCarriedItem();
            else if (PlayerInteractionTarget.PressPrompt(this, transform, dropCarriedKey)) DropCarriedItem();
            return;
        }

        ShowTargetPrompt();
        if (movement != null && movement.IsMovementLocked) return;
        if(!WorldInteractionPrompt.AllowsAction(this))return;

        var shownTarget=WorldInteractionPrompt.TryGetDisplayedAnchor(this,out var shownAnchor)?shownAnchor.GetComponent<WorldGatherable>():target;
        if (shownTarget != null && shownTarget.CanPull && PlayerInteractionTarget.PressPrompt(this, shownTarget.transform, pullOrStoreKey))
            PullTarget();
        else if (hotbar.IsUsePressed(PlayerToolType.Sickle, this))
            UseSickle();
        else if (hotbar.SelectedTool == PlayerToolType.Hammer && shownTarget != null && shownTarget.CanHammer &&
            PlayerInteractionTarget.PressPrompt(this, shownTarget.transform, pullOrStoreKey))
            UseHammer();
        else if (hotbar.IsUsePressed(PlayerToolType.Hammer, this))
            UseHammer();
        else if (hotbar.IsUsePressed(PlayerToolType.Axe, this))
            UseAxe();
    }

    void RefreshTarget()
    {
        Vector3 facing = movement != null ? movement.FacingDirection : transform.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.01f) facing = transform.forward;
        if (hotbar.SelectedTool is PlayerToolType.Sickle or PlayerToolType.Hammer or PlayerToolType.Axe && ToolPointer.TryGround(transform, out Vector3 pointed))
        {
            Vector3 way = pointed - transform.position; way.y = 0f;
            if (way.sqrMagnitude > .04f) facing = way;
        }
        facing.Normalize();

        WorldGatherable best = null;
        float bestScore = float.PositiveInfinity;
        IReadOnlyList<WorldGatherable> all = WorldGatherable.Active;
        for (int i = 0; i < all.Count; i++)
        {
            WorldGatherable candidate = all[i];
            if (candidate == null || !candidate.IsAvailable) continue;
            if(hotbar.SelectedTool==PlayerToolType.Sickle&&!candidate.CanSickle||
               hotbar.SelectedTool==PlayerToolType.Axe&&!candidate.CanAxe&&!candidate.CanHammer||
               hotbar.SelectedTool==PlayerToolType.Hammer&&!candidate.CanHammer)continue;
            Vector3 observer = transform.position + Vector3.up * 0.8f;
            Vector3 interactionPoint = candidate.GetInteractionPoint(observer);
            Vector3 delta = interactionPoint - observer;
            delta.y = 0f;
            float distance = delta.magnitude;
            float floorTolerance=hotbar.SelectedTool==PlayerToolType.Sickle?(sickleSweepProfile!=null?sickleSweepProfile.verticalTolerance:.8f):1.2f;
            if (distance > interactionRange||Mathf.Abs(candidate.transform.position.y-transform.position.y)>floorTolerance) continue;

            // Jika player menyentuh collider, arah dinilai dari pivot sebagai fallback.
            Vector3 direction = delta;
            if (direction.sqrMagnitude < 0.0025f)
            {
                direction = candidate.transform.position - transform.position;
                direction.y = 0f;
            }
            float dot = direction.sqrMagnitude < 0.0025f ? 1f : Vector3.Dot(facing, direction.normalized);
            if (dot < minimumFacingDot) continue;
            float score = distance - dot * 0.5f;
            if (score >= bestScore) continue;
            bestScore = score;
            best = candidate;
        }

        if (target != best)
        {
            if (target != null) target.SetHighlighted(false);
            target = best;
            if (target != null) target.SetHighlighted(hotbar.SelectedTool != PlayerToolType.Axe || target.CanAxe);
        }

        WorldTree bestTree = null;
        float bestTreeScore = float.PositiveInfinity;
        IReadOnlyList<WorldTree> trees = WorldTree.Active;
        for (int i = 0; i < trees.Count; i++)
        {
            WorldTree candidate = trees[i];
            if (candidate == null || !candidate.IsAvailable) continue;
            Vector3 delta = candidate.transform.position - transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            float surface=PlayerInteractionTarget.SurfaceDistance(transform,candidate.transform);
            if (surface>interactionRange||Mathf.Abs(candidate.transform.position.y-transform.position.y)>1.2f||distance < 0.01f) continue;
            float dot = Vector3.Dot(facing, delta / distance);
            if(dot<minimumFacingDot)continue;
            float score = distance - dot * 0.5f;
            if (score < bestTreeScore) { bestTreeScore = score; bestTree = candidate; }
        }
        if (treeTarget != bestTree)
        {
            if (treeTarget != null) treeTarget.SetHighlighted(false);
            treeTarget = bestTree;
            if (treeTarget != null) treeTarget.SetHighlighted(hotbar.SelectedTool == PlayerToolType.Axe);
        }
        // Fallen wood before the nearest tree is the axe's business first.
        if (hotbar.SelectedTool == PlayerToolType.Axe && target != null && target.CanAxe && treeTarget != null &&
            bestScore < bestTreeScore) { treeTarget.SetHighlighted(false); treeTarget = null; }
        if (target != null) target.SetHighlighted(hotbar.SelectedTool != PlayerToolType.Axe || target.CanAxe);
        if (treeTarget != null) treeTarget.SetHighlighted(hotbar.SelectedTool == PlayerToolType.Axe);
    }

    void ShowTargetPrompt()
    {
        if (hotbar.SelectedTool == PlayerToolType.Axe && treeTarget != null)
        {
            string treePrompt = AxeLevel < treeTarget.MinimumAxeLevel
                ? $"Pohon ini terlalu keras\nButuh Kapak Lv.{treeTarget.MinimumAxeLevel}"
                : !treeTarget.GrownEnoughToChop ? "Pohon masih kecil\n<size=17>Tunggu sampai lebih besar</size>"
                : $"F: tebang {(treeTarget.IsStump ? "tunggul" : "pohon")}\n<size=17>{treeTarget.ChopHitsRemaining(AxeLevel)} pukulan lagi</size>";
            WorldInteractionPrompt.Request(this, treeTarget.transform, treePrompt,
                Vector3.Distance(transform.position, treeTarget.transform.position), treeTarget.PromptHeight);
            return;
        }
        if (target == null) return;
        string prompt = null;
        if (hotbar.SelectedTool == PlayerToolType.Hammer && target.CanHammer)
        {
            string rockLabel = target.Sized ? ToolProgression.RockName(target.RockSize) : "Batu";
            prompt = HammerLevel < target.MinimumHammerLevel
                ? $"{rockLabel}\n<size=17>Butuh Palu Lv.{target.MinimumHammerLevel} (palumu Lv.{HammerLevel})</size>"
                : $"{pullOrStoreKey}: pecahkan {rockLabel}\n<size=17>{target.HammerHitsRemaining(HammerLevel)} pukulan lagi</size>";
        }
        else if (hotbar.SelectedTool == PlayerToolType.Sickle && target.CanSickle)
            prompt = "F: menyabit";
        else if (target.CanAxe)
            prompt = hotbar.SelectedTool == PlayerToolType.Axe ? "F: potong kayu" : "Kayu tumbang\nButuh kapak";
        else if (target.CanPull)
            prompt = target.IsLitter ? $"{pullOrStoreKey}: ambil sampah" : $"{pullOrStoreKey}: cabut";
        else if (target.CanSickle)
            prompt = "Rumput liar\nButuh sabit";
        else if (target.CanHammer)
            prompt = target.Sized ? $"{ToolProgression.RockName(target.RockSize)}\n<size=17>Butuh Palu Lv.{target.MinimumHammerLevel}</size>" : "Batu\nButuh palu";

        if (prompt != null)
        {
            float distance = Vector3.Distance(transform.position, target.transform.position);
            if (hotbar.SelectedTool == PlayerToolType.Hammer && target.CanHammer)
                WorldInteractionPrompt.RequestClean(this, target.transform, prompt, distance, target.PromptHeight);
            else WorldInteractionPrompt.Request(this, target.transform, prompt, distance, target.PromptHeight);
        }
    }

    void PullTarget()
    {
        var pending=RequestedGatherable();
        if(pending==null||!pending.CanPull)return;
        PlayerToolApproach.For(this).Begin(this,()=>pending.GetInteractionPoint(transform.position+Vector3.up*.6f),.75f,()=>PullReached(pending),()=>pending!=null&&pending.isActiveAndEnabled&&pending.CanPull,pending.transform);
    }
    void PullReached(WorldGatherable pending)
    {
        if (!SpendStamina(pullCost)) return;
        FaceGatherable(pending);
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(pullTrigger);
        target = null;
        StartCoroutine(PullImpactRoutine(pending));
    }

    void UseSickle()
    {
        SickleCutTarget chosen=default;bool found=false;
        var requested=RequestedGatherable();
        if(WorldInteractionPrompt.IsDisplayedFor(this)&&(requested==null||!requested.CanSickle))return;
        if(requested!=null&&requested.CanSickle){chosen=new SickleCutTarget(requested,requested.transform.position,0);found=true;}
        if(!found){
            sickleCandidates.Clear();var search=new SickleSweepRegion(transform.position,transform.forward,interactionRange,360,sickleSweepProfile!=null?sickleSweepProfile.verticalTolerance:.8f);
            foreach(var grass in WorldGatherable.Active)if(grass!=null&&grass.isActiveAndEnabled&&grass.CanSickle&&search.Contains(grass.transform.position,out float a))sickleCandidates.Add(new SickleCutTarget(grass,grass.transform.position,a));
            FieldArea.CollectSickleTargets(search,sickleCandidates);TerrainDetailGrassManager.CollectSickleTargets(search,sickleCandidates);
            float best=float.PositiveInfinity;Vector3 facing=movement!=null?movement.FacingDirection:transform.forward;
            foreach(var candidate in sickleCandidates){var delta=candidate.Position-transform.position;delta.y=0;float dot=delta.sqrMagnitude>.001f?Vector3.Dot(facing,delta.normalized):1;if(dot<minimumFacingDot)continue;float score=delta.magnitude-dot*.5f;if(score>=best)continue;best=score;chosen=candidate;found=true;}
        }
        if(!found){SaveLoadFeedback.Instance?.ShowMessage("Tidak ada rumput atau tanaman mati yang bisa disabit");return;}
        var captured=chosen;
        PlayerToolApproach.For(this).Begin(this,()=>captured.Position,Mathf.Min(PlayerToolApproach.MaximumWorkDistance,SickleRadius()),()=>StartSickleSweep(captured),()=>captured.IsAvailable,captured.Anchor,false);
    }
    WorldGatherable RequestedGatherable()
    {
        if(WorldInteractionPrompt.IsDisplayedFor(this))return WorldInteractionPrompt.TryGetDisplayedAnchor(this,out var anchor)?anchor.GetComponent<WorldGatherable>():null;
        RefreshTarget();return target;
    }
    float SickleRadius()
    {
        if(sickleSweepProfile==null)sickleSweepProfile=ScriptableObject.CreateInstance<SickleSweepProfile>();
        return sickleSweepProfile.baseReach+Mathf.Max(0,SickleLevel-1)*sickleSweepProfile.extraReachPerLevel;
    }
    void StartSickleSweep(SickleCutTarget requested)
    {
        if(!requested.IsAvailable)return;
        Vector3 facing=movement!=null?movement.FacingDirection:transform.forward;
        var region=new SickleSweepRegion(transform.position,facing,SickleRadius(),sickleSweepProfile.angle,sickleSweepProfile.verticalTolerance);
        if(!region.Contains(requested.Position,out _)){
            movement?.FaceTowardsInteraction(requested.Position);facing=movement!=null?movement.FacingDirection:transform.forward;
            region=new SickleSweepRegion(transform.position,facing,SickleRadius(),sickleSweepProfile.angle,sickleSweepProfile.verticalTolerance);
            if(!region.Contains(requested.Position,out _))return;
        }
        if (!SpendStamina(StaminaBalance.Current.Cost("sickle_wild_grass"))) return;
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(sickleTrigger);
        BeginTimedAction();
        if(sickleSweep==null)sickleSweep=GetComponent<SickleSweepAction>()??gameObject.AddComponent<SickleSweepAction>();
        sickleSweep.Begin(this,sickleSweepProfile,region);
    }

    /// <summary>A swish as the blade reaches the first grass, if one is set. Every clump makes its own sound as it falls.</summary>
    public void PlaySickleSwish(Vector3 position)
    {
        if (sickleSwish != null) GameAudio.PlayOneShot(audioSource, sickleSwish, GameAudioBus.Main);
    }

    /// <summary>Releases the gathering action after its physical follow-through or cancellation.</summary>
    public void FinishSickleSweep(int cut,bool feedback)
    {
        if(feedback)
        SaveLoadFeedback.Instance?.ShowMessage(cut > 0 ? $"Sabit memotong {cut} target" : "Tidak ada rumput di depan");
        if (target != null && !target.IsAvailable) target = null;
        EndTimedAction();
        movement?.CancelToolAnimation();
    }

    void UseHammer()
    {
        // Input tool tidak boleh bergantung pada interval scan; player bisa berbalik dan
        // langsung memukul pada frame yang sama.
        var pending=RequestedGatherable();
        if (pending == null || !pending.CanHammer)
        {
            if (treeTarget != null && treeTarget.IsAvailable)
                StrikeInVain(PlayerToolType.Hammer, treeTarget, "Aduh! Pohon ditebang pakai Kapak, bukan Palu.");
            else SaveLoadFeedback.Instance?.ShowMessage("Tidak ada batu di depan");
            return;
        }
        if (HammerLevel < pending.MinimumHammerLevel)
        {
            StrikeInVain(PlayerToolType.Hammer, pending, $"Aduh! Butuh Palu Lv.{pending.MinimumHammerLevel}. Tingkatkan palu di Pandai Besi.");
            return;
        }
        PlayerToolApproach.For(this).Begin(this,()=>pending.GetInteractionPoint(transform.position+Vector3.up*.6f),.8f,()=>HammerReached(pending),()=>pending!=null&&pending.isActiveAndEnabled&&pending.CanHammer,pending.transform);
    }
    void HammerReached(WorldGatherable pending)
    {
        int level = HammerLevel;
        if(level<pending.MinimumHammerLevel||!SpendStamina(pending.StaminaCostPerHit(level)))return;
        FaceGatherable(pending);
        GetComponent<PlayerHeldTools>()?.BeginWorkAction(PlayerToolType.Hammer,pending.GetInteractionPoint(transform.position+Vector3.up),.95f/PlayerController.WorkPace);
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(hammerTrigger);
        StartCoroutine(HammerImpactRoutine(pending, level));
    }

    void UseAxe()
    {
        if(WorldInteractionPrompt.TryGetDisplayedAnchor(this,out var anchor))treeTarget=anchor.GetComponent<WorldTree>();else RefreshTarget();
        if (treeTarget == null)
        {
            var rock = anchor != null ? anchor.GetComponent<WorldGatherable>() : target;
            if (rock != null && rock.CanAxe)
            {
                PlayerToolApproach.For(this).Begin(this,()=>rock.GetInteractionPoint(transform.position+Vector3.up*.6f),.8f,()=>WoodReached(rock),()=>rock!=null&&rock.isActiveAndEnabled&&rock.CanAxe,rock.transform);
                return;
            }
            if (rock != null && rock.CanHammer)
            {
                StrikeInVain(PlayerToolType.Axe, rock, "Aduh! Batu dipecah pakai Palu, bukan Kapak.");
                return;
            }
            SaveLoadFeedback.Instance?.ShowMessage("Tidak ada pohon di depan");
            return;
        }
        if (AxeLevel < treeTarget.MinimumAxeLevel)
        {
            StrikeInVain(PlayerToolType.Axe, treeTarget, $"Aduh! Butuh Kapak Lv.{treeTarget.MinimumAxeLevel}. Tingkatkan kapak di Pandai Besi.");
            return;
        }
        if (!treeTarget.GrownEnoughToChop)
        {
            SaveLoadFeedback.Instance?.ShowMessage("Pohon masih kecil, tunggu sampai tumbuh");
            return;
        }
        var pending=treeTarget;
        PlayerToolApproach.For(this).Begin(this,()=>{
            var shape=pending.GetComponent<Collider>();return shape!=null?shape.ClosestPoint(transform.position+Vector3.up*.7f):pending.transform.position;
        },pending.IsStump?.42f:.8f,()=>AxeReached(pending),()=>pending!=null&&pending.isActiveAndEnabled&&pending.IsAvailable,pending.transform);
    }
    void WoodReached(WorldGatherable pending)
    {
        if(!SpendStamina(StaminaBalance.Current.Cost("break_small_rock")))return;
        FaceGatherable(pending);
        Vector3 point=pending.transform.position+Vector3.up*.2f;
        GetComponent<PlayerHeldTools>()?.BeginWorkAction(PlayerToolType.Axe,point,.95f,axeImpactDelay/PlayerController.WorkPace);
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(axeTrigger);
        StartCoroutine(WoodImpactRoutine(pending,point));
    }

    IEnumerator WoodImpactRoutine(WorldGatherable pending, Vector3 point)
    {
        BeginTimedAction();
        if(axeImpactDelay>0f)yield return new WaitForSeconds(axeImpactDelay/PlayerController.WorkPace);
        if(pending!=null&&pending.CanAxe)
        {
            pending.Chop(this,point);
            FarmActionEffects.SwingArc(new Vector3(transform.position.x,point.y,transform.position.z),point-transform.position,false,1.6f);
            cameraFollow?.AddImpulse(.1f,.12f);
            if(target==pending)target=null;
        }
        yield return new WaitForSeconds(Mathf.Max(0f,.95f-axeImpactDelay)/PlayerController.WorkPace);
        EndTimedAction();
    }

    void AxeReached(WorldTree pending)
    {
        int level = AxeLevel;
        if(level<pending.MinimumAxeLevel||!SpendStamina(pending.StaminaCostPerHit(level)))return;
        movement?.FaceTowardsInteraction(pending.transform.position);
        Vector3 hitPoint=AxeHitPoint(pending);
        GetComponent<PlayerHeldTools>()?.BeginWorkAction(PlayerToolType.Axe,hitPoint,.95f,AxeContactTime);
        if(pending.IsStump)GetComponent<PlayerHeldTools>()?.StrikeFromAbove();
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(axeTrigger);
        StartCoroutine(AxeImpactRoutine(pending, level));
    }

    void FaceGatherable(WorldGatherable candidate)
    {
        if (movement == null || candidate == null)
            return;

        Vector3 observer = transform.position + Vector3.up * 0.8f;
        Vector3 point = candidate.GetInteractionPoint(observer);
        Vector3 horizontal = point - transform.position;
        horizontal.y = 0f;
        // ClosestPoint dapat sama dengan posisi player saat collider bersentuhan.
        // Pivot objek menjadi fallback supaya arah lock tetap stabil.
        if (horizontal.sqrMagnitude < 0.0025f)
            point = candidate.transform.position;
        movement.FaceTowardsInteraction(point);
    }

    IEnumerator PullImpactRoutine(WorldGatherable pending)
    {
        BeginTimedAction();
        if(pullImpactDelay>0f) yield return new WaitForSeconds(pullImpactDelay/PlayerController.WorkPace);
        if(pending!=null && pending.IsAvailable) pending.Pull(this);
        yield return new WaitForSeconds(Mathf.Max(0f,1.4f-pullImpactDelay)/PlayerController.WorkPace);
        EndTimedAction();
    }

    IEnumerator HammerImpactRoutine(WorldGatherable pending, int level)
    {
        BeginTimedAction();
        if(hammerImpactDelay>0f) yield return new WaitForSeconds(hammerImpactDelay/PlayerController.WorkPace);
        if(pending!=null && pending.IsAvailable)
        {
            pending.Hammer(this,level);
            Vector3 swingFacing=movement!=null?movement.FacingDirection:transform.forward;
            FarmActionEffects.SwingArc(transform.position+Vector3.up*.8f+swingFacing*.2f,swingFacing,true,1.4f);
            cameraFollow?.AddImpulse(0.09f,0.12f);
            if(target==pending && !pending.IsAvailable) target=null;
        }
        yield return new WaitForSeconds(Mathf.Max(0f,0.95f-hammerImpactDelay)/PlayerController.WorkPace);
        EndTimedAction();
    }

    // A faster wind-up and a short freeze as the blade bites give the swing its weight.
    const float AxeSwingSpeed = 1.2f, AxeHitStop = .07f;
    float AxeContactTime => axeImpactDelay / (AxeSwingSpeed * PlayerController.WorkPace);
    Animator axeAnimator;
    float axeAnimatorSpeed = 1f;

    /// <summary>Where the blade bites: into the trunk at chest height, or into the top of a stump.</summary>
    public Vector3 AxeHitPoint(WorldTree tree)
    {
        var collider=tree.GetComponent<Collider>();
        if(collider==null)return tree.transform.position+Vector3.up*(tree.IsStump?.3f:.8f);
        if(!tree.IsStump)return collider.ClosestPoint(transform.position+Vector3.up*.85f);
        Bounds b=collider.bounds;
        Vector3 toPlayer=transform.position-b.center;toPlayer.y=0f;
        float radius=Mathf.Min(b.extents.x,b.extents.z);
        // Just inside the edge on the player's side, at the height the wood really has there: a big stump has a rim of splinters.
        Vector3 near=b.center+(toPlayer.sqrMagnitude>.0001f?toPlayer.normalized:Vector3.zero)*Mathf.Max(radius*.35f,radius-.2f);
        var heights=new List<float>();
        foreach(var part in tree.GetComponentsInChildren<MeshFilter>())
        {
            if(part.sharedMesh==null||!part.sharedMesh.isReadable||!part.TryGetComponent(out MeshRenderer drawn)||!drawn.enabled||drawn.bounds.max.y>b.max.y+1.2f)continue;
            foreach(Vector3 v in part.sharedMesh.vertices){Vector3 w=part.transform.TransformPoint(v);float x=w.x-near.x,z=w.z-near.z;if(x*x+z*z<.05f&&w.y>b.min.y+.1f)heights.Add(w.y);}
        }
        heights.Sort();
        return new Vector3(near.x,heights.Count>3?heights[heights.Count*2/5]-.02f:b.max.y-.02f,near.z);
    }

    void SetAxeAnimatorSpeed(float speed)
    {
        if(axeAnimator==null)return;
        axeAnimator.speed=speed;
    }

    void RestoreAxeAnimator()
    {
        if(axeAnimator!=null)axeAnimator.speed=axeAnimatorSpeed;
        axeAnimator=null;
    }

    IEnumerator AxeImpactRoutine(WorldTree pending, int level)
    {
        BeginTimedAction();
        RestoreAxeAnimator();
        axeAnimator=movement!=null?movement.CharacterAnimator:null;
        if(axeAnimator!=null){axeAnimatorSpeed=axeAnimator.speed;SetAxeAnimatorSpeed(axeAnimatorSpeed*AxeSwingSpeed);}
        if(AxeContactTime>0f) yield return new WaitForSeconds(AxeContactTime);
        bool hit=false;
        if(pending!=null && pending.IsAvailable)
        {
            bool stump=pending.IsStump;
            Vector3 point=AxeHitPoint(pending);
            pending.Chop(level,point);
            // Extra chips flying back toward the player and a firmer shake: the blade bites into wood.
            Vector3 back=transform.position-point;back.y=stump?.6f:.25f;
            FarmActionEffects.Burst(FarmEffect.Axe,point,back.normalized,.3f,3,false);
            FarmActionEffects.SwingArc(new Vector3(transform.position.x,point.y,transform.position.z),point-transform.position,false,1.6f);
            cameraFollow?.AddImpulse(stump?0.13f:0.15f,0.14f);
            if(treeTarget==pending && !pending.IsAvailable) treeTarget=null;
            hit=true;
        }
        if(hit){SetAxeAnimatorSpeed(0f);yield return new WaitForSeconds(AxeHitStop);}
        SetAxeAnimatorSpeed(axeAnimatorSpeed);
        yield return new WaitForSeconds(Mathf.Max(0f,0.95f-axeImpactDelay)/PlayerController.WorkPace);
        RestoreAxeAnimator();
        EndTimedAction();
    }

    void BeginTimedAction()
    {
        actionBusy=true;
        movement?.SetWorkPace(true);
        movement?.AcquireMovementLock(this);
    }

    void EndTimedAction()
    {
        movement?.SetWorkPace(false);
        movement?.ReleaseMovementLock(this);
        actionBusy=false;
    }

    void OnDisable() => CancelAction();

    /// <summary>Cancels pending sickle, hammer, axe and pickup contacts without dropping carried items.</summary>
    public void CancelAction()
    {
        GetComponent<PlayerToolApproach>()?.Cancel(this);
        StopAllCoroutines();
        StopDizzy();
        RestoreAxeAnimator();
        if(sickleSweep!=null)sickleSweep.Cancel();
        if(actionBusy)movement?.SetWorkPace(false);
        movement?.ReleaseMovementLock(this);
        actionBusy = false;
    }

    bool SpendStamina(float amount)
    {
        if (status == null || status.TrySpendStamina(amount)) return true;
        SaveLoadFeedback.Instance?.ShowMessage("Stamina tidak cukup");
        return false;
    }

    void TriggerAnimation(string trigger)
    {
        if(movement!=null&&movement.CharacterAnimator!=null)animator=movement.CharacterAnimator;
        if (animator != null && !string.IsNullOrEmpty(trigger)) animator.SetTrigger(trigger);
    }

    /// <summary>Mencoba memegang hasil gather sebelum disimpan atau dijatuhkan.</summary>
    public bool TryCarry(ItemSO item, int amount, int qualityStars = 0, float fishSizeCm = 0f)
    {
        if (item == null || amount <= 0 || carriedItem != null) return false;
        PlayerAnimalCarry animalCarry = GetComponent<PlayerAnimalCarry>();
        if (animalCarry != null && animalCarry.HasAnimal) return false;
        carriedItem = item;
        carriedAmount = amount;
        carriedQualityStars = Mathf.Clamp(qualityStars, 0, 4);
        carriedFishSizeCm = Mathf.Max(0f, fishSizeCm);
        var anchor=new GameObject("GatheredItemAnchor").transform;anchor.SetParent(transform,false);HeldItemVisuals.NormalizeAnchor(anchor);
        anchor.position=transform.position+Vector3.up*(PlayerDimensions.Height*.62f)+transform.forward*.38f;
        carriedVisual = HeldItemVisuals.Create(item,anchor,$"Carried_{item.itemName}");
        carriedVisual.transform.localRotation = item.category == ItemCategory.Fish
            ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
        if (item.category != ItemCategory.Fish) CarriedItemPose.Across(carriedVisual);
        HeldItemVisuals.Fit(carriedVisual,item);
        carryPose ??= new CarriedItemPose(transform); carryPose.Take(carriedVisual);
        GetComponent<HeldItemPlacementSystem>()?.SetExternalActionSuppressed(this,true);
        movement?.SetCarrying(true);
        UpdateToolVisuals(hotbar.SelectedTool);
        return true;
    }

    CarriedItemPose carryPose;
    /// <summary>After every other pose (HeldToolGrasp): the arms hold what was picked straight into the hands.</summary>
    public void HoldCarried() { if (carriedVisual != null && carriedVisual.activeInHierarchy) carryPose?.Apply(carriedVisual.transform.parent, true); }

    void StoreCarriedItem()
    {
        if (inventory == null || !inventory.Add(carriedItem, carriedAmount, carriedQualityStars, carriedFishSizeCm))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Inventory penuh");
            return;
        }
        PlayerPickupNotification.ShowItem(inventory, carriedItem, carriedAmount);
        QuestEventHub.Publish(QuestObjectiveType.Collect, carriedItem.name, carriedAmount, carriedItem);
        ClearCarry();
    }

    void DropCarriedItem()
    {
        Vector3 facing = movement != null ? movement.FacingDirection : transform.forward;
        WorldGatherable.SpawnLoosePickup(carriedItem, carriedAmount,
            transform.position + facing.normalized * 1.1f + Vector3.up * 0.25f,
            carriedQualityStars, carriedFishSizeCm);
        ClearCarry();
    }

    void ClearCarry()
    {
        carriedItem = null;
        carriedAmount = 0;
        carriedQualityStars = 0;
        carriedFishSizeCm = 0f;
        if (carriedVisual != null){carriedVisual.SetActive(false);Destroy(carriedVisual.transform.parent.gameObject);}
        GetComponent<HeldItemPlacementSystem>()?.SetExternalActionSuppressed(this,false);
        movement?.SetCarrying(false);
        UpdateToolVisuals(hotbar.SelectedTool);
    }

    void UpdateToolVisuals(PlayerToolType selected)
    {
        if (sickleVisual != null) sickleVisual.SetActive(false);
        if (hammerVisual != null) hammerVisual.SetActive(false);
        if (axeVisual != null) axeVisual.SetActive(false);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureExists()
    {
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null && player.GetComponent<PlayerGatheringTool>() == null)
            player.gameObject.AddComponent<PlayerGatheringTool>();
    }
}
