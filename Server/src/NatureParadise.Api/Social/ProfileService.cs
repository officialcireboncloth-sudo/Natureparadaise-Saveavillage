using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Social;

public sealed record ProfileSettingsDto(string Bio, int Avatar, string Visibility, bool ShowGold, bool ShowInventory, bool ShowAnimals,
    bool ShowProgress, bool AllowMessages);
public sealed record NamedCount(string Key, int Count);
public sealed record ToolLevel(string Tool, int Level);
public sealed record BagItem(string ItemId, string Name, int Count, int IconVersion);
/// <summary>
/// Placeholder for the marriage system the game does not have yet: always null for now, so the portal
/// can already show the spot on the profile.
/// </summary>
public sealed record MarriageDto(string PartnerName, DateTime SinceUtc);
public sealed record GameSummaryDto(DateTime LastPlayedUtc, int? Day, int? VillageLevel, int? FishingLevel, int? HouseLevel, int? BackpackLevel,
    long? Gold, int? FishSpecies, int? QuestsCompleted, int? QuestsActive, List<NamedCount>? Animals, List<NamedCount>? Companions,
    List<ToolLevel>? Tools, List<BagItem>? Bag, MarriageDto? Marriage);
public sealed record PlayerProfileDto(PlayerBriefDto Player, string Bio, DateTime JoinedAtUtc, bool IsMe, bool IsPrivate, bool IsBanned,
    ProfileSettingsDto? Settings, GameSummaryDto? Game, int StatusCount, int ForumPosts, bool CanMessage, string? MessageBlockedReason, bool BlockedByMe,
    int Followers = 0, int Following = 0, bool FollowedByMe = false, bool Online = false);
public sealed record PlayerSearchResult(List<PlayerBriefDto> Players);

public sealed class ProfileService(GameDbContext db, TimeProvider clock, PresenceTracker presence)
{
    static readonly string[] AnimalTypes = ["Ayam", "Bebek", "Kambing", "Domba", "Sapi", "Babi"];
    static readonly string[] CompanionTypes = ["Anjing", "Kucing", "Kuda", "Lainnya"];
    static readonly string[] ToolTypes =
        ["", "Cangkul", "Benih", "Penyiram", "Pupuk", "Sabit", "Palu", "Kapak", "Pancing", "Penyubur", "Gunting Bulu", "Garpu Rumput", "Alat Perah"];

    public async Task<ProfileSettingsDto> SettingsAsync(Guid me, CancellationToken ct) =>
        Settings(await db.PlayerProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.AccountId == me, ct) ?? Defaults(me));

    static PlayerProfile Defaults(Guid id) => new() { AccountId = id, Avatar = SocialQueries.DefaultAvatar(id) };

    static ProfileSettingsDto Settings(PlayerProfile p) => new(p.Bio, p.Avatar, p.Visibility == ProfileVisibility.Private ? "private" : "players",
        p.ShowGold, p.ShowInventory, p.ShowAnimals, p.ShowProgress, p.AllowMessages);

    public async Task<ServiceResult<ProfileSettingsDto>> SaveSettingsAsync(Guid me, ProfileSettingsDto request, CancellationToken ct)
    {
        string bio = Portal.Portal.CleanText(request.Bio, false);
        var errors = new Dictionary<string, string[]>();
        if (bio.Length > SocialLimits.BioLength) errors["bio"] = [$"Bio paling banyak {SocialLimits.BioLength} karakter."];
        if (request.Avatar is < 0 or >= SocialLimits.AvatarCount) errors["avatar"] = ["Avatar tidak dikenal."];
        if (request.Visibility is not ("players" or "private")) errors["visibility"] = ["Pilih siapa yang bisa melihat profil."];
        if (errors.Count > 0) return ServiceResult<ProfileSettingsDto>.Invalid(errors);

        var profile = await db.PlayerProfiles.SingleOrDefaultAsync(p => p.AccountId == me, ct);
        if (profile == null) db.PlayerProfiles.Add(profile = new PlayerProfile { AccountId = me });
        profile.Bio = bio;
        profile.Avatar = request.Avatar;
        profile.Visibility = request.Visibility == "private" ? ProfileVisibility.Private : ProfileVisibility.Players;
        profile.ShowGold = request.ShowGold;
        profile.ShowInventory = request.ShowInventory;
        profile.ShowAnimals = request.ShowAnimals;
        profile.ShowProgress = request.ShowProgress;
        profile.AllowMessages = request.AllowMessages;
        profile.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return ServiceResult<ProfileSettingsDto>.Ok(Settings(profile));
    }

    public async Task<ServiceResult<PlayerProfileDto>> ProfileAsync(string username, ClaimsPrincipal user, CancellationToken ct)
    {
        var account = await db.FindPlayerAsync(username, ct);
        if (account == null) return ServiceResult<PlayerProfileDto>.Fail(404, "profile_missing", "Pemain tidak ditemukan.");
        var me = user.AccountId();
        bool isMe = account.Id == me, staff = user.IsStaff();
        var profile = await db.PlayerProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.AccountId == account.Id, ct) ?? Defaults(account.Id);
        var brief = new PlayerBriefDto(account.Id, account.Username, account.Role.ToString(), profile.Avatar);
        bool blockedByMe = await db.PlayerBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == account.Id, ct);
        string? messageBlocked = isMe ? "Ini profil kamu sendiri." : await ChatService.SendBlockAsync(db, me, account.Id, ct);

        int followers = await db.PlayerFollows.CountAsync(f => f.FolloweeId == account.Id, ct);
        int following = await db.PlayerFollows.CountAsync(f => f.FollowerId == account.Id, ct);
        bool followedByMe = !isMe && await db.PlayerFollows.AnyAsync(f => f.FollowerId == me && f.FolloweeId == account.Id, ct);
        bool online = presence.IsOnline(account.Id);

        bool hidden = profile.Visibility == ProfileVisibility.Private && !isMe && !staff;
        if (hidden)
            return ServiceResult<PlayerProfileDto>.Ok(new PlayerProfileDto(brief, "", account.CreatedAtUtc, false, true, account.IsBanned, null, null, 0, 0,
                messageBlocked == null, messageBlocked, blockedByMe, followers, following, followedByMe, online));

        bool all = isMe || staff;
        var game = await GameSummaryAsync(account.Id, all ? Defaults(account.Id) : profile, ct);
        return ServiceResult<PlayerProfileDto>.Ok(new PlayerProfileDto(brief, profile.Bio, account.CreatedAtUtc, isMe,
            profile.Visibility == ProfileVisibility.Private, account.IsBanned, isMe ? Settings(profile) : null, game,
            await db.StatusPosts.CountAsync(s => s.AuthorId == account.Id && !s.IsHidden, ct),
            await db.ForumPosts.CountAsync(p => p.AuthorId == account.Id && !p.IsHidden, ct),
            messageBlocked == null, messageBlocked, blockedByMe, followers, following, followedByMe, online));
    }

    /// <summary>Reads the newest cloud save. The game writes it with Unity's JsonUtility, so enums are numbers.</summary>
    async Task<GameSummaryDto?> GameSummaryAsync(Guid accountId, PlayerProfile show, CancellationToken ct)
    {
        var save = await db.CloudSaves.AsNoTracking().Where(s => s.AccountId == accountId).OrderByDescending(s => s.UpdatedAtUtc)
            .Select(s => new { s.Data, s.UpdatedAtUtc }).FirstOrDefaultAsync(ct);
        if (save == null) return null;
        long? gold = show.ShowGold ? await db.Wallets.Where(w => w.AccountId == accountId).Select(w => (long?)w.Balance).FirstOrDefaultAsync(ct) ?? 0 : null;

        JsonDocument doc;
        try { doc = JsonDocument.Parse(save.Data); }
        catch (JsonException) { return new GameSummaryDto(save.UpdatedAtUtc, null, null, null, null, null, gold, null, null, null, null, null, null, null, null); }
        using (doc)
        {
            var root = doc.RootElement;
            bool progress = show.ShowProgress;
            List<BagItem>? bag = show.ShowInventory ? await BagAsync(root, ct) : null;
            return new GameSummaryDto(save.UpdatedAtUtc,
                progress ? Int(root, "day") : null,
                progress ? Int(Obj(root, "villageProgress"), "level") : null,
                progress ? (Bool(root, "hasFishingProgress") ? Int(root, "fishingLevel") : 1) : null,
                progress ? Int(Obj(root, "playerHouse"), "currentLevel") ?? 1 : null,
                progress ? Int(root, "backpackLevel") : null,
                gold,
                progress ? Array(root, "fishCollection").Count(f => (Int(f, "caughtCount") ?? 0) > 0) : null,
                progress ? Array(Obj(root, "questSystem"), "quests").Count(q => Int(q, "status") == 4 || (Int(q, "completionCount") ?? 0) > 0) : null,
                progress ? Array(Obj(root, "questSystem"), "quests").Count(q => Int(q, "status") is 2 or 3) : null,
                show.ShowAnimals ? Counts(Array(root, "animals").Select(a => Int(a, "animalType")), AnimalTypes) : null,
                show.ShowAnimals ? Counts(Array(root, "personalAnimals").Where(a => Bool(a, "tamed")).Select(a => Int(a, "species")), CompanionTypes) : null,
                progress ? Array(root, "toolLevels").Select(t => (Tool: Int(t, "tool") ?? 0, Level: Int(t, "level") ?? 1))
                    .Where(t => t.Tool > 0 && t.Tool < ToolTypes.Length).Select(t => new ToolLevel(ToolTypes[t.Tool], t.Level)).ToList() : null,
                bag,
                null);
        }
    }

    async Task<List<BagItem>> BagAsync(JsonElement root, CancellationToken ct)
    {
        var counts = Array(root, "inventorySlots")
            .Select(s => (Id: Str(s, "itemId"), Count: Int(s, "count") ?? 0))
            .Where(s => !string.IsNullOrEmpty(s.Id) && s.Count > 0)
            .GroupBy(s => s.Id!).ToDictionary(g => g.Key, g => g.Sum(s => s.Count));
        var ids = counts.Keys.ToList();
        var catalog = await db.CatalogItems.AsNoTracking().Where(c => ids.Contains(c.ItemId))
            .Select(c => new { c.ItemId, Name = c.NameOverride ?? c.DisplayName, c.IconVersion }).ToDictionaryAsync(c => c.ItemId, ct);
        return counts.Select(kv => new BagItem(kv.Key, catalog.GetValueOrDefault(kv.Key)?.Name ?? kv.Key, kv.Value, catalog.GetValueOrDefault(kv.Key)?.IconVersion ?? 0))
            .OrderByDescending(b => b.Count).Take(36).ToList();
    }

    static List<NamedCount> Counts(IEnumerable<int?> values, string[] names) =>
        values.Where(v => v != null && v >= 0 && v < names.Length).GroupBy(v => names[v!.Value])
            .Select(g => new NamedCount(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList();

    internal static JsonElement Obj(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;

    internal static IEnumerable<JsonElement> Array(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];

    internal static int? Int(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int i) ? i : null;

    internal static bool Bool(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

    internal static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public async Task<PlayerSearchResult> SearchAsync(string? q, Guid me, CancellationToken ct)
    {
        string term = (q ?? "").Trim().ToUpperInvariant();
        if (term.Length < 2) return new PlayerSearchResult([]);
        var ids = await db.Accounts.AsNoTracking().Where(a => !a.IsBanned && a.Id != me && a.NormalizedUsername.StartsWith(term))
            .OrderBy(a => a.NormalizedUsername).Take(10).Select(a => a.Id).ToListAsync(ct);
        var briefs = await db.BriefsAsync(ids, ct);
        return new PlayerSearchResult(ids.Where(briefs.ContainsKey).Select(id => briefs[id]).ToList());
    }
}
