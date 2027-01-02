using System.Buffers.Binary;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Economy;

public static class CatalogLimits
{
    public const int NameLength = 60;
    public const int DescriptionLength = 500;
    public const int MaxDailyLimit = 9999;
    public const int IconMaxBytes = 300 * 1024;
    public const int IconMinSide = 16;
    public const int IconMaxSide = 512;
}

/// <summary>Empty name/description = use the game's own; ShopDailyLimit 0 = no limit.</summary>
public sealed record CatalogDetailsUpdate(string? Name, string? Description, bool ShopHidden, int ShopDailyLimit);

/// <summary>What the signed-in player bought from the shops today (WIB), for items with a daily limit.</summary>
public sealed record ShopTodayDto(string Day, List<ShopTodayItem> Items);
public sealed record ShopTodayItem(string ItemId, int Quantity);

/// <summary>
/// Admin edits that reach the game: name, description, icon and shop rules per item.
/// Every change raises the catalog version, which the game checks to download the new catalog.
/// </summary>
public static class CatalogEditing
{
    static readonly TimeSpan Wib = TimeSpan.FromHours(7);

    /// <summary>Start of today in WIB, as UTC: daily shop limits reset at midnight in Indonesia.</summary>
    public static DateTime WibDayStartUtc(DateTime utcNow) => utcNow.Add(Wib).Date - Wib;

    public static IEndpointRouteBuilder MapCatalogEditing(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin/catalog").RequireAuthorization(AdminEndpoints.Policy).WithTags("Admin");

        admin.MapPut("/{itemId}/details", async (string itemId, CatalogDetailsUpdate update, ClaimsPrincipal user, GameDbContext db,
            EconomyService economy, TimeProvider clock, CancellationToken ct) =>
        {
            string? name = Clean(update.Name), description = Clean(update.Description);
            var errors = new Dictionary<string, string[]>();
            if (name?.Length > CatalogLimits.NameLength) errors["name"] = [$"Nama maksimal {CatalogLimits.NameLength} karakter."];
            if (description?.Length > CatalogLimits.DescriptionLength) errors["description"] = [$"Deskripsi maksimal {CatalogLimits.DescriptionLength} karakter."];
            if (update.ShopDailyLimit is < 0 or > CatalogLimits.MaxDailyLimit) errors["shopDailyLimit"] = [$"Batas harian 0–{CatalogLimits.MaxDailyLimit} (0 = tanpa batas)."];
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var item = await db.CatalogItems.SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (item == null) return ApiErrors.Problem(404, "item_unknown", "Item tidak ditemukan.");
            var before = new { item.NameOverride, item.DescriptionOverride, item.ShopHidden, item.ShopDailyLimit };
            // The sheet's own name is not an override; storing it would freeze it against later imports.
            item.NameOverride = name == item.DisplayName ? null : name;
            item.DescriptionOverride = description;
            item.ShopHidden = update.ShopHidden;
            item.ShopDailyLimit = update.ShopDailyLimit;
            item.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            db.Log(user, "catalog_details", "item", item.ItemId, item.DisplayName, item.UpdatedAtUtc,
                before, new { item.NameOverride, item.DescriptionOverride, item.ShopHidden, item.ShopDailyLimit });
            await db.SaveChangesAsync(ct);
            await BumpVersionAsync(db, ct);
            return Results.Ok(EconomyEndpoints.ToDto(item, await economy.SettingsAsync(ct)));
        });

        admin.MapPut("/{itemId}/icon", async (string itemId, HttpRequest request, ClaimsPrincipal user, GameDbContext db,
            EconomyService economy, TimeProvider clock, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return ApiErrors.Problem(400, "icon_missing", "Kirim gambar ikon sebagai file.");
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("icon");
            if (file == null || file.Length == 0) return ApiErrors.Problem(400, "icon_missing", "Pilih gambar ikon.");
            if (file.Length > CatalogLimits.IconMaxBytes) return ApiErrors.Problem(400, "icon_too_large", $"Ikon maksimal {CatalogLimits.IconMaxBytes / 1024} KB.");
            byte[] png;
            using (var stream = new MemoryStream())
            {
                await file.CopyToAsync(stream, ct);
                png = stream.ToArray();
            }
            if (PngSize(png) is not var (width, height))
                return ApiErrors.Problem(400, "icon_not_png", "Ikon harus berupa gambar PNG.");
            if (width < CatalogLimits.IconMinSide || height < CatalogLimits.IconMinSide || width > CatalogLimits.IconMaxSide || height > CatalogLimits.IconMaxSide)
                return ApiErrors.Problem(400, "icon_size", $"Ukuran ikon harus {CatalogLimits.IconMinSide}–{CatalogLimits.IconMaxSide} piksel.");

            var item = await db.CatalogItems.SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (item == null) return ApiErrors.Problem(404, "item_unknown", "Item tidak ditemukan.");
            var now = clock.GetUtcNow().UtcDateTime;
            // A version that is never reused, so neither browsers nor the game show a cached older picture.
            int version = await db.EconomySettings.Select(s => s.CatalogVersion).SingleAsync(ct) + 1;
            var icon = await db.CatalogIcons.SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (icon == null) db.CatalogIcons.Add(icon = new CatalogIcon { ItemId = itemId });
            icon.Png = png;
            icon.Version = version;
            icon.UpdatedAtUtc = now;
            int previous = item.IconVersion;
            item.IconVersion = version;
            item.UpdatedAtUtc = now;
            db.Log(user, "catalog_icon", "item", item.ItemId, item.DisplayName, now,
                new { IconVersion = previous }, new { IconVersion = version, Size = $"{width}x{height}", Bytes = png.Length });
            await db.SaveChangesAsync(ct);
            await BumpVersionAsync(db, ct);
            return Results.Ok(EconomyEndpoints.ToDto(item, await economy.SettingsAsync(ct)));
        });

        admin.MapDelete("/{itemId}/icon", async (string itemId, ClaimsPrincipal user, GameDbContext db, EconomyService economy,
            TimeProvider clock, CancellationToken ct) =>
        {
            var item = await db.CatalogItems.SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (item == null) return ApiErrors.Problem(404, "item_unknown", "Item tidak ditemukan.");
            if (item.IconVersion == 0) return Results.Ok(EconomyEndpoints.ToDto(item, await economy.SettingsAsync(ct)));
            int previous = item.IconVersion;
            await db.CatalogIcons.Where(i => i.ItemId == itemId).ExecuteDeleteAsync(ct);
            item.IconVersion = 0;
            item.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
            db.Log(user, "catalog_icon", "item", item.ItemId, item.DisplayName, item.UpdatedAtUtc,
                new { IconVersion = previous }, new { IconVersion = 0 });
            await db.SaveChangesAsync(ct);
            await BumpVersionAsync(db, ct);
            return Results.Ok(EconomyEndpoints.ToDto(item, await economy.SettingsAsync(ct)));
        });

        // Public: the game and the website load uploaded icons from here (?v= the icon version).
        app.MapGet("/api/catalog/{itemId}/icon", async (string itemId, HttpContext http, GameDbContext db, CancellationToken ct) =>
        {
            var icon = await db.CatalogIcons.AsNoTracking().SingleOrDefaultAsync(i => i.ItemId == itemId, ct);
            if (icon == null) return ApiErrors.Problem(404, "icon_unknown", "Item ini memakai ikon bawaan game.");
            // Each upload gets a new version in the URL, so a versioned URL never changes.
            http.Response.Headers.CacheControl = http.Request.Query["v"] == icon.Version.ToString()
                ? "public, max-age=31536000, immutable" : "no-cache";
            return Results.File(icon.Png, "image/png");
        }).WithTags("Catalog");

        app.MapGet("/api/wallet/shop-today", async (ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var dayStart = WibDayStartUtc(now);
            var id = user.AccountId();
            var limited = db.CatalogItems.Where(i => i.ShopDailyLimit > 0).Select(i => i.ItemId);
            var bought = await db.Ledger.AsNoTracking()
                .Where(l => l.AccountId == id && l.Reason == Reasons.ShopBuy && l.Status == LedgerStatus.Accepted && l.CreatedAtUtc >= dayStart
                            && l.ItemId != null && limited.Contains(l.ItemId))
                .GroupBy(l => l.ItemId!).Select(g => new ShopTodayItem(g.Key, g.Sum(l => l.Quantity)))
                .ToListAsync(ct);
            return Results.Ok(new ShopTodayDto(now.Add(Wib).ToString("yyyy-MM-dd"), bought));
        }).RequireAuthorization().WithTags("Wallet");

        return app;
    }

    /// <summary>Rejects shop purchases the admin has taken off sale or that go past the item's daily limit.</summary>
    public static async Task<(string Code, string Message)?> CheckShopRulesAsync(GameDbContext db, Guid accountId, CatalogItem item, int quantity,
        DateTime utcNow, CancellationToken ct)
    {
        if (item.ShopHidden) return ("not_for_sale", $"{item.NameOverride ?? item.DisplayName} sedang tidak dijual di toko.");
        if (item.ShopDailyLimit <= 0) return null;
        var dayStart = WibDayStartUtc(utcNow);
        int already = await db.Ledger
            .Where(l => l.AccountId == accountId && l.Reason == Reasons.ShopBuy && l.Status == LedgerStatus.Accepted
                        && l.ItemId == item.ItemId && l.CreatedAtUtc >= dayStart)
            .SumAsync(l => (int?)l.Quantity, ct) ?? 0;
        if (already + quantity > item.ShopDailyLimit)
            return ("daily_limit", $"Batas beli {item.NameOverride ?? item.DisplayName} hari ini {item.ShopDailyLimit} (sudah {already}).");
        return null;
    }

    static Task BumpVersionAsync(GameDbContext db, CancellationToken ct) =>
        db.EconomySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogVersion, x => x.CatalogVersion + 1), ct);

    static string? Clean(string? value)
    {
        string trimmed = (value ?? "").Trim().Replace("\r\n", "\n");
        return trimmed.Length == 0 ? null : trimmed;
    }

    /// <summary>Width and height from a PNG header, or null when the bytes are not a PNG.</summary>
    static (int Width, int Height)? PngSize(byte[] data)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (data.Length < 24 || !data.AsSpan(0, 8).SequenceEqual(signature) || !data.AsSpan(12, 4).SequenceEqual("IHDR"u8)) return null;
        return (BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20, 4)));
    }
}
