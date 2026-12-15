using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Social;

public sealed record FollowRequest(bool Follow);
public sealed record FollowResponse(bool FollowedByMe, int Followers);
/// <summary>A followed (or following) player with where they were last seen: "game", "portal" or null when not seen yet.</summary>
public sealed record FriendDto(PlayerBriefDto Player, bool Online, string? Where, DateTime? LastSeenUtc, bool FollowedByMe, bool FollowsMe);
public sealed record FriendsDto(List<FriendDto> Following, List<FriendDto> Followers);
public sealed record CollectionDto(int Pets, int Badges, int FishCaught, int FishTotal, int Crops, int Tools, int RareItems);
public sealed record ChallengeDto(string Key, string Title, string Hint, long Progress, long Target, DateTime EndsAtUtc);
public sealed record HomeSidebarDto(List<FriendDto> Friends, int FollowingCount, List<FriendDto> Suggestions, CollectionDto? Collection, ChallengeDto Challenge);

/// <summary>The Beranda side column (friends online, collection, weekly challenge) and following other players.</summary>
public sealed class HomeService(GameDbContext db, PresenceTracker presence, IMemoryCache cache, TimeProvider clock)
{
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Following ----------

    public async Task<ServiceResult<FollowResponse>> FollowAsync(string username, bool follow, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        var target = await db.FindPlayerAsync(username, ct);
        if (target == null) return ServiceResult<FollowResponse>.Fail(404, "player_missing", "Pemain tidak ditemukan.");
        if (target.Id == me) return ServiceResult<FollowResponse>.Fail(400, "self", "Tidak bisa mengikuti diri sendiri.");
        bool exists = await db.PlayerFollows.AnyAsync(f => f.FollowerId == me && f.FolloweeId == target.Id, ct);
        if (follow && !exists)
        {
            if (await db.IsBlockedEitherWayAsync(me, target.Id, ct))
                return ServiceResult<FollowResponse>.Fail(403, "blocked", "Kamu tidak bisa mengikuti pemain ini.");
            if (await db.PlayerFollows.CountAsync(f => f.FollowerId == me, ct) >= SocialLimits.MaxFollowing)
                return ServiceResult<FollowResponse>.Fail(409, "follow_limit", $"Kamu sudah mengikuti {SocialLimits.MaxFollowing} pemain.");
            db.PlayerFollows.Add(new PlayerFollow { FollowerId = me, FolloweeId = target.Id, CreatedAtUtc = Now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); }
        }
        else if (!follow && exists)
            await db.PlayerFollows.Where(f => f.FollowerId == me && f.FolloweeId == target.Id).ExecuteDeleteAsync(ct);
        return ServiceResult<FollowResponse>.Ok(new FollowResponse(follow, await db.PlayerFollows.CountAsync(f => f.FolloweeId == target.Id, ct)));
    }

    public async Task<FriendsDto> FriendsAsync(Guid me, CancellationToken ct)
    {
        var following = await db.PlayerFollows.AsNoTracking().Where(f => f.FollowerId == me).Select(f => f.FolloweeId).ToListAsync(ct);
        var followers = await db.PlayerFollows.AsNoTracking().Where(f => f.FolloweeId == me).OrderByDescending(f => f.CreatedAtUtc).Take(300)
            .Select(f => f.FollowerId).ToListAsync(ct);
        var people = await PeopleAsync(following.Concat(followers), following.ToHashSet(), followers.ToHashSet(), ct);
        return new FriendsDto(Sort(people.Where(p => following.Contains(p.Player.Id))).ToList(),
            followers.Where(id => people.Any(p => p.Player.Id == id)).Select(id => people.First(p => p.Player.Id == id)).ToList());
    }

    static IEnumerable<FriendDto> Sort(IEnumerable<FriendDto> list) =>
        list.OrderByDescending(f => f.Online).ThenByDescending(f => f.LastSeenUtc ?? DateTime.MinValue).ThenBy(f => f.Player.Username);

    /// <summary>Briefs plus last-seen for each id. The game's last cloud save counts as "seen in the game" too.</summary>
    async Task<List<FriendDto>> PeopleAsync(IEnumerable<Guid> ids, HashSet<Guid> followedByMe, HashSet<Guid> followsMe, CancellationToken ct)
    {
        var list = ids.Distinct().ToList();
        var briefs = await db.BriefsAsync(list, ct);
        var banned = (await db.Accounts.AsNoTracking().Where(a => list.Contains(a.Id) && a.IsBanned).Select(a => a.Id).ToListAsync(ct)).ToHashSet();
        var saves = await db.CloudSaves.AsNoTracking().Where(s => list.Contains(s.AccountId)).GroupBy(s => s.AccountId)
            .Select(g => new { g.Key, At = g.Max(s => s.UpdatedAtUtc) }).ToDictionaryAsync(x => x.Key, x => x.At, ct);
        var cutoff = Now.AddMinutes(-SocialLimits.OnlineMinutes);
        return list.Where(id => briefs.ContainsKey(id) && !banned.Contains(id)).Select(id =>
        {
            var seen = presence.Get(id);
            DateTime? saved = saves.TryGetValue(id, out var at) ? at : null;
            DateTime? last = seen?.At;
            string? where = seen == null ? null : seen.Value.Game ? "game" : "portal";
            if (saved != null && (last == null || saved > last)) { last = saved; where = "game"; }
            return new FriendDto(briefs[id], last != null && last > cutoff, where, last, followedByMe.Contains(id), followsMe.Contains(id));
        }).ToList();
    }

    // ---------- Beranda side column ----------

    public async Task<HomeSidebarDto> SidebarAsync(Guid me, CancellationToken ct)
    {
        var following = await db.PlayerFollows.AsNoTracking().Where(f => f.FollowerId == me).Select(f => f.FolloweeId).ToListAsync(ct);
        var followsMe = (await db.PlayerFollows.AsNoTracking().Where(f => f.FolloweeId == me && following.Contains(f.FollowerId)).Select(f => f.FollowerId).ToListAsync(ct)).ToHashSet();
        var friends = Sort(await PeopleAsync(following, following.ToHashSet(), followsMe, ct)).Take(6).ToList();

        // New players get a few active villagers to follow.
        List<FriendDto> suggestions = [];
        if (following.Count < 5)
        {
            var blocked = await db.BlockedByAsync(me, ct);
            var weekAgo = Now.AddDays(-7);
            var active = await db.StatusPosts.AsNoTracking()
                .Where(s => !s.IsHidden && s.CreatedAtUtc > weekAgo && s.AuthorId != me && !following.Contains(s.AuthorId) && !blocked.Contains(s.AuthorId))
                .GroupBy(s => s.AuthorId).OrderByDescending(g => g.Count()).Take(4).Select(g => g.Key).ToListAsync(ct);
            suggestions = Sort(await PeopleAsync(active, [], [], ct)).ToList();
        }

        return new HomeSidebarDto(friends, following.Count, suggestions, await CollectionAsync(me, ct), await ChallengeAsync(me, ct));
    }

    async Task<CollectionDto?> CollectionAsync(Guid me, CancellationToken ct)
    {
        string? data = await db.CloudSaves.AsNoTracking().Where(s => s.AccountId == me && s.Slot == MarketService.FarmSlot).Select(s => s.Data).SingleOrDefaultAsync(ct)
            ?? await db.CloudSaves.AsNoTracking().Where(s => s.AccountId == me).OrderByDescending(s => s.UpdatedAtUtc).Select(s => s.Data).FirstOrDefaultAsync(ct);
        if (data == null) return null;

        // Everything the player has sold, plus what is in the bag now.
        var sold = await db.Ledger.AsNoTracking()
            .Where(l => l.AccountId == me && l.Status == LedgerStatus.Accepted && Reasons.Sales.Contains(l.Reason) && l.ItemId != null)
            .Select(l => l.ItemId!).Distinct().ToListAsync(ct);
        int pets = 0, tools = 0, fishCaught = 0;
        var items = new HashSet<string>(sold);
        try
        {
            using var doc = JsonDocument.Parse(data);
            var root = doc.RootElement;
            pets = ProfileService.Array(root, "personalAnimals").Count(a => ProfileService.Bool(a, "tamed"));
            tools = ProfileService.Array(root, "toolLevels").Count(t => (ProfileService.Int(t, "tool") ?? 0) > 0);
            fishCaught = ProfileService.Array(root, "fishCollection").Count(f => (ProfileService.Int(f, "caughtCount") ?? 0) > 0);
            foreach (var slot in ProfileService.Array(root, "inventorySlots"))
                if (ProfileService.Str(slot, "itemId") is { Length: > 0 } id && (ProfileService.Int(slot, "count") ?? 0) > 0) items.Add(id);
        }
        catch (JsonException) { /* an unreadable save still shows what the ledger knows */ }

        string? username = await db.Accounts.Where(a => a.Id == me).Select(a => a.Username).SingleOrDefaultAsync(ct);
        int badges = (await FishEndpoints.RecordsAsync(db, cache, ct)).Count(r => r.Username == username);
        return new CollectionDto(pets, badges, fishCaught, await db.Fish.CountAsync(ct),
            items.Count(i => CropItems.IsCrop(i) && !CropItems.IsMutation(i)), tools, items.Count(CropItems.IsMutation));
    }

    // ---------- Weekly challenge ----------

    /// <summary>Weeks start on Monday 00:00 WIB (UTC+7). Each week has one challenge, the same for everyone.</summary>
    public static DateTime WeekStartUtc(DateTime nowUtc)
    {
        var wib = nowUtc.AddHours(7);
        int sinceMonday = ((int)wib.DayOfWeek + 6) % 7;
        return wib.Date.AddDays(-sinceMonday).AddHours(-7);
    }

    static readonly (string Key, string Title, string Hint, long Target)[] Challenges =
    [
        ("crops", "Jual 5 jenis hasil panen", "Sayur, buah atau bunga yang berbeda, dijual di toko atau kotak kirim.", 5),
        ("fish", "Jual 3 jenis ikan", "Tangkap ikan yang berbeda lalu jual hasilnya.", 3),
        ("gold", "Dapatkan 5.000 gold dari penjualan", "Semua hasil jual di toko, kotak kirim dan lapak pasar dihitung.", 5_000),
        ("animal", "Jual 20 hasil ternak", "Telur, susu, wol, dan hasil ternak lainnya.", 20),
        ("stream", "Tulis 3 status di Stream Desa", "Ceritakan kabar ladangmu ke warga lain.", 3),
    ];

    public async Task<ChallengeDto> ChallengeAsync(Guid me, CancellationToken ct)
    {
        var start = WeekStartUtc(Now);
        var (key, title, hint, target) = Challenges[(int)((start - new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc)).TotalDays / 7 % Challenges.Length + Challenges.Length) % Challenges.Length];
        long progress;
        if (key == "stream")
            progress = await db.StatusPosts.CountAsync(s => s.AuthorId == me && !s.IsHidden && s.CreatedAtUtc >= start, ct);
        else
        {
            var sales = await db.Ledger.AsNoTracking()
                .Where(l => l.AccountId == me && l.Status == LedgerStatus.Accepted && l.RefundedAtUtc == null && Reasons.Sales.Contains(l.Reason) && l.CreatedAtUtc >= start)
                .Select(l => new { l.ItemId, l.Amount, l.Quantity }).ToListAsync(ct);
            var ids = sales.Select(s => s.ItemId).OfType<string>().Distinct().ToList();
            var categories = await db.CatalogItems.AsNoTracking().Where(c => ids.Contains(c.ItemId)).ToDictionaryAsync(c => c.ItemId, c => c.Category, ct);
            progress = key switch
            {
                "crops" => ids.Count(CropItems.IsCrop),
                "fish" => ids.Count(i => categories.GetValueOrDefault(i) == "Fish"),
                "gold" => sales.Sum(s => Math.Max(0, s.Amount)),
                _ => sales.Where(s => s.ItemId != null && categories.GetValueOrDefault(s.ItemId) == "AnimalProduct").Sum(s => (long)Math.Max(1, s.Quantity)),
            };
        }
        return new ChallengeDto(key, title, hint, Math.Min(progress, target), target, start.AddDays(7));
    }
}

/// <summary>
/// Which item ids are field and tree crops. The data sheet files vegetables, fruit and dishes all under "Food",
/// so this follows the same lists as the panel's catalog groups (wwwroot/js/catalog-groups.js).
/// </summary>
public static class CropItems
{
    static readonly HashSet<string> Names =
    [
        "cabbage", "zucchini", "cucumber", "pea", "green_bean", "chili_pepper", "eggplant", "broccoli", "cauliflower", "radish", "onion", "spinach",
        "water_spinach", "watermelon", "melon", "kiwi", "blueberry", "blackberry", "raspberry", "stamina_berry", "rose", "hibiscus", "jasmine",
        "sunflower", "chrysanthemum", "dahlia", "marigold", "tulip", "orchid", "lavender", "daisy", "moonflower", "rice", "wheat", "corn", "soybean",
        "sacred_flower",
    ];

    public static string BaseName(string itemId) =>
        (itemId.StartsWith("item.", StringComparison.Ordinal) ? itemId[5..] : itemId) is var s && s.EndsWith("_mutation", StringComparison.Ordinal) ? s[..^9] : s;

    public static bool IsMutation(string itemId) => itemId.EndsWith("_mutation", StringComparison.Ordinal);

    public static bool IsCrop(string itemId) { var b = BaseName(itemId); return Names.Contains(b) || b.EndsWith("_fruit", StringComparison.Ordinal); }
}
