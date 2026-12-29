namespace NatureParadise.Api.Data;

/// <summary>An uploaded image (article cover, gallery). Kept in the database so one backup covers everything.</summary>
public sealed class MediaAsset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UploaderId { get; set; }
    public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public int SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public string? OriginalName { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public enum ArticleKind
{
    /// <summary>Kabar Desa: announcements, events, update notes.</summary>
    News = 0,
    /// <summary>Panduan Pemula, ordered by SortOrder.</summary>
    Guide = 1,
    /// <summary>Kenali Game: feature pages.</summary>
    Feature = 2,
}

/// <summary>Staff-written page. The body is plain Markdown text and is never rendered as raw HTML.</summary>
public sealed class Article
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ArticleKind Kind { get; set; }
    public string Slug { get; set; } = "";
    public string Title { get; set; } = "";
    public string Summary { get; set; } = "";
    public string Body { get; set; } = "";
    public Guid? CoverMediaId { get; set; }
    public int SortOrder { get; set; }
    public bool Published { get; set; }
    public DateTime? PublishedAtUtc { get; set; }
    public Guid AuthorId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public sealed class GalleryImage
{
    public long Id { get; set; }
    public Guid MediaId { get; set; }
    public string Caption { get; set; } = "";
    public int SortOrder { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class ForumCategory
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public int SortOrder { get; set; }
    /// <summary>Only staff may start threads (players may still reply unless the thread is locked).</summary>
    public bool StaffOnlyThreads { get; set; }
    /// <summary>Threads carry a bug status that staff can change.</summary>
    public bool IsBugReports { get; set; }
}

public static class BugStatus
{
    public const string New = "baru", Checking = "dicek", Fixed = "diperbaiki", Rejected = "ditolak";
    public static readonly string[] All = [New, Checking, Fixed, Rejected];
}

public sealed class ForumThread
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int CategoryId { get; set; }
    public Guid AuthorId { get; set; }
    public string Title { get; set; } = "";
    public bool IsPinned { get; set; }
    public bool IsLocked { get; set; }
    public bool IsHidden { get; set; }
    public string? BugStatus { get; set; }
    /// <summary>Visible replies (the opening post is not counted).</summary>
    public int ReplyCount { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastPostAtUtc { get; set; }
    public Guid LastPostAuthorId { get; set; }
}

public sealed class ForumPost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ThreadId { get; set; }
    public Guid AuthorId { get; set; }
    public bool IsOpening { get; set; }
    public string Body { get; set; } = "";
    public int LikeCount { get; set; }
    public bool IsHidden { get; set; }
    public string? HiddenReason { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? EditedAtUtc { get; set; }
}

public sealed class ForumLike
{
    public Guid PostId { get; set; }
    public Guid AccountId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class ForumReport
{
    public long Id { get; set; }
    public Guid PostId { get; set; }
    public Guid ReporterId { get; set; }
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public Guid? ResolvedById { get; set; }
    public string? Resolution { get; set; }
}

/// <summary>
/// Every action by staff (economy, players, settings, forum, articles) and every failed staff login.
/// There is no endpoint that edits or deletes it.
/// </summary>
public sealed class AuditLog
{
    public long Id { get; set; }
    /// <summary>Null for events without a signed-in actor (e.g. a failed login).</summary>
    public Guid? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string TargetType { get; set; } = "";
    public string TargetId { get; set; } = "";
    public string? Note { get; set; }
    /// <summary>JSON of the changed values before and after, when the action changes data.</summary>
    public string? Before { get; set; }
    public string? After { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One-time backup codes for two-step verification; only hashes are stored.</summary>
public sealed class StaffRecoveryCode
{
    public long Id { get; set; }
    public Guid AccountId { get; set; }
    public string CodeHash { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
}

/// <summary>Buku Ikan entry, imported from Fish.csv together with the price catalog.</summary>
public sealed class FishSpecies
{
    public string FishId { get; set; } = "";
    public string ItemId { get; set; } = "";
    public string Rarity { get; set; } = "";
    public string WaterTypes { get; set; } = "";
    public string Seasons { get; set; } = "";
    public string Weather { get; set; } = "";
    public int StartHour { get; set; }
    public int EndHour { get; set; }
    public int RequiredRodLevel { get; set; }
    public float MinSizeCm { get; set; }
    public float MaxSizeCm { get; set; }
    /// <summary>Bait item the fish only bites on (legendary fish); empty = any bait.</summary>
    public string RequiredBaitId { get; set; } = "";
    /// <summary>Fishing spot id such as "pulau-b-muara" where the fish lives; empty = anywhere in its water.</summary>
    public string RequiredSpotId { get; set; } = "";
}

public sealed class GameRelease
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Version { get; set; } = "";
    public string Platform { get; set; } = "windows";
    public string DownloadUrl { get; set; } = "";
    public long SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public string Notes { get; set; } = "";
    public bool Published { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Single row of portal settings.</summary>
public sealed class PortalSettings
{
    public int Id { get; set; } = 1;
    /// <summary>Game clients older than this are asked to update. Empty = no minimum.</summary>
    public string MinGameVersion { get; set; } = "";
    /// <summary>New accounts must be this old before they can post, unless they already played.</summary>
    public int ForumMinAccountAgeHours { get; set; } = 24;
    public int ThreadCooldownSeconds { get; set; } = 60;
    public int ReplyCooldownSeconds { get; set; } = 15;
}
