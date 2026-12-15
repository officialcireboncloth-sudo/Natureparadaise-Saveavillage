using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Social;

public sealed record MessageDto(long Id, bool Mine, string Body, DateTime CreatedAtUtc, bool Read, bool IsHidden);
public sealed record ConversationDto(PlayerBriefDto With, string LastMessage, bool LastMine, DateTime LastMessageAtUtc, int Unread);
public sealed record ChatThreadDto(PlayerBriefDto With, List<MessageDto> Messages, bool HasOlder, bool CanSend, string? SendBlockedReason, bool BlockedByMe);
public sealed record MessageWriteRequest(string? Body);
/// <summary><see cref="Unread"/> counts private and group messages; <see cref="GroupLatestId"/> changes when any of the player's groups does.</summary>
public sealed record ChatUpdatesDto(long LatestId, int Unread, long GroupLatestId = 0);
public sealed record BlockRequest(bool Blocked);

/// <summary>
/// Wakes waiting long-poll requests when a player receives a message. One server instance is assumed
/// (the VPS runs one); with several, a waiting client still sees new messages on its next poll.
/// </summary>
public sealed class ChatNotifier
{
    readonly ConcurrentDictionary<Guid, TaskCompletionSource> waiting = new();

    public void Notify(Guid accountId)
    {
        if (waiting.TryRemove(accountId, out var signal)) signal.TrySetResult();
    }

    public async Task WaitAsync(Guid accountId, TimeSpan timeout, CancellationToken ct)
    {
        var signal = waiting.GetOrAdd(accountId, _ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));
        try { await signal.Task.WaitAsync(timeout, ct); }
        catch (TimeoutException) { }
        catch (OperationCanceledException) { }
    }
}

public sealed class ChatService(GameDbContext db, ChatNotifier notifier, GroupChatService groups, TimeProvider clock)
{
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Why <paramref name="from"/> cannot message <paramref name="to"/>, or null.</summary>
    public static async Task<string?> SendBlockAsync(GameDbContext db, Guid from, Guid to, CancellationToken ct)
    {
        if (from == to) return "Tidak bisa mengirim pesan ke diri sendiri.";
        var target = await db.Accounts.AsNoTracking().Where(a => a.Id == to).Select(a => new { a.IsBanned }).FirstOrDefaultAsync(ct);
        if (target == null || target.IsBanned) return "Pemain ini tidak bisa dihubungi.";
        if (await db.PlayerBlocks.AnyAsync(b => b.BlockerId == from && b.BlockedId == to, ct)) return "Kamu memblokir pemain ini. Buka blokir untuk mengirim pesan.";
        if (await db.PlayerBlocks.AnyAsync(b => b.BlockerId == to && b.BlockedId == from, ct)) return "Pemain ini tidak menerima pesan darimu.";
        bool allows = await db.PlayerProfiles.Where(p => p.AccountId == to).Select(p => (bool?)p.AllowMessages).FirstOrDefaultAsync(ct) ?? true;
        if (!allows)
        {
            // Someone who turned messages off can still be answered in a chat they started.
            bool theyWrote = await db.DirectMessages.AnyAsync(m => m.SenderId == to && m.RecipientId == from, ct);
            if (!theyWrote) return "Pemain ini menutup pesan pribadi.";
        }
        return null;
    }

    static (Guid Low, Guid High) Pair(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);

    public async Task<List<ConversationDto>> ConversationsAsync(Guid me, CancellationToken ct)
    {
        var convs = await db.Conversations.AsNoTracking().Where(c => c.LowId == me || c.HighId == me)
            .OrderByDescending(c => c.LastMessageAtUtc).Take(100).ToListAsync(ct);
        var ids = convs.Select(c => c.Id).ToList();
        var last = await db.DirectMessages.AsNoTracking().Where(m => ids.Contains(m.ConversationId) && convs.Select(c => c.LastMessageId).Contains(m.Id))
            .Select(m => new { m.ConversationId, m.Body, m.SenderId, m.IsHidden }).ToListAsync(ct);
        var unread = await db.DirectMessages.AsNoTracking().Where(m => m.RecipientId == me && m.ReadAtUtc == null && !m.IsHidden)
            .GroupBy(m => m.ConversationId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, ct);
        var briefs = await db.BriefsAsync(convs.Select(c => c.LowId == me ? c.HighId : c.LowId), ct);
        return convs.Select(c =>
        {
            var other = c.LowId == me ? c.HighId : c.LowId;
            var m = last.FirstOrDefault(x => x.ConversationId == c.Id);
            string text = m == null ? "" : m.IsHidden ? "Pesan disembunyikan pengurus." : m.Body;
            return new ConversationDto(briefs.GetValueOrDefault(other) ?? SocialQueries.Unknown(other), text.Length > 80 ? text[..80] + "…" : text,
                m?.SenderId == me, c.LastMessageAtUtc, unread.GetValueOrDefault(c.Id));
        }).ToList();
    }

    public async Task<ServiceResult<ChatThreadDto>> ThreadAsync(string username, Guid me, long? before, CancellationToken ct)
    {
        var other = await db.FindPlayerAsync(username, ct);
        if (other == null) return ServiceResult<ChatThreadDto>.Fail(404, "player_missing", "Pemain tidak ditemukan.");
        var (low, high) = Pair(me, other.Id);
        var conv = await db.Conversations.AsNoTracking().SingleOrDefaultAsync(c => c.LowId == low && c.HighId == high, ct);
        var messages = new List<DirectMessage>();
        bool older = false;
        if (conv != null)
        {
            var q = db.DirectMessages.AsNoTracking().Where(m => m.ConversationId == conv.Id);
            if (before != null) q = q.Where(m => m.Id < before.Value);
            messages = await q.OrderByDescending(m => m.Id).Take(SocialLimits.MessagePageSize + 1).ToListAsync(ct);
            older = messages.Count > SocialLimits.MessagePageSize;
            if (older) messages.RemoveAt(messages.Count - 1);
            messages.Reverse();
        }
        var brief = (await db.BriefsAsync([other.Id], ct))[other.Id];
        string? blocked = await SendBlockAsync(db, me, other.Id, ct) ?? await BannedOrMutedAsync(me, ct);
        bool blockedByMe = await db.PlayerBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == other.Id, ct);
        return ServiceResult<ChatThreadDto>.Ok(new ChatThreadDto(brief,
            messages.Select(m => new MessageDto(m.Id, m.SenderId == me, m.IsHidden ? "" : m.Body, m.CreatedAtUtc, m.ReadAtUtc != null, m.IsHidden)).ToList(),
            older, blocked == null, blocked, blockedByMe));
    }

    /// <summary>Chat follows the forum's ban and mute, but not its new-account wait: new players should be able to ask for help.</summary>
    Task<string?> BannedOrMutedAsync(Guid me, CancellationToken ct) => WriteBlockAsync(db, me, Now, ct);

    /// <summary>Why <paramref name="me"/> may not write messages at all (ban or mute), or null. Shared with group chat.</summary>
    public static async Task<string?> WriteBlockAsync(GameDbContext db, Guid me, DateTime now, CancellationToken ct)
    {
        var a = await db.Accounts.AsNoTracking().Where(x => x.Id == me).Select(x => new { x.IsBanned, x.ForumMutedUntilUtc }).SingleAsync(ct);
        if (a.IsBanned) return "Akun ini diblokir.";
        if (a.ForumMutedUntilUtc > now) return $"Kamu dilarang menulis sampai {a.ForumMutedUntilUtc.Value.AddHours(7):dd-MM-yyyy HH:mm} WIB.";
        return null;
    }

    public async Task<ServiceResult<MessageDto>> SendAsync(string username, MessageWriteRequest request, Guid me, CancellationToken ct)
    {
        var other = await db.FindPlayerAsync(username, ct);
        if (other == null) return ServiceResult<MessageDto>.Fail(404, "player_missing", "Pemain tidak ditemukan.");
        string? blocked = await SendBlockAsync(db, me, other.Id, ct) ?? await BannedOrMutedAsync(me, ct);
        if (blocked != null) return ServiceResult<MessageDto>.Fail(403, "message_blocked", blocked);
        string body = Portal.Portal.CleanText(request.Body, true);
        if (body.Length is < 1 or > SocialLimits.MessageLength)
            return ServiceResult<MessageDto>.Invalid(new Dictionary<string, string[]> { ["body"] = [$"Pesan 1–{SocialLimits.MessageLength} karakter."] });
        var now = Now;
        if (await db.DirectMessages.CountAsync(m => m.SenderId == me && m.CreatedAtUtc > now.AddMinutes(-1), ct) >= SocialLimits.MessagesPerMinute)
            return ServiceResult<MessageDto>.Fail(429, "message_rate", "Terlalu banyak pesan. Tunggu sebentar.", new Dictionary<string, object?> { ["retryAfterSeconds"] = 30 });

        var (low, high) = Pair(me, other.Id);
        var conv = await db.Conversations.SingleOrDefaultAsync(c => c.LowId == low && c.HighId == high, ct);
        if (conv == null)
        {
            db.Conversations.Add(conv = new Conversation { LowId = low, HighId = high, LastMessageAtUtc = now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException)
            {
                // Both players wrote the first message at the same moment.
                db.ChangeTracker.Clear();
                conv = await db.Conversations.SingleAsync(c => c.LowId == low && c.HighId == high, ct);
            }
        }
        var message = new DirectMessage { ConversationId = conv.Id, SenderId = me, RecipientId = other.Id, Body = body, CreatedAtUtc = now };
        db.DirectMessages.Add(message);
        await db.SaveChangesAsync(ct);
        await db.Conversations.Where(c => c.Id == conv.Id && c.LastMessageId < message.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.LastMessageId, message.Id).SetProperty(c => c.LastMessageAtUtc, now), ct);
        notifier.Notify(other.Id);
        notifier.Notify(me); // the sender's other tabs
        return ServiceResult<MessageDto>.Ok(new MessageDto(message.Id, true, body, now, false, false));
    }

    public async Task<ServiceResult<bool>> MarkReadAsync(string username, Guid me, CancellationToken ct)
    {
        var other = await db.FindPlayerAsync(username, ct);
        if (other == null) return ServiceResult<bool>.Fail(404, "player_missing", "Pemain tidak ditemukan.");
        int changed = await db.DirectMessages.Where(m => m.SenderId == other.Id && m.RecipientId == me && m.ReadAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ReadAtUtc, Now), ct);
        if (changed > 0) { notifier.Notify(other.Id); notifier.Notify(me); }
        return ServiceResult<bool>.Ok(true);
    }

    /// <summary>
    /// Long poll: answers at once when there is a message newer than <paramref name="after"/> (or a read receipt),
    /// otherwise waits up to 25 seconds for one.
    /// </summary>
    public async Task<ChatUpdatesDto> UpdatesAsync(Guid me, long after, int unreadSeen, bool wait, CancellationToken ct, long groupAfter = -1)
    {
        var state = await StateAsync(me, ct);
        if (wait && state.LatestId <= after && state.Unread == unreadSeen && (groupAfter < 0 || state.GroupLatestId == groupAfter))
        {
            await notifier.WaitAsync(me, TimeSpan.FromSeconds(25), ct);
            if (!ct.IsCancellationRequested) state = await StateAsync(me, ct);
        }
        return state;
    }

    async Task<ChatUpdatesDto> StateAsync(Guid me, CancellationToken ct)
    {
        var (groupUnread, groupLatest) = await groups.StateAsync(me, ct);
        return new(
            await db.DirectMessages.Where(m => m.RecipientId == me || m.SenderId == me).MaxAsync(m => (long?)m.Id, ct) ?? 0,
            await db.DirectMessages.CountAsync(m => m.RecipientId == me && m.ReadAtUtc == null && !m.IsHidden, ct) + groupUnread,
            groupLatest);
    }

    public async Task<ServiceResult<bool>> BlockAsync(string username, bool blocked, Guid me, CancellationToken ct)
    {
        var other = await db.FindPlayerAsync(username, ct);
        if (other == null) return ServiceResult<bool>.Fail(404, "player_missing", "Pemain tidak ditemukan.");
        if (other.Id == me) return ServiceResult<bool>.Fail(400, "self", "Tidak bisa memblokir diri sendiri.");
        bool exists = await db.PlayerBlocks.AnyAsync(b => b.BlockerId == me && b.BlockedId == other.Id, ct);
        if (blocked && !exists)
        {
            db.PlayerBlocks.Add(new PlayerBlock { BlockerId = me, BlockedId = other.Id, CreatedAtUtc = Now });
            try { await db.SaveChangesAsync(ct); } catch (DbUpdateException) { }
        }
        else if (!blocked && exists)
            await db.PlayerBlocks.Where(b => b.BlockerId == me && b.BlockedId == other.Id).ExecuteDeleteAsync(ct);
        return ServiceResult<bool>.Ok(blocked);
    }

    public async Task<List<PlayerBriefDto>> BlocksAsync(Guid me, CancellationToken ct)
    {
        var ids = await db.BlockedByAsync(me, ct);
        var briefs = await db.BriefsAsync(ids, ct);
        return ids.Where(briefs.ContainsKey).Select(id => briefs[id]).ToList();
    }
}
