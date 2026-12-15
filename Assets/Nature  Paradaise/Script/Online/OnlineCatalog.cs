using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Server price catalog (imported from the same balance CSVs as the game, editable by admins in the panel).
/// The downloaded values replace the ItemSO values while the game runs: prices, name, description, icon and
/// shop rules (taken off sale, daily limit per player). So an admin change reaches players without a new build,
/// and the server accepts the prices the game charges. The catalog is checked again when a shop opens and
/// every minute; it is downloaded only when its version changed.
/// In the Editor the original asset values come back when Play mode ends, so asset files never change.
/// </summary>
public static class OnlineCatalog
{
    [Serializable]
    public sealed class ItemDto
    {
        public string itemId, displayName, category, gameName, nameOverride, descriptionOverride;
        public int buyPrice, sellPrice, maxStack, shopDailyLimit, iconVersion;
        public int[] sellPricesByStars;
        public bool tradeable, shopHidden;
        public long referencePrice, minPrice, maxPrice;
    }

    [Serializable] sealed class CatalogDto { public int version; public ItemDto[] items; }
    [Serializable] sealed class SettingsDto { public int catalogVersion; }
    [Serializable] sealed class ShopTodayItem { public string itemId; public int quantity; }
    [Serializable] sealed class ShopTodayDto { public string day; public ShopTodayItem[] items; }

    /// <summary>The asset's own values, put back when the server stops overriding them (and when Play mode ends).</summary>
    sealed class Original
    {
        public int buyPrice, sellPrice;
        public int[] sellPricesByStars;
        public string itemName, description;
        public Sprite icon, illustration;
    }

    public const float RefreshSeconds = 60f;
    const float ShopOpenRefreshSeconds = 10f;

    static readonly Dictionary<string, ItemDto> items = new();
    static readonly Dictionary<ItemSO, Original> originals = new();
    static readonly Dictionary<string, int> boughtToday = new();
    static readonly Dictionary<string, (int Version, Sprite Sprite)> loadedIcons = new();
    static string boughtDay;
    static float lastCheck = -999f;
    static Task<bool> refreshInFlight;
    static readonly Task<bool> NoRefresh = Task.FromResult(false); // checked every frame: no garbage

    public static int Version { get; private set; }
    public static IReadOnlyDictionary<string, ItemDto> Items => items;
    /// <summary>Raised after new catalog values (or a newly loaded icon) were applied.</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain()
    {
        items.Clear(); originals.Clear(); boughtToday.Clear(); loadedIcons.Clear();
        Version = 0; boughtDay = null; lastCheck = -999f; refreshInFlight = null; Changed = null;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.playModeStateChanged -= RestoreOnExit;
        UnityEditor.EditorApplication.playModeStateChanged += RestoreOnExit;
#endif
    }

    public static ItemDto Find(string itemId) => itemId != null && items.TryGetValue(itemId, out var item) ? item : null;

    // ---------------- Shop rules ----------------

    /// <summary>False when an admin took the item off sale in every shop.</summary>
    public static bool IsForSale(ItemSO item) => item == null || Find(item.Id) is not { shopHidden: true };

    /// <summary>How many more of the item this player may buy from the shops today (WIB); int.MaxValue without a limit.</summary>
    public static int RemainingToday(ItemSO item)
    {
        int limit = DailyLimit(item);
        if (limit == 0) return int.MaxValue;
        RollDay();
        boughtToday.TryGetValue(item.Id, out int bought);
        return Mathf.Max(0, limit - bought);
    }

    public static int DailyLimit(ItemSO item) => item != null && Find(item.Id) is { shopDailyLimit: > 0 } dto ? dto.shopDailyLimit : 0;

    public static void RecordPurchase(ItemSO item, int quantity)
    {
        if (item == null || quantity <= 0 || DailyLimit(item) == 0) return;
        RollDay();
        boughtToday.TryGetValue(item.Id, out int bought);
        boughtToday[item.Id] = bought + quantity;
    }

    /// <summary>Daily limits restart at midnight WIB (UTC+7), like on the server.</summary>
    static string WibDay => DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd");
    static void RollDay()
    {
        if (boughtDay == WibDay) return;
        boughtDay = WibDay;
        boughtToday.Clear();
    }

    // ---------------- Downloading ----------------

    public static async Task<ApiResponse> Download()
    {
        var response = await ApiClient.Send("GET", "/api/catalog");
        if (!response.Ok) return response;
        var dto = response.Read<CatalogDto>();
        items.Clear();
        foreach (var item in dto.items ?? Array.Empty<ItemDto>()) items[item.itemId] = item;
        Version = dto.version;
        lastCheck = Time.realtimeSinceStartup;
        Apply();
        await DownloadShopToday();
        Changed?.Invoke();
        return response;
    }

    /// <summary>
    /// Downloads the catalog again when an admin changed it. Cheap when nothing changed (one small request).
    /// <paramref name="shopOpening"/> checks sooner, so a player opening a shop sees the newest prices.
    /// </summary>
    public static Task<bool> RefreshIfChanged(bool shopOpening = false)
    {
        if (Version == 0) return NoRefresh; // not downloaded at login (offline play)
        float wait = shopOpening ? ShopOpenRefreshSeconds : RefreshSeconds * .9f;
        if (refreshInFlight == null && Time.realtimeSinceStartup - lastCheck < wait) return NoRefresh;
        return refreshInFlight ??= RefreshCore();
    }

    static async Task<bool> RefreshCore()
    {
        try
        {
            lastCheck = Time.realtimeSinceStartup;
            var settings = await ApiClient.Send("GET", "/api/economy/settings");
            if (!settings.Ok) return false;
            if (settings.Read<SettingsDto>().catalogVersion == Version)
            {
                await DownloadShopToday();
                return false;
            }
            var response = await Download();
            if (response.Ok) Debug.Log($"[CATALOG] Katalog diperbarui dari server (v{Version}).");
            return response.Ok;
        }
        finally { refreshInFlight = null; }
    }

    static async Task DownloadShopToday()
    {
        if (!OnlineSession.IsSignedIn || !items.Values.Any(i => i.shopDailyLimit > 0)) return;
        var response = await OnlineSession.Send("GET", "/api/wallet/shop-today");
        if (!response.Ok) return;
        var dto = response.Read<ShopTodayDto>();
        RollDay();
        if (dto.day != boughtDay) return; // the day changed between the request and now
        // Purchases still on their way to the server are counted locally; keep the larger number.
        foreach (var item in dto.items ?? Array.Empty<ShopTodayItem>())
        {
            boughtToday.TryGetValue(item.itemId, out int local);
            boughtToday[item.itemId] = Mathf.Max(local, item.quantity);
        }
    }

    // ---------------- Applying to the ItemSO assets ----------------

    static void Apply()
    {
        int changed = 0;
        foreach (var item in items.Values)
        {
            var asset = ItemCatalog.Resolve(item.itemId);
            if (asset == null) continue;
            var original = OriginalOf(asset);

            bool stars = item.sellPricesByStars != null && item.sellPricesByStars.Length == 5;
            int[] starPrices = stars ? (int[])item.sellPricesByStars.Clone() : original.sellPricesByStars;
            string name = string.IsNullOrWhiteSpace(item.nameOverride) ? original.itemName : item.nameOverride;
            string description = string.IsNullOrWhiteSpace(item.descriptionOverride) ? original.description : item.descriptionOverride;
            bool differs = asset.buyPrice != item.buyPrice || asset.sellPrice != item.sellPrice || asset.itemName != name ||
                           asset.inventoryDescription != description || !SamePrices(asset.sellPricesByStars, starPrices);
            if (differs) changed++;

            asset.buyPrice = item.buyPrice;
            asset.sellPrice = item.sellPrice;
            asset.sellPricesByStars = starPrices;
            asset.itemName = name;
            asset.inventoryDescription = description;

            if (item.iconVersion > 0) _ = LoadIcon(asset, item.iconVersion);
            else
            {
                loadedIcons.Remove(item.itemId);
                asset.icon = original.icon;
                asset.inventoryIllustration = original.illustration;
            }
        }
        Debug.Log($"[CATALOG] Katalog v{Version}: {items.Count} item, {changed} berbeda dari asset.");
    }

    static Original OriginalOf(ItemSO asset)
    {
        if (!originals.TryGetValue(asset, out var original))
            originals[asset] = original = new Original
            {
                buyPrice = asset.buyPrice, sellPrice = asset.sellPrice,
                sellPricesByStars = asset.sellPricesByStars != null ? (int[])asset.sellPricesByStars.Clone() : null,
                itemName = asset.itemName, description = asset.inventoryDescription,
                icon = asset.icon, illustration = asset.inventoryIllustration,
            };
        return original;
    }

    static bool SamePrices(int[] a, int[] b) => a == null || b == null ? a == b : a.SequenceEqual(b);

    static string IconCacheDirectory => Path.Combine(Application.persistentDataPath, "catalog-icons");
    static string IconFilePrefix(string itemId) => Uri.EscapeDataString(itemId) + "_";

    /// <summary>Uses the admin's uploaded icon; cached on disk per version, so each icon is downloaded once.</summary>
    static async Task LoadIcon(ItemSO asset, int version)
    {
        string id = asset.Id;
        if (loadedIcons.TryGetValue(id, out var loaded) && loaded.Version == version)
        {
            SetIcon(asset, loaded.Sprite);
            return;
        }
        byte[] png = null;
        string path = Path.Combine(IconCacheDirectory, $"{IconFilePrefix(id)}{version}.png");
        try { if (File.Exists(path)) png = File.ReadAllBytes(path); }
        catch (IOException) { }

        if (png == null)
        {
            using var request = UnityWebRequest.Get($"{OnlineConfig.BaseUrl}/api/catalog/{Uri.EscapeDataString(id)}/icon?v={version}");
            request.timeout = ApiClient.TimeoutSeconds;
            var operation = request.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[CATALOG] Ikon {id} gagal diunduh: {request.error}");
                return;
            }
            png = request.downloadHandler.data;
            try
            {
                Directory.CreateDirectory(IconCacheDirectory);
                foreach (var old in Directory.GetFiles(IconCacheDirectory, IconFilePrefix(id) + "*.png")) File.Delete(old);
                File.WriteAllBytes(path, png);
            }
            catch (IOException error) { Debug.LogWarning($"[CATALOG] Ikon {id} tidak bisa disimpan: {error.Message}"); }
        }

        // The admin may have changed the icon again while this one was loading.
        if (Find(id) is not { } current || current.iconVersion != version) return;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = $"{id} icon v{version}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        if (!texture.LoadImage(png))
        {
            UnityEngine.Object.Destroy(texture);
            Debug.LogWarning($"[CATALOG] Ikon {id} bukan gambar yang valid.");
            return;
        }
        var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
        sprite.name = texture.name;
        loadedIcons[id] = (version, sprite);
        SetIcon(asset, sprite);
        Changed?.Invoke();
    }

    static void SetIcon(ItemSO asset, Sprite sprite)
    {
        asset.icon = sprite;
        asset.inventoryIllustration = sprite;
    }

#if UNITY_EDITOR
    /// <summary>Changes to ScriptableObjects in Play mode stay on the assets in the Editor; put the originals back.</summary>
    static void RestoreOnExit(UnityEditor.PlayModeStateChange state)
    {
        if (state != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
        foreach (var (asset, original) in originals)
        {
            if (asset == null) continue;
            asset.buyPrice = original.buyPrice;
            asset.sellPrice = original.sellPrice;
            asset.sellPricesByStars = original.sellPricesByStars;
            asset.itemName = original.itemName;
            asset.inventoryDescription = original.description;
            asset.icon = original.icon;
            asset.inventoryIllustration = original.illustration;
        }
        originals.Clear();
        loadedIcons.Clear();
    }
#endif
}
