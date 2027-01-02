using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Pasar Online": the player-to-player market. Buying, cancelling and the mailbox are handled by the
/// server; selling takes the items from the farm saved on the server (escrow), so the game saves first,
/// lets the server remove the items, then removes the same items from the live inventory and saves again.
/// Built in code; only present in gameplay scenes while playing online.
/// </summary>
public sealed class MarketplaceUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    const string MainMenuScene = "MainMenu";
    const int RowsPerPage = 8;
    static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");

    enum Tab { Buy, Sell, Mine, Mail }

    [Serializable] sealed class ListingDto
    {
        public string id, sellerName, itemId, itemName, category, status, createdAtUtc, expiresAtUtc;
        public bool mine;
        public int quality, quantity, remaining;
        public long unitPrice;
    }
    [Serializable] sealed class ListingList { public ListingDto[] items; }
    [Serializable] sealed class MailDto { public string id, itemId, itemName, source, createdAtUtc; public int quality, quantity; }
    [Serializable] sealed class MailList { public MailDto[] items; }
    [Serializable] sealed class BuyBody { public int quantity; }
    [Serializable] sealed class BuyResult { public long total, balance; }
    [Serializable] sealed class CreateBody { public string itemId; public int quality, quantity; public long unitPrice; }
    [Serializable] sealed class CreateResult { public long feePaid, balance; public int saveVersion; }
    [Serializable] sealed class SettingsDto { public int salesTaxPercent, listingFeePercent, listingHours, maxActiveListings; }

    sealed class SellEntry { public ItemSO item; public int quality, count; public OnlineCatalog.ItemDto catalog; }

    GameObject launcher, overlay, toolbar;
    RectTransform listRoot;
    TMP_Text balanceText, statusText, pageText, detailText, qtyText, priceHint, confirmLabel, sortLabel;
    TMP_InputField searchField, priceField;
    Button confirmButton, qtyMinus, qtyPlus, prevButton, nextButton;
    readonly List<Button> tabButtons = new();

    Tab tab;
    int page, selected = -1, quantity = 1;
    string sort = "price_asc";
    bool busy;
    ListingDto[] listings = Array.Empty<ListingDto>(), mine = Array.Empty<ListingDto>();
    MailDto[] mail = Array.Empty<MailDto>();
    readonly List<SellEntry> sellEntries = new();
    SettingsDto settings = new() { salesTaxPercent = 5, listingFeePercent = 1, listingHours = 48, maxActiveListings = 10 };
    Inventory inventory;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        IsOpen = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || scene.name == MainMenuScene || !SaveStorage.IsCloud) return;
        var host = new GameObject("Marketplace UI");
        SceneManager.MoveGameObjectToScene(host, scene);
        host.AddComponent<MarketplaceUI>();
    }

    void Awake() => Build();

    void OnDestroy()
    {
        if (IsOpen) ReleaseWorld();
        IsOpen = false;
        OnlineWallet.BalanceChanged -= HandleBalance;
    }

    void Update()
    {
        bool blocked = GameplayPauseMenu.BlocksGameplayInput || DataDrivenModal.Active != null || LoadingScreen.IsVisible || SaveSlotMenu.IsOpen;
        launcher.SetActive(!IsOpen && !blocked && OnlineWallet.Active);
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape) && !(searchField.isFocused || priceField.isFocused))
        {
            Close();
            GameplayInput.ConsumeCurrentFrame();
        }
    }

    // ---------- Open / close ----------

    void Open()
    {
        if (IsOpen || !OnlineWallet.Active) return;
        inventory = FindFirstObjectByType<Inventory>();
        IsOpen = true;
        overlay.SetActive(true);
        TimeManager.Instance?.AcquirePause(this);
        inventory?.GetComponent<PlayerController>()?.AcquireMovementLock(this);
        OnlineWallet.BalanceChanged += HandleBalance;
        HandleBalance(OnlineWallet.DisplayBalance);
        ShowTab(tab);
        LoadSettings();
        _ = OnlineWallet.Refresh();
    }

    void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        overlay.SetActive(false);
        OnlineWallet.BalanceChanged -= HandleBalance;
        ReleaseWorld();
    }

    void ReleaseWorld()
    {
        TimeManager.Instance?.ReleasePause(this);
        if (inventory != null) inventory.GetComponent<PlayerController>()?.ReleaseMovementLock(this);
    }

    void HandleBalance(long balance)
    {
        if (balanceText != null)
            balanceText.text = $"Dompet <b>{balance.ToString("N0", Id)} G</b>   ·   Kas Desa {OnlineWallet.Treasury.ToString("N0", Id)} G";
    }

    async void LoadSettings()
    {
        var response = await ApiClient.Send("GET", "/api/economy/settings");
        if (response.Ok && this != null) { settings = response.Read<SettingsDto>(); Render(); }
    }

    // ---------- Tabs and data ----------

    void ShowTab(Tab value)
    {
        tab = value; page = 0; selected = -1; quantity = 1;
        for (int i = 0; i < tabButtons.Count; i++) CommerceUIStyle.Selection(tabButtons[i], i == (int)tab);
        toolbar.SetActive(tab == Tab.Buy);
        priceField.gameObject.SetActive(tab == Tab.Sell);
        priceHint.gameObject.SetActive(tab == Tab.Sell);
        Status(tab switch
        {
            Tab.Sell => $"Barang dipasang {settings.listingHours} jam. Biaya pasang {settings.listingFeePercent}% dan pajak {settings.salesTaxPercent}% masuk Kas Desa.",
            Tab.Mail => "Barang yang dibeli atau batal terjual menunggu di sini.",
            _ => null,
        });
        Reload();
    }

    async void Reload()
    {
        Tab requested = tab;
        if (requested == Tab.Sell) { BuildSellEntries(); Render(); return; }

        string path = requested switch
        {
            Tab.Buy => $"/api/market/listings?sort={sort}&q={UnityWebRequest.EscapeURL(searchField.text.Trim())}",
            Tab.Mine => "/api/market/listings/mine",
            _ => "/api/mailbox",
        };
        SetBusy(true, "Memuat…");
        var response = await OnlineSession.Send("GET", path);
        if (this == null || tab != requested) return;
        SetBusy(false, response.Ok ? null : response.Message);
        if (!response.Ok) return;

        string wrapped = "{\"items\":" + response.body + "}";
        if (requested == Tab.Mail) mail = JsonUtility.FromJson<MailList>(wrapped).items ?? Array.Empty<MailDto>();
        else if (requested == Tab.Mine) mine = JsonUtility.FromJson<ListingList>(wrapped).items ?? Array.Empty<ListingDto>();
        else listings = (JsonUtility.FromJson<ListingList>(wrapped).items ?? Array.Empty<ListingDto>()).Where(l => !l.mine).ToArray();
        selected = -1;
        Render();
    }

    void BuildSellEntries()
    {
        sellEntries.Clear();
        if (inventory == null) return;
        foreach (var group in inventory.slots
                     .Where(s => s != null && s.item != null && s.count > 0)
                     .GroupBy(s => (s.item, s.qualityStars)))
        {
            var item = group.Key.item;
            var catalog = OnlineCatalog.Find(item.Id);
            if (catalog == null || !catalog.tradeable || item.isKeyItem || item.isNotSellable) continue;
            sellEntries.Add(new SellEntry { item = item, quality = group.Key.qualityStars, count = group.Sum(s => s.count), catalog = catalog });
        }
    }

    int Count => tab switch { Tab.Buy => listings.Length, Tab.Sell => sellEntries.Count, Tab.Mine => mine.Length, _ => mail.Length };

    // ---------- Rendering ----------

    void Render()
    {
        if (!IsOpen) return;
        for (int i = listRoot.childCount - 1; i >= 0; i--) Destroy(listRoot.GetChild(i).gameObject);

        int pages = Mathf.Max(1, Mathf.CeilToInt(Count / (float)RowsPerPage));
        page = Mathf.Clamp(page, 0, pages - 1);
        pageText.text = $"{page + 1} / {pages}";
        prevButton.interactable = page > 0;
        nextButton.interactable = page < pages - 1;

        if (Count == 0)
        {
            var empty = CommerceUIStyle.Label("Empty", listRoot, tab switch
            {
                Tab.Buy => "Belum ada barang dijual. Coba kata kunci lain.",
                Tab.Sell => "Tidak ada barang di tas yang bisa dijual di pasar.",
                Tab.Mine => "Kamu belum memasang barang.",
                _ => "Kotak surat kosong.",
            }, 22, .02f, .8f, .96f, .12f);
            empty.alignment = TextAlignmentOptions.Center;
            empty.color = GameplayHUDStyle.Muted;
        }

        for (int row = 0; row < RowsPerPage; row++)
        {
            int index = page * RowsPerPage + row;
            if (index >= Count) break;
            BuildRow(index, 1f - (row + 1f) / RowsPerPage);
        }
        RenderAction();
    }

    void BuildRow(int index, float y)
    {
        const float h = 1f / RowsPerPage;
        var button = CommerceUIStyle.Button("Row " + index, listRoot, "", 0f, y + h * .06f, 1f, h * .88f);
        CommerceUIStyle.Selection(button, index == selected);
        button.onClick.AddListener(() => Select(index));
        Transform t = button.transform;

        string itemId, title, detail, right;
        switch (tab)
        {
            case Tab.Buy:
            {
                var l = listings[index];
                itemId = l.itemId;
                title = $"{l.itemName}{Stars(l.quality)}";
                detail = $"Penjual {l.sellerName}   ·   sisa {l.remaining}";
                right = $"{l.unitPrice.ToString("N0", Id)} G / item";
                break;
            }
            case Tab.Sell:
            {
                var e = sellEntries[index];
                itemId = e.item.Id;
                title = $"{e.item.itemName}{Stars(e.quality)}";
                detail = $"Di tas {e.count}   ·   harga wajar {e.catalog.minPrice.ToString("N0", Id)}–{e.catalog.maxPrice.ToString("N0", Id)} G";
                right = $"acuan {e.catalog.referencePrice.ToString("N0", Id)} G";
                break;
            }
            case Tab.Mine:
            {
                var l = mine[index];
                itemId = l.itemId;
                title = $"{l.itemName}{Stars(l.quality)}  ·  {StatusLabel(l.status)}";
                detail = $"Terjual {l.quantity - l.remaining}/{l.quantity}   ·   s.d. {OnlineSession.ParseUtc(l.expiresAtUtc, DateTime.UtcNow).ToLocalTime():dd/MM HH:mm}";
                right = $"{l.unitPrice.ToString("N0", Id)} G / item";
                break;
            }
            default:
            {
                var m = mail[index];
                itemId = m.itemId;
                title = $"{m.itemName}{Stars(m.quality)} × {m.quantity}";
                detail = m.source switch { "purchase" => "Hasil pembelian", "listing_expired" => "Tidak laku (masa tayang habis)", _ => "Penjualan dibatalkan" };
                right = OnlineSession.ParseUtc(m.createdAtUtc, DateTime.UtcNow).ToLocalTime().ToString("dd/MM HH:mm");
                break;
            }
        }

        var icon = CommerceUIStyle.ImageSlot("Icon", t, .01f, .1f, .05f, .8f);
        CommerceUIStyle.Icon(icon, ItemCatalog.Resolve(itemId));
        CommerceUIStyle.Label("Title", t, title, 21, .075f, .48f, .6f, .46f, true);
        CommerceUIStyle.Label("Detail", t, detail, 16, .075f, .06f, .6f, .42f).color = GameplayHUDStyle.Muted;
        var price = CommerceUIStyle.Label("Price", t, right, 20, .68f, .1f, .3f, .8f);
        price.alignment = TextAlignmentOptions.MidlineRight;
        price.color = CommerceUIStyle.Gold;
    }

    void Select(int index)
    {
        if (busy) return;
        selected = index; quantity = 1;
        if (tab == Tab.Sell) priceField.text = sellEntries[index].catalog.referencePrice.ToString(CultureInfo.InvariantCulture);
        Render();
    }

    /// <summary>The bottom bar: what the confirm button will do for the selected row.</summary>
    void RenderAction()
    {
        bool hasSelection = selected >= 0 && selected < Count;
        int max = !hasSelection ? 1 : tab switch
        {
            Tab.Buy => listings[selected].remaining,
            Tab.Sell => sellEntries[selected].count,
            _ => 1,
        };
        quantity = Mathf.Clamp(quantity, 1, Mathf.Max(1, max));
        bool quantityMatters = hasSelection && (tab == Tab.Buy || tab == Tab.Sell);
        qtyMinus.gameObject.SetActive(quantityMatters);
        qtyPlus.gameObject.SetActive(quantityMatters);
        qtyText.gameObject.SetActive(quantityMatters);
        qtyText.text = $"{quantity} / {max}";
        priceField.interactable = hasSelection;

        string action = null, detail = "Pilih barang dari daftar.";
        bool canConfirm = hasSelection && !busy;
        if (hasSelection)
        {
            switch (tab)
            {
                case Tab.Buy:
                {
                    long total = listings[selected].unitPrice * quantity;
                    action = $"Beli {total.ToString("N0", Id)} G";
                    detail = $"Barang masuk Kotak Surat. Saldo setelah beli {(OnlineWallet.DisplayBalance - total).ToString("N0", Id)} G.";
                    canConfirm &= total <= OnlineWallet.DisplayBalance;
                    break;
                }
                case Tab.Sell:
                {
                    var e = sellEntries[selected];
                    bool valid = long.TryParse(priceField.text, out long unit) && unit >= e.catalog.minPrice && unit <= e.catalog.maxPrice;
                    long gross = valid ? unit * quantity : 0;
                    long fee = Math.Max(1, gross * settings.listingFeePercent / 100);
                    long tax = gross * settings.salesTaxPercent / 100;
                    priceHint.text = $"Harga/item ({e.catalog.minPrice.ToString("N0", Id)}–{e.catalog.maxPrice.ToString("N0", Id)} G)";
                    action = "Pasang di pasar";
                    detail = valid
                        ? $"Biaya pasang {fee.ToString("N0", Id)} G sekarang. Jika laku semua kamu terima {(gross - tax).ToString("N0", Id)} G (pajak {tax.ToString("N0", Id)} G)."
                        : "Harga di luar rentang yang diizinkan.";
                    canConfirm &= valid && fee <= OnlineWallet.DisplayBalance;
                    break;
                }
                case Tab.Mine:
                {
                    bool active = mine[selected].status == "Active";
                    action = active ? "Batalkan" : StatusLabel(mine[selected].status);
                    detail = active ? "Barang yang belum laku dikirim ke Kotak Surat." : "Barang ini sudah tidak dipasang.";
                    canConfirm &= active;
                    break;
                }
                default:
                {
                    var m = mail[selected];
                    var item = ItemCatalog.Resolve(m.itemId);
                    bool fits = item != null && inventory != null && inventory.CanAdd(item, m.quantity, m.quality);
                    action = "Ambil ke tas";
                    detail = item == null ? "Item tidak dikenal oleh versi game ini." : fits ? "Barang masuk ke tas lalu game disimpan." : "Tas penuh. Kosongkan tas terlebih dahulu.";
                    canConfirm &= fits;
                    break;
                }
            }
        }
        detailText.text = detail;
        confirmLabel.text = action ?? "—";
        confirmButton.interactable = canConfirm;
    }

    void ChangeQuantity(int direction)
    {
        int step = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 10 : 1;
        quantity += direction * step;
        RenderAction();
    }

    // ---------- Actions ----------

    void Confirm()
    {
        if (busy || selected < 0 || selected >= Count) return;
        switch (tab)
        {
            case Tab.Buy: Buy(listings[selected], quantity); break;
            case Tab.Sell: Sell(sellEntries[selected], quantity, long.Parse(priceField.text)); break;
            case Tab.Mine: CancelListing(mine[selected]); break;
            default: Claim(mail[selected]); break;
        }
    }

    async void Buy(ListingDto listing, int count)
    {
        SetBusy(true, "Membeli…");
        var response = await OnlineSession.Send("POST", $"/api/market/listings/{listing.id}/buy", new BuyBody { quantity = count });
        if (this == null) return;
        if (response.Ok)
        {
            var result = response.Read<BuyResult>();
            OnlineWallet.AcceptServerBalance(result.balance);
            SetBusy(false, $"Dibeli {listing.itemName} × {count} seharga {result.total.ToString("N0", Id)} G. Ambil di tab Kotak Surat.");
        }
        else SetBusy(false, response.Message);
        Reload();
    }

    async void Sell(SellEntry entry, int count, long unitPrice)
    {
        var store = CloudSaveStore.Active;
        var save = SaveManager.Instance;
        if (store == null || save == null || inventory == null) { Status("Kebun online belum siap."); return; }

        // The server takes the items out of the farm it has, so it must have the current farm first.
        SetBusy(true, "Menyimpan kebun ke server…");
        save.SaveGame();
        if (!await store.Flush())
        {
            if (this != null) SetBusy(false, "Kebun belum tersimpan di server. Coba lagi sebentar lagi.");
            return;
        }

        store.Hold();
        string message;
        try
        {
            if (this != null) Status("Memasang barang…");
            var response = await OnlineSession.Send("POST", "/api/market/listings", new CreateBody
            {
                itemId = entry.item.Id, quality = entry.quality, quantity = count, unitPrice = unitPrice,
            });
            if (!response.Ok)
            {
                message = response.Message;
            }
            else
            {
                var result = response.Read<CreateResult>();
                store.AdoptServerVersion(result.saveVersion);
                RemoveLikeServer(entry.item, entry.quality, count);
                OnlineWallet.AcceptServerBalance(result.balance);
                message = $"{entry.item.itemName} × {count} dipasang. Biaya {result.feePaid.ToString("N0", Id)} G.";
            }
        }
        finally
        {
            store.Release();
        }
        // Saves the live game (now without the listed items) on top of the server's version.
        save.SaveGame();
        if (this == null) return;
        SetBusy(false, message);
        Reload();
    }

    /// <summary>Same order as the server escrow: matching stacks from the last slot backwards.</summary>
    void RemoveLikeServer(ItemSO item, int quality, int count)
    {
        for (int i = inventory.slots.Count - 1; i >= 0 && count > 0; i--)
        {
            var stack = inventory.slots[i];
            if (stack == null || stack.item == null || stack.item.Id != item.Id || stack.qualityStars != quality) continue;
            int take = Mathf.Min(stack.count, count);
            if (inventory.RemoveFromSlot(i, take)) count -= take;
        }
        if (count > 0) Debug.LogWarning($"[MARKET] {count} {item.Id} tidak ditemukan di tas saat escrow.");
    }

    async void CancelListing(ListingDto listing)
    {
        SetBusy(true, "Membatalkan…");
        var response = await OnlineSession.Send("POST", $"/api/market/listings/{listing.id}/cancel");
        if (this == null) return;
        SetBusy(false, response.Ok ? "Dibatalkan. Sisa barang ada di Kotak Surat." : response.Message);
        Reload();
    }

    async void Claim(MailDto entry)
    {
        var item = ItemCatalog.Resolve(entry.itemId);
        if (item == null || inventory == null || !inventory.CanAdd(item, entry.quantity, entry.quality))
        {
            Status("Tas penuh atau item tidak dikenal.");
            return;
        }
        SetBusy(true, "Mengambil barang…");
        var response = await OnlineSession.Send("POST", $"/api/mailbox/{entry.id}/claim");
        if (this == null) return;
        if (response.Ok)
        {
            if (!inventory.Add(item, entry.quantity, entry.quality))
                Debug.LogError($"[MARKET] Gagal memasukkan {entry.itemId} × {entry.quantity} setelah diambil dari kotak surat.");
            SaveManager.Instance?.SaveGame();
            SetBusy(false, $"{entry.itemName} × {entry.quantity} masuk ke tas.");
        }
        else SetBusy(false, response.Message);
        Reload();
    }

    // ---------- Helpers ----------

    void SetBusy(bool value, string message)
    {
        busy = value;
        Status(message);
        RenderAction();
    }

    void Status(string message)
    {
        if (statusText != null) statusText.text = message ?? "";
    }

    static string Stars(int quality) => quality > 0 ? $"  ({quality} bintang)" : "";

    static string StatusLabel(string status) => status switch
    {
        "Active" => "Dipasang",
        "SoldOut" => "Terjual habis",
        "Cancelled" => "Dibatalkan",
        "Expired" => "Kedaluwarsa",
        _ => status,
    };

    // ---------- Building ----------

    void Build()
    {
        var canvasObject = new GameObject("Marketplace Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 440;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        Transform root = canvasObject.transform;

        var launcherRect = GameplayHUDStyle.Rect("Pasar Online Button", root, Vector2.one, Vector2.one);
        launcherRect.pivot = Vector2.one;
        launcherRect.sizeDelta = new Vector2(190, 56);
        launcherRect.anchoredPosition = new Vector2(-20, -96);
        var openButton = CommerceUIStyle.Button("Button", launcherRect, "Pasar Online", 0, 0, 1, 1, true);
        openButton.onClick.AddListener(Open);
        launcher = launcherRect.gameObject;

        var shadeRect = GameplayHUDStyle.Rect("Overlay", root, Vector2.zero, Vector2.one);
        var shade = shadeRect.gameObject.AddComponent<Image>();
        shade.color = new Color(0, 0, 0, .45f);
        overlay = shadeRect.gameObject;

        var window = CommerceUIStyle.Panel("Window", overlay.transform, .1f, .06f, .8f, .88f, CommerceUIStyle.Ink);
        window.raycastTarget = true;
        Transform w = window.transform;

        CommerceUIStyle.Label("Title", w, "Pasar Online", 32, .03f, .915f, .3f, .065f, true);
        balanceText = CommerceUIStyle.Label("Balance", w, "", 21, .33f, .915f, .58f, .065f);
        balanceText.alignment = TextAlignmentOptions.MidlineRight;
        balanceText.richText = true;
        CommerceUIStyle.Button("Close", w, "×", .93f, .92f, .05f, .06f).onClick.AddListener(Close);

        string[] names = { "Beli", "Jual", "Barang Saya", "Kotak Surat" };
        for (int i = 0; i < names.Length; i++)
        {
            var captured = (Tab)i;
            var button = CommerceUIStyle.Button(names[i] + " Tab", w, names[i], .03f + i * .175f, .84f, .165f, .06f);
            button.onClick.AddListener(() => { if (!busy) ShowTab(captured); });
            tabButtons.Add(button);
        }
        CommerceUIStyle.Button("Reload", w, "Muat ulang", .80f, .84f, .17f, .06f).onClick.AddListener(() =>
        {
            if (busy) return;
            _ = OnlineWallet.Refresh();
            Reload();
        });

        toolbar = CommerceUIStyle.Rect("Toolbar", w, .03f, .765f, .94f, .06f).gameObject;
        searchField = LoginScreen.InputField(toolbar.transform, "Cari nama barang…", false);
        Place(searchField.transform, 0f, 0f, .5f, 1f);
        searchField.onSubmit.AddListener(_ => { if (!busy) { page = 0; Reload(); } });
        CommerceUIStyle.Button("Search", toolbar.transform, "Cari", .52f, 0f, .14f, 1f).onClick.AddListener(() => { if (!busy) { page = 0; Reload(); } });
        var sortButton = CommerceUIStyle.Button("Sort", toolbar.transform, "", .68f, 0f, .32f, 1f);
        sortLabel = sortButton.GetComponentInChildren<TMP_Text>();
        sortLabel.text = "Urut: termurah";
        sortButton.onClick.AddListener(() =>
        {
            if (busy) return;
            sort = sort == "price_asc" ? "price_desc" : sort == "price_desc" ? "newest" : "price_asc";
            sortLabel.text = sort == "price_asc" ? "Urut: termurah" : sort == "price_desc" ? "Urut: termahal" : "Urut: terbaru";
            Reload();
        });

        listRoot = CommerceUIStyle.Rect("List", w, .03f, .2f, .94f, .555f);

        prevButton = CommerceUIStyle.Button("Prev", w, "<", .03f, .135f, .06f, .05f);
        prevButton.onClick.AddListener(() => { page--; selected = -1; Render(); });
        pageText = CommerceUIStyle.Label("Page", w, "", 18, .09f, .135f, .1f, .05f);
        pageText.alignment = TextAlignmentOptions.Center;
        nextButton = CommerceUIStyle.Button("Next", w, ">", .19f, .135f, .06f, .05f);
        nextButton.onClick.AddListener(() => { page++; selected = -1; Render(); });
        detailText = CommerceUIStyle.Label("Detail", w, "", 18, .28f, .13f, .69f, .06f);
        detailText.textWrappingMode = TextWrappingModes.Normal;

        qtyMinus = CommerceUIStyle.Button("Qty Minus", w, "-", .03f, .065f, .05f, .055f);
        qtyMinus.onClick.AddListener(() => ChangeQuantity(-1));
        qtyText = CommerceUIStyle.Label("Qty", w, "", 20, .085f, .065f, .1f, .055f);
        qtyText.alignment = TextAlignmentOptions.Center;
        qtyPlus = CommerceUIStyle.Button("Qty Plus", w, "+", .19f, .065f, .05f, .055f);
        qtyPlus.onClick.AddListener(() => ChangeQuantity(1));
        priceHint = CommerceUIStyle.Label("Price Hint", w, "", 16, .26f, .065f, .22f, .055f);
        priceHint.color = GameplayHUDStyle.Muted;
        priceField = LoginScreen.InputField(w, "Harga per item", false);
        priceField.contentType = TMP_InputField.ContentType.IntegerNumber;
        priceField.characterLimit = 10;
        priceField.onValueChanged.AddListener(_ => RenderAction());
        Place(priceField.transform, .49f, .065f, .22f, .055f);

        confirmButton = CommerceUIStyle.Button("Confirm", w, "", .73f, .06f, .24f, .065f, true);
        confirmLabel = confirmButton.GetComponentInChildren<TMP_Text>();
        confirmButton.onClick.AddListener(Confirm);

        statusText = CommerceUIStyle.Label("Status", w, "", 17, .03f, .01f, .94f, .045f);
        statusText.color = CommerceUIStyle.Gold;

        overlay.SetActive(false);
        launcher.SetActive(false);
    }

    static void Place(Transform target, float x, float y, float width, float height)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = new Vector2(x, y);
        rect.anchorMax = new Vector2(x + width, y + height);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
