using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bag window: cream header (bag icon, title, slots used, Esc), category tabs, a 6-column grid of dark rounded
/// slots, a cream tooltip beside the hovered/selected slot, and a footer with Sort / Split / Discard.
/// Slot indexes match the save; the first HotbarSlotCount slots are the hotbar (small number in the corner).
/// </summary>
[DisallowMultipleComponent, RequireComponent(typeof(Inventory))]
public sealed class InventoryUI : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] KeyCode closeKey = KeyCode.Escape;
    [SerializeField] KeyCode sortKey = KeyCode.R;
    [Header("Optional image slots")]
    [SerializeField] InventoryTheme theme;
    [SerializeField] Sprite panelSprite;
    [SerializeField] Sprite slotSprite;
    [SerializeField] Sprite buttonSprite;

    const int Columns = 6, VisibleRows = 4;
    const float Cell = 74f, Gap = 8f, Pad = 22f, HeaderHeight = 66f, TabsHeight = 46f, FooterHeight = 56f;
    static float GridWidth => Columns * Cell + (Columns - 1) * Gap;
    static float GridHeight => VisibleRows * Cell + (VisibleRows - 1) * Gap;
    static float CardWidth => GridWidth + Pad * 2f;
    static float CardHeight => HeaderHeight + TabsHeight + 10f + GridHeight + 12f + FooterHeight;

    static readonly Color PanelColor = new(.13f, .21f, .20f, .95f);
    static readonly Color SlotColor = new(.22f, .31f, .30f, .92f);
    static readonly Color SlotEmpty = new(.19f, .27f, .26f, .80f);
    static readonly Color Cream = new(.96f, .92f, .82f, 1f);
    static readonly Color CreamSoft = new(.96f, .92f, .82f, .55f);
    static readonly Color BagBrown = new(.55f, .33f, .20f, 1f);

    Inventory inventory;
    PlayerController movement;
    PlayerStatusSystem status;
    FarmingTool farmingTool;
    SeedTool seedTool;
    InventoryHotbarUI hotbarUI;
    Canvas canvas;
    GameObject canvasObject, panel, dialog, dragGhost;
    RectTransform card, gridContent, tooltip;
    TMP_Text capacityText, emptyText, tipName, tipCount, tipBody, tipMeta;
    Image tipIcon;
    readonly List<SlotView> slotViews = new();
    readonly List<TMP_Text> filterLabels = new();
    readonly List<RectTransform> filterLines = new();
    int filter, selectedIndex = -1, hoveredIndex = -1, draggedSlotIndex = -1;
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
        if (theme == null) theme = Resources.Load<InventoryTheme>("UI/InventoryTheme");
    }
    void OnEnable() { if (inventory != null) inventory.OnInventoryChanged += Refresh; }
    void OnDisable()
    {
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        if (isOpen) SetOpen(false);
    }
    void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); }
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
        if (dialog != null) return;
        if (GameplayInput.GetKeyDown(sortKey)) SortByType();
        if (GameplayInput.GetKeyDown(KeyCode.Delete)) RequestDiscard();
        if (GameplayInput.GetKeyDown(KeyCode.LeftShift) || GameplayInput.GetKeyDown(KeyCode.RightShift)) SplitSelected();
        if (GameplayInput.GetKeyDown(KeyCode.E) && selectedIndex >= 0) OnSlotClicked(selectedIndex);
    }
    void LateUpdate() { if (isOpen) PlaceTooltip(); }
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
        isOpen = open; panel.SetActive(open); EndSlotDrag(); CancelDiscard(); hoveredIndex = -1;
        if (open)
        {
            WorldInteractionPrompt.AcquireSuppression(this);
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
        var safe = GameplayHUDStyle.Rect("SafeArea", canvasObject.transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        panel = GameplayHUDStyle.Rect("InventoryOverlay", safe, Vector2.zero, Vector2.one).gameObject;
        var shade = panel.AddComponent<Image>(); shade.color = new Color(0, 0, 0, .18f);
        shade.raycastTarget = false; // lets the HUD hotbar underneath take drags and clicks

        // Card, left of centre so the tooltip has room on the right.
        card = GameplayHUDStyle.Rect("InventoryPanel", panel.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        card.sizeDelta = new Vector2(CardWidth, CardHeight); card.anchoredPosition = new Vector2(-170f, 16f);
        var cardShadow = GameplayHUDStyle.Rect("Shadow", card, Vector2.zero, Vector2.one);
        cardShadow.offsetMin = new Vector2(2f, -6f); cardShadow.offsetMax = new Vector2(2f, -2f);
        GameplayHUDStyle.Surface(cardShadow, new Color(0, 0, 0, .28f), 20f);
        var body = GameplayHUDStyle.Surface(GameplayHUDStyle.Rect("Body", card, Vector2.zero, Vector2.one), PanelColor, 20f);
        body.raycastTarget = true;

        BuildHeader();
        BuildTabs();
        BuildGrid();
        BuildFooter();
        BuildTooltip();
        panel.SetActive(isOpen);
    }

    void BuildHeader()
    {
        var header = Place("Header", card, 0, 0, CardWidth, HeaderHeight);
        GameplayHUDStyle.Surface(GameplayHUDStyle.Rect("Paper", header, Vector2.zero, Vector2.one), Cream, 20f);
        // Square off the bottom corners so the cream bar meets the teal body in a straight line.
        GameplayHUDStyle.Surface(GameplayHUDStyle.Rect("PaperBottom", header, Vector2.zero, new Vector2(1f, .5f)), Cream, 0f);
        var bag = Place("BagIcon", header, 18, 10, 46, 46);
        // Painted bag icon (Resources/UI/CozyIcons/Bag.png) when present; simple vector bag until then.
        if (GameplayHUDStyle.CozyIcon("Bag") != null) GameplayHUDStyle.CozyImage("Bag", bag, Vector2.zero, Vector2.one);
        else GameplayHUDStyle.Icon(bag, MainMenuIcon.Kind.Bag, BagBrown, Vector2.zero, Vector2.one);
        var title = GameplayHUDStyle.HudText("Title", header, "Tas", 30, Vector2.zero, Vector2.one, true);
        Fit(title.rectTransform, 74, 0, 220, HeaderHeight); title.alignment = TextAlignmentOptions.Left;
        capacityText = GameplayHUDStyle.HudText("Capacity", header, "", 21, Vector2.zero, Vector2.one);
        Fit(capacityText.rectTransform, CardWidth - 230, 0, 140, HeaderHeight); capacityText.alignment = TextAlignmentOptions.Right;
        capacityText.color = GameplayHUDStyle.HudInkSoft;
        var esc = Place("Esc", header, CardWidth - 78, 18, 56, 30);
        var escFill = GameplayHUDStyle.Surface(GameplayHUDStyle.Rect("Fill", esc, Vector2.zero, Vector2.one), new Color(.37f, .15f, .22f, .10f), 8f);
        escFill.raycastTarget = true;
        var escButton = esc.gameObject.AddComponent<Button>(); escButton.targetGraphic = escFill; escButton.onClick.AddListener(() => SetOpen(false));
        var escText = GameplayHUDStyle.HudText("Label", esc, "Esc", 16, Vector2.zero, Vector2.one); escText.alignment = TextAlignmentOptions.Center;
    }

    void BuildTabs()
    {
        string[] labels = { "Semua", "Alat", "Tanaman", "Ikan", "Material" };
        float width = (CardWidth - Pad * 2f) / labels.Length;
        for (int i = 0; i < labels.Length; i++)
        {
            int category = i;
            var tab = Place("Filter_" + labels[i], card, Pad + i * width, HeaderHeight + 4f, width, TabsHeight - 8f);
            var hit = tab.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var button = tab.gameObject.AddComponent<Button>(); button.targetGraphic = hit; button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { filter = category; EndSlotDrag(); Refresh(); gridContent.anchoredPosition = Vector2.zero; });
            tab.gameObject.AddComponent<MainMenuButtonAudio>();
            var label = GameplayHUDStyle.Text("Label", tab, labels[i], 18, Vector2.zero, Vector2.one);
            label.alignment = TextAlignmentOptions.Center; label.color = Cream;
            filterLabels.Add(label);
            var line = GameplayHUDStyle.Rect("ActiveUnderline", tab, new Vector2(.22f, 0f), new Vector2(.78f, 0f));
            line.offsetMin = new Vector2(0, 0); line.offsetMax = new Vector2(0, 3f);
            GameplayHUDStyle.Surface(line, Cream, 1.5f);
            filterLines.Add(line);
        }
        var divider = Place("TabsDivider", card, Pad, HeaderHeight + TabsHeight - 2f, CardWidth - Pad * 2f, 1f);
        divider.gameObject.AddComponent<Image>().color = new Color(.96f, .92f, .82f, .14f);
    }

    void BuildGrid()
    {
        var viewport = Place("GridViewport", card, Pad, HeaderHeight + TabsHeight + 10f, GridWidth, GridHeight);
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 24f;
        gridContent = GameplayHUDStyle.Rect("GridContent", viewport, new Vector2(0, 1), Vector2.one);
        gridContent.pivot = new Vector2(.5f, 1); scroll.content = gridContent; scroll.viewport = viewport;
        var grid = gridContent.gameObject.AddComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(Cell, Cell); grid.spacing = new Vector2(Gap, Gap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = Columns;
        var fitter = gridContent.gameObject.AddComponent<ContentSizeFitter>(); fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        // Only the bag itself; the hotbar slots stay on the HUD hotbar (still visible and draggable while the bag is open).
        for (int i = inventory.HotbarSlotCount; i < inventory.Capacity; i++)
        {
            int index = i;
            var slot = GameplayHUDStyle.Rect("Slot_" + i, gridContent, Vector2.zero, Vector2.one);
            var hit = slot.gameObject.AddComponent<Image>(); hit.color = Color.clear;
            var button = slot.gameObject.AddComponent<Button>(); button.targetGraphic = hit; button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => OnSlotClicked(index));
            slot.gameObject.AddComponent<InventorySlotDragHandler>().Initialize(this, index);
            slot.gameObject.AddComponent<InventorySlotHover>().Initialize(this, index);
            var ring = GameplayHUDStyle.Rect("SelectionRing", slot, Vector2.zero, Vector2.one);
            GameplayHUDStyle.Surface(ring, Cream, 11f);
            var fillRect = GameplayHUDStyle.Rect("Fill", slot, Vector2.zero, Vector2.one);
            var fill = GameplayHUDStyle.Surface(fillRect, SlotColor, 10f);
            var icon = Artwork(slot, "ItemImageSlot", null, new Vector2(.14f, .14f), new Vector2(.86f, .86f));
            var name = GameplayHUDStyle.Text("MissingImageName", slot, "", 12, new Vector2(.06f, .12f), new Vector2(.94f, .88f));
            name.alignment = TextAlignmentOptions.Center; name.textWrappingMode = TextWrappingModes.Normal; name.color = Cream;
            var count = GameplayHUDStyle.Text("Count", slot, "", 17, new Vector2(.30f, .03f), new Vector2(.93f, .34f));
            count.alignment = TextAlignmentOptions.BottomRight; count.fontStyle = FontStyles.Bold; count.color = Color.white;
            var key = GameplayHUDStyle.Text("HotbarKey", slot, "", 11, new Vector2(.08f, .70f), new Vector2(.40f, .96f));
            key.alignment = TextAlignmentOptions.TopLeft; key.color = CreamSoft;
            slotViews.Add(new SlotView { Index = index, Root = slot.gameObject, Selection = ring.gameObject, Fill = fill, Icon = icon, Name = name, Count = count, Key = key });
        }
        emptyText = GameplayHUDStyle.Text("NoResults", viewport, "Tidak ada item dalam kategori ini.", 18, Vector2.zero, Vector2.one);
        emptyText.alignment = TextAlignmentOptions.Center; emptyText.color = CreamSoft;
    }

    void BuildFooter()
    {
        float top = CardHeight - FooterHeight;
        var divider = Place("FooterDivider", card, Pad, top, CardWidth - Pad * 2f, 1f);
        divider.gameObject.AddComponent<Image>().color = new Color(.96f, .92f, .82f, .14f);
        float x = Pad;
        x = FooterAction("Sort", "R", "Urutkan", x, top, SortByType);
        FooterAction("Split", "Shift", "Bagi", x + 18f, top, SplitSelected);
        var separator = Place("DiscardSeparator", card, CardWidth - 150f, top + 16f, 1f, FooterHeight - 30f);
        separator.gameObject.AddComponent<Image>().color = new Color(.96f, .92f, .82f, .18f);
        var discard = Place("Discard", card, CardWidth - 138f, top + 10f, 118f, FooterHeight - 18f);
        var hit = discard.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var button = discard.gameObject.AddComponent<Button>(); button.targetGraphic = hit; button.onClick.AddListener(RequestDiscard);
        GameplayHUDStyle.ButtonStates(button); discard.gameObject.AddComponent<MainMenuButtonAudio>();
        var trash = Place("TrashIcon", discard, 14, 7, 24, 24);
        if (GameplayHUDStyle.CozyIcon("Trash") != null) GameplayHUDStyle.CozyImage("Trash", trash, Vector2.zero, Vector2.one);
        else GameplayHUDStyle.Icon(trash, MainMenuIcon.Kind.Trash, Cream, Vector2.zero, Vector2.one);
        var label = GameplayHUDStyle.Text("Label", discard, "Buang", 17, Vector2.zero, Vector2.one);
        Fit(label.rectTransform, 46, 0, 70, FooterHeight - 18f); label.alignment = TextAlignmentOptions.Left; label.color = Cream;
    }

    float FooterAction(string name, string key, string text, float x, float top, UnityEngine.Events.UnityAction action)
    {
        float chipWidth = 14f + key.Length * 9f;
        float width = chipWidth + 12f + text.Length * 9.5f;
        var root = Place(name, card, x, top + 12f, width, FooterHeight - 22f);
        var hit = root.gameObject.AddComponent<Image>(); hit.color = Color.clear;
        var button = root.gameObject.AddComponent<Button>(); button.targetGraphic = hit; button.onClick.AddListener(action);
        GameplayHUDStyle.ButtonStates(button); root.gameObject.AddComponent<MainMenuButtonAudio>();
        var chip = Place("Key", root, 0, 3, chipWidth, FooterHeight - 28f);
        var chipFill = GameplayHUDStyle.Surface(GameplayHUDStyle.Rect("Fill", chip, Vector2.zero, Vector2.one), new Color(.96f, .92f, .82f, .10f), 6f);
        chipFill.borderColor = new Color(.96f, .92f, .82f, .45f); chipFill.borderWidth = 1.2f;
        var keyText = GameplayHUDStyle.Text("Label", chip, key, 13, Vector2.zero, Vector2.one); keyText.alignment = TextAlignmentOptions.Center; keyText.color = Cream;
        var label = GameplayHUDStyle.Text("Label", root, text, 16, Vector2.zero, Vector2.one);
        Fit(label.rectTransform, chipWidth + 8f, 0, width - chipWidth - 8f, FooterHeight - 22f); label.alignment = TextAlignmentOptions.Left; label.color = Cream;
        return x + width;
    }

    void BuildTooltip()
    {
        tooltip = GameplayHUDStyle.Rect("ItemTooltip", panel.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        tooltip.pivot = new Vector2(0f, .5f); tooltip.sizeDelta = new Vector2(290f, 132f);
        var notch = GameplayHUDStyle.Rect("Notch", tooltip, new Vector2(0f, .5f), new Vector2(0f, .5f));
        notch.sizeDelta = new Vector2(18f, 18f); notch.anchoredPosition = new Vector2(1f, 0f); notch.localRotation = Quaternion.Euler(0, 0, 45f);
        GameplayHUDStyle.Surface(notch, Cream, 2f);
        GameplayHUDStyle.HudCard(tooltip, 14f, Cream);
        tipIcon = Artwork(tooltip, "Icon", null, Vector2.zero, Vector2.zero);
        Fit(tipIcon.rectTransform, 16, 16, 50, 50);
        var divider = Place("Divider", tooltip, 78, 16, 1.5f, 50);
        divider.gameObject.AddComponent<Image>().color = new Color(.37f, .15f, .22f, .22f);
        tipName = GameplayHUDStyle.HudText("Name", tooltip, "", 21, Vector2.zero, Vector2.zero, true);
        Fit(tipName.rectTransform, 92, 12, 186, 30); tipName.alignment = TextAlignmentOptions.Left; tipName.textWrappingMode = TextWrappingModes.NoWrap;
        tipName.overflowMode = TextOverflowModes.Ellipsis;
        tipCount = GameplayHUDStyle.HudText("Count", tooltip, "", 16, Vector2.zero, Vector2.zero);
        Fit(tipCount.rectTransform, 92, 40, 186, 24); tipCount.alignment = TextAlignmentOptions.Left; tipCount.color = GameplayHUDStyle.HudInkSoft;
        tipBody = GameplayHUDStyle.HudText("Description", tooltip, "", 14.5f, Vector2.zero, Vector2.zero);
        Fit(tipBody.rectTransform, 16, 74, 258, 36); tipBody.alignment = TextAlignmentOptions.TopLeft; tipBody.textWrappingMode = TextWrappingModes.Normal;
        tipBody.overflowMode = TextOverflowModes.Ellipsis;
        tipMeta = GameplayHUDStyle.HudText("Meta", tooltip, "", 13, Vector2.zero, Vector2.zero);
        Fit(tipMeta.rectTransform, 16, 108, 258, 18); tipMeta.alignment = TextAlignmentOptions.Left; tipMeta.color = GameplayHUDStyle.HudInkSoft;
        foreach (var graphic in tooltip.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        tooltip.gameObject.SetActive(false);
    }

    SlotView ViewFor(int index) { foreach (var v in slotViews) if (v.Index == index) return v; return null; }

    int TooltipIndex => hoveredIndex >= 0 ? hoveredIndex : selectedIndex;

    void RefreshTooltip()
    {
        if (tooltip == null) return;
        int index = TooltipIndex;
        var s = inventory.GetSlot(index);
        bool valid = s?.item != null && s.count > 0 && ViewFor(index) is { } view && view.Root.activeSelf && dragGhost == null;
        tooltip.gameObject.SetActive(valid);
        if (!valid) return;
        int toolLevel = ToolProgression.ItemLevel(s.item, status);
        tipIcon.sprite = s.item.icon; tipIcon.enabled = tipIcon.sprite != null;
        tipName.text = s.item.itemName + (toolLevel > 0 && !s.item.IsSprinkler ? $" Lv.{toolLevel}" : "");
        tipCount.text = "×" + s.count;
        string text = s.item.inventoryDescription;
        if (s.item.IsSprinkler) text = ToolProgression.DescribeSprinkler(toolLevel);
        else if (toolLevel > 0) text = ToolProgression.Describe(s.item.equippedTool, toolLevel);
        if (s.item.category == ItemCategory.Fish) text = $"Ukuran {s.fishSizeCm:0.#} cm. " + text;
        tipBody.text = text;
        string meta = s.qualityStars > 0 ? $"Kualitas {s.qualityStars}/5" : "";
        if (s.item.CanSellAtMarket)
            meta += (meta.Length > 0 ? "   •   " : "") + $"Jual {Format(s.item.GetMarketSellPrice(s.qualityStars, s.fishSizeCm))} G";
        tipMeta.text = meta;
        tooltip.sizeDelta = new Vector2(290f, meta.Length > 0 ? 132f : 112f);
        PlaceTooltip();
    }

    void PlaceTooltip()
    {
        if (tooltip == null || !tooltip.gameObject.activeSelf) return;
        int index = TooltipIndex;
        var target = ViewFor(index);
        if (target == null) return;
        var corners = new Vector3[4];
        ((RectTransform)target.Root.transform).GetWorldCorners(corners);
        float scale = canvas != null ? canvas.scaleFactor : 1f;
        // Beside the bag (outside the card), level with the slot, like a speech bubble.
        var cardCorners = new Vector3[4]; card.GetWorldCorners(cardCorners);
        Vector3 anchor = new(cardCorners[2].x + 18f * scale, (corners[0].y + corners[1].y) * .5f, 0f);
        // Keep it on screen vertically.
        float half = tooltip.sizeDelta.y * .5f * scale;
        anchor.y = Mathf.Clamp(anchor.y, half + 8f, Screen.height - half - 8f);
        tooltip.position = anchor;
    }

    public void SetHoveredSlot(int index, bool hovered)
    {
        if (hovered) hoveredIndex = index;
        else if (hoveredIndex == index) hoveredIndex = -1;
        RefreshTooltip();
    }

    void Refresh()
    {
        if (inventory == null) return;
        if (panel == null || slotViews.Count != inventory.MainCapacity) RebuildUI();
        int bagUsed = 0;
        for (int i = inventory.HotbarSlotCount; i < inventory.Capacity; i++) { var b = inventory.GetSlot(i); if (b?.item != null && b.count > 0) bagUsed++; }
        capacityText.text = $"{bagUsed} / {inventory.MainCapacity}";
        int visible = 0;
        for (int i = 0; i < slotViews.Count; i++)
        {
            var v = slotViews[i]; var s = inventory.GetSlot(v.Index); bool valid = s?.item != null && s.count > 0;
            bool show = filter == 0 || (valid && Matches(s.item)); v.Root.SetActive(show); if (show) visible++;
            v.Icon.sprite = valid ? s.item.icon : null; v.Icon.enabled = v.Icon.sprite != null;
            v.Name.text = valid && s.item.icon == null ? s.item.itemName : "";
            v.Count.text = valid && s.count > 1 ? s.count.ToString() : "";
            v.Key.text = "";
            bool selected = v.Index == selectedIndex;
            v.Selection.SetActive(selected);
            var fillRect = v.Fill.rectTransform;
            fillRect.offsetMin = selected ? new Vector2(3f, 3f) : Vector2.zero; fillRect.offsetMax = selected ? new Vector2(-3f, -3f) : Vector2.zero;
            v.Fill.color = valid ? SlotColor : SlotEmpty;
        }
        emptyText.gameObject.SetActive(visible == 0);
        for (int i = 0; i < filterLabels.Count; i++)
        {
            filterLabels[i].fontStyle = i == filter ? FontStyles.Bold : FontStyles.Normal;
            filterLabels[i].color = i == filter ? Cream : CreamSoft;
            filterLines[i].gameObject.SetActive(i == filter);
        }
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
        panel = null; canvasObject = null; tooltip = null; slotViews.Clear(); filterLabels.Clear(); filterLines.Clear(); hoveredIndex = -1; BuildUI();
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
        SaveLoadFeedback.Instance?.ShowMessage("Perlu slot kosong untuk membagi stack.");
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
        var box = GameplayHUDStyle.Rect("Dialog", blocker, new Vector2(.5f, .5f), new Vector2(.5f, .5f)); box.sizeDelta = new Vector2(440f, 210f);
        GameplayHUDStyle.HudCard(box, 18f, Cream);
        var message = GameplayHUDStyle.HudText("Message", box, $"Buang {s.item.itemName} ×{amount}?\n<size=17>Item akan dihapus dari tas.</size>", 23, new Vector2(.07f, .40f), new Vector2(.93f, .90f));
        message.alignment = TextAlignmentOptions.Center; message.textWrappingMode = TextWrappingModes.Normal;
        DialogButton(box, "Cancel", "Batal", new Vector2(.07f, .10f), new Vector2(.46f, .32f), PanelColor).onClick.AddListener(CancelDiscard);
        DialogButton(box, "Confirm", "Buang", new Vector2(.54f, .10f), new Vector2(.93f, .32f), new Color(.62f, .25f, .22f, 1f)).onClick.AddListener(() =>
        {
            if (GameplayPauseMenu.BlocksGameplayInput) return;
            if (inventory.GetSlot(index) == snapshot && snapshot.count == amount) inventory.RemoveFromSlot(index, amount);
            CancelDiscard(); Refresh();
        });
    }
    static Button DialogButton(Transform parent, string name, string text, Vector2 min, Vector2 max, Color color)
    {
        var r = GameplayHUDStyle.Rect(name, parent, min, max);
        var fill = GameplayHUDStyle.Surface(r, color, 10f); fill.raycastTarget = true;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = fill; GameplayHUDStyle.ButtonStates(b);
        r.gameObject.AddComponent<MainMenuButtonAudio>();
        var label = GameplayHUDStyle.Text("Label", r, text, 18, Vector2.zero, Vector2.one); label.alignment = TextAlignmentOptions.Center; label.color = Cream;
        return b;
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
        draggedSlotIndex = -1; if (dragGhost != null) Destroy(dragGhost); dragGhost = null;
        if (panel != null) RefreshTooltip();
    }

    // Top-left based placement inside a parent (x right, y down), in reference pixels.
    static RectTransform Place(string name, Transform parent, float x, float y, float width, float height)
    {
        var r = GameplayHUDStyle.Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1));
        Fit(r, x, y, width, height); return r;
    }
    static void Fit(RectTransform r, float x, float y, float width, float height)
    {
        r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, 1);
        r.sizeDelta = new Vector2(width, height); r.anchoredPosition = new Vector2(x, -y);
    }
    static Image Artwork(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
    {
        var r = GameplayHUDStyle.Rect(name, parent, min, max); var img = r.gameObject.AddComponent<Image>();
        img.sprite = sprite; img.enabled = sprite != null; img.preserveAspect = true; img.raycastTarget = false; return img;
    }
    static string Format(long value) => value.ToString("N0", Indonesian);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetInputFrame() => closedFrame = -1;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInventoryUIExists()
    { if (FindFirstObjectByType<InventoryUI>() == null) { var inv = FindFirstObjectByType<Inventory>(); if (inv != null) inv.gameObject.AddComponent<InventoryUI>(); } }
    sealed class SlotView
    { public int Index; public GameObject Root, Selection; public MainMenuRoundedImage Fill; public Image Icon; public TMP_Text Name, Count, Key; }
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
