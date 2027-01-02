using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Peti Panen screen: the bag, what leaves tomorrow at 06.00 with its prices, and the chosen thing on the cream card.
/// Selling rules stay in <see cref="ShippingBin"/>.
/// </summary>
// Runs before ShippingBin so the bin does not read E (deposit) as "close".
[DefaultExecutionOrder(-9500)]
public sealed class ShippingBinUI : MonoBehaviour
{
    const int Across = 5, Down = 7;
    const float Cell = 84f, Gap = 12f, Left = 30f, Top = 172f, Side = Across * (Cell + Gap) - Gap, High = Down * (Cell + Gap) - Gap;
    const float ListX = Left + Side + 70f, ListW = 470f, CardX = ListX + ListW + 60f, CardW = 400f;

    public static ShippingBinUI Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public ShippingBin Bin { get; private set; }

    Inventory inventory;
    PlayerController movement;
    TimeManager clock;
    float previousScale;
    bool released, dirty = true;
    int selected = -1, quantity = 1, line;
    bool inBin;

    readonly List<MenuStage.Tile> tiles = new();
    readonly List<MenuStage.Line> lines = new();
    RectTransform bagContent, listContent, stars, stepper;
    ScrollRect bagScroll;
    TMP_Text bagCount, when, total, itemName, itemInfo, counts, price, amount, feedback, emptyNote, confirmationText;
    Image picture;
    Button move;
    GameObject confirmation;

    public static bool Show(ShippingBin bin, Inventory bag)
    {
        if (bin == null || bag == null || IsOpen || StorageChestUI.IsOpen || MailboxUI.IsOpen || BedRestMenu.IsOpen
            || AnimalCarePanel.IsOpen || WorldInteractionPrompt.IsSuppressed) return false;
        var ui = new GameObject("Peti Panen UI", typeof(RectTransform)).AddComponent<ShippingBinUI>();
        Instance = ui;
        ui.Bin = bin;
        ui.inventory = bag;
        ui.movement = bag.GetComponent<PlayerController>();
        ui.clock = TimeManager.Instance;
        ui.previousScale = Time.timeScale;
        Time.timeScale = 0f;
        ui.movement?.AcquireMovementLock(ui);
        ui.clock?.AcquirePause(ui);
        WorldInteractionPrompt.AcquireSuppression(ui);
        GameplayInput.ConsumeCurrentFrame();
        bag.OnInventoryChanged += ui.MarkDirty;
        ui.Build();
        return true;
    }

    void MarkDirty() => dirty = true;

    void Update()
    {
        if (released) return;
        if (Bin == null || !Bin.isActiveAndEnabled || inventory == null) { Close(); return; }
        if (GameplayInput.ConsumedThisFrame) return;

        if (Bin.AwaitingConfirmation)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Confirm(true);
            else if (Input.GetKeyDown(KeyCode.Escape)) Confirm(false);
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }

        if (Input.GetKeyDown(KeyCode.Tab)) { inBin = !inBin && Bin.Listings.Count > 0; quantity = 1; dirty = true; }
        int delta = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1
            : Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1
            : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -Across
            : Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? Across : 0;
        if (delta != 0 && inBin) PickLine(Mathf.Clamp(line + System.Math.Sign(delta), 0, Bin.Listings.Count - 1));
        else if (delta != 0)
        {
            int to = (selected < 0 ? 0 : selected) + delta;
            if (to >= 0 && to < inventory.Capacity) { Select(to); MenuStage.Reveal(bagScroll, to, Across, Cell, Gap); }
        }
        if (Input.GetKeyDown(KeyCode.E)) Move(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    void LateUpdate()
    {
        if (released) return;
        if (confirmation != null)
        {
            bool asking = Bin != null && Bin.AwaitingConfirmation;
            if (confirmation.activeSelf != asking) confirmation.SetActive(asking);
            if (asking) confirmationText.text = $"Jual {Bin.ConfirmationDescription}?\n<size=76%>Barang ini berharga.</size>";
        }
        if (dirty) { dirty = false; Refresh(); }
    }

    public void Close()
    {
        Release();
        gameObject.SetActive(false);
        Destroy(gameObject);
    }

    void Release()
    {
        if (released) return;
        released = true;
        if (inventory != null) inventory.OnInventoryChanged -= MarkDirty;
        movement?.ReleaseMovementLock(this);
        clock?.ReleasePause(this);
        WorldInteractionPrompt.ReleaseSuppression(this);
        Time.timeScale = previousScale;
        GameplayInput.ConsumeCurrentFrame();
        if (Instance == this) Instance = null;
        Bin?.ClosePanel();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void OnDisable() => Release();
    void OnDestroy() => Release();

    // ---------- Actions ----------

    void Select(int index)
    {
        selected = index;
        inBin = false;
        quantity = 1;
        dirty = true;
    }

    void PickLine(int index)
    {
        line = index;
        inBin = true;
        quantity = 1;
        dirty = true;
    }

    /// <summary>Puts the chosen thing in the bin, or takes it back when the chosen thing lies in the bin.</summary>
    void Move(bool all)
    {
        if (!inBin) { Deposit(all); return; }
        if (line < 0 || line >= Bin.Listings.Count) return;
        Bin.TryWithdraw(line, all ? Bin.Listings[line].count : quantity);
        quantity = 1;
        dirty = true;
        GameplayInput.ConsumeCurrentFrame();
    }

    void ChangeQuantity(int delta)
    {
        int max = Mathf.Max(1, inBin ? line < Bin.Listings.Count ? Bin.Listings[line].count : 1 : inventory.GetSlot(selected)?.count ?? 1);
        quantity = Mathf.Clamp(quantity + delta, 1, max);
        dirty = true;
    }

    void Deposit(bool wholeStack)
    {
        var stack = selected >= 0 ? inventory.GetSlot(selected) : null;
        if (stack == null || stack.item == null) return;
        Bin.RequestDeposit(selected, wholeStack ? stack.count : quantity);
        quantity = 1;
        dirty = true;
        GameplayInput.ConsumeCurrentFrame();
    }

    void Confirm(bool sell)
    {
        if (sell) Bin.ConfirmDeposit(); else Bin.CancelDeposit();
        dirty = true;
        GameplayInput.ConsumeCurrentFrame();
    }

    // ---------- Building ----------

    void Build()
    {
        var safe = MenuStage.Open(gameObject, 460);
        var sheet = MenuStage.Sheet("Sell Bin", safe, CardX + CardW + Left, 1000);
        when = MenuStage.Title(sheet, "Peti panen", "peti", MainMenuIcon.Kind.Box, Left, 40);
        bagCount = Head(sheet, "Tas", Left, Side); total = Head(sheet, "Dijual besok", ListX, ListW); total.color = GameLook.Gold;
        bagContent = MenuStage.Field("Bag", sheet, Left, Top, Across, Down, Cell, Gap, out bagScroll);
        listContent = MenuStage.GlassList(sheet, ListX - 10, Top - 10, ListW + 36, High + 20);
        emptyNote = MenuStage.Words(sheet, "Belum ada yang dijual", 23, ListX, Top + High * .5f - 30, ListW, 60, GameLook.Faint, TextAlignmentOptions.Center);

        var card = MenuStage.Card(sheet, CardX, Top, CardW, High);
        picture = MenuStage.Picture(card, (CardW - 180) * .5f, 24, 180);
        itemName = MenuStage.Words(card, "", 29, 26, 212, CardW - 52, 42, GameLook.Brown, TextAlignmentOptions.Center);
        stars = ConnectStyle.Px("Stars", card, 0, 258, 120, 22);
        itemInfo = MenuStage.Words(card, "", 18, 30, 288, CardW - 60, 66, GameLook.BrownSoft, TextAlignmentOptions.Top, true);
        counts = MenuStage.Words(card, "", 19, 20, 364, CardW - 40, 30, GameLook.BrownSoft, TextAlignmentOptions.Center);
        price = MenuStage.Words(card, "", 26, 20, 400, CardW - 40, 42, GameLook.Action, TextAlignmentOptions.Center);
        stepper = ConnectStyle.Px("Amount", card, 0, 466, CardW, 54);
        amount = MenuStage.Stepper(stepper, 34, 0, () => ChangeQuantity(-1), () => ChangeQuantity(1), out _, out _);
        MenuStage.Press(stepper, "Semua", null, 244, 0, 122, 54, false, () => ChangeQuantity(99999), 21);
        move = MenuStage.Press(card, "Jual", "E", 30, High - 96, CardW - 60, 66, true, () => Move(false));
        feedback = MenuStage.Words(sheet, "", 22, Left, Top + High + 26, CardX - Left, 36, GameLook.Orange);
        MenuStage.Hints(safe, ("WASD", "Pilih", null), ("Tab", "Ganti sisi", () => { inBin = !inBin && Bin.Listings.Count > 0; quantity = 1; dirty = true; }), ("Esc", "Tutup", Close));

        for (int i = 0; i < inventory.Capacity && selected < 0; i++) { var stack = inventory.GetSlot(i); if (stack?.item != null && stack.count > 0 && stack.item.CanSellAtMarket) selected = i; }
        if (selected < 0) selected = 0;
        BuildConfirmation(safe);
    }

    static TMP_Text Head(RectTransform sheet, string text, float x, float w)
    {
        MenuStage.Words(sheet, text, 25, x + 2, Top - 54, w * .5f, 38, Color.white);
        return MenuStage.Words(sheet, "", 21, x + w * .5f, Top - 54, w * .5f - 2, 38, GameLook.Faint, TextAlignmentOptions.MidlineRight);
    }

    void BuildConfirmation(RectTransform safe)
    {
        confirmation = TunasUI.Rect("Confirm", safe, 0, 0, 1, 1).gameObject;
        confirmation.AddComponent<Image>().color = new Color(.04f, .03f, .03f, .6f);
        var card = MenuStage.Card(MenuStage.Sheet("Confirmation", confirmation.transform, 640, 330), 0, 0, 640, 330);
        confirmationText = MenuStage.Words(card, "", 27, 40, 34, 560, 170, GameLook.Brown, TextAlignmentOptions.Center, true);
        MenuStage.Press(card, "Batal", "Esc", 40, 228, 270, 66, false, () => Confirm(false));
        MenuStage.Press(card, "Jual", "Enter", 330, 228, 270, 66, true, () => Confirm(true));
        confirmation.SetActive(false);
    }

    // ---------- Refresh ----------

    void Refresh()
    {
        var listings = Bin.Listings;
        if (selected >= inventory.Capacity) selected = 0;
        if (inBin && listings.Count == 0) inBin = false;
        line = Mathf.Clamp(line, 0, Mathf.Max(0, listings.Count - 1));
        bagCount.text = $"{inventory.UsedSlots} / {inventory.Capacity}";
        when.text = "dijemput besok jam 06.00";
        total.text = listings.Count > 0 ? TunasUI.Gold(Bin.PendingEstimatedValue) : "";
        feedback.text = Bin.Feedback;

        while (tiles.Count < inventory.Capacity) { int n = tiles.Count; var spot = MenuStage.Spot(n, Across, Cell, Gap); tiles.Add(MenuStage.MakeTile("Slot " + n, bagContent, spot.x, spot.y, Cell, () => Select(n))); }
        for (int i = 0; i < tiles.Count; i++)
        {
            tiles[i].rect.gameObject.SetActive(i < inventory.Capacity); if (i >= inventory.Capacity) continue;
            var stack = inventory.GetSlot(i); bool has = stack != null && stack.item != null && stack.count > 0;
            tiles[i].Paint(has ? MenuStage.Art(stack.item) : null, has && stack.count > 1 ? stack.count.ToString() : "", "", !inBin && i == selected, has && !stack.item.CanSellAtMarket); tiles[i].Rate(has ? stack.qualityStars : 0);
        }
        MenuStage.Tall(bagContent, inventory.Capacity, Across, Cell, Gap);

        while (lines.Count < listings.Count) { int n = lines.Count; lines.Add(MenuStage.MakeLine(listContent, "Line " + n, 10, 10 + n * 92, ListW, 82, () => PickLine(n), true)); }
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i].rect.gameObject.SetActive(i < listings.Count); if (i >= listings.Count) continue;
            var entry = listings[i]; MenuStage.Show(lines[i].picture, MenuStage.Art(entry.item));
            lines[i].title.text = entry.DisplayName; lines[i].note.text = $"{entry.count} × {TunasUI.Gold(entry.unitPriceSnapshot)}"; lines[i].side.text = TunasUI.Gold(entry.EstimatedTotal);
            lines[i].Paint(inBin && i == line);
        }
        listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, 20 + listings.Count * 92);
        emptyNote.gameObject.SetActive(listings.Count == 0);
        PaintCard();
    }

    void PaintCard()
    {
        ItemSO item; int have, shine, each; string name, info; bool can = true;
        if (inBin)
        {
            var entry = Bin.Listings[line]; item = entry.item; have = entry.count; shine = entry.qualityStars; each = entry.unitPriceSnapshot;
            name = entry.DisplayName; info = "Masih bisa diambil lagi sebelum tidur.";
        }
        else
        {
            var stack = inventory.GetSlot(selected); bool has = stack != null && stack.item != null && stack.count > 0;
            item = has ? stack.item : null; have = has ? stack.count : 0; shine = has ? stack.qualityStars : 0; can = has && stack.item.CanSellAtMarket;
            each = can ? stack.item.GetMarketSellPrice(stack.qualityStars, stack.fishSizeCm) : 0; name = "Pilih barang"; info = "";
            if (has) MenuStage.Describe(stack, inventory.GetComponent<PlayerStatusSystem>(), out name, out info);
            if (has && !can) info = "Barang ini tidak dijual.";
        }
        quantity = Mathf.Clamp(quantity, 1, Mathf.Max(1, have));
        MenuStage.Show(picture, MenuStage.Art(item)); itemName.text = name; itemInfo.text = info;
        MenuStage.Stars(stars, shine, 20, GameLook.Action); stars.anchoredPosition = new Vector2((CardW - 5 * 21f) * .5f, stars.anchoredPosition.y);
        counts.text = item == null ? "" : inBin ? $"Di peti {have}" : $"Di tas {have}";
        price.text = can && item != null ? quantity > 1 ? $"{quantity} × {TunasUI.Gold(each)} = {TunasUI.Gold(each * quantity)}" : TunasUI.Gold(each) : "";
        amount.text = quantity.ToString(); stepper.gameObject.SetActive(can && item != null);
        move.interactable = can && item != null; move.GetComponentInChildren<TMP_Text>().text = inBin ? "Ambil lagi" : "Jual";
    }
}
