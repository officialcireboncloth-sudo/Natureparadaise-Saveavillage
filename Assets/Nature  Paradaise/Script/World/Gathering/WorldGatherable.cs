using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Jenis resource dunia beserta aturan interaksi tool yang sesuai.</summary>
public enum GatherableKind { Weed, Grass, Rock }

public enum GatherableRockSize { Unspecified, Small, Medium, Large }

[Serializable]
/// <summary>Mendefinisikan kandidat item, jumlah, dan probabilitas drop resource.</summary>
public sealed class GatherableDrop
{
    public ItemSO item;
    [Min(1)] public int minimumAmount = 1;
    [Min(1)] public int maximumAmount = 1;
    [Range(0f, 1f)] public float chance = 1f;
}

[Serializable]
/// <summary>Data persisten satu resource dunia untuk proses save dan load.</summary>
public sealed class GatherableSaveData
{
    public string id;
    public bool depleted;
    public int currentDurability;
    public int respawnDay;
}

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
/// <summary>
/// Mengelola weed, rumput, dan batu yang dapat dipanen, termasuk durability,
/// drop item, respawn berbasis hari, highlight target, dan persistensi.
/// </summary>
public sealed class WorldGatherable : MonoBehaviour
{
    static readonly List<WorldGatherable> Registry = new();
    public static IReadOnlyList<WorldGatherable> Active => Registry;

    [Header("Identity")]
    [SerializeField] string gatherableId = "gatherable-01";
    [SerializeField] GatherableKind kind = GatherableKind.Weed;
    [SerializeField] GatherableRockSize rockSize;

    [Header("Allowed Actions")]
    [SerializeField] bool canPullByHand = true;
    [SerializeField] bool canCutWithSickle = true;
    [SerializeField] bool canBreakWithHammer;
    [SerializeField, Min(1)] int minimumHammerLevel = 1;

    [Header("Durability")]
    [SerializeField, Min(1)] int maximumDurability = 1;
    [SerializeField, Min(1)] int hammerDamagePerHit = 1;

    [Header("Drops")]
    [SerializeField] List<GatherableDrop> drops = new();

    [Header("Respawn")]
    [SerializeField] bool canRespawn = true;
    [SerializeField, Min(1)] int minimumRespawnDays = 2;
    [SerializeField, Min(1)] int maximumRespawnDays = 4;

    [Header("Visual / Feedback Slots")]
    [SerializeField] Transform visualRoot;
    [SerializeField] Renderer[] targetRenderers;
    [SerializeField] Material[] crackMaterials;
    [SerializeField] AudioClip pullSound;
    [SerializeField] AudioClip cutSound;
    [SerializeField] AudioClip hammerSound;
    [SerializeField] ParticleSystem leafParticles;
    [SerializeField] ParticleSystem rockParticles;
    [SerializeField, Min(0f)] float promptHeight = 1.1f;

    Collider interactionCollider;
    LineRenderer highlight;
    int currentDurability;
    int respawnDay;
    bool depleted;

    [SerializeField] StaminaResourceSize staminaSize;
    // A rock of the wild island: size alone decides hammer level, blows, stamina and stones (ToolProgression.Rock…).
    bool sized;
    const int SizedWork = 120;
    int BlowOf(int hammerLevel) => sized
        ? Mathf.CeilToInt(SizedWork / (float)Mathf.Max(1, ToolProgression.RockHits(rockSize, hammerLevel)))
        : ToolProgression.HitDamage(hammerDamagePerHit, hammerLevel);
    public bool Sized => sized;

    // Fallen wood is chopped with the axe; litter is picked up. Both go straight into the bag and never come back by themselves.
    bool debris, choppable;
    public bool CanAxe => choppable && !depleted;
    public bool IsLitter => debris && !choppable;
    public void OnceOnly() => canRespawn = false;

    /// <summary>Makes fallen wood (for the axe) or litter (to pick up) of an inactive object with a collider and its model as a child.</summary>
    public static WorldGatherable CreateDebris(GameObject thing, string id, ItemSO gives, int amount, bool forAxe, Transform visual, float height)
    {
        var made = thing.AddComponent<WorldGatherable>();
        made.gatherableId = id;
        made.kind = GatherableKind.Weed;
        made.debris = true;
        made.choppable = forAxe;
        made.canPullByHand = !forAxe;
        made.canCutWithSickle = made.canBreakWithHammer = made.canRespawn = false;
        made.visualRoot = visual;
        made.promptHeight = height;
        if (gives != null) made.drops.Add(new GatherableDrop { item = gives, minimumAmount = amount, maximumAmount = amount, chance = 1f });
        return made;
    }

    /// <summary>The axe splits fallen wood with one blow.</summary>
    public bool Chop(PlayerGatheringTool player, Vector3 point)
    {
        if (!CanAxe) return false;
        FarmActionEffects.Burst(FarmEffect.Axe, point, sound: true);
        Deplete(player, false);
        return true;
    }

    /// <summary>Makes a breakable rock of an inactive object that has a collider and its model as the child "visual".</summary>
    public static WorldGatherable CreateRock(GameObject rock, string id, GatherableRockSize size, Transform visual, float height)
    {
        var made = rock.AddComponent<WorldGatherable>();
        made.gatherableId = id;
        made.kind = GatherableKind.Rock;
        made.rockSize = size;
        made.sized = true;
        made.canPullByHand = made.canCutWithSickle = false;
        made.canBreakWithHammer = true;
        made.minimumHammerLevel = ToolProgression.RockLevel(size);
        made.maximumDurability = SizedWork;
        made.visualRoot = visual;
        made.promptHeight = height;
        return made;
    }

    public float StaminaCostPerHit(int hammerLevel)
    {
        if (sized) return ToolProgression.RockStamina(rockSize);
        bool largeByDefault = kind == GatherableKind.Rock && rockSize != GatherableRockSize.Unspecified
            ? rockSize == GatherableRockSize.Large
            : maximumDurability > 1;
        bool large = staminaSize == StaminaResourceSize.Large ||
            staminaSize == StaminaResourceSize.Auto && largeByDefault;
        float durabilityConsumed = Mathf.Min(currentDurability, BlowOf(hammerLevel));
        return StaminaBalance.Current.Cost(large ? "break_large_rock" : "break_small_rock") *
            durabilityConsumed / Mathf.Max(1, maximumDurability);
    }

    public string Id => gatherableId;
    public GatherableKind Kind => kind;
    public bool IsAvailable => !depleted;
    public bool CanPull => kind != GatherableKind.Rock && !depleted && canPullByHand;
    public bool CanSickle => kind != GatherableKind.Rock && !depleted && canCutWithSickle;
    public bool CanHammer => !depleted && (kind == GatherableKind.Rock && rockSize != GatherableRockSize.Unspecified
        ? sized || rockSize == GatherableRockSize.Medium || rockSize == GatherableRockSize.Large
        : canBreakWithHammer);
    public GatherableRockSize RockSize => rockSize;
    public int Durability => currentDurability;
    public int HammerHitsRemaining(int hammerLevel) => Mathf.CeilToInt(currentDurability / (float)BlowOf(hammerLevel));
    public int MinimumHammerLevel => minimumHammerLevel;
    public float PromptHeight => promptHeight;

    /// <summary>
    /// Titik permukaan resource yang paling dekat dengan player. Interaksi memakai titik ini
    /// supaya prefab besar atau prefab dengan pivot yang tidak berada di tengah tetap dapat
    /// ditargetkan secara konsisten.
    /// </summary>
    public Vector3 GetInteractionPoint(Vector3 observerPosition)
    {
        if (interactionCollider != null && interactionCollider.enabled)
            return interactionCollider.ClosestPoint(observerPosition);
        return transform.position;
    }

    public void ConfigureRuntimeGrass(string id, ItemSO grassItem, bool byHand = false)
    {
        var balance=Resources.Load<WildGrassBalance>("Wild Grass Balance");
        gatherableId = id;
        kind = GatherableKind.Grass;
        canPullByHand = byHand;
        canCutWithSickle = true;
        canBreakWithHammer = false;
        maximumDurability = currentDurability = 1;
        canRespawn = true;
        minimumRespawnDays = 2;
        maximumRespawnDays = 4;
        drops.Clear();
        grassItem ??= LoadGrassItem();
        if (grassItem != null)
            drops.Add(new GatherableDrop { item = grassItem, minimumAmount = balance!=null?Mathf.Max(1,balance.minimumAmount):1,
                maximumAmount = balance!=null?Mathf.Max(balance.minimumAmount,balance.maximumAmount):1, chance = balance!=null?Mathf.Clamp01(balance.chance):1f });
        if(balance!=null)
        {
            maximumDurability=currentDurability=Mathf.Max(1,balance.durability);
            minimumRespawnDays=Mathf.Max(1,balance.minimumRespawnDays);
            maximumRespawnDays=Mathf.Max(minimumRespawnDays,balance.maximumRespawnDays);
        }
        ConfigureInteractionCollision();
    }

    void Awake()
    {
        interactionCollider = GetComponent<Collider>();
        ConfigureInteractionCollision();
        if (visualRoot == null) visualRoot = transform;
        if (targetRenderers == null || targetRenderers.Length == 0)
            targetRenderers = GetComponentsInChildren<Renderer>(true);
        if (string.IsNullOrWhiteSpace(gatherableId) || gatherableId == "gatherable-01")
        {
            Vector3 position = transform.position;
            gatherableId = FormattableString.Invariant(
                $"{gameObject.scene.name}:{kind}:{position.x:0.###}:{position.y:0.###}:{position.z:0.###}");
        }
        if (kind == GatherableKind.Grass) NormalizeGrassDrops();
        // Broken rocks come back after about a month (30-day seasons), not a few days.
        if (kind == GatherableKind.Rock) { minimumRespawnDays = Mathf.Max(minimumRespawnDays, 28); maximumRespawnDays = Mathf.Max(minimumRespawnDays, Mathf.Max(maximumRespawnDays, 31)); }
        currentDurability = Mathf.Max(1, maximumDurability);
    }

    void ConfigureInteractionCollision()
    {
        if(kind==GatherableKind.Rock||choppable)return;
        interactionCollider ??= GetComponent<Collider>();
        if(interactionCollider is MeshCollider mesh&&!mesh.convex)
        {
            // A simple trigger keeps legacy mesh-only grass targetable without convex mesh cooking.
            var box=gameObject.AddComponent<BoxCollider>();
            if(mesh.sharedMesh!=null){box.center=mesh.sharedMesh.bounds.center;box.size=mesh.sharedMesh.bounds.size;}
            interactionCollider=box;
        }
        foreach(var collider in GetComponentsInChildren<Collider>(true))
        {
            if(collider.GetComponentInParent<WorldGatherable>()!=this)continue;
            if(collider is MeshCollider visualMesh&&!visualMesh.convex)collider.enabled=false;
            else collider.isTrigger=true;
        }
    }

    void OnEnable()
    {
        if (!Registry.Contains(this)) Registry.Add(this);
        TimeManager.OnDay += HandleDayChanged;
    }

    void OnDisable()
    {
        Registry.Remove(this);
        TimeManager.OnDay -= HandleDayChanged;
    }

    /// <summary>Mengubah highlight target resource.</summary>
    public void SetHighlighted(bool value)
    {
        if (!IsAvailable && value) return;
        EnsureHighlight();
        if (highlight != null) highlight.gameObject.SetActive(value);
    }

    /// <summary>Mencoba mencabut resource dengan tangan sesuai aturan jenisnya.</summary>
    public bool Pull(PlayerGatheringTool player)
    {
        if (!CanPull) return false;
        PlayFeedback(pullSound, leafParticles);
        Deplete(player, true);
        return true;
    }

    /// <summary>Mencoba memotong resource menggunakan sickle.</summary>
    public bool Cut(PlayerGatheringTool player)
    {
        if (!CanSickle) return false;
        FarmActionEffects.Burst(FarmEffect.Sickle,transform.position+Vector3.up*.15f,
            player!=null?player.transform.forward:Vector3.forward,sound:cutSound==null);
        PlayFeedback(cutSound, leafParticles);
        Deplete(player, false);
        return true;
    }

    /// <summary>
    /// Memastikan rumput liar menghasilkan bahan Grass mentah. Animal Feed hanya dibuat
    /// setelah Grass diproses melalui Feed Maker.
    /// </summary>
    void NormalizeGrassDrops()
    {
        ItemSO grassItem = LoadGrassItem();
        if (grassItem == null) return;

        ItemSO animalFeed = AnimalCareCatalog.Load()?.fodder;
        bool hasGrass = false;
        for (int i = 0; i < drops.Count; i++)
        {
            GatherableDrop drop = drops[i];
            if (drop == null) continue;
            if (drop.item == animalFeed || drop.item != null && drop.item.itemId == "item.animal_feed")
                drop.item = grassItem;
            if (drop.item == grassItem || drop.item != null && drop.item.itemId == "item.grass")
                hasGrass = true;
        }

        if (!hasGrass)
            drops.Add(new GatherableDrop { item = grassItem, minimumAmount = 1, maximumAmount = 1, chance = 1f });
    }

    static ItemSO LoadGrassItem() => Resources.Load<ItemSO>("Items/Materials/Grass");

    /// <summary>Satu patch rumput habis dimakan; tidak membuat pickup bagi player.</summary>
    public bool TryGraze()
    {
        if (kind != GatherableKind.Grass || depleted) return false;
        Deplete(null, false, false);
        return true;
    }

    /// <summary>Menerapkan damage hammer jika jenis dan level tool valid.</summary>
    public bool Hammer(PlayerGatheringTool player, int hammerLevel)
    {
        if (!CanHammer || hammerLevel < minimumHammerLevel) return false;
        Vector3 impact=GetInteractionPoint(player!=null?player.transform.position+Vector3.up*.7f:transform.position+Vector3.up*.5f);
        int before = currentDurability;
        currentDurability = Mathf.Max(0, currentDurability - BlowOf(hammerLevel));
        FarmActionEffects.Burst(currentDurability==0?FarmEffect.HammerBreak:FarmEffect.Hammer,impact,
            player!=null?player.transform.forward:Vector3.forward,sound:hammerSound==null);
        PlayFeedback(hammerSound, rockParticles);
        ApplyCrackVisual();
        // A sized rock gives everything as it breaks; the others a stone for every bit knocked off, at any hammer level.
        if (sized) { if (currentDurability <= 0) GrantMiningHit(player, ToolProgression.RockStones(rockSize)); }
        else if (kind == GatherableKind.Rock) GrantMiningHit(player, Mathf.Max(1, (before - currentDurability) / Mathf.Max(1, hammerDamagePerHit)));
        if (currentDurability <= 0) Deplete(player, false, kind != GatherableKind.Rock);
        else Touched?.Invoke(this);
        return true;
    }

    // The configured primary reward. Ore replaces stone for ore nodes.
    void GrantMiningHit(PlayerGatheringTool player, int amount)
    {
        ItemSO reward = null;
        foreach (GatherableDrop drop in drops)
            if (drop != null && drop.item != null && drop.chance > 0f) { reward = drop.item; break; }
        reward ??= Resources.Load<ItemSO>("Items/Materials/Stone");
        if (reward == null) return;
        Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
        int added = 0;
        while (inventory != null && added < amount && inventory.Add(reward, 1)) added++;
        if (added > 0)
        {
            PlayerPickupNotification.ShowItem(inventory, reward, added);
            QuestEventHub.Publish(QuestObjectiveType.Collect, reward.name, added, reward);
        }
        if (added < amount)
        {
            SpawnLoosePickup(reward, amount - added, transform.position + Vector3.up * .35f);
            SaveLoadFeedback.Instance?.ShowMessage("Tas penuh: hasil tambang dijatuhkan di batu");
        }
    }

    void Deplete(PlayerGatheringTool player, bool offerFirstDropToHands, bool spawnDrops = true)
    {
        depleted = true;
        SetHighlighted(false);
        SetVisualActive(false);
        if (interactionCollider != null) interactionCollider.enabled = false;
        int today = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        respawnDay = canRespawn ? today + UnityEngine.Random.Range(minimumRespawnDays, Mathf.Max(minimumRespawnDays, maximumRespawnDays) + 1) : int.MaxValue;

        Touched?.Invoke(this);
        bool handsUsed = false;
        if (!spawnDrops) return;
        for (int i = 0; i < drops.Count; i++)
        {
            GatherableDrop drop = drops[i];
            if (drop == null || drop.item == null || UnityEngine.Random.value > drop.chance) continue;
            int amount = UnityEngine.Random.Range(Mathf.Max(1, drop.minimumAmount), Mathf.Max(drop.minimumAmount, drop.maximumAmount) + 1);
            if (offerFirstDropToHands && !debris && !handsUsed && player != null && player.TryCarry(drop.item, amount))
                handsUsed = true;
            else if (drop.item == AnimalCareCatalog.Load()?.fodder)
                PlacedWorldItem.Spawn(drop.item, amount, transform.position + Vector3.up * 0.35f, Quaternion.identity, false);
            else
            {
                // Straight into the bag with the pickup notification, like wood; only what does not fit is dropped.
                Inventory inventory = player != null ? player.GetComponent<Inventory>() : null;
                int added = 0;
                while (inventory != null && added < amount && inventory.Add(drop.item, 1)) added++;
                if (added > 0)
                {
                    PlayerPickupNotification.ShowItem(inventory, drop.item, added);
                    QuestEventHub.Publish(QuestObjectiveType.Collect, drop.item.name, added, drop.item);
                }
                if (added < amount)
                {
                    SpawnLoosePickup(drop.item, amount - added, transform.position + Vector3.up * 0.35f);
                    if (inventory != null) SaveLoadFeedback.Instance?.ShowMessage("Tas penuh, sisa hasil panen jatuh di tanah");
                }
            }
        }
    }

    /// <summary>The thing itself lies on the ground instead of the plain ball that only catches the player.</summary>
    static void ShowDropped(ItemSO item, Transform drop)
    {
        if (item.worldPrefab == null && !JunkModels.Has(item)) return; drop.GetComponent<MeshRenderer>().enabled = false;
        var holder = new GameObject("ItemVisual").transform; holder.SetParent(drop, false); HeldItemVisuals.NormalizeAnchor(holder); GameObject model = HeldItemVisuals.Create(item, holder, item.itemName); HarvestShow.FaceIfGrown(item, holder);
        float floor = Physics.Raycast(drop.position + Vector3.up * .1f, Vector3.down, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : drop.position.y - .19f, low = float.PositiveInfinity; foreach (Renderer part in model.GetComponentsInChildren<Renderer>()) if (part.enabled) low = Mathf.Min(low, part.bounds.min.y);
        if (!float.IsInfinity(low)) holder.position += Vector3.up * (floor - low);
    }

    /// <summary>Membuat pickup fisik sementara untuk drop resource.</summary>
    public static WorldItemPickup SpawnLoosePickup(ItemSO item, int amount, Vector3 position,
        int qualityStars = 0, float fishSizeCm = 0f, float fishWeightKg = 0f)
    {
        if (item == null || amount <= 0) return null;
        // Scatter offset can land uphill from the source tree. Keep the drop above terrain.
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.terrainData == null) continue;
            Vector3 local = position - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
            position.y = Mathf.Max(position.y, terrain.SampleHeight(position) + terrain.transform.position.y + 0.25f);
        }
        GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = $"Pickup_{item.itemName}";
        drop.transform.position = position;
        drop.transform.localScale = Vector3.one * 0.38f;
        WorldItemPickup pickup = drop.AddComponent<WorldItemPickup>();
        pickup.Initialize(item, amount, false, qualityStars, fishSizeCm, fishWeightKg);
        ShowDropped(item, drop.transform);
        return pickup;
    }

    void HandleDayChanged()
    {
        if (!depleted || !canRespawn || TimeManager.Instance == null || TimeManager.Instance.day < respawnDay) return;
        depleted = false;
        currentDurability = Mathf.Max(1, maximumDurability);
        SetVisualActive(true);
        if (interactionCollider != null) interactionCollider.enabled = true;
        ApplyCrackVisual();
    }

    void ApplyCrackVisual()
    {
        if (crackMaterials == null || crackMaterials.Length == 0 || targetRenderers == null) return;
        float damage = 1f - (float)currentDurability / Mathf.Max(1, maximumDurability);
        int index = Mathf.Clamp(Mathf.FloorToInt(damage * crackMaterials.Length), 0, crackMaterials.Length - 1);
        Material material = crackMaterials[index];
        if (material == null) return;
        for (int i = 0; i < targetRenderers.Length; i++)
            if (targetRenderers[i] != null) targetRenderers[i].sharedMaterial = material;
    }

    void SetVisualActive(bool value)
    {
        if (visualRoot != null && visualRoot != transform)
        {
            visualRoot.gameObject.SetActive(value);
            return;
        }

        if (targetRenderers == null) return;
        for (int i = 0; i < targetRenderers.Length; i++)
            if (targetRenderers[i] != null) targetRenderers[i].enabled = value;
    }

    void PlayFeedback(AudioClip clip, ParticleSystem particles)
    {
        if (clip != null) GameAudio.PlayClipAtPoint(clip, transform.position, GameAudioBus.Main);
        if (particles != null) particles.Play();
    }

    void EnsureHighlight()
    {
        if (highlight != null) return;
        GameObject indicator = new("GatherHighlight");
        indicator.transform.SetParent(transform, false);
        highlight = indicator.AddComponent<LineRenderer>();
        highlight.loop = true;
        highlight.positionCount = 4;
        highlight.useWorldSpace = true;
        highlight.startWidth = highlight.endWidth = 0.055f;
        highlight.startColor = highlight.endColor = new Color(1f, 0.86f, 0.15f, 1f);
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) highlight.material = new Material(shader);
        Bounds bounds = interactionCollider != null ? interactionCollider.bounds : new Bounds(transform.position, Vector3.one);
        float y = bounds.min.y + 0.06f;
        highlight.SetPosition(0, new Vector3(bounds.min.x, y, bounds.min.z));
        highlight.SetPosition(1, new Vector3(bounds.max.x, y, bounds.min.z));
        highlight.SetPosition(2, new Vector3(bounds.max.x, y, bounds.max.z));
        highlight.SetPosition(3, new Vector3(bounds.min.x, y, bounds.max.z));
        indicator.SetActive(false);
    }

    public GatherableSaveData Capture() => new() { id = gatherableId, depleted = depleted, currentDurability = currentDurability, respawnDay = respawnDay };

    /// <summary>Mengembalikan state depletion, durability, dan respawn resource.</summary>
    public void Restore(GatherableSaveData data)
    {
        if (data == null) return;
        depleted = data.depleted;
        currentDurability = Mathf.Clamp(data.currentDurability, 0, Mathf.Max(1, maximumDurability));
        respawnDay = data.respawnDay;
        SetVisualActive(!depleted);
        if (interactionCollider != null) interactionCollider.enabled = !depleted;
        ApplyCrackVisual();
    }

    /// <summary>Someone worked on this one here, or an animal ate it.</summary>
    public static event Action<WorldGatherable> Touched;

    /// <summary>On a visit: struck, broken or cut in the owner's game, so here too.</summary>
    public static void Echo(GatherableSaveData data)
    {
        foreach (WorldGatherable one in Registry)
        {
            if (one == null || one.gatherableId != data.id) continue;
            bool gone = !one.depleted && data.depleted, struck = !data.depleted && data.currentDurability < one.currentDurability;
            Vector3 at = one.interactionCollider != null ? one.interactionCollider.bounds.center : one.transform.position + Vector3.up * .3f;
            one.Restore(data);
            if (one.kind == GatherableKind.Rock) { if (gone || struck) FarmActionEffects.Burst(gone ? FarmEffect.HammerBreak : FarmEffect.Hammer, at, sound: true); }
            else if (gone) FarmActionEffects.Burst(FarmEffect.Sickle, at, sound: true);
            return;
        }
    }

    public static List<GatherableSaveData> CaptureAll()
    {
        List<GatherableSaveData> data = new(Registry.Count);
        for (int i = 0; i < Registry.Count; i++) if (Registry[i] != null) data.Add(Registry[i].Capture());
        return data;
    }

    /// <summary>Memulihkan seluruh gatherable terdaftar dari save.</summary>
    public static void RestoreAll(List<GatherableSaveData> data)
    {
        if (data == null) return;
        Dictionary<string, GatherableSaveData> map = new();
        for (int i = 0; i < data.Count; i++) if (data[i] != null && !string.IsNullOrEmpty(data[i].id)) map[data[i].id] = data[i];
        for (int i = 0; i < Registry.Count; i++)
            if (Registry[i] != null && map.TryGetValue(Registry[i].gatherableId, out GatherableSaveData saved)) Registry[i].Restore(saved);
    }
}
