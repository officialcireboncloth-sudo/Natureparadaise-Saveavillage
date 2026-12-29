using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Peti Panen screen. The bag lies on a wooden board on the left; on the right a shipping note
/// ("Nota Pengiriman") lists what leaves tomorrow at 06.00, line by line with prices and a running total,
/// and carries the courier's stamp. Selling rules stay in <see cref="ShippingBin"/>.
/// </summary>
// Runs before ShippingBin so the bin does not read E (deposit) as "close".
[DefaultExecutionOrder(-9500)]
public sealed class ShippingBinUI : MonoBehaviour
{
    const int Columns = 6;

    public static ShippingBinUI Instance { get; private set; }
    public static bool IsOpen => Instance != null;
    public ShippingBin Bin { get; private set; }

    Inventory inventory;
    PlayerController movement;
    TimeManager clock;
    float previousScale;
    bool released, dirty = true;
    int selected = -1, quantity = 1;

    RectTransform bagContent, noteContent;
    TMP_Text bagCount, noteDay, total, itemName, itemInfo, amount, feedback, emptyNote;
    Image itemIcon;
    Button depositButton, stackButton;
    GameObject confirmation;
    TMP_Text confirmationText;
    readonly List<Image> slotFaces = new();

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

        int delta = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) ? -1
            : Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) ? 1
            : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -Columns
            : Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? Columns : 0;
        if (delta != 0) Select(Mathf.Clamp((selected < 0 ? 0 : selected) + delta, 0, inventory.Capacity - 1));
        if (Input.GetKeyDown(KeyCode.E))
            Deposit(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
    }

    void LateUpdate()
    {
        if (released) return;
        if (confirmation != null)
        {
            bool asking = Bin != null && Bin.AwaitingConfirmation;
            if (confirmation.activeSelf != asking) confirmation.SetActive(asking);
            if (asking) confirmationText.text = $"<b>{Bin.ConfirmationDescription}</b>\nBarang ini berharga. Yakin mau dijual lewat peti?";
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
        quantity = 1;
        dirty = true;
    }

    void ChangeQuantity(int delta)
    {
        int max = Mathf.Max(1, inventory.GetSlot(selected)?.count ?? 1);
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

    void Withdraw(int line, bool all)
    {
        if (line < 0 || line >= Bin.Listings.Count) return;
        Bin.TryWithdraw(line, all ? Bin.Listings[line].count : 1);
        dirty = true;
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
        TunasUI.Canvas(gameObject, 460, out var safe);

        // Name plate hanging over everything, like a sign nailed to the crate.
        var sign = TunasUI.Board("Sign", safe, .035f, .885f, .30f, .975f, 1);
        TunasUI.Label(sign, "PETI PANEN", 38, .06f, .08f, .94f, .92f, TunasUI.Paper, true, TextAlignmentOptions.Center).characterSpacing = 6;

        // ---- Bag board ----
        var board = TunasUI.Board("Bag Board", safe, .035f, .185f, .50f, .87f, 7);
        TunasUI.Label(board, "Isi Tas", 30, .045f, .895f, .6f, .985f, TunasUI.Paper, true);
        bagCount = TunasUI.Label(board, "", 22, .6f, .895f, .955f, .985f, new Color(1f, .9f, .72f), false, TextAlignmentOptions.MidlineRight);
        var bagArea = TunasUI.Rect("Bag Slots", board, .035f, .03f, .965f, .885f);
        bagContent = Scroll(bagArea);

        // ---- Selected item tray ----
        var tray = TunasUI.Board("Tray", safe, .035f, .02f, .50f, .17f, 1);
        var tile = TunasUI.Rect("Tile", tray, .02f, .1f, .13f, .9f);
        TunasUI.Fill(tile, TunasUI.PaperShade, 10f);
        itemIcon = TunasUI.Icon(tile, null, .1f, .1f, .9f, .9f);
        itemName = TunasUI.Label(tray, "", 25, .15f, .5f, .55f, .92f, TunasUI.Paper, true);
        itemInfo = TunasUI.Label(tray, "", 18, .15f, .06f, .55f, .5f, new Color(1f, .9f, .74f));
        TunasUI.Button(tray, "−", .56f, .22f, .62f, .78f, () => ChangeQuantity(-1), TunasUI.Tone.Paper, 30);
        amount = TunasUI.Label(tray, "1", 30, .62f, .22f, .69f, .78f, TunasUI.Paper, true, TextAlignmentOptions.Center);
        TunasUI.Button(tray, "+", .69f, .22f, .75f, .78f, () => ChangeQuantity(1), TunasUI.Tone.Paper, 30);
        depositButton = TunasUI.Button(tray, "Masukkan", .765f, .52f, .985f, .92f, () => Deposit(false), TunasUI.Tone.Brass, 21);
        stackButton = TunasUI.Button(tray, "Satu tumpuk", .765f, .08f, .985f, .48f, () => Deposit(true), TunasUI.Tone.Wood, 19);

        // ---- Shipping note ----
        var note = TunasUI.PaperSheet("Nota", safe, .535f, .10f, .965f, .885f, -1.1f, 0);
        var clip = TunasUI.Rect("Clip", note, .42f, .965f, .58f, 1.02f);
        TunasUI.Fill(clip, TunasUI.Teal, 6f);
        TunasUI.Rivet(clip, 0, 0, new Vector2(.5f, .5f), 15f);
        TunasUI.Label(note, "NOTA PENGIRIMAN", 32, .06f, .885f, .94f, .955f, TunasUI.Ink, true, TextAlignmentOptions.Center).characterSpacing = 4;
        noteDay = TunasUI.Label(note, "", 19, .06f, .845f, .94f, .89f, TunasUI.InkSoft, false, TextAlignmentOptions.Center);
        Dashed(note, .835f);
        TunasUI.Label(note, "Barang", 17, .17f, .79f, .5f, .83f, TunasUI.InkSoft);
        TunasUI.Label(note, "Jml", 17, .5f, .79f, .6f, .83f, TunasUI.InkSoft, false, TextAlignmentOptions.Center);
        TunasUI.Label(note, "Harga", 17, .6f, .79f, .74f, .83f, TunasUI.InkSoft, false, TextAlignmentOptions.MidlineRight);
        TunasUI.Label(note, "Jumlah", 17, .74f, .79f, .9f, .83f, TunasUI.InkSoft, false, TextAlignmentOptions.MidlineRight);
        var lines = TunasUI.Rect("Lines", note, .04f, .25f, .96f, .785f);
        noteContent = Scroll(lines);
        emptyNote = TunasUI.Label(lines, "Nota masih kosong.\nPilih barang di tas, lalu tekan <b>Masukkan</b>.", 21, .05f, .35f, .95f, .75f,
            TunasUI.InkSoft, true, TextAlignmentOptions.Center);
        Dashed(note, .235f);
        TunasUI.Label(note, "Perkiraan total", 22, .06f, .15f, .5f, .225f, TunasUI.Ink, true);
        total = TunasUI.Label(note, "", 40, .06f, .05f, .62f, .16f, new Color(.55f, .33f, .05f), true);
        total.fontStyle = FontStyles.Bold;
        TunasUI.Label(note, "Uang masuk besok pagi. Barang masih bisa diambil lagi sebelum tidur.", 15, .06f, .005f, .74f, .06f, TunasUI.InkSoft);
        TunasUI.Stamp(note, "DIKIRIM", "06.00", .83f, .125f, 140f, 14f);

        feedback = TunasUI.Label(safe, "", 19, .54f, .03f, .83f, .09f, new Color(1f, .93f, .8f));
        TunasUI.Button(safe, "Tutup  (Esc)", .845f, .025f, .965f, .085f, Close, TunasUI.Tone.Paper, 20);

        BuildConfirmation(safe);
        Canvas.ForceUpdateCanvases();
    }

    void BuildConfirmation(RectTransform safe)
    {
        confirmation = TunasUI.Rect("Confirm", safe, 0, 0, 1, 1).gameObject;
        confirmation.AddComponent<Image>().color = new Color(.08f, .04f, .02f, .6f);
        var tag = TunasUI.PaperSheet("Tag", confirmation.transform, .35f, .36f, .65f, .64f, 1.5f);
        var hole = TunasUI.Rect("Hole", tag, .5f, .9f, .5f, .9f);
        hole.sizeDelta = new Vector2(18, 18);
        TunasUI.Fill(hole, TunasUI.WalnutDark, 9f);
        confirmationText = TunasUI.Label(tag, "", 23, .08f, .38f, .92f, .84f, TunasUI.Ink, true, TextAlignmentOptions.Center);
        confirmationText.textWrappingMode = TextWrappingModes.Normal;
        TunasUI.Button(tag, "Batal", .08f, .08f, .46f, .3f, () => Confirm(false), TunasUI.Tone.Paper, 22);
        TunasUI.Button(tag, "Tetap jual", .54f, .08f, .92f, .3f, () => Confirm(true), TunasUI.Tone.Brass, 22);
        confirmation.SetActive(false);
    }

    static RectTransform Scroll(RectTransform area)
    {
        var scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = TunasUI.Rect("Viewport", area, 0, 0, 1, 1);
        viewport.gameObject.AddComponent<RectMask2D>();
        // An invisible graphic so the wheel scrolls anywhere over the list.
        viewport.gameObject.AddComponent<Image>().color = Color.clear;
        var content = TunasUI.Rect("Content", viewport, 0, 1, 1, 1);
        content.pivot = new Vector2(0, 1);
        scroll.viewport = viewport;
        scroll.content = content;
        return content;
    }

    static void Dashed(RectTransform parent, float y)
    {
        for (int i = 0; i < 34; i++)
        {
            float x = .05f + i * .0265f;
            var dash = TunasUI.Rect("Dash", parent, x, y, x + .014f, y);
            dash.offsetMin = new Vector2(0, -1); dash.offsetMax = new Vector2(0, 1);
            TunasUI.Fill(dash, TunasUI.PaperLine, 0f);
        }
    }

    // ---------- Refresh ----------

    void Refresh()
    {
        if (selected >= inventory.Capacity) selected = -1;
        bagCount.text = $"{inventory.UsedSlots} / {inventory.Capacity} slot";
        int day = TimeManager.Instance != null ? TimeManager.Instance.day : 1;
        noteDay.text = $"Peti Panen rumah  •  dikirim pagi hari ke-{day + 1}";
        BuildBag();
        BuildLines();
        total.text = TunasUI.Gold(Bin.PendingEstimatedValue);
        feedback.text = Bin.Feedback;
        RefreshTray();
    }

    void BuildBag()
    {
        Clear(bagContent);
        slotFaces.Clear();
        float width = ((RectTransform)bagContent.parent).rect.width;
        float gap = 10f, size = Mathf.Max(60f, (width - gap * (Columns - 1)) / Columns);
        int rows = Mathf.CeilToInt(inventory.Capacity / (float)Columns);
        bagContent.sizeDelta = new Vector2(0, rows * (size + gap));

        for (int i = 0; i < inventory.Capacity; i++)
        {
            int index = i;
            var stack = inventory.GetSlot(i);
            bool has = stack != null && stack.item != null && stack.count > 0;
            bool sellable = has && stack.item.CanSellAtMarket;

            var slot = TunasUI.Rect("Slot " + i, bagContent, 0, 1, 0, 1);
            slot.pivot = new Vector2(0, 1);
            slot.sizeDelta = new Vector2(size, size);
            slot.anchoredPosition = new Vector2((i % Columns) * (size + gap), -(i / Columns) * (size + gap));
            // A recessed tile: darker lip at the bottom, paper face on top.
            TunasUI.Fill(slot, new Color(.40f, .23f, .12f, .9f), 10f);
            var faceRect = TunasUI.Rect("Face", slot, 0, 0, 1, 1);
            faceRect.offsetMin = new Vector2(3, 5); faceRect.offsetMax = new Vector2(-3, -2);
            var face = TunasUI.Fill(faceRect, has ? (sellable ? TunasUI.Paper : TunasUI.PaperShade) : new Color(.55f, .34f, .19f, .55f), 9f);
            face.raycastTarget = true;
            slotFaces.Add(face);
            var button = slot.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => Select(index));

            if (index == selected)
            {
                var ring = TunasUI.Rect("Selected", slot, 0, 0, 1, 1);
                ring.offsetMin = new Vector2(-4, -4); ring.offsetMax = new Vector2(4, 4);
                ring.SetAsFirstSibling();
                TunasUI.Fill(ring, TunasUI.Brass, 13f);
            }
            if (!has) continue;
            var icon = TunasUI.Icon(faceRect, stack.item.icon, .14f, .2f, .86f, .92f);
            if (!sellable) icon.color = new Color(1, 1, 1, .4f);
            var count = TunasUI.Label(faceRect, stack.count.ToString(), 18, .45f, .0f, .95f, .28f, TunasUI.Ink, true, TextAlignmentOptions.BottomRight);
            count.fontStyle = FontStyles.Bold;
            if (stack.qualityStars > 0)
                TunasUI.Label(faceRect, new string('★', stack.qualityStars), 13, .06f, .74f, .9f, .98f, new Color(.78f, .52f, .08f), false, TextAlignmentOptions.TopLeft);
            if (!sellable)
                TunasUI.Label(faceRect, "tidak dijual", 12, .04f, .0f, .96f, .22f, TunasUI.InkSoft, false, TextAlignmentOptions.Bottom);
        }
    }

    void BuildLines()
    {
        Clear(noteContent);
        var listings = Bin.Listings;
        emptyNote.gameObject.SetActive(listings.Count == 0);
        const float height = 62f;
        noteContent.sizeDelta = new Vector2(0, listings.Count * height);
        for (int i = 0; i < listings.Count; i++)
        {
            int line = i;
            var entry = listings[i];
            var row = TunasUI.Rect("Line " + i, noteContent, 0, 1, 1, 1);
            row.pivot = new Vector2(.5f, 1);
            row.sizeDelta = new Vector2(0, height);
            row.anchoredPosition = new Vector2(0, -i * height);
            if (i % 2 == 1) TunasUI.Fill(row, new Color(.9f, .82f, .66f, .35f), 4f);

            TunasUI.Icon(row, entry.item != null ? entry.item.icon : null, .005f, .1f, .09f, .9f);
            string stars = entry.qualityStars > 0 ? $" <color=#B07812>{new string('★', entry.qualityStars)}</color>" : "";
            TunasUI.Label(row, entry.DisplayName + stars, 20, .1f, .1f, .5f, .9f, TunasUI.Ink, true);
            TunasUI.Label(row, "×" + entry.count, 20, .5f, .1f, .6f, .9f, TunasUI.Ink, false, TextAlignmentOptions.Center);
            TunasUI.Label(row, entry.unitPriceSnapshot.ToString("N0"), 18, .6f, .1f, .74f, .9f, TunasUI.InkSoft, false, TextAlignmentOptions.MidlineRight);
            TunasUI.Label(row, TunasUI.Gold(entry.EstimatedTotal), 20, .74f, .1f, .9f, .9f, TunasUI.Ink, true, TextAlignmentOptions.MidlineRight);
            TunasUI.Button(row, "−1", .905f, .52f, 1f, .97f, () => Withdraw(line, false), TunasUI.Tone.Paper, 15);
            TunasUI.Button(row, "Ambil", .905f, .03f, 1f, .48f, () => Withdraw(line, true), TunasUI.Tone.Paper, 13);
        }
    }

    void RefreshTray()
    {
        var stack = selected >= 0 ? inventory.GetSlot(selected) : null;
        bool has = stack != null && stack.item != null && stack.count > 0;
        bool sellable = has && stack.item.CanSellAtMarket;
        if (has) quantity = Mathf.Clamp(quantity, 1, stack.count);
        itemIcon.sprite = has ? (stack.item.inventoryIllustration != null ? stack.item.inventoryIllustration : stack.item.icon) : null;
        itemIcon.enabled = itemIcon.sprite != null;
        itemName.text = has ? stack.DisplayName : "Pilih barang dari tas";
        if (!has) itemInfo.text = "Klik kotak di tas, atau pakai panah dan E.";
        else if (!sellable) itemInfo.text = "Barang ini tidak bisa dijual lewat peti.";
        else
        {
            int price = stack.item.GetMarketSellPrice(stack.qualityStars, stack.fishSizeCm);
            itemInfo.text = $"{TunasUI.Gold(price)} / buah  •  {quantity} buah = {TunasUI.Gold(price * quantity)}";
        }
        amount.text = quantity.ToString();
        depositButton.interactable = stackButton.interactable = sellable;
    }

    static void Clear(RectTransform content)
    {
        foreach (Transform child in content)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }
}
