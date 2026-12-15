using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Admin;

public sealed record StatsDto(int Accounts, int ActivePlayers24h, long GoldInWallets, long Treasury, int ActiveListings,
    int Trades24h, long TradeVolume24h, long TaxCollected24h, int OpenFlags, int RejectedTransactions24h);
public sealed record AccountRowDto(Guid Id, string Username, string Email, string Role, bool IsBanned, long Balance, int OpenFlags, DateTime CreatedAtUtc, DateTime? LastLoginAtUtc);
public sealed record CatalogPriceUpdate(int BuyPrice, int SellPrice, int[]? SellPricesByStars);
public sealed record BanRequest(bool Banned);
public sealed record AdjustRequest(long Amount, string? Note);
public sealed record TreasurySpendRequest(long Amount, string? Note);
public sealed record FlagDto(long Id, Guid AccountId, string Username, string Code, string Detail, DateTime CreatedAtUtc, DateTime? ResolvedAtUtc);
public sealed record AdminLedgerDto(long Id, Guid? AccountId, string? Username, long Amount, long BalanceAfter, string Reason, string? ItemId, int Quantity,
    string Status, string? RejectCode, string? Note, DateTime CreatedAtUtc);

public static class AdminEndpoints
{
    /// <summary>Admin powers: Owner or Admin, in a session verified with two-step.</summary>
    public const string Policy = "admin";
    /// <summary>Only the Owner: managing admins.</summary>
    public const string OwnerPolicy = "owner";

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization(Policy).WithTags("Admin");

        admin.MapGet("/stats", async (GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var since = clock.GetUtcNow().UtcDateTime.AddHours(-24);
            var trades = db.Trades.Where(t => t.CreatedAtUtc > since);
            return Results.Ok(new StatsDto(
                await db.Accounts.CountAsync(ct),
                await db.Accounts.CountAsync(a => a.LastLoginAtUtc > since, ct),
                await db.Wallets.SumAsync(w => (long?)w.Balance, ct) ?? 0,
                await db.Treasury.Select(t => t.Balance).SingleAsync(ct),
                await db.Listings.CountAsync(l => l.Status == ListingStatus.Active, ct),
                await trades.CountAsync(ct),
                await trades.SumAsync(t => (long?)t.Total, ct) ?? 0,
                await trades.SumAsync(t => (long?)t.Tax, ct) ?? 0,
                await db.Flags.CountAsync(f => f.ResolvedAtUtc == null, ct),
                await db.Ledger.CountAsync(l => l.Status == LedgerStatus.Rejected && l.CreatedAtUtc > since, ct)));
        });

        // ---------- Settings ----------
        admin.MapGet("/settings", async (EconomyService economy, CancellationToken ct) => Results.Ok(await economy.SettingsAsync(ct)));

        admin.MapPut("/settings", async (EconomySettings update, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            if (update.SalesTaxPercent is < 0 or > 50) errors["salesTaxPercent"] = ["0-50"];
            if (update.ListingFeePercent is < 0 or > 50) errors["listingFeePercent"] = ["0-50"];
            if (update.MinPricePercent < 1 || update.MinPricePercent > update.MaxPricePercent) errors["minPricePercent"] = ["1 sampai MaxPricePercent"];
            if (update.MaxPricePercent > 10_000) errors["maxPricePercent"] = ["Maksimal 10000"];
            if (update.ListingHours is < 1 or > 720) errors["listingHours"] = ["1-720"];
            if (update.MaxActiveListings is < 1 or > 200) errors["maxActiveListings"] = ["1-200"];
            if (update.StartingGold < 0 || update.MaxEarnPerTransaction < 1 || update.DailyEarnSoftCap < 1 || update.FarmResetCooldownHours < 0)
                errors["values"] = ["Nilai tidak boleh negatif."];
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var current = await db.EconomySettings.SingleAsync(ct);
            var before = db.Entry(current).CurrentValues.ToObject();
            update.Id = 1;
            update.CatalogVersion = current.CatalogVersion + 1;
            db.Entry(current).CurrentValues.SetValues(update);
            db.Log(user, "economy_settings", "settings", 1, null, clock.GetUtcNow().UtcDateTime, Changed(before, current), Changed(current, before));
            await db.SaveChangesAsync(ct);
            return Results.Ok(current);
        });

        // ---------- Catalog ----------
        admin.MapGet("/catalog", async (GameDbContext db, EconomyService economy, string? q, CancellationToken ct) =>
        {
            var settings = await economy.SettingsAsync(ct);
            var items = db.CatalogItems.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(q))
            {
                string term = q.Trim().ToLower();
                items = items.Where(i => i.DisplayName.ToLower().Contains(term) || i.ItemId.ToLower().Contains(term) || i.Category.ToLower().Contains(term));
            }
            var list = await items.OrderBy(i => i.Category).ThenBy(i => i.DisplayName).ToListAsync(ct);
            return Results.Ok(list.Select(i => EconomyEndpoints.ToDto(i, settings)));
        });

        admin.MapPut("/catalog/{itemId}", async (string itemId, CatalogPriceUpdate update, ClaimsPrincipal user, GameDbContext db, EconomyService economy, TimeProvider clock, CancellationToken ct) =>
        {
            if (update.BuyPrice < 0 || update.SellPrice < 0 || update.SellPricesByStars is { } stars && (stars.Length is not (0 or 5) || stars.Any(p => p < 0)))
                return ApiErrors.Problem(400, "invalid_price", "Harga tidak boleh negatif; harga per bintang harus 5 angka.");
            var item = await db.CatalogItems.SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (item == null) return ApiErrors.Problem(404, "item_unknown", "Item tidak ditemukan.");
            var before = new { item.BuyPrice, item.SellPrice, item.SellPricesByStars };
            item.BuyPrice = update.BuyPrice;
            item.SellPrice = update.SellPrice;
            if (update.SellPricesByStars != null) item.SellPricesByStars = string.Join('|', update.SellPricesByStars);
            item.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            db.Log(user, "catalog_price", "item", item.ItemId, item.DisplayName, item.UpdatedAtUtc,
                before, new { item.BuyPrice, item.SellPrice, item.SellPricesByStars });
            await db.SaveChangesAsync(ct);
            await db.EconomySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogVersion, x => x.CatalogVersion + 1), ct);
            return Results.Ok(EconomyEndpoints.ToDto(item, await economy.SettingsAsync(ct)));
        });

        // Items exported from Unity into Items.csv but not in the catalog yet.
        admin.MapGet("/catalog/pending", async (CatalogImporter importer, CancellationToken ct) =>
        {
            try { return Results.Ok(await importer.PendingAsync(ct)); }
            catch (FileNotFoundException error) { return ApiErrors.Problem(400, "csv_missing", error.Message); }
        });

        // Adds only those new items; prices already in the catalog stay as the admins set them.
        admin.MapPost("/catalog/add-new", async (ClaimsPrincipal user, CatalogImporter importer, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            try
            {
                var result = await importer.AddNewAsync(ct);
                if (result.Added.Count > 0)
                {
                    db.Log(user, "catalog_add_new", "catalog", "csv", $"{result.Added.Count} barang baru", clock.GetUtcNow().UtcDateTime,
                        null, new { Items = result.Added.Select(i => i.ItemId).ToList(), result.ShopOverrides, result.CafeOffers, result.Fish });
                    await db.SaveChangesAsync(ct);
                }
                return Results.Ok(result);
            }
            catch (FileNotFoundException error) { return ApiErrors.Problem(400, "csv_missing", error.Message); }
        });

        admin.MapPost("/catalog/import", async (ClaimsPrincipal user, CatalogImporter importer, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            try
            {
                var result = await importer.ImportAsync(ct);
                db.Log(user, "catalog_import", "catalog", "csv", null, clock.GetUtcNow().UtcDateTime, null, result);
                await db.SaveChangesAsync(ct);
                return Results.Ok(result);
            }
            catch (FileNotFoundException error) { return ApiErrors.Problem(400, "csv_missing", error.Message); }
        }).RequireReauth();

        // ---------- Accounts ----------
        admin.MapGet("/accounts", async (GameDbContext db, string? q, CancellationToken ct) =>
        {
            var accounts = db.Accounts.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(q))
            {
                string term = q.Trim().ToUpperInvariant();
                accounts = accounts.Where(a => a.NormalizedUsername.Contains(term) || a.NormalizedEmail.Contains(term));
            }
            var rows = await accounts.OrderByDescending(a => a.CreatedAtUtc).Take(100)
                .Select(a => new AccountRowDto(a.Id, a.Username, a.Email, a.Role.ToString(), a.IsBanned,
                    db.Wallets.Where(w => w.AccountId == a.Id).Select(w => w.Balance).FirstOrDefault(),
                    db.Flags.Count(f => f.AccountId == a.Id && f.ResolvedAtUtc == null),
                    a.CreatedAtUtc, a.LastLoginAtUtc))
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        admin.MapPost("/accounts/{id:guid}/ban", async (Guid id, BanRequest request, ClaimsPrincipal user, AuthService auth, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (id == user.AccountId()) return ApiErrors.Problem(400, "self_ban", "Tidak bisa memblokir akun sendiri.");
            var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (account == null) return ApiErrors.Problem(404, "account_missing", "Akun tidak ditemukan.");
            if (account.Role == AccountRole.Owner) return ApiErrors.Problem(403, "target_is_owner", "Pemilik tidak bisa diblokir.");
            if (account.Role == AccountRole.Admin && !user.IsOwner()) return ApiErrors.Problem(403, "owner_only", "Hanya Pemilik yang bisa memblokir Admin.");
            if (account.IsBanned == request.Banned) return Results.NoContent();
            account.IsBanned = request.Banned;
            db.Log(user, request.Banned ? "ban" : "unban", "account", id, account.Username, clock.GetUtcNow().UtcDateTime,
                new { isBanned = !request.Banned }, new { isBanned = request.Banned });
            await db.SaveChangesAsync(ct);
            if (request.Banned) await auth.LogoutEverywhereAsync(id, ct);
            return Results.NoContent();
        });

        admin.MapPost("/accounts/{id:guid}/adjust", async (Guid id, AdjustRequest request, ClaimsPrincipal user, GameDbContext db, EconomyService economy, CancellationToken ct) =>
        {
            if (request.Amount == 0) return ApiErrors.Problem(400, "invalid_amount", "Jumlah tidak boleh 0.");
            if (!await db.Accounts.AnyAsync(a => a.Id == id, ct)) return ApiErrors.Problem(404, "account_missing", "Akun tidak ditemukan.");
            await economy.EnsureWalletAsync(id, ct);
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            long? balance = await economy.TryChangeWalletAsync(id, request.Amount, ct);
            if (balance == null) return ApiErrors.Problem(409, "insufficient_funds", "Saldo pemain tidak cukup untuk dikurangi sebanyak itu.");
            economy.Record(id, request.Amount, balance.Value, Reasons.AdminAdjust, note: Note($"oleh {user.Identity?.Name}: {request.Note}"));
            db.Log(user, "gold_adjust", "account", id, request.Note, default,
                new { balance = balance.Value - request.Amount }, new { balance = balance.Value, request.Amount });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new { balance });
        }).RequireReauth();

        // ---------- Flags & ledger ----------
        admin.MapGet("/flags", async (GameDbContext db, bool? open, CancellationToken ct) =>
        {
            var flags = db.Flags.AsNoTracking();
            if (open != false) flags = flags.Where(f => f.ResolvedAtUtc == null);
            var rows = await flags.OrderByDescending(f => f.Id).Take(200)
                .Select(f => new FlagDto(f.Id, f.AccountId, db.Accounts.Where(a => a.Id == f.AccountId).Select(a => a.Username).FirstOrDefault() ?? "?",
                    f.Code, f.Detail, f.CreatedAtUtc, f.ResolvedAtUtc))
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        admin.MapPost("/flags/{id:long}/resolve", async (long id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var flag = await db.Flags.SingleOrDefaultAsync(f => f.Id == id && f.ResolvedAtUtc == null, ct);
            if (flag == null) return ApiErrors.Problem(404, "flag_missing", "Tanda tidak ditemukan atau sudah selesai.");
            flag.ResolvedAtUtc = now;
            db.Log(user, "flag_resolve", "flag", id, flag.Code, now);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        admin.MapGet("/ledger", async (GameDbContext db, Guid? accountId, bool? rejectedOnly, int? limit, CancellationToken ct) =>
        {
            var ledger = db.Ledger.AsNoTracking();
            if (accountId != null) ledger = ledger.Where(l => l.AccountId == accountId);
            if (rejectedOnly == true) ledger = ledger.Where(l => l.Status == LedgerStatus.Rejected);
            var rows = await ledger.OrderByDescending(l => l.Id).Take(Math.Clamp(limit ?? 100, 1, 500))
                .Select(l => new AdminLedgerDto(l.Id, l.AccountId, db.Accounts.Where(a => a.Id == l.AccountId).Select(a => a.Username).FirstOrDefault(),
                    l.Amount, l.BalanceAfter, l.Reason, l.ItemId, l.Quantity, l.Status.ToString(), l.RejectCode, l.Note, l.CreatedAtUtc))
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        // ---------- Treasury ----------
        admin.MapPost("/treasury/spend", async (TreasurySpendRequest request, ClaimsPrincipal user, GameDbContext db, EconomyService economy, CancellationToken ct) =>
        {
            if (request.Amount <= 0) return ApiErrors.Problem(400, "invalid_amount", "Jumlah harus lebih dari 0.");
            if (string.IsNullOrWhiteSpace(request.Note)) return ApiErrors.Problem(400, "note_required", "Tulis untuk proyek desa apa dana ini dipakai.");
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            long? balance = await economy.TryChangeTreasuryAsync(-request.Amount, ct);
            if (balance == null) return ApiErrors.Problem(409, "insufficient_funds", "Kas Desa tidak cukup.");
            economy.Record(null, -request.Amount, balance.Value, Reasons.TreasurySpend, note: Note($"{request.Note} (oleh {user.Identity?.Name})"));
            db.Log(user, "treasury_spend", "treasury", 1, request.Note, default,
                new { balance = balance.Value + request.Amount }, new { balance = balance.Value, request.Amount });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Ok(new { balance });
        }).RequireReauth();

        return app;
    }

    static string Note(string value) => value.Length > 200 ? value[..200] : value;

    public static bool IsOwner(this ClaimsPrincipal user) => user.IsInRole(nameof(AccountRole.Owner));

    /// <summary>The properties of <paramref name="source"/> whose value differs in <paramref name="other"/>, for the audit log.</summary>
    static Dictionary<string, object?> Changed(object source, object other)
    {
        var result = new Dictionary<string, object?>();
        foreach (var property in source.GetType().GetProperties())
        {
            if (property.Name is "Id" or "CatalogVersion") continue;
            object? value = property.GetValue(source);
            if (!Equals(value, property.GetValue(other))) result[System.Text.Json.JsonNamingPolicy.CamelCase.ConvertName(property.Name)] = value;
        }
        return result;
    }
}
