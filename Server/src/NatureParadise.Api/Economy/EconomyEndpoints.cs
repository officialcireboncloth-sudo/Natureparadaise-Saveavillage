using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Economy;

/// <summary>DisplayName is the name players see (the admin's name when set); GameName is the name from the data sheet.</summary>
public sealed record CatalogItemDto(string ItemId, string DisplayName, string Category, int BuyPrice, int SellPrice, int[] SellPricesByStars,
    int MaxStack, bool Tradeable, long ReferencePrice, long MinPrice, long MaxPrice,
    string GameName, string? NameOverride, string? DescriptionOverride, bool ShopHidden, int ShopDailyLimit, int IconVersion);
public sealed record CatalogResponse(int Version, List<CatalogItemDto> Items);
public sealed record PublicSettingsDto(int SalesTaxPercent, int ListingFeePercent, int MinPricePercent, int MaxPricePercent,
    int ListingHours, int MaxActiveListings, long StartingGold, int CatalogVersion);
public sealed record BalanceDto(long Balance, long Treasury);
public sealed record LedgerDto(long Id, long Amount, long BalanceAfter, string Reason, string? ItemId, int Quantity, string Status, string? RejectCode, string? Note, DateTime CreatedAtUtc);
public sealed record MarketPriceDto(string ItemId, long? LowestActive, long? LastTrade, long? Average7d, int ActiveListings, int Sold7d = 0);

public static class EconomyEndpoints
{
    public static bool IsGameClient(this ClaimsPrincipal user) => user.FindFirstValue(GameClaims.Client) == ClientKinds.Game;
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(nameof(AccountRole.Admin));
    static Guid? OptionalAccountId(this ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true ? user.AccountId() : null;

    /// <summary>Minutes after the game's last request during which the portal may not take items out of the save.</summary>
    public const int GameIdleMinutes = 10;
    static bool GameRunning(ClaimsPrincipal user, NatureParadise.Api.Social.PresenceTracker presence) =>
        presence.InGameWithin(user.AccountId(), GameIdleMinutes);

    static IResult GameOnly() => ApiErrors.Problem(403, "game_client_required", "Aksi ini hanya bisa dilakukan dari dalam game.");

    public static IEndpointRouteBuilder MapEconomyEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Public ----------
        app.MapGet("/api/catalog", async (GameDbContext db, EconomyService economy, CancellationToken ct) =>
        {
            var settings = await economy.SettingsAsync(ct);
            var items = await db.CatalogItems.AsNoTracking().OrderBy(i => i.Category).ThenBy(i => i.DisplayName).ToListAsync(ct);
            return Results.Ok(new CatalogResponse(settings.CatalogVersion, items.Select(i => ToDto(i, settings)).ToList()));
        }).WithTags("Catalog");

        app.MapGet("/api/economy/settings", async (EconomyService economy, CancellationToken ct) =>
        {
            var s = await economy.SettingsAsync(ct);
            return Results.Ok(new PublicSettingsDto(s.SalesTaxPercent, s.ListingFeePercent, s.MinPricePercent, s.MaxPricePercent,
                s.ListingHours, s.MaxActiveListings, s.StartingGold, s.CatalogVersion));
        }).WithTags("Catalog");

        app.MapGet("/api/treasury", async (GameDbContext db, EconomyService economy, CancellationToken ct) =>
        {
            long balance = await economy.TreasuryBalanceAsync(ct);
            var recent = await db.Ledger.AsNoTracking().Where(l => l.IsTreasury).OrderByDescending(l => l.Id).Take(20)
                .Select(l => new LedgerDto(l.Id, l.Amount, l.BalanceAfter, l.Reason, l.ItemId, l.Quantity, l.Status.ToString(), l.RejectCode, l.Note, l.CreatedAtUtc))
                .ToListAsync(ct);
            return Results.Ok(new { balance, recent });
        }).WithTags("Treasury");

        // ---------- Wallet ----------
        var wallet = app.MapGroup("/api/wallet").RequireAuthorization().WithTags("Wallet");

        wallet.MapGet("/", async (ClaimsPrincipal user, EconomyService economy, CancellationToken ct) =>
            Results.Ok(new BalanceDto(await economy.EnsureWalletAsync(user.AccountId(), ct), await economy.TreasuryBalanceAsync(ct))));

        wallet.MapGet("/history", async (ClaimsPrincipal user, GameDbContext db, EconomyService economy, int? limit, CancellationToken ct) =>
        {
            var id = user.AccountId();
            await economy.EnsureWalletAsync(id, ct); // a new account's starting gold appears in its history
            var rows = await db.Ledger.AsNoTracking().Where(l => l.AccountId == id).OrderByDescending(l => l.Id).Take(Math.Clamp(limit ?? 50, 1, 200))
                .Select(l => new LedgerDto(l.Id, l.Amount, l.BalanceAfter, l.Reason, l.ItemId, l.Quantity, l.Status.ToString(), l.RejectCode, l.Note, l.CreatedAtUtc))
                .ToListAsync(ct);
            return Results.Ok(rows);
        });

        wallet.MapPost("/transactions", async (GameTransactionBatch batch, ClaimsPrincipal user, WalletService service, CancellationToken ct) =>
        {
            if (!user.IsGameClient()) return GameOnly();
            var list = batch.Transactions ?? [];
            if (list.Count > WalletService.MaxBatch) return ApiErrors.Problem(400, "batch_too_large", $"Maksimal {WalletService.MaxBatch} transaksi per kiriman.");
            return Results.Ok(await service.ApplyAsync(user.AccountId(), user.IsAdmin(), list, ct));
        });

        // ---------- Market ----------
        var market = app.MapGroup("/api/market").WithTags("Market");

        market.MapGet("/listings", async (ClaimsPrincipal user, MarketService service, string? itemId, string? category, string? q, string? sort, int? page, CancellationToken ct) =>
            Results.Ok(await service.SearchAsync(user.OptionalAccountId(), itemId, category, q, sort, page ?? 0, ct)));

        market.MapGet("/prices", async (GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var since = now.AddDays(-7);
            var active = await db.Listings.AsNoTracking().Where(l => l.Status == ListingStatus.Active && l.ExpiresAtUtc > now)
                .GroupBy(l => l.ItemId).Select(g => new { ItemId = g.Key, Lowest = g.Min(l => l.UnitPrice), Count = g.Count() }).ToListAsync(ct);
            var trades = await db.Trades.AsNoTracking().Where(t => t.CreatedAtUtc > since)
                .Select(t => new { t.ItemId, t.UnitPrice, t.Quantity, t.Id }).ToListAsync(ct);
            var byItem = trades.GroupBy(t => t.ItemId).ToDictionary(g => g.Key, g => (
                Last: g.OrderByDescending(t => t.Id).First().UnitPrice,
                Avg: (long)Math.Round(g.Sum(t => (double)t.UnitPrice * t.Quantity) / g.Sum(t => t.Quantity)),
                Sold: g.Sum(t => t.Quantity)));
            var ids = active.Select(a => a.ItemId).Union(byItem.Keys);
            return Results.Ok(ids.Select(id =>
            {
                var a = active.FirstOrDefault(x => x.ItemId == id);
                bool traded = byItem.TryGetValue(id, out var t);
                return new MarketPriceDto(id, a?.Lowest, traded ? t.Last : null, traded ? t.Avg : null, a?.Count ?? 0, traded ? t.Sold : 0);
            }).ToList());
        });

        var marketAuth = market.MapGroup("").RequireAuthorization();
        marketAuth.MapGet("/listings/mine", async (ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            Results.Ok(await service.MineAsync(user.AccountId(), ct)));

        marketAuth.MapGet("/sellable", async (ClaimsPrincipal user, MarketService service, NatureParadise.Api.Social.PresenceTracker presence, CancellationToken ct) =>
            Results.Ok(await service.SellableAsync(user.AccountId(), GameRunning(user, presence), ct)));

        marketAuth.MapPost("/listings", async (CreateListingRequest request, ClaimsPrincipal user, MarketService service, NatureParadise.Api.Social.PresenceTracker presence, CancellationToken ct) =>
        {
            // Selling takes items out of the farm save. From the portal that is only safe while the game is closed:
            // an open game still holds the old bag, and its next save would be refused (the player is sent to login).
            if (!user.IsGameClient() && GameRunning(user, presence))
                return ApiErrors.Problem(409, "game_running",
                    $"Game sedang dimainkan dengan akun ini. Jual dari menu Pasar di dalam game, atau keluar dari game dan tunggu {GameIdleMinutes} menit lalu jual dari sini.");
            return (await service.CreateAsync(user.AccountId(), request, ct)).ToHttp(201);
        });

        marketAuth.MapPost("/listings/{id:guid}/buy", async (Guid id, BuyRequest request, ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            (await service.BuyAsync(user.AccountId(), id, request.Quantity, ct)).ToHttp());

        marketAuth.MapPost("/listings/{id:guid}/cancel", async (Guid id, ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            (await service.CancelAsync(user.AccountId(), id, ct)).ToHttp());

        marketAuth.MapGet("/trades/mine", async (ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            Results.Ok(await service.TradesAsync(user.AccountId(), ct)));

        // ---------- Mailbox & farm ----------
        var mailbox = app.MapGroup("/api/mailbox").RequireAuthorization().WithTags("Mailbox");
        mailbox.MapGet("/", async (ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            Results.Ok(await service.MailboxAsync(user.AccountId(), ct)));
        mailbox.MapPost("/{id:guid}/claim", async (Guid id, ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            user.IsGameClient() ? (await service.ClaimAsync(user.AccountId(), id, ct)).ToHttp() : GameOnly());

        app.MapPost("/api/farm/reset", async (ClaimsPrincipal user, MarketService service, CancellationToken ct) =>
            user.IsGameClient() ? (await service.ResetFarmAsync(user.AccountId(), ct)).ToHttp() : GameOnly())
            .RequireAuthorization().WithTags("Farm");

        app.MapCatalogEditing();
        return app;
    }

    public static CatalogItemDto ToDto(CatalogItem i, EconomySettings s)
    {
        bool tradeable = CatalogPricing.IsTradeable(i);
        var (min, max) = tradeable ? CatalogPricing.PriceRange(i, s) : (0, 0);
        return new CatalogItemDto(i.ItemId, i.NameOverride ?? i.DisplayName, i.Category, i.BuyPrice, i.SellPrice, CatalogPricing.StarPrices(i),
            i.MaxStack, tradeable, CatalogPricing.ReferencePrice(i), min, max,
            i.DisplayName, i.NameOverride, i.DescriptionOverride, i.ShopHidden, i.ShopDailyLimit, i.IconVersion);
    }
}
