using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Tahap persisten pohon dari berdiri hingga menunggu respawn.</summary>
public enum TreeGrowthState { Standing, Stump, Depleted }

/// <summary>State pohon/tunggul yang disimpan berdasarkan ID unik scene.</summary>
[Serializable]
public sealed class TreeSaveData
{
    public string id;
    public TreeGrowthState state;
    public int durability;
    public int workDone;
    public int respawnDay;
    public TreeProgress progress;
}

/// <summary>
/// Resource pohon modular: menerima damage Axe, berubah menjadi tunggul,
/// menjatuhkan kayu, lalu dapat habis dan tumbuh kembali.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public sealed class WorldTree : MonoBehaviour
{
    static readonly List<WorldTree> Registry = new();
    public static IReadOnlyList<WorldTree> Active => Registry;
    /// <summary>Someone worked on this tree here: chopped, picked or fertilized it.</summary>
    public static event Action<WorldTree> Touched;

    /// <summary>Bends only the standing artwork; harvesting/fall animation owns its pose while transitioning.</summary>
    public void ApplyWeatherWind(Vector3 direction,float strength,float time)
    {
        if(transitioning||state!=TreeGrowthState.Standing||standingVisual==null||standingVisual==transform)return;
        Vector3 axis=Vector3.Cross(Vector3.up,direction);
        if(standingVisual.parent!=null)axis=standingVisual.parent.InverseTransformDirection(axis);
        float angle=strength*6f*(.75f+.25f*Mathf.Sin(time*1.8f+transform.position.x*.31f));
        standingVisual.localRotation=Quaternion.AngleAxis(angle,axis)*standingRestRotation;
    }

    [Header("Identity")]
    [SerializeField] string treeId = "tree-01";
    [Header("Growth / Fruit")]
    public TreeDefinition definition;
    [SerializeField] TreeProgress progress;
    Vector3 matureVisualScale;
    GameObject stageModel;
    int shownStage = -2;
    int debugHarvestDay = -1;
    Inventory fruitInventory;
    public TreeProgress Progress => progress;
    public bool IsHarvestHintAvailable => isActiveAndEnabled && state == TreeGrowthState.Standing && progress != null &&
        definition != null && definition.fruitItem != null && progress.fruitStage == TreeFruitStage.Ready &&
        CanHarvestFruitInSeason;
    bool CanHarvestFruitInSeason => (definition.fruitSeasons & CropDataSO.GetSeasonForDay(CurrentDay)) != 0 ||
        PropertySite.DebugShortcutsEnabled && debugHarvestDay == CurrentDay;
    public bool CanApplyQualityFertilizer=>definition!=null&&definition.UsesFruitCare&&progress!=null&&
        state==TreeGrowthState.Standing&&progress.fruitStage!=TreeFruitStage.Ready&&!progress.Care.FertilizerActive;
    public bool TryApplyQualityFertilizer(int level,int days)=>CanApplyQualityFertilizer&&progress.Care.ApplyFertilizer(level,days)&&Told();
    bool Told(){Touched?.Invoke(this);return true;}
    public static bool TryFindFruitTree(Vector3 point,float radius,out WorldTree target)
    {
        target=null;float nearest=radius*radius;
        foreach(var tree in Registry)
        {
            if(tree==null||tree.definition==null||!tree.definition.UsesFruitCare||tree.state!=TreeGrowthState.Standing)continue;
            var delta=tree.transform.position-point;delta.y=0;
            if(delta.sqrMagnitude>nearest)continue;nearest=delta.sqrMagnitude;target=tree;
        }
        return target!=null;
    }
    public static int SampleCareSoil(Vector3 point,int day)=>FieldArea.TryGetAt(point,out var field,out int x,out int z)?field.FertilityForCare(day,x,z):0;
    public void RefreshGrowthVisual() => ApplyStateVisual();

    [Header("Axe Requirement")]
    [SerializeField, Min(1)] int minimumAxeLevel = 1;
    [SerializeField, Min(1)] int standingDurability = 5;
    [SerializeField, Min(1)] int stumpDurability = 3;
    [SerializeField, Min(1)] int damagePerHit = 1;

    [Header("Drops")]
    [SerializeField] ItemSO woodItem;
    [SerializeField, Min(1)] int standingWoodMinimum = 3;
    [SerializeField, Min(1)] int standingWoodMaximum = 5;
    [SerializeField, Min(1)] int stumpWoodMinimum = 1;
    [SerializeField, Min(1)] int stumpWoodMaximum = 2;

    [Header("Drop Placement")]
    [Tooltip("Jarak drop kayu batang dari pusat pohon agar pickup tidak terjebak collider tunggul.")]
    [SerializeField, Min(0.5f)] float standingDropRadius = 1.15f;
    [Tooltip("Jarak drop bonus kayu setelah tunggul dihancurkan.")]
    [SerializeField, Min(0.5f)] float stumpDropRadius = 0.85f;
    [SerializeField, Min(0f)] float dropHeight = 0.35f;

    [Header("Respawn")]
    [SerializeField] bool canRespawn = true;
    [SerializeField, Min(1)] int minimumRespawnDays = 4;
    [SerializeField, Min(1)] int maximumRespawnDays = 7;

    [Header("Editable Visual Slots")]
    [SerializeField] Transform standingVisual;
    [SerializeField] Transform stumpVisual;
    [SerializeField] Renderer[] highlightRenderers;
    [SerializeField] AudioClip axeImpactSound;
    [SerializeField] AudioClip fallingSound;
    [SerializeField] ParticleSystem woodChipParticles;
    [SerializeField, Min(0.1f)] float fallDuration = 0.75f;
    [Tooltip("Sudut roboh pohon. Nilai sekitar 80-90 derajat membuat batang jatuh mendekati tanah.")]
    [SerializeField, Range(45f, 100f)] float fallAngle = 82f;
    [SerializeField, Min(0f)] float promptHeight = 2.4f;

    Collider interactionCollider;
    BoxCollider boxCollider;
    Vector3 standingColliderSize;
    Vector3 standingColliderCenter;
    [SerializeField] Vector3 stumpColliderSize = new(1.1f, 0.6f, 1.1f);
    [SerializeField] Vector3 stumpColliderCenter = new(0f, 0.3f, 0f);
    LineRenderer highlight;
    Material highlightMaterial;
    TreeGrowthState state = TreeGrowthState.Standing;
    int durability;
    int respawnDay;
    bool transitioning;
    Quaternion standingRestRotation;
    Renderer[] standingRenderers;
    bool terrainManaged;
    bool clearAfterFelling;
    Vector3 stumpBaseScale = Vector3.one;

    /// <summary>Wild trees may be felled from the medium stage; planted/fruit trees still need to be mature.</summary>
    public bool GrownEnoughToChop => state != TreeGrowthState.Standing || definition == null || progress == null ||
        (definition.wildTree && !definition.UsesFruitCare ? progress.growth >= definition.matureDays * .5f : progress.Mature(definition));
    bool GrownBig => definition == null || progress == null || progress.Mature(definition);
    float WoodFactor => GrownBig ? 1f : .5f;
    // Wild trees: big = 3 wood from the trunk + 2 from the stump, medium = 2 + 1 (small cannot be chopped).
    int WildWood(bool fromStump) => GrownBig ? (fromStump ? 2 : 3) : (fromStump ? 1 : 2);
    bool FixedWildWood => definition != null && definition.wildTree && !definition.UsesFruitCare;

    public bool IsAvailable => state != TreeGrowthState.Depleted && !transitioning;
    public bool IsStump => state == TreeGrowthState.Stump;
    [SerializeField] StaminaResourceSize staminaSize;
    public float StaminaCostPerHit(int axeLevel) => StaminaBalance.Current.Cost(staminaSize==StaminaResourceSize.Large || staminaSize==StaminaResourceSize.Auto && (definition==null || definition.name.IndexOf("Small",System.StringComparison.OrdinalIgnoreCase)<0) && standingDurability>3 ? "chop_large_tree" : "chop_small_tree") * Mathf.Min(RemainingWork,WorkPerSwing(axeLevel)) / (float)FullWork;
    public int ChopHitsRemaining(int axeLevel) => Mathf.CeilToInt(RemainingWork / (float)WorkPerSwing(axeLevel));

    // Chopping is measured in work: a Lv.1 axe hit is WorkPerHit. Wild trees need 10 hits big / 7 medium,
    // their stumps 3 / 2; higher axe levels need fewer, bigger swings (ToolProgression.AxeHits). Work done is
    // kept rather than durability left, so a medium tree that grows big while untouched needs the big count.
    const int WorkPerHit = 60;
    int workDone;
    int LevelOneHits => IsStump
        ? FixedWildWood ? (GrownBig ? 3 : 2) : StumpDurability
        : FixedWildWood ? (GrownBig ? 10 : 7) : StandingDurability;
    int FullWork => LevelOneHits * WorkPerHit;
    int RemainingWork => Mathf.Max(0, FullWork - workDone);
    int WorkPerSwing(int axeLevel) => Mathf.CeilToInt(FullWork / (float)ToolProgression.AxeHits(LevelOneHits, axeLevel));
    void ResetWork() { workDone = 0; durability = LevelOneHits; }

    /// <summary>Lv.1-axe hits left (rounded up); stored for older saves and the terrain manager.</summary>
    public int Durability => state == TreeGrowthState.Depleted ? 0 : Mathf.CeilToInt(RemainingWork / (float)WorkPerHit);
    public int WorkDone => workDone;
    public int MinimumAxeLevel => minimumAxeLevel;
    public float PromptHeight => promptHeight;
    public TreeGrowthState GrowthState => state;
    public int RespawnDay => respawnDay;
    public int StandingDurability => Mathf.Max(1, standingDurability);
    public int StumpDurability => Mathf.Max(1, stumpDurability);
    public bool IsTransitioning => transitioning;

    /// <summary>Stable save ID for trees spawned at runtime from scene decorations.</summary>
    public void SetSceneId(string id) => treeId = id;

    /// <summary>Manager memiliki ID/save/daily reset; object ini hanya menangani interaksi dekat.</summary>
    public void SetManagedIdentity(string id, bool removeStumpAfterFelling = true)
    {
        treeId = id;
        terrainManaged = true;
        clearAfterFelling = removeStumpAfterFelling;
        TimeManager.OnDay -= HandleDayChanged;
        TimeManager.OnBeforeDayChange -= AdvanceGrowth;
    }

    void Awake()
    {
        interactionCollider = GetComponent<Collider>();
        boxCollider = interactionCollider as BoxCollider;
        if (boxCollider != null)
        {
            standingColliderSize = boxCollider.size;
            standingColliderCenter = boxCollider.center;
        }
        EnsureStumpVisual();
        ResolveStandingVisual();
        CreateFallPivotAtVisualBase();
        standingRestRotation = standingVisual.localRotation;
        standingRenderers = CollectStandingRenderers();
        matureVisualScale = standingVisual.localScale;
        if (definition == null) definition = Resources.Load<TreeDefinition>("Trees/Wild Small");
        progress ??= TreeProgress.Create(definition, CurrentDay, true);
        progress.MigrateWild(definition);
        if (stumpVisual != null) stumpBaseScale = stumpVisual.localScale;
        if (!HasValidRenderer(highlightRenderers))
            highlightRenderers = standingRenderers;
        ResetWork();
        ApplyStateVisual();
    }

    void OnEnable()
    {
        if (!Registry.Contains(this)) Registry.Add(this);
        if (!terrainManaged) TimeManager.OnDay += HandleDayChanged;
        if (!terrainManaged) TimeManager.OnBeforeDayChange += AdvanceGrowth;
    }

    void OnDisable()
    {
        Registry.Remove(this);
        TimeManager.OnDay -= HandleDayChanged;
        TimeManager.OnBeforeDayChange -= AdvanceGrowth;
        if (highlight != null) highlight.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (highlightMaterial != null) Destroy(highlightMaterial);
    }

    /// <summary>Mengaktifkan feedback target tanpa mengubah state gameplay pohon.</summary>
    public void SetHighlighted(bool value)
    {
        if (!IsAvailable && value) return;
        EnsureHighlight();
        if (value) RefreshHighlightBounds();
        if (highlight != null) highlight.gameObject.SetActive(value);
    }

    /// <summary>Menerapkan satu pukulan kapak jika level tool memenuhi syarat.</summary>
    public bool Chop(int axeLevel,Vector3? impactPoint=null)
    {
        if (!IsAvailable || axeLevel < minimumAxeLevel) return false;
        if (!GrownEnoughToChop) return false;
        workDone = Mathf.Min(FullWork, workDone + WorkPerSwing(axeLevel));
        durability = Durability;
        FarmActionEffects.Burst(FarmEffect.Axe,impactPoint??transform.position+Vector3.up*.6f,sound:axeImpactSound==null);
        if (axeImpactSound != null) GameAudio.PlayClipAtPoint(axeImpactSound, transform.position, GameAudioBus.Main);
        if (RemainingWork > 0 && state == TreeGrowthState.Standing && standingVisual != null)
            StartCoroutine(ShakeRoutine());
        else if (RemainingWork > 0 && state == TreeGrowthState.Stump && stumpVisual != null)
            StartCoroutine(StumpJoltRoutine());
        if (RemainingWork <= 0)
        {
            if (state == TreeGrowthState.Standing) StartCoroutine(FallToStumpRoutine());
            else DepleteStump();
        }
        return Told();
    }

    IEnumerator ShakeRoutine()
    {
        Quaternion start = standingVisual.localRotation;
        standingVisual.localRotation = start * Quaternion.Euler(0f, 0f, 3f);
        yield return new WaitForSeconds(0.06f);
        if (standingVisual != null) standingVisual.localRotation = start;
    }

    // The stump squashes for a moment under the blade, then springs back.
    IEnumerator StumpJoltRoutine()
    {
        Vector3 rest = stumpVisual.localScale;
        stumpVisual.localScale = Vector3.Scale(rest, new Vector3(1.05f, .9f, 1.05f));
        yield return new WaitForSeconds(0.07f);
        if (stumpVisual != null) stumpVisual.localScale = rest;
    }

    IEnumerator FallToStumpRoutine()
    {
        transitioning = true;
        SetHighlighted(false);
        if (fallingSound != null) GameAudio.PlayClipAtPoint(fallingSound, transform.position, GameAudioBus.Main);
        Quaternion start = standingVisual != null ? standingVisual.localRotation : Quaternion.identity;
        // It falls away from whoever felled it: slowly at first, then fast, and settles with a small bounce.
        Quaternion end = start * Quaternion.Euler(0f, 0f, fallAngle);
        PlayerController feller = FindFirstObjectByType<PlayerController>();
        if (standingVisual != null && feller != null)
        {
            Vector3 away = transform.position - feller.transform.position; away.y = 0f;
            if (away.sqrMagnitude > .01f && away.sqrMagnitude < 36f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, away.normalized);
                if (standingVisual.parent != null) axis = standingVisual.parent.InverseTransformDirection(axis);
                end = Quaternion.AngleAxis(fallAngle, axis) * start;
            }
        }
        // Small trees are down in half a second, the biggest in a little under one.
        float tall = standingRenderers != null && standingRenderers.Length > 0 && standingRenderers[0] != null ? standingRenderers[0].bounds.size.y : 4f;
        float fallDuration = Mathf.Lerp(.5f, .9f, Mathf.InverseLerp(2f, 8f, tall)), elapsed = 0f;
        ShowStumpWhileFalling();
        // It cracks as it breaks and booms as it lands; not only once it lies there.
        if (fallingSound == null) FarmActionEffects.PlaySoundLanding(FarmEffect.TreeFall, transform.position, fallDuration * .8f);
        float nextLeaves=.12f;
        while (standingVisual != null && elapsed < fallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration), lean = t < .8f ? Mathf.Pow(t / .8f, 2.1f) : 1f - .045f * Mathf.Sin((t - .8f) / .2f * Mathf.PI);
            standingVisual.localRotation = Quaternion.Slerp(start, end, lean);
            if(elapsed>=nextLeaves)
            {
                Vector3 crown=standingRenderers!=null&&standingRenderers.Length>0&&standingRenderers[0]!=null?standingRenderers[0].bounds.center:standingVisual.position+Vector3.up;
                FarmActionEffects.Burst(FarmEffect.FallingLeaves,crown,radius:.7f,sound:false);
                nextLeaves+=.18f;
            }
            yield return null;
        }

        Vector3 contact=standingRenderers!=null&&standingRenderers.Length>0&&standingRenderers[0]!=null?standingRenderers[0].bounds.center:transform.position;
        contact.y=transform.position.y+.03f;

        // Fallback untuk tree lama yang mesh-nya berada langsung pada root. Root gameplay
        // harus kembali tegak agar collider dan visual tunggul tidak ikut rebah.
        if (standingVisual == transform)
            standingVisual.localRotation = standingRestRotation;

        FarmActionEffects.Burst(FarmEffect.TreeFall,contact,radius:.85f,sound:false);
        CompleteFall();
    }

    /// <summary>Menyelesaikan animasi sebelum pooling/save supaya drop hanya dibuat sekali.</summary>
    public void FinishPendingFall()
    {
        if (!transitioning) return;
        StopAllCoroutines();
        CompleteFall();
    }

    void CompleteFall()
    {
        if (standingVisual == transform) standingVisual.localRotation = standingRestRotation;
        state = TreeGrowthState.Stump;
        ResetWork();
        transitioning = false;
        if (echoing)
        {
            // Felled in the owner's game: how it lies there, and no wood here.
            TreeSaveData after = echo;
            echoing = false; echo = null;
            if (after != null) Restore(after); else ApplyStateVisual();
            return;
        }
        if (terrainManaged && clearAfterFelling)
        {
            state = TreeGrowthState.Depleted;
            durability = 0;
            ScheduleRespawn();
        }
        // Wild trees keep their stump until it is chopped; regrowth starts from that moment.
        else if (definition != null && definition.regrowAfterFelling && !definition.wildTree)
            ScheduleRespawn();
        ApplyStateVisual();
        // The shared pickup toast reports wood only after it enters the inventory.
        SpawnWood(standingWoodMinimum, standingWoodMaximum, standingDropRadius, false);
        Told();
    }

    void DepleteStump()
    {
        state = TreeGrowthState.Depleted;
        // A wild sapling sprouts the next day and needs definition.matureDays (two months) to be big again.
        if (definition != null && definition.wildTree)
            respawnDay = canRespawn ? CurrentDay + 1 : int.MaxValue;
        else if (definition == null || !definition.regrowAfterFelling || respawnDay <= 0)
            ScheduleRespawn();
        SetHighlighted(false);
        ApplyStateVisual();
        SpawnWood(stumpWoodMinimum, stumpWoodMaximum, stumpDropRadius, true);
    }

    public int LastWoodDrop { get; private set; }

    int SpawnWood(int minimum, int maximum, float radius, bool fromStump)
    {
        if (woodItem == null) return 0;
        if (FixedWildWood) minimum = maximum = WildWood(fromStump);
        else
        {
            float factor = WoodFactor;
            minimum = Mathf.Max(1, Mathf.RoundToInt(minimum * factor));
            maximum = Mathf.Max(minimum, Mathf.RoundToInt(maximum * factor));
        }
        int amount = UnityEngine.Random.Range(Mathf.Max(1, minimum), Mathf.Max(minimum, maximum) + 1);
        LastWoodDrop = amount;
        // Wood goes straight into the bag with a "+n" notice, like other gathering; only what doesn't fit drops.
        Inventory bag = FindFirstObjectByType<PlayerController>()?.GetComponent<Inventory>();
        int added = 0;
        while (bag != null && added < amount && bag.Add(woodItem, 1)) added++;
        if (added > 0)
        {
            PlayerPickupNotification.ShowItem(bag, woodItem, added);
            QuestEventHub.Publish(QuestObjectiveType.Collect, woodItem.name, added, woodItem);
        }
        if (added >= amount) return amount;
        if (bag != null) PlayerPickupNotification.Show(bag.transform, "Tas penuh, sisa kayu jatuh di tanah");
        Vector2 randomDirection = UnityEngine.Random.insideUnitCircle;
        if (randomDirection.sqrMagnitude < 0.01f) randomDirection = Vector2.right;
        randomDirection.Normalize();
        Vector3 offset = new(randomDirection.x * radius, dropHeight, randomDirection.y * radius);
        WorldGatherable.SpawnLoosePickup(woodItem, amount - added, transform.position + offset);
        return amount;
    }

    void ScheduleRespawn()
    {
        int today = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        respawnDay = canRespawn
            ? today + UnityEngine.Random.Range(minimumRespawnDays, Mathf.Max(minimumRespawnDays, maximumRespawnDays) + 1)
            : int.MaxValue;
    }

    void HandleDayChanged()
    {
        bool waitingStump = state == TreeGrowthState.Stump && definition != null && definition.regrowAfterFelling && !definition.wildTree;
        if ((!waitingStump && state != TreeGrowthState.Depleted) || !canRespawn ||
            respawnDay <= 0 || TimeManager.Instance == null || TimeManager.Instance.day < respawnDay) return;
        state = TreeGrowthState.Standing;
        ResetWork();
        respawnDay = 0;
        progress = TreeProgress.Create(definition, CurrentDay, false);
        if (standingVisual != null) standingVisual.localRotation = standingRestRotation;
        ApplyStateVisual();
    }

    void ApplyStateVisual()
    {
        ApplyGrowthVisual();
        bool standing = state == TreeGrowthState.Standing;
        bool stump = state == TreeGrowthState.Stump;
        if (standingVisual != null && standingVisual != transform) standingVisual.gameObject.SetActive(standing);
        else if (standingRenderers != null)
            for (int i = 0; i < standingRenderers.Length; i++) if (standingRenderers[i] != null) standingRenderers[i].enabled = standing;
        Vector3 scale = definition != null && progress != null ? definition.VisualScale(progress.growth,progress.fruitStage) : Vector3.one;
        if (stumpVisual != null)
        {
            stumpVisual.gameObject.SetActive(stump);
            // A stump keeps the size of the tree it was cut from (medium trees leave a smaller stump).
            if (stump) stumpVisual.localScale = stumpBaseScale * Mathf.Clamp(scale.x, .3f, 1f);
        }
        if (interactionCollider != null) interactionCollider.enabled = state != TreeGrowthState.Depleted;
        if (boxCollider != null && state != TreeGrowthState.Depleted)
        {
            float stumpScale = Mathf.Clamp(scale.x, .3f, 1f);
            boxCollider.size = stump ? stumpColliderSize * stumpScale : Vector3.Scale(standingColliderSize, scale);
            boxCollider.center = stump ? stumpColliderCenter * stumpScale : Vector3.Scale(standingColliderCenter, scale);
        }
    }

    static readonly Dictionary<Mesh, float> trunkWidths = new();

    /// <summary>How thick the trunk of the standing tree is a little above the ground, in metres; 0 when it cannot be measured.</summary>
    float TrunkWidth()
    {
        if (standingVisual == null) return 0f;
        MeshFilter filter = standingVisual.GetComponentInChildren<MeshFilter>(true);
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null || !mesh.isReadable) return 0f;
        Transform t = filter.transform;
        if (!trunkWidths.TryGetValue(mesh, out float width))
        {
            Vector3 up = t.InverseTransformDirection(Vector3.up).normalized, side = Vector3.Cross(up, Mathf.Abs(up.x) < .7f ? Vector3.right : Vector3.forward).normalized, other = Vector3.Cross(up, side);
            Vector3[] at = mesh.vertices;
            int[] tri = mesh.triangles;
            float low = float.MaxValue, high = float.MinValue;
            foreach (Vector3 v in at) { float h = Vector3.Dot(v, up); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
            width = float.MaxValue;
            // Cut through at a few heights; the narrowest is the trunk without its roots and without hanging leaves.
            foreach (float part in new[] { .05f, .08f, .11f, .15f })
            {
                float cut = Mathf.Lerp(low, high, part), a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                for (int i = 0; i < tri.Length; i++)
                {
                    Vector3 p = at[tri[i]], q = at[tri[i % 3 == 2 ? i - 2 : i + 1]];
                    float hp = Vector3.Dot(p, up) - cut, hq = Vector3.Dot(q, up) - cut;
                    if (hp < 0f == hq < 0f) continue;
                    Vector3 m = Vector3.Lerp(p, q, hp / (hp - hq));
                    float a = Vector3.Dot(m, side), b = Vector3.Dot(m, other);
                    a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b);
                }
                if (a1 > a0) width = Mathf.Min(width, (a1 - a0 + b1 - b0) * .5f);
            }
            trunkWidths[mesh] = width = width < float.MaxValue ? width : 0f;
        }
        return width * Mathf.Abs(t.lossyScale.x);
    }

    /// <summary>The stump is there the moment the trunk breaks, not only once the tree lies on the ground.</summary>
    void ShowStumpWhileFalling()
    {
        if (stumpVisual == null || terrainManaged && clearAfterFelling) return;
        Vector3 scale = definition != null && progress != null ? definition.VisualScale(progress.growth, progress.fruitStage) : Vector3.one;
        stumpVisual.localScale = stumpBaseScale * Mathf.Clamp(scale.x, .3f, 1f);
        stumpVisual.gameObject.SetActive(true);
    }

    /// <summary>
    /// Builds the stump from TreeDefinition.stumpModel for trees whose prefab has none, sized to the trunk
    /// (the standing BoxCollider) so thin birches and thick oaks each get a fitting stump.
    /// </summary>
    void EnsureStumpVisual()
    {
        if (stumpVisual != null || definition == null || definition.stumpModel == null || boxCollider == null) return;
        GameObject stump = Instantiate(definition.stumpModel, transform);
        stump.name = "Stump_Runtime";
        foreach (Collider collider in stump.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        Transform t = stump.transform;
        t.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        t.localPosition = new Vector3(standingColliderCenter.x, 0f, standingColliderCenter.z);
        Vector3 lossy = transform.lossyScale;
        float unitX = Mathf.Max(.0001f, Mathf.Abs(lossy.x)), unitY = Mathf.Max(.0001f, Mathf.Abs(lossy.y));
        // The stump follows the trunk one sees; the box round the tree is often much wider than that.
        float seen = TrunkWidth() / unitX;
        float trunk = Mathf.Clamp(seen > 0f ? seen * .72f : Mathf.Min(standingColliderSize.x, standingColliderSize.z) * .6f, .1f, .58f);
        float height = .45f;
        if (TryCalculateRendererBounds(stump.GetComponentsInChildren<Renderer>(true), out Bounds bounds))
        {
            float width = Mathf.Max(bounds.size.x, bounds.size.z) / unitX;
            if (width > .001f) t.localScale *= trunk * 2.4f / width;
            TryCalculateRendererBounds(stump.GetComponentsInChildren<Renderer>(true), out bounds);
            // Rest the stump on the ground, sunk slightly so no gap shows on slopes.
            t.localPosition += Vector3.up * ((transform.position.y - bounds.min.y) / unitY - .05f);
            height = Mathf.Max(.25f, bounds.size.y / unitY);
        }
        float reach = Mathf.Max(.45f, trunk * 1.8f); // small stumps stay easy to hit
        stumpColliderSize = new Vector3(reach, height, reach);
        stumpColliderCenter = new Vector3(standingColliderCenter.x, height * .5f, standingColliderCenter.z);
        stump.SetActive(false);
        stumpVisual = t;
    }

    /// <summary>
    /// Menentukan visual berdiri tanpa bergantung pada nama model. Jika artist menaruh beberapa
    /// child mesh langsung di root, semuanya digabung ke container runtime agar dapat dianimasikan
    /// dan disembunyikan sebagai satu unit tanpa mematikan WorldTree.
    /// </summary>
    void ResolveStandingVisual()
    {
        if (standingVisual != null && standingVisual != transform)
            return;

        List<Transform> candidates = new();
        for (int index = 0; index < transform.childCount; index++)
        {
            Transform child = transform.GetChild(index);
            if (child == null || child == stumpVisual)
                continue;
            if (child.GetComponentInChildren<Renderer>(true) != null)
                candidates.Add(child);
        }

        if (candidates.Count == 1)
        {
            standingVisual = candidates[0];
            return;
        }

        if (candidates.Count > 1)
        {
            GameObject group = new("StandingVisual_Runtime");
            group.transform.SetParent(transform, false);
            for (int index = 0; index < candidates.Count; index++)
                candidates[index].SetParent(group.transform, true);
            standingVisual = group.transform;
            return;
        }

        // Kompatibilitas scene lama yang meletakkan MeshRenderer langsung pada root.
        standingVisual = transform;
    }

    /// <summary>
    /// Membuat pivot animasi pada pangkal visual pohon. Model dari artist sering memiliki pivot
    /// di tengah mesh; memutarnya langsung hanya membuat pohon berputar tanpa terlihat roboh.
    /// Container ini dibuat saat runtime sehingga hierarchy scene dan prefab model tidak diubah.
    /// </summary>
    void CreateFallPivotAtVisualBase()
    {
        // Mesh yang berada langsung pada root tidak boleh dipindahkan karena root juga menyimpan
        // collider dan komponen gameplay. Model child/custom tetap mendapat pivot otomatis.
        if (standingVisual == null || standingVisual == transform)
            return;

        Renderer[] visualRenderers = standingVisual.GetComponentsInChildren<Renderer>(true);
        if (!TryCalculateRendererBounds(visualRenderers, out Bounds visualBounds))
            return;

        GameObject pivotObject = new("TreeFallPivot_Runtime");
        Transform pivot = pivotObject.transform;
        pivot.SetParent(transform, false);

        // Bounds dihitung di world space agar pivot tetap akurat walaupun model memiliki offset,
        // rotasi, atau scale berbeda dari root WorldTree.
        pivot.position = new Vector3(visualBounds.center.x, visualBounds.min.y, visualBounds.center.z);
        pivot.rotation = transform.rotation;
        standingVisual.SetParent(pivot, true);
        standingVisual = pivot;
    }

    static bool TryCalculateRendererBounds(Renderer[] renderers, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;
        if (renderers == null)
            return false;

        for (int index = 0; index < renderers.Length; index++)
        {
            Renderer renderer = renderers[index];
            if (renderer == null)
                continue;

            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return hasBounds;
    }

    Renderer[] CollectStandingRenderers()
    {
        Renderer[] candidates = standingVisual != null
            ? standingVisual.GetComponentsInChildren<Renderer>(true)
            : GetComponentsInChildren<Renderer>(true);
        if (stumpVisual == null)
            return candidates;

        List<Renderer> filtered = new(candidates.Length);
        for (int index = 0; index < candidates.Length; index++)
        {
            Renderer candidate = candidates[index];
            if (candidate != null && !candidate.transform.IsChildOf(stumpVisual))
                filtered.Add(candidate);
        }
        return filtered.ToArray();
    }

    static bool HasValidRenderer(Renderer[] renderers)
    {
        if (renderers == null)
            return false;
        for (int index = 0; index < renderers.Length; index++)
            if (renderers[index] != null)
                return true;
        return false;
    }

    void EnsureHighlight()
    {
        if (highlight != null) return;
        GameObject indicator = new("TreeHighlight");
        indicator.transform.SetParent(transform, false);
        highlight = indicator.AddComponent<LineRenderer>();
        highlight.loop = true;
        highlight.positionCount = 4;
        highlight.useWorldSpace = true;
        highlight.startWidth = highlight.endWidth = 0.065f;
        highlight.startColor = highlight.endColor = new Color(1f, 0.72f, 0.12f, 1f);
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            highlightMaterial = new Material(shader);
            highlight.sharedMaterial = highlightMaterial;
        }
        RefreshHighlightBounds();
        indicator.SetActive(false);
    }

    void RefreshHighlightBounds()
    {
        if (highlight == null) return;
        Bounds bounds = interactionCollider != null ? interactionCollider.bounds : new Bounds(transform.position, Vector3.one);
        float y = bounds.min.y + 0.06f;
        highlight.SetPosition(0, new(bounds.min.x, y, bounds.min.z));
        highlight.SetPosition(1, new(bounds.max.x, y, bounds.min.z));
        highlight.SetPosition(2, new(bounds.max.x, y, bounds.max.z));
        highlight.SetPosition(3, new(bounds.min.x, y, bounds.max.z));
    }

    public TreeSaveData Capture() => new() { id = treeId, state = state, durability = Durability, workDone = workDone, respawnDay = respawnDay, progress = progress?.Copy() };

    /// <summary>Mengembalikan durability, growth state, dan jadwal respawn satu pohon.</summary>
    public void Restore(TreeSaveData data)
    {
        if (data == null) return;
        debugHarvestDay = -1;
        treeId = data.id;
        progress = data.progress?.Copy() ?? TreeProgress.Create(definition, CurrentDay, true);
        progress.MigrateWild(definition);
        StopAllCoroutines();
        if (standingVisual != null) standingVisual.localRotation = standingRestRotation;
        if (highlight != null) highlight.gameObject.SetActive(false);
        if (woodChipParticles != null)
            woodChipParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        state = data.state;
        durability = Mathf.Max(0, data.durability);
        workDone = Mathf.Max(0, data.workDone);
        respawnDay = data.respawnDay;
        transitioning = echoing = false;
        echo = null;
        if (!terrainManaged && definition != null && definition.regrowAfterFelling && !definition.wildTree && state != TreeGrowthState.Standing)
        {
            if (respawnDay <= 0 || respawnDay == int.MaxValue)
                respawnDay = CurrentDay + minimumRespawnDays;
            HandleDayChanged();
        }
        ApplyStateVisual();
    }

    bool echoing;
    TreeSaveData echo;

    /// <summary>On a visit: what was done to a tree in the owner's game happens here too, with its shaking and falling.</summary>
    public static void Echo(TreeSaveData data)
    {
        if (data == null || string.IsNullOrEmpty(data.id)) return;
        foreach (WorldTree tree in Registry)
            if (tree != null && tree.treeId == data.id) { tree.EchoThis(data); return; }
        TerrainTreeManager.Echo(data);
    }

    void EchoThis(TreeSaveData data)
    {
        if (echoing) { if (data.state != TreeGrowthState.Standing) echo = data; return; }
        bool falls = data.state == TreeGrowthState.Standing && data.durability <= 0;
        if (state == TreeGrowthState.Standing && (falls || data.state == TreeGrowthState.Stump))
        {
            FarmActionEffects.Burst(FarmEffect.Axe, transform.position + Vector3.up * .6f, sound: true);
            workDone = FullWork;
            echo = falls ? null : data;
            echoing = true;
            StartCoroutine(FallToStumpRoutine());
            return;
        }
        if (falls) return;
        bool struck = data.state == TreeGrowthState.Depleted ? state == TreeGrowthState.Stump : data.state == state && data.workDone > workDone;
        Restore(data);
        if (!struck) return;
        FarmActionEffects.Burst(FarmEffect.Axe, transform.position + Vector3.up * (state == TreeGrowthState.Standing ? .6f : .3f), sound: true);
        if (state == TreeGrowthState.Standing && standingVisual != null) StartCoroutine(ShakeRoutine());
        else if (state == TreeGrowthState.Stump && stumpVisual != null) StartCoroutine(StumpJoltRoutine());
    }

    static int CurrentDay => TimeManager.Instance != null ? TimeManager.Instance.day : 1;

    public void InitializePlanted(string id, TreeDefinition profile)
    {
        debugHarvestDay = -1;
        treeId = id;
        definition = profile;
        woodItem = profile.woodItem;
        canRespawn = profile.wildTree;
        progress = TreeProgress.Create(profile, CurrentDay, false);
        // Planted stage prefabs are authored with their origin at ground level.
        if (standingVisual != null && standingVisual != transform &&
            profile.stages is { Length: > 0 } && profile.stages[0]?.model != null)
            standingVisual.localPosition = Vector3.zero;
        if (stumpVisual == null)
        {
            GameObject stump = profile.stumpModel != null
                ? Instantiate(profile.stumpModel, transform)
                : GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            if (profile.stumpModel == null)
            {
                stump.name = "Stump_Runtime";
                stump.transform.SetParent(transform, false);
                stump.transform.localPosition = Vector3.up * 0.25f;
                stump.transform.localScale = new Vector3(0.6f, 0.25f, 0.6f);
            }
            foreach (Collider collider in stump.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            stumpVisual = stump.transform;
            stumpBaseScale = stumpVisual.localScale;
        }
        shownStage = -2;
        ApplyStateVisual();
    }

    /// <summary>A tree that has sown itself on the farm: young, but big enough for the axe. Once felled and dug out it stays away.</summary>
    public void InitializeSelfSown(string id, TreeDefinition profile)
    {
        treeId = id;
        if (profile != null) definition = profile;
        if (definition == null) return;
        canRespawn = false;
        progress = TreeProgress.Create(definition, CurrentDay, false);
        progress.growth = Mathf.Ceil(definition.matureDays * .5f);
        shownStage = -2;
        ApplyStateVisual();
    }

    void AdvanceGrowth()
    {
        if (state != TreeGrowthState.Standing || definition == null) return;
        progress.Advance(definition, CurrentDay, WeatherSystem.Instance != null ? WeatherSystem.Instance.CurrentWeather : WeatherType.Sunny,
              FarmPlacement.Covered(transform.position), UnityEngine.Random.value,SampleCareSoil(transform.position,CurrentDay));
        ApplyStateVisual();
    }

    /// <summary>Skips fruit-tree stages and allows the resulting ripe fruit to be picked today.</summary>
    public bool DebugAdvanceFruitStage(bool harvestReady)
    {
        if (!PropertySite.DebugShortcutsEnabled || !isActiveAndEnabled || state != TreeGrowthState.Standing ||
            transitioning || definition == null || !definition.UsesFruitCare || progress == null)
            return false;
        if (FieldArea.TryGetAt(transform.position, out var field, out _, out _) && field.IsSoilLocked)
            return false;

        if (!progress.TryDebugAdvanceFruitStage(definition, harvestReady) &&
            (!harvestReady || progress.fruitStage != TreeFruitStage.Ready || CanHarvestFruitInSeason))
            return false;

        if (progress.fruitStage == TreeFruitStage.Ready)
            debugHarvestDay = CurrentDay;
        ApplyStateVisual();
        return true;
    }

    public bool WateredToday => progress != null && progress.wateredDay == CurrentDay;

    /// <summary>How fast the tree grows today, and what it is waiting for.</summary>
    public string GrowthText()
    {
        if (definition == null || progress == null || !definition.UsesFruitCare) return "";
        bool wet = WateredToday || FarmPlacement.Covered(transform.position) || WeatherSystem.Instance != null && WeatherSystem.IsRainWeather(WeatherSystem.Instance.CurrentWeather);
        float gain = TreeDefinition.GrowthPerDay(wet, progress.Care.FertilizerActive ? progress.Care.fertilizerLevel : 0, SampleSoilNow(transform.position));
        string speed = $" | Kecepatan +{Mathf.RoundToInt((gain - 1f) * 100f)}%";
        if (!progress.Mature(definition)) return $"Tumbuh {Mathf.FloorToInt(100f * progress.growth / definition.matureDays)}%{speed}";
        if ((definition.fruitSeasons & CropDataSO.GetSeasonForDay(CurrentDay)) == 0) return "Berbuah di " + definition.SeasonText;
        if (progress.DoneForSeason(definition)) return "Panen musim ini sudah selesai";
        return $"Panen sekitar {Mathf.Max(1, Mathf.CeilToInt(progress.ToHarvest(definition) / gain))} hari lagi{speed}";
    }
    string CareText() => $"Siram {progress.Care.WaterShare}% | Pupuk {progress.Care.FertilizerShare}% | Tanah {progress.Care.SoilShare}%";
    static int SampleSoilNow(Vector3 point) => FieldArea.TryGetAt(point, out var field, out int x, out int z)
        ? field.UsesFieldSoil ? field.SoilSnapshot.Fertility : field.TryGetSnapshot(x, z, out var tile) ? tile.SoilDurability : 0 : 0;

    public bool Water() { if (state != TreeGrowthState.Standing || progress == null) return false; progress.wateredDay = CurrentDay; return true; }

    /// <summary>The fruit tree that takes care given on this plot, any of its nine.</summary>
    public static bool TryFruitTreeOn(FieldArea field, int x, int z, out WorldTree target) =>
        TryFindFruitTree(field.GridToWorld(x, z), field.CellSize * .45f, out target) ||
        FarmPlacement.TryTree(field, x, z, out target) && target.definition != null && target.definition.UsesFruitCare && target.state == TreeGrowthState.Standing;

    public static bool WaterAt(Vector3 point, float radius)
    {
        foreach (WorldTree tree in Registry)
        {
            Vector3 delta = tree.transform.position - point;
            delta.y = 0;
            if (tree.state != TreeGrowthState.Standing || delta.sqrMagnitude > radius * radius || tree.progress == null) continue;
            tree.progress.wateredDay = CurrentDay;
            return true;
        }
        return false;
    }

    void Update()
    {
        if (definition == null || progress == null || state != TreeGrowthState.Standing) return;
        if (fruitInventory == null) fruitInventory = FindFirstObjectByType<Inventory>();
        // Many scene trees (e.g. 300+ beach palms): skip far ones before any component lookups.
        if (fruitInventory != null && (transform.position - fruitInventory.transform.position).sqrMagnitude > 144f) return;
        if (fruitInventory == null || (fruitInventory.GetComponent<PlayerController>()?.IsMovementLocked ?? false)) return;
        // The gathering controller owns the axe prompt and hit target while the axe is selected.
        if (fruitInventory.GetComponent<PlayerToolHotbar>()?.SelectedTool == PlayerToolType.Axe) return;
        // Pohon dalam farm mengikuti satu tile target hoe, bukan semua pohon dalam radius.
        bool inField = FieldArea.TryGetAt(transform.position, out _, out _, out _);
        FarmingTool farming = fruitInventory.GetComponent<FarmingTool>();
        if (inField)
        {
            if (farming == null || !farming.IsCurrentTileTarget(transform.position)) return;
        }
        else if (!PlayerInteractionTarget.Contains(fruitInventory.transform, transform)) return;
        if (IsHarvestHintAvailable)
        {
                WorldInteractionPrompt.Request(this, transform, definition.UsesFruitCare
                    ? $"{definition.fruitItem.itemName}\nBintang: {progress.Care.ShownStars}\nE: panen {definition.HarvestAmount(progress.Care.Stars)} buah\n{CareText()}"
                    : "E: panen " + definition.fruitItem.itemName, 1f, promptHeight);
            if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E))
                TryHarvestFruit(fruitInventory);
        }
        else if (HUDManager.DebugCluesEnabled)
            WorldInteractionPrompt.Request(this, transform,
                $"{definition.treeType}: {progress.growth:0.#}/{definition.matureDays} growth | HP {progress.health} | {progress.fruitStage}", 5f, promptHeight);
          else if (inField)
              WorldInteractionPrompt.Request(this, transform, definition.UsesFruitCare
                  ? $"{definition.fruitItem.itemName}\nBintang: {progress.Care.ShownStars}\n{GrowthText()}"+(progress.Care.days>0?$"\nPerkiraan hasil {definition.HarvestAmount(progress.Care.Stars)} buah\n{CareText()}":"")
                  : definition.treeType, 1f, promptHeight);
    }

    public bool TryHarvestFruit(Inventory inventory)
    {
        if (inventory == null || definition == null || definition.fruitItem == null || state != TreeGrowthState.Standing ||
            progress == null || progress.fruitStage != TreeFruitStage.Ready || !CanHarvestFruitInSeason) return false;
        int stars=definition.UsesFruitCare?progress.Care.Stars:0;
        int amount=definition.HarvestAmount(stars);
          if(definition.UsesFruitCare&&!progress.Care.mutationRollReady)
          {progress.Care.mutationRoll=UnityEngine.Random.value;progress.Care.mutationRollReady=true;}
        int mutated=definition.UsesFruitCare?HarvestRules.MutationAmount(stars,definition.fruitMutationChance,progress.Care.mutationRoll):0;
        if(mutated>0&&definition.mutationFruitItem==null){Debug.LogError("[TREE] Missing mutation item for "+definition.treeType);return false;}
        var output=new List<ItemStack>();
        output.Add(new ItemStack{item=definition.fruitItem,count=amount,qualityStars=stars});
        if(mutated>0)output.Add(new ItemStack{item=definition.mutationFruitItem,count=mutated,qualityStars=stars});
        if (!StaminaBalance.Can(inventory,"harvest") || !inventory.TryAddBatch(output)) return false;
        StaminaBalance.Spend(inventory,"harvest");
        debugHarvestDay = -1;
        progress.BeginNextFruit(definition);
        ApplyGrowthVisual();
        if(Application.isPlaying)
        {
            PlayerPickupNotification.ShowItem(inventory,definition.fruitItem,amount);
            if(mutated>0)PlayerPickupNotification.ShowItem(inventory,definition.mutationFruitItem,mutated);
            HarvestShow.Begin(mutated>0?definition.mutationFruitItem:definition.fruitItem,transform.position+Vector3.up*.6f,inventory.transform);
        }
        return Told();
    }

    void ApplyGrowthVisual()
    {
        if (definition == null || progress == null || standingVisual == null) return;
        int index = definition.StageIndex(progress.growth,progress.fruitStage);
        if(standingVisual!=transform)standingVisual.localScale=Vector3.Scale(matureVisualScale,definition.VisualScale(progress.growth,progress.fruitStage));
        if (index == shownStage) return;
        shownStage = index;
        if (stageModel != null) { stageModel.SetActive(false); Destroy(stageModel); }
        TreeStageVisual stage = index >= 0 ? definition.stages[index] : null;
        bool custom = stage?.model != null && standingVisual != transform;
        foreach (Renderer renderer in standingRenderers) if (renderer != null) renderer.enabled = !custom;
        if (standingVisual != transform)
            standingVisual.localScale = Vector3.Scale(matureVisualScale, definition.VisualScale(progress.growth,progress.fruitStage));
        if (custom)
        {
            stageModel = Instantiate(stage.model, standingVisual);
            stageModel.transform.localPosition = Vector3.zero;
            foreach (Collider collider in stageModel.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
    }

    public static List<TreeSaveData> CaptureAll()
    {
        List<TreeSaveData> result = new(Registry.Count);
        for (int i = 0; i < Registry.Count; i++)
            if (Registry[i] != null && !Registry[i].terrainManaged)
            {
                Registry[i].FinishPendingFall();
                result.Add(Registry[i].Capture());
            }
        return result;
    }

    /// <summary>Mencocokkan dan memulihkan seluruh pohon terdaftar dari save.</summary>
    public static void RestoreAll(List<TreeSaveData> data)
    {
        if (data == null) return;
        Dictionary<string, TreeSaveData> map = new();
        for (int i = 0; i < data.Count; i++) if (data[i] != null && !string.IsNullOrEmpty(data[i].id)) map[data[i].id] = data[i];
        for (int i = 0; i < Registry.Count; i++)
            if (Registry[i] != null && !Registry[i].terrainManaged &&
                map.TryGetValue(Registry[i].treeId, out TreeSaveData saved)) Registry[i].Restore(saved);
    }
}
