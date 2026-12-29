using System.Security.Claims;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;

namespace NatureParadise.Api.Portal;

public sealed record FishDto(string FishId, string ItemId, string Name, string Rarity, string[] WaterTypes, string[] Seasons, string[] Weather,
    int StartHour, int EndHour, int RequiredRodLevel, float MinSizeCm, float MaxSizeCm, int SellPrice, int MaxSellPrice,
    string? BaitId, string? BaitName, string? SpotId);
public sealed record FishCaughtDto(string FishId, int CaughtCount, float LargestSizeCm);
public sealed record FishRecordDto(string FishId, string Username, float SizeCm);

/// <summary>
/// Buku Ikan. The encyclopedia comes from Fish.csv; a player's own collection is read from the
/// fishCollection the game writes into the farm save that the server already stores.
/// </summary>
public static class FishEndpoints
{
    const string RecordsCacheKey = "fish-records";

    public static IEndpointRouteBuilder MapFishEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/fish", async (GameDbContext db, CancellationToken ct) =>
        {
            var fish = await db.Fish.AsNoTracking().ToListAsync(ct);
            var ids = fish.Select(f => f.ItemId).Concat(fish.Select(f => f.RequiredBaitId).Where(b => b.Length > 0)).Distinct().ToList();
            var items = await db.CatalogItems.AsNoTracking().Where(i => ids.Contains(i.ItemId)).ToDictionaryAsync(i => i.ItemId, ct);
            var rarityOrder = new[] { "Common", "Uncommon", "Rare", "Legendary" };
            return Results.Ok(fish
                .OrderBy(f => Array.IndexOf(rarityOrder, f.Rarity) is var i && i < 0 ? 99 : i).ThenBy(f => f.FishId)
                .Select(f =>
                {
                    items.TryGetValue(f.ItemId, out var item);
                    int maxPrice = item == null ? 0 : CatalogPricing.StarPrices(item).DefaultIfEmpty(item.SellPrice).Max();
                    return new FishDto(f.FishId, f.ItemId, item?.DisplayName ?? Prettify(f.FishId), f.Rarity,
                        Split(f.WaterTypes), Split(f.Seasons), Split(f.Weather), f.StartHour, f.EndHour, f.RequiredRodLevel,
                        f.MinSizeCm, f.MaxSizeCm, item?.SellPrice ?? 0, Math.Max(maxPrice, item?.SellPrice ?? 0),
                        NullIfEmpty(f.RequiredBaitId), BaitName(items, f.RequiredBaitId), NullIfEmpty(f.RequiredSpotId));
                }));
        });

        app.MapGet("/api/fish/mine", async (ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
            Results.Ok(await CollectionAsync(db, user.AccountId(), ct))).RequireAuthorization();

        // Biggest catch per species across all farms. Reading every save is not free, so cache it.
        app.MapGet("/api/fish/records", async (GameDbContext db, IMemoryCache cache, CancellationToken ct) =>
            Results.Ok(await RecordsAsync(db, cache, ct)));

        return app;
    }

    public static async Task<List<FishRecordDto>> RecordsAsync(GameDbContext db, IMemoryCache cache, CancellationToken ct) =>
            (await cache.GetOrCreateAsync(RecordsCacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5);
                var records = new Dictionary<string, FishRecordDto>();
                var saves = db.CloudSaves.AsNoTracking().Where(s => s.Slot == MarketService.FarmSlot)
                    .Join(db.Accounts.Where(a => !a.IsBanned), s => s.AccountId, a => a.Id, (s, a) => new { a.Username, s.Data })
                    .AsAsyncEnumerable();
                await foreach (var save in saves.WithCancellation(ct))
                    foreach (var caught in Parse(save.Data))
                        if (caught.LargestSizeCm > 0 && (!records.TryGetValue(caught.FishId, out var best) || caught.LargestSizeCm > best.SizeCm))
                            records[caught.FishId] = new FishRecordDto(caught.FishId, save.Username, caught.LargestSizeCm);
                return records.Values.OrderBy(r => r.FishId).ToList();
            }))!;

    public static async Task<List<FishCaughtDto>> CollectionAsync(GameDbContext db, Guid accountId, CancellationToken ct)
    {
        string? data = await db.CloudSaves.AsNoTracking().Where(s => s.AccountId == accountId && s.Slot == MarketService.FarmSlot)
            .Select(s => s.Data).SingleOrDefaultAsync(ct);
        return data == null ? [] : Parse(data);
    }

    /// <summary>Reads SaveData.fishCollection; a save that cannot be read yields an empty collection.</summary>
    static List<FishCaughtDto> Parse(string json)
    {
        try
        {
            if (JsonNode.Parse(json)?["fishCollection"] is not JsonArray entries) return [];
            return entries.OfType<JsonObject>()
                .Select(e => new FishCaughtDto(
                    e["fishId"]?.GetValue<string>() ?? "",
                    e["caughtCount"]?.GetValue<int>() ?? 0,
                    (float)Math.Round(e["largestSizeCm"]?.GetValue<double>() ?? 0, 1)))
                .Where(e => e.FishId.Length > 0)
                .ToList();
        }
        catch (Exception exception) when (exception is System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return [];
        }
    }

    static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    static string? BaitName(Dictionary<string, CatalogItem> items, string baitId) =>
        baitId.Length == 0 ? null : items.TryGetValue(baitId, out var bait) ? bait.NameOverride ?? bait.DisplayName : Prettify(baitId.Replace("item.", "fish."));

    static string[] Split(string value) => value.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    static string Prettify(string fishId) =>
        string.Join(' ', fishId.Replace("fish.", "").Split('_').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..]));
}
