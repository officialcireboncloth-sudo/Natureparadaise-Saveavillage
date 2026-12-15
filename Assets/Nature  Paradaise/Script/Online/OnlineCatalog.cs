using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Server price catalog (imported from the same balance CSVs as the game, editable by admins).
/// In builds the downloaded prices replace the ItemSO prices, so an admin price change reaches
/// players without a new build and the server accepts the prices the game charges.
/// </summary>
public static class OnlineCatalog
{
    [Serializable]
    public sealed class ItemDto
    {
        public string itemId, displayName, category;
        public int buyPrice, sellPrice, maxStack;
        public int[] sellPricesByStars;
        public bool tradeable;
        public long referencePrice, minPrice, maxPrice;
    }

    [Serializable] sealed class CatalogDto { public int version; public ItemDto[] items; }

    static readonly Dictionary<string, ItemDto> items = new();
    public static int Version { get; private set; }
    public static IReadOnlyDictionary<string, ItemDto> Items => items;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain() { items.Clear(); Version = 0; }

    public static ItemDto Find(string itemId) => itemId != null && items.TryGetValue(itemId, out var item) ? item : null;

    public static async Task<ApiResponse> Download()
    {
        var response = await ApiClient.Send("GET", "/api/catalog");
        if (!response.Ok) return response;
        var dto = response.Read<CatalogDto>();
        items.Clear();
        foreach (var item in dto.items ?? Array.Empty<ItemDto>()) items[item.itemId] = item;
        Version = dto.version;
        Apply();
        return response;
    }

    static void Apply()
    {
        int changed = 0;
        foreach (var item in items.Values)
        {
            var asset = ItemCatalog.Resolve(item.itemId);
            if (asset == null) continue;
            bool stars = item.sellPricesByStars != null && item.sellPricesByStars.Length == 5;
            bool differs = asset.buyPrice != item.buyPrice || asset.sellPrice != item.sellPrice ||
                           stars && (asset.sellPricesByStars == null || !System.Linq.Enumerable.SequenceEqual(asset.sellPricesByStars, item.sellPricesByStars));
            if (!differs) continue;
            changed++;
#if UNITY_EDITOR
            // Changing ScriptableObjects in the Editor can leak into the asset files, so only report it.
            Debug.Log($"[CATALOG] Harga server untuk {item.itemId} berbeda dari asset (beli {item.buyPrice}, jual {item.sellPrice}). Build akan memakai harga server.");
#else
            asset.buyPrice = item.buyPrice;
            asset.sellPrice = item.sellPrice;
            if (stars) asset.sellPricesByStars = (int[])item.sellPricesByStars.Clone();
#endif
        }
        Debug.Log($"[CATALOG] Katalog v{Version}: {items.Count} item, {changed} harga berbeda dari asset.");
    }
}
