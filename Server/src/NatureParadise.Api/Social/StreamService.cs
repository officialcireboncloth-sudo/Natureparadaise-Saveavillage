using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Social;

public sealed record CommentDto(Guid Id, Guid StatusId, PlayerBriefDto Author, string Body, DateTime CreatedAtUtc, bool CanDelete, bool IsHidden);
public sealed record StatusDto(Guid Id, PlayerBriefDto Author, string Body, string? Mood, string Kind, string? ImageUrl, int LikeCount, bool LikedByMe,
    bool SavedByMe, int CommentCount, List<CommentDto> Comments, DateTime CreatedAtUtc, bool CanDelete, bool IsHidden);
public sealed record StreamPage(List<StatusDto> Items, DateTime? NextBefore, bool CanPost, string? PostBlockedReason);
public sealed record StatusWriteRequest(string? Body, string? Mood, string? Kind = null);
public sealed record StatusSaveRequest(bool Save);
public sealed record StatusSaveResponse(bool SavedByMe);
public sealed record CommentWriteRequest(string? Body);
public sealed record StatusLikeRequest(bool Like);
public sealed record StatusLikeResponse(int LikeCount, bool LikedByMe);
public sealed record SocialReportRequest(string? TargetType, string? TargetId, string? Reason, string? Note);
public sealed record SocialReportDto(long Id, string TargetType, string TargetId, string Excerpt, PlayerBriefDto TargetAuthor, string Reporter,
    string Reason, string? Note, bool ContentHidden, DateTime CreatedAtUtc, DateTime? ResolvedAtUtc, string? Resolution);
public sealed record SocialResolveRequest(bool Hide, string? Resolution);
public sealed record HiddenRequest(bool Hidden);

/// <summary>The Portal Desa stream: short statuses with likes and comments, readable by signed-in players.</summary>
public sealed class StreamService(GameDbContext db, ForumService forum, TimeProvider clock)
{
    DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <param name="feed">"all" (Untukmu), "following" (Mengikuti: me and the players I follow) or "saved" (Disimpan).</param>
    public async Task<StreamPage> FeedAsync(ClaimsPrincipal user, DateTime? before, string? author, CancellationToken ct, string? feed = null)
    {
        var me = user.AccountId();
        bool staff = user.IsStaff();
        var blocked = await db.BlockedByAsync(me, ct);
        var query = db.StatusPosts.AsNoTracking().Where(s => staff || !s.IsHidden);
        if (feed == "following")
            query = query.Where(s => s.AuthorId == me || db.PlayerFollows.Any(f => f.FollowerId == me && f.FolloweeId == s.AuthorId));
        else if (feed == "saved")
            query = query.Where(s => db.StatusBookmarks.Any(b => b.AccountId == me && b.StatusId == s.Id));
        if (!string.IsNullOrWhiteSpace(author))
        {
            var account = await db.FindPlayerAsync(author, ct);
            if (account == null) return new StreamPage([], null, false, null);
            query = query.Where(s => s.AuthorId == account.Id);
        }
        else if (blocked.Length > 0) query = query.Where(s => !blocked.Contains(s.AuthorId));
        if (before != null) query = query.Where(s => s.CreatedAtUtc < before.Value);

        var posts = await query.OrderByDescending(s => s.CreatedAtUtc).Take(SocialLimits.FeedPageSize + 1).ToListAsync(ct);
        bool more = posts.Count > SocialLimits.FeedPageSize;
        if (more) posts.RemoveAt(posts.Count - 1);

        var items = await ToDtosAsync(posts, me, staff, ct);
        string? blockedReason = await forum.WriteBlockAsync(me, user, ct);
        return new StreamPage(items, more ? posts[^1].CreatedAtUtc : null, blockedReason == null, blockedReason);
    }

    /// <summary>One status, for a shared link.</summary>
    public async Task<ServiceResult<StatusDto>> GetAsync(Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        bool staff = user.IsStaff();
        var post = await db.StatusPosts.AsNoTracking().SingleOrDefaultAsync(s => s.Id == id && (staff || !s.IsHidden), ct);
        if (post == null) return ServiceResult<StatusDto>.Fail(404, "status_missing", "Status tidak ditemukan atau sudah dihapus.");
        return ServiceResult<StatusDto>.Ok((await ToDtosAsync([post], user.AccountId(), staff, ct))[0]);
    }

    async Task<List<StatusDto>> ToDtosAsync(List<StatusPost> posts, Guid me, bool staff, CancellationToken ct)
    {
        var ids = posts.Select(p => p.Id).ToList();
        var liked = (await db.StatusLikes.AsNoTracking().Where(l => l.AccountId == me && ids.Contains(l.StatusId)).Select(l => l.StatusId).ToListAsync(ct)).ToHashSet();
        var saved = (await db.StatusBookmarks.AsNoTracking().Where(b => b.AccountId == me && ids.Contains(b.StatusId)).Select(b => b.StatusId).ToListAsync(ct)).ToHashSet();
        var comments = new Dictionary<Guid, List<StatusComment>>();
        foreach (var post in posts.Where(p => p.CommentCount > 0 || staff))
        {
            var latest = await db.StatusComments.AsNoTracking().Where(c => c.StatusId == post.Id && (staff || !c.IsHidden))
                .OrderByDescending(c => c.CreatedAtUtc).Take(SocialLimits.CommentPreview).ToListAsync(ct);
            latest.Reverse();
            comments[post.Id] = latest;
        }
        var briefs = await db.BriefsAsync(posts.Select(p => p.AuthorId).Concat(comments.Values.SelectMany(c => c).Select(c => c.AuthorId)), ct);
        return posts.Select(p => new StatusDto(p.Id, briefs.GetValueOrDefault(p.AuthorId) ?? SocialQueries.Unknown(p.AuthorId), p.Body, p.Mood,
                p.Kind, p.ImageMediaId is { } media ? Portal.Portal.MediaUrl(media) : null,
                p.LikeCount, liked.Contains(p.Id), saved.Contains(p.Id), p.CommentCount,
                comments.GetValueOrDefault(p.Id)?.Select(c => Comment(c, briefs, me, staff)).ToList() ?? [],
                p.CreatedAtUtc, p.AuthorId == me || staff, p.IsHidden))
            .ToList();
    }

    static CommentDto Comment(StatusComment c, Dictionary<Guid, PlayerBriefDto> briefs, Guid me, bool staff) =>
        new(c.Id, c.StatusId, briefs.GetValueOrDefault(c.AuthorId) ?? SocialQueries.Unknown(c.AuthorId), c.Body, c.CreatedAtUtc, c.AuthorId == me || staff, c.IsHidden);

    async Task<ServiceResult<T>?> CheckWriteAsync<T>(ClaimsPrincipal user, bool comment, CancellationToken ct)
    {
        var me = user.AccountId();
        string? blocked = await forum.WriteBlockAsync(me, user, ct);
        if (blocked != null) return ServiceResult<T>.Fail(403, "write_blocked", blocked);
        if (user.IsStaff()) return null;
        int cooldown = comment ? SocialLimits.CommentCooldownSeconds : SocialLimits.StatusCooldownSeconds;
        var since = Now.AddSeconds(-cooldown);
        bool recent = comment
            ? await db.StatusComments.AnyAsync(c => c.AuthorId == me && c.CreatedAtUtc > since, ct)
            : await db.StatusPosts.AnyAsync(s => s.AuthorId == me && s.CreatedAtUtc > since, ct);
        return recent
            ? ServiceResult<T>.Fail(429, "social_cooldown", $"Tunggu {cooldown} detik sebelum menulis lagi.", new Dictionary<string, object?> { ["retryAfterSeconds"] = cooldown })
            : null;
    }

    /// <param name="image">Bytes of an optional gameplay picture; checked by content (PNG, JPEG or WebP only).</param>
    public async Task<ServiceResult<StatusDto>> PostAsync(StatusWriteRequest request, ClaimsPrincipal user, CancellationToken ct, byte[]? image = null)
    {
        if (await CheckWriteAsync<StatusDto>(user, false, ct) is { } refused) return refused;
        var me = user.AccountId();
        string body = Portal.Portal.CleanText(request.Body, true);
        string? mood = string.IsNullOrWhiteSpace(request.Mood) ? null : request.Mood.Trim().ToLowerInvariant();
        string kind = string.IsNullOrWhiteSpace(request.Kind) ? "status" : request.Kind.Trim().ToLowerInvariant();
        var errors = new Dictionary<string, string[]>();
        // A picture may stand on its own; otherwise the status needs text.
        if (body.Length > SocialLimits.StatusLength || (body.Length == 0 && image == null)) errors["body"] = [$"Status 1–{SocialLimits.StatusLength} karakter."];
        if (mood != null && !SocialLimits.Moods.Contains(mood)) errors["mood"] = ["Suasana hati tidak dikenal."];
        if (!SocialLimits.Kinds.Contains(kind)) errors["kind"] = ["Jenis status tidak dikenal."];
        string? type = null;
        if (image != null)
        {
            if (image.Length > MediaEndpoints.MaxBytes) errors["image"] = ["Foto maksimal 2 MB."];
            else if ((type = MediaEndpoints.DetectImageType(image)) == null) errors["image"] = ["Foto harus PNG, JPG atau WebP."];
        }
        if (errors.Count > 0) return ServiceResult<StatusDto>.Invalid(errors);
        if (image != null && !user.IsStaff())
        {
            var dayAgo = Now.AddDays(-1);
            int photos = await db.StatusPosts.CountAsync(s => s.AuthorId == me && s.ImageMediaId != null && s.CreatedAtUtc > dayAgo, ct);
            if (photos >= SocialLimits.PhotosPerDay)
                return ServiceResult<StatusDto>.Fail(429, "photo_limit", $"Maksimal {SocialLimits.PhotosPerDay} foto per hari. Coba lagi besok.");
        }

        var post = new StatusPost { AuthorId = me, Body = body, Mood = mood, Kind = kind, CreatedAtUtc = Now };
        if (image != null)
        {
            var media = new MediaAsset
            {
                UploaderId = me, ContentType = type!, Data = image, SizeBytes = image.Length,
                Sha256 = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(image)), OriginalName = "stream", CreatedAtUtc = Now,
            };
            db.Media.Add(media);
            post.ImageMediaId = media.Id;
        }
        db.StatusPosts.Add(post);
        await db.SaveChangesAsync(ct);
        return ServiceResult<StatusDto>.Ok((await ToDtosAsync([post], post.AuthorId, user.IsStaff(), ct))[0]);
    }

    public async Task<ServiceResult<bool>> DeleteAsync(Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        var post = await db.StatusPosts.SingleOrDefaultAsync(s => s.Id == id, ct);
        if (post == null) return ServiceResult<bool>.Fail(404, "status_missing", "Status tidak ditemukan.");
        bool own = post.AuthorId == user.AccountId();
        if (!own && !user.IsStaff()) return ServiceResult<bool>.Fail(403, "not_yours", "Ini bukan status kamu.");
        if (!own) db.Log(user, "status_delete", "status", id, Excerpt(post.Body), Now, before: new { post.Body });
        db.StatusPosts.Remove(post);
        await db.SaveChangesAsync(ct);
        if (post.ImageMediaId is { } media) await db.Media.Where(m => m.Id == media).ExecuteDeleteAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<StatusLikeResponse>> LikeAsync(Guid id, bool like, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        if (!await db.StatusPosts.AnyAsync(s => s.Id == id && !s.IsHidden, ct)) return ServiceResult<StatusLikeResponse>.Fail(404, "status_missing", "Status tidak ditemukan.");
        if (await db.Accounts.AnyAsync(a => a.Id == me && a.IsBanned, ct)) return ServiceResult<StatusLikeResponse>.Fail(403, "write_blocked", "Akun ini diblokir.");
        bool exists = await db.StatusLikes.AnyAsync(l => l.StatusId == id && l.AccountId == me, ct);
        if (like && !exists)
        {
            db.StatusLikes.Add(new StatusLike { StatusId = id, AccountId = me, CreatedAtUtc = Now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); }
        }
        else if (!like && exists)
            await db.StatusLikes.Where(l => l.StatusId == id && l.AccountId == me).ExecuteDeleteAsync(ct);

        int count = await db.StatusLikes.CountAsync(l => l.StatusId == id, ct);
        await db.StatusPosts.Where(s => s.Id == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.LikeCount, count), ct);
        return ServiceResult<StatusLikeResponse>.Ok(new StatusLikeResponse(count, like));
    }

    public async Task<ServiceResult<StatusSaveResponse>> SaveAsync(Guid id, bool save, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        if (!await db.StatusPosts.AnyAsync(s => s.Id == id && !s.IsHidden, ct)) return ServiceResult<StatusSaveResponse>.Fail(404, "status_missing", "Status tidak ditemukan.");
        bool exists = await db.StatusBookmarks.AnyAsync(b => b.StatusId == id && b.AccountId == me, ct);
        if (save && !exists)
        {
            db.StatusBookmarks.Add(new StatusBookmark { StatusId = id, AccountId = me, CreatedAtUtc = Now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); }
        }
        else if (!save && exists)
            await db.StatusBookmarks.Where(b => b.StatusId == id && b.AccountId == me).ExecuteDeleteAsync(ct);
        return ServiceResult<StatusSaveResponse>.Ok(new StatusSaveResponse(save));
    }

    public async Task<ServiceResult<List<CommentDto>>> CommentsAsync(Guid id, ClaimsPrincipal user, CancellationToken ct)
    {
        bool staff = user.IsStaff();
        if (!await db.StatusPosts.AnyAsync(s => s.Id == id && (staff || !s.IsHidden), ct))
            return ServiceResult<List<CommentDto>>.Fail(404, "status_missing", "Status tidak ditemukan.");
        var list = await db.StatusComments.AsNoTracking().Where(c => c.StatusId == id && (staff || !c.IsHidden))
            .OrderBy(c => c.CreatedAtUtc).Take(500).ToListAsync(ct);
        var briefs = await db.BriefsAsync(list.Select(c => c.AuthorId), ct);
        var me = user.AccountId();
        return ServiceResult<List<CommentDto>>.Ok(list.Select(c => Comment(c, briefs, me, staff)).ToList());
    }

    public async Task<ServiceResult<CommentDto>> CommentAsync(Guid id, CommentWriteRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var post = await db.StatusPosts.SingleOrDefaultAsync(s => s.Id == id && !s.IsHidden, ct);
        if (post == null) return ServiceResult<CommentDto>.Fail(404, "status_missing", "Status tidak ditemukan.");
        var me = user.AccountId();
        if (post.AuthorId != me && await db.PlayerBlocks.AnyAsync(b => b.BlockerId == post.AuthorId && b.BlockedId == me, ct))
            return ServiceResult<CommentDto>.Fail(403, "blocked", "Kamu tidak bisa berkomentar di status pemain ini.");
        if (await CheckWriteAsync<CommentDto>(user, true, ct) is { } refused) return refused;
        string body = Portal.Portal.CleanText(request.Body, true);
        if (body.Length is < 1 or > SocialLimits.CommentLength)
            return ServiceResult<CommentDto>.Invalid(new Dictionary<string, string[]> { ["body"] = [$"Komentar 1–{SocialLimits.CommentLength} karakter."] });

        var comment = new StatusComment { StatusId = id, AuthorId = me, Body = body, CreatedAtUtc = Now };
        db.StatusComments.Add(comment);
        await db.SaveChangesAsync(ct);
        await RecountCommentsAsync(id, ct);
        var briefs = await db.BriefsAsync([me], ct);
        return ServiceResult<CommentDto>.Ok(Comment(comment, briefs, me, user.IsStaff()));
    }

    public async Task<ServiceResult<bool>> DeleteCommentAsync(Guid commentId, ClaimsPrincipal user, CancellationToken ct)
    {
        var comment = await db.StatusComments.SingleOrDefaultAsync(c => c.Id == commentId, ct);
        if (comment == null) return ServiceResult<bool>.Fail(404, "comment_missing", "Komentar tidak ditemukan.");
        var me = user.AccountId();
        // The status owner may also remove comments under their own status.
        bool statusOwner = await db.StatusPosts.AnyAsync(s => s.Id == comment.StatusId && s.AuthorId == me, ct);
        bool own = comment.AuthorId == me;
        if (!own && !statusOwner && !user.IsStaff()) return ServiceResult<bool>.Fail(403, "not_yours", "Ini bukan komentar kamu.");
        if (!own && !statusOwner) db.Log(user, "comment_delete", "status_comment", commentId, Excerpt(comment.Body), Now, before: new { comment.Body });
        db.StatusComments.Remove(comment);
        await db.SaveChangesAsync(ct);
        await RecountCommentsAsync(comment.StatusId, ct);
        return ServiceResult<bool>.Ok(true);
    }

    async Task RecountCommentsAsync(Guid statusId, CancellationToken ct)
    {
        int count = await db.StatusComments.CountAsync(c => c.StatusId == statusId && !c.IsHidden, ct);
        await db.StatusPosts.Where(s => s.Id == statusId).ExecuteUpdateAsync(s => s.SetProperty(p => p.CommentCount, count), ct);
    }

    // ---------- Reports and moderation (statuses, comments and private messages) ----------

    public async Task<ServiceResult<bool>> ReportAsync(SocialReportRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        string type = request.TargetType?.Trim().ToLowerInvariant() ?? "";
        string reason = request.Reason?.Trim().ToLowerInvariant() ?? "";
        if (!SocialLimits.ReportReasons.Contains(reason))
            return ServiceResult<bool>.Invalid(new Dictionary<string, string[]> { ["reason"] = ["Pilih alasan: spam, kasar atau lainnya."] });

        Guid? author = null;
        string targetId = request.TargetId?.Trim() ?? "";
        switch (type)
        {
            case "status" when Guid.TryParse(targetId, out var sid):
                author = await db.StatusPosts.Where(s => s.Id == sid && !s.IsHidden).Select(s => (Guid?)s.AuthorId).FirstOrDefaultAsync(ct);
                targetId = sid.ToString();
                break;
            case "comment" when Guid.TryParse(targetId, out var cid):
                author = await db.StatusComments.Where(c => c.Id == cid && !c.IsHidden).Select(c => (Guid?)c.AuthorId).FirstOrDefaultAsync(ct);
                targetId = cid.ToString();
                break;
            case "message" when long.TryParse(targetId, out var mid):
                // Only the recipient can report a private message: nobody else has seen it.
                author = await db.DirectMessages.Where(m => m.Id == mid && m.RecipientId == me).Select(m => (Guid?)m.SenderId).FirstOrDefaultAsync(ct);
                targetId = mid.ToString();
                break;
            case "groupmessage" when long.TryParse(targetId, out var gid):
                // Only members of the group have seen the message.
                author = await db.GroupMessages.Where(m => m.Id == gid && m.Kind == "text" && !m.IsHidden
                        && db.ChatGroupMembers.Any(x => x.GroupId == m.GroupId && x.AccountId == me))
                    .Select(m => (Guid?)m.SenderId).FirstOrDefaultAsync(ct);
                targetId = gid.ToString();
                break;
        }
        if (author == null) return ServiceResult<bool>.Fail(404, "target_missing", "Yang dilaporkan tidak ditemukan.");
        if (author == me) return ServiceResult<bool>.Fail(400, "own_content", "Tidak bisa melaporkan tulisan sendiri.");

        string note = Portal.Portal.CleanText(request.Note, false);
        db.SocialReports.Add(new SocialReport
        {
            TargetType = type, TargetId = targetId, TargetAuthorId = author.Value, ReporterId = me, Reason = reason,
            Note = note.Length == 0 ? null : note[..Math.Min(300, note.Length)], CreatedAtUtc = Now,
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return ServiceResult<bool>.Fail(409, "already_reported", "Kamu sudah melaporkan ini."); }
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<List<SocialReportDto>> ReportsAsync(bool open, CancellationToken ct)
    {
        var reports = await db.SocialReports.AsNoTracking().Where(r => open ? r.ResolvedAtUtc == null : r.ResolvedAtUtc != null)
            .OrderByDescending(r => r.CreatedAtUtc).Take(200).ToListAsync(ct);
        var briefs = await db.BriefsAsync(reports.SelectMany(r => new[] { r.TargetAuthorId, r.ReporterId }), ct);
        var result = new List<SocialReportDto>();
        foreach (var r in reports)
        {
            var (text, hidden) = await ContentAsync(r.TargetType, r.TargetId, ct);
            result.Add(new SocialReportDto(r.Id, r.TargetType, r.TargetId, Excerpt(text ?? "(sudah dihapus)"),
                briefs.GetValueOrDefault(r.TargetAuthorId) ?? SocialQueries.Unknown(r.TargetAuthorId),
                briefs.GetValueOrDefault(r.ReporterId)?.Username ?? "?", r.Reason, r.Note, hidden, r.CreatedAtUtc, r.ResolvedAtUtc, r.Resolution));
        }
        return result;
    }

    async Task<(string? Text, bool Hidden)> ContentAsync(string type, string id, CancellationToken ct)
    {
        switch (type)
        {
            case "status":
                var s = await db.StatusPosts.AsNoTracking().Where(x => x.Id == Guid.Parse(id)).Select(x => new { x.Body, x.IsHidden }).FirstOrDefaultAsync(ct);
                return (s?.Body, s?.IsHidden ?? true);
            case "comment":
                var c = await db.StatusComments.AsNoTracking().Where(x => x.Id == Guid.Parse(id)).Select(x => new { x.Body, x.IsHidden }).FirstOrDefaultAsync(ct);
                return (c?.Body, c?.IsHidden ?? true);
            case "groupmessage":
                var g = await db.GroupMessages.AsNoTracking().Where(x => x.Id == long.Parse(id)).Select(x => new { x.Body, x.IsHidden }).FirstOrDefaultAsync(ct);
                return (g?.Body, g?.IsHidden ?? true);
            default:
                var m = await db.DirectMessages.AsNoTracking().Where(x => x.Id == long.Parse(id)).Select(x => new { x.Body, x.IsHidden }).FirstOrDefaultAsync(ct);
                return (m?.Body, m?.IsHidden ?? true);
        }
    }

    public async Task<ServiceResult<bool>> ResolveReportAsync(long id, SocialResolveRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var report = await db.SocialReports.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (report == null) return ServiceResult<bool>.Fail(404, "report_missing", "Laporan tidak ditemukan.");
        if (report.ResolvedAtUtc != null) return ServiceResult<bool>.Fail(409, "already_resolved", "Laporan ini sudah ditangani.");
        if (request.Hide) await SetHiddenAsync(report.TargetType, report.TargetId, true, ct);
        string resolution = Portal.Portal.CleanText(request.Resolution, false);
        resolution = resolution.Length == 0 ? (request.Hide ? "Disembunyikan" : "Dibiarkan") : resolution[..Math.Min(200, resolution.Length)];
        // Every open report about the same content is settled together.
        var now = Now;
        var related = await db.SocialReports.Where(r => r.TargetType == report.TargetType && r.TargetId == report.TargetId && r.ResolvedAtUtc == null).ToListAsync(ct);
        foreach (var r in related) { r.ResolvedAtUtc = now; r.ResolvedById = user.AccountId(); r.Resolution = resolution; }
        db.Log(user, "social_report_resolve", report.TargetType, report.TargetId, resolution, now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> HideAsync(string type, string id, bool hidden, ClaimsPrincipal user, CancellationToken ct)
    {
        if (!await SetHiddenAsync(type, id, hidden, ct)) return ServiceResult<bool>.Fail(404, "target_missing", "Tidak ditemukan.");
        db.Log(user, hidden ? "social_hide" : "social_unhide", type, id, null, Now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    async Task<bool> SetHiddenAsync(string type, string id, bool hidden, CancellationToken ct)
    {
        int changed;
        switch (type)
        {
            case "status" when Guid.TryParse(id, out var sid):
                changed = await db.StatusPosts.Where(s => s.Id == sid).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsHidden, hidden), ct);
                break;
            case "comment" when Guid.TryParse(id, out var cid):
                var statusId = await db.StatusComments.Where(c => c.Id == cid).Select(c => (Guid?)c.StatusId).FirstOrDefaultAsync(ct);
                changed = await db.StatusComments.Where(c => c.Id == cid).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsHidden, hidden), ct);
                if (statusId != null) await RecountCommentsAsync(statusId.Value, ct);
                break;
            case "message" when long.TryParse(id, out var mid):
                changed = await db.DirectMessages.Where(m => m.Id == mid).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsHidden, hidden), ct);
                break;
            case "groupmessage" when long.TryParse(id, out var gid):
                changed = await db.GroupMessages.Where(m => m.Id == gid && m.Kind == "text").ExecuteUpdateAsync(s => s.SetProperty(p => p.IsHidden, hidden), ct);
                break;
            default: return false;
        }
        return changed > 0;
    }

    static string Excerpt(string text) => text.Length > 160 ? text[..160] + "…" : text;
}
