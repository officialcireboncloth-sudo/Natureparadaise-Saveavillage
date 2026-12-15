using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Economy;

public sealed record CreateListingRequest(string? ItemId, int Quality, int Quantity, long UnitPrice);
public sealed record BuyRequest(int Quantity);
/// <summary>One stack in the bag that could be put on the market, with the allowed price range.</summary>
public sealed record SellableItemDto(string ItemId, string ItemName, string Category, int Quality, int Count, bool Tradeable,
    long MinPrice, long MaxPrice, long SuggestedPrice, long? LowestListed, int IconVersion);
public sealed record SellableDto(bool HasSave, DateTime? SaveUpdatedAtUtc, bool GameOnline, long Balance, int ListingFeePercent, int SalesTaxPercent,
    int ListingHours, int ActiveListings, int MaxActiveListings, List<SellableItemDto> Items);

public sealed record ListingDto(Guid Id, string SellerName, bool Mine, string ItemId, string ItemName, string Category, int Quality,
    int Quantity, int Remaining, long UnitPrice, string Status, DateTime CreatedAtUtc, DateTime ExpiresAtUtc)
{
    // Seller-only (zero for other viewers): units sold, gold already credited to the wallet (after tax), and costs.
    public int Sold { get; init; }
    public long Earned { get; init; }
    public long TaxPaid { get; init; }
    public long FeePaid { get; init; }
    public DateTime? LastSoldAtUtc { get; init; }
    public DateTime? ClosedAtUtc { get; init; }
    public List<string> Buyers { get; init; } = [];
}

public sealed record CreateListingResponse(ListingDto Listing, long FeePaid, long Balance, int SaveVersion);
public sealed record BuyResponse(Guid ListingId, int Quantity, long Total, long Balance, Guid MailboxItemId);
public sealed record MailboxDto(Guid Id, string ItemId, string ItemName, int Quality, int Quantity, string Source, DateTime CreatedAtUtc);
public sealed record TradeDto(long Id, string ItemId, string ItemName, int Quality, int Quantity, long UnitPrice, long Total, long Tax, bool Bought, DateTime CreatedAtUtc,
    string? Counterparty = null);

/// <summary>
/// Player-to-player market. Selling takes the items out of the stored save (escrow), charges a
/// listing fee and lists them; buying pays the seller minus sales tax and sends the items to the
/// buyer's mailbox, which the game collects. Fees and taxes go to the village treasury.
/// </summary>
public sealed class MarketService(GameDbContext db, EconomyService economy, TimeProvider clock, ILogger<MarketService> log)
{
    /// <summary>The online farm: one save per account (slot 1). See SaveStorage in the Unity client.</summary>
    public const int FarmSlot = 1;
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Listings ----------

    public async Task<List<ListingDto>> SearchAsync(Guid? viewer, string? itemId, string? category, string? query, string? sort, int page, CancellationToken ct)
    {
        await ExpireDueAsync(ct);
        var now = Now;
        var listings = db.Listings.AsNoTracking().Where(l => l.Status == ListingStatus.Active && l.ExpiresAtUtc > now);
        if (!string.IsNullOrWhiteSpace(itemId)) listings = listings.Where(l => l.ItemId == itemId);
        if (!string.IsNullOrWhiteSpace(category) || !string.IsNullOrWhiteSpace(query))
        {
            var items = db.CatalogItems.AsQueryable();
            if (!string.IsNullOrWhiteSpace(category)) items = items.Where(i => i.Category == category);
            if (!string.IsNullOrWhiteSpace(query))
            {
                string q = query.Trim().ToLower();
                items = items.Where(i => i.DisplayName.ToLower().Contains(q) || i.ItemId.ToLower().Contains(q));
            }
            var ids = items.Select(i => i.ItemId);
            listings = listings.Where(l => ids.Contains(l.ItemId));
        }
        listings = sort switch
        {
            "price_desc" => listings.OrderByDescending(l => l.UnitPrice),
            "newest" => listings.OrderByDescending(l => l.CreatedAtUtc),
            _ => listings.OrderBy(l => l.UnitPrice).ThenBy(l => l.CreatedAtUtc),
        };
        const int pageSize = 30;
        var rows = await listings.Skip(Math.Max(0, page) * pageSize).Take(pageSize).ToListAsync(ct);
        return await ToDtosAsync(rows, viewer, ct);
    }

    public async Task<List<ListingDto>> MineAsync(Guid accountId, CancellationToken ct)
    {
        await ExpireDueAsync(ct);
        var since = Now.AddDays(-7);
        var rows = await db.Listings.AsNoTracking()
            .Where(l => l.SellerId == accountId && (l.Status == ListingStatus.Active || l.ClosedAtUtc > since))
            .OrderByDescending(l => l.CreatedAtUtc).Take(100).ToListAsync(ct);
        return await ToDtosAsync(rows, accountId, ct);
    }

    /// <summary>What the player can sell from the portal: the bag of their stored farm save.</summary>
    public async Task<SellableDto> SellableAsync(Guid sellerId, bool gameOnline, CancellationToken ct)
    {
        var settings = await economy.SettingsAsync(ct);
        await ExpireDueAsync(ct);
        int active = await db.Listings.CountAsync(l => l.SellerId == sellerId && l.Status == ListingStatus.Active, ct);
        long balance = await db.Wallets.Where(w => w.AccountId == sellerId).Select(w => (long?)w.Balance).FirstOrDefaultAsync(ct) ?? 0;
        var save = await db.CloudSaves.AsNoTracking().Where(s => s.AccountId == sellerId && s.Slot == FarmSlot)
            .Select(s => new { s.Data, s.UpdatedAtUtc }).SingleOrDefaultAsync(ct);
        if (save == null)
            return new SellableDto(false, null, gameOnline, balance, settings.ListingFeePercent, settings.SalesTaxPercent, settings.ListingHours, active, settings.MaxActiveListings, []);

        var stacks = SaveInventory.Stacks(save.Data);
        var ids = stacks.Select(s => s.ItemId).Distinct().ToList();
        var catalog = await db.CatalogItems.AsNoTracking().Where(i => ids.Contains(i.ItemId)).ToDictionaryAsync(i => i.ItemId, ct);
        var now = Now;
        var lowest = await db.Listings.AsNoTracking().Where(l => ids.Contains(l.ItemId) && l.Status == ListingStatus.Active && l.ExpiresAtUtc > now)
            .GroupBy(l => new { l.ItemId, l.Quality }).Select(g => new { g.Key.ItemId, g.Key.Quality, Min = g.Min(l => l.UnitPrice) }).ToListAsync(ct);

        var items = stacks.Select(s =>
        {
            if (!catalog.TryGetValue(s.ItemId, out var item))
                return new SellableItemDto(s.ItemId, s.ItemId, "", s.Quality, s.Count, false, 0, 0, 0, null, 0);
            var (min, max) = CatalogPricing.PriceRange(item, settings);
            long? low = lowest.FirstOrDefault(l => l.ItemId == s.ItemId && l.Quality == s.Quality)?.Min;
            // Suggest the cheapest current offer (so it sells), else the reference price, always inside the allowed range.
            long suggested = Math.Clamp(low ?? CatalogPricing.ReferencePrice(item), min, max);
            return new SellableItemDto(item.ItemId, item.NameOverride ?? item.DisplayName, item.Category, s.Quality, s.Count,
                CatalogPricing.IsTradeable(item), min, max, suggested, low, item.IconVersion);
        })
        .OrderByDescending(i => i.Tradeable).ThenBy(i => i.ItemName).ThenBy(i => i.Quality).ToList();
        return new SellableDto(true, save.UpdatedAtUtc, gameOnline, balance, settings.ListingFeePercent, settings.SalesTaxPercent, settings.ListingHours,
            active, settings.MaxActiveListings, items);
    }

    public async Task<ServiceResult<CreateListingResponse>> CreateAsync(Guid sellerId, CreateListingRequest request, CancellationToken ct)
    {
        var settings = await economy.SettingsAsync(ct);
        var item = await db.CatalogItems.AsNoTracking().SingleOrDefaultAsync(i => i.ItemId == request.ItemId, ct);
        if (item == null) return Fail<CreateListingResponse>(404, "item_unknown", "Item tidak ada di katalog.");
        if (!CatalogPricing.IsTradeable(item)) return Fail<CreateListingResponse>(400, "item_not_tradeable", $"{item.DisplayName} tidak bisa dijual di pasar.");
        if (request.Quantity < 1 || request.Quantity > 999) return Fail<CreateListingResponse>(400, "invalid_quantity", "Jumlah harus 1-999.");
        if (request.Quality is < 0 or > 5) return Fail<CreateListingResponse>(400, "invalid_quality", "Kualitas harus 0-5.");
        var (min, max) = CatalogPricing.PriceRange(item, settings);
        if (request.UnitPrice < min || request.UnitPrice > max)
            return Fail<CreateListingResponse>(400, "price_out_of_range", $"Harga {item.DisplayName} harus {min:N0}-{max:N0} G per buah.",
                new Dictionary<string, object?> { ["minPrice"] = min, ["maxPrice"] = max });

        await ExpireDueAsync(ct);
        int active = await db.Listings.CountAsync(l => l.SellerId == sellerId && l.Status == ListingStatus.Active, ct);
        if (active >= settings.MaxActiveListings)
            return Fail<CreateListingResponse>(409, "listing_limit", $"Maksimal {settings.MaxActiveListings} barang aktif di pasar.");

        long total = request.UnitPrice * request.Quantity;
        long fee = Math.Max(1, (long)Math.Ceiling(total * settings.ListingFeePercent / 100.0));
        await economy.EnsureWalletAsync(sellerId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var save = await db.CloudSaves.AsNoTracking().SingleOrDefaultAsync(s => s.AccountId == sellerId && s.Slot == FarmSlot, ct);
        if (save == null) return Fail<CreateListingResponse>(409, "save_missing", "Simpan game dulu sebelum menjual.");
        string? updatedSave = SaveInventory.Remove(save.Data, item.ItemId, request.Quality, request.Quantity);
        if (updatedSave == null)
            return Fail<CreateListingResponse>(409, "item_not_owned", $"Tas di save server tidak punya {request.Quantity} {item.DisplayName} dengan kualitas itu. Simpan game lalu coba lagi.");

        long? balance = await economy.TryChangeWalletAsync(sellerId, -fee, ct);
        if (balance == null) return Fail<CreateListingResponse>(409, "insufficient_funds", $"Gold tidak cukup untuk biaya pasang {fee:N0} G.");

        // Version check: if the game uploaded a newer save meanwhile, the escrow would be lost, so abort.
        int newVersion = save.Version + 1;
        int saved = await db.CloudSaves
            .Where(s => s.AccountId == sellerId && s.Slot == FarmSlot && s.Version == save.Version)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Data, updatedSave)
                .SetProperty(x => x.Version, newVersion)
                .SetProperty(x => x.SizeBytes, System.Text.Encoding.UTF8.GetByteCount(updatedSave))
                .SetProperty(x => x.Sha256, Hash(updatedSave))
                .SetProperty(x => x.UpdatedAtUtc, Now), ct);
        if (saved == 0)
        {
            await transaction.RollbackAsync(ct);
            return Fail<CreateListingResponse>(409, "save_version_conflict", "Save sedang berubah. Coba lagi.");
        }

        var listing = new MarketListing
        {
            SellerId = sellerId, ItemId = item.ItemId, Quality = request.Quality, Quantity = request.Quantity,
            Remaining = request.Quantity, UnitPrice = request.UnitPrice, FeePaid = fee, Status = ListingStatus.Active,
            CreatedAtUtc = Now, ExpiresAtUtc = Now.AddHours(settings.ListingHours),
        };
        db.Listings.Add(listing);
        economy.Record(sellerId, -fee, balance.Value, Reasons.ListingFee, item.ItemId, request.Quantity, listing.Id);
        await economy.CreditTreasuryAsync(fee, Reasons.ListingFee, listing.Id, null, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var dto = (await ToDtosAsync([listing], sellerId, ct))[0];
        return ServiceResult<CreateListingResponse>.Ok(new CreateListingResponse(dto, fee, balance.Value, newVersion));
    }

    public async Task<ServiceResult<BuyResponse>> BuyAsync(Guid buyerId, Guid listingId, int quantity, CancellationToken ct)
    {
        if (quantity < 1) return Fail<BuyResponse>(400, "invalid_quantity", "Jumlah minimal 1.");
        await ExpireDueAsync(ct);
        var listing = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == listingId, ct);
        if (listing == null || listing.Status != ListingStatus.Active) return Fail<BuyResponse>(404, "listing_gone", "Barang ini sudah tidak dijual.");
        if (listing.SellerId == buyerId) return Fail<BuyResponse>(400, "own_listing", "Tidak bisa membeli barang sendiri.");
        if (listing.Remaining < quantity) return Fail<BuyResponse>(409, "not_enough_stock", $"Stok tinggal {listing.Remaining}.");

        var settings = await economy.SettingsAsync(ct);
        long total = listing.UnitPrice * quantity;
        long tax = (long)Math.Floor(total * settings.SalesTaxPercent / 100.0);
        await economy.EnsureWalletAsync(buyerId, ct);
        await economy.EnsureWalletAsync(listing.SellerId, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = Now;
        // Claim the stock first; a concurrent buyer of the last units makes this update miss.
        int claimed = await db.Listings
            .Where(l => l.Id == listingId && l.Status == ListingStatus.Active && l.Remaining >= quantity && l.ExpiresAtUtc > now)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Remaining, l => l.Remaining - quantity), ct);
        if (claimed == 0) { await transaction.RollbackAsync(ct); return Fail<BuyResponse>(409, "not_enough_stock", "Stok sudah dibeli pemain lain."); }

        long? buyerBalance = await economy.TryChangeWalletAsync(buyerId, -total, ct);
        if (buyerBalance == null) { await transaction.RollbackAsync(ct); return Fail<BuyResponse>(409, "insufficient_funds", $"Gold tidak cukup ({total:N0} G)."); }
        long sellerBalance = await economy.TryChangeWalletAsync(listing.SellerId, total - tax, ct) ?? 0;

        await db.Listings.Where(l => l.Id == listingId && l.Remaining == 0)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, ListingStatus.SoldOut).SetProperty(l => l.ClosedAtUtc, now), ct);

        economy.Record(buyerId, -total, buyerBalance.Value, Reasons.MarketPurchase, listing.ItemId, quantity, listingId);
        economy.Record(listing.SellerId, total - tax, sellerBalance, Reasons.MarketSale, listing.ItemId, quantity, listingId, tax > 0 ? $"Pajak {tax:N0} G" : null);
        await economy.CreditTreasuryAsync(tax, Reasons.SalesTax, listingId, null, ct);
        db.Trades.Add(new MarketTrade
        {
            ListingId = listingId, BuyerId = buyerId, SellerId = listing.SellerId, ItemId = listing.ItemId, Quality = listing.Quality,
            Quantity = quantity, UnitPrice = listing.UnitPrice, Total = total, Tax = tax, CreatedAtUtc = now,
        });
        var mail = db.Mailbox.Add(new MailboxItem
        {
            AccountId = buyerId, ItemId = listing.ItemId, Quality = listing.Quality, Quantity = quantity,
            Source = "purchase", ListingId = listingId, CreatedAtUtc = now,
        }).Entity;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<BuyResponse>.Ok(new BuyResponse(listingId, quantity, total, buyerBalance.Value, mail.Id));
    }

    public async Task<ServiceResult<ListingDto>> CancelAsync(Guid sellerId, Guid listingId, CancellationToken ct)
    {
        var listing = await db.Listings.AsNoTracking().SingleOrDefaultAsync(l => l.Id == listingId && l.SellerId == sellerId, ct);
        if (listing == null) return Fail<ListingDto>(404, "listing_not_found", "Barang tidak ditemukan.");
        if (listing.Status != ListingStatus.Active) return Fail<ListingDto>(409, "listing_closed", "Barang ini sudah tidak aktif.");
        if (!await CloseAsync(listing, ListingStatus.Cancelled, "listing_cancelled", ct))
            return Fail<ListingDto>(409, "listing_closed", "Barang ini baru saja terjual atau berakhir.");
        var updated = await db.Listings.AsNoTracking().SingleAsync(l => l.Id == listingId, ct);
        return ServiceResult<ListingDto>.Ok((await ToDtosAsync([updated], sellerId, ct))[0]);
    }

    /// <summary>Closes overdue listings and returns their unsold items to the sellers' mailboxes.</summary>
    public async Task<int> ExpireDueAsync(CancellationToken ct)
    {
        var now = Now;
        var due = await db.Listings.AsNoTracking().Where(l => l.Status == ListingStatus.Active && l.ExpiresAtUtc <= now).Take(200).ToListAsync(ct);
        int closed = 0;
        foreach (var listing in due)
            if (await CloseAsync(listing, ListingStatus.Expired, "listing_expired", ct)) closed++;
        if (closed > 0) log.LogInformation("{Count} listing pasar kedaluwarsa", closed);
        return closed;
    }

    async Task<bool> CloseAsync(MarketListing listing, ListingStatus status, string mailSource, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = Now;
        int remaining = await db.Listings.Where(l => l.Id == listing.Id).Select(l => l.Remaining).SingleAsync(ct);
        int closed = await db.Listings
            .Where(l => l.Id == listing.Id && l.Status == ListingStatus.Active && l.Remaining == remaining)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, status).SetProperty(l => l.ClosedAtUtc, now), ct);
        if (closed == 0) { await transaction.RollbackAsync(ct); return false; }
        if (remaining > 0)
            db.Mailbox.Add(new MailboxItem
            {
                AccountId = listing.SellerId, ItemId = listing.ItemId, Quality = listing.Quality, Quantity = remaining,
                Source = mailSource, ListingId = listing.Id, CreatedAtUtc = now,
            });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    // ---------- Mailbox ----------

    public async Task<List<MailboxDto>> MailboxAsync(Guid accountId, CancellationToken ct)
    {
        await ExpireDueAsync(ct);
        var rows = await db.Mailbox.AsNoTracking().Where(m => m.AccountId == accountId && m.ClaimedAtUtc == null)
            .OrderBy(m => m.CreatedAtUtc).Take(100).ToListAsync(ct);
        var names = await NamesAsync(rows.Select(r => r.ItemId), ct);
        return rows.Select(m => new MailboxDto(m.Id, m.ItemId, names.GetValueOrDefault(m.ItemId, m.ItemId), m.Quality, m.Quantity, m.Source, m.CreatedAtUtc)).ToList();
    }

    /// <summary>Marks a mailbox item collected. The game adds it to the bag and saves right after.</summary>
    public async Task<ServiceResult<MailboxDto>> ClaimAsync(Guid accountId, Guid mailId, CancellationToken ct)
    {
        var now = Now;
        int claimed = await db.Mailbox.Where(m => m.Id == mailId && m.AccountId == accountId && m.ClaimedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ClaimedAtUtc, now), ct);
        if (claimed == 0) return Fail<MailboxDto>(409, "mail_claimed", "Barang sudah diambil atau tidak ada.");
        var m = await db.Mailbox.AsNoTracking().SingleAsync(x => x.Id == mailId, ct);
        var names = await NamesAsync([m.ItemId], ct);
        return ServiceResult<MailboxDto>.Ok(new MailboxDto(m.Id, m.ItemId, names.GetValueOrDefault(m.ItemId, m.ItemId), m.Quality, m.Quantity, m.Source, m.CreatedAtUtc));
    }

    public async Task<List<TradeDto>> TradesAsync(Guid accountId, CancellationToken ct)
    {
        var rows = await db.Trades.AsNoTracking().Where(t => t.BuyerId == accountId || t.SellerId == accountId)
            .OrderByDescending(t => t.CreatedAtUtc).Take(100).ToListAsync(ct);
        var names = await NamesAsync(rows.Select(r => r.ItemId), ct);
        var otherIds = rows.Select(t => t.BuyerId == accountId ? t.SellerId : t.BuyerId).Distinct().ToList();
        var others = await db.Accounts.AsNoTracking().Where(a => otherIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Username, ct);
        return rows.Select(t => new TradeDto(t.Id, t.ItemId, names.GetValueOrDefault(t.ItemId, t.ItemId), t.Quality, t.Quantity,
            t.UnitPrice, t.Total, t.Tax, t.BuyerId == accountId, t.CreatedAtUtc,
            others.GetValueOrDefault(t.BuyerId == accountId ? t.SellerId : t.BuyerId))).ToList();
    }

    // ---------- Farm reset (new game) ----------

    public sealed record FarmResetResponse(long Balance);

    /// <summary>
    /// New game for the online farm: deletes the saves, removes active listings and unclaimed mail
    /// (they belonged to the old farm) and resets the wallet to the starting gold. Limited by a
    /// cooldown so resets cannot be used to farm starting gold.
    /// </summary>
    public async Task<ServiceResult<FarmResetResponse>> ResetFarmAsync(Guid accountId, CancellationToken ct)
    {
        var settings = await economy.SettingsAsync(ct);
        await economy.EnsureWalletAsync(accountId, ct);
        var wallet = await db.Wallets.AsNoTracking().SingleAsync(w => w.AccountId == accountId, ct);
        bool hasSave = await db.CloudSaves.AnyAsync(s => s.AccountId == accountId, ct);
        var now = Now;
        if (hasSave && wallet.LastFarmResetUtc is { } last && last.AddHours(settings.FarmResetCooldownHours) > now)
        {
            var wait = last.AddHours(settings.FarmResetCooldownHours) - now;
            return Fail<FarmResetResponse>(429, "farm_reset_cooldown",
                $"Game baru hanya bisa dibuat sekali setiap {settings.FarmResetCooldownHours} jam. Coba lagi dalam {Math.Ceiling(wait.TotalHours)} jam.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.CloudSaves.Where(s => s.AccountId == accountId).ExecuteDeleteAsync(ct);
        await db.Listings.Where(l => l.SellerId == accountId && l.Status == ListingStatus.Active)
            .ExecuteUpdateAsync(s => s.SetProperty(l => l.Status, ListingStatus.Cancelled).SetProperty(l => l.ClosedAtUtc, now), ct);
        await db.Mailbox.Where(m => m.AccountId == accountId && m.ClaimedAtUtc == null).ExecuteDeleteAsync(ct);
        long delta = settings.StartingGold - wallet.Balance;
        await db.Wallets.Where(w => w.AccountId == accountId).ExecuteUpdateAsync(s => s
            .SetProperty(w => w.Balance, settings.StartingGold)
            .SetProperty(w => w.LastFarmResetUtc, now)
            .SetProperty(w => w.UpdatedAtUtc, now), ct);
        economy.Record(accountId, delta, settings.StartingGold, Reasons.FarmReset, note: "Game baru");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<FarmResetResponse>.Ok(new FarmResetResponse(settings.StartingGold));
    }

    // ---------- Helpers ----------

    async Task<List<ListingDto>> ToDtosAsync(List<MarketListing> rows, Guid? viewer, CancellationToken ct)
    {
        var itemIds = rows.Select(r => r.ItemId).Distinct().ToList();
        var items = await db.CatalogItems.AsNoTracking().Where(i => itemIds.Contains(i.ItemId)).ToDictionaryAsync(i => i.ItemId, ct);
        var sellerIds = rows.Select(r => r.SellerId).Distinct().ToList();
        var sellers = await db.Accounts.AsNoTracking().Where(a => sellerIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, a => a.Username, ct);
        // Sales figures only for the viewer's own listings.
        var ownIds = rows.Where(l => viewer == l.SellerId).Select(l => l.Id).ToList();
        var trades = ownIds.Count == 0 ? [] : await db.Trades.AsNoTracking().Where(t => ownIds.Contains(t.ListingId))
            .Join(db.Accounts, t => t.BuyerId, a => a.Id, (t, a) => new { t.ListingId, t.Quantity, t.Total, t.Tax, t.CreatedAtUtc, Buyer = a.Username })
            .ToListAsync(ct);
        var byListing = trades.GroupBy(t => t.ListingId).ToDictionary(g => g.Key);
        return rows.Select(l =>
        {
            items.TryGetValue(l.ItemId, out var item);
            var dto = new ListingDto(l.Id, sellers.GetValueOrDefault(l.SellerId, "?"), viewer == l.SellerId, l.ItemId,
                item?.DisplayName ?? l.ItemId, item?.Category ?? "", l.Quality, l.Quantity, l.Remaining, l.UnitPrice,
                l.Status.ToString(), l.CreatedAtUtc, l.ExpiresAtUtc);
            if (viewer != l.SellerId) return dto;
            var sales = byListing.TryGetValue(l.Id, out var g) ? g.ToList() : [];
            return dto with
            {
                Sold = sales.Sum(t => t.Quantity), Earned = sales.Sum(t => t.Total - t.Tax), TaxPaid = sales.Sum(t => t.Tax), FeePaid = l.FeePaid,
                LastSoldAtUtc = sales.Count > 0 ? sales.Max(t => t.CreatedAtUtc) : null, ClosedAtUtc = l.ClosedAtUtc,
                Buyers = sales.Select(t => t.Buyer).Distinct().ToList(),
            };
        }).ToList();
    }

    async Task<Dictionary<string, string>> NamesAsync(IEnumerable<string> itemIds, CancellationToken ct)
    {
        var ids = itemIds.Distinct().ToList();
        return await db.CatalogItems.AsNoTracking().Where(i => ids.Contains(i.ItemId)).ToDictionaryAsync(i => i.ItemId, i => i.DisplayName, ct);
    }

    static string Hash(string data) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(data)));

    static ServiceResult<T> Fail<T>(int status, string code, string message, IDictionary<string, object?>? extra = null) =>
        ServiceResult<T>.Fail(status, code, message, extra);
}
