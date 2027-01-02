using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Portal;

public sealed record ProfileDto(Guid Id, string Username, string Role, DateTime JoinedAtUtc, int ThreadCount, int PostCount, int LikesReceived,
    int FishSpeciesCaught, List<ThreadSummaryDto> RecentThreads);
public sealed record CategoryWriteRequest(string? Slug, string? Name, string? Description, int SortOrder, bool StaffOnlyThreads, bool IsBugReports);

public static class ForumEndpoints
{
    /// <summary>The part of the audit log moderators may see: content moderation, not the economy or accounts.</summary>
    static readonly string[] ModerationActions =
    [
        "thread_moderate", "post_hide", "post_unhide", "post_edit", "post_delete", "report_resolve", "mute", "unmute",
        "article_create", "article_update", "article_delete", "gallery_add", "gallery_delete", "media_delete",
        "category_create", "category_update", "category_delete",
        "status_delete", "comment_delete", "social_report_resolve", "social_hide", "social_unhide",
    ];

    public static IEndpointRouteBuilder MapForumEndpoints(this IEndpointRouteBuilder app)
    {
        var forum = app.MapGroup("/api/forum").WithTags("Forum");

        forum.MapGet("/categories", async (ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            Results.Ok(await service.CategoriesAsync(user.IsStaff(), ct)));

        forum.MapGet("/categories/{slug}/threads", async (string slug, int? page, string? sort, string? q, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.ThreadsAsync(slug, user.IsStaff(), page ?? 0, sort, q, ct)).ToHttp());

        forum.MapGet("/recent", async (int? count, ForumService service, CancellationToken ct) =>
            Results.Ok(await service.RecentAsync(Math.Clamp(count ?? 5, 1, 20), ct)));

        // page=-1 opens the last page (newest replies).
        forum.MapGet("/threads/{id:guid}", async (Guid id, int? page, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.ThreadAsync(id, user, page ?? 0, ct)).ToHttp());

        var write = forum.MapGroup("").RequireAuthorization();
        write.MapPost("/categories/{slug}/threads", async (string slug, NewThreadRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.CreateThreadAsync(slug, request, user, ct)).ToHttp(StatusCodes.Status201Created));
        write.MapPost("/threads/{id:guid}/posts", async (Guid id, PostWriteRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.ReplyAsync(id, request, user, ct)).ToHttp(StatusCodes.Status201Created));
        write.MapPut("/posts/{id:guid}", async (Guid id, PostWriteRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.EditAsync(id, request, user, ct)).ToHttp());
        write.MapDelete("/posts/{id:guid}", async (Guid id, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            NoContent(await service.DeleteAsync(id, user, ct)));
        write.MapPost("/posts/{id:guid}/like", async (Guid id, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.LikeAsync(id, true, user, ct)).ToHttp());
        write.MapDelete("/posts/{id:guid}/like", async (Guid id, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.LikeAsync(id, false, user, ct)).ToHttp());
        write.MapPost("/posts/{id:guid}/report", async (Guid id, ReportRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            NoContent(await service.ReportAsync(id, request, user, ct)));

        // ---------- Staff moderation ----------
        var staff = app.MapGroup("/api/staff/forum").RequireAuthorization(Portal.StaffPolicy).WithTags("Forum moderation");
        staff.MapPost("/threads/{id:guid}", async (Guid id, ThreadModerationRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            (await service.ModerateThreadAsync(id, request, user, ct)).ToHttp());
        staff.MapPost("/posts/{id:guid}/hide", async (Guid id, PostHideRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            NoContent(await service.HidePostAsync(id, request, user, ct)));
        staff.MapGet("/reports", async (bool? open, ForumService service, CancellationToken ct) =>
            Results.Ok(await service.ReportsAsync(open != false, ct)));
        staff.MapPost("/reports/{id:long}/resolve", async (long id, ResolveReportRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            NoContent(await service.ResolveReportAsync(id, request, user, ct)));
        staff.MapPost("/mute/{accountId:guid}", async (Guid accountId, MuteRequest request, ClaimsPrincipal user, ForumService service, CancellationToken ct) =>
            NoContent(await service.MuteAsync(accountId, request, user, ct)));

        app.MapGet("/api/staff/moderation-log", async (GameDbContext db, int? limit, CancellationToken ct) =>
            Results.Ok(await db.AuditLog.AsNoTracking().Where(m => ModerationActions.Contains(m.Action))
                .OrderByDescending(m => m.Id).Take(Math.Clamp(limit ?? 100, 1, 500))
                .Select(m => new ModerationLogDto(m.Id, db.Accounts.Where(a => a.Id == m.ActorId).Select(a => a.Username).FirstOrDefault() ?? "?",
                    m.Action, m.TargetType, m.TargetId, m.Note, m.CreatedAtUtc))
                .ToListAsync(ct)))
            .RequireAuthorization(Portal.StaffPolicy);

        // ---------- Categories (admin) ----------
        var admin = app.MapGroup("/api/admin/forum/categories").RequireAuthorization(AdminEndpoints.Policy);
        admin.MapPost("/", async (CategoryWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var category = new ForumCategory();
            var errors = await ApplyCategoryAsync(category, request, db, ct);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.ForumCategories.Add(category);
            await db.SaveChangesAsync(ct);
            db.Log(user, "category_create", "category", category.Id, category.Name, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.Json(category, statusCode: 201);
        });
        admin.MapPut("/{id:int}", async (int id, CategoryWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var category = await db.ForumCategories.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (category == null) return ApiErrors.Problem(404, "category_missing", "Kategori tidak ditemukan.");
            var errors = await ApplyCategoryAsync(category, request, db, ct);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.Log(user, "category_update", "category", id, category.Name, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.Ok(category);
        });
        admin.MapDelete("/{id:int}", async (int id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.ForumThreads.AnyAsync(t => t.CategoryId == id, ct))
                return ApiErrors.Problem(409, "category_not_empty", "Kategori masih berisi thread. Pindahkan atau sembunyikan dulu.");
            if (await db.ForumCategories.Where(c => c.Id == id).ExecuteDeleteAsync(ct) == 0) return Results.NotFound();
            db.Log(user, "category_delete", "category", id, null, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        // ---------- Profiles ----------
        app.MapGet("/api/profiles/{username}", async (string username, GameDbContext db, ForumService forum, CancellationToken ct) =>
        {
            string normalized = username.Trim().ToUpperInvariant();
            var account = await db.Accounts.AsNoTracking().Where(a => a.NormalizedUsername == normalized)
                .Select(a => new { a.Id, a.Username, a.Role, a.CreatedAtUtc }).SingleOrDefaultAsync(ct);
            if (account == null) return ApiErrors.Problem(404, "profile_missing", "Pemain tidak ditemukan.");

            var recent = await forum.RecentByAuthorAsync(account.Id, ct);
            var fish = await FishEndpoints.CollectionAsync(db, account.Id, ct);
            return Results.Ok(new ProfileDto(account.Id, account.Username, account.Role.ToString(), account.CreatedAtUtc,
                await db.ForumThreads.CountAsync(t => t.AuthorId == account.Id && !t.IsHidden, ct),
                await db.ForumPosts.CountAsync(p => p.AuthorId == account.Id && !p.IsHidden, ct),
                await db.ForumPosts.Where(p => p.AuthorId == account.Id && !p.IsHidden).SumAsync(p => (int?)p.LikeCount, ct) ?? 0,
                fish.Count(f => f.CaughtCount > 0),
                recent));
        });

        return app;
    }

    static IResult NoContent(ServiceResult<bool> result) => result.Succeeded ? Results.NoContent() : result.ToHttp();

    static async Task<Dictionary<string, string[]>> ApplyCategoryAsync(ForumCategory category, CategoryWriteRequest request, GameDbContext db, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        string name = Portal.CleanText(request.Name, false);
        string description = Portal.CleanText(request.Description, false);
        string slug = string.IsNullOrWhiteSpace(request.Slug) ? Portal.Slugify(name) : request.Slug.Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 80) errors["name"] = ["Nama 2–80 karakter."];
        if (description.Length > 300) errors["description"] = ["Deskripsi maksimal 300 karakter."];
        if (slug.Length is < 1 or > 60 || !Portal.SlugPattern().IsMatch(slug)) errors["slug"] = ["Slug hanya huruf kecil, angka dan tanda minus."];
        else if (await db.ForumCategories.AnyAsync(c => c.Slug == slug && c.Id != category.Id, ct)) errors["slug"] = ["Slug sudah dipakai."];
        if (errors.Count > 0) return errors;
        category.Slug = slug;
        category.Name = name;
        category.Description = description;
        category.SortOrder = request.SortOrder;
        category.StaffOnlyThreads = request.StaffOnlyThreads;
        category.IsBugReports = request.IsBugReports;
        return errors;
    }
}
