using System.Security.Claims;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Portal;

public static partial class Portal
{
    /// <summary>Admins and moderators: forum moderation, Kabar Desa, Panduan, gallery.</summary>
    public const string StaffPolicy = "staff";

    public static bool IsStaff(this ClaimsPrincipal user) =>
        user.IsInRole(nameof(AccountRole.Owner)) || user.IsInRole(nameof(AccountRole.Admin)) || user.IsInRole(nameof(AccountRole.Moderator));

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    public static partial Regex SlugPattern();

    [GeneratedRegex(@"\n{4,}")]
    private static partial Regex ManyBlankLines();

    /// <summary>
    /// Normalizes user text: trims, unifies line endings, drops control characters and collapses long
    /// runs of blank lines. Content is shown as text on the website, never as HTML.
    /// </summary>
    public static string CleanText(string? value, bool multiline)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var builder = new StringBuilder(value.Length);
        foreach (char c in value.Replace("\r\n", "\n").Replace('\r', '\n'))
        {
            if (c == '\n') { builder.Append(multiline ? '\n' : ' '); continue; }
            if (c == '\t') { builder.Append(' '); continue; }
            if (char.IsControl(c) || c is '​' or '‎' or '‏' or '‮') continue;
            builder.Append(c);
        }
        string text = builder.ToString().Trim();
        return multiline ? ManyBlankLines().Replace(text, "\n\n\n") : text;
    }

    /// <summary>Makes a URL slug from a title ("Panen Raya 2026!" → "panen-raya-2026").</summary>
    public static string Slugify(string title)
    {
        var builder = new StringBuilder();
        foreach (char c in title.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9') builder.Append(c);
            else if (builder.Length > 0 && builder[^1] != '-' && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
                builder.Append('-');
        }
        string slug = builder.ToString().Trim('-');
        return slug.Length > 90 ? slug[..90].Trim('-') : slug;
    }

    static readonly System.Text.Json.JsonSerializerOptions AuditJson = new(System.Text.Json.JsonSerializerDefaults.Web);

    public static void Log(this GameDbContext db, ClaimsPrincipal actor, string action, string targetType, object targetId, string? note, DateTime now,
        object? before = null, object? after = null) =>
        db.Audit(Guid.Parse(actor.FindFirstValue(Auth.GameClaims.Subject)!), action, targetType, targetId, note, before, after, now);

    /// <summary>
    /// Adds an audit entry, saved with the caller's next SaveChanges. The client IP (and the time, when
    /// not given) are filled in by <see cref="Admin.AuditInterceptor"/>.
    /// </summary>
    public static void Audit(this GameDbContext db, Guid? actorId, string action, string targetType, object targetId, string? note,
        object? before = null, object? after = null, DateTime? now = null) =>
        db.AuditLog.Add(new AuditLog
        {
            ActorId = actorId,
            Action = action, TargetType = targetType, TargetId = targetId.ToString() ?? "",
            Note = note is { Length: > 300 } ? note[..300] : note,
            Before = Json(before), After = Json(after),
            CreatedAtUtc = now ?? default,
        });

    static string? Json(object? value)
    {
        if (value == null) return null;
        string json = System.Text.Json.JsonSerializer.Serialize(value, AuditJson);
        return json.Length > 4000 ? json[..4000] : json;
    }

    public static async Task<PortalSettings> PortalSettingsAsync(this GameDbContext db, CancellationToken ct) =>
        await db.PortalSettings.AsNoTracking().SingleOrDefaultAsync(ct) ?? new PortalSettings();

    public static string MediaUrl(Guid id) => $"/api/media/{id}";
    public static string? MediaUrl(Guid? id) => id == null ? null : MediaUrl(id.Value);
}

/// <summary>Public author info shown next to posts; never includes email.</summary>
public sealed record AuthorDto(Guid Id, string Username, string Role);
