using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Social;

public static class SocialLimits
{
    public const int StatusLength = 500, CommentLength = 300, MessageLength = 1000, BioLength = 160;
    public const int StatusCooldownSeconds = 30, CommentCooldownSeconds = 5;
    /// <summary>Messages a player may send per minute (staff included: chat is between players).</summary>
    public const int MessagesPerMinute = 20;
    public const int AvatarCount = 12;
    public const int FeedPageSize = 15, CommentPreview = 3, MessagePageSize = 40;
    public static readonly string[] Moods = ["senang", "panen", "mancing", "masak", "ternak", "semangat", "lelah", "sedih"];
    public static readonly string[] ReportReasons = ["spam", "kasar", "lainnya"];
    public static readonly string[] Kinds = ["status", "invite"];
    /// <summary>Gameplay pictures a player may post per day (they are kept in the database).</summary>
    public const int PhotosPerDay = 10;
    public const int MaxFollowing = 500;
    /// <summary>Someone seen within this many minutes counts as online.</summary>
    public const int OnlineMinutes = 5;
}

public sealed record PlayerBriefDto(Guid Id, string Username, string Role, int Avatar);

/// <summary>
/// When each account was last seen, and whether from the game or the portal. Kept in memory: after a restart
/// everyone shows as offline until their next request, which is fine for an "online now" list.
/// </summary>
public sealed class PresenceTracker(TimeProvider clock)
{
    readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, (DateTime At, bool Game)> seen = new();
    readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, DateTime> lastGame = new();

    /// <summary>True when the game itself talked to the server for this account within the last <paramref name="minutes"/>.</summary>
    public bool InGameWithin(Guid accountId, int minutes) =>
        lastGame.TryGetValue(accountId, out var at) && clock.GetUtcNow().UtcDateTime - at < TimeSpan.FromMinutes(minutes);

    public void Touch(Guid accountId, bool game)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (game) lastGame[accountId] = now;
        seen.AddOrUpdate(accountId, (now, game), (_, old) =>
            // A portal request right after a game request should not hide that the player is in the game.
            !game && old.Game && now - old.At < TimeSpan.FromMinutes(SocialLimits.OnlineMinutes) ? (now, true) : (now, game));
    }

    public (DateTime At, bool Game)? Get(Guid accountId) => seen.TryGetValue(accountId, out var v) ? v : null;

    public bool IsOnline(Guid accountId) =>
        Get(accountId) is { } v && clock.GetUtcNow().UtcDateTime - v.At < TimeSpan.FromMinutes(SocialLimits.OnlineMinutes);
}

public static class SocialQueries
{
    /// <summary>Username, role and avatar for each account id (missing accounts are left out).</summary>
    public static async Task<Dictionary<Guid, PlayerBriefDto>> BriefsAsync(this GameDbContext db, IEnumerable<Guid> ids, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) return [];
        var rows = await db.Accounts.AsNoTracking().Where(a => list.Contains(a.Id))
            .Select(a => new
            {
                a.Id, a.Username, a.Role,
                Avatar = db.PlayerProfiles.Where(p => p.AccountId == a.Id).Select(p => (int?)p.Avatar).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.Id, r => new PlayerBriefDto(r.Id, r.Username, r.Role.ToString(), r.Avatar ?? DefaultAvatar(r.Id)));
    }

    public static PlayerBriefDto Unknown(Guid id) => new(id, "?", "Player", 0);

    /// <summary>Until a player picks one, the avatar follows from the account id so it stays the same everywhere.</summary>
    public static int DefaultAvatar(Guid id) => (int)((uint)id.GetHashCode() % SocialLimits.AvatarCount);

    public static Task<Guid[]> BlockedByAsync(this GameDbContext db, Guid me, CancellationToken ct) =>
        db.PlayerBlocks.AsNoTracking().Where(b => b.BlockerId == me).Select(b => b.BlockedId).ToArrayAsync(ct);

    public static Task<bool> IsBlockedEitherWayAsync(this GameDbContext db, Guid a, Guid b, CancellationToken ct) =>
        db.PlayerBlocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a), ct);

    public static async Task<Account?> FindPlayerAsync(this GameDbContext db, string username, CancellationToken ct)
    {
        string normalized = (username ?? "").Trim().ToUpperInvariant();
        return normalized.Length == 0 ? null : await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.NormalizedUsername == normalized, ct);
    }
}
