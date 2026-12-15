using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Portal;

public sealed record ReleaseDto(Guid Id, string Version, string Platform, string DownloadUrl, long SizeBytes, string? Sha256, string Notes, bool Published, DateTime CreatedAtUtc);
public sealed record ReleaseWriteRequest(string? Version, string? Platform, string? DownloadUrl, long SizeBytes, string? Sha256, string? Notes, bool Published);
public sealed record VersionCheckDto(string? MinimumVersion, string? LatestVersion, bool UpdateRequired, bool UpdateAvailable, string? DownloadUrl);
public sealed record PortalStatsDto(int Residents, int ActiveToday, int TradesToday, long Treasury, int ForumThreads, int ForumPosts, string? LatestVersion);
public sealed record RoleRequest(string? Role);

public static partial class SiteEndpoints
{
    [GeneratedRegex(@"^\d+(\.\d+){0,3}([-+][0-9A-Za-z.\-]+)?$")]
    private static partial Regex VersionPattern();

    [GeneratedRegex("^[0-9a-fA-F]{64}$")]
    private static partial Regex Sha256Pattern();

    public static IEndpointRouteBuilder MapSiteEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Landing page ----------
        app.MapGet("/api/portal/stats", async (GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var since = clock.GetUtcNow().UtcDateTime.AddHours(-24);
            var latest = await Published(db, "windows").Select(r => r.Version).FirstOrDefaultAsync(ct);
            return Results.Ok(new PortalStatsDto(
                await db.Accounts.CountAsync(a => !a.IsBanned, ct),
                await db.Accounts.CountAsync(a => a.LastLoginAtUtc > since, ct),
                await db.Trades.CountAsync(t => t.CreatedAtUtc > since, ct),
                await db.Treasury.Select(t => t.Balance).SingleOrDefaultAsync(ct),
                await db.ForumThreads.CountAsync(t => !t.IsHidden, ct),
                await db.ForumPosts.CountAsync(p => !p.IsHidden, ct),
                latest));
        });

        // ---------- Downloads ----------
        app.MapGet("/api/releases", async (GameDbContext db, string? platform, CancellationToken ct) =>
            Results.Ok(await Dtos(Published(db, platform ?? "windows").Take(20)).ToListAsync(ct)));

        app.MapGet("/api/releases/latest", async (GameDbContext db, string? platform, CancellationToken ct) =>
        {
            var latest = await Dtos(Published(db, platform ?? "windows")).FirstOrDefaultAsync(ct);
            return latest == null ? ApiErrors.Problem(404, "no_release", "Belum ada versi game yang bisa diunduh.") : Results.Ok(latest);
        });

        // The game calls this before login; an outdated client is asked to update.
        app.MapGet("/api/game/version-check", async (GameDbContext db, string? version, string? platform, CancellationToken ct) =>
        {
            var settings = await db.PortalSettingsAsync(ct);
            var latest = await Published(db, platform ?? "windows").Select(r => new { r.Version, r.DownloadUrl }).FirstOrDefaultAsync(ct);
            string? minimum = string.IsNullOrWhiteSpace(settings.MinGameVersion) ? null : settings.MinGameVersion;
            bool required = minimum != null && Compare(version, minimum) < 0;
            bool available = latest != null && Compare(version, latest.Version) < 0;
            return Results.Ok(new VersionCheckDto(minimum, latest?.Version, required, available, latest?.DownloadUrl));
        });

        var admin = app.MapGroup("/api/admin").RequireAuthorization(AdminEndpoints.Policy);

        admin.MapGet("/releases", async (GameDbContext db, CancellationToken ct) =>
            Results.Ok(await Dtos(db.Releases.AsNoTracking().OrderByDescending(r => r.CreatedAtUtc)).ToListAsync(ct)));

        admin.MapPost("/releases", async (ReleaseWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var release = new GameRelease { CreatedAtUtc = clock.GetUtcNow().UtcDateTime };
            var errors = Apply(release, request);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.Releases.Add(release);
            db.Log(user, "release_create", "release", release.Id, release.Version, release.CreatedAtUtc);
            await db.SaveChangesAsync(ct);
            return Results.Json(ToDto(release), statusCode: 201);
        });

        admin.MapPut("/releases/{id:guid}", async (Guid id, ReleaseWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var release = await db.Releases.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (release == null) return ApiErrors.Problem(404, "release_missing", "Versi tidak ditemukan.");
            var errors = Apply(release, request);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.Log(user, "release_update", "release", id, release.Version, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.Ok(ToDto(release));
        });

        admin.MapDelete("/releases/{id:guid}", async (Guid id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Releases.Where(r => r.Id == id).ExecuteDeleteAsync(ct) == 0) return Results.NotFound();
            db.Log(user, "release_delete", "release", id, null, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireReauth();

        // ---------- Portal settings ----------
        admin.MapGet("/portal-settings", async (GameDbContext db, CancellationToken ct) => Results.Ok(await db.PortalSettingsAsync(ct)));

        admin.MapPut("/portal-settings", async (PortalSettings update, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            string min = update.MinGameVersion?.Trim() ?? "";
            if (min.Length > 0 && !VersionPattern().IsMatch(min)) errors["minGameVersion"] = ["Format versi seperti 1.0.2, atau kosongkan."];
            if (update.ForumMinAccountAgeHours is < 0 or > 24 * 30) errors["forumMinAccountAgeHours"] = ["0–720 jam."];
            if (update.ThreadCooldownSeconds is < 0 or > 3600) errors["threadCooldownSeconds"] = ["0–3600 detik."];
            if (update.ReplyCooldownSeconds is < 0 or > 3600) errors["replyCooldownSeconds"] = ["0–3600 detik."];
            if (errors.Count > 0) return ApiErrors.Validation(errors);

            var settings = await db.PortalSettings.SingleOrDefaultAsync(ct);
            if (settings == null) db.PortalSettings.Add(settings = new PortalSettings());
            settings.MinGameVersion = min;
            settings.ForumMinAccountAgeHours = update.ForumMinAccountAgeHours;
            settings.ThreadCooldownSeconds = update.ThreadCooldownSeconds;
            settings.ReplyCooldownSeconds = update.ReplyCooldownSeconds;
            db.Log(user, "portal_settings", "settings", 1, $"min versi {(min.Length == 0 ? "-" : min)}", clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.Ok(settings);
        });

        return app;
    }

    static IQueryable<GameRelease> Published(GameDbContext db, string platform) =>
        db.Releases.AsNoTracking().Where(r => r.Published && r.Platform == platform).OrderByDescending(r => r.CreatedAtUtc);

    static IQueryable<ReleaseDto> Dtos(IQueryable<GameRelease> query) =>
        query.Select(r => new ReleaseDto(r.Id, r.Version, r.Platform, r.DownloadUrl, r.SizeBytes, r.Sha256, r.Notes, r.Published, r.CreatedAtUtc));

    static ReleaseDto ToDto(GameRelease r) => new(r.Id, r.Version, r.Platform, r.DownloadUrl, r.SizeBytes, r.Sha256, r.Notes, r.Published, r.CreatedAtUtc);

    static Dictionary<string, string[]> Apply(GameRelease release, ReleaseWriteRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        string version = request.Version?.Trim() ?? "";
        string platform = (request.Platform ?? "windows").Trim().ToLowerInvariant();
        string url = request.DownloadUrl?.Trim() ?? "";
        string? sha = string.IsNullOrWhiteSpace(request.Sha256) ? null : request.Sha256.Trim().ToLowerInvariant();
        string notes = Portal.CleanText(request.Notes, true);

        if (!VersionPattern().IsMatch(version) || version.Length > 30) errors["version"] = ["Format versi seperti 1.0.2."];
        if (platform is not ("windows" or "android" or "mac" or "linux")) errors["platform"] = ["windows, android, mac atau linux."];
        // Only https links: the download page must never send players to an unencrypted file.
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || url.Length > 500) errors["downloadUrl"] = ["Link https lengkap, mis. https://itch.io/..."];
        if (request.SizeBytes < 0) errors["sizeBytes"] = ["Tidak boleh negatif."];
        if (sha != null && !Sha256Pattern().IsMatch(sha)) errors["sha256"] = ["64 karakter heksadesimal, atau kosongkan."];
        if (notes.Length > 4000) errors["notes"] = ["Maksimal 4.000 karakter."];
        if (errors.Count > 0) return errors;

        release.Version = version;
        release.Platform = platform;
        release.DownloadUrl = url;
        release.SizeBytes = request.SizeBytes;
        release.Sha256 = sha;
        release.Notes = notes;
        release.Published = request.Published;
        return errors;
    }

    /// <summary>Compares dotted versions numerically ("1.0.10" &gt; "1.0.9"); a missing version counts as oldest.</summary>
    public static int Compare(string? left, string? right)
    {
        static int[] Parts(string? v) => (v ?? "").Split(['-', '+'])[0].Split('.')
            .Select(p => int.TryParse(p, out int n) ? n : 0).ToArray();
        if (string.IsNullOrWhiteSpace(left)) return string.IsNullOrWhiteSpace(right) ? 0 : -1;
        int[] a = Parts(left), b = Parts(right);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int x = i < a.Length ? a[i] : 0, y = i < b.Length ? b[i] : 0;
            if (x != y) return x.CompareTo(y);
        }
        return 0;
    }
}
