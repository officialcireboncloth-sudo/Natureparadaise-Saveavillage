using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-9500)]
public sealed class FishCollectionBook : MonoBehaviour
{
    const string ArtFolder = "UI/FishBook/";
    const int Rows = 3;

    static readonly Color Ink = new Color32(33, 58, 54, 255);
    static readonly Color SoftInk = new Color32(96, 100, 79, 255);
    static readonly Color Paper = new Color32(248, 231, 193, 255);
    static readonly Color Line = new Color32(149, 112, 71, 125);
    static readonly Color InkLight = new Color32(255, 245, 216, 255);
    static readonly Color Collected = new Color32(252, 241, 211, 215);
    static readonly Color Mystery = new Color32(225, 210, 174, 112);
    static readonly Color Silhouette = new Color32(114, 142, 119, 118);

    public static FishCollectionBook Instance { get; private set; }
    public static bool IsOpen => Instance != null;

    readonly Dictionary<string, FishCollectionEntrySaveData> caught = new(StringComparer.Ordinal);
    FishDefinitionSO[] standard, legendary;
    RectTransform book, spread, grid, spine, titleRect;
    TMP_Text progress, slotLabel, pageLabel, status;
    Button allTab, legendaryTab, previous, next, slotPicker;
    GameObject previousSelection;
    PlayerController player;
    TimeManager clock;
    MainMenuController menu;
    bool live, released, showingLegendary, portrait;
    int page, slot;
    float previousScale;
    int Columns => portrait ? 2 : 4;
    int PageSize => Columns * Rows;

    public static void ShowSaved(MainMenuController menu)
    {
        if (IsOpen || SaveSlotMenu.IsOpen) return;
        var view = Create();
        view.menu = menu;
        view.Build();
        view.OpenDefaultSlot();
    }

    public static void ToggleCurrent(PlayerController player)
    {
        if (IsOpen)
        {
            if (Instance.live && !SaveSlotMenu.IsOpen) Instance.Close();
            return;
        }
        if (WorldInteractionPrompt.IsSuppressed || GameplayPauseMenu.BlocksGameplayInput) return;
        var view = Create();
        view.live = true;
        view.player = player;
        view.clock = TimeManager.Instance;
        view.previousScale = Time.timeScale;
        player?.AcquireMovementLock(view);
        view.clock?.AcquirePause(view);
        WorldInteractionPrompt.AcquireSuppression(view);
        Time.timeScale = 0f;
        FishCollectionService.CollectionChanged += view.RefreshLive;
        view.Build();
        view.RefreshLive();
    }

    static FishCollectionBook Create()
    {
        var view = new GameObject("Buku Koleksi Ikan", typeof(RectTransform)).AddComponent<FishCollectionBook>();
        Instance = view;
        view.previousSelection = EventSystem.current?.currentSelectedGameObject;
        GameplayInput.ConsumeCurrentFrame();
        return view;
    }

    void OpenDefaultSlot()
    {
        var active = SaveSlots.ReadInfo(SaveSlots.ActiveSlot);
        if (active.canLoad && ReadSlot(active.slot)) return;

        int recent = Enumerable.Range(1, SaveSlots.AutoSaveSlot)
            .Where(SaveSlots.Exists).Select(SaveSlots.ReadInfo).Where(info => info.canLoad && info.slot != active.slot)
            .OrderByDescending(info => info.savedAt).Select(info => info.slot).FirstOrDefault();
        if (recent > 0 && ReadSlot(recent)) return;

        slotLabel.text = "Pilih Save";
        slotPicker.interactable = SaveSlots.HasAnySave;
        SetCollection(Array.Empty<FishCollectionEntrySaveData>());
        status.text = SaveSlots.HasAnySave ? "Belum ada save yang bisa dibaca." : "Mulai bermain untuk mengisi buku ini.";
    }

    bool ReadSlot(int selected)
    {
        if (!SaveSlots.TryReadFishCollection(selected, out var collection))
            return false;
        slot = selected;
        slotLabel.text = selected == SaveSlots.AutoSaveSlot ? "Autosave" : $"Slot {selected}";
        status.text = collection.Any(entry => entry != null && entry.caughtCount > 0) ? "" : "Belum ada ikan tercatat di save ini.";
        SetCollection(collection);
        return true;
    }

    void PickSlot()
    {
        SaveSlotMenu.Show(SaveSlotMenuMode.Collection, selected =>
        {
            if (this != null && !ReadSlot(selected)) status.text = "Save ini tidak bisa dibaca.";
        }, slot);
    }

    void RefreshLive()
    {
        var collection = FishCollectionService.Collection;
        status.text = collection.Count == 0 ? "Belum ada ikan yang tertangkap." : "";
        SetCollection(collection);
    }

    void SetCollection(IEnumerable<FishCollectionEntrySaveData> collection)
    {
        caught.Clear();
        foreach (var entry in collection)
        {
            if (entry == null || entry.caughtCount <= 0) continue;
            string key = string.IsNullOrWhiteSpace(entry.fishId) ? entry.itemId : entry.fishId;
            if (!string.IsNullOrWhiteSpace(key)) caught[key] = entry;
        }
        DrawPage();
    }

    FishCollectionEntrySaveData RecordFor(FishDefinitionSO fish)
    {
        if (caught.TryGetValue(fish.fishId, out var entry)) return entry;
        return caught.TryGetValue(fish.item.Id, out entry) ? entry : null;
    }

    void Build()
    {
        var definitions = Resources.LoadAll<FishDefinitionSO>("Fishing")
            .Where(fish => fish != null && !string.IsNullOrWhiteSpace(fish.fishId) &&
                fish.item != null && fish.item.category == ItemCategory.Fish)
            .GroupBy(fish => fish.fishId, StringComparer.Ordinal).Select(group => group.First())
            .OrderBy(fish => fish.item.itemName, StringComparer.CurrentCultureIgnoreCase).ToArray();
        standard = definitions.Where(fish => fish.rarity != FishRarity.Legendary).ToArray();
        legendary = definitions.Where(fish => fish.rarity == FishRarity.Legendary).ToArray();

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 650;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440, 900);
        scaler.matchWidthOrHeight = .5f;
        gameObject.AddComponent<GraphicRaycaster>();

        var shade = GameplayHUDStyle.Rect("Backdrop", transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
        shade.color = new Color(.025f, .075f, .075f, .72f);
        var safe = GameplayHUDStyle.Rect("Safe Area", transform, Vector2.zero, Vector2.one);
        safe.gameObject.AddComponent<SafeAreaFitter>();
        book = Surface("Book Cover", safe, new(.045f, .055f), new(.955f, .945f), new Color32(94, 58, 33, 255), 23, new Color32(47, 35, 20, 255), 3);
        var shadow = book.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(.025f, .045f, .03f, .72f);
        shadow.effectDistance = new Vector2(0, -9);
        Surface("Cover Binding", book, new(.007f, .012f), new(.993f, .988f), new Color32(123, 77, 41, 255), 19,
            new Color32(205, 154, 85, 200), 1.5f);
        Surface("Stacked Pages", book, new(.018f, .020f), new(.982f, .973f), new Color32(194, 150, 96, 255), 16,
            new Color32(118, 78, 45, 255), 2);
        spread = Surface("Open Pages", book, new(.023f, .031f), new(.977f, .976f), Paper, 14, new Color32(196, 152, 88, 255), 1.5f);

        var paperTexture = Resources.Load<Texture2D>(ArtFolder + "Paper");
        if (paperTexture != null)
        {
            var texture = GameplayHUDStyle.Rect("Paper Grain", spread, new(.003f, .006f), new(.997f, .994f)).gameObject.AddComponent<RawImage>();
            texture.texture = paperTexture;
            texture.color = new Color(1, .96f, .86f, .7f);
            texture.raycastTarget = false;
        }
        spine = Surface("Book Gutter", spread, new(.494f, .04f), new(.506f, .759f),
            new Color32(176, 135, 85, 72), 4);
        Surface("Fold Highlight", spine, new(.54f, 0), new(1, 1), new Color32(255, 247, 218, 150), 3);
        Surface("Header Rule", spread, new(.043f, .783f), new(.957f, .785f), Line, 0);

        var title = Label("Title", spread, "Buku Koleksi Ikan", 51, new(.22f, .897f), new(.78f, .974f));
        title.fontStyle = FontStyles.Bold;
        titleRect = title.rectTransform;
        var back = MakeButton("Back", spread, "Kembali", new(.044f, .903f), new(.196f, .969f), Close);
        if (!live)
        {
            slotPicker = MakeButton("Save Slot", spread, "Pilih Save", new(.804f, .903f), new(.956f, .969f), PickSlot);
            slotLabel = slotPicker.GetComponentInChildren<TMP_Text>();
        }

        allTab = MakeButton("Fish Tab", spread, "Ikan", new(.290f, .813f), new(.481f, .875f), () => OpenTab(false));
        legendaryTab = MakeButton("Legendary Tab", spread, "Legendary", new(.492f, .813f), new(.705f, .875f), () => OpenTab(true));
        progress = Label("Collection Progress", spread, "", 25, new(.73f, .813f), new(.954f, .875f), TextAlignmentOptions.MidlineRight);

        grid = GameplayHUDStyle.Rect("Species Cards", spread, new(.043f, .138f), new(.957f, .758f));
        previous = MakeButton("Previous Page", spread, "<", new(.051f, .069f), new(.149f, .127f), () => ChangePage(-1));
        next = MakeButton("Next Page", spread, ">", new(.851f, .069f), new(.949f, .127f), () => ChangePage(1));
        pageLabel = Label("Page Number", spread, "", 24, new(.36f, .069f), new(.64f, .127f));
        status = Label("Collection Status", spread, "", 22, new(.145f, .032f), new(.855f, .069f));
        status.color = SoftInk;

        FitLayout(Screen.width < Screen.height * 1.18f);
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    void Update()
    {
        if (released) return;
        bool narrow = Screen.width < Screen.height * 1.18f;
        if (portrait != narrow)
        {
            int firstVisible = page * PageSize;
            FitLayout(narrow);
            page = firstVisible / PageSize;
            DrawPage();
        }
        if (SaveSlotMenu.IsOpen || GameplayInput.ConsumedThisFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape) || (live && Input.GetKeyDown(KeyCode.O))) Close();
    }

    void FitLayout(bool narrow)
    {
        portrait = narrow;
        Place(book, portrait ? new(.024f, .061f) : new(.092f, .05f), portrait ? new(.976f, .939f) : new(.908f, .95f));
        spine.gameObject.SetActive(!portrait);
        Place(titleRect, portrait ? new(.11f, .846f) : new(.22f, .897f), portrait ? new(.89f, .906f) : new(.78f, .974f));
        Place((RectTransform)allTab.transform, portrait ? new(.045f, .775f) : new(.29f, .813f), portrait ? new(.275f, .83f) : new(.481f, .875f));
        Place((RectTransform)legendaryTab.transform, portrait ? new(.29f, .775f) : new(.492f, .813f), portrait ? new(.584f, .83f) : new(.705f, .875f));
        Place(progress.rectTransform, portrait ? new(.61f, .775f) : new(.73f, .813f), portrait ? new(.955f, .83f) : new(.954f, .875f));
        Place(grid, new(.043f, .138f), new(.957f, .750f));
    }

    void OpenTab(bool isLegendary)
    {
        showingLegendary = isLegendary;
        page = 0;
        DrawPage();
    }

    void ChangePage(int direction)
    {
        page += direction;
        DrawPage();
    }

    void DrawPage()
    {
        var fish = showingLegendary ? legendary : standard;
        int pages = Mathf.Max(1, Mathf.CeilToInt((float)fish.Length / PageSize));
        page = Mathf.Clamp(page, 0, pages - 1);
        int totalCaught = fish.Count(entry => RecordFor(entry) != null);
        progress.text = $"{totalCaught} / {fish.Length} ditemukan";
        pageLabel.text = $"Halaman {page + 1} / {pages}";
        previous.interactable = page > 0;
        next.interactable = page + 1 < pages;
        SetSelectedTab(allTab, !showingLegendary);
        SetSelectedTab(legendaryTab, showingLegendary);

        for (int i = grid.childCount - 1; i >= 0; i--)
        {
            var child = grid.GetChild(i);
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        int first = page * PageSize;
        int count = Mathf.Min(PageSize, fish.Length - first);
        for (int i = 0; i < count; i++)
            DrawCard(fish[first + i], i);
    }

    void DrawCard(FishDefinitionSO fish, int index)
    {
        var record = RecordFor(fish);
        bool found = record != null;
        int column = index % Columns;
        int row = index / Columns;
        float gutter = portrait ? 0f : .026f;
        float width = (1 - gutter) / Columns;
        float x = column * width + (column >= 2 ? gutter : 0f);
        float top = 1f - row / (float)Rows;
        var card = Surface(found ? fish.item.itemName : "Belum ditemukan", grid, new(x + .006f, top - 1f / Rows + .013f),
            new(x + width - .006f, top - .013f), found ? Collected : Mystery, 10, Line);
        var icon = Resources.Load<Sprite>(ArtFolder + "Portraits/" + fish.fishId) ?? fish.item.inventoryIllustration ?? fish.item.icon;
        if (icon != null)
        {
            var picture = GameplayHUDStyle.Rect("Fish Portrait", card, new(.095f, .42f), new(.905f, .93f)).gameObject.AddComponent<Image>();
            picture.sprite = icon;
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            if (!found)
            {
                picture.color = Silhouette;
                picture.material = Resources.Load<Material>("UI/FishPondSilhouette");
            }
        }
        else
            GameplayHUDStyle.Icon(card, MainMenuIcon.Kind.Fish, found ? Ink : Silhouette, new(.1f, .42f), new(.9f, .93f));

        var name = Label("Species Name", card, found ? fish.item.itemName : "???", 28, new(.035f, .24f), new(.965f, .43f));
        name.fontStyle = found ? FontStyles.Bold : FontStyles.Normal;
        // Lokasi selalu tampil (juga sebelum ditemukan) supaya pemain tahu ke zona mana di peta harus pergi.
        if (!string.IsNullOrWhiteSpace(fish.locationText))
        {
            var where = Label("Location", card, fish.locationText, 17, new(.025f, .13f), new(.975f, .25f));
            where.color = SoftInk;
        }
        if (found)
        {
            string length = record.largestSizeCm > 0 ? $"  ·  Rekor {record.largestSizeCm:0.#} cm" : "";
            var detail = Label("Catch Record", card, $"{record.caughtCount} tertangkap{length}", 17, new(.025f, .018f), new(.975f, .13f));
            detail.color = SoftInk;
        }
    }

    Button MakeButton(string name, Transform parent, string label, Vector2 min, Vector2 max, Action action)
    {
        var rect = Surface(name, parent, min, max, Color.white, 9, Line);
        var image = rect.GetComponent<Image>();
        image.raycastTarget = true;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        Label("Label", rect, label, 26, new(.05f, 0), new(.95f, 1));
        SetSelectedTab(button, false);
        button.onClick.AddListener(() => { menu?.PlayClickSound(); action(); });
        return button;
    }

    static void SetSelectedTab(Button button, bool selected)
    {
        var colors = button.colors;
        colors.normalColor = selected ? Ink : new Color32(233, 214, 173, 255);
        colors.highlightedColor = selected ? new Color32(52, 82, 70, 255) : new Color32(246, 228, 185, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(198, 177, 135, 255);
        colors.disabledColor = new Color32(225, 209, 175, 110);
        button.colors = colors;
        button.GetComponentInChildren<TMP_Text>().color = selected ? InkLight : Ink;
    }

    static TMP_Text Label(string name, Transform parent, string value, float size, Vector2 min, Vector2 max,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = GameplayHUDStyle.Text(name, parent, value, size, min, max);
        text.color = Ink;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSizeMin = Mathf.Min(size, 13);
        text.richText = false;
        return text;
    }

    static RectTransform Surface(string name, Transform parent, Vector2 min, Vector2 max,
        Color color, float radius, Color border = default, float borderWidth = 1f)
    {
        var rect = GameplayHUDStyle.Rect(name, parent, min, max);
        var image = GameplayHUDStyle.Surface(rect, color, radius);
        image.borderColor = border;
        image.borderWidth = border.a > 0 ? borderWidth : 0;
        return rect;
    }

    static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    void Close()
    {
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void OnDisable()
    {
        if (released) return;
        released = true;
        if (Instance == this) Instance = null;
        if (live)
        {
            FishCollectionService.CollectionChanged -= RefreshLive;
            clock?.ReleasePause(this);
            player?.ReleaseMovementLock(this);
            WorldInteractionPrompt.ReleaseSuppression(this);
            Time.timeScale = previousScale;
        }
        GameplayInput.ConsumeCurrentFrame();
        if (previousSelection != null && previousSelection.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousSelection);
    }
}
