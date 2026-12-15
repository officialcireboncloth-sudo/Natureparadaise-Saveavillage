using System.Security.Cryptography;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Portal;

public sealed record MediaDto(Guid Id, string Url, string ContentType, int SizeBytes, string? OriginalName, DateTime CreatedAtUtc);

/// <summary>Image uploads for articles and the gallery. Staff only; files are checked by their content, not their name.</summary>
public static class MediaEndpoints
{
    public const int MaxBytes = 2 * 1024 * 1024;

    public static IEndpointRouteBuilder MapMediaEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/media/{id:guid}", async (Guid id, GameDbContext db, HttpContext http, CancellationToken ct) =>
        {
            var media = await db.Media.AsNoTracking().Where(m => m.Id == id).Select(m => new { m.ContentType, m.Data, m.Sha256 }).SingleOrDefaultAsync(ct);
            if (media == null) return Results.NotFound();
            // Content never changes for an id, so browsers may cache it for a long time.
            http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'";
            return Results.File(media.Data, media.ContentType, entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{media.Sha256}\""));
        });

        var staff = app.MapGroup("/api/staff/media").RequireAuthorization(Portal.StaffPolicy);

        staff.MapGet("/", async (GameDbContext db, CancellationToken ct) =>
            // Players' stream photos live with their statuses and are not staff media.
            Results.Ok(await db.Media.AsNoTracking().Where(m => !db.StatusPosts.Any(s => s.ImageMediaId == m.Id))
                .OrderByDescending(m => m.CreatedAtUtc).Take(100)
                .Select(m => new MediaDto(m.Id, Portal.MediaUrl(m.Id), m.ContentType, m.SizeBytes, m.OriginalName, m.CreatedAtUtc))
                .ToListAsync(ct)));

        staff.MapPost("/", async (HttpRequest request, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return ApiErrors.Problem(400, "file_missing", "Kirim gambar sebagai form dengan field 'file'.");
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file == null || file.Length == 0) return ApiErrors.Problem(400, "file_missing", "Pilih gambar terlebih dahulu.");
            if (file.Length > MaxBytes) return ApiErrors.Problem(413, "file_too_large", "Gambar maksimal 2 MB.");

            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer, ct);
            byte[] data = buffer.ToArray();
            string? type = DetectImageType(data);
            if (type == null) return ApiErrors.Problem(415, "file_type", "Hanya gambar PNG, JPG atau WebP.");

            var media = new MediaAsset
            {
                UploaderId = user.AccountId(), ContentType = type, Data = data, SizeBytes = data.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(data)),
                OriginalName = Portal.CleanText(Path.GetFileName(file.FileName), false) is { Length: > 0 } name ? name[..Math.Min(200, name.Length)] : null,
                CreatedAtUtc = clock.GetUtcNow().UtcDateTime,
            };
            db.Media.Add(media);
            await db.SaveChangesAsync(ct);
            return Results.Json(new MediaDto(media.Id, Portal.MediaUrl(media.Id), media.ContentType, media.SizeBytes, media.OriginalName, media.CreatedAtUtc), statusCode: 201);
        }).DisableAntiforgery();

        staff.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            if (await db.Articles.AnyAsync(a => a.CoverMediaId == id, ct))
                return ApiErrors.Problem(409, "media_in_use", "Gambar masih dipakai sebagai sampul artikel.");
            int deleted = await db.Media.Where(m => m.Id == id).ExecuteDeleteAsync(ct);
            if (deleted == 0) return Results.NotFound();
            db.Log(user, "media_delete", "media", id, null, clock.GetUtcNow().UtcDateTime);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        return app;
    }

    /// <summary>Recognizes PNG, JPEG and WebP by their first bytes; anything else (SVG, HTML…) is refused.</summary>
    public static string? DetectImageType(ReadOnlySpan<byte> data)
    {
        if (data.Length >= 8 && data[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return "image/jpeg";
        if (data.Length >= 12 && data[..4].SequenceEqual("RIFF"u8) && data[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        return null;
    }
}
