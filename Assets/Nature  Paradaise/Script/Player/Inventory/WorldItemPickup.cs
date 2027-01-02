using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public sealed class LoosePickupSaveData
{
    public string id,itemId,assetName,itemName;
    public int amount,qualityStars;
    public float fishSizeCm,fishWeightKg;
    public Vector3 position;
}

[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
/// <summary>
/// Trigger pickup yang memindahkan stack world ke inventory, menampilkan prompt lokal,
/// dan membuat outline ringan yang mengikuti bentuk mesh item.
/// </summary>
public sealed class WorldItemPickup : MonoBehaviour
{
    const int HintCircleSegments = 32;
    const int HintArcSegments = 10;

    [SerializeField] ItemSO item;
    [SerializeField,HideInInspector] bool persistLoosePickup;
    [SerializeField,HideInInspector] string pickupId;
    [SerializeField, Min(1)] int amount = 1;
    [SerializeField, Range(0, 4)] int qualityStars;
    [SerializeField, Min(0f)] float fishSizeCm;
    public int QualityStars { get => qualityStars; set => qualityStars = Mathf.Clamp(value, 0, 4); }
    public float FishSizeCm { get => fishSizeCm; set => fishSizeCm = Mathf.Max(0f, value); }
    [SerializeField, Min(0f)] float fishWeightKg;
    public float FishWeightKg { get => fishWeightKg; set => fishWeightKg = Mathf.Max(0f,value); }
    [SerializeField] bool autoPickup;
    [SerializeField] KeyCode pickupKey = KeyCode.E;
    [SerializeField, Min(0.1f)] float pickupRadius = 2.5f;
    [SerializeField, Min(0f)] float promptHeight = 0.75f;

    [Header("Pickup Animation Timing")]
    [SerializeField, Min(0f), Tooltip("Saat tangan mencapai item dan item masuk inventory.")]
    float pickupImpactDelay = 0.72f;
    [SerializeField, Min(0f), Tooltip("Player tetap terkunci sampai animasi pickup selesai.")]
    float pickupActionDuration = 1.45f;

    [Header("Subtle Pickup Hint")]
    [Tooltip("Menampilkan penanda halus di bawah item yang dapat diambil.")]
    [SerializeField] bool showPickupHint = true;
    [Tooltip("Opsional. Isi dengan prefab visual custom; jika kosong, sistem membuat ring tipis otomatis.")]
    [SerializeField] GameObject pickupHintPrefab;
    [SerializeField] Color idleHintColor = new(0.72f, 0.95f, 0.9f, 0.52f);
    [SerializeField] Color nearbyHintColor = new(0.82f, 1f, 0.92f, 0.9f);
    [SerializeField, Min(0.05f)] float hintRadius = 0.48f;
    [SerializeField, Min(0.005f)] float hintWidth = 0.045f;
    [SerializeField, Range(0f, 0.15f)] float hintPulseAmount = 0.055f;
    [SerializeField, Min(0f)] float hintPulseSpeed = 1.25f;
    [Tooltip("Kecepatan arc dekoratif mengitari item. Arc bergerak lebih cepat saat player mendekat.")]
    [SerializeField, Min(0f)] float accentRotationSpeed = 24f;
    [Tooltip("Ketebalan outline yang mengikuti bentuk mesh item.")]
    [SerializeField, Range(0.002f, 0.08f)] float shapeOutlineWidth = 0.025f;

    Inventory nearbyInventory;
    Inventory playerCandidate;
    PlayerController pickupMovement;
    bool pickupInProgress;
    System.Action onCollected;
    static readonly List<WorldItemPickup> Active = new();
    public static IReadOnlyList<WorldItemPickup> ActivePickups => Active;
    public bool IsPickupAvailable => isActiveAndEnabled && item != null && amount > 0 && !pickupInProgress;
    public bool IsCollectibleHintAvailable => showPickupHint && IsPickupAvailable;
    public Transform VisualAnchor => destroyTarget != null ? destroyTarget.transform : transform;
    Renderer clueRenderer;
    Bounds ClueBounds
    {
        get
        {
            if (clueRenderer == null) clueRenderer = VisualAnchor.GetComponentInChildren<Renderer>();
            return clueRenderer != null ? clueRenderer.bounds : new Bounds(VisualAnchor.position, Vector3.one * .25f);
        }
    }
    public Vector3 CollectibleHintPosition => ClueBounds.center;
    public Vector3 IndicatorGroundPosition { get { Bounds b = ClueBounds; return new Vector3(b.center.x, b.min.y + .035f, b.center.z); } }
    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
        if (pickupHintPrefab == null) RebuildPickupHint();
    }
    void OnDisable()
    {
        Active.Remove(this);
        pickupMovement?.ReleaseMovementLock(this);
        pickupMovement = null;
        pickupInProgress = false;
    }
    GameObject destroyTarget;
    Transform hintRoot;
    Transform hintAccentRoot;
    LineRenderer hintLine;
    LineRenderer hintAccentLine;
    readonly List<Renderer> shapeOutlineRenderers = new();
    readonly List<GameObject> shapeOutlineObjects = new();
    MaterialPropertyBlock outlineProperties;

    static Material sharedHintMaterial;
    static Material sharedShapeOutlineMaterial;
    static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    static readonly int OutlineWidthId = Shader.PropertyToID("_OutlineWidth");

    void Awake()
    {
        // MaterialPropertyBlock membungkus resource native Unity sehingga wajib dibuat
        // setelah MonoBehaviour selesai dikonstruksi, bukan pada field initializer.
        outlineProperties = new MaterialPropertyBlock();
        GetComponent<Collider>().isTrigger = true;
    }

    void Start()
    {
        EnsurePickupHint();
    }

    /// <summary>Mengisi stack pickup runtime. Jika onCollected disediakan, sumber pickup menyimpan statusnya.</summary>
    public void Initialize(ItemSO itemData, int itemAmount = 1, bool pickUpAutomatically = false,
        int itemQualityStars = 0, float itemFishSizeCm = 0f, float itemFishWeightKg = 0f,
        System.Action onCollected = null)
    {
        item = itemData;
        amount = Mathf.Max(1, itemAmount);
        autoPickup = pickUpAutomatically;
        QualityStars = itemQualityStars;
        FishSizeCm = itemFishSizeCm;
        FishWeightKg = itemFishWeightKg;
        this.onCollected = onCollected;
        SwimmingCatch.Begin(this, itemData);
        persistLoosePickup = onCollected == null && GetComponentInParent<PlacedWorldItem>() == null;
        if(persistLoosePickup && string.IsNullOrEmpty(pickupId))pickupId=System.Guid.NewGuid().ToString("N");
    }

    /// <summary>Runtime resource drops are saved separately; placed items already own their child pickup.</summary>
    public static List<LoosePickupSaveData> CaptureLoose()
    {
        var result=new List<LoosePickupSaveData>();
        foreach(var pickup in Active)
            if(pickup!=null && pickup.persistLoosePickup && pickup.item!=null && pickup.GetComponentInParent<PlacedWorldItem>()==null)
                result.Add(new LoosePickupSaveData{id=pickup.pickupId,itemId=pickup.item.Id,assetName=pickup.item.name,itemName=pickup.item.itemName,
                    amount=pickup.amount,qualityStars=pickup.qualityStars,fishSizeCm=pickup.fishSizeCm,fishWeightKg=pickup.fishWeightKg,position=pickup.TryGetComponent(out SwimmingCatch fish)?fish.Home:pickup.transform.position});
        return result;
    }

    /// <summary>On a visit: something fell or was moved in the owner's game.</summary>
    public static WorldItemPickup Echo(LoosePickupSaveData saved)
    {
        if(saved==null)return null;
        foreach(var one in Active)
            if(one!=null && one.persistLoosePickup && one.pickupId==saved.id && one.amount==saved.amount){if(!one.TryGetComponent(out SwimmingCatch fish)||!fish.Swims)one.VisualAnchor.position=saved.position;return null;}
        EchoGone(saved.id);
        var pickup=WorldGatherable.SpawnLoosePickup(ItemCatalog.Resolve(saved.itemId,saved.assetName,saved.itemName),saved.amount,saved.position,saved.qualityStars,saved.fishSizeCm,saved.fishWeightKg);
        if(pickup!=null)pickup.pickupId=saved.id;
        return pickup;
    }

    public static void EchoGone(string id)
    {
        for(int i=Active.Count-1;i>=0;i--)
        {
            var one=Active[i];
            if(one==null || !one.persistLoosePickup || one.pickupId!=id)continue;
            one.gameObject.SetActive(false);Object.Destroy(one.gameObject);
            return;
        }
    }

    /// <summary>Replaces only saved runtime drops, preserving legacy saves without this section and avoiding duplicate pickup roots.</summary>
    public static void RestoreLoose(List<LoosePickupSaveData> data)
    {
        if(data==null)return;
        foreach(var pickup in Active.ToArray())
            if(pickup!=null && pickup.persistLoosePickup && pickup.GetComponentInParent<PlacedWorldItem>()==null)
            {pickup.gameObject.SetActive(false);Object.Destroy(pickup.gameObject);}
        foreach(var saved in data)
        {
            if(saved==null)continue;
            var resolved=ItemCatalog.Resolve(saved.itemId,saved.assetName,saved.itemName);
            var pickup=WorldGatherable.SpawnLoosePickup(resolved,saved.amount,saved.position,saved.qualityStars,saved.fishSizeCm,saved.fishWeightKg);
            if(pickup!=null)pickup.pickupId=saved.id;
        }
    }

    /// <summary>Another picture stands for the thing now; marks and prompts follow it.</summary>
    public void ShownBy(Renderer picture) => clueRenderer = picture;

    /// <summary>Menentukan root yang ikut dihapus ketika trigger pickup berada pada child.</summary>
    public void SetDestroyTarget(GameObject target)
    {
        destroyTarget = target;
        clueRenderer = null;
        RebuildPickupHint();
    }

    void Update()
    {
        if (pickupInProgress) return;
        if (playerCandidate == null) playerCandidate = FindFirstObjectByType<Inventory>();
        Transform target = destroyTarget != null ? destroyTarget.transform : transform;
        nearbyInventory = playerCandidate != null && PlayerInteractionTarget.ContainsPickup(playerCandidate.transform, target, pickupRadius)
            ? playerCandidate : null;
        UpdatePickupHint();

        if (nearbyInventory == null)
            return;
        float ownDistance = (transform.position - nearbyInventory.transform.position).sqrMagnitude;
        foreach (WorldItemPickup other in Active)
        {
            if (other == null || other == this || other.amount <= 0 || other.item == null) continue;
            Transform otherTarget = other.destroyTarget != null ? other.destroyTarget.transform : other.transform;
            if (!PlayerInteractionTarget.ContainsPickup(nearbyInventory.transform, otherTarget, other.pickupRadius)) continue;
            float otherDistance = (other.transform.position - nearbyInventory.transform.position).sqrMagnitude;
            if (otherDistance < ownDistance || (Mathf.Approximately(otherDistance, ownDistance) && other.GetInstanceID() < GetInstanceID())) return;
        }
        if (autoPickup) { TryPickup(); return; }

        float distance = Vector3.Distance(nearbyInventory.transform.position, transform.position);
        WorldInteractionPrompt.Request(
            this,
            transform,
            $"{pickupKey}: ambil {item?.itemName ?? "barang"}",
            distance,
            promptHeight
        );

        if (PlayerInteractionTarget.PressPrompt(this, pickupKey))
            TryPickup();
    }

    void OnTriggerEnter(Collider other)
    {
        Inventory inventory = other.GetComponentInParent<Inventory>();
        if (inventory == null)
            return;

        playerCandidate = inventory;
    }

    void OnTriggerExit(Collider other)
    {
        Inventory inventory = other.GetComponentInParent<Inventory>();
        if (inventory == nearbyInventory)
            nearbyInventory = null;
    }

    // Bisa dipanggil tombol interaksi mobile/raycast.
    /// <summary>Memindahkan seluruh stack ke inventory lalu menghapus representasi world jika berhasil.</summary>
    public bool TryPickup()
    {
        if (pickupInProgress || nearbyInventory == null || item == null || amount <= 0)
            return false;
        if (!PlayerInteractionTarget.ContainsPickup(nearbyInventory.transform, destroyTarget != null ? destroyTarget.transform : transform, pickupRadius)) return false;

        pickupMovement = nearbyInventory.GetComponent<PlayerController>();
        pickupMovement?.AcquireMovementLock(this);
        pickupMovement?.PlayPickupAnimation();
        pickupInProgress = true;
        StartCoroutine(PickupRoutine(nearbyInventory,item,amount,QualityStars,FishSizeCm,FishWeightKg));
        return true;
    }

    IEnumerator PickupRoutine(Inventory targetInventory, ItemSO pendingItem, int pendingAmount,
        int pendingQuality, float pendingFishSize, float pendingFishWeight)
    {
        if (pickupImpactDelay > 0f) yield return new WaitForSeconds(pickupImpactDelay);

        if (targetInventory == null ||
            !targetInventory.Add(pendingItem,pendingAmount,pendingQuality,pendingFishSize,pendingFishWeight))
        {
            SaveLoadFeedback.Instance?.ShowMessage("Inventory penuh");
            FinishPickupLock();
            yield break;
        }

        amount = 0;
        onCollected?.Invoke();
        PlayerPickupNotification.ShowItem(targetInventory, pendingItem, pendingAmount);
        QuestEventHub.Publish(QuestObjectiveType.Collect, pendingItem.name, pendingAmount, pendingItem);
        HideCollectedVisual();

        float remaining = Mathf.Max(0f, pickupActionDuration - pickupImpactDelay);
        if (remaining > 0f) yield return new WaitForSeconds(remaining);
        FinishPickupLock();
        Destroy(destroyTarget != null ? destroyTarget : gameObject);
    }

    void HideCollectedVisual()
    {
        GameObject root = destroyTarget != null ? destroyTarget : gameObject;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            renderer.enabled = false;
        foreach (Collider pickupCollider in root.GetComponentsInChildren<Collider>(true))
            pickupCollider.enabled = false;
    }

    void FinishPickupLock()
    {
        pickupMovement?.ReleaseMovementLock(this);
        pickupMovement = null;
        pickupInProgress = false;
    }

    /// <summary>
    /// Membuat ring sederhana jika artist belum memasang prefab hint custom.
    /// Visual dibuat sebagai child agar selalu mengikuti item tanpa mengubah fisika item.
    /// </summary>
    void EnsurePickupHint()
    {
        // Shared nearby sparkles and the single selected-target ring replace automatic mesh outlines.
        // A deliberately assigned artist prefab remains supported.
        if (!showPickupHint || pickupHintPrefab == null || hintRoot != null)
            return;

        Transform visualOwner = destroyTarget != null ? destroyTarget.transform : transform;
        Bounds visualBounds = FindVisualBounds(visualOwner);

        GameObject rootObject = new("PickupHint_Subtle");
        hintRoot = rootObject.transform;
        hintRoot.SetParent(visualOwner, false);
        hintRoot.localPosition = visualOwner.InverseTransformPoint(
            new Vector3(visualBounds.center.x, visualBounds.min.y + 0.065f, visualBounds.center.z)
        );

        if (pickupHintPrefab != null)
        {
            Instantiate(pickupHintPrefab, hintRoot, false);
            return;
        }

        hintLine = rootObject.AddComponent<LineRenderer>();
        hintLine.loop = true;
        hintLine.useWorldSpace = false;
        hintLine.positionCount = HintCircleSegments;
        hintLine.widthMultiplier = hintWidth;
        hintLine.numCornerVertices = 2;
        hintLine.numCapVertices = 2;
        // View alignment menjaga ketebalan ring tetap terbaca dari kamera top-down.
        hintLine.alignment = LineAlignment.View;
        hintLine.textureMode = LineTextureMode.Stretch;
        hintLine.sharedMaterial = GetSharedHintMaterial();
        hintLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hintLine.receiveShadows = false;
        hintLine.sortingOrder = 20;

        GameObject accentObject = new("PickupHint_NearbyAccent");
        hintAccentRoot = accentObject.transform;
        hintAccentRoot.SetParent(hintRoot, false);
        hintAccentLine = accentObject.AddComponent<LineRenderer>();
        hintAccentLine.loop = false;
        hintAccentLine.useWorldSpace = false;
        hintAccentLine.positionCount = HintArcSegments;
        hintAccentLine.widthMultiplier = hintWidth * 0.72f;
        hintAccentLine.numCornerVertices = 4;
        hintAccentLine.numCapVertices = 4;
        hintAccentLine.alignment = LineAlignment.View;
        hintAccentLine.textureMode = LineTextureMode.Stretch;
        hintAccentLine.sharedMaterial = GetSharedHintMaterial();
        hintAccentLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        hintAccentLine.receiveShadows = false;
        hintAccentLine.sortingOrder = 21;

        // Ring berada pada bidang XZ dan hanya menjadi petunjuk visual, bukan collider baru.
        for (int index = 0; index < HintCircleSegments; index++)
        {
            float angle = index * Mathf.PI * 2f / HintCircleSegments;
            hintLine.SetPosition(index, new Vector3(Mathf.Cos(angle) * hintRadius, 0f, Mathf.Sin(angle) * hintRadius));
        }

        // Arc pendek memberi gerakan yang lebih menarik tanpa membuat efek loot beam.
        float accentRadius = hintRadius + 0.085f;
        float arcLength = Mathf.PI * 0.56f;
        for (int index = 0; index < HintArcSegments; index++)
        {
            float angle = index * arcLength / (HintArcSegments - 1);
            hintAccentLine.SetPosition(index, new Vector3(Mathf.Cos(angle) * accentRadius, 0f, Mathf.Sin(angle) * accentRadius));
        }

        ApplyHintColor();
    }

    void UpdatePickupHint()
    {
        if (!showPickupHint)
            return;

        EnsurePickupHint();
        if (hintRoot == null)
            return;

        float pulse = 1f + Mathf.Sin(Time.unscaledTime * hintPulseSpeed) * hintPulseAmount;
        // Outline mesh tidak ikut dibesarkan supaya bentuk dan posisi item tetap presisi.
        if (shapeOutlineRenderers.Count == 0)
            hintRoot.localScale = Vector3.one * pulse;

        if (hintAccentRoot != null)
        {
            float proximityMultiplier = nearbyInventory != null ? 1.8f : 1f;
            hintAccentRoot.Rotate(0f, accentRotationSpeed * proximityMultiplier * Time.unscaledDeltaTime, 0f, Space.Self);
        }

        ApplyHintColor();
    }

    void ApplyHintColor()
    {
        if (shapeOutlineRenderers.Count > 0)
        {
            // Pengaman untuk domain reload atau object lama yang sudah berada di scene.
            outlineProperties ??= new MaterialPropertyBlock();
            Color shapeColor = nearbyInventory != null ? nearbyHintColor : idleHintColor;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * hintPulseSpeed) * hintPulseAmount;
            float proximityWidth = nearbyInventory != null ? 1.35f : 1f;
            outlineProperties.Clear();
            outlineProperties.SetColor(OutlineColorId, shapeColor);
            outlineProperties.SetFloat(OutlineWidthId, shapeOutlineWidth * proximityWidth * pulse);

            foreach (Renderer outlineRenderer in shapeOutlineRenderers)
            {
                if (outlineRenderer != null)
                    outlineRenderer.SetPropertyBlock(outlineProperties);
            }

            return;
        }

        if (hintLine == null)
            return;

        Color color = nearbyInventory != null ? nearbyHintColor : idleHintColor;
        hintLine.startColor = color;
        hintLine.endColor = color;

        // Arc tetap samar dari jauh dan menjadi jelas saat item masuk jangkauan pickup.
        if (hintAccentLine != null)
        {
            bool isNearby = nearbyInventory != null;
            float accentAlpha = isNearby ? 0.95f : 0.62f;
            Color accentColor = new(color.r, color.g, color.b, accentAlpha);
            hintAccentLine.startColor = accentColor;
            hintAccentLine.endColor = accentColor;
        }
    }

    void RebuildPickupHint()
    {
        foreach (GameObject outlineObject in shapeOutlineObjects)
        {
            if (outlineObject != null)
                Destroy(outlineObject);
        }

        shapeOutlineObjects.Clear();
        shapeOutlineRenderers.Clear();

        if (hintRoot != null)
            Destroy(hintRoot.gameObject);

        hintRoot = null;
        hintAccentRoot = null;
        hintLine = null;
        hintAccentLine = null;
        EnsurePickupHint();
    }

    /// <summary>
    /// Menyalin mesh renderer sebagai kulit luar tipis. Material outline hanya menggambar
    /// sisi belakang mesh yang diperbesar sehingga hasilnya mengikuti bentuk objek.
    /// </summary>
    bool TryBuildShapeOutline(Transform visualOwner)
    {
        Material outlineMaterial = GetSharedShapeOutlineMaterial();
        if (outlineMaterial == null)
            return false;

        MeshRenderer[] sourceRenderers = visualOwner.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer sourceRenderer in sourceRenderers)
        {
            if (sourceRenderer.gameObject.name.EndsWith("_PickupOutline"))
                continue;

            MeshFilter sourceFilter = sourceRenderer.GetComponent<MeshFilter>();
            if (sourceFilter == null || sourceFilter.sharedMesh == null)
                continue;

            GameObject outlineObject = new($"{sourceRenderer.gameObject.name}_PickupOutline");
            outlineObject.layer = sourceRenderer.gameObject.layer;
            Transform outlineTransform = outlineObject.transform;
            outlineTransform.SetParent(sourceRenderer.transform, false);

            MeshFilter outlineFilter = outlineObject.AddComponent<MeshFilter>();
            outlineFilter.sharedMesh = sourceFilter.sharedMesh;

            MeshRenderer outlineRenderer = outlineObject.AddComponent<MeshRenderer>();
            int materialCount = Mathf.Max(1, sourceRenderer.sharedMaterials.Length);
            Material[] outlineMaterials = new Material[materialCount];
            for (int index = 0; index < materialCount; index++)
                outlineMaterials[index] = outlineMaterial;

            outlineRenderer.sharedMaterials = outlineMaterials;
            outlineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outlineRenderer.receiveShadows = false;
            outlineRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            outlineRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            shapeOutlineObjects.Add(outlineObject);
            shapeOutlineRenderers.Add(outlineRenderer);
        }

        return shapeOutlineRenderers.Count > 0;
    }

    Bounds FindVisualBounds(Transform visualOwner)
    {
        Renderer visualRenderer = visualOwner.GetComponentInChildren<Renderer>();
        if (visualRenderer != null)
            return visualRenderer.bounds;

        return GetComponent<Collider>().bounds;
    }

    static Material GetSharedHintMaterial()
    {
        if (sharedHintMaterial != null)
            return sharedHintMaterial;

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        sharedHintMaterial = new Material(shader)
        {
            name = "Pickup Hint Runtime Material",
            hideFlags = HideFlags.HideAndDontSave
        };
        return sharedHintMaterial;
    }

    static Material GetSharedShapeOutlineMaterial()
    {
        if (sharedShapeOutlineMaterial != null)
            return sharedShapeOutlineMaterial;

        Shader shader = Shader.Find("NatureParadise/PickupShapeOutline");
        if (shader == null)
            return null;

        sharedShapeOutlineMaterial = new Material(shader)
        {
            name = "Pickup Shape Outline Runtime Material",
            hideFlags = HideFlags.HideAndDontSave
        };
        return sharedShapeOutlineMaterial;
    }
}
