using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Economy;

/// <summary>Price rules derived from the catalog; shared by wallet validation and the market.</summary>
public static class CatalogPricing
{
    public static int[] StarPrices(CatalogItem item) =>
        string.IsNullOrWhiteSpace(item.SellPricesByStars)
            ? []
            : item.SellPricesByStars.Split('|').Select(p => int.TryParse(p, out int v) ? v : 0).ToArray();

    /// <summary>
    /// Best price the game can pay for one unit, following ItemSO.GetMarketSellPrice:
    /// <list type="bullet">
    /// <item>star prices from the sheet when the item has them;</item>
    /// <item>otherwise the sell price +20% per quality star: 5★ = 2× for crops, 1.8× for animal products
    /// (their bonus starts at 2★) and fish (caught with at most 4★);</item>
    /// <item>fish also get a size bonus, up to 2× for a jumbo catch;</item>
    /// <item>mutated crops sell for 3× their source crop.</item>
    /// </list>
    /// Milk is an animal product in the game but "Food" in the sheet, so it gets the 2× crop limit (a little looser).
    /// </summary>
    public static long MaxUnitSellPrice(CatalogItem item, IReadOnlyDictionary<string, CatalogItem> catalog)
    {
        if (item.IsMutatedCrop && item.MutationSourceItemId != null && catalog.TryGetValue(item.MutationSourceItemId, out var source) && source != item)
            return 3 * MaxUnitSellPrice(source, catalog);
        var stars = StarPrices(item);
        bool fish = IsCategory(item, "Fish");
        double best = stars.Length == 5
            ? Math.Max(item.SellPrice, stars.Max())
            : item.SellPrice * (fish || IsCategory(item, "AnimalProduct") ? MaxQualityBonusFromTwoStars : MaxQualityBonus);
        if (fish) best *= MaxFishSizeBonus;
        return (long)Math.Ceiling(best - 1e-9);
    }

    /// <summary>Sell price × (1 + 0.2 × 5 stars).</summary>
    public const double MaxQualityBonus = 2.0;
    /// <summary>Sell price × (1 + 0.2 × 4): animal products count stars from 2★, fish are caught with at most 4★.</summary>
    public const double MaxQualityBonusFromTwoStars = 1.8;
    /// <summary>FishMeasurement.SizePriceMultiplier for a jumbo fish.</summary>
    public const double MaxFishSizeBonus = 2.0;

    static bool IsCategory(CatalogItem item, string category) => item.Category.Equals(category, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reference for market price limits: the shop price, or the best sell price for produce.</summary>
    public static long ReferencePrice(CatalogItem item) =>
        item.BuyPrice > 0 ? item.BuyPrice : Math.Max(item.SellPrice, StarPrices(item).DefaultIfEmpty(0).Max());

    public static bool IsTradeable(CatalogItem item) => !item.IsKeyItem && !item.IsNotSellable && ReferencePrice(item) > 0;

    public static (long Min, long Max) PriceRange(CatalogItem item, EconomySettings s)
    {
        long reference = ReferencePrice(item);
        long min = Math.Max(1, (long)Math.Ceiling(reference * s.MinPricePercent / 100.0));
        long max = Math.Max(min, (long)Math.Ceiling(reference * s.MaxPricePercent / 100.0));
        return (min, max);
    }
}

public static class Reasons
{
    public const string StartingGold = "starting_gold";
    public const string FarmReset = "farm_reset";
    public const string Refund = "refund";
    public const string DebugGrant = "debug_grant";
    public const string ShopBuy = "shop_buy";
    public const string Cafe = "cafe";
    public const string ListingFee = "market_listing_fee";
    public const string MarketPurchase = "market_purchase";
    public const string MarketSale = "market_sale";
    public const string SalesTax = "market_sales_tax";
    public const string AdminAdjust = "admin_adjust";
    public const string TreasurySpend = "treasury_spend";

    /// <summary>Income from selling goods; validated against catalog prices when the item is given.</summary>
    public static readonly HashSet<string> Sales = ["sell_shop", "sell_market_stand", "shipping"];

    /// <summary>Reasons the game may never send itself.</summary>
    public static readonly HashSet<string> ServerOnly =
        [StartingGold, FarmReset, ListingFee, MarketPurchase, MarketSale, SalesTax, AdminAdjust, TreasurySpend];
}

/// <summary>Wallets, the village treasury and the ledger. All balance changes are atomic conditional updates.</summary>
public sealed class EconomyService(GameDbContext db, TimeProvider clock)
{
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    public Task<EconomySettings> SettingsAsync(CancellationToken ct) => db.EconomySettings.AsNoTracking().SingleAsync(ct);

    public async Task<Dictionary<string, CatalogItem>> CatalogAsync(CancellationToken ct) =>
        await db.CatalogItems.AsNoTracking().ToDictionaryAsync(i => i.ItemId, ct);

    /// <summary>Creates the wallet with the starting gold the first time an account touches the economy.</summary>
    public async Task<long> EnsureWalletAsync(Guid accountId, CancellationToken ct)
    {
        var balance = await db.Wallets.AsNoTracking().Where(w => w.AccountId == accountId).Select(w => (long?)w.Balance).SingleOrDefaultAsync(ct);
        if (balance != null) return balance.Value;

        var settings = await SettingsAsync(ct);
        db.Wallets.Add(new Wallet { AccountId = accountId, Balance = settings.StartingGold, UpdatedAtUtc = Now });
        db.Ledger.Add(new LedgerEntry
        {
            AccountId = accountId, Amount = settings.StartingGold, BalanceAfter = settings.StartingGold,
            Reason = Reasons.StartingGold, Status = LedgerStatus.Accepted, CreatedAtUtc = Now,
        });
        try
        {
            await db.SaveChangesAsync(ct);
            return settings.StartingGold;
        }
        catch (DbUpdateException)
        {
            // Another request created it first.
            db.ChangeTracker.Clear();
            return await db.Wallets.AsNoTracking().Where(w => w.AccountId == accountId).Select(w => w.Balance).SingleAsync(ct);
        }
    }

    public Task<long> TreasuryBalanceAsync(CancellationToken ct) => db.Treasury.AsNoTracking().Select(t => t.Balance).SingleAsync(ct);

    /// <summary>
    /// Adds <paramref name="delta"/> to a wallet. Debits succeed only if the balance covers them.
    /// Returns the new balance, or null when funds are insufficient. Call inside a transaction
    /// together with the matching ledger entry.
    /// </summary>
    public async Task<long?> TryChangeWalletAsync(Guid accountId, long delta, CancellationToken ct)
    {
        var now = Now;
        var query = db.Wallets.Where(w => w.AccountId == accountId);
        if (delta < 0) query = query.Where(w => w.Balance >= -delta);
        int updated = await query.ExecuteUpdateAsync(s => s
            .SetProperty(w => w.Balance, w => w.Balance + delta)
            .SetProperty(w => w.UpdatedAtUtc, now), ct);
        if (updated == 0) return null;
        return await db.Wallets.AsNoTracking().Where(w => w.AccountId == accountId).Select(w => w.Balance).SingleAsync(ct);
    }

    public async Task<long?> TryChangeTreasuryAsync(long delta, CancellationToken ct)
    {
        var now = Now;
        var query = db.Treasury.Where(t => t.Id == 1);
        if (delta < 0) query = query.Where(t => t.Balance >= -delta);
        int updated = await query.ExecuteUpdateAsync(s => s
            .SetProperty(t => t.Balance, t => t.Balance + delta)
            .SetProperty(t => t.UpdatedAtUtc, now), ct);
        if (updated == 0) return null;
        return await TreasuryBalanceAsync(ct);
    }

    public LedgerEntry Record(Guid? accountId, long amount, long balanceAfter, string reason,
        string? itemId = null, int quantity = 0, Guid? listingId = null, string? note = null) =>
        db.Ledger.Add(new LedgerEntry
        {
            AccountId = accountId, IsTreasury = accountId == null, Amount = amount, BalanceAfter = balanceAfter,
            Reason = reason, ItemId = itemId, Quantity = quantity, ListingId = listingId, Note = note,
            Status = LedgerStatus.Accepted, CreatedAtUtc = Now,
        }).Entity;

    /// <summary>Pays a fee or tax into the treasury and records it.</summary>
    public async Task CreditTreasuryAsync(long amount, string reason, Guid? listingId, string? note, CancellationToken ct)
    {
        if (amount <= 0) return;
        long balance = await TryChangeTreasuryAsync(amount, ct) ?? throw new InvalidOperationException("Treasury row missing.");
        Record(null, amount, balance, reason, listingId: listingId, note: note);
    }

    public async Task FlagAsync(Guid accountId, string code, string detail, CancellationToken ct)
    {
        var since = Now.AddHours(-24);
        bool recent = await db.Flags.AnyAsync(f => f.AccountId == accountId && f.Code == code && f.ResolvedAtUtc == null && f.CreatedAtUtc > since, ct);
        if (recent) return;
        db.Flags.Add(new EconomyFlag { AccountId = accountId, Code = code, Detail = detail.Length > 400 ? detail[..400] : detail, CreatedAtUtc = Now });
    }
}
