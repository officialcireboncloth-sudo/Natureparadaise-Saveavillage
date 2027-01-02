using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Admin;

public sealed record StaffMemberDto(Guid Id, string Username, string Email, string Role, bool TwoFactorEnabled, bool IsBanned,
    DateTime CreatedAtUtc, DateTime? LastLoginAtUtc, DateTime? LastStaffActionAtUtc, int FailedStaffLogins7d);
public sealed record AuditEntryDto(long Id, Guid? ActorId, string? Actor, string Action, string TargetType, string TargetId, string? Note,
    string? Before, string? After, string? IpAddress, DateTime CreatedAtUtc);
public sealed record AuditPageDto(List<AuditEntryDto> Entries, long? NextBeforeId);
public sealed record DashboardDto(StatsDto Economy, int OpenForumReports, int NewAccounts24h, int FailedStaffLogins24h,
    int StaffWithoutTwoFactor, List<AuditEntryDto> RecentActions);

/// <summary>Tim Pengurus (staff team), the audit log and the admin dashboard.</summary>
public static class TeamEndpoints
{
    public static IEndpointRouteBuilder MapTeamEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization(AdminEndpoints.Policy).WithTags("Admin team");

        // ---------- Team ----------
        admin.MapGet("/team", async (GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var since = clock.GetUtcNow().UtcDateTime.AddDays(-7);
            var staff = await db.Accounts.AsNoTracking()
                .Where(a => a.Role == AccountRole.Owner || a.Role == AccountRole.Admin || a.Role == AccountRole.Moderator)
                .ToListAsync(ct);
            var ids = staff.Select(a => a.Id).ToList();
            var lastActions = await db.AuditLog.AsNoTracking().Where(l => l.ActorId != null && ids.Contains(l.ActorId.Value))
                .GroupBy(l => l.ActorId).Select(g => new { Id = g.Key, Last = g.Max(l => l.CreatedAtUtc) }).ToListAsync(ct);
            var idStrings = ids.Select(i => i.ToString()).ToList();
            var failed = await db.AuditLog.AsNoTracking().Where(l => l.Action == "staff_login_failed" && l.CreatedAtUtc > since && idStrings.Contains(l.TargetId))
                .GroupBy(l => l.TargetId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
            return Results.Ok(staff
                .OrderBy(a => a.Role switch { AccountRole.Owner => 0, AccountRole.Admin => 1, _ => 2 }).ThenBy(a => a.Username)
                .Select(a => new StaffMemberDto(a.Id, a.Username, a.Email, a.Role.ToString(), a.TwoFactorEnabled, a.IsBanned, a.CreatedAtUtc, a.LastLoginAtUtc,
                    lastActions.FirstOrDefault(l => l.Id == a.Id)?.Last, failed.FirstOrDefault(f => f.Id == a.Id.ToString())?.Count ?? 0)));
        });

        // Owner: any role except Owner. Admin: only Player <-> Moderator.
        admin.MapPost("/accounts/{id:guid}/role", async (Guid id, RoleRequest request, ClaimsPrincipal user, GameDbContext db, AuthService auth, TimeProvider clock, CancellationToken ct) =>
        {
            if (id == user.AccountId()) return ApiErrors.Problem(400, "self_role", "Tidak bisa mengubah peran sendiri.");
            if (!Enum.TryParse<AccountRole>(request.Role, true, out var role) || !Enum.IsDefined(role) || role == AccountRole.Owner)
                return ApiErrors.Validation(new Dictionary<string, string[]> { ["role"] = ["Pilih Player, Moderator atau Admin."] });
            var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (account == null) return ApiErrors.Problem(404, "account_missing", "Akun tidak ditemukan.");
            if (account.Role == AccountRole.Owner) return ApiErrors.Problem(403, "target_is_owner", "Peran Pemilik tidak bisa diubah.");
            if ((role == AccountRole.Admin || account.Role == AccountRole.Admin) && !user.IsOwner())
                return ApiErrors.Problem(403, "owner_only", "Hanya Pemilik yang bisa menambah atau menurunkan Admin.");
            if (account.IsBanned && role != AccountRole.Player) return ApiErrors.Problem(409, "account_banned", "Akun yang diblokir tidak bisa jadi pengurus.");

            var previous = account.Role;
            if (previous == role) return Results.NoContent();
            account.Role = role;
            db.Log(user, "role_change", "account", id, account.Username, clock.GetUtcNow().UtcDateTime,
                new { role = previous.ToString() }, new { role = role.ToString() });
            await db.SaveChangesAsync(ct);
            // Roles travel inside access tokens and staff sessions; end them so nothing lingers.
            await auth.LogoutEverywhereAsync(id, ct);
            return Results.NoContent();
        }).RequireReauth();

        // Lost phone: the Owner resets an admin's or moderator's two-step so they can set it up again.
        admin.MapPost("/accounts/{id:guid}/reset-2fa", async (Guid id, ClaimsPrincipal user, GameDbContext db, TwoFactorService twoFactor, AuthService auth, TimeProvider clock, CancellationToken ct) =>
        {
            if (id == user.AccountId()) return ApiErrors.Problem(400, "self_reset", "Pakai kode cadangan untuk akunmu sendiri.");
            var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (account == null) return ApiErrors.Problem(404, "account_missing", "Akun tidak ditemukan.");
            await twoFactor.DisableAsync(account, ct);
            db.Log(user, "2fa_reset", "account", id, account.Username, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            await auth.LogoutEverywhereAsync(id, ct);
            return Results.NoContent();
        }).RequireAuthorization(AdminEndpoints.OwnerPolicy).RequireReauth();

        // ---------- Audit log (read-only: there is no endpoint that changes or deletes entries) ----------
        admin.MapGet("/audit", async (GameDbContext db, Guid? actorId, string? action, string? targetId, DateTime? fromUtc, DateTime? toUtc, long? beforeId, int? limit, CancellationToken ct) =>
        {
            int take = Math.Clamp(limit ?? 50, 1, 200);
            var query = db.AuditLog.AsNoTracking();
            if (actorId != null) query = query.Where(l => l.ActorId == actorId);
            if (!string.IsNullOrWhiteSpace(action)) query = query.Where(l => l.Action == action.Trim());
            if (!string.IsNullOrWhiteSpace(targetId)) query = query.Where(l => l.TargetId == targetId.Trim());
            if (fromUtc != null) query = query.Where(l => l.CreatedAtUtc >= fromUtc);
            if (toUtc != null) query = query.Where(l => l.CreatedAtUtc < toUtc);
            if (beforeId != null) query = query.Where(l => l.Id < beforeId);
            var rows = await Project(db, query.OrderByDescending(l => l.Id).Take(take + 1)).ToListAsync(ct);
            long? next = rows.Count > take ? rows[take - 1].Id : null;
            return Results.Ok(new AuditPageDto(rows.Take(take).ToList(), next));
        });

        admin.MapGet("/audit/actions", async (GameDbContext db, CancellationToken ct) =>
            Results.Ok(await db.AuditLog.AsNoTracking().Select(l => l.Action).Distinct().OrderBy(a => a).ToListAsync(ct)));

        // ---------- Dashboard ----------
        admin.MapGet("/dashboard", async (GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var since = clock.GetUtcNow().UtcDateTime.AddHours(-24);
            var trades = db.Trades.Where(t => t.CreatedAtUtc > since);
            var economy = new StatsDto(
                await db.Accounts.CountAsync(ct),
                await db.Accounts.CountAsync(a => a.LastLoginAtUtc > since, ct),
                await db.Wallets.SumAsync(w => (long?)w.Balance, ct) ?? 0,
                await db.Treasury.Select(t => t.Balance).SingleAsync(ct),
                await db.Listings.CountAsync(l => l.Status == ListingStatus.Active, ct),
                await trades.CountAsync(ct),
                await trades.SumAsync(t => (long?)t.Total, ct) ?? 0,
                await trades.SumAsync(t => (long?)t.Tax, ct) ?? 0,
                await db.Flags.CountAsync(f => f.ResolvedAtUtc == null, ct),
                await db.Ledger.CountAsync(l => l.Status == LedgerStatus.Rejected && l.CreatedAtUtc > since, ct));
            var recent = await Project(db, db.AuditLog.AsNoTracking().OrderByDescending(l => l.Id).Take(10)).ToListAsync(ct);
            return Results.Ok(new DashboardDto(economy,
                await db.ForumReports.CountAsync(r => r.ResolvedAtUtc == null, ct),
                await db.Accounts.CountAsync(a => a.CreatedAtUtc > since, ct),
                await db.AuditLog.CountAsync(l => l.Action == "staff_login_failed" && l.CreatedAtUtc > since, ct),
                await db.Accounts.CountAsync(a => (a.Role == AccountRole.Owner || a.Role == AccountRole.Admin) && !a.TwoFactorEnabled, ct),
                recent));
        });

        return app;
    }

    static IQueryable<AuditEntryDto> Project(GameDbContext db, IQueryable<AuditLog> query) =>
        query.Select(l => new AuditEntryDto(l.Id, l.ActorId, db.Accounts.Where(a => a.Id == l.ActorId).Select(a => a.Username).FirstOrDefault(),
            l.Action, l.TargetType, l.TargetId, l.Note, l.Before, l.After, l.IpAddress, l.CreatedAtUtc));
}
