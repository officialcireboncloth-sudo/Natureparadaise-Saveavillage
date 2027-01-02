using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Social;

public static class GroupLimits
{
    public const int NameLength = 40, MinNameLength = 3;
    public const int MaxMembers = 50;
    /// <summary>Groups one player may own at a time.</summary>
    public const int MaxOwned = 10;
    public const int MaxAddPerRequest = 20;
    public static readonly string[] Icons = ["leaf", "sprout", "fish", "apple", "paw", "flower", "trophy", "home"];
}

public sealed record GroupMemberDto(PlayerBriefDto Player, bool IsOwner, bool Online, DateTime JoinedAtUtc);
public sealed record GroupSummaryDto(Guid Id, string Name, string Icon, int MemberCount, string LastMessage, string? LastSender, bool LastMine,
    DateTime LastMessageAtUtc, int Unread);
public sealed record GroupMessageDto(long Id, PlayerBriefDto Sender, bool Mine, string Kind, string Body, DateTime CreatedAtUtc, bool IsHidden, bool FromBlocked);
public sealed record GroupThreadDto(Guid Id, string Name, string Icon, bool IsOwner, List<GroupMemberDto> Members, List<GroupMessageDto> Messages,
    bool HasOlder, bool CanSend, string? SendBlockedReason);
public sealed record GroupCreateRequest(string? Name, string? Icon, List<string>? Members);
public sealed record GroupUpdateRequest(string? Name, string? Icon);
public sealed record GroupMembersRequest(List<string>? Usernames);
public sealed record GroupSkipDto(string Username, string Reason);
public sealed record GroupAddResultDto(List<string> Added, List<GroupSkipDto> Skipped);

/// <summary>
/// Group chats. Members see the whole history; unread counts follow each member's last read message.
/// Messages from players a member blocked are shown to that member as a placeholder.
/// </summary>
public sealed class GroupChatService(GameDbContext db, ChatNotifier notifier, PresenceTracker presence, TimeProvider clock)
{
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    static ServiceResult<T> Fail<T>(int status, string code, string message) => ServiceResult<T>.Fail(status, code, message);
    static ServiceResult<T> Missing<T>() => Fail<T>(404, "group_missing", "Grup tidak ditemukan atau kamu bukan anggotanya.");

    Task<bool> IsMemberAsync(Guid group, Guid me, CancellationToken ct) => db.ChatGroupMembers.AnyAsync(m => m.GroupId == group && m.AccountId == me, ct);

    static string? CleanName(string? name)
    {
        string n = Portal.Portal.CleanText(name, false);
        return n.Length is < GroupLimits.MinNameLength or > GroupLimits.NameLength ? null : n;
    }

    /// <summary>Why <paramref name="adder"/> cannot put <paramref name="target"/> in a group, or null.</summary>
    async Task<string?> AddBlockAsync(Guid adder, Account target, CancellationToken ct)
    {
        if (target.IsBanned) return "Akun ini tidak bisa dihubungi.";
        if (await db.IsBlockedEitherWayAsync(adder, target.Id, ct)) return "Tidak bisa ditambahkan (ada blokir).";
        bool allows = await db.PlayerProfiles.Where(p => p.AccountId == target.Id).Select(p => (bool?)p.AllowMessages).FirstOrDefaultAsync(ct) ?? true;
        if (!allows) return "Pemain ini menutup pesan.";
        return null;
    }

    // ---------- List ----------

    public async Task<List<GroupSummaryDto>> ListAsync(Guid me, CancellationToken ct)
    {
        var memberships = await db.ChatGroupMembers.AsNoTracking().Where(m => m.AccountId == me).ToListAsync(ct);
        if (memberships.Count == 0) return [];
        var ids = memberships.Select(m => m.GroupId).ToList();
        var groups = await db.ChatGroups.AsNoTracking().Where(g => ids.Contains(g.Id)).ToListAsync(ct);
        var counts = await db.ChatGroupMembers.AsNoTracking().Where(m => ids.Contains(m.GroupId)).GroupBy(m => m.GroupId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var lastIds = groups.Select(g => g.LastMessageId).ToList();
        var last = await db.GroupMessages.AsNoTracking().Where(m => lastIds.Contains(m.Id)).ToDictionaryAsync(m => m.GroupId, ct);
        var blocked = await db.BlockedByAsync(me, ct);
        var unread = await UnreadByGroupAsync(me, memberships, blocked, ct);
        var senders = await db.BriefsAsync(last.Values.Select(m => m.SenderId), ct);
        return groups.Select(g =>
        {
            last.TryGetValue(g.Id, out var m);
            string text = m == null ? "" : m.IsHidden ? "Pesan disembunyikan pengurus." : blocked.Contains(m.SenderId) && m.Kind == "text" ? "Pesan dari pemain yang kamu blokir" : m.Body;
            return new GroupSummaryDto(g.Id, g.Name, g.Icon, counts.GetValueOrDefault(g.Id), text.Length > 80 ? text[..80] + "…" : text,
                m == null || m.Kind != "text" ? null : senders.GetValueOrDefault(m.SenderId)?.Username, m?.SenderId == me && m.Kind == "text",
                g.LastMessageAtUtc, unread.GetValueOrDefault(g.Id));
        }).OrderByDescending(g => g.LastMessageAtUtc).ToList();
    }

    async Task<Dictionary<Guid, int>> UnreadByGroupAsync(Guid me, List<ChatGroupMember> memberships, Guid[] blocked, CancellationToken ct)
    {
        var result = new Dictionary<Guid, int>();
        foreach (var m in memberships)
        {
            int n = await db.GroupMessages.CountAsync(x => x.GroupId == m.GroupId && x.Id > m.LastReadId && x.SenderId != me && x.Kind == "text"
                && !x.IsHidden && !blocked.Contains(x.SenderId), ct);
            if (n > 0) result[m.GroupId] = n;
        }
        return result;
    }

    /// <summary>Unread group messages for the chat badge, and the newest group message id visible to <paramref name="me"/>.</summary>
    public async Task<(int Unread, long LatestId)> StateAsync(Guid me, CancellationToken ct)
    {
        var memberships = await db.ChatGroupMembers.AsNoTracking().Where(m => m.AccountId == me).ToListAsync(ct);
        if (memberships.Count == 0) return (0, 0);
        var ids = memberships.Select(m => m.GroupId).ToList();
        long latest = await db.ChatGroups.Where(g => ids.Contains(g.Id)).MaxAsync(g => (long?)g.LastMessageId, ct) ?? 0;
        var blocked = await db.BlockedByAsync(me, ct);
        int unread = (await UnreadByGroupAsync(me, memberships, blocked, ct)).Values.Sum();
        // Membership itself (added to or removed from a group) also changes what the list shows.
        return (unread, latest + memberships.Count);
    }

    // ---------- Thread ----------

    public async Task<ServiceResult<GroupThreadDto>> ThreadAsync(Guid id, Guid me, long? before, CancellationToken ct)
    {
        var group = await db.ChatGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Id == id, ct);
        if (group == null || !await IsMemberAsync(id, me, ct)) return Missing<GroupThreadDto>();

        var q = db.GroupMessages.AsNoTracking().Where(m => m.GroupId == id);
        if (before != null) q = q.Where(m => m.Id < before.Value);
        var messages = await q.OrderByDescending(m => m.Id).Take(SocialLimits.MessagePageSize + 1).ToListAsync(ct);
        bool older = messages.Count > SocialLimits.MessagePageSize;
        if (older) messages.RemoveAt(messages.Count - 1);
        messages.Reverse();

        var members = await db.ChatGroupMembers.AsNoTracking().Where(m => m.GroupId == id).OrderBy(m => m.JoinedAtUtc).ToListAsync(ct);
        var briefs = await db.BriefsAsync(members.Select(m => m.AccountId).Concat(messages.Select(m => m.SenderId)), ct);
        var blocked = await db.BlockedByAsync(me, ct);
        string? cannot = await ChatService.WriteBlockAsync(db, me, Now, ct);
        return ServiceResult<GroupThreadDto>.Ok(new GroupThreadDto(group.Id, group.Name, group.Icon, group.OwnerId == me,
            members.Select(m => new GroupMemberDto(briefs.GetValueOrDefault(m.AccountId) ?? SocialQueries.Unknown(m.AccountId), m.AccountId == group.OwnerId,
                presence.IsOnline(m.AccountId), m.JoinedAtUtc))
                .OrderByDescending(m => m.IsOwner).ThenByDescending(m => m.Online).ThenBy(m => m.Player.Username).ToList(),
            messages.Select(m => ToDto(m, me, briefs, blocked)).ToList(), older, cannot == null, cannot));
    }

    static GroupMessageDto ToDto(GroupMessage m, Guid me, Dictionary<Guid, PlayerBriefDto> briefs, Guid[] blocked)
    {
        bool fromBlocked = m.Kind == "text" && blocked.Contains(m.SenderId);
        return new GroupMessageDto(m.Id, briefs.GetValueOrDefault(m.SenderId) ?? SocialQueries.Unknown(m.SenderId), m.SenderId == me, m.Kind,
            m.IsHidden || fromBlocked ? "" : m.Body, m.CreatedAtUtc, m.IsHidden, fromBlocked);
    }

    // ---------- Create, rename, delete ----------

    public async Task<ServiceResult<GroupThreadDto>> CreateAsync(GroupCreateRequest request, Guid me, CancellationToken ct)
    {
        string? cannot = await ChatService.WriteBlockAsync(db, me, Now, ct);
        if (cannot != null) return Fail<GroupThreadDto>(403, "write_blocked", cannot);
        string? name = CleanName(request.Name);
        if (name == null)
            return ServiceResult<GroupThreadDto>.Invalid(new Dictionary<string, string[]> { ["name"] = [$"Nama grup {GroupLimits.MinNameLength}–{GroupLimits.NameLength} karakter."] });
        string icon = GroupLimits.Icons.Contains(request.Icon) ? request.Icon! : GroupLimits.Icons[0];
        if (await db.ChatGroups.CountAsync(g => g.OwnerId == me, ct) >= GroupLimits.MaxOwned)
            return Fail<GroupThreadDto>(409, "group_limit", $"Kamu sudah punya {GroupLimits.MaxOwned} grup. Hapus salah satu dulu.");
        var usernames = (request.Members ?? []).Select(u => u?.Trim() ?? "").Where(u => u.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (usernames.Count == 0)
            return ServiceResult<GroupThreadDto>.Invalid(new Dictionary<string, string[]> { ["members"] = ["Pilih minimal satu anggota."] });
        if (usernames.Count > GroupLimits.MaxAddPerRequest)
            return ServiceResult<GroupThreadDto>.Invalid(new Dictionary<string, string[]> { ["members"] = [$"Maksimal {GroupLimits.MaxAddPerRequest} anggota sekaligus."] });

        var now = Now;
        var group = new ChatGroup { Name = name, Icon = icon, OwnerId = me, CreatedAtUtc = now, LastMessageAtUtc = now };
        db.ChatGroups.Add(group);
        db.ChatGroupMembers.Add(new ChatGroupMember { GroupId = group.Id, AccountId = me, JoinedAtUtc = now });
        await db.SaveChangesAsync(ct);
        var meName = (await db.BriefsAsync([me], ct))[me].Username;
        await SystemAsync(group.Id, me, $"{meName} membuat grup \"{name}\".", ct);
        var add = await AddMembersAsync(group.Id, me, usernames, ct);
        if (add.Added.Count == 0)
        {
            // Nobody could join: a group of one is not useful, so undo it and say why.
            await db.ChatGroups.Where(g => g.Id == group.Id).ExecuteDeleteAsync(ct);
            string why = string.Join(" ", add.Skipped.Select(s => $"{s.Username}: {s.Reason}"));
            return Fail<GroupThreadDto>(409, "no_members", $"Tidak ada anggota yang bisa ditambahkan. {why}");
        }
        return await ThreadAsync(group.Id, me, null, ct);
    }

    public async Task<ServiceResult<GroupThreadDto>> UpdateAsync(Guid id, GroupUpdateRequest request, Guid me, CancellationToken ct)
    {
        var group = await db.ChatGroups.SingleOrDefaultAsync(g => g.Id == id, ct);
        if (group == null || !await IsMemberAsync(id, me, ct)) return Missing<GroupThreadDto>();
        if (group.OwnerId != me) return Fail<GroupThreadDto>(403, "not_owner", "Hanya pembuat grup yang bisa mengubah grup.");
        string? name = request.Name == null ? group.Name : CleanName(request.Name);
        if (name == null)
            return ServiceResult<GroupThreadDto>.Invalid(new Dictionary<string, string[]> { ["name"] = [$"Nama grup {GroupLimits.MinNameLength}–{GroupLimits.NameLength} karakter."] });
        if (request.Icon != null && GroupLimits.Icons.Contains(request.Icon)) group.Icon = request.Icon;
        bool renamed = name != group.Name;
        group.Name = name;
        await db.SaveChangesAsync(ct);
        if (renamed)
        {
            var meName = (await db.BriefsAsync([me], ct))[me].Username;
            await SystemAsync(id, me, $"{meName} mengganti nama grup menjadi \"{name}\".", ct);
        }
        else await NotifyMembersAsync(id, ct);
        return await ThreadAsync(id, me, null, ct);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(Guid id, Guid me, CancellationToken ct)
    {
        var group = await db.ChatGroups.AsNoTracking().SingleOrDefaultAsync(g => g.Id == id, ct);
        if (group == null || !await IsMemberAsync(id, me, ct)) return Missing<bool>();
        if (group.OwnerId != me) return Fail<bool>(403, "not_owner", "Hanya pembuat grup yang bisa menghapus grup.");
        var members = await db.ChatGroupMembers.Where(m => m.GroupId == id).Select(m => m.AccountId).ToListAsync(ct);
        await db.ChatGroups.Where(g => g.Id == id).ExecuteDeleteAsync(ct);
        foreach (var m in members) notifier.Notify(m);
        return ServiceResult<bool>.Ok(true);
    }

    // ---------- Members ----------

    public async Task<ServiceResult<GroupAddResultDto>> AddAsync(Guid id, GroupMembersRequest request, Guid me, CancellationToken ct)
    {
        if (!await db.ChatGroups.AnyAsync(g => g.Id == id, ct) || !await IsMemberAsync(id, me, ct)) return Missing<GroupAddResultDto>();
        string? cannot = await ChatService.WriteBlockAsync(db, me, Now, ct);
        if (cannot != null) return Fail<GroupAddResultDto>(403, "write_blocked", cannot);
        var usernames = (request.Usernames ?? []).Select(u => u?.Trim() ?? "").Where(u => u.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (usernames.Count is 0 or > GroupLimits.MaxAddPerRequest)
            return ServiceResult<GroupAddResultDto>.Invalid(new Dictionary<string, string[]> { ["usernames"] = [$"Pilih 1–{GroupLimits.MaxAddPerRequest} pemain."] });
        return ServiceResult<GroupAddResultDto>.Ok(await AddMembersAsync(id, me, usernames, ct));
    }

    async Task<GroupAddResultDto> AddMembersAsync(Guid id, Guid me, List<string> usernames, CancellationToken ct)
    {
        var added = new List<string>();
        var skipped = new List<GroupSkipDto>();
        int count = await db.ChatGroupMembers.CountAsync(m => m.GroupId == id, ct);
        long lastId = await db.ChatGroups.Where(g => g.Id == id).Select(g => g.LastMessageId).SingleAsync(ct);
        foreach (var username in usernames)
        {
            var target = await db.FindPlayerAsync(username, ct);
            if (target == null) { skipped.Add(new(username, "Pemain tidak ditemukan.")); continue; }
            if (await IsMemberAsync(id, target.Id, ct)) { skipped.Add(new(target.Username, "Sudah jadi anggota.")); continue; }
            if (count >= GroupLimits.MaxMembers) { skipped.Add(new(target.Username, $"Grup sudah penuh ({GroupLimits.MaxMembers} anggota).")); continue; }
            string? why = await AddBlockAsync(me, target, ct);
            if (why != null) { skipped.Add(new(target.Username, why)); continue; }
            db.ChatGroupMembers.Add(new ChatGroupMember { GroupId = id, AccountId = target.Id, JoinedAtUtc = Now, LastReadId = lastId });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); skipped.Add(new(target.Username, "Sudah jadi anggota.")); continue; }
            added.Add(target.Username);
            count++;
        }
        if (added.Count > 0)
        {
            var meName = (await db.BriefsAsync([me], ct))[me].Username;
            await SystemAsync(id, me, $"{meName} menambahkan {string.Join(", ", added)}.", ct);
        }
        return new GroupAddResultDto(added, skipped);
    }

    /// <summary>The owner removes a member, or a member (the owner too) leaves. A group left empty is deleted.</summary>
    public async Task<ServiceResult<bool>> RemoveAsync(Guid id, string username, Guid me, CancellationToken ct)
    {
        var group = await db.ChatGroups.SingleOrDefaultAsync(g => g.Id == id, ct);
        if (group == null || !await IsMemberAsync(id, me, ct)) return Missing<bool>();
        var target = await db.FindPlayerAsync(username, ct);
        if (target == null || !await IsMemberAsync(id, target.Id, ct)) return Fail<bool>(404, "member_missing", "Pemain ini bukan anggota grup.");
        bool leaving = target.Id == me;
        if (!leaving && group.OwnerId != me) return Fail<bool>(403, "not_owner", "Hanya pembuat grup yang bisa mengeluarkan anggota.");

        await db.ChatGroupMembers.Where(m => m.GroupId == id && m.AccountId == target.Id).ExecuteDeleteAsync(ct);
        notifier.Notify(target.Id);
        var rest = await db.ChatGroupMembers.Where(m => m.GroupId == id).OrderBy(m => m.JoinedAtUtc).Select(m => m.AccountId).ToListAsync(ct);
        if (rest.Count == 0)
        {
            await db.ChatGroups.Where(g => g.Id == id).ExecuteDeleteAsync(ct);
            return ServiceResult<bool>.Ok(true);
        }
        var names = await db.BriefsAsync([me, target.Id, rest[0]], ct);
        string text = leaving ? $"{names[me].Username} keluar dari grup." : $"{names[me].Username} mengeluarkan {names[target.Id].Username}.";
        if (group.OwnerId == target.Id)
        {
            // The longest-standing member takes over, so the group always has someone to manage it.
            group.OwnerId = rest[0];
            await db.SaveChangesAsync(ct);
            text += $" {names[rest[0]].Username} sekarang pengelola grup.";
        }
        await SystemAsync(id, me, text, ct);
        return ServiceResult<bool>.Ok(true);
    }

    // ---------- Messages ----------

    public async Task<ServiceResult<GroupMessageDto>> SendAsync(Guid id, MessageWriteRequest request, Guid me, CancellationToken ct)
    {
        if (!await db.ChatGroups.AnyAsync(g => g.Id == id, ct) || !await IsMemberAsync(id, me, ct)) return Missing<GroupMessageDto>();
        string? cannot = await ChatService.WriteBlockAsync(db, me, Now, ct);
        if (cannot != null) return Fail<GroupMessageDto>(403, "message_blocked", cannot);
        string body = Portal.Portal.CleanText(request.Body, true);
        if (body.Length is < 1 or > SocialLimits.MessageLength)
            return ServiceResult<GroupMessageDto>.Invalid(new Dictionary<string, string[]> { ["body"] = [$"Pesan 1–{SocialLimits.MessageLength} karakter."] });
        var now = Now;
        int recent = await db.GroupMessages.CountAsync(m => m.SenderId == me && m.Kind == "text" && m.CreatedAtUtc > now.AddMinutes(-1), ct)
            + await db.DirectMessages.CountAsync(m => m.SenderId == me && m.CreatedAtUtc > now.AddMinutes(-1), ct);
        if (recent >= SocialLimits.MessagesPerMinute)
            return ServiceResult<GroupMessageDto>.Fail(429, "message_rate", "Terlalu banyak pesan. Tunggu sebentar.", new Dictionary<string, object?> { ["retryAfterSeconds"] = 30 });

        var message = await AppendAsync(id, me, "text", body, ct);
        await db.ChatGroupMembers.Where(m => m.GroupId == id && m.AccountId == me && m.LastReadId < message.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadId, message.Id), ct);
        var brief = (await db.BriefsAsync([me], ct))[me];
        return ServiceResult<GroupMessageDto>.Ok(new GroupMessageDto(message.Id, brief, true, "text", body, now, false, false));
    }

    public async Task<ServiceResult<bool>> MarkReadAsync(Guid id, Guid me, CancellationToken ct)
    {
        long last = await db.ChatGroups.Where(g => g.Id == id).Select(g => g.LastMessageId).FirstOrDefaultAsync(ct);
        int changed = await db.ChatGroupMembers.Where(m => m.GroupId == id && m.AccountId == me && m.LastReadId < last)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadId, last), ct);
        if (changed > 0) notifier.Notify(me);
        return ServiceResult<bool>.Ok(true);
    }

    Task SystemAsync(Guid id, Guid actor, string text, CancellationToken ct) =>
        AppendAsync(id, actor, "system", text.Length > SocialLimits.MessageLength ? text[..SocialLimits.MessageLength] : text, ct);

    async Task<GroupMessage> AppendAsync(Guid id, Guid sender, string kind, string body, CancellationToken ct)
    {
        var now = Now;
        var message = new GroupMessage { GroupId = id, SenderId = sender, Kind = kind, Body = body, CreatedAtUtc = now };
        db.GroupMessages.Add(message);
        await db.SaveChangesAsync(ct);
        await db.ChatGroups.Where(g => g.Id == id && g.LastMessageId < message.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.LastMessageId, message.Id).SetProperty(g => g.LastMessageAtUtc, now), ct);
        if (kind == "system")
            await db.ChatGroupMembers.Where(m => m.GroupId == id && m.AccountId == sender && m.LastReadId < message.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastReadId, message.Id), ct);
        await NotifyMembersAsync(id, ct);
        return message;
    }

    async Task NotifyMembersAsync(Guid id, CancellationToken ct)
    {
        foreach (var m in await db.ChatGroupMembers.Where(x => x.GroupId == id).Select(x => x.AccountId).ToListAsync(ct)) notifier.Notify(m);
    }
}
