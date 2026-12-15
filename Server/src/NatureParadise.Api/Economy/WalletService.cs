using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Economy;

/// <summary>
/// One gold change made by the game. Negative amounts are spending. <c>ClientTxId</c> makes retries
/// safe: sending the same id twice returns the first result.
/// </summary>
public sealed record GameTransaction(string? ClientTxId, long Amount, string? Reason, string? ItemId, int Quantity, int Quality, string? RefClientTxId);

public sealed record GameTransactionBatch(List<GameTransaction>? Transactions);

public sealed record TransactionResult(string ClientTxId, bool Accepted, string? Code, string? Message);

public sealed record WalletResponse(long Balance, List<TransactionResult> Results);

/// <summary>
/// Applies the game's gold changes. Spending only needs enough balance (and a fair price for catalog
/// items); income is checked against catalog prices and caps, and unusual income is flagged.
/// </summary>
public sealed class WalletService(GameDbContext db, EconomyService economy, TimeProvider clock)
{
    public const int MaxBatch = 100;
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<WalletResponse> ApplyAsync(Guid accountId, bool isAdmin, IReadOnlyList<GameTransaction> batch, CancellationToken ct)
    {
        await economy.EnsureWalletAsync(accountId, ct);
        var settings = await economy.SettingsAsync(ct);
        var catalog = await economy.CatalogAsync(ct);
        var results = new List<TransactionResult>(batch.Count);

        foreach (var tx in batch)
            results.Add(await ApplyOneAsync(accountId, isAdmin, tx, settings, catalog, ct));

        long balance = await db.Wallets.AsNoTracking().Where(w => w.AccountId == accountId).Select(w => w.Balance).SingleAsync(ct);
        return new WalletResponse(balance, results);
    }

    async Task<TransactionResult> ApplyOneAsync(Guid accountId, bool isAdmin, GameTransaction tx, EconomySettings settings,
        IReadOnlyDictionary<string, CatalogItem> catalog, CancellationToken ct)
    {
        string id = tx.ClientTxId?.Trim() ?? "";
        if (id.Length is 0 or > 64) return new TransactionResult(id, false, "invalid_tx_id", "ID transaksi tidak valid.");

        var previous = await db.Ledger.AsNoTracking().SingleOrDefaultAsync(l => l.AccountId == accountId && l.ClientTxId == id, ct);
        if (previous != null) return ResultOf(previous);

        string reason = string.IsNullOrWhiteSpace(tx.Reason) ? (tx.Amount >= 0 ? "unspecified_income" : "unspecified_spend") : tx.Reason.Trim().ToLowerInvariant();
        if (reason.Length > 40) reason = reason[..40];
        int quantity = Math.Max(0, tx.Quantity);
        var (code, message, refundOf) = await ValidateAsync(accountId, isAdmin, tx, reason, quantity, settings, catalog, ct);
        if (code != null) return await RejectAsync(accountId, id, tx, reason, quantity, code, message!, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        long? balance = await economy.TryChangeWalletAsync(accountId, tx.Amount, ct);
        if (balance == null)
        {
            await transaction.RollbackAsync(ct);
            return await RejectAsync(accountId, id, tx, reason, quantity, "insufficient_funds", "Gold tidak cukup.", ct);
        }

        var entry = economy.Record(accountId, tx.Amount, balance.Value, reason, NullIfEmpty(tx.ItemId), quantity);
        entry.ClientTxId = id;
        entry.RefundOfId = refundOf?.Id;
        if (refundOf != null)
            await db.Ledger.Where(l => l.Id == refundOf.Id).ExecuteUpdateAsync(s => s.SetProperty(l => l.RefundedAtUtc, Now), ct);

        if (tx.Amount > 0 && reason != Reasons.Refund)
        {
            var since = Now.AddHours(-24);
            long earned = await db.Ledger
                .Where(l => l.AccountId == accountId && l.Status == LedgerStatus.Accepted && l.Amount > 0 && l.CreatedAtUtc > since
                            && l.ClientTxId != null && l.Reason != Reasons.Refund)
                .SumAsync(l => (long?)l.Amount, ct) ?? 0;
            if (earned + tx.Amount > settings.DailyEarnSoftCap)
                await economy.FlagAsync(accountId, "daily_income_cap",
                    $"Pemasukan 24 jam {earned + tx.Amount:N0} G melewati batas {settings.DailyEarnSoftCap:N0} G (terakhir: {reason}).", ct);
        }

        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The same ClientTxId arrived twice at once; the other request recorded it.
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            var existing = await db.Ledger.AsNoTracking().SingleAsync(l => l.AccountId == accountId && l.ClientTxId == id, ct);
            return ResultOf(existing);
        }
        return new TransactionResult(id, true, null, null);
    }

    async Task<(string? Code, string? Message, LedgerEntry? RefundOf)> ValidateAsync(Guid accountId, bool isAdmin, GameTransaction tx, string reason,
        int quantity, EconomySettings settings, IReadOnlyDictionary<string, CatalogItem> catalog, CancellationToken ct)
    {
        if (tx.Amount == 0) return ("invalid_amount", "Jumlah gold tidak boleh 0.", null);
        if (Reasons.ServerOnly.Contains(reason)) return ("reason_not_allowed", "Jenis transaksi ini hanya dibuat oleh server.", null);
        catalog.TryGetValue(tx.ItemId ?? "", out var item);

        if (tx.Amount < 0)
        {
            long paid = -tx.Amount;
            if (reason == Reasons.ShopBuy && item != null && quantity > 0)
            {
                if (await CatalogEditing.CheckShopRulesAsync(db, accountId, item, quantity, Now, ct) is { } broken)
                    return (broken.Code, broken.Message, null);
                long cheapest = await CheapestShopPriceAsync(item, ct);
                if (cheapest > 0 && paid < cheapest * quantity)
                    return ("price_mismatch", $"Harga {item.DisplayName} tidak sesuai katalog server.", null);
            }
            if (reason == Reasons.Cafe && item != null && quantity > 0)
            {
                long cheapest = await db.CafeOffers.Where(o => o.ItemId == item.ItemId).MinAsync(o => (long?)o.Price, ct) ?? 0;
                if (cheapest > 0 && paid < cheapest * quantity)
                    return ("price_mismatch", $"Harga {item.DisplayName} tidak sesuai menu cafe.", null);
            }
            return (null, null, null);
        }

        if (reason == Reasons.DebugGrant)
            return isAdmin ? (null, null, null) : ("reason_not_allowed", "Tambah gold debug hanya untuk admin.", null);

        if (reason == Reasons.Refund)
        {
            string refId = tx.RefClientTxId?.Trim() ?? "";
            var original = await db.Ledger.AsNoTracking().SingleOrDefaultAsync(l => l.AccountId == accountId && l.ClientTxId == refId, ct);
            if (original == null || original.Status != LedgerStatus.Accepted || original.Amount >= 0)
                return ("refund_invalid", "Pengembalian gold tidak cocok dengan pembelian mana pun.", null);
            if (original.RefundedAtUtc != null) return ("refund_duplicate", "Pembelian ini sudah dikembalikan.", null);
            if (tx.Amount > -original.Amount) return ("refund_too_large", "Pengembalian melebihi jumlah yang dibayar.", null);
            return (null, null, original);
        }

        // A sale of a known item is bounded by its catalog price, which is stricter than the generic cap,
        // so large legitimate shipments (e.g. 300 milk) are not rejected.
        if (Reasons.Sales.Contains(reason) && item != null && quantity > 0)
        {
            if (item.IsNotSellable || item.IsKeyItem) return ("item_not_sellable", $"{item.DisplayName} tidak bisa dijual.", null);
            long ceiling = CatalogPricing.MaxUnitSellPrice(item, catalog) * quantity;
            if (tx.Amount > ceiling) return ("price_mismatch", $"Harga jual {item.DisplayName} melebihi harga katalog.", null);
            return (null, null, null);
        }

        if (tx.Amount > settings.MaxEarnPerTransaction)
            return ("income_too_large", $"Pemasukan {tx.Amount:N0} G melebihi batas per transaksi.", null);
        return (null, null, null);
    }

    async Task<long> CheapestShopPriceAsync(CatalogItem item, CancellationToken ct)
    {
        long? overridePrice = await db.ShopPriceOverrides.Where(o => o.ItemId == item.ItemId).MinAsync(o => (long?)o.Price, ct);
        long best = item.BuyPrice;
        if (overridePrice != null && (best <= 0 || overridePrice < best)) best = overridePrice.Value;
        return best;
    }

    async Task<TransactionResult> RejectAsync(Guid accountId, string id, GameTransaction tx, string reason, int quantity, string code, string message, CancellationToken ct)
    {
        long balance = await db.Wallets.AsNoTracking().Where(w => w.AccountId == accountId).Select(w => w.Balance).SingleAsync(ct);
        db.Ledger.Add(new LedgerEntry
        {
            AccountId = accountId, ClientTxId = id, Amount = tx.Amount, BalanceAfter = balance, Reason = reason,
            ItemId = NullIfEmpty(tx.ItemId), Quantity = quantity, Status = LedgerStatus.Rejected, RejectCode = code,
            Note = message.Length > 200 ? message[..200] : message, CreatedAtUtc = Now,
        });
        if (code is "price_mismatch" or "income_too_large" or "reason_not_allowed")
            await economy.FlagAsync(accountId, code, $"{reason} {tx.Amount:N0} G item={tx.ItemId} x{quantity}: {message}", ct);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.ChangeTracker.Clear(); }
        return new TransactionResult(id, false, code, message);
    }

    static TransactionResult ResultOf(LedgerEntry entry) =>
        new(entry.ClientTxId!, entry.Status == LedgerStatus.Accepted, entry.RejectCode, entry.Status == LedgerStatus.Accepted ? null : entry.Note);

    static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
