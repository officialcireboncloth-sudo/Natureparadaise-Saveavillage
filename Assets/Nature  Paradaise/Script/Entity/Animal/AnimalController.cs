using UnityEngine;
using TMPro;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Controller prototipe ternak untuk hunger, pemberian makan, produksi milk,
/// interaction range, dan sinkronisasi hasil dengan inventory player.
/// </summary>
public class AnimalController : MonoBehaviour
{
    static readonly System.Collections.Generic.List<AnimalController> Active = new();
    public static AnimalController CurrentCareAction { get; private set; }
    public AnimalGrowthSystem Growth => growth;
    public PlayerController CarePlayer => playerInv != null ? playerInv.GetComponent<PlayerController>() : null;
    public bool IsCareBusy => brushBusy || productCollectBusy;
    public bool IsBrushing => brushBusy;
    public float CareProgress => brushBusy ? brushProgress : productProgress;
    public float CareDuration => brushBusy ? Mathf.Max(.01f,brushActionDuration) : IsShearing ? ShearActionDuration :
        RequiresMilker ? Mathf.Max(.01f,milkingActionDuration) : Mathf.Max(.01f,productActionDuration);
    public float CareSecondsRemaining => Mathf.Max(0,CareDuration * (1-CareProgress));
    public string CareActionLabel => brushBusy ? "Menggosok Hewan..." : IsShearing ? "Mencukur Bulu..." :
        growth != null && growth.Type == AnimalType.Cow ? "Memerah Susu" : "Mengambil Produk";
    Coroutine careRoutine;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCareRegistry() { Active.Clear(); CurrentCareAction = null; }
    void OnEnable() => Active.Add(this);
    void OnDisable()
    {
        CancelCareAction(false);
        StopAllCoroutines();
        Active.Remove(this);
        if (playerInv != null)
        {
            var controller = playerInv.GetComponent<PlayerController>();
            if (brushBusy) controller?.SetBrushingAnimation(false);
            if (productCollectBusy && growth != null && growth.Type == AnimalType.Sheep)
                controller?.SetShearingAnimation(false);
            controller?.ReleaseMovementLock(this);
            playerInv.GetComponent<PlayerAnimalPush>()?.CancelIfTarget(growth);
        }
        brushLockedRoutine?.ReleaseCareLock(this);
        brushLockedRoutine=null;
        productLockedRoutine?.ReleaseCareLock(this);
        productLockedRoutine=null;
        brushBusy=false;
        brushProgress=0f;
        productProgress=0f;
        productCollectBusy=false;
    }

    [Header("Heart Care Items")]
    public ItemSO favoriteTreatItem;
    public ItemSO medicineItem;
    [Header("Growth System")]
    [SerializeField] AnimalGrowthSystem growth;
    [SerializeField] KeyCode petKey = KeyCode.R;
    [SerializeField] KeyCode interactKey = KeyCode.T;
    [SerializeField] KeyCode debugNextStageKey = KeyCode.F10;

    [Header("Hunger")]
    public float maxHunger = 100f;
    public float hunger = 0f;

    [Header("Feeding")]
    [Tooltip("Berapa Hunger yang diberikan oleh 1 Cabbage.")]
    public float cabbageHunger = 50f;

    [Header("Milk Production")]
    [Tooltip("Berapa detik sampai hewan menghasilkan susu.")]
    public float milkProductionTime = 5f;

    [Tooltip("Hunger yang dikonsumsi untuk menghasilkan 1 Milk.")]
    public float milkHungerCost = 25f;

    [Min(1), Tooltip("Jumlah produk yang masuk inventory sekali mengambil susu/produk non-wool.")]
    public int productAmount = 1;
    [Min(1), Tooltip("Jumlah Wool yang masuk inventory sekali mencukur domba.")]
    public int shearingAmount = 5;

    [Header("Interaction")]
    public float interactionRadius = 2f;
    [SerializeField, HideInInspector] float brushImpactDelay = 1.7f;
    [SerializeField, Range(.1f,2f)] float brushActionDuration = 2f;
    [SerializeField, Min(0f)] float brushStandPadding = 0.12f;
    [SerializeField, HideInInspector] float productImpactDelay = 1.1f;
    [SerializeField, Min(0f)] float productActionDuration = 2.2f;
    [SerializeField, Min(.1f)] float milkingActionDuration = 3f;
    [SerializeField, HideInInspector] float shearImpactDelay = 4.6f;
    [Tooltip("Durasi cukur dalam detik nyata; animasi berulang sampai proses selesai.")]
    [SerializeField, Range(5f,10f)] float shearActionDuration = 5f;
    public float ShearActionDuration => Mathf.Clamp(shearActionDuration,5f,10f);
    public bool IsShearing => productCollectBusy && growth != null && growth.Type == AnimalType.Sheep;
    public bool IsMachineMilking => productCollectBusy && RequiresMilker;

    [InspectorName("Use Held Care Item Key")]
    public KeyCode feedKey = KeyCode.F;
    public KeyCode milkKey = KeyCode.G;

    [Header("Inventory")]
    public Inventory playerInv;

    [InspectorName("Animal Feed Item")]
    [Tooltip("Pakan olahan dari Feed Maker; nama field legacy dipertahankan agar referensi scene lama tetap terbaca.")]
    public ItemSO cabbageItem;

    [Tooltip("ItemSO Milk.")]
    public ItemSO milkItem;

    [Header("Debug UI")]
    public TMP_Text hungerText;

    bool milkReady = false;
    float milkTimer = 0f;
    bool brushBusy;
    float brushProgress;
    float productProgress;
    float brushSideSign=1f;
    AnimalRoutine brushLockedRoutine;
    AnimalRoutine productLockedRoutine;
    SheepWoolVisual sheepWoolVisual;
    bool productCollectBusy;
    System.Func<KeyCode,bool> careKeyInput;
    System.Func<bool> milkerUseInput;

    ItemSO SelectedMedicine
    {
        get
        {
            InventoryHotbarUI hotbar = playerInv != null ? playerInv.GetComponent<InventoryHotbarUI>() : null;
            ItemSO selected = hotbar != null ? hotbar.SelectedItem : null;
            return selected != null && selected.IsAnimalMedicine ? selected : null;
        }
    }

    ItemSO SelectedItem => playerInv != null
        ? playerInv.GetComponent<InventoryHotbarUI>()?.SelectedItem
        : null;

    void Awake()
    {
        // Migrate scene/prefab instances that still serialize the former five-second action.
        brushActionDuration=Mathf.Clamp(brushActionDuration,.1f,2f);
        // P bentrok dengan Place Item pada save/prefab lama. R dipakai kontekstual untuk Rawat/Elus.
        if(petKey==KeyCode.P) petKey=KeyCode.R;
        // Scene prototipe lama pernah menghubungkan debug text Cow ke label milik NPCSeller.
        // Jangan menulis status hewan ke UI yang bukan child dari hewan ini.
        if (hungerText != null && !hungerText.transform.IsChildOf(transform))
            hungerText = null;
        ApplyCareDefaults();
        if (playerInv == null)
            playerInv = FindFirstObjectByType<Inventory>();
        if (growth == null)
            growth = GetComponent<AnimalGrowthSystem>();
    }

    public void ConfigureRuntime(
        Inventory inventory,
        ItemSO feedItem,
        ItemSO productItem,
        AnimalGrowthSystem growthSystem)
    {
        playerInv = inventory;
        cabbageItem = feedItem;
        milkItem = productItem;
        growth = growthSystem;
        ApplyCareDefaults();
        EnsureSheepWoolVisual();
    }

    public void ApplyCareDefaults()
    {
        if (growth == null) growth = GetComponent<AnimalGrowthSystem>();
        AnimalCareCatalog catalog = AnimalCareCatalog.Load();
        if (catalog == null) return;
        if(growth!=null && FeedTypes.Kind(cabbageItem)!=FeedTypes.ForAnimal(growth.Type))cabbageItem=catalog.FeedFor(growth.Type);
        if (favoriteTreatItem == null) favoriteTreatItem = catalog.treat;
        if (medicineItem == null) medicineItem = catalog.medicine;
        if(growth!=null&&!growth.ProducesProducts)milkItem=null;
        else if (milkItem == null && growth != null) milkItem = catalog.Product(growth.Type);
    }

    void Update()
    {
        if (growth == null) growth = GetComponent<AnimalGrowthSystem>();
        EnsureSheepWoolVisual();
        if(growth!=null&&growth.IsInIncubator)return;
        UpdateMilkProduction();
        UpdateDebugUI();
        if (playerInv == null)
            return;
        PlayerAnimalCarry animalCarry = playerInv.GetComponent<PlayerAnimalCarry>();
        if (animalCarry != null && animalCarry.IsCarrying(growth)) return;
        PlayerAnimalPush animalPush=playerInv.GetComponent<PlayerAnimalPush>();
        if(animalPush!=null && animalPush.HasAnimal)
        {
            if(animalPush.IsPushing(growth))
            {
                float pushDistance=Vector3.Distance(transform.position,playerInv.transform.position);
                WorldInteractionPrompt.RequestClean(this,transform,"WASD: Arah dorong | Lepas tombol: Selesai",pushDistance,1.75f);
            }
            return;
        }
        AnimalRoutine routine = GetComponent<AnimalRoutine>();
        bool housed = routine?.IsHoused ?? false;
        bool visitingThisHome = housed && BarnInterior.Current != null &&
                                BarnInterior.Current.home == routine?.Home;
        bool carryable = growth != null && growth.HasBeenBorn && AnimalGrowthProfileSO.IsBird(growth.Type);
        bool pushable = growth != null && growth.HasBeenBorn && !AnimalGrowthProfileSO.IsBird(growth.Type);
        // Model housed disembunyikan di world, tetapi saat player berada di interior
        // kandang yang benar semua jenis hewan harus bisa di-pet/feed/inspect.
        if (housed && !visitingThisHome) return;
        if (playerInv.GetComponent<PlayerController>()?.IsMovementLocked ?? false) return;
        if (WorldInteractionPrompt.IsSuppressed) return;

        float distance = Vector3.Distance(
            transform.position,
            playerInv.transform.position
        );

        // Player terlalu jauh dari hewan
        if (!PlayerInteractionTarget.ContainsPickup(playerInv.transform, transform, interactionRadius))
            return;
        // Hanya hewan terdekat menerima satu tombol interaksi, bukan seluruh kandang.
        foreach (AnimalController other in Active)
        {
            if (other == this || other == null) continue;
            float otherDistance = Vector3.Distance(other.transform.position, playerInv.transform.position);
            if (PlayerInteractionTarget.ContainsPickup(playerInv.transform, other.transform, other.interactionRadius) &&
                (otherDistance < distance || (Mathf.Approximately(otherDistance, distance) && other.GetInstanceID() < GetInstanceID()))) return;
        }

        string displayName=LocalizedAnimalName(growth);
        string interactionPrompt=displayName;
        if(CoopSession.IsGuest){GuestCare(displayName,distance);return;}
        bool milkSelected=RequiresMilker && HasMilkerSelected;
        List<string> actions=new();
        if(milkSelected) actions.Add($"F / {milkKey}: Perah susu");
        if(growth!=null && !growth.PetToday) actions.Add($"{petKey}: Gosok");
        if(growth!=null && growth.Type==AnimalType.Cow)
            actions.Add(growth.InteractedToday ? $"{interactKey}: Interaksi (✓ hari ini)" : $"{interactKey}: Interaksi harian");
        if (carryable && animalCarry != null && !animalCarry.HasAnimal)
            actions.Add("E: Angkat");
        else if(pushable) actions.Add("E lalu WASD: Dorong");
        if (IsProductReady && !milkSelected)
            actions.Add(growth!=null && growth.Type==AnimalType.Sheep
                ? (SelectedItem!=null && SelectedItem.equippedTool==PlayerToolType.Shears
                    ? $"{milkKey}: Cukur bulu (5 Wool)"
                    : "Pilih Shears untuk mencukur")
                : RequiresMilker
                    ? (HasMilkerSelected ? $"F / {milkKey}: Perah susu" : "Pilih Milker untuk memerah susu")
                    : $"{milkKey}: Ambil produk");
        else if(growth!=null && growth.Type==AnimalType.Sheep)
            actions.Add(growth.SheepShearingSummary);
        ItemSO selectedItem = SelectedItem;
        if (selectedItem != null && FeedTypes.Kind(selectedItem)!=FeedKind.None && growth != null && !growth.FedToday)
            actions.Add($"{feedKey}: Beri makan");
        else if (selectedItem != null && selectedItem == favoriteTreatItem && growth != null && growth.CanReceiveTreat)
            actions.Add($"{feedKey}: Beri treat");
        ItemSO selectedMedicine = SelectedMedicine;
        if (selectedMedicine != null && growth != null && growth.CanReceiveMedicine)
            actions.Add($"{feedKey}: Beri obat");
        actions.Add("I: Detail");
        if(milkSelected && !string.IsNullOrEmpty(ProductCollectionBlockReason))
            interactionPrompt+=" · "+ProductCollectionBlockReason;
        interactionPrompt+="\n"+string.Join("   ",actions);
        if(milkSelected)
            WorldInteractionPrompt.Request(this,transform,interactionPrompt,distance,1.75f,TakeMilk);
        else WorldInteractionPrompt.RequestClean(this,transform,interactionPrompt,distance,1.75f);

        HandleInput();
    }

    /// <summary>A guest may be kind to the host's animals; milk, wool, feed and moving them are the host's.</summary>
    void GuestCare(string displayName,float distance)
    {
        if(growth==null||!growth.HasBeenBorn||brushBusy)return;
        bool cow=growth.Type==AnimalType.Cow&&!growth.InteractedToday;
        if(growth.PetToday&&!cow)return;
        var actions=new List<string>();
        if(!growth.PetToday)actions.Add($"{petKey}: Gosok");
        if(cow)actions.Add($"{interactKey}: Interaksi harian");
        WorldInteractionPrompt.RequestClean(this,transform,displayName+"\n"+string.Join("   ",actions),distance,1.75f);
        if(!growth.PetToday&&PlayerInteractionTarget.PressPrompt(this,petKey))TryStartBrush();
        else if(cow&&PlayerInteractionTarget.PressPrompt(this,interactKey))
        {
            var controller=playerInv.GetComponent<PlayerController>();
            controller?.FaceTowardsInteraction(transform.position);
            controller?.PlayHandOverAnimation();
            growth.Interact();
        }
    }

    void HandleInput()
    {
        careKeyInput ??= key=>PlayerInteractionTarget.PressPrompt(this,key);
        milkerUseInput ??= ()=>playerInv.GetComponent<PlayerToolHotbar>()?.IsUsePressed(PlayerToolType.Milker,this)==true;
        HandleCareInput(careKeyInput,milkerUseInput);
    }

    // Keep item routing independent from the input device; keyboard, touch and QA use the same care commands.
    void HandleCareInput(System.Func<KeyCode,bool> pressed,System.Func<bool> useMilker)
    {
        PlayerAnimalCarry animalCarry = playerInv.GetComponent<PlayerAnimalCarry>();
        if (growth != null && growth.HasBeenBorn && AnimalGrowthProfileSO.IsBird(growth.Type) &&
            animalCarry != null && !animalCarry.HasAnimal &&
            pressed(KeyCode.E))
        {
            animalCarry.TryPickup(growth);
            return;
        }
        if(growth!=null && growth.HasBeenBorn && !AnimalGrowthProfileSO.IsBird(growth.Type) &&
           pressed(KeyCode.E))
        {
            PlayerAnimalPush animalPush=playerInv.GetComponent<PlayerAnimalPush>();
            if(animalPush==null) animalPush=playerInv.gameObject.AddComponent<PlayerAnimalPush>();
            animalPush.TryBeginPush(growth);
            return;
        }

        if (pressed(KeyCode.I))
        {
            AnimalCarePanel.Show(growth, null, playerInv);
            return;
        }

        if (growth != null && growth.Type == AnimalType.Cow &&
            pressed(interactKey))
        {
            PlayerController controller = playerInv.GetComponent<PlayerController>();
            controller?.FaceTowardsInteraction(transform.position);
            controller?.PlayHandOverAnimation();
            if (!growth.Interact())
                SaveLoadFeedback.Instance?.ShowMessage(
                    $"Interaksi dengan {growth.AnimalName} sudah dihitung hari ini. " +
                    $"{growth.CowDailyCareSummary}. Bisa dihitung lagi besok.");
            return;
        }
        // =========================
        // FEED CABBAGE
        // =========================

        // F belongs to the selected item. Testing the feed key unconditionally consumed
        // the same press before the selected Milker could handle it later in this method.
        ItemSO careItem=SelectedItem;
        bool usesCareItem=careItem!=null && (careItem.IsAnimalMedicine || careItem==favoriteTreatItem || FeedTypes.Kind(careItem)!=FeedKind.None);
        if (usesCareItem && pressed(feedKey))
        {
            ItemSO selected = SelectedItem;
            if (selected != null && selected.IsAnimalMedicine)
                TryGiveMedicine();
            else if (selected != null && selected == favoriteTreatItem)
                TryGiveTreat();
            else if (FeedTypes.Kind(selected)!=FeedKind.None)
                FeedCabbage();
        }

        // =========================
        // TAKE MILK
        // =========================

        if (pressed(milkKey) || RequiresMilker && HasMilkerSelected && useMilker())
        {
            TakeMilk();
        }

        if (!brushBusy && !productCollectBusy && growth != null && growth.HasBeenBorn && !growth.PetToday &&
            pressed(petKey))
            TryStartBrush();
        if (HUDManager.DebugCluesEnabled && pressed(debugNextStageKey))
            growth?.DebugAdvanceToNextStage();
    }

    public void FeedCabbage()
    {
        ApplyCareDefaults();
        if(playerInv==null)return;
        if(FeedTypes.Kind(SelectedItem)!=FeedKind.None && growth!=null && FeedTypes.Kind(SelectedItem)!=FeedTypes.ForAnimal(growth.Type))
        {GameplayInfoPanel.NotifyBesideTools(FeedTypes.WrongTypeMessage);return;}
        if (growth != null && (!growth.HasBeenBorn || growth.FedToday)) return;
        if (cabbageItem == null)
        {
            Debug.LogWarning(
                "[ANIMAL] Pakan sesuai spesies belum di-assign."
            );
            return;
        }

        int cabbageCount = playerInv.GetCount(cabbageItem);

        if (cabbageCount <= 0)
        {
            Debug.Log(
                "[ANIMAL] Tidak punya Cabbage untuk memberi makan."
            );
            return;
        }

        // Hapus 1 Cabbage dari inventory
        if (!StaminaBalance.Can(playerInv,"feed_animal") || !playerInv.Remove(cabbageItem, 1))
            return;

        StaminaBalance.Spend(playerInv,"feed_animal");
        // Tambahkan hunger
        hunger += cabbageHunger;

        // Clamp supaya tidak lebih dari max
        hunger = Mathf.Clamp(hunger, 0f, maxHunger);
        growth?.RegisterFeeding(cabbageHunger, AnimalFoodSource.HandFeed);
        playerInv.GetComponent<PlayerController>()?.PlayHandOverAnimation();
          var feedCollider=GetComponent<Collider>();
          Vector3 feedPoint=feedCollider!=null?feedCollider.ClosestPoint(feedCollider.bounds.center+transform.forward*(feedCollider.bounds.extents.magnitude+.3f))+transform.forward*.03f:transform.position+Vector3.up*.4f;
          FarmActionEffects.Handover(playerInv.GetComponent<PlayerController>(),transform,feedPoint);

        Debug.Log(
            $"[ANIMAL] Diberi makan {cabbageItem.itemName}. " +
            $"Hunger: {hunger}/{maxHunger}"
        );
    }

    void UpdateMilkProduction()
    {
        if (TimeManager.Instance != null && TimeManager.Instance.IsPaused) return;
        // Growth adalah sumber nutrisi utama, termasuk makanan dari grazing tanpa FeedCabbage.
        if (growth != null) hunger = growth.Fullness;
        if(growth!=null && growth.Type==AnimalType.Sheep)
        {
            growth.RefreshSheepWoolReadiness();
            return;
        }
        // Kalau susu sudah siap, jangan produksi lagi
        // sampai player mengambilnya.
        if (IsProductReady)
            return;

        // Hewan hanya memulai produksi setelah Adult dan kondisi hari ini ideal.
        if (growth != null && !growth.IsProductionEligible)
        {
            milkTimer = 0f;
            return;
        }

        // Tidak punya Hunger → tidak bisa menghasilkan susu
        if (hunger <= 0f)
        {
            milkTimer = 0f;
            return;
        }

        milkTimer += Time.deltaTime;

        if (milkTimer >= milkProductionTime)
        {
            milkTimer = 0f;

            // Konsumsi Hunger
            hunger -= milkHungerCost;
            hunger = Mathf.Max(hunger, 0f);

            // Susu siap diambil
            milkReady = true;
            growth?.SetProductReady(true);

            Debug.Log(
                $"[ANIMAL] Milk READY! " +
                $"Hunger: {hunger}/{maxHunger}"
            );
        }
    }

    float ProductStaminaCost => growth!=null && growth.Type==AnimalType.Sheep ? StaminaBalance.Current.Cost("shear_sheep") : growth==null || growth.Type==AnimalType.Cow ? StaminaBalance.Current.Cost("milk_cow") : 0f;
    bool RequiresMilker => growth!=null && (growth.Type==AnimalType.Cow || growth.Type==AnimalType.Goat);
    bool HasMilkerSelected => SelectedItem!=null && SelectedItem.equippedTool==PlayerToolType.Milker;
    float BrushStaminaCost => growth!=null && growth.Type==AnimalType.Cow ? StaminaBalance.Current.Cost("brush_cow") : 0f;
    bool CanCare(float cost) => playerInv==null || playerInv.GetComponent<PlayerStatusSystem>()==null || playerInv.GetComponent<PlayerStatusSystem>().CanSpendStamina(cost);
    void SpendCare(float cost) { playerInv?.GetComponent<PlayerStatusSystem>()?.TrySpendStamina(cost); }

    /// <summary>One explanation shared by the selected-tool prompt, touch action and animal detail panel.</summary>
    public string ProductCollectionBlockReason
    {
        get
        {
            if(RequiresMilker && !HasMilkerSelected) return "Pilih Milker di hotbar untuk memerah susu";
            if(growth!=null && growth.Type==AnimalType.Sheep && (SelectedItem==null || SelectedItem.equippedTool!=PlayerToolType.Shears)) return "Pilih Shears untuk mencukur domba";
            if(!IsProductReady) return RequiresMilker ? growth.MilkProductionBlockReason : "Produk belum siap";
            if(milkItem==null) return "Produk hewan belum tersedia";
            if(!CanCare(ProductStaminaCost)) return "Stamina tidak cukup";
            int amount=Mathf.Max(1,growth!=null&&growth.Type==AnimalType.Sheep?shearingAmount:productAmount);
            if(playerInv!=null && !playerInv.CanAdd(milkItem,amount,growth!=null?growth.ProductQualityLevel:1)) return "Tas penuh; kosongkan satu slot dulu";
            return string.Empty;
        }
    }

    public void TakeMilk()
    {
        if (IsCareBusy || CurrentCareAction != null || playerInv == null || GameplayPauseMenu.BlocksGameplayInput) return;
        string blocked=ProductCollectionBlockReason;
        if(!string.IsNullOrEmpty(blocked))
        {GameplayInfoPanel.NotifyBesideTools(blocked);return;}
        if(!InCareReach()){QueueCareApproach(TakeMilk);return;}
        productCollectBusy=true;
        productProgress=0;
        PlayerController controller=playerInv != null ? playerInv.GetComponent<PlayerController>() : null;
        controller?.AcquireMovementLock(this);
        bool shearing=growth != null && growth.Type==AnimalType.Sheep;
        if(shearing)
        {
            if(SelectedItem==null || SelectedItem.equippedTool!=PlayerToolType.Shears)
            {
                productCollectBusy=false;
                controller?.ReleaseMovementLock(this);
                SaveLoadFeedback.Instance?.ShowMessage("Pilih Shears di hotbar untuk mencukur domba.");
                return;
            }
            AnimalRoutine routine=growth.GetComponent<AnimalRoutine>();
            if(routine!=null && !routine.AcquireCareLock(this))
            {
                productCollectBusy=false;
                controller?.ReleaseMovementLock(this);
                SaveLoadFeedback.Instance?.ShowMessage("Domba sedang melakukan aktivitas lain. Coba lagi sebentar.");
                return;
            }
            productLockedRoutine=routine;
            AlignPlayerForBrush(controller,true);
            controller?.SetShearingAnimation(true);
        }
        else
        {
            AnimalRoutine routine = growth != null ? growth.GetComponent<AnimalRoutine>() : null;
            if(routine != null && !routine.AcquireCareLock(this))
            { productCollectBusy=false; controller?.ReleaseMovementLock(this); return; }
            productLockedRoutine=routine;
            AlignPlayerForBrush(controller,true);
            controller?.PlayMilkingAnimation();
        }
        CurrentCareAction=this;
        WorldInteractionPrompt.AcquireSuppression(this);
        careRoutine=StartCoroutine(CollectProductRoutine(controller,shearing));
    }

    void EnsureSheepWoolVisual()
    {
        if (growth == null || growth.Type != AnimalType.Sheep || sheepWoolVisual != null) return;
        sheepWoolVisual = GetComponent<SheepWoolVisual>();
        if (sheepWoolVisual == null) sheepWoolVisual = gameObject.AddComponent<SheepWoolVisual>();
    }

    static string LocalizedAnimalName(AnimalGrowthSystem animal)
    {
        if(animal==null) return "Hewan";
        string defaultName=animal.Type switch
        {
            AnimalType.Chicken=>"Ayam",
            AnimalType.Duck=>"Bebek",
            AnimalType.Goat=>"Kambing",
            AnimalType.Sheep=>"Domba",
            AnimalType.Cow=>"Sapi",
            _=>animal.Type.ToString()
        };
        return string.Equals(animal.AnimalName,animal.Type.ToString(),System.StringComparison.OrdinalIgnoreCase)
            ? defaultName
            : animal.AnimalName;
    }

    static string MoodLabel(float happiness) => happiness>=70f?"Senang":happiness>=35f?"Tenang":"Stres";

    IEnumerator CollectProductRoutine(PlayerController controller,bool shearing)
    {
        float duration=CareDuration;
        float elapsed=0;
        int lastStroke=-1;
        while(elapsed<duration)
        {
            if(TimeManager.Instance == null || !TimeManager.Instance.IsPaused)
            {
                elapsed+=Time.deltaTime;
                productProgress=Mathf.Clamp01(elapsed/duration);
                AlignPlayerForBrush(controller,false);
                bool milk=growth!=null&&(growth.Type==AnimalType.Cow||growth.Type==AnimalType.Goat);
                if(shearing && CareContact(controller,"Shear Sheep",elapsed,ref lastStroke))
                    FarmActionEffects.Burst(FarmEffect.Shear,CarePoint(controller,false),
                        controller!=null?controller.transform.forward:transform.forward,radius:.1f);
                // The vacuum feeds a sealed canister. Sound starts only after cup
                // attachment; open-bucket milk splashes would contradict this tool.
                if(milk && productProgress>=.36f && productProgress<=.72f && lastStroke<0)
                {
                    FarmActionEffects.PlaySound(FarmEffect.Milk,CarePoint(controller,true));
                    lastStroke=0;
                }
            }
            yield return null;
        }
        if(IsProductReady && milkItem!=null)
        {
            int quality=growth != null?growth.ProductQualityLevel:1;
            int amount=Mathf.Max(1,shearing? shearingAmount : productAmount);
            if(playerInv != null && CanCare(ProductStaminaCost) && playerInv.Add(milkItem,amount,quality))
            {
                SpendCare(ProductStaminaCost);
                milkReady=false;
                growth?.MarkProductCollected();
                sheepWoolVisual?.Refresh();
                PlayerPickupNotification.ShowItem(playerInv,milkItem,amount);

                milkTimer=0;
                if(!shearing && (growth==null || growth.Type==AnimalType.Cow || growth.Type==AnimalType.Goat))
                    FarmActionEffects.Burst(FarmEffect.MilkComplete,CarePoint(controller,true));
            }
            else SaveLoadFeedback.Instance?.ShowMessage("Inventory penuh; produk tetap tersimpan pada hewan");
        }
        FinishCareAction(controller);
    }

    void UpdateDebugUI()
    {
        // Animal information is now owned by the detail UI, including in debug mode.
        if(hungerText!=null) hungerText.gameObject.SetActive(false);
    }

    void Start()
    {
        if(playerInv != null && playerInv.GetComponent<AnimalInteractionHUD>() == null)
            playerInv.gameObject.AddComponent<AnimalInteractionHUD>();
        UpdateDebugUI();
    }

    IEnumerator BrushRoutine()
    {
        brushBusy=true; brushProgress=0;
        PlayerController controller=playerInv != null ? playerInv.GetComponent<PlayerController>() : null;
        controller?.AcquireMovementLock(this);
        AlignPlayerForBrush(controller,true); controller?.SetBrushingAnimation(true);
        float duration=Mathf.Max(.01f,brushActionDuration);
        float elapsed=0;
        int lastStroke=-1;
        while(elapsed<duration)
        {
            if(TimeManager.Instance == null || !TimeManager.Instance.IsPaused)
            {
                elapsed+=Time.deltaTime;
                brushProgress=Mathf.Clamp01(elapsed/duration);
                AlignPlayerForBrush(controller,false);
                if(CareContact(controller,"Brush Animal",elapsed,ref lastStroke))
                    FarmActionEffects.Burst(FarmEffect.Brush,CarePoint(controller,false),radius:.1f);
            }
            yield return null;
        }
        if(growth!=null && CanCare(BrushStaminaCost))
        {
            SpendCare(BrushStaminaCost);growth.Pet();
            FarmActionEffects.Burst(FarmEffect.BrushComplete,CarePoint(controller,false)+Vector3.up*.25f);
        }
        FinishCareAction(controller);
    }

    static bool CareContact(PlayerController controller,string state,float elapsed,ref int lastStroke)
    {
        var rig=controller!=null?controller.CharacterAnimator:null;
        int stroke;
        if(rig!=null&&rig.isActiveAndEnabled&&rig.runtimeAnimatorController!=null)
        {
            var info=rig.GetCurrentAnimatorStateInfo(0);
            if(!info.IsName(state))return false;
            stroke=Mathf.FloorToInt(info.normalizedTime-.35f);
        }
        else stroke=Mathf.FloorToInt((elapsed-.35f)/.5f);
        if(stroke<0||stroke<=lastStroke)return false;
        lastStroke=stroke;return true;
    }

    Vector3 CarePoint(PlayerController controller,bool milk)
    {
        var tools=controller!=null?controller.GetComponent<PlayerHeldTools>():null;
        if(milk&&tools!=null)return tools.WorkPoint(PlayerToolType.None)+Vector3.up*.015f;
        var collider=GetComponent<Collider>();
        Vector3 hand=tools!=null?tools.WorkPoint(PlayerToolType.None):transform.position+Vector3.up*.6f;
        if(collider==null)return hand;
        Vector3 outward=controller!=null?controller.transform.position-transform.position:transform.right;
        outward.y=0;outward=outward.sqrMagnitude>.001f?outward.normalized:transform.right;
        Vector3 observer=collider.bounds.center+outward*(collider.bounds.extents.magnitude+.3f);
        observer.y=Mathf.Clamp(hand.y,collider.bounds.min.y+.2f,collider.bounds.max.y-.04f);
        return collider.ClosestPoint(observer)+outward*.035f;
    }

    void FinishCareAction(PlayerController controller)
    {
        controller?.SetBrushingAnimation(false); controller?.SetShearingAnimation(false);
        controller?.ReleaseMovementLock(this);
        brushLockedRoutine?.ReleaseCareLock(this); brushLockedRoutine=null;
        productLockedRoutine?.ReleaseCareLock(this); productLockedRoutine=null;
        WorldInteractionPrompt.ReleaseSuppression(this);
        if(CurrentCareAction==this) CurrentCareAction=null;
        brushBusy=false; productCollectBusy=false; brushProgress=0; productProgress=0; careRoutine=null;
    }

    public void CancelCareAction(bool consumeInput = true)
    {
        if(!IsCareBusy && CurrentCareAction!=this) return;
        if(careRoutine!=null) StopCoroutine(careRoutine);
        var controller=playerInv != null ? playerInv.GetComponent<PlayerController>() : null;
        controller?.CancelAnimalCareAnimation();
        FinishCareAction(controller);
        if(consumeInput) GameplayInput.ConsumeCurrentFrame();
    }

    public static AnimalController FindContextTarget(Inventory inventory)
    {
        if(inventory==null) return null;
        if(CurrentCareAction != null && CurrentCareAction.playerInv==inventory) return CurrentCareAction;
        AnimalController best=null; float bestDistance=float.PositiveInfinity;
        foreach(var candidate in Active)
        {
            if(candidate==null || candidate.growth==null || !candidate.growth.HasBeenBorn || candidate.playerInv!=inventory) continue;
            var routine=candidate.GetComponent<AnimalRoutine>();
            if(routine != null && routine.IsHoused && (BarnInterior.Current==null || BarnInterior.Current.home!=routine.Home)) continue;
            if(!PlayerInteractionTarget.ContainsPickup(inventory.transform,candidate.transform,candidate.interactionRadius)) continue;
            float distance=(inventory.transform.position-candidate.transform.position).sqrMagnitude;
            if(distance<bestDistance || (Mathf.Approximately(distance,bestDistance) && best!=null && candidate.GetInstanceID()<best.GetInstanceID()))
            { best=candidate; bestDistance=distance; }
        }
        return best;
    }

    public bool TryStartBrush()
    {
        if (IsCareBusy || CurrentCareAction != null || playerInv == null || GameplayPauseMenu.BlocksGameplayInput || growth == null || !growth.HasBeenBorn || growth.PetToday) return false;
        if(!CanCare(BrushStaminaCost)) return false;
        if(!InCareReach())return QueueCareApproach(()=>TryStartBrush());
        AnimalRoutine routine=growth.GetComponent<AnimalRoutine>();
        if(routine!=null && !routine.AcquireCareLock(this)) return false;
        brushLockedRoutine=routine;
        CurrentCareAction=this;
        WorldInteractionPrompt.AcquireSuppression(this);
        careRoutine=StartCoroutine(BrushRoutine());
        return true;
    }

    Vector3 CareApproachPoint()
    {
        var side=transform.right;side.y=0;if(side.sqrMagnitude<.001f)side=Vector3.right;side.Normalize();
        float sign=Vector3.Dot(playerInv.transform.position-transform.position,side)>=0?1:-1;
        var shape=GetComponent<Collider>();float extent=.65f;
        if(shape!=null){var e=shape.bounds.extents;extent=Mathf.Abs(side.x)*e.x+Mathf.Abs(side.z)*e.z;}
        var character=playerInv.GetComponent<CharacterController>();
        return transform.position+side*(sign*(extent+(character!=null?character.radius:.35f)+brushStandPadding));
    }
    bool InCareReach()=>playerInv!=null&&PlayerToolApproach.InReach(playerInv.transform,CareApproachPoint(),.12f,transform);
    bool QueueCareApproach(System.Action action)
    {
        if(playerInv==null)return false;
        var routine=GetComponent<AnimalRoutine>()??gameObject.AddComponent<AnimalRoutine>();
        if(!routine.AcquireCareLock(this))return false;
        bool accepted=PlayerToolApproach.For(playerInv).Begin(this,CareApproachPoint,.12f,action,
            ()=>this!=null&&isActiveAndEnabled&&growth!=null&&growth.HasBeenBorn&&playerInv!=null,transform,true,
            ()=>{if(routine!=null)routine.ReleaseCareLock(this);});
        if(!accepted&&routine!=null)routine.ReleaseCareLock(this);return accepted;
    }

    void AlignPlayerForBrush(PlayerController controller,bool chooseSide)
    {
        if(controller==null) return;
        Transform player=controller.transform;
        Vector3 side=transform.right;
        side.y=0f;
        if(side.sqrMagnitude<0.001f) side=Vector3.right;
        side.Normalize();
        if(chooseSide)
            brushSideSign=Vector3.Dot(player.position-transform.position,side)>=0f?1f:-1f;

        float animalExtent=0.65f;
        Collider animalCollider=GetComponent<Collider>();
        if(animalCollider!=null)
        {
            Vector3 extents=animalCollider.bounds.extents;
            animalExtent=Mathf.Abs(side.x)*extents.x+Mathf.Abs(side.z)*extents.z;
        }
        CharacterController character=player.GetComponent<CharacterController>();
        float playerRadius=character!=null?character.radius:0.35f;
        Vector3 target=transform.position+side*(brushSideSign*(animalExtent+playerRadius+brushStandPadding));
        target.y=transform.position.y;
        if(AnimalWalkingPath.Ground(target,transform,player,out Vector3 grounded,true))
            target=grounded;
        else
            target.y=player.position.y;
        bool characterEnabled=character!=null && character.enabled;
        if(characterEnabled) character.enabled=false;
        player.position=target;
        if(characterEnabled) character.enabled=true;
        controller.FaceTowardsInteraction(transform.position);
    }

    bool IsProductReady => growth != null ? growth.HasProductReady : milkReady;

    public bool TryGiveTreat()
    {
        if (growth == null || !growth.CanReceiveTreat || favoriteTreatItem == null || playerInv == null ||
            !playerInv.Remove(favoriteTreatItem, 1)) return false;
        growth.GiveFavoriteTreat();
        playerInv.GetComponent<PlayerController>()?.PlayHandOverAnimation();
        SaveLoadFeedback.Instance?.ShowMessage($"{growth.AnimalName} menyukai treat ini");
        return true;
    }

    public bool TryGiveMedicine()
    {
        return TryAdministerMedicine(SelectedMedicine);
    }

    /// <summary>Dipakai panel kandang: pilih obat terendah yang cukup, atau stok terkuat jika semuanya terlalu lemah.</summary>
    public bool TryGiveBestMedicine()
    {
        if (growth == null || playerInv == null || !growth.CanReceiveMedicine) return false;
        int required = growth.IllnessStage == AnimalIllnessStage.Critical ? 3 :
            growth.IllnessStage == AnimalIllnessStage.Severe ? 2 : 1;
        AnimalCareCatalog catalog = AnimalCareCatalog.Load();
        if (catalog == null) return false;
        for (int i = required; i <= 3; i++)
        {
            ItemSO candidate = catalog.Medicine((AnimalMedicineLevel)i);
            if (candidate != null && playerInv.GetCount(candidate) > 0) return TryAdministerMedicine(candidate);
        }
        for (int i = required - 1; i >= 1; i--)
        {
            ItemSO candidate = catalog.Medicine((AnimalMedicineLevel)i);
            if (candidate != null && playerInv.GetCount(candidate) > 0) return TryAdministerMedicine(candidate);
        }
        return false;
    }

    void OnValidate()
    {
        if(petKey==KeyCode.P) petKey=KeyCode.R;
        brushActionDuration=Mathf.Clamp(brushActionDuration,.1f,2f);
        brushImpactDelay=Mathf.Clamp(brushImpactDelay,0f,brushActionDuration);
        brushStandPadding=Mathf.Max(0f,brushStandPadding);
        productImpactDelay=Mathf.Max(0f,productImpactDelay);
        productActionDuration=Mathf.Max(productImpactDelay,productActionDuration);
        shearImpactDelay=Mathf.Max(0f,shearImpactDelay);
        shearActionDuration=Mathf.Clamp(shearActionDuration,5f,10f);
    }

    bool TryAdministerMedicine(ItemSO item)
    {
        if (growth == null || playerInv == null) return false;
        if (!growth.CanReceiveMedicine)
        {
            SaveLoadFeedback.Instance?.ShowMessage($"{growth.AnimalName} tidak membutuhkan obat.");
            return false;
        }
        if (item == null || !item.IsAnimalMedicine || playerInv.GetCount(item) <= 0)
        {
            SaveLoadFeedback.Instance?.ShowMessage("Pilih Animal Medicine dari hotbar.");
            return false;
        }
        if (!playerInv.Remove(item, 1)) return false;
        AnimalMedicineResult result = growth.TreatWithMedicine(item.animalMedicineLevel);
        if (result == AnimalMedicineResult.Rejected)
        {
            playerInv.Add(item, 1);
            return false;
        }
        PlayMedicineAnimation();
        return true;
    }

    void PlayMedicineAnimation()
    {
        PlayerController controller = playerInv != null ? playerInv.GetComponent<PlayerController>() : null;
        if (controller != null)
        {
            controller.PlayHandOverAnimation();
            return;
        }
        Animator animator = playerInv != null ? playerInv.GetComponentInChildren<Animator>() : null;
        if (animator == null) return;
        string[] candidates = { "GiveMedicine", "UseItem", "UseTool" };
        for (int i = 0; i < candidates.Length; i++)
        {
            foreach (AnimatorControllerParameter parameter in animator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == candidates[i])
                {
                    animator.SetTrigger(candidates[i]);
                    return;
                }
        }
    }

    /// <summary>Reset timer legacy setelah load agar state runtime tidak bocor ke save yang dipulihkan.</summary>
    public void RestoreProduction(float savedFullness)
    {
        hunger = Mathf.Clamp(savedFullness, 0f, maxHunger);
        milkTimer = 0f;
        milkReady = false;
    }
}
