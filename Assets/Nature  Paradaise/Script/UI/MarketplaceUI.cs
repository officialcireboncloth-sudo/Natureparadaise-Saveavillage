using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// "Pasar Online": the player-to-player market, opened from the Nature Connect dock.
/// Tabs: Jelajahi (browse with categories and what is popular), Favorit (items marked with the heart, kept on
/// this device), Jual Barang (list items from the bag), Barang Saya (purchases waiting to be collected and own
/// listings) and Riwayat (trades). Buying, cancelling and the market mailbox are handled by the server; selling
/// takes the items from the farm saved on the server (escrow), so the game saves first, lets the server remove
/// the items, then removes the same items from the live inventory and saves again.
/// </summary>
public sealed class MarketplaceUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    static MarketplaceUI active;

    const string MainMenuScene = "MainMenu";
    const string FavoritesKey = "Market.Favorites";
    const float W = 1209, H = 667;
    const float CardH = 108, Gap = 12;
    static readonly CultureInfo Id = CultureInfo.GetCultureInfo("id-ID");

    enum Tab { Browse, Favorite, Sell, Mine, History }

    [Serializable] sealed class ListingDto
    {
        public string id, sellerName, itemId, itemName, category, status, createdAtUtc, expiresAtUtc;
        public bool mine;
        public int quality, quantity, remaining, sold;
        public long unitPrice;
    }
    [Serializable] sealed class ListingList { public ListingDto[] items; }
    [Serializable] sealed class MailDto { public string id, itemId, itemName, source, createdAtUtc; public int quality, quantity; }
    [Serializable] sealed class MailList { public MailDto[] items; }
    [Serializable] sealed class TradeDto { public long id, unitPrice, total, tax; public string itemId, itemName, createdAtUtc, counterparty; public int quality, quantity; public bool bought; }
    [Serializable] sealed class TradeList { public TradeDto[] items; }
    [Serializable] sealed class PriceDto { public string itemId; public long lowestActive, lastTrade; public int activeListings, sold7d; }
    [Serializable] sealed class PriceList { public PriceDto[] items; }
    [Serializable] sealed class BuyBody { public int quantity; }
    [Serializable] sealed class BuyResult { public long total, balance; }
    [Serializable] sealed class CreateBody { public string itemId; public int quality, quantity; public long unitPrice; }
    [Serializable] sealed class CreateResult { public long feePaid, balance; public int saveVersion; }
    [Serializable] sealed class SettingsDto { public int salesTaxPercent, listingFeePercent, listingHours, maxActiveListings; }

    sealed class SellEntry { public ItemSO item; public int quality, count; public OnlineCatalog.ItemDto catalog; }

    /// <summary>One card in the grid, whatever the tab.</summary>
    sealed class CardData
    {
        public string itemId, title, sub, subIcon = "ic_penjual", price, right;
        public MainMenuIcon.Kind subKind = MainMenuIcon.Kind.Person;
        public int quality;
        public bool favorable;
        public Action open;
    }

    sealed class Category
    {
        public string label, file;
        public string[] kinds;
        public bool rare;
        public MainMenuIcon.Kind fallback;
    }

    static readonly Category[] Categories =
    {
        new() { label = "Semua Barang", file = "kat_semua", fallback = MainMenuIcon.Kind.Grid },
        new() { label = "Hasil Panen", file = "kat_panen", kinds = new[] { "Food" }, fallback = MainMenuIcon.Kind.Bag },
        new() { label = "Bibit & Tanaman", file = "kat_bibit", kinds = new[] { "Seed" }, fallback = MainMenuIcon.Kind.Sprout },
        new() { label = "Ikan", file = "kat_ikan", kinds = new[] { "Fish" }, fallback = MainMenuIcon.Kind.Fish },
        new() { label = "Produk Ternak", file = "kat_ternak", kinds = new[] { "AnimalProduct" }, fallback = MainMenuIcon.Kind.Drop },
        new() { label = "Material", file = "kat_material", kinds = new[] { "Material" }, fallback = MainMenuIcon.Kind.Box },
        new() { label = "Peralatan", file = "kat_peralatan", kinds = new[] { "Tool", "Bait" }, fallback = MainMenuIcon.Kind.Settings },
        new() { label = "Lainnya", file = "kat_lainnya", kinds = new[] { "General" }, fallback = MainMenuIcon.Kind.Box },
        new() { label = "Item Langka", file = "kat_langka", rare = true, fallback = MainMenuIcon.Kind.Sparkle },
    };

    static readonly (string key, string label)[] Sorts = { ("newest", "Terbaru"), ("price_asc", "Termurah"), ("price_desc", "Termahal") };
    static readonly string[] QualityFilters = { "Semua kualitas", "Bintang 1 ke atas", "Bintang 2 ke atas", "Bintang 3" };

    RectTransform panel, body, popupLayer, menuLayer, toast;
    GameObject overlay, sortButton, filterButton;
    TMP_Text balanceText, sortLabel, toastText;
    TMP_InputField searchField;
    ConnectStyle.ButtonParts filterParts;
    readonly List<ConnectStyle.ButtonParts> tabButtons = new();
    readonly List<GameObject> tabDots = new();

    Tab tab;
    int category, sortIndex, qualityMin;
    bool busy, preview;
    float toastUntil;
    ListingDto[] listings = Array.Empty<ListingDto>(), mine = Array.Empty<ListingDto>();
    MailDto[] mail = Array.Empty<MailDto>();
    TradeDto[] trades = Array.Empty<TradeDto>();
    PriceDto[] popular = Array.Empty<PriceDto>();
    readonly List<SellEntry> sellEntries = new();
    readonly HashSet<string> favorites = new();
    SettingsDto settings = new() { salesTaxPercent = 5, listingFeePercent = 1, listingHours = 48, maxActiveListings = 10 };
    Inventory inventory;

    // Detail card state
    Action popupConfirm;
    Func<int> popupMax;
    Action popupRefresh;
    int popupQty = 1;

    public static void OpenActive() { if (active != null) active.Open(); }
    public static void CloseActive() { if (active != null) active.Close(); }

#if UNITY_EDITOR
    /// <summary>Editor screenshots only: opens on sample listings without calling the server.</summary>
    public static void EditorPreview(int tabIndex, int detail)
    {
        if (active == null) new GameObject("Marketplace UI (preview)").AddComponent<MarketplaceUI>();
        var m = active;
        m.preview = true;
        if (!IsOpen)
        {
            m.inventory = FindFirstObjectByType<Inventory>();
            IsOpen = true;
            m.overlay.SetActive(true);
            m.balanceText.text = "9.998 G";
        }
        (string id, string seller, long price, int stock, int quality)[] rows =
        {
            ("item.watermelon", "Luna", 120, 48, 0), ("item.seed", "Rafi", 200, 30, 0), ("item.apple_fruit", "Elara", 150, 72, 2),
            ("item.wood", "Mika", 80, 160, 0), ("item.koi", "Rowan", 500, 12, 3), ("item.egg", "Dara", 100, 64, 1),
            ("item.melon_mutation", "Sena", 300, 28, 0), ("item.axe_tool", "Hadi", 350, 2, 0), ("item.egg", "Nara", 95, 20, 0),
            ("item.koi", "Bima", 520, 4, 1),
        };
        m.listings = rows.Select((r, i) =>
        {
            var item = ItemCatalog.Resolve(r.id);
            return new ListingDto
            {
                id = "preview-" + i, sellerName = r.seller, itemId = r.id, itemName = item != null ? item.itemName : r.id,
                category = OnlineCatalog.Find(r.id)?.category, unitPrice = r.price, quantity = r.stock, remaining = r.stock,
                quality = r.quality, status = "Active",
            };
        }).ToArray();
        m.popular = new[]
        {
            new PriceDto { itemId = "item.apple_fruit", lowestActive = 150, activeListings = 32, sold7d = 324 },
            new PriceDto { itemId = "item.koi", lowestActive = 500, activeListings = 19, sold7d = 198 },
            new PriceDto { itemId = "item.wood", lowestActive = 80, activeListings = 42, sold7d = 421 },
        };
        m.mail = new[] { new MailDto { id = "m1", itemId = "item.koi", itemName = "Koi", quantity = 1, source = "purchase", createdAtUtc = DateTime.UtcNow.ToString("o") } };
        m.favorites.Add("item.koi");
        m.ClosePopup();
        m.ShowTab((Tab)tabIndex);
        if (detail >= 0 && detail < m.listings.Length) m.OpenListing(m.listings[detail]);
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        IsOpen = false;
        active = null;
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

    void Awake()
    {
        active = this;
        foreach (var id in PlayerPrefs.GetString(FavoritesKey, "").Split(',', StringSplitOptions.RemoveEmptyEntries)) favorites.Add(id);
        Build();
    }

    void OnDestroy()
    {
        if (IsOpen) ReleaseWorld();
        IsOpen = false;
        if (active == this) active = null;
        OnlineWallet.BalanceChanged -= HandleBalance;
    }

    void Update()
    {
        if (toast.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.gameObject.SetActive(false);
        if (!IsOpen || !Input.GetKeyDown(KeyCode.Escape) || searchField.isFocused) return;
        if (menuLayer.gameObject.activeSelf) CloseMenu();
        else if (popupLayer.gameObject.activeSelf) ClosePopup();
        else Close();
        GameplayInput.ConsumeCurrentFrame();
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
        ClosePopup();
        ShowTab(tab);
        LoadSettings();
        LoadMail(false);
        _ = OnlineWallet.Refresh();
    }

    void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        ClosePopup();
        CloseMenu();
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
        if (balanceText != null) balanceText.text = $"{balance.ToString("N0", Id)} G";
    }

    async void LoadSettings()
    {
        if (preview) return;
        var response = await ApiClient.Send("GET", "/api/economy/settings");
        if (response.Ok && this != null) settings = response.Read<SettingsDto>();
    }

    // ---------- Tabs and data ----------

    void ShowTab(Tab value)
    {
        tab = value;
        CloseMenu();
        for (int i = 0; i < tabButtons.Count; i++)
            ConnectStyle.Paint(tabButtons[i], i == (int)tab ? ConnectStyle.Tone.Tab : ConnectStyle.Tone.Plain);
        bool browsing = tab == Tab.Browse || tab == Tab.Favorite;
        sortButton.SetActive(browsing);
        filterButton.SetActive(browsing);
        var searchRect = (RectTransform)searchField.transform;
        searchRect.sizeDelta = new Vector2(browsing ? SearchWidth : W - 38, 48);
        searchField.SetTextWithoutNotify(tab == Tab.Browse ? searchField.text : "");
        ((TMP_Text)searchField.placeholder).text = tab switch
        {
            Tab.Sell => "Cari barang di tas…",
            Tab.Mine => "Cari barang yang kamu pasang…",
            Tab.History => "Cari riwayat…",
            _ => "Cari nama item atau penjual…",
        };
        Reload();
    }

    async void Reload()
    {
        Tab requested = tab;
        if (requested == Tab.Sell || preview) { if (requested == Tab.Sell) BuildSellEntries(); Render(); return; }
        if (requested == Tab.Browse) LoadPopular();

        string path = requested switch
        {
            Tab.Mine => "/api/market/listings/mine",
            Tab.History => "/api/market/trades/mine",
            _ => $"/api/market/listings?sort={Sorts[sortIndex].key}&q={UnityEngine.Networking.UnityWebRequest.EscapeURL(requested == Tab.Browse ? searchField.text.Trim() : "")}",
        };
        busy = true;
        Render();
        var response = await OnlineSession.Send("GET", path);
        if (this == null) return;
        busy = false;
        if (tab != requested) return;
        if (!response.Ok) { Toast(response.Message); Render(); return; }

        string wrapped = "{\"items\":" + response.body + "}";
        switch (requested)
        {
            case Tab.Mine:
                mine = JsonUtility.FromJson<ListingList>(wrapped).items ?? Array.Empty<ListingDto>();
                LoadMail(true);
                break;
            case Tab.History:
                trades = JsonUtility.FromJson<TradeList>(wrapped.Replace(":null", ":\"\"")).items ?? Array.Empty<TradeDto>();
                break;
            default:
                listings = (JsonUtility.FromJson<ListingList>(wrapped).items ?? Array.Empty<ListingDto>()).Where(l => !l.mine).ToArray();
                break;
        }
        Render();
    }

    async void LoadPopular()
    {
        var response = await ApiClient.Send("GET", "/api/market/prices");
        if (this == null || !response.Ok) return;
        popular = (JsonUtility.FromJson<PriceList>("{\"items\":" + response.body.Replace(":null", ":0") + "}").items ?? Array.Empty<PriceDto>())
            .Where(p => p.activeListings > 0 && p.lowestActive > 0 && ItemCatalog.Resolve(p.itemId) != null)
            .OrderByDescending(p => p.sold7d).ThenByDescending(p => p.activeListings).Take(3).ToArray();
        if (tab == Tab.Browse && IsOpen) Render();
    }

    async void LoadMail(bool render)
    {
        if (preview) return;
        var response = await OnlineSession.Send("GET", "/api/mailbox");
        if (this == null || !response.Ok) return;
        mail = JsonUtility.FromJson<MailList>("{\"items\":" + response.body + "}").items ?? Array.Empty<MailDto>();
        UpdateTabDots();
        if (render && tab == Tab.Mine && IsOpen) Render();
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

    static bool InCategory(ListingDto listing, Category c)
    {
        if (c.rare) return listing.quality >= 3 || (listing.itemId ?? "").Contains("mutation");
        if (c.kinds == null) return true;
        string kind = listing.category;
        if (string.IsNullOrEmpty(kind)) kind = OnlineCatalog.Find(listing.itemId)?.category;
        return c.kinds.Any(k => string.Equals(k, kind, StringComparison.OrdinalIgnoreCase));
    }

    bool Matches(string text)
    {
        string q = searchField.text.Trim();
        return q.Length == 0 || (text ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    void UpdateTabDots()
    {
        if (tabDots.Count > (int)Tab.Mine) tabDots[(int)Tab.Mine].SetActive(mail.Length > 0);
    }

    // ---------- Cards ----------

    List<CardData> Cards()
    {
        var list = new List<CardData>();
        switch (tab)
        {
            case Tab.Browse:
            case Tab.Favorite:
                foreach (var l in listings)
                {
                    if (!InCategory(l, Categories[category]) || l.quality < qualityMin) continue;
                    if (tab == Tab.Favorite && !favorites.Contains(l.itemId)) continue;
                    if (tab == Tab.Favorite && !Matches(l.itemName + " " + l.sellerName)) continue;
                    var captured = l;
                    list.Add(new CardData
                    {
                        itemId = l.itemId, title = l.itemName, sub = l.sellerName, quality = l.quality, favorable = true,
                        price = $"{l.unitPrice.ToString("N0", Id)} G", right = $"Stok: {l.remaining}",
                        open = () => OpenListing(captured),
                    });
                }
                break;
            case Tab.Sell:
                foreach (var e in sellEntries)
                {
                    if (!Matches(e.item.itemName)) continue;
                    var captured = e;
                    list.Add(new CardData
                    {
                        itemId = e.item.Id, title = e.item.itemName, quality = e.quality,
                        sub = $"Wajar {e.catalog.minPrice.ToString("N0", Id)}–{e.catalog.maxPrice.ToString("N0", Id)} G",
                        subIcon = "ic_jual", subKind = MainMenuIcon.Kind.Tag,
                        price = $"{e.catalog.referencePrice.ToString("N0", Id)} G", right = $"Di tas: {e.count}",
                        open = () => OpenSell(captured),
                    });
                }
                break;
            case Tab.Mine:
                foreach (var m in mail)
                {
                    if (!Matches(m.itemName)) continue;
                    var captured = m;
                    list.Add(new CardData
                    {
                        itemId = m.itemId, title = $"{m.itemName} ×{m.quantity}", quality = m.quality,
                        sub = m.source switch { "purchase" => "Siap diambil", "listing_expired" => "Tidak laku, kembali", _ => "Batal dijual" },
                        subIcon = "ic_kotak_surat", subKind = MainMenuIcon.Kind.Mail,
                        right = "Ambil", open = () => OpenMail(captured),
                    });
                }
                foreach (var l in mine)
                {
                    if (!Matches(l.itemName)) continue;
                    var captured = l;
                    list.Add(new CardData
                    {
                        itemId = l.itemId, title = l.itemName, quality = l.quality,
                        sub = StatusLabel(l.status), subIcon = "ic_riwayat", subKind = MainMenuIcon.Kind.Refresh,
                        price = $"{l.unitPrice.ToString("N0", Id)} G", right = $"Laku {l.quantity - l.remaining}/{l.quantity}",
                        open = () => OpenMine(captured),
                    });
                }
                break;
            default:
                foreach (var t in trades)
                {
                    if (!Matches(t.itemName + " " + t.counterparty)) continue;
                    string who = string.IsNullOrEmpty(t.counterparty) ? "pemain" : t.counterparty;
                    list.Add(new CardData
                    {
                        itemId = t.itemId, title = $"{t.itemName} ×{t.quantity}", quality = t.quality,
                        sub = t.bought ? $"Dibeli dari {who}" : $"Dijual ke {who}",
                        subIcon = t.bought ? "ic_keranjang" : "ic_jual", subKind = t.bought ? MainMenuIcon.Kind.Cart : MainMenuIcon.Kind.Tag,
                        price = $"{(t.bought ? t.total : t.total - t.tax).ToString("N0", Id)} G",
                        right = OnlineSession.ParseUtc(t.createdAtUtc, DateTime.UtcNow).ToLocalTime().ToString("dd/MM HH:mm"),
                    });
                }
                break;
        }
        return list;
    }

    // ---------- Rendering ----------

    void Render()
    {
        if (!IsOpen) return;
        for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject);
        bool browsing = tab == Tab.Browse || tab == Tab.Favorite;
        float x = 0, width = W - 38;
        if (browsing)
        {
            BuildCategories();
            x = 244; width -= 244;
        }

        float top = 0;
        if (tab == Tab.Browse)
        {
            BuildPopular(x, width);
            top = 158;
        }

        var cards = Cards();
        string title = tab switch
        {
            Tab.Browse => category == 0 ? "Semua Barang" : Categories[category].label,
            Tab.Favorite => "Favorit",
            Tab.Sell => "Barang di tas",
            Tab.Mine => "Barang saya",
            _ => "Riwayat transaksi",
        };
        string icon = tab switch { Tab.Favorite => "ic_favorit", Tab.Sell => "ic_jual", Tab.Mine => "ic_barang_saya", Tab.History => "ic_riwayat", _ => "ic_grid" };
        var kind = tab switch { Tab.Favorite => MainMenuIcon.Kind.Heart, Tab.Sell => MainMenuIcon.Kind.Tag, Tab.Mine => MainMenuIcon.Kind.Box, Tab.History => MainMenuIcon.Kind.Refresh, _ => MainMenuIcon.Kind.Grid };
        ConnectStyle.Section(body, icon, kind, title, x, top, x + width - 130, ConnectStyle.IconInk);
        ConnectStyle.Label("Count", body, busy ? "Memuat…" : $"{cards.Count} barang", 18, x + width - 124, top, 118, 32, ConnectStyle.Muted, align: TextAlignmentOptions.MidlineRight);

        int columns = browsing ? 4 : 5;
        float gridTop = top + 40;
        var content = ConnectStyle.Scroll("Grid", body, x, gridTop, width, body.rect.height - gridTop, out var scroll);
        float cardW = (width - 16 - Gap * (columns - 1)) / columns;
        int rows = Mathf.CeilToInt(cards.Count / (float)columns);
        content.sizeDelta = new Vector2(content.sizeDelta.x, Mathf.Max(body.rect.height - gridTop, rows * (CardH + Gap)));
        for (int i = 0; i < cards.Count; i++)
            BuildCard(content, cards[i], (i % columns) * (cardW + Gap), (i / columns) * (CardH + Gap), cardW, CardH);
        scroll.verticalNormalizedPosition = 1;

        if (cards.Count == 0 && !busy)
        {
            var empty = ConnectStyle.Label("Empty", content, tab switch
            {
                Tab.Browse => "Belum ada barang di sini. Coba kata kunci atau kategori lain.",
                Tab.Favorite => "Tekan ikon hati di kartu barang untuk menyimpannya di sini.",
                Tab.Sell => "Tidak ada barang di tas yang bisa dijual di pasar.",
                Tab.Mine => "Belum ada barang. Pasang barang dari tab Jual Barang.",
                _ => "Belum ada transaksi.",
            }, 19, 0, 30, width - 16, 60, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
            empty.textWrappingMode = TextWrappingModes.Normal;
        }
    }

    void BuildCategories()
    {
        for (int i = 0; i < Categories.Length; i++)
        {
            int captured = i;
            var c = Categories[i];
            bool on = i == category;
            var parts = ConnectStyle.Button(c.label, body, 0, i * 48, 228, 44, null, on ? ConnectStyle.Tone.Tab : ConnectStyle.Tone.Ghost, radius: 12);
            parts.button.onClick.AddListener(() => { if (busy) return; category = captured; Render(); });
            ConnectStyle.Icon(parts.rect, c.file, c.fallback, ConnectStyle.IconInk, 12, 9, 26);
            ConnectStyle.Label("Label", parts.rect, c.label, 20, 50, 0, 170, 44, ConnectStyle.Ink, true);
            if (i < Categories.Length - 1 && !on && i + 1 != category) ConnectStyle.Divider(body, 8, i * 48 + 45.5f, 212, ConnectStyle.LineSoft);
        }
    }

    void BuildPopular(float x, float width)
    {
        ConnectStyle.Section(body, "ic_populer", MainMenuIcon.Kind.Fire, "Sedang Populer", x, 0, x + width, ConnectStyle.Gold);
        if (popular.Length == 0)
        {
            ConnectStyle.Label("No Popular", body, "Belum ada barang yang ramai dijual.", 18, x, 40, width, 100, ConnectStyle.Muted, align: TextAlignmentOptions.Center);
            return;
        }
        float cardW = (width - Gap * 2) / 3;
        for (int i = 0; i < popular.Length; i++)
        {
            var p = popular[i];
            var item = ItemCatalog.Resolve(p.itemId);
            var cheapest = listings.Where(l => l.itemId == p.itemId).OrderBy(l => l.unitPrice).FirstOrDefault();
            var card = new CardData
            {
                itemId = p.itemId, title = item.itemName, favorable = true,
                sub = cheapest != null ? cheapest.sellerName : $"{p.activeListings} penjual",
                price = $"{(cheapest != null ? cheapest.unitPrice : p.lowestActive).ToString("N0", Id)} G",
                right = $"{p.sold7d.ToString("N0", Id)} terjual",
                open = cheapest != null ? () => OpenListing(cheapest) : () => { searchField.text = item.itemName; category = 0; Reload(); },
            };
            BuildCard(body, card, x + i * (cardW + Gap), 40, cardW, 104, true);
        }
    }

    void BuildCard(Transform parent, CardData data, float x, float y, float w, float h, bool popularCard = false)
    {
        var parts = ConnectStyle.Button("Card " + data.title, parent, x, y, w, h, null, ConnectStyle.Tone.Plain, radius: 16);
        parts.outer.color = ConnectStyle.LineSoft;
        if (data.open != null) parts.button.onClick.AddListener(() => { if (!busy) data.open(); });
        else parts.button.transition = Selectable.Transition.None;
        Transform t = parts.rect;

        float art = popularCard ? 66 : 58;
        float left = art + 22;
        ConnectStyle.ItemArt(t, data.itemId, 12, popularCard ? 18 : 12, art);
        float nameRight = data.favorable ? 40 : 12;
        if (data.quality > 0) nameRight += 34;
        ConnectStyle.Label("Name", t, data.title, popularCard ? 21 : 20, left, 8, w - left - nameRight, 30, ConnectStyle.Ink, true);
        if (data.quality > 0)
        {
            float sx = w - nameRight + 4;
            ConnectStyle.Icon(t, "ic_bintang", MainMenuIcon.Kind.Star, ConnectStyle.Gold, sx, 15, 16);
            ConnectStyle.Label("Stars", t, data.quality.ToString(), 16, sx + 17, 8, 14, 30, ConnectStyle.Gold, false, true);
        }
        if (data.favorable)
        {
            bool fav = favorites.Contains(data.itemId);
            var heart = ConnectStyle.Button("Heart", t, w - 40, 6, 34, 34, null, ConnectStyle.Tone.Ghost,
                fav ? "ic_favorit_isi" : "ic_favorit", MainMenuIcon.Kind.Heart, iconSize: 24, radius: 17);
            heart.icon.color = fav ? ConnectStyle.Red : ConnectStyle.IconInk;
            heart.button.onClick.AddListener(() => ToggleFavorite(data.itemId));
        }
        if (!string.IsNullOrEmpty(data.sub))
        {
            ConnectStyle.Icon(t, data.subIcon, data.subKind, ConnectStyle.Muted, left, 42, 17);
            ConnectStyle.Label("Sub", t, data.sub, 16, left + 22, 36, w - left - 30, 28, ConnectStyle.Muted);
        }
        float pillY = h - 42;
        float pillW = 0;
        if (!string.IsNullOrEmpty(data.price))
        {
            pillW = popularCard ? 104 : Mathf.Min(108, w * .5f);
            ConnectStyle.PricePill(t, popularCard ? left : 12, pillY, pillW, 32, data.price, 19);
            pillW += popularCard ? left : 12;
        }
        if (!string.IsNullOrEmpty(data.right))
        {
            float rx = Mathf.Max(pillW + 6, w * .45f);
            if (popularCard)
            {
                ConnectStyle.Icon(t, "ic_keranjang", MainMenuIcon.Kind.Cart, ConnectStyle.Muted, rx, pillY + 8, 16);
                rx += 20;
            }
            ConnectStyle.Label("Right", t, data.right, 16, rx, pillY, w - rx - 12, 32, data.open != null && data.price == null ? ConnectStyle.Green : ConnectStyle.Muted,
                false, data.price == null, popularCard ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
        }
    }

    void ToggleFavorite(string itemId)
    {
        if (!favorites.Remove(itemId)) favorites.Add(itemId);
        PlayerPrefs.SetString(FavoritesKey, string.Join(",", favorites));
        Render();
    }

    // ---------- Detail card ----------

    RectTransform OpenPopup(string itemId, string title, string sub, string subIcon, MainMenuIcon.Kind subKind, int quality, string price)
    {
        ClosePopup();
        popupLayer.gameObject.SetActive(true);
        popupQty = 1;
        var shade = ConnectStyle.Stretch("Shade", popupLayer);
        ConnectStyle.Fill(shade, new Color(.078f, .069f, .064f, .78f), 26).raycastTarget = true;
        const float pw = 580, ph = 430;
        var card = ConnectStyle.Px("Detail", popupLayer, (W - pw) * .5f, (H - ph) * .5f + 10, pw, ph);
        var shadow = ConnectStyle.Stretch("Shadow", card);
        shadow.offsetMin = new Vector2(-2, -8); shadow.offsetMax = new Vector2(2, -1);
        ConnectStyle.Fill(shadow, new Color(0, 0, 0, .2f), 26);
        ConnectStyle.Box(ConnectStyle.Stretch("Body", card), ConnectStyle.Card, ConnectStyle.Line, 24, 2).raycastTarget = true;

        var artBox = ConnectStyle.Px("Art Box", card, 26, 26, 120, 120);
        ConnectStyle.Fill(artBox, ConnectStyle.Sunk, 20);
        ConnectStyle.ItemArt(artBox, itemId, 12, 12, 96);
        ConnectStyle.Label("Title", card, title, 30, 166, 26, pw - 230, 42, ConnectStyle.Ink, true);
        if (!string.IsNullOrEmpty(sub))
        {
            ConnectStyle.Icon(card, subIcon, subKind, ConnectStyle.Muted, 166, 78, 18);
            ConnectStyle.Label("Sub", card, sub, 18, 190, 72, pw - 220, 30, ConnectStyle.Muted);
        }
        if (quality > 0)
            for (int i = 0; i < quality; i++) ConnectStyle.Icon(card, "ic_bintang", MainMenuIcon.Kind.Star, ConnectStyle.Gold, 166 + i * 22, 110, 20);
        if (!string.IsNullOrEmpty(price)) ConnectStyle.PricePill(card, quality > 0 ? 166 + quality * 22 + 10 : 166, 104, 170, 34, price, 19);
        var close = ConnectStyle.Button("Close", card, pw - 56, 18, 40, 40, null, ConnectStyle.Tone.Ghost, "ic_tutup", MainMenuIcon.Kind.Close, iconSize: 26, radius: 20);
        close.button.onClick.AddListener(ClosePopup);
        ConnectStyle.Divider(card, 26, 166, pw - 52, ConnectStyle.LineSoft);
        return card;
    }

    void ClosePopup()
    {
        popupConfirm = null; popupMax = null; popupRefresh = null;
        if (popupLayer == null) return;
        for (int i = popupLayer.childCount - 1; i >= 0; i--)
            Destroy(popupLayer.GetChild(i).gameObject);
        popupLayer.gameObject.SetActive(false);
    }

    /// <summary>"Jumlah" row with − / + at y.</summary>
    TMP_Text Stepper(RectTransform card, float y, Func<int> max)
    {
        popupMax = max;
        ConnectStyle.Label("Qty Label", card, "Jumlah", 20, 26, y, 200, 46, ConnectStyle.Ink, true);
        var value = ConnectStyle.Label("Qty", card, "", 22, 580 - 26 - 46 - 86, y, 86, 46, ConnectStyle.Ink, true, false, TextAlignmentOptions.Center);
        var minus = ConnectStyle.Button("Minus", card, 580 - 26 - 46 - 86 - 46, y, 46, 46, null, ConnectStyle.Tone.Plain, "ic_kurang", MainMenuIcon.Kind.Minus, iconSize: 22);
        var plus = ConnectStyle.Button("Plus", card, 580 - 26 - 46, y, 46, 46, null, ConnectStyle.Tone.Plain, "ic_tambah", MainMenuIcon.Kind.Plus, iconSize: 22);
        minus.button.onClick.AddListener(() => StepQty(-1));
        plus.button.onClick.AddListener(() => StepQty(1));
        var all = ConnectStyle.Button("Max", card, 580 - 26 - 46 - 86 - 46 - 90, y + 6, 80, 34, "Semua", ConnectStyle.Tone.Soft, fontSize: 17, radius: 17);
        all.button.onClick.AddListener(() => { popupQty = popupMax?.Invoke() ?? 1; popupRefresh?.Invoke(); });
        return value;
    }

    void StepQty(int direction)
    {
        int step = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 10 : 1;
        popupQty = Mathf.Clamp(popupQty + direction * step, 1, Mathf.Max(1, popupMax?.Invoke() ?? 1));
        popupRefresh?.Invoke();
    }

    /// <summary>Info line and the Batal / confirm buttons along the bottom of the detail card.</summary>
    (TMP_Text info, ConnectStyle.ButtonParts confirm) Footer(RectTransform card, string confirmText)
    {
        var info = ConnectStyle.Label("Info", card, "", 18, 26, 300, 528, 50, ConnectStyle.Muted);
        info.textWrappingMode = TextWrappingModes.Normal;
        info.enableAutoSizing = true;
        var cancel = ConnectStyle.Button("Cancel", card, 26, 360, 200, 50, "Batal", ConnectStyle.Tone.Plain, radius: 16);
        cancel.button.onClick.AddListener(ClosePopup);
        var confirm = ConnectStyle.Button("Confirm", card, 240, 360, 314, 50, confirmText, ConnectStyle.Tone.Primary, radius: 16);
        confirm.button.onClick.AddListener(() => { if (!busy) popupConfirm?.Invoke(); });
        return (info, confirm);
    }

    void OpenListing(ListingDto l)
    {
        var card = OpenPopup(l.itemId, l.itemName, $"Dijual oleh {l.sellerName}  ·  Stok {l.remaining}", "ic_penjual", MainMenuIcon.Kind.Person,
            l.quality, $"{l.unitPrice.ToString("N0", Id)} G / item");
        var qty = Stepper(card, 190, () => l.remaining);
        ConnectStyle.Label("Total Label", card, "Total", 20, 26, 246, 200, 46, ConnectStyle.Ink, true);
        var total = ConnectStyle.PricePill(card, 580 - 26 - 200, 252, 200, 36, "", 20);
        var (info, confirm) = Footer(card, "Beli");
        popupRefresh = () =>
        {
            long sum = l.unitPrice * popupQty;
            qty.text = popupQty.ToString();
            total.text = $"{sum.ToString("N0", Id)} G";
            long left = OnlineWallet.DisplayBalance - sum;
            bool ok = left >= 0 || preview;
            info.text = ok ? $"Barang masuk ke Barang Saya, siap diambil ke tas. Sisa dompet {left.ToString("N0", Id)} G."
                : "Dompet tidak cukup untuk jumlah ini.";
            confirm.label.text = $"Beli · {sum.ToString("N0", Id)} G";
            confirm.button.interactable = ok;
        };
        popupConfirm = () => Buy(l, popupQty);
        popupRefresh();
    }

    void OpenSell(SellEntry e)
    {
        var card = OpenPopup(e.item.Id, e.item.itemName, $"Di tas {e.count}  ·  harga wajar {e.catalog.minPrice.ToString("N0", Id)}–{e.catalog.maxPrice.ToString("N0", Id)} G",
            "ic_jual", MainMenuIcon.Kind.Tag, e.quality, null);
        var qty = Stepper(card, 190, () => e.count);
        ConnectStyle.Label("Price Label", card, "Harga per item", 20, 26, 246, 220, 46, ConnectStyle.Ink, true);
        var price = ConnectStyle.Input("Price", card, 580 - 26 - 200, 246, 200, 46, "Harga", fontSize: 20);
        price.contentType = TMP_InputField.ContentType.IntegerNumber;
        price.characterLimit = 10;
        price.text = e.catalog.referencePrice.ToString(CultureInfo.InvariantCulture);
        var (info, confirm) = Footer(card, "Pasang di pasar");
        popupRefresh = () =>
        {
            qty.text = popupQty.ToString();
            bool valid = long.TryParse(price.text, out long unit) && unit >= e.catalog.minPrice && unit <= e.catalog.maxPrice;
            long gross = valid ? unit * popupQty : 0;
            long fee = Math.Max(1, gross * settings.listingFeePercent / 100);
            long tax = gross * settings.salesTaxPercent / 100;
            info.text = valid
                ? $"Biaya pasang {fee.ToString("N0", Id)} G. Jika laku semua kamu terima {(gross - tax).ToString("N0", Id)} G (pajak {tax.ToString("N0", Id)} G). Tayang {settings.listingHours} jam."
                : $"Harga per item harus {e.catalog.minPrice.ToString("N0", Id)}–{e.catalog.maxPrice.ToString("N0", Id)} G.";
            confirm.button.interactable = valid && fee <= OnlineWallet.DisplayBalance;
        };
        price.onValueChanged.AddListener(_ => popupRefresh());
        popupConfirm = () => { if (long.TryParse(price.text, out long unit)) Sell(e, popupQty, unit); };
        popupRefresh();
    }

    void OpenMine(ListingDto l)
    {
        bool isActive = l.status == "Active";
        var card = OpenPopup(l.itemId, l.itemName, $"{StatusLabel(l.status)}  ·  laku {l.quantity - l.remaining} dari {l.quantity}", "ic_riwayat",
            MainMenuIcon.Kind.Refresh, l.quality, $"{l.unitPrice.ToString("N0", Id)} G / item");
        ConnectStyle.Label("Until", card, $"Tayang sampai {OnlineSession.ParseUtc(l.expiresAtUtc, DateTime.UtcNow).ToLocalTime():dd/MM HH:mm}", 19, 26, 196, 528, 40, ConnectStyle.Ink);
        var (info, confirm) = Footer(card, isActive ? "Batalkan penjualan" : StatusLabel(l.status));
        info.text = isActive ? "Barang yang belum laku kembali ke Barang Saya dan bisa diambil ke tas." : "Barang ini sudah tidak dipasang.";
        confirm.button.interactable = isActive;
        popupConfirm = () => CancelListing(l);
    }

    void OpenMail(MailDto m)
    {
        var item = ItemCatalog.Resolve(m.itemId);
        var card = OpenPopup(m.itemId, $"{m.itemName} ×{m.quantity}", m.source == "purchase" ? "Hasil pembelian" : "Kembali dari pasar", "ic_kotak_surat",
            MainMenuIcon.Kind.Mail, m.quality, null);
        bool fits = item != null && inventory != null && inventory.CanAdd(item, m.quantity, m.quality);
        ConnectStyle.Label("When", card, $"Tiba {OnlineSession.ParseUtc(m.createdAtUtc, DateTime.UtcNow).ToLocalTime():dd/MM HH:mm}", 19, 26, 196, 528, 40, ConnectStyle.Ink);
        var (info, confirm) = Footer(card, "Ambil ke tas");
        info.text = item == null ? "Item tidak dikenal oleh versi game ini." : fits ? "Barang masuk ke tas lalu game disimpan." : "Tas penuh. Kosongkan tas terlebih dahulu.";
        confirm.button.interactable = fits;
        popupConfirm = () => Claim(m);
    }

    // ---------- Sort / filter menus ----------

    void ShowMenu(float x, float y, float w, string[] options, int current, Action<int> pick)
    {
        CloseMenu();
        menuLayer.gameObject.SetActive(true);
        float h = options.Length * 44 + 12;
        var box = ConnectStyle.Px("Menu", menuLayer, x, y, w, h);
        var shadow = ConnectStyle.Stretch("Shadow", box);
        shadow.offsetMin = new Vector2(-2, -6); shadow.offsetMax = new Vector2(2, 0);
        ConnectStyle.Fill(shadow, new Color(0, 0, 0, .16f), 16);
        ConnectStyle.Box(ConnectStyle.Stretch("Body", box), ConnectStyle.Card, ConnectStyle.Line, 14).raycastTarget = true;
        for (int i = 0; i < options.Length; i++)
        {
            int captured = i;
            var row = ConnectStyle.Button(options[i], box, 6, 6 + i * 44, w - 12, 42, null, i == current ? ConnectStyle.Tone.Soft : ConnectStyle.Tone.Ghost, radius: 10);
            ConnectStyle.Label("Label", row.rect, options[i], 19, 14, 0, w - 40, 42, ConnectStyle.Ink, true);
            row.button.onClick.AddListener(() => { CloseMenu(); pick(captured); });
        }
    }

    void CloseMenu()
    {
        if (menuLayer == null) return;
        for (int i = menuLayer.childCount - 1; i >= 0; i--)
            if (menuLayer.GetChild(i).name != "Catcher") Destroy(menuLayer.GetChild(i).gameObject);
        menuLayer.gameObject.SetActive(false);
    }

    // ---------- Actions ----------

    async void Buy(ListingDto listing, int count)
    {
        if (preview) { Toast($"(pratinjau) Beli {listing.itemName} × {count}"); ClosePopup(); return; }
        busy = true;
        Toast("Membeli…");
        var response = await OnlineSession.Send("POST", $"/api/market/listings/{listing.id}/buy", new BuyBody { quantity = count });
        if (this == null) return;
        busy = false;
        if (response.Ok)
        {
            var result = response.Read<BuyResult>();
            OnlineWallet.AcceptServerBalance(result.balance);
            ClosePopup();
            Toast($"Dibeli {listing.itemName} × {count} seharga {result.total.ToString("N0", Id)} G. Ambil di Barang Saya.");
            LoadMail(false);
        }
        else Toast(response.Message);
        Reload();
    }

    async void Sell(SellEntry entry, int count, long unitPrice)
    {
        if (preview) { Toast("(pratinjau) Pasang di pasar"); ClosePopup(); return; }
        var store = CloudSaveStore.Active;
        var save = SaveManager.Instance;
        if (store == null || save == null || inventory == null) { Toast("Kebun online belum siap."); return; }

        // The server takes the items out of the farm it has, so it must have the current farm first.
        busy = true;
        Toast("Menyimpan kebun ke server…");
        save.SaveGame();
        if (!await store.Flush())
        {
            busy = false;
            if (this != null) Toast("Kebun belum tersimpan di server. Coba lagi sebentar lagi.");
            return;
        }

        store.Hold();
        string message;
        try
        {
            if (this != null) Toast("Memasang barang…");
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
        busy = false;
        if (this == null) return;
        ClosePopup();
        Toast(message);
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
        if (preview) { ClosePopup(); return; }
        busy = true;
        Toast("Membatalkan…");
        var response = await OnlineSession.Send("POST", $"/api/market/listings/{listing.id}/cancel");
        if (this == null) return;
        busy = false;
        ClosePopup();
        Toast(response.Ok ? "Dibatalkan. Sisa barang ada di Barang Saya." : response.Message);
        Reload();
    }

    async void Claim(MailDto entry)
    {
        if (preview) { ClosePopup(); return; }
        var item = ItemCatalog.Resolve(entry.itemId);
        if (item == null || inventory == null || !inventory.CanAdd(item, entry.quantity, entry.quality))
        {
            Toast("Tas penuh atau item tidak dikenal.");
            return;
        }
        busy = true;
        Toast("Mengambil barang…");
        var response = await OnlineSession.Send("POST", $"/api/mailbox/{entry.id}/claim");
        if (this == null) return;
        busy = false;
        ClosePopup();
        if (response.Ok)
        {
            if (!inventory.Add(item, entry.quantity, entry.quality))
                Debug.LogError($"[MARKET] Gagal memasukkan {entry.itemId} × {entry.quantity} setelah diambil dari kotak surat.");
            SaveManager.Instance?.SaveGame();
            Toast($"{entry.itemName} × {entry.quantity} masuk ke tas.");
        }
        else Toast(response.Message);
        Reload();
    }

    // ---------- Helpers ----------

    void Toast(string message)
    {
        if (string.IsNullOrEmpty(message)) return;
        toastText.text = message;
        float width = Mathf.Min(W - 120, toastText.GetPreferredValues(message).x + 48);
        toast.sizeDelta = new Vector2(width, 46);
        toast.anchoredPosition = new Vector2((W - width) * .5f, -(H - 70));
        toast.gameObject.SetActive(true);
        toast.SetAsLastSibling();
        toastUntil = Time.unscaledTime + 3.5f;
    }

    static string StatusLabel(string status) => status switch
    {
        "Active" => "Sedang dijual",
        "SoldOut" => "Terjual habis",
        "Cancelled" => "Dibatalkan",
        "Expired" => "Kedaluwarsa",
        _ => status,
    };

    // ---------- Building ----------

    float SearchWidth => W - 38 - 228 - 56 - 24;

    void Build()
    {
        var canvas = ConnectStyle.Canvas(transform, "Marketplace Canvas", 440);

        // Light blocker: the world stays visible but cannot be clicked through the market.
        var blocker = GameplayHUDStyle.Rect("Overlay", canvas.transform, Vector2.zero, Vector2.one);
        blocker.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, .10f);
        overlay = blocker.gameObject;

        panel = ConnectStyle.Panel("Window", overlay.transform, W, H, 82, 196);
        Transform w = panel;

        // Header
        var tile = ConnectStyle.Px("Store Tile", w, 19, 14, 72, 72);
        ConnectStyle.Box(tile, ConnectStyle.Sage, new Color(.915f, .806f, .757f, 1f), 18);
        ConnectStyle.Icon(tile, "head_pasar", MainMenuIcon.Kind.Store, ConnectStyle.GreenDeep, 15, 15, 42);
        var title = ConnectStyle.Label("Title", w, "Pasar Online", 40, 108, 8, 520, 52, ConnectStyle.Ink, true);
        title.enableAutoSizing = false;
        ConnectStyle.Icon(w, "daun_kecil", MainMenuIcon.Kind.Leaf, ConnectStyle.Green, 110, 61, 20);
        ConnectStyle.Label("Subtitle", w, "Nature Connect", 21, 136, 54, 400, 32, new Color(.283f, .250f, .234f, 1f), true);
        balanceText = ConnectStyle.PricePill(w, W - 300, 24, 220, 54, "", 26, ConnectStyle.Sage);
        var close = ConnectStyle.Button("Close", w, W - 66, 28, 46, 46, null, ConnectStyle.Tone.Ghost, "ic_tutup", MainMenuIcon.Kind.Close, iconSize: 32, radius: 23);
        close.button.onClick.AddListener(Close);

        // Tabs
        (string label, string file, MainMenuIcon.Kind kind)[] tabs =
        {
            ("Jelajahi", null, MainMenuIcon.Kind.Grid),
            ("Favorit", "ic_favorit", MainMenuIcon.Kind.Heart),
            ("Jual Barang", "ic_jual", MainMenuIcon.Kind.Tag),
            ("Barang Saya", "ic_barang_saya", MainMenuIcon.Kind.Box),
            ("Riwayat", "ic_riwayat", MainMenuIcon.Kind.Refresh),
        };
        float tabW = (W - 38 - 4 * 8) / 5f;
        for (int i = 0; i < tabs.Length; i++)
        {
            var captured = (Tab)i;
            var parts = ConnectStyle.Button(tabs[i].label + " Tab", w, 19 + i * (tabW + 8), 98, tabW, 50, tabs[i].label,
                ConnectStyle.Tone.Plain, tabs[i].file, tabs[i].kind, 21, 14, 26);
            parts.button.onClick.AddListener(() => { if (!busy) ShowTab(captured); });
            tabButtons.Add(parts);
            var dot = ConnectStyle.Px("Dot", parts.rect, tabW - 20, 8, 11, 11);
            ConnectStyle.Fill(dot, ConnectStyle.Red, 5.5f);
            dot.gameObject.SetActive(false);
            tabDots.Add(dot.gameObject);
        }

        // Search, sort and filter
        searchField = ConnectStyle.Input("Search", w, 19, 162, SearchWidth, 48, "Cari nama item atau penjual…", "ic_cari", MainMenuIcon.Kind.Search, 20);
        searchField.onSubmit.AddListener(_ => { if (!busy && tab == Tab.Browse) Reload(); });
        searchField.onValueChanged.AddListener(_ => { if (tab != Tab.Browse) Render(); });

        float sortX = 19 + SearchWidth + 12;
        var sort = ConnectStyle.Button("Sort", w, sortX, 162, 228, 48, null, ConnectStyle.Tone.Plain);
        sortLabel = ConnectStyle.Label("Label", sort.rect, Sorts[sortIndex].label, 20, 20, 0, 150, 48, ConnectStyle.Ink, true);
        ConnectStyle.Icon(sort.rect, "ic_panah_bawah", MainMenuIcon.Kind.ChevronDown, ConnectStyle.IconInk, 228 - 44, 13, 22);
        sort.button.onClick.AddListener(() => ShowMenu(sortX, 214, 228, Sorts.Select(s => s.label).ToArray(), sortIndex, i =>
        {
            sortIndex = i;
            sortLabel.text = Sorts[i].label;
            Reload();
        }));
        sortButton = sort.rect.gameObject;

        float filterX = sortX + 228 + 12;
        filterParts = ConnectStyle.Button("Filter", w, filterX, 162, 56, 48, null, ConnectStyle.Tone.Plain, "ic_filter", MainMenuIcon.Kind.Settings, iconSize: 26);
        filterParts.button.onClick.AddListener(() => ShowMenu(filterX + 56 - 260, 214, 260, QualityFilters, qualityMin, i =>
        {
            qualityMin = i;
            ConnectStyle.Paint(filterParts, qualityMin > 0 ? ConnectStyle.Tone.Tab : ConnectStyle.Tone.Plain);
            Render();
        }));
        filterButton = filterParts.rect.gameObject;

        // Body (rebuilt on every render)
        body = ConnectStyle.Px("Body", w, 19, 226, W - 38, H - 226 - 19);

        // Detail card layer (OpenPopup adds the dimming shade and the card)
        popupLayer = ConnectStyle.Px("Popup Layer", w, 0, 0, W, H);
        popupLayer.gameObject.SetActive(false);

        // Sort / filter menu layer: a clear catcher closes it when clicking elsewhere
        menuLayer = ConnectStyle.Px("Menu Layer", w, 0, 0, W, H);
        var catcherRect = ConnectStyle.Stretch("Catcher", menuLayer);
        var catcherImage = catcherRect.gameObject.AddComponent<Image>();
        catcherImage.color = new Color(1, 1, 1, 0);
        var catcher = catcherRect.gameObject.AddComponent<Button>();
        catcher.targetGraphic = catcherImage;
        catcher.onClick.AddListener(CloseMenu);
        menuLayer.gameObject.SetActive(false);

        // Toast
        toast = ConnectStyle.Px("Toast", w, 0, H - 70, 400, 46);
        ConnectStyle.Fill(toast, new Color(.262f, .231f, .217f, .94f), 23);
        toastText = ConnectStyle.Label("Text", toast, "", 18, 24, 0, 10, 46, Color.white, true);
        var tr = toastText.rectTransform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one; tr.pivot = new Vector2(.5f, .5f);
        tr.offsetMin = new Vector2(24, 0); tr.offsetMax = new Vector2(-24, 0);
        toastText.alignment = TextAlignmentOptions.Center;
        toast.gameObject.SetActive(false);

        overlay.SetActive(false);
    }
}
