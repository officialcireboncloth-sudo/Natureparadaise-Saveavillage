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
    const int Across = 6, Down = 5;
    const float Cell = 130f, Gap = 14f, Left = 30f, Top = 196f, CardX = Left + Across * (Cell + Gap) - Gap + 70f, CardW = 460f, CardH = Down * (Cell + Gap) - Gap;
    static readonly Color Silhouette = new(.06f, .045f, .04f, .62f);

    public static FishCollectionBook Instance { get; private set; }
    public static bool IsOpen => Instance != null;

    readonly Dictionary<string, FishCollectionEntrySaveData> caught = new(StringComparer.Ordinal);
    FishDefinitionSO[] standard, legendary;
    readonly List<MenuStage.Tile> tiles = new();
    RectTransform content;
    ScrollRect scroll;
    TMP_Text progress, slotLabel, status, title, place, record;
    Image picture;
    Button allTab, legendaryTab, slotPicker;
    GameObject previousSelection;
    PlayerController player;
    TimeManager clock;
    MainMenuController menu;
    bool live, released, showingLegendary;
    int selected, slot;
    float previousScale;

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

        slotLabel.text = "Pilih simpanan";
        slotPicker.interactable = SaveSlots.HasAnySave;
        SetCollection(Array.Empty<FishCollectionEntrySaveData>());
        status.text = SaveSlots.HasAnySave ? "Belum ada simpanan yang bisa dibaca." : "Mulai bermain untuk mengisi buku ini.";
    }

    bool ReadSlot(int selected)
    {
        if (!SaveSlots.TryReadFishCollection(selected, out var collection))
            return false;
        slot = selected;
        slotLabel.text = selected == SaveSlots.AutoSaveSlot ? "Simpanan otomatis" : $"Simpanan {selected}";
        status.text = collection.Any(entry => entry != null && entry.caughtCount > 0) ? "" : "Belum ada ikan di simpanan ini.";
        SetCollection(collection);
        return true;
    }

    void PickSlot()
    {
        SaveSlotMenu.Show(SaveSlotMenuMode.Collection, selected =>
        {
            if (this != null && !ReadSlot(selected)) status.text = "Simpanan ini tidak bisa dibaca.";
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

        var safe = MenuStage.Open(gameObject, 650); var sheet = MenuStage.Sheet("Fish Book", safe, CardX + CardW + Left, 1000);
        progress = MenuStage.Title(sheet, "Buku ikan", null, MainMenuIcon.Kind.Fish, Left, 40);
        allTab = MenuStage.GlassPill(sheet, "Semua ikan", null, Left, 112, 190, 52, () => OpenTab(false)); legendaryTab = MenuStage.GlassPill(sheet, "Legendaris", null, Left + 202, 112, 190, 52, () => OpenTab(true));
        if (!live) { slotPicker = MenuStage.GlassPill(sheet, "Pilih simpanan", null, CardX, 44, CardW, 56, PickSlot); slotLabel = slotPicker.GetComponentInChildren<TMP_Text>(); }
        content = MenuStage.Field("Fish", sheet, Left, Top, Across, Down, Cell, Gap, out scroll);
        status = MenuStage.Words(sheet, "", 22, Left, Top + CardH + 20, CardX - Left, 36, GameLook.Orange);
        var card = MenuStage.Card(sheet, CardX, Top, CardW, CardH);
        picture = MenuStage.Picture(card, (CardW - 320) * .5f, 30, 320);
        title = MenuStage.Words(card, "", 33, 26, 364, CardW - 52, 48, GameLook.Brown, TextAlignmentOptions.Center);
        place = MenuStage.Words(card, "", 20, 34, 420, CardW - 68, 90, GameLook.BrownSoft, TextAlignmentOptions.Top, true);
        record = MenuStage.Words(card, "", 23, 34, 530, CardW - 68, 120, GameLook.Action, TextAlignmentOptions.Top, true);
        MenuStage.Hints(safe, ("WASD", "Pilih", null), ("Tab", "Ganti halaman", () => OpenTab(!showingLegendary)), ("Esc", "Tutup", Close));
    }

    void Update()
    {
        if (released || SaveSlotMenu.IsOpen || GameplayInput.ConsumedThisFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape) || (live && Input.GetKeyDown(KeyCode.O))) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.Tab)) OpenTab(!showingLegendary);
        int step = Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) ? -Across : Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) ? Across :
            Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow) ? -1 : Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow) ? 1 : 0;
        int next = selected + step;
        if (step != 0 && next >= 0 && next < Shown.Length) { selected = next; MenuStage.Reveal(scroll, next, Across, Cell, Gap); DrawPage(); }
    }

    FishDefinitionSO[] Shown => showingLegendary ? legendary : standard;

    void OpenTab(bool isLegendary)
    {
        menu?.PlayClickSound();
        showingLegendary = isLegendary; selected = 0; content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
        DrawPage();
    }

    static Sprite Portrait(FishDefinitionSO fish)
    {
        var art = Resources.Load<Sprite>(ArtFolder + "Portraits/" + fish.fishId);
        return art != null ? art : MenuStage.Art(fish.item);
    }

    /// <summary>A fish that was never caught is only a dark shape.</summary>
    static void Shape(Image image, bool found, bool bright)
    {
        image.material = found ? null : Resources.Load<Material>("UI/FishPondSilhouette");
        if (!found) image.color = bright ? new Color(.25f, .15f, .07f, .5f) : Silhouette;
        else image.color = Color.white;
    }

    void DrawPage()
    {
        var fish = Shown; selected = Mathf.Clamp(selected, 0, Mathf.Max(0, fish.Length - 1));
        progress.text = $"{fish.Count(entry => RecordFor(entry) != null)} / {fish.Length} ditemukan";
        UpgradeShopStage.Mark(allTab, !showingLegendary); UpgradeShopStage.Mark(legendaryTab, showingLegendary);
        while (tiles.Count < fish.Length) { int n = tiles.Count; var spot = MenuStage.Spot(n, Across, Cell, Gap); tiles.Add(MenuStage.MakeTile("Fish " + n, content, spot.x, spot.y, Cell, () => { selected = n; menu?.PlayClickSound(); DrawPage(); })); }
        for (int i = 0; i < tiles.Count; i++)
        {
            tiles[i].rect.gameObject.SetActive(i < fish.Length); if (i >= fish.Length) continue;
            bool found = RecordFor(fish[i]) != null; tiles[i].Paint(Portrait(fish[i]), "", found ? fish[i].item.itemName : "???", i == selected); Shape(tiles[i].picture, found, i == selected);
        }
        MenuStage.Tall(content, fish.Length, Across, Cell, Gap);
        if (fish.Length == 0) { MenuStage.Show(picture, null); title.text = "Belum ada ikan"; place.text = record.text = ""; return; }
        var one = fish[selected]; var note = RecordFor(one); MenuStage.Show(picture, Portrait(one)); Shape(picture, note != null, true);
        title.text = note != null ? one.item.itemName : "???";
        // The place is told before it is caught too, so one knows where to go.
        place.text = string.IsNullOrWhiteSpace(one.locationText) ? "" : one.locationText;
        record.text = note == null ? "Belum pernah ditangkap" : $"{note.caughtCount} tertangkap" + (note.largestSizeCm > 0 ? $"\nTerbesar {note.largestSizeCm:0.#} cm" : "");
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
