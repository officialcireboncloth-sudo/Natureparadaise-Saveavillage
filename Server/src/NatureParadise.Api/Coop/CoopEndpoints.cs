using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Social;

namespace NatureParadise.Api.Coop;

/// <param name="Online">The owner is in the game now.</param>
/// <param name="Free">Same group: no need to ask, also while the owner is away.</param>
public sealed record DoorDto(PlayerBriefDto Owner, bool Online, bool Free, bool Friend);
public sealed record HelpRequest(List<HelpItem>? Items);
public sealed record HelpItem(string? Key, string? Action);
public sealed record HelpDto(long Id, string Name, string Action);
public sealed record HelpDoneRequest(long LastId);

/// <summary>
/// Visiting. Friends knock and wait for the owner's yes; members of the same group walk in, also when the owner is away.
/// Guests help but never farm: that is decided in the game, and for an absent owner by <see cref="AwayFarm.IsHelp"/>.
/// </summary>
public static class CoopEndpoints
{
    public static void MapCoopEndpoints(this IEndpointRouteBuilder app)
    {
        var coop = app.MapGroup("/api/coop").RequireAuthorization().WithTags("Coop");

        // Whom I could visit now.
        coop.MapGet("/doors", async (ClaimsPrincipal user, CoopHub hub, GameDbContext db, CancellationToken ct) =>
        {
            var me = user.AccountId();
            var friends = await db.PlayerFollows.Where(f => f.FollowerId == me && db.PlayerFollows.Any(b => b.FollowerId == f.FolloweeId && b.FolloweeId == me))
                .Select(f => f.FolloweeId).ToListAsync(ct);
            var mates = await GroupMates(db, me).Distinct().Take(200).ToListAsync(ct);
            var saved = await db.CloudSaves.Where(s => mates.Contains(s.AccountId) && s.Slot == 1).Select(s => s.AccountId).ToListAsync(ct);
            var ids = friends.Where(f => hub.Find(f) != null).Union(mates.Where(m => hub.Find(m) != null || saved.Contains(m))).ToList();
            var blocked = await db.PlayerBlocks.Where(b => b.BlockerId == me || b.BlockedId == me).Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct);
            var briefs = await db.BriefsAsync(ids.Except(blocked).ToArray(), ct);
            return Results.Ok(new
            {
                doors = briefs.Values.Select(b => new DoorDto(b, hub.Find(b.Id) != null, mates.Contains(b.Id), friends.Contains(b.Id)))
                    .OrderByDescending(d => d.Online).ThenBy(d => d.Owner.Username).Take(200),
            });
        });

        // Open as long as the owner's game runs: this is what makes someone "home".
        coop.MapGet("/host", async (int? guests, HttpContext http, ClaimsPrincipal user, CoopHub hub, GameDbContext db) =>
        {
            if (!http.WebSockets.IsWebSocketRequest) return NotSocket();
            var me = user.AccountId();
            if (await BannedAsync(db, me, http.RequestAborted)) return ApiErrors.Problem(403, "account_banned", "Akun ini tidak bisa menerima tamu.");
            if (hub.IsVisiting(me)) return ApiErrors.Problem(409, "coop_visiting", "Kamu sedang berkunjung.");
            var brief = (await db.BriefsAsync([me], http.RequestAborted))[me];
            int max = Math.Clamp(guests ?? CoopLimits.MaxGuests, 1, CoopLimits.MaxGuests);
            using var socket = await http.WebSockets.AcceptWebSocketAsync(Options());
            await hub.HostAsync(new CoopMember(me, brief.Username, brief.Avatar, true, socket), max, http.RequestAborted);
            return Results.Empty;
        });

        // Knock. Answers "in" (walk in), "away" (same group, owner not in the game) or "waiting" (ask again); a no is a problem.
        coop.MapPost("/knock/{username}", async (string username, ClaimsPrincipal user, CoopHub hub, GameDbContext db, CancellationToken ct) =>
        {
            var me = user.AccountId();
            var (owner, room, free, problem) = await DoorAsync(db, hub, me, username, ct);
            if (problem != null) return problem;
            if (room == null) return Results.Ok(new { state = "away" });
            if (free || room.HasGuest(me)) return Results.Ok(new { state = "in" });
            var brief = (await db.BriefsAsync([me], ct))[me];
            return await room.KnockAsync(me, brief.Username, brief.Avatar, ct) switch
            {
                KnockAnswer.Allowed => Results.Ok(new { state = "in" }),
                KnockAnswer.Refused => Refused(owner!.Username),
                _ => Results.Ok(new { state = "waiting" }),
            };
        });

        coop.MapGet("/visit/{username}", async (string username, HttpContext http, ClaimsPrincipal user, CoopHub hub, GameDbContext db) =>
        {
            if (!http.WebSockets.IsWebSocketRequest) return NotSocket();
            var ct = http.RequestAborted;
            var me = user.AccountId();
            var (owner, room, free, problem) = await DoorAsync(db, hub, me, username, ct);
            if (problem != null) return problem;
            if (room == null) return Away(owner!.Username);
            if (!free && !room.Allowed(me) && !room.HasGuest(me)) return ApiErrors.Problem(403, "coop_knock_first", "Minta izin dulu kepada pemilik kebun.");
            if (hub.Find(me) is { } mine)
            {
                if (mine.GuestCount > 0) return ApiErrors.Problem(409, "coop_hosting", "Masih ada tamu di kebunmu.");
                mine.Host.Drop("visiting");
            }
            var brief = (await db.BriefsAsync([me], ct))[me];
            using var socket = await http.WebSockets.AcceptWebSocketAsync(Options());
            await hub.VisitAsync(room, new CoopMember(me, brief.Username, brief.Avatar, false, socket), ct);
            return Results.Empty;
        });

        // The host uploads its farm (gzip) when a guest arrives; only guests inside may download it.
        coop.MapPut("/world", async (HttpRequest request, ClaimsPrincipal user, CoopHub hub, CancellationToken ct) =>
        {
            if (hub.Find(user.AccountId()) is not { } room) return ApiErrors.Problem(404, "coop_not_open", "Kebunmu sedang tidak tersambung.");
            using var copy = new MemoryStream();
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = await request.Body.ReadAsync(buffer, ct)) > 0)
            {
                if (copy.Length + read > CoopLimits.MaxWorldBytes) return ApiErrors.Problem(413, "coop_world_too_large", "Kebun terlalu besar untuk dikirim.");
                copy.Write(buffer, 0, read);
            }
            if (copy.Length < 20 || copy.GetBuffer()[0] != 0x1f || copy.GetBuffer()[1] != 0x8b)
                return ApiErrors.Problem(400, "coop_world_invalid", "Data kebun tidak valid.");
            room.World = copy.ToArray();
            return Results.NoContent();
        });

        coop.MapGet("/world/{hostId:guid}", (Guid hostId, ClaimsPrincipal user, CoopHub hub) =>
            hub.Find(hostId) is { } room && room.HasGuest(user.AccountId()) && room.World is { } world
                ? Results.Bytes(world, "application/octet-stream")
                : ApiErrors.Problem(404, "coop_not_inside", "Kamu belum berada di kebun ini."));

        // ---------- Owner away: members of the same group only ----------

        coop.MapGet("/away/{username}", async (string username, ClaimsPrincipal user, CoopHub hub, GameDbContext db, CancellationToken ct) =>
        {
            var (owner, _, free, problem) = await DoorAsync(db, hub, user.AccountId(), username, ct);
            if (problem != null) return problem;
            if (!free) return Away(owner!.Username);
            string? save = await db.CloudSaves.Where(s => s.AccountId == owner!.Id && s.Slot == 1).Select(s => s.Data).SingleOrDefaultAsync(ct);
            return save != null && AwayFarm.Pack(save) is { } farm ? Results.Bytes(farm, "application/octet-stream") : Away(owner!.Username);
        });

        coop.MapPost("/away/{username}", async (string username, HelpRequest request, ClaimsPrincipal user, CoopHub hub, GameDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var me = user.AccountId();
            var (owner, _, free, problem) = await DoorAsync(db, hub, me, username, ct);
            if (problem != null) return problem;
            if (!free) return Away(owner!.Username);
            var items = request.Items ?? [];
            if (items.Count is 0 or > CoopLimits.MaxHelpPerRequest || items.Any(i => i == null || string.IsNullOrEmpty(i.Key) || i.Key.Length > 40))
                return ApiErrors.Problem(400, "coop_help_invalid", "Bantuan tidak terbaca.");
            var keys = items.Select(i => i.Key!).ToList();
            var known = (await db.FarmHelp.Where(h => h.GuestId == me && keys.Contains(h.Key)).Select(h => h.Key).ToListAsync(ct)).ToHashSet();
            int mine = await db.FarmHelp.CountAsync(h => h.HostId == owner!.Id && h.GuestId == me, ct);
            int gifts = await db.FarmHelp.CountAsync(h => h.HostId == owner!.Id && h.GuestId == me && h.IsGift, ct);
            int all = await db.FarmHelp.CountAsync(h => h.HostId == owner!.Id, ct);
            foreach (var item in items)
            {
                if (!AwayFarm.IsHelp(item.Action, out bool gift)) return ApiErrors.Problem(400, "coop_help_invalid", "Bantuan ini tidak bisa dilakukan saat pemilik pergi.");
                if (!known.Add(item.Key!)) continue;
                if (++mine > CoopLimits.MaxHelpPerGuest || ++all > CoopLimits.MaxHelpPerFarm || gift && ++gifts > CoopLimits.MaxGiftsPerGuest)
                    return ApiErrors.Problem(409, "coop_help_enough", "Bantuanmu sudah banyak. Tunggu sampai pemilik kebun kembali.");
                db.FarmHelp.Add(new FarmHelp { HostId = owner!.Id, GuestId = me, Key = item.Key!, Action = item.Action!, IsGift = gift, CreatedAtUtc = clock.GetUtcNow().UtcDateTime });
            }
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return ApiErrors.Problem(409, "coop_help_again", "Coba lagi."); }
            // The owner came back meanwhile: tell the game to fetch it now.
            hub.Find(owner!.Id)?.Host.Send("server|helped|{}");
            return Results.NoContent();
        });

        coop.MapGet("/helped", async (ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
        {
            var me = user.AccountId();
            var rows = await (from h in db.FarmHelp where h.HostId == me join a in db.Accounts on h.GuestId equals a.Id orderby h.Id select new HelpDto(h.Id, a.Username, h.Action)).Take(500).ToListAsync(ct);
            return Results.Ok(new { items = rows });
        });

        coop.MapPost("/helped", async (HelpDoneRequest request, ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
        {
            var me = user.AccountId();
            await db.FarmHelp.Where(h => h.HostId == me && h.Id <= request.LastId).ExecuteDeleteAsync(ct);
            return Results.NoContent();
        });
    }

    /// <summary>Who lives there, whether they are in the game (room), and whether I may walk in without asking (free).</summary>
    static async Task<(Account? Owner, CoopRoom? Room, bool Free, IResult? Problem)> DoorAsync(GameDbContext db, CoopHub hub, Guid me, string username, CancellationToken ct)
    {
        static (Account?, CoopRoom?, bool, IResult?) No(int status, string code, string text) => (null, null, false, ApiErrors.Problem(status, code, text));
        var owner = await db.FindPlayerAsync(username, ct);
        if (owner == null) return No(404, "player_not_found", "Pemain tidak ditemukan.");
        if (owner.Id == me) return No(400, "coop_own_farm", "Ini kebunmu sendiri.");
        if (await BannedAsync(db, me, ct)) return No(403, "account_banned", "Akun ini tidak bisa berkunjung.");
        var room = hub.Find(owner.Id);
        // A blocked player gets the same answer as when nobody is home, so a block is not given away.
        if (await db.IsBlockedEitherWayAsync(me, owner.Id, ct)) return (null, null, false, Away(owner.Username));
        bool free = await GroupMates(db, me).AnyAsync(id => id == owner.Id, ct);
        if (!free && !await AreFriendsAsync(db, me, owner.Id, ct))
            return No(403, "coop_strangers", "Kalian harus saling berteman atau berada di satu grup.");
        if (room == null && !free) return (null, null, false, Away(owner.Username));
        if (room != null && room.IsShutFor(me)) return (null, null, false, Refused(owner.Username));
        if (room != null && room.GuestCount >= room.MaxGuests && !room.HasGuest(me)) return No(409, "coop_full", "Kebun ini sudah penuh.");
        return (owner, room, free, null);
    }

    /// <summary>
    /// Players sharing a group with me who really belong to it. Anyone can add a stranger to a group, so being listed is
    /// not enough to open someone's farm: they must own the group, follow me or its owner, or have written in it.
    /// </summary>
    static IQueryable<Guid> GroupMates(GameDbContext db, Guid me) =>
        from mine in db.ChatGroupMembers
        where mine.AccountId == me
        join other in db.ChatGroupMembers on mine.GroupId equals other.GroupId
        join g in db.ChatGroups on mine.GroupId equals g.Id
        where other.AccountId != me && (g.OwnerId == other.AccountId
            || db.PlayerFollows.Any(f => f.FollowerId == other.AccountId && (f.FolloweeId == me || f.FolloweeId == g.OwnerId))
            || db.GroupMessages.Any(m => m.GroupId == g.Id && m.SenderId == other.AccountId && m.Kind == "text"))
        select other.AccountId;

    /// <summary>Friends follow each other; one-sided following is not enough.</summary>
    static async Task<bool> AreFriendsAsync(GameDbContext db, Guid a, Guid b, CancellationToken ct) =>
        await db.PlayerFollows.CountAsync(f => f.FollowerId == a && f.FolloweeId == b || f.FollowerId == b && f.FolloweeId == a, ct) == 2;

    static Task<bool> BannedAsync(GameDbContext db, Guid id, CancellationToken ct) => db.Accounts.AnyAsync(a => a.Id == id && a.IsBanned, ct);

    static IResult Away(string name) => ApiErrors.Problem(404, "coop_away", $"{name} sedang tidak ada di kebunnya.");
    static IResult Refused(string name) => ApiErrors.Problem(403, "coop_refused", $"{name} belum bisa menerima tamu. Coba lagi nanti.");
    static WebSocketAcceptContext Options() => new() { KeepAliveInterval = TimeSpan.FromSeconds(20) };
    static IResult NotSocket() => ApiErrors.Problem(400, "websocket_only", "Alamat ini hanya untuk koneksi langsung dari game.");
}
