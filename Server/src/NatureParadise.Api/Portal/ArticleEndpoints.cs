using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Portal;

public sealed record ArticleSummaryDto(Guid Id, string Kind, string Slug, string Title, string Summary, string? CoverUrl, int SortOrder,
    bool Published, DateTime? PublishedAtUtc, DateTime UpdatedAtUtc, string AuthorName);
public sealed record ArticleDto(Guid Id, string Kind, string Slug, string Title, string Summary, string Body, string? CoverUrl, Guid? CoverMediaId,
    int SortOrder, bool Published, DateTime? PublishedAtUtc, DateTime UpdatedAtUtc, string AuthorName);
public sealed record ArticleWriteRequest(string? Kind, string? Slug, string? Title, string? Summary, string? Body, Guid? CoverMediaId, int SortOrder, bool Published);
public sealed record ArticlePage(int Total, int Page, int PageSize, List<ArticleSummaryDto> Items);
public sealed record GalleryDto(long Id, Guid MediaId, string Url, string Caption, int SortOrder);
public sealed record GalleryWriteRequest(Guid MediaId, string? Caption, int SortOrder);

/// <summary>Kabar Desa (news), Panduan Pemula (guides), Kenali Game (features) and the screenshot gallery.</summary>
public static class ArticleEndpoints
{
    const int PageSize = 12;
    public const int MaxBodyLength = 50_000;

    public static IEndpointRouteBuilder MapArticleEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Public ----------
        app.MapGet("/api/articles", async (GameDbContext db, string? kind, int? page, CancellationToken ct) =>
        {
            if (!TryKind(kind ?? "news", out var parsed)) return ApiErrors.Problem(400, "invalid_kind", "Jenis artikel: news, guide atau feature.");
            var query = db.Articles.AsNoTracking().Where(a => a.Kind == parsed && a.Published);
            query = parsed == ArticleKind.News
                ? query.OrderByDescending(a => a.PublishedAtUtc)
                : query.OrderBy(a => a.SortOrder).ThenBy(a => a.PublishedAtUtc);
            int p = Math.Max(0, page ?? 0);
            int total = await query.CountAsync(ct);
            var rows = await Summaries(db, query.Skip(p * PageSize).Take(PageSize)).ToListAsync(ct);
            return Results.Ok(new ArticlePage(total, p, PageSize, rows));
        });

        app.MapGet("/api/articles/{slug}", async (string slug, ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
        {
            bool staff = user.IsStaff();
            var article = await Details(db, db.Articles.AsNoTracking().Where(a => a.Slug == slug && (a.Published || staff))).SingleOrDefaultAsync(ct);
            return article == null ? ApiErrors.Problem(404, "article_missing", "Artikel tidak ditemukan.") : Results.Ok(article);
        });

        app.MapGet("/api/gallery", async (GameDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Gallery.AsNoTracking().OrderBy(g => g.SortOrder).ThenBy(g => g.Id)
                .Select(g => new GalleryDto(g.Id, g.MediaId, Portal.MediaUrl(g.MediaId), g.Caption, g.SortOrder)).ToListAsync(ct)));

        // ---------- Staff ----------
        var staff = app.MapGroup("/api/staff").RequireAuthorization(Portal.StaffPolicy);

        staff.MapGet("/articles", async (GameDbContext db, string? kind, CancellationToken ct) =>
        {
            var query = db.Articles.AsNoTracking();
            if (kind != null)
            {
                if (!TryKind(kind, out var parsed)) return ApiErrors.Problem(400, "invalid_kind", "Jenis artikel: news, guide atau feature.");
                query = query.Where(a => a.Kind == parsed);
            }
            return Results.Ok(await Summaries(db, query.OrderBy(a => a.Kind).ThenByDescending(a => a.UpdatedAtUtc)).Take(500).ToListAsync(ct));
        });

        staff.MapGet("/articles/{id:guid}", async (Guid id, GameDbContext db, CancellationToken ct) =>
        {
            var article = await Details(db, db.Articles.AsNoTracking().Where(a => a.Id == id)).SingleOrDefaultAsync(ct);
            return article == null ? ApiErrors.Problem(404, "article_missing", "Artikel tidak ditemukan.") : Results.Ok(article);
        });

        staff.MapPost("/articles", async (ArticleWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var article = new Article { AuthorId = user.AccountId(), CreatedAtUtc = now };
            var errors = await ApplyAsync(article, request, db, now, ct);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.Articles.Add(article);
            db.Log(user, "article_create", "article", article.Id, article.Title, now);
            await db.SaveChangesAsync(ct);
            return Results.Json(await Details(db, db.Articles.AsNoTracking().Where(a => a.Id == article.Id)).SingleAsync(ct), statusCode: 201);
        });

        staff.MapPut("/articles/{id:guid}", async (Guid id, ArticleWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (article == null) return ApiErrors.Problem(404, "article_missing", "Artikel tidak ditemukan.");
            var now = clock.GetUtcNow().UtcDateTime;
            var errors = await ApplyAsync(article, request, db, now, ct);
            if (errors.Count > 0) return ApiErrors.Validation(errors);
            db.Log(user, "article_update", "article", article.Id, article.Title, now);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await Details(db, db.Articles.AsNoTracking().Where(a => a.Id == id)).SingleAsync(ct));
        });

        staff.MapDelete("/articles/{id:guid}", async (Guid id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var article = await db.Articles.SingleOrDefaultAsync(a => a.Id == id, ct);
            if (article == null) return ApiErrors.Problem(404, "article_missing", "Artikel tidak ditemukan.");
            db.Articles.Remove(article);
            db.Log(user, "article_delete", "article", id, article.Title, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        staff.MapPost("/gallery", async (GalleryWriteRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (!await db.Media.AnyAsync(m => m.Id == request.MediaId, ct)) return ApiErrors.Problem(400, "media_missing", "Gambar tidak ditemukan. Unggah dulu.");
            var now = clock.GetUtcNow().UtcDateTime;
            var image = new GalleryImage { MediaId = request.MediaId, Caption = Caption(request.Caption), SortOrder = request.SortOrder, CreatedAtUtc = now };
            db.Gallery.Add(image);
            await db.SaveChangesAsync(ct);
            db.Log(user, "gallery_add", "gallery", image.Id, image.Caption, now);
            await db.SaveChangesAsync(ct);
            return Results.Json(new GalleryDto(image.Id, image.MediaId, Portal.MediaUrl(image.MediaId), image.Caption, image.SortOrder), statusCode: 201);
        });

        staff.MapPut("/gallery/{id:long}", async (long id, GalleryWriteRequest request, GameDbContext db, CancellationToken ct) =>
        {
            int updated = await db.Gallery.Where(g => g.Id == id).ExecuteUpdateAsync(s => s
                .SetProperty(g => g.Caption, Caption(request.Caption)).SetProperty(g => g.SortOrder, request.SortOrder), ct);
            return updated == 0 ? Results.NotFound() : Results.NoContent();
        });

        staff.MapDelete("/gallery/{id:long}", async (long id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Gallery.Where(g => g.Id == id).ExecuteDeleteAsync(ct) == 0) return Results.NotFound();
            db.Log(user, "gallery_delete", "gallery", id, null, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    static string Caption(string? value)
    {
        string text = Portal.CleanText(value, false);
        return text.Length > 200 ? text[..200] : text;
    }

    static async Task<Dictionary<string, string[]>> ApplyAsync(Article article, ArticleWriteRequest request, GameDbContext db, DateTime now, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        string title = Portal.CleanText(request.Title, false);
        string summary = Portal.CleanText(request.Summary, false);
        string body = Portal.CleanText(request.Body, true);
        string slug = string.IsNullOrWhiteSpace(request.Slug) ? Portal.Slugify(title) : request.Slug.Trim().ToLowerInvariant();

        if (!TryKind(request.Kind, out var kind)) errors["kind"] = ["Pilih jenis: news, guide atau feature."];
        if (title.Length is < 3 or > 150) errors["title"] = ["Judul 3–150 karakter."];
        if (summary.Length > 400) errors["summary"] = ["Ringkasan maksimal 400 karakter."];
        if (body.Length is < 1 or > MaxBodyLength) errors["body"] = [$"Isi 1–{MaxBodyLength:N0} karakter."];
        if (slug.Length is < 1 or > 100 || !Portal.SlugPattern().IsMatch(slug)) errors["slug"] = ["Slug hanya huruf kecil, angka dan tanda minus, mis. panen-raya."];
        else if (await db.Articles.AnyAsync(a => a.Slug == slug && a.Id != article.Id, ct)) errors["slug"] = ["Slug sudah dipakai artikel lain."];
        if (request.CoverMediaId != null && !await db.Media.AnyAsync(m => m.Id == request.CoverMediaId, ct)) errors["coverMediaId"] = ["Gambar sampul tidak ditemukan."];
        if (errors.Count > 0) return errors;

        article.Kind = kind;
        article.Slug = slug;
        article.Title = title;
        article.Summary = summary;
        article.Body = body;
        article.CoverMediaId = request.CoverMediaId;
        article.SortOrder = request.SortOrder;
        if (request.Published && !article.Published) article.PublishedAtUtc = now;
        article.Published = request.Published;
        article.UpdatedAtUtc = now;
        return errors;
    }

    static bool TryKind(string? value, out ArticleKind kind)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "news": kind = ArticleKind.News; return true;
            case "guide": kind = ArticleKind.Guide; return true;
            case "feature": kind = ArticleKind.Feature; return true;
            default: kind = default; return false;
        }
    }

    public static string KindName(ArticleKind kind) => kind switch { ArticleKind.Guide => "guide", ArticleKind.Feature => "feature", _ => "news" };

    static IQueryable<ArticleSummaryDto> Summaries(GameDbContext db, IQueryable<Article> query) =>
        query.Select(a => new ArticleSummaryDto(a.Id,
            a.Kind == ArticleKind.Guide ? "guide" : a.Kind == ArticleKind.Feature ? "feature" : "news",
            a.Slug, a.Title, a.Summary,
            a.CoverMediaId == null ? null : "/api/media/" + a.CoverMediaId,
            a.SortOrder, a.Published, a.PublishedAtUtc, a.UpdatedAtUtc,
            db.Accounts.Where(x => x.Id == a.AuthorId).Select(x => x.Username).FirstOrDefault() ?? "Tim Desa"));

    static IQueryable<ArticleDto> Details(GameDbContext db, IQueryable<Article> query) =>
        query.Select(a => new ArticleDto(a.Id,
            a.Kind == ArticleKind.Guide ? "guide" : a.Kind == ArticleKind.Feature ? "feature" : "news",
            a.Slug, a.Title, a.Summary, a.Body,
            a.CoverMediaId == null ? null : "/api/media/" + a.CoverMediaId, a.CoverMediaId,
            a.SortOrder, a.Published, a.PublishedAtUtc, a.UpdatedAtUtc,
            db.Accounts.Where(x => x.Id == a.AuthorId).Select(x => x.Username).FirstOrDefault() ?? "Tim Desa"));
}
