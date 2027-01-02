using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The bag as a half wheel: what is chosen in a round plate with the categories around it, and the slots beside it, over the blurred world.
/// Slot indexes match the save; the first HotbarSlotCount slots are the hotbar (small number in the corner).
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(Inventory))]
public sealed class InventoryUI : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] KeyCode closeKey = KeyCode.Escape;
    [SerializeField] KeyCode sortKey = KeyCode.R;
    // The half wheel: what is chosen in a dark round plate on the left, the categories around it, the slots on the right.
    const int Columns = 7, VisibleRows = 5;
    const float Cell = 100f, Gap = 13f, GridX = 800f, GridY = 214f, HubX = 370f, HubY = 500f, HubSize = 430f, Ring = 306f;

    static readonly (string name, string file, MainMenuIcon.Kind icon)[] Kinds =
    {
        ("Semua", "kat_semua", MainMenuIcon.Kind.Grid), ("Alat", "kat_peralatan", MainMenuIcon.Kind.Settings), ("Tanaman", "kat_panen", MainMenuIcon.Kind.Leaf),
        ("Ikan", "kat_ikan", MainMenuIcon.Kind.Fish), ("Material", "kat_material", MainMenuIcon.Kind.Box),
    };

    Inventory inventory;
    PlayerController movement;
    PlayerStatusSystem status;
    FarmingTool farmingTool;
    SeedTool seedTool;
    InventoryHotbarUI hotbarUI;
    Canvas canvas;
    GameObject canvasObject, panel, dialog, dragGhost, behind;
    RectTransform gridContent, tipStars;
    TMP_Text capacityText, emptyText, tipName, tipCount, tipBody, tipPrice;
    Image tipIcon;
    readonly List<SlotView> slotViews = new();
    readonly List<MenuStage.Round> filters = new();
    int filter, selectedIndex = -1, hoveredIndex = -1, draggedSlotIndex = -1;
    float healthBefore;
    bool isOpen, farmingWasEnabled, seedWasEnabled;
    static readonly CultureInfo Indonesian = CultureInfo.GetCultureInfo("id-ID");
    public bool IsOpen => isOpen;
    static int closedFrame = -1;
    public static bool ConsumedCloseInputThisFrame => closedFrame == Time.frameCount;

    void Awake()
    {
        inventory = GetComponent<Inventory>(); movement = GetComponent<PlayerController>();
        status = GetComponent<PlayerStatusSystem>();
        farmingTool = GetComponent<FarmingTool>(); seedTool = GetComponent<SeedTool>();
        hotbarUI = GetComponent<InventoryHotbarUI>();
        if (hotbarUI == null) hotbarUI = gameObject.AddComponent<InventoryHotbarUI>();
    }
    void OnEnable() { if (inventory != null) inventory.OnInventoryChanged += Refresh; }
    void OnDisable()
    {
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        if (isOpen) SetOpen(false);
    }
    void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); if (behind != null) Destroy(behind); }
    void Start() { BuildUI(); Refresh(); }
    void Update()
    {
        // A pause overlay owns input while open, including inventory shortcuts.
        if (GameplayPauseMenu.BlocksGameplayInput || AnimalCarePanel.IsOpen || AnimalController.CurrentCareAction != null) return;
        if (GameplayInput.GetKeyDown(toggleKey)) SetOpen(!isOpen);
        else if (isOpen && GameplayInput.GetKeyDown(closeKey))
        {
            if (dialog != null) CancelDiscard(); else SetOpen(false);
        }
        if (!isOpen) return;
        // The bars are out of sight meanwhile: a blow puts the bag away so that one can see and act.
        float health = status != null ? status.Health : 0f; bool struck = health < healthBefore - .9f; healthBefore = health;
        if (struck) { SetOpen(false); return; }
        if (dialog != null) return;
        if (GameplayInput.GetKeyDown(sortKey)) SortByType();
        if (GameplayInput.GetKeyDown(KeyCode.Delete)) RequestDiscard();
        if (GameplayInput.GetKeyDown(KeyCode.LeftShift) || GameplayInput.GetKeyDown(KeyCode.RightShift)) SplitSelected();
        if (GameplayInput.GetKeyDown(KeyCode.E) && selectedIndex >= 0) OnSlotClicked(selectedIndex);
    }
    public void ToggleInventory() { if (!GameplayPauseMenu.BlocksGameplayInput && !AnimalCarePanel.IsOpen && AnimalController.CurrentCareAction == null) SetOpen(!isOpen); }
    public void SortByType()
    {
        if (dialog != null || GameplayPauseMenu.BlocksGameplayInput) return;
        inventory.SortByCategory(); selectedIndex = -1; Refresh();
    }
    void SetOpen(bool open)
    {
        if (isOpen == open && panel != null) return;
        if (panel == null) BuildUI();
        isOpen = open; behind.SetActive(open); panel.SetActive(open); EndSlotDrag(); CancelDiscard(); hoveredIndex = -1;
        if (open)
        {
            WorldInteractionPrompt.AcquireSuppression(this); healthBefore = status != null ? status.Health : 0f;
            if (inventory.GetSlot(selectedIndex)?.item == null) selectedIndex = FirstFilled();
            farmingWasEnabled = farmingTool != null && farmingTool.enabled;
            seedWasEnabled = seedTool != null && seedTool.enabled;
            movement?.AcquireMovementLock(this);
            if (farmingTool != null) farmingTool.enabled = false;
            if (seedTool != null) seedTool.enabled = false;
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None; Refresh();
        }
        else
        {
            closedFrame = Time.frameCount;
            WorldInteractionPrompt.ReleaseSuppression(this); movement?.ReleaseMovementLock(this);
            if (farmingTool != null) farmingTool.enabled = farmingWasEnabled;
            if (seedTool != null) seedTool.enabled = seedWasEnabled;
        }
    }

    int FirstFilled()
    {
        for (int i = inventory.HotbarSlotCount; i < inventory.Capacity; i++) if (inventory.GetSlot(i)?.item != null) return i;
        return -1;
    }

    void BuildUI()
    {
        if (panel != null) return;
        canvasObject = new GameObject("InventoryCanvas_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = 5; canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 250;
        var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        int uiSize = GameplayUISettings.Current.uiSize;
        scaler.referenceResolution /= uiSize == 0 ? .9f : uiSize == 2 ? 1.1f : 1f;
        // The blurred world has a canvas of its own, under the tools at the bottom: those stay clear and can be dragged to and from.
        if (behind == null)
        {
            behind = new GameObject("InventoryBackdrop_Runtime", typeof(RectTransform), typeof(Canvas)); behind.layer = 5;
            behind.SetActive(false); behind.transform.SetParent(transform, false);
            var back = behind.GetComponent<Canvas>(); back.renderMode = RenderMode.ScreenSpaceOverlay; back.sortingOrder = 230;
            MenuStage.Behind(behind.transform, false);
            HudCover.Put(behind, "InventoryCanvas_Runtime", "InventoryHotbarCanvas_Runtime");
        }
        var safe = GameplayHUDStyle.Rect("SafeArea", canvasObject.transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        panel = GameplayHUDStyle.Rect("InventoryOverlay", safe, Vector2.zero, Vector2.one).gameObject;
        var sheet = MenuStage.Sheet("InventoryPanel", panel.transform, 1660, 1040);
        capacityText = MenuStage.Title(sheet, "Tas", null, MainMenuIcon.Kind.Bag, GridX, 118);
        BuildHub(sheet);
        BuildGrid(sheet);
        MenuStage.Hints(panel.transform, ("R", "Urutkan", SortByType), ("Shift", "Bagi", SplitSelected), ("Del", "Buang", RequestDiscard), ("Esc", "Tutup", () => SetOpen(false)));
        panel.SetActive(isOpen); behind.SetActive(isOpen);
    }

    void BuildHub(RectTransform sheet)
    {
        var line = ConnectStyle.Px("Arc", sheet, HubX - Ring, HubY - Ring, Ring * 2, Ring * 2); line.gameObject.AddComponent<CanvasRenderer>();
        var arc = line.gameObject.AddComponent<MenuArc>(); arc.color = new Color(1f, .96f, .9f, .62f); arc.raycastTarget = false; arc.free = 8.8f; arc.stops = new float[Kinds.Length];
        var hub = ConnectStyle.Px("Hub", sheet, HubX - HubSize * .5f, HubY - HubSize * .5f, HubSize, HubSize);
        ConnectStyle.Fill(hub, new Color(.06f, .048f, .045f, .5f), HubSize * .5f);
        tipIcon = MenuStage.Picture(hub, (HubSize - 180) * .5f, 32, 180);
        tipName = MenuStage.Words(hub, "", 34, 45, 214, HubSize - 90, 46, Color.white, TextAlignmentOptions.Center);
        tipBody = MenuStage.Words(hub, "", 19, 62, 262, HubSize - 124, 60, new Color(1f, .95f, .88f, .8f), TextAlignmentOptions.Top, true);
        tipStars = ConnectStyle.Px("Stars", hub, 0, 330, 0, 20);
        tipPrice = MenuStage.Price(hub, 60, 352, HubSize - 120, 36, 25, GameLook.Gold, TextAnchor.MiddleCenter);
        tipCount = MenuStage.Words(hub, "", 20, 100, 386, HubSize - 200, 28, GameLook.Faint, TextAlignmentOptions.Center);
        for (int i = 0; i < Kinds.Length; i++)
        {
            int category = i; float turn = (-64f + i * 32f) * Mathf.Deg2Rad;
            arc.stops[i] = turn * Mathf.Rad2Deg;
            filters.Add(MenuStage.MakeRound(sheet, "Filter_" + Kinds[i].name, Kinds[i].file, Kinds[i].icon, HubX + Mathf.Cos(turn) * Ring, HubY + Mathf.Sin(turn) * Ring, 78,
                () => { filter = category; EndSlotDrag(); Refresh(); gridContent.anchoredPosition = Vector2.zero; }));
        }
    }

    void BuildGrid(RectTransform sheet)
    {
        gridContent = MenuStage.Field("GridViewport", sheet, GridX, GridY, Columns, VisibleRows, Cell, Gap, out var scroll);
        // Only the bag itself; the hotbar slots stay on the HUD hotbar (still visible and draggable while the bag is open).
        for (int i = inventory.HotbarSlotCount; i < inventory.Capacity; i++)
        {
            int index = i;
            var tile = MenuStage.MakeTile("Slot_" + i, gridContent, 0, 0, Cell, () => OnSlotClicked(index));
            tile.rect.gameObject.AddComponent<InventorySlotDragHandler>().Initialize(this, index);
            tile.rect.gameObject.AddComponent<InventorySlotHover>().Initialize(this, index);
            slotViews.Add(new SlotView { Index = index, Root = tile.rect.gameObject, Tile = tile });
        }
        emptyText = MenuStage.Words(scroll.viewport, "Belum ada barang jenis ini.", 24, 0, 0, scroll.viewport.sizeDelta.x, 120, GameLook.Faint, TextAlignmentOptions.Center);
    }

    SlotView ViewFor(int index) { foreach (var v in slotViews) if (v.Index == index) return v; return null; }

    int TooltipIndex => hoveredIndex >= 0 && inventory.GetSlot(hoveredIndex)?.item != null ? hoveredIndex : selectedIndex;

    /// <summary>The thing under the pointer, else the chosen one, in the round plate.</summary>
    void RefreshTooltip()
    {
        if (tipName == null) return;
        var s = inventory.GetSlot(TooltipIndex);
        bool valid = s?.item != null && s.count > 0;
        MenuStage.Show(tipIcon, valid ? MenuStage.Art(s.item) : null);
        string title = "Tas kosong", text = "";
        if (valid) MenuStage.Describe(s, status, out title, out text); else if (inventory.UsedSlots > 0) title = "Pilih barang";
        tipName.text = title; tipBody.text = text; tipCount.text = valid && s.count > 1 ? "×" + s.count : "";
        int stars = valid ? s.qualityStars : 0; MenuStage.Stars(tipStars, stars, 20, GameLook.Gold);
        tipStars.anchoredPosition = new Vector2((HubSize - 5 * 21f) * .5f, tipStars.anchoredPosition.y);
        bool sells = valid && s.item.CanSellAtMarket; tipPrice.transform.parent.gameObject.SetActive(sells);
        if (sells) tipPrice.text = Format(s.item.GetMarketSellPrice(s.qualityStars, s.fishSizeCm)) + " G";
    }

    public void SetHoveredSlot(int index, bool hovered)
    {
        int before = hoveredIndex;
        if (hovered) hoveredIndex = index;
        else if (hoveredIndex == index) hoveredIndex = -1;
        if (before == hoveredIndex) return;
        PaintSlot(ViewFor(before)); PaintSlot(ViewFor(hoveredIndex));
        RefreshTooltip();
    }

    void PaintSlot(SlotView v)
    {
        if (v == null) return;
        var s = inventory.GetSlot(v.Index); bool valid = s?.item != null && s.count > 0;
        v.Tile.Paint(valid ? s.item.icon : null, valid && s.count > 1 ? s.count.ToString() : "", valid ? s.item.itemName : "", v.Index == selectedIndex, v.Index == draggedSlotIndex, v.Index == hoveredIndex); v.Tile.Rate(valid ? s.qualityStars : 0);
    }

    void Refresh()
    {
        if (inventory == null) return;
        if (panel == null || slotViews.Count != inventory.MainCapacity) RebuildUI();
        int bagUsed = 0;
        for (int i = inventory.HotbarSlotCount; i < inventory.Capacity; i++) { var b = inventory.GetSlot(i); if (b?.item != null && b.count > 0) bagUsed++; }
        capacityText.text = $"{bagUsed} / {inventory.MainCapacity}" + (filter == 0 ? "" : $"   <color=#E9A15A>{Kinds[filter].name}</color>");
        int visible = 0;
        foreach (var v in slotViews)
        {
            var s = inventory.GetSlot(v.Index); bool valid = s?.item != null && s.count > 0;
            bool show = filter == 0 || (valid && Matches(s.item)); if (v.Root.activeSelf != show) v.Root.SetActive(show);
            if (!show) continue;
            var spot = MenuStage.Spot(visible++, Columns, Cell, Gap);
            v.Tile.rect.anchoredPosition = new Vector2(spot.x + Cell * .5f, -spot.y - Cell * .5f);
            PaintSlot(v);
        }
        MenuStage.Tall(gridContent, visible, Columns, Cell, Gap);
        emptyText.gameObject.SetActive(visible == 0);
        for (int i = 0; i < filters.Count; i++) filters[i].Paint(i == filter);
        RefreshTooltip();
    }
    bool Matches(ItemSO item) => filter switch
    {
        1 => item.category == ItemCategory.Tool || item.category == ItemCategory.Weapon,
        2 => item.IsSeed || item.refrigeratorCategory == RefrigeratorCategory.Crop || item.refrigeratorCategory == RefrigeratorCategory.Fruit,
        3 => item.category == ItemCategory.Fish || item.category == ItemCategory.Bait,
        4 => item.category == ItemCategory.Material,
        _ => true
    };
    void RebuildUI()
    {
        EndSlotDrag(); CancelDiscard(); if (canvasObject != null) { canvasObject.SetActive(false); Destroy(canvasObject); }
        panel = null; canvasObject = null; slotViews.Clear(); filters.Clear(); hoveredIndex = -1; BuildUI();
    }
    void OnSlotClicked(int index)
    {
        if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput) return;
        selectedIndex = index; if (index < inventory.HotbarSlotCount) hotbarUI?.ToggleSlot(index); Refresh();
    }
    public void MoveSlot(int index)
    {
        if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput || inventory.GetSlot(index)?.item == null) return;
        int start = index < inventory.HotbarSlotCount ? inventory.HotbarSlotCount : 0;
        int end = index < inventory.HotbarSlotCount ? inventory.Capacity : inventory.HotbarSlotCount;
        for (int i = start; i < end; i++) if (inventory.GetSlot(i)?.item == null)
        {
            inventory.SwapSlots(index, i); selectedIndex = i; Refresh(); return;
        }
        SaveLoadFeedback.Instance?.ShowMessage("Tidak ada slot kosong untuk dipindahkan.");
    }
    void SplitSelected()
    {
        if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput) return;
        var s = inventory.GetSlot(selectedIndex); if (s?.item == null || s.count < 2) return;
        for (int n = 0; n < inventory.Capacity; n++)
        {
            int i = (n + inventory.HotbarSlotCount) % inventory.Capacity; // bag slots first, hotbar last
            if (inventory.GetSlot(i)?.item != null) continue;
            int amount = s.count / 2;
            if (inventory.TrySetSlot(i, s.item, amount, s.qualityStars, s.fishSizeCm, s.fishWeightKg)) inventory.RemoveFromSlot(selectedIndex, amount);
            Refresh(); return;
        }
        SaveLoadFeedback.Instance?.ShowMessage("Perlu kotak kosong untuk membagi barang.");
    }
    void RequestDiscard()
    {
        if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput) return;
        var s = inventory.GetSlot(selectedIndex); if (s?.item == null || s.count <= 0) { SaveLoadFeedback.Instance?.ShowMessage("Pilih item yang mau dibuang."); return; }
        if (s.item.isKeyItem || s.item.category == ItemCategory.Tool || s.item.category == ItemCategory.Quest)
        { SaveLoadFeedback.Instance?.ShowMessage("Item penting ini tidak bisa dibuang."); return; }
        int index = selectedIndex; var snapshot = s; int amount = s.count; EndSlotDrag();
        var blocker = GameplayHUDStyle.Rect("DiscardConfirmation", panel.transform, Vector2.zero, Vector2.one); dialog = blocker.gameObject;
        var dim = blocker.gameObject.AddComponent<Image>(); dim.color = new Color(0, 0, 0, .45f);
        var box = MenuStage.Card(MenuStage.Sheet("Dialog", blocker, 560, 290), 0, 0, 560, 290);
        MenuStage.Words(box, $"Buang {s.item.itemName} ×{amount}?", 30, 30, 50, 500, 50, GameLook.Brown, TextAlignmentOptions.Center);
        MenuStage.Words(box, "Barang akan hilang dari tas.", 21, 30, 106, 500, 34, GameLook.BrownSoft, TextAlignmentOptions.Center);
        MenuStage.Press(box, "Batal", null, 36, 186, 234, 64, false, CancelDiscard);
        MenuStage.Press(box, "Buang", null, 290, 186, 234, 64, true, () =>
        {
            if (GameplayPauseMenu.BlocksGameplayInput) return;
            if (inventory.GetSlot(index) == snapshot && snapshot.count == amount) inventory.RemoveFromSlot(index, amount);
            CancelDiscard(); Refresh();
        });
    }
    void CancelDiscard() { if (dialog != null) { dialog.SetActive(false); Destroy(dialog); } dialog = null; }
    public void BeginSlotDrag(int index, PointerEventData eventData)
    {
        var s = inventory.GetSlot(index); if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput || s?.item == null) return;
        EndSlotDrag(); selectedIndex = index; draggedSlotIndex = index;
        var rect = GameplayHUDStyle.Rect("DraggedItemGhost", canvasObject.transform, Vector2.zero, Vector2.zero); dragGhost = rect.gameObject;
        rect.sizeDelta = new Vector2(Cell, Cell); rect.position = eventData.position;
        var img = rect.gameObject.AddComponent<Image>(); img.sprite = s.item.icon; img.enabled = img.sprite != null; img.preserveAspect = true; img.raycastTarget = false;
        var group = rect.gameObject.AddComponent<CanvasGroup>(); group.alpha = .85f; group.blocksRaycasts = false;
        if (img.sprite == null) GameplayHUDStyle.Text("Name", rect, s.item.itemName, 15, Vector2.zero, Vector2.one);
        Refresh();
    }
    public void UpdateSlotDrag(PointerEventData eventData) { if (dragGhost != null) dragGhost.transform.position = eventData.position; }
    public void DropOnSlot(int targetIndex)
    {
        if (!isOpen || dialog != null || GameplayPauseMenu.BlocksGameplayInput || draggedSlotIndex < 0 || targetIndex == draggedSlotIndex) return;
        inventory.SwapSlots(draggedSlotIndex, targetIndex); selectedIndex = targetIndex;
        if (targetIndex < inventory.HotbarSlotCount) hotbarUI?.SelectSlot(targetIndex); Refresh();
    }
    public void EndSlotDrag()
    {
        int was = draggedSlotIndex; draggedSlotIndex = -1; if (dragGhost != null) Destroy(dragGhost); dragGhost = null;
        if (panel != null) { PaintSlot(ViewFor(was)); RefreshTooltip(); }
    }

    static string Format(long value) => value.ToString("N0", Indonesian);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetInputFrame() => closedFrame = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInventoryUIExists()
    { if (FindFirstObjectByType<InventoryUI>() == null) { var inv = FindFirstObjectByType<Inventory>(); if (inv != null) inv.gameObject.AddComponent<InventoryUI>(); } }
    sealed class SlotView
    { public int Index; public GameObject Root; public MenuStage.Tile Tile; }
}

/// <summary>Reports pointer hover on a bag slot so the tooltip follows the cursor.</summary>
public sealed class InventorySlotHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    InventoryUI owner;
    int index;
    public void Initialize(InventoryUI ui, int slot) { owner = ui; index = slot; }
    public void OnPointerEnter(PointerEventData eventData) => owner?.SetHoveredSlot(index, true);
    public void OnPointerExit(PointerEventData eventData) => owner?.SetHoveredSlot(index, false);
    void OnDisable() => owner?.SetHoveredSlot(index, false);
}
