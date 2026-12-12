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
    Image emptyHandsBackground;
    CanvasGroup pauseVisibility;
    bool hotSpringContext;
    int selectedIndex;

    public int SelectedIndex => selectedIndex;
    public ItemStack SelectedStack => inventory != null ? inventory.GetSlot(selectedIndex) : null;
    public ItemSO SelectedItem => SelectedStack?.item;
    public event Action<int> SelectionChanged;
    float PanelWidth => inventory.HotbarSlotCount * 96f - 8f + 20f + 136f;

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
        SelectSlot(0);
    }

    void Update()
    {
        if (fishingSystem == null) fishingSystem = GetComponent<FishingSystem>();
        bool hidden = CompanionCommandPanel.IsOpen || NPCGiftUI.Active != null || DataDrivenModal.Active != null || GameplayPauseMenu.IsOpen || (GetComponent<InventoryUI>()?.IsOpen ?? false) || (fishingSystem != null && fishingSystem.isActiveAndEnabled && fishingSystem.State != FishingState.Idle);
        bool bathing = HotSpringUI.Active != null;
        if (pauseVisibility != null) { pauseVisibility.alpha = hidden ? 0f : bathing ? .45f : 1f; pauseVisibility.interactable = !hidden && !bathing; pauseVisibility.blocksRaycasts = !hidden && !bathing; }
        if (hotSpringContext != bathing) { hotSpringContext = bathing; RefreshActionHint(); }
        if (!hidden && !bathing && actionHint != null) GameplayInfoPanel.RequestHint(this, actionHint.text);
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
            view.Background.color = referenceHUDStyle ? selected ? new Color(.40f,.49f,.34f,.72f) : GameplayHUDStyle.Slot : selected ? selectedColor : slotColor;
            if (view.Background is MainMenuRoundedImage rounded)
            {
                rounded.borderColor = Color.clear;
                rounded.borderWidth = 0f;
                rounded.SetVerticesDirty();
            }

            ItemStack stack = inventory.GetSlot(i);
            bool hasItem = stack?.item != null && stack.count > 0;
            Sprite icon = hasItem ? ResolveIcon(stack.item) : null;
            view.Icon.enabled = icon != null;
            view.Icon.sprite = icon;
            view.Label.text = hasItem && stack.count > 1 ? stack.count.ToString() : "";
            int level = hasItem ? ToolProgression.ItemLevel(stack.item, status) : 0;
            view.Level.transform.parent.gameObject.SetActive(level > 0);
            view.Level.text = level > 0 ? $"Lv.{level}" : "";
            view.Level.color = level > 1 ? new Color(1f, .84f, .5f) : Color.white;
            view.Fallback.text = hasItem && icon == null && GameplayUISettings.Current.showItemNames ? stack.DisplayName : "";
        }
        EquipSelectedItem();
        if (emptyHandsBackground != null)
            emptyHandsBackground.color = selectedIndex < 0
                ? referenceHUDStyle ? new Color(.40f,.49f,.34f,.72f) : selectedColor
                : referenceHUDStyle ? GameplayHUDStyle.Slot : slotColor;
        RefreshActionHint();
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
        AnimalCareCatalog animalCare = AnimalCareCatalog.Load();
        string itemName = item != null ? item.itemName : "Tangan Kosong";
        if (toolHotbar.SelectedTool != PlayerToolType.None && (item == null || item.equippedTool != toolHotbar.SelectedTool)) itemName = PlayerToolHotbar.GetDisplayName(toolHotbar.SelectedTool);
        int level = ToolProgression.ItemLevel(item, status);
        if (level > 0 && item.equippedTool != PlayerToolType.None)
            itemName += $" Lv.{level}";
        string action = toolHotbar.SelectedTool switch
        {
            PlayerToolType.Hoe => level >= 2 ? "F: cangkul hingga 3 petak" : "F: cangkul 1 petak",
            PlayerToolType.Seed => "F: tanam bibit",
            PlayerToolType.WateringCan => GetWateringCanHint(),
            PlayerToolType.Fertilizer => "F: pupuk tanah",
            PlayerToolType.Sickle => level >= 2 ? "F: sabit area lebih luas" : "F: sabit rumput atau tanaman",
            PlayerToolType.Hammer => level >= 2 ? "F: pecahkan batu  ·  Daya 2×" : "F: pecahkan batu",
            PlayerToolType.Axe => level >= 2 ? "F: tebang pohon  ·  Daya 2×" : "F: tebang pohon",
            PlayerToolType.FishingRod => $"Hold F: Power Cast / Release  |  Bait: {(fishingSystem != null ? fishingSystem.EquippedBaitLabel : "No Bait")}",
            PlayerToolType.CropBooster => "F: gunakan crop booster",
            PlayerToolType.Shears => "Dekati domba lalu G: cukur bulu",
            PlayerToolType.Milker => "Dekati sapi/kambing lalu F / G: perah susu",
            PlayerToolType.Pitchfork => "E / tap: serok kotoran · 1 detik → Compost x1",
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
            _ when item != null && item.treeDefinition != null && item.canPlaceInWorld => "P / F: tanam bibit pohon  |  G: jatuhkan",
            _ when item != null && item.canPlaceInWorld && item.canDropToWorld => "P: letakkan  |  G: jatuhkan  |  Shift: seluruh stack",
            _ when item != null && item.canPlaceInWorld => "P: letakkan item",
            _ when item != null && item.canDropToWorld => "G: jatuhkan item",
            _ => "Pilih slot 1–8 untuk melihat aksi"
        };
        actionHint.text = toolHotbar.SelectedTool == PlayerToolType.WateringCan && wateringCan != null
            ? $"{itemName}\n{wateringCan.CurrentWater} / {wateringCan.MaximumWater}   <size=70%>Air · F: Siram</size>"
            : $"{itemName}\n<size=70%>{action}</size>";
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
        actionHint.font = TMP_Settings.defaultFontAsset;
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
        Image panelImage = hotbarPanelSprite != null ? panel.gameObject.AddComponent<Image>() : GameplayHUDStyle.Surface(panel, GameplayHUDStyle.Panel);
        panelImage.sprite = hotbarPanelSprite;
        panelImage.type = hotbarPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
        panelImage.color = referenceHUDStyle ? GameplayHUDStyle.Panel : panelColor;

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
            GameplayHUDStyle.Text("Key", slot, (i + 1).ToString(), 18, new(.09f,.72f), new(.4f,.98f));

            RectTransform iconRect = CreateRect("Icon", slot);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(.5f, .5f);
            iconRect.pivot = new Vector2(.5f, .5f);
            iconRect.anchoredPosition = new Vector2(0f, -3f);
            iconRect.sizeDelta = new Vector2(62f, 62f);
            Image icon = iconRect.gameObject.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            TextMeshProUGUI label = CreateRect("Label", slot).gameObject.AddComponent<TextMeshProUGUI>();
            label.rectTransform.anchorMin = new Vector2(0f, 0f);
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(4f, 3f);
            label.rectTransform.offsetMax = new Vector2(-5f, -5f);
            label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = 18f;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.BottomRight;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            TMP_Text fallback = GameplayHUDStyle.Text("Missing Icon Item Name", slot, "", 15, new(.08f,.15f), new(.92f,.75f));
            fallback.alignment = TextAlignmentOptions.Center;
            var badge = GameplayHUDStyle.Rect("Tool Level Badge", slot, new(.47f,.72f), new(.96f,.96f));
            GameplayHUDStyle.Surface(badge, new Color(.08f,.13f,.12f,.94f), 5f).raycastTarget = false;
            TMP_Text level = GameplayHUDStyle.Text("Level", badge, "", 15, Vector2.zero, Vector2.one);
            level.fontStyle = FontStyles.Bold;
            level.alignment = TextAlignmentOptions.Center;
            level.raycastTarget = false;
            views.Add(new SlotView(background, icon, label, fallback, level));
        }
        RectTransform emptyHands = CreateRect("EmptyHandsButton", panel);
        emptyHands.anchorMin = emptyHands.anchorMax = new Vector2(0f, .5f);
        emptyHands.pivot = new Vector2(0f, .5f);
        emptyHands.anchoredPosition = new Vector2(10f + count * (slotWidth + gap), 0f);
        emptyHands.sizeDelta = new Vector2(128f, slotHeight);
        emptyHandsBackground = GameplayHUDStyle.Surface(emptyHands, GameplayHUDStyle.Slot);
        emptyHandsBackground.raycastTarget = true;
        Button emptyButton = emptyHands.gameObject.AddComponent<Button>();
        emptyButton.targetGraphic = emptyHandsBackground;
        emptyButton.transition = Selectable.Transition.None;
        emptyButton.navigation = new Navigation { mode = Navigation.Mode.None };
        emptyButton.onClick.AddListener(() => { if (!WorldInteractionPrompt.IsSuppressed) ClearSelection(); });
        GameplayHUDStyle.Text("Key", emptyHands, "0", 18, new(.09f,.72f), new(.4f,.98f));
        TMP_Text emptyLabel = GameplayHUDStyle.Text("Label", emptyHands, "Tangan\nKosong", 20, new(.06f,.08f), new(.94f,.74f));
        emptyLabel.alignment = TextAlignmentOptions.Center;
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
        public SlotView(Image background, Image icon, TMP_Text label, TMP_Text fallback, TMP_Text level)
        {
            Background = background; Icon = icon; Label = label; Fallback = fallback; Level = level;
        }
    }
}
