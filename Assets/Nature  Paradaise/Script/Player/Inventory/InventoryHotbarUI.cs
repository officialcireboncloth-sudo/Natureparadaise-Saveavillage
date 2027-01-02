using System;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hotbar mengikuti slot Inventory, dengan icon, jumlah stack dan info alat terpilih.
/// sehingga stack, perpindahan item, dan Save/Load memakai satu sumber data.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Inventory))]
public sealed class InventoryHotbarUI : MonoBehaviour
{
    static InventoryHotbarUI instance;
    [SerializeField] bool referenceHUDStyle = true;
    [Header("Optional PNG Sprites")]
    [SerializeField] Sprite hotbarPanelSprite;
    [SerializeField] Sprite slotSprite;
    [SerializeField] Sprite selectedSlotSprite;

    [Header("Minimalist Fallback Colors")]
    [SerializeField] Color panelColor = new(0.025f, 0.032f, 0.045f, 0.92f);
    [SerializeField] Color slotColor = new(0.10f, 0.12f, 0.16f, 0.96f);
    [SerializeField] Color selectedColor = new(0.18f, 0.72f, 0.82f, 1f);

    Inventory inventory;
    PlayerToolHotbar toolHotbar;
    PlayerStatusSystem status;
    PlayerHeldTools heldTools;
    PlayerToolVisualCatalog toolVisuals;
    PlayerEatingSystem eatingSystem;
    FishingSystem fishingSystem;
    WateringCanSystem wateringCan;
    readonly List<SlotView> views = new();
    TMP_Text actionHint;
    RectTransform hintRoot;
    RectTransform waterFill;
    RectTransform tooltip, tooltipPointer;
    int hoveredSlot = -1;
    TMP_Text tooltipText;
    const float SlotStride = 96f;
    Image emptyHandsBackground;
    CanvasGroup pauseVisibility;
    bool hotSpringContext;
    int selectedIndex;

    public int SelectedIndex => selectedIndex;
    public ItemStack SelectedStack => inventory != null ? inventory.GetSlot(selectedIndex) : null;
    public ItemSO SelectedItem => SelectedStack?.item;
    public event Action<int> SelectionChanged;
    float PanelWidth => inventory.HotbarSlotCount * 96f - 8f + 20f + 96f;

    void Awake()
    {
        instance = this;
        inventory = GetComponent<Inventory>();
        status = GetComponent<PlayerStatusSystem>();
        heldTools = GetComponent<PlayerHeldTools>();
        toolHotbar = GetComponent<PlayerToolHotbar>();
        if (toolHotbar == null) toolHotbar = gameObject.AddComponent<PlayerToolHotbar>();
        eatingSystem = GetComponent<PlayerEatingSystem>();
        fishingSystem = GetComponent<FishingSystem>();
        wateringCan = GetComponent<WateringCanSystem>();
        if (wateringCan == null) wateringCan = gameObject.AddComponent<WateringCanSystem>();
    }

    void OnEnable()
    {
        GameplayUISettings.Applied += Refresh;
        if (inventory != null) inventory.OnInventoryChanged += Refresh;
        if (wateringCan != null) wateringCan.Changed += RefreshActionHint;
        if (toolHotbar != null) toolHotbar.SelectionChanged += ToolChanged;
        if (status != null) status.ToolLevelChanged += ToolLevelChanged;
        // The first scene can be MainMenu. Attach to the player when their hotbar actually loads.
        if (Application.isPlaying && !TryGetComponent<HeldItemPlacementSystem>(out _))
            gameObject.AddComponent<HeldItemPlacementSystem>();
    }

    void OnDisable()
    {
        GameplayUISettings.Applied -= Refresh;
        if (inventory != null) inventory.OnInventoryChanged -= Refresh;
        if (wateringCan != null) wateringCan.Changed -= RefreshActionHint;
        if (toolHotbar != null) toolHotbar.SelectionChanged -= ToolChanged;
        if (status != null) status.ToolLevelChanged -= ToolLevelChanged;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Start()
    {
        // Pastikan data inventory siap terlepas dari urutan Start antar-komponen.
        inventory.EnsureStartupLoadout();
        BuildUI();
        // Start with empty hands (the "0" slot); the player picks a tool from the hotbar.
        ClearSelection();
    }

    void Update()
    {
        if (fishingSystem == null) fishingSystem = GetComponent<FishingSystem>();
        bool hidden = CompanionCommandPanel.IsOpen || NPCGiftUI.Active != null || DataDrivenModal.Active != null || GameplayPauseMenu.IsOpen || (fishingSystem != null && fishingSystem.isActiveAndEnabled && fishingSystem.State != FishingState.Idle);
        bool bathing = HotSpringUI.Active != null;
        if (pauseVisibility != null) { pauseVisibility.alpha = hidden ? 0f : bathing ? .45f : 1f; pauseVisibility.interactable = !hidden && !bathing; pauseVisibility.blocksRaycasts = !hidden && !bathing; }
        if (hotSpringContext != bathing) { hotSpringContext = bathing; RefreshActionHint(); }
        if ((hidden || bathing) && hoveredSlot >= 0) SetHoveredSlot(hoveredSlot, false);
        // Tooltip only while the cursor is over a hotbar slot.
        if (tooltip != null) tooltip.gameObject.SetActive(!hidden && !bathing && !string.IsNullOrEmpty(tooltipText.text));
        if (WorldInteractionPrompt.IsSuppressed) return;
        if (GameplayInput.GetKeyDown(KeyCode.Alpha0)) ClearSelection();
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha1)) ToggleSlot(0);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha2)) ToggleSlot(1);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha3)) ToggleSlot(2);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha4)) ToggleSlot(3);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha5)) ToggleSlot(4);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha6)) ToggleSlot(5);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha7)) ToggleSlot(6);
        else if (GameplayInput.GetKeyDown(KeyCode.Alpha8)) ToggleSlot(7);
    }

    /// <summary>Selects a slot without toggling; inventory moves and startup can safely reselect it.</summary>
    public void SelectSlot(int index)
    {
        int next = Mathf.Clamp(index, 0, inventory.HotbarSlotCount - 1);
        if (selectedIndex != next) toolHotbar.CancelCurrentAction();
        selectedIndex = next;
        EquipSelectedItem();
        RefreshActionHint();
        Refresh();
        SelectionChanged?.Invoke(selectedIndex);
    }

    /// <summary>Click/tap or press the active slot again to put its item away.</summary>
    public void ToggleSlot(int index)
    {
        if (index < 0 || index >= inventory.HotbarSlotCount) return;
        if (index == selectedIndex) ClearSelection();
        else SelectSlot(index);
    }

    /// <summary>Unequips the selected item without moving or removing any inventory stack.</summary>
    public void ClearSelection()
    {
        toolHotbar.CancelCurrentAction();
        selectedIndex = -1;
        eatingSystem?.SetSelectedFood(null);
        EquipSelectedItem();
        Refresh();
        SelectionChanged?.Invoke(-1);
    }

    public void Refresh()
    {
        if (inventory == null || views.Count == 0) return;
        for (int i = 0; i < views.Count; i++)
        {
            SlotView view = views[i];
            bool selected = i == selectedIndex;
            view.Background.sprite = selected && selectedSlotSprite != null ? selectedSlotSprite : slotSprite;
            view.Background.type = view.Background.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            view.Background.color = referenceHUDStyle ? selected ? GameplayHUDStyle.HudSlotSelected : Color.clear : selected ? selectedColor : slotColor;
            if (view.Background is MainMenuRoundedImage rounded)
            {
                StyleSlotRim(rounded, selected);
            }

            ItemStack stack = inventory.GetSlot(i);
            bool hasItem = stack?.item != null && stack.count > 0;
            Sprite icon = hasItem ? ResolveIcon(stack.item) : null;
            view.Icon.enabled = icon != null;
            view.Icon.sprite = icon;
            view.Label.text = hasItem && stack.count > 1 ? stack.count.ToString() : "";
            // Stars in a row under the picture; the number goes up meanwhile.
            int stars = hasItem ? stack.qualityStars : 0; MenuStage.Stars(view.Stars, stars, 11f, GameLook.Gold);
            view.Icon.rectTransform.anchoredPosition = new Vector2(0f, stars > 0 ? 2f : -3f);
            view.Label.color = selected ? GameLook.Brown : GameplayHUDStyle.HudInk;
            view.Label.alignment = stars > 0 ? TextAlignmentOptions.TopRight : TextAlignmentOptions.BottomRight;
            int level = hasItem ? ToolProgression.ItemLevel(stack.item, status) : 0;
            view.Level.transform.parent.gameObject.SetActive(!referenceHUDStyle && level > 0);
            view.Level.text = level > 0 ? $"Lv.{level}" : "";
            view.Level.color = level > 1 ? new Color(1f, .84f, .5f) : Color.white;
            view.Fallback.text = hasItem && icon == null && GameplayUISettings.Current.showItemNames ? stack.DisplayName : "";
        }
        EquipSelectedItem();
        if (emptyHandsBackground != null)
            emptyHandsBackground.color = selectedIndex < 0
                ? referenceHUDStyle ? GameplayHUDStyle.HudSlotSelected : selectedColor
                : referenceHUDStyle ? Color.clear : slotColor;
        if (emptyHandsBackground is MainMenuRoundedImage emptyRim) StyleSlotRim(emptyRim, selectedIndex < 0);
        RefreshActionHint();
    }

    void StyleSlotRim(MainMenuRoundedImage rounded, bool selected)
    {
        rounded.radius = 12f;
        rounded.borderColor = Color.clear;
        rounded.borderWidth = 0f;
        rounded.SetVerticesDirty();
    }

    void EquipSelectedItem()
    {
        ItemStack stack = inventory.GetSlot(selectedIndex);
        PlayerToolType selectedTool = PlayerToolType.None;
        if (stack?.item != null)
        {
            selectedTool = stack.item.equippedTool;
            if (selectedTool == PlayerToolType.None && stack.item.category == ItemCategory.Seed)
                selectedTool = PlayerToolType.Seed;
            if (stack.item.category == ItemCategory.Food)
                eatingSystem?.SetSelectedFood(stack.item);
        }
        toolHotbar.SelectTool(selectedTool);
    }

    void ToolChanged(PlayerToolType tool) => RefreshActionHint();
    void ToolLevelChanged(PlayerToolType tool) => Refresh();

    Sprite ResolveIcon(ItemSO item)
    {
        if (item.equippedTool == PlayerToolType.None || status == null) return item.icon;
        int level = status.GetToolLevel(item.equippedTool);
        if (level < 2) return item.icon;
        toolVisuals ??= heldTools != null && heldTools.Catalog != null ? heldTools.Catalog :
            Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath);
        return toolVisuals?.Find(item.equippedTool)?.IconForLevel(level) ?? item.icon;
    }

    void RefreshActionHint()
    {
        if (HotSpringUI.Active != null) { if (hintRoot != null) hintRoot.gameObject.SetActive(false); return; }
        if (actionHint == null || toolHotbar == null) return;
        ItemSO item = SelectedItem;
        if (hintRoot != null) hintRoot.gameObject.SetActive(false);
        if (fishingSystem == null) fishingSystem = GetComponent<FishingSystem>();
        string itemName = item != null ? item.itemName : "Tangan Kosong";
        if (toolHotbar.SelectedTool != PlayerToolType.None && (item == null || item.equippedTool != toolHotbar.SelectedTool)) itemName = PlayerToolHotbar.GetDisplayName(toolHotbar.SelectedTool);
        int level = ToolProgression.ItemLevel(item, status);
        if (level > 0 && item.equippedTool != PlayerToolType.None)
            itemName += $" Lv.{level}";
        string action = ActionFor(item, toolHotbar.SelectedTool, level);
        actionHint.text = toolHotbar.SelectedTool == PlayerToolType.WateringCan && wateringCan != null
            ? $"{itemName}\n{wateringCan.CurrentWater} / {wateringCan.MaximumWater}   <size=70%>Air · F: Siram</size>"
            : $"{itemName}\n<size=70%>{action}</size>";
        RefreshHoverTooltip();
    }

    string ActionFor(ItemSO item, PlayerToolType tool, int level)
    {
        AnimalCareCatalog animalCare = AnimalCareCatalog.Load();
        return tool switch
        {
            PlayerToolType.Hoe => level >= 2 ? "F: cangkul hingga 3 petak" : "F: cangkul 1 petak",
            PlayerToolType.Seed => "F: tanam bibit",
            PlayerToolType.WateringCan => GetWateringCanHint(),
            PlayerToolType.Fertilizer => "F: pupuk tanah",
            PlayerToolType.Sickle => level >= 2 ? "F: sabit area lebih luas" : "F: sabit rumput atau tanaman",
            PlayerToolType.Hammer => level >= 2 ? "F: pecahkan batu  ·  Daya 2×" : "F: pecahkan batu",
            PlayerToolType.Axe => level >= 2 ? "F: tebang pohon  ·  Daya 2×" : "F: tebang pohon",
            PlayerToolType.FishingRod => "Cari riak berikon kail di tepi air",
            PlayerToolType.CropBooster => "F: gunakan crop booster",
            PlayerToolType.Shears => "Dekati domba lalu G: cukur bulu",
            PlayerToolType.Milker => "Dekati sapi/kambing lalu F / G: perah susu",
            PlayerToolType.Pitchfork => "E / tap: serok kotoran · 1 detik → Compost x1",
            PlayerToolType.Flashlight => Flashlight.SwitchedOn ? "F: matikan senter" : "F: nyalakan senter",
            PlayerToolType.Bow => "F: ketuk panah cepat  ·  tahan panah kuat",
            PlayerToolType.Spear => "F: ketuk menusuk  ·  tahan lalu lepas melempar",
            PlayerToolType.Slingshot => "F: ketuk tembak cepat  ·  tahan tembak kuat",
            _ when item != null && item.IsAnimalMedicine => "Dekati hewan sakit lalu tekan F: Give Medicine",
            _ when item != null && item.IsFishingBait =>
                fishingSystem != null && fishingSystem.EquippedBait == item
                    ? "F: lepas bait dari Fishing Rod"
                    : "F: pasang bait pada Fishing Rod",
            _ when FeedTypes.Kind(item)==FeedKind.Livestock => "F: isi Pakan Hewan di tempat pakan ternak",
            _ when FeedTypes.Kind(item)==FeedKind.Poultry => "F: isi Pakan Unggas di tempat pakan ayam/bebek",
            _ when FeedTypes.Kind(item)==FeedKind.Fish => "F: tabur Pakan Ikan ke kolam",
            _ when item != null && animalCare != null && item == animalCare.treat => "Dekati hewan lalu tekan F: beri treat",
            _ when item != null && item.IsSprinkler => $"P: pasang  ·  {FarmPlacement.CoverageCount(level)} petak/hari",
            _ when item != null && item.category == ItemCategory.Food => "C: makan item terpilih",
            _ when item != null && item.treeDefinition != null && item.canPlaceInWorld => "P / F: tanam bibit pohon  |  G: simpan ke tas",
            _ when item != null && item.canPlaceInWorld && item.canDropToWorld => "P: letakkan  |  G: simpan ke tas",
            _ when item != null && item.canPlaceInWorld => "P: letakkan  |  G: simpan ke tas",
            _ when item != null && item.canDropToWorld => "P: letakkan  |  G: simpan ke tas",
            _ => "Pilih slot 1–8 untuk melihat aksi"
        };
    }

    static readonly System.Text.RegularExpressions.Regex KeyPrefix =
        new(@"^\s*([A-Za-z0-9]+(?:\s*/\s*[A-Za-z0-9 ]+?)?)\s*:\s*(.+)$");

    /// <summary>Name in plum, the key in a honey-gold chip, then the action — sized to its text, above the selected slot.</summary>
    /// <summary>Tooltip follows the slot under the cursor (hover only); hidden when the cursor is off the hotbar.</summary>
    void RefreshHoverTooltip()
    {
        if (tooltip == null || inventory == null) return;
        if (hoveredSlot < 0) { tooltipText.text = ""; return; }
        if (hoveredSlot >= inventory.HotbarSlotCount) { UpdateTooltip("Tangan Kosong", "0: simpan alat di tas"); return; }
        ItemStack stack = inventory.GetSlot(hoveredSlot);
        ItemSO item = stack?.item != null && stack.count > 0 ? stack.item : null;
        if (item == null) { UpdateTooltip("Slot kosong", ""); return; }
        PlayerToolType tool = item.equippedTool;
        if (tool == PlayerToolType.None && item.category == ItemCategory.Seed) tool = PlayerToolType.Seed;
        int level = ToolProgression.ItemLevel(item, status);
        string name = level > 0 && item.equippedTool != PlayerToolType.None ? $"{item.itemName} Lv.{level}" : item.itemName;
        string action = tool == PlayerToolType.WateringCan && wateringCan != null
            ? $"F: siram  ·  Air {wateringCan.CurrentWater}/{wateringCan.MaximumWater}"
            : ActionFor(item, tool, level);
        UpdateTooltip(name, action);
    }

    internal void SetHoveredSlot(int index, bool entered)
    {
        if (entered) hoveredSlot = index;
        else if (hoveredSlot == index) hoveredSlot = -1;
        else return;
        RefreshHoverTooltip();
    }

    void UpdateTooltip(string name, string action)
    {
        if (tooltip == null) return;
        string line = $"<b>{name}</b>";
        if (!string.IsNullOrEmpty(action))
        {
            var match = KeyPrefix.Match(action);
            line += match.Success
                ? $"   <color=#A8701C><b>[{match.Groups[1].Value.Trim()}]</b></color> {match.Groups[2].Value}"
                : $"   <color=#8E6468>{action}</color>";
        }
        tooltipText.text = line;
        float width = Mathf.Clamp(tooltipText.GetPreferredValues(line, 900f, 40f).x + 40f, 150f, 620f);
        tooltip.sizeDelta = new Vector2(width, 48f);
        PlaceTooltip();
    }

    void PlaceTooltip()
    {
        if (tooltip == null || inventory == null) return;
        int index = Mathf.Max(0, hoveredSlot);
        float slotCentre = -PanelWidth * .5f + 10f + index * SlotStride + 44f;
        // Keep the pill on screen at the hotbar ends.
        float half = tooltip.sizeDelta.x * .5f, limit = PanelWidth * .5f + 120f;
        float x = Mathf.Clamp(slotCentre, -limit + half, limit - half);
        tooltip.anchoredPosition = new Vector2(x, 36f + 108f + 12f);
        tooltipPointer.anchoredPosition = new Vector2(slotCentre - x, 0f);
    }

    string GetWateringCanHint()
    {
        return wateringCan != null
            ? $"F: siram tanah atau tanaman  |  Air {wateringCan.CurrentWater}/{wateringCan.MaximumWater}"
            : "F: siram tanah atau tanaman  |  Air 100/100";
    }

    /// <summary>Memakai panel petunjuk hotbar untuk feedback agar tidak muncul dua kotak UI.</summary>
    public static bool TryShowTemporaryMessage(string message, float duration)
    {
        if(string.IsNullOrWhiteSpace(message))return false;
        GameplayInfoPanel.Notify(message,duration);
        return true;
    }
    void BuildUI()
    {
        int count = inventory.HotbarSlotCount;
        const float slotWidth = 88f;
        const float slotHeight = 88f;
        const float gap = 8f;
        float totalWidth = PanelWidth;

        GameObject canvasObject = new("InventoryHotbarCanvas_Runtime", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        pauseVisibility = canvasObject.AddComponent<CanvasGroup>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 235;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f) / .82f;
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform safe = GameplayHUDStyle.Rect("Safe Area", canvasObject.transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        canvasObject.transform.SetParent(transform, false);

        RectTransform hintPanel = CreateRect("Selected Tool Info", safe);
        hintRoot = hintPanel;
        hintPanel.anchorMin = hintPanel.anchorMax = new Vector2(0.5f, 0f);
        hintPanel.pivot = new Vector2(0f, 0f);
        hintPanel.anchoredPosition = new Vector2(0f, 160f);
        hintPanel.sizeDelta = new Vector2(300f, 82f);
        Image hintBackground = GameplayHUDStyle.Surface(hintPanel, GameplayHUDStyle.Panel);
        hintBackground.raycastTarget = false;
        actionHint = CreateRect("ActionText", hintPanel).gameObject.AddComponent<TextMeshProUGUI>();
        actionHint.rectTransform.anchorMin = Vector2.zero;
        actionHint.rectTransform.anchorMax = Vector2.one;
        actionHint.rectTransform.offsetMin = new Vector2(14f, 16f);
        actionHint.rectTransform.offsetMax = new Vector2(-14f, -6f);
        actionHint.font = GameLook.Font;
        actionHint.fontSize = 20f;
        actionHint.color = Color.white;
        actionHint.alignment = TextAlignmentOptions.Center;
        actionHint.textWrappingMode = TextWrappingModes.Normal;
        actionHint.enableAutoSizing = true; actionHint.fontSizeMin = 12; actionHint.fontSizeMax = 20;
        actionHint.raycastTarget = false;

        RectTransform waterTrack = GameplayHUDStyle.Rect("Water Gauge", hintPanel, new(.08f,.07f), new(.92f,.13f));
        GameplayHUDStyle.Surface(waterTrack, new Color(.08f,.16f,.20f,.9f), 3);
        waterFill = GameplayHUDStyle.Rect("Fill", waterTrack, Vector2.zero, Vector2.one);
        GameplayHUDStyle.Surface(waterFill, GameplayHUDStyle.Accent, 3).borderWidth = 0;

        RectTransform panel = CreateRect("HotbarPanel", safe);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, 36f);
        panel.sizeDelta = new Vector2(totalWidth, slotHeight + 20f);
        GameplayInfoPanel.RegisterTools(panel);

        // Tooltip pill above the selected slot: "Cangkul Lv.1  [F] cangkul 1 petak".
        tooltip = CreateRect("Selected Slot Tooltip", safe);
        tooltip.anchorMin = tooltip.anchorMax = new Vector2(.5f, 0f);
        tooltip.pivot = new Vector2(.5f, 0f);
        tooltip.sizeDelta = new Vector2(260f, 48f);
        GameplayHUDStyle.HudCard(tooltip, 20f);
        tooltipPointer = CreateRect("Pointer Anchor", tooltip);
        tooltipPointer.anchorMin = tooltipPointer.anchorMax = new Vector2(.5f, 0f);
        tooltipPointer.sizeDelta = Vector2.zero;
        tooltipPointer.SetAsFirstSibling();
        var notch = GameplayHUDStyle.Rect("Notch", tooltipPointer, new Vector2(.5f, .5f), new Vector2(.5f, .5f));
        notch.sizeDelta = new Vector2(15f, 15f);
        notch.anchoredPosition = new Vector2(0f, 1f);
        notch.localRotation = Quaternion.Euler(0f, 0f, 45f);
        var notchFill = GameplayHUDStyle.Surface(notch, GameplayHUDStyle.HudPaper, 2f);
        notchFill.borderWidth = 0f;
        tooltipText = GameplayHUDStyle.HudText("Tooltip", tooltip, "", 20f, Vector2.zero, Vector2.one);
        tooltipText.rectTransform.offsetMin = new Vector2(18f, 4f);
        tooltipText.rectTransform.offsetMax = new Vector2(-18f, -4f);
        tooltipText.alignment = TextAlignmentOptions.Center;
        tooltipText.textWrappingMode = TextWrappingModes.NoWrap;
        tooltipText.richText = true;
        tooltipText.enableAutoSizing = true; tooltipText.fontSizeMin = 15f; tooltipText.fontSizeMax = 20f;
        GameplayInfoPanel.RegisterTools(tooltip);
        Image panelImage = hotbarPanelSprite != null ? panel.gameObject.AddComponent<Image>() : referenceHUDStyle ? GameplayHUDStyle.HudCard(panel, 22f, new Color(.085f, .070f, .068f, .66f)) : GameplayHUDStyle.Surface(panel, GameplayHUDStyle.Panel);
        panelImage.sprite = hotbarPanelSprite;
        panelImage.type = hotbarPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        if (!referenceHUDStyle || hotbarPanelSprite != null) panelImage.color = referenceHUDStyle ? GameplayHUDStyle.Panel : panelColor;

        for (int i = 0; i < count; i++)
        {
            int captured = i;
            RectTransform slot = CreateRect($"QuickSlot_{i + 1}", panel);
            slot.anchorMin = slot.anchorMax = new Vector2(0f, 0.5f);
            slot.pivot = new Vector2(0f, 0.5f);
            slot.anchoredPosition = new Vector2(10f + i * (slotWidth + gap), 0f);
            slot.sizeDelta = new Vector2(slotWidth, slotHeight);
            Image background = slotSprite != null ? slot.gameObject.AddComponent<Image>() : GameplayHUDStyle.Surface(slot, GameplayHUDStyle.Slot);
            Button button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            // Selection is owned by selectedIndex, not the EventSystem's last focused button.
            // HUD surfaces default to decorative/non-raycastable, but these are actual controls.
            background.raycastTarget = true;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => { if (!WorldInteractionPrompt.IsSuppressed) ToggleSlot(captured); });
            slot.gameObject.AddComponent<HotbarSlotHover>().Init(this, captured);
            // While the bag is open, hotbar slots exchange items with it by drag & drop.
            slot.gameObject.AddComponent<InventorySlotDragHandler>().Initialize(GetComponent<InventoryUI>(), captured);
            GameplayHUDStyle.HudText("Key", slot, (i + 1).ToString(), 17, new(.09f,.72f), new(.4f,.98f), true).color = GameplayHUDStyle.HudInkSoft;

            RectTransform iconRect = CreateRect("Icon", slot);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(.5f, .5f);
            iconRect.pivot = new Vector2(.5f, .5f);
            iconRect.anchoredPosition = new Vector2(0f, -3f);
            iconRect.sizeDelta = new Vector2(58f, 58f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            TextMeshProUGUI label = CreateRect("Label", slot).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 3f);
            label.rectTransform.offsetMax = new Vector2(-5f, -5f);
            label.font = GameLook.Font;
            label.fontSize = 18f;
            label.fontStyle = FontStyles.Bold;
            label.color = GameplayHUDStyle.HudInk;
            label.alignment = TextAlignmentOptions.BottomRight;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            TMP_Text fallback = GameplayHUDStyle.HudText("Missing Icon Item Name", slot, "", 15, new(.08f,.15f), new(.92f,.75f));
            fallback.alignment = TextAlignmentOptions.Center;
            var badge = GameplayHUDStyle.Rect("Tool Level Badge", slot, new(.47f,.72f), new(.96f,.96f));
            GameplayHUDStyle.Surface(badge, GameLook.Solid, 6f).raycastTarget = false;
            TMP_Text level = GameplayHUDStyle.Text("Level", badge, "", 15, Vector2.zero, Vector2.one);
            level.fontStyle = FontStyles.Bold;
            level.alignment = TextAlignmentOptions.Center;
            level.raycastTarget = false;
            var starRow = GameplayHUDStyle.Rect("Stars", slot, new Vector2(.5f, 0f), new Vector2(.5f, 0f)); starRow.pivot = new Vector2(.5f, 0f); starRow.sizeDelta = new Vector2(59f, 11f); starRow.anchoredPosition = new Vector2(0f, 5f);
            views.Add(new SlotView(background, icon, label, fallback, level, starRow));
        }
        RectTransform emptyHands = CreateRect("EmptyHandsButton", panel);
        emptyHands.anchorMin = emptyHands.anchorMax = new Vector2(0f, .5f);
        emptyHands.pivot = new Vector2(0f, .5f);
        emptyHands.anchoredPosition = new Vector2(10f + count * (slotWidth + gap), 0f);
        emptyHands.sizeDelta = new Vector2(slotWidth, slotHeight);
        emptyHandsBackground = GameplayHUDStyle.Surface(emptyHands, GameplayHUDStyle.Slot);
        emptyHandsBackground.raycastTarget = true;
        Button emptyButton = emptyHands.gameObject.AddComponent<Button>();
        emptyButton.targetGraphic = emptyHandsBackground;
        emptyButton.transition = Selectable.Transition.None;
        emptyButton.navigation = new Navigation { mode = Navigation.Mode.None };
        emptyButton.onClick.AddListener(() => { if (!WorldInteractionPrompt.IsSuppressed) ClearSelection(); });
        emptyHands.gameObject.AddComponent<HotbarSlotHover>().Init(this, count);
        GameplayHUDStyle.HudText("Key", emptyHands, "0", 17, new(.09f,.72f), new(.4f,.98f), true).color = GameplayHUDStyle.HudInkSoft;
        Image handIcon = referenceHUDStyle ? GameplayHUDStyle.CozyImage("Hand", emptyHands, new(.5f,.5f), new(.5f,.5f)) : null;
        if (handIcon != null)
        {
            handIcon.rectTransform.sizeDelta = new Vector2(58f, 58f);
            handIcon.rectTransform.anchoredPosition = new Vector2(0f, -3f);
        }
        else
        {
            TMP_Text emptyLabel = GameplayHUDStyle.HudText("Label", emptyHands, "Tangan\nKosong", 19, new(.06f,.08f), new(.94f,.74f), true);
            emptyLabel.alignment = TextAlignmentOptions.Center;
        }
        // Thin painted dividers between slots instead of per-slot outlines.
        if (referenceHUDStyle)
            for (int i = 1; i <= count; i++)
            {
                RectTransform divider = CreateRect("Divider", panel);
                divider.anchorMin = divider.anchorMax = new Vector2(0f, .5f);
                divider.pivot = new Vector2(.5f, .5f);
                divider.anchoredPosition = new Vector2(10f + i * (slotWidth + gap) - gap * .5f, 0f);
                divider.sizeDelta = new Vector2(1.5f, slotHeight * .62f);
                divider.SetSiblingIndex(2);
                GameplayHUDStyle.Surface(divider, GameLook.Rule, 0f);
            }
        RefreshActionHint();
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject target = new(name, typeof(RectTransform));
        RectTransform rect = target.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureExists()
    {
        Inventory inventory = FindFirstObjectByType<Inventory>();
        if (inventory != null && inventory.GetComponent<InventoryHotbarUI>() == null)
            inventory.gameObject.AddComponent<InventoryHotbarUI>();
    }

    /// <summary>Cache background, icon, dan label satu slot hotbar.</summary>
    sealed class SlotView
    {
        public readonly Image Background;
        public readonly Image Icon;
        public readonly TMP_Text Label;
        public readonly TMP_Text Fallback;
        public readonly TMP_Text Level;
        public readonly RectTransform Stars;
        public SlotView(Image background, Image icon, TMP_Text label, TMP_Text fallback, TMP_Text level, RectTransform stars)
        {
            Background = background; Icon = icon; Label = label; Fallback = fallback; Level = level; Stars = stars;
        }
    }
}

/// <summary>Reports pointer enter/exit on a hotbar slot so the tooltip only shows on hover.</summary>
sealed class HotbarSlotHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    InventoryHotbarUI owner; int index;
    public void Init(InventoryHotbarUI hotbar, int slot) { owner = hotbar; index = slot; }
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData eventData) => owner?.SetHoveredSlot(index, true);
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData eventData) => owner?.SetHoveredSlot(index, false);
    void OnDisable() => owner?.SetHoveredSlot(index, false);
}
