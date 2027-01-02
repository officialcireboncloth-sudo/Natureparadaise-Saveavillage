using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Portal;

public sealed record CategoryDto(int Id, string Slug, string Name, string Description, int SortOrder, bool StaffOnlyThreads, bool IsBugReports,
    int ThreadCount, int PostCount, ThreadBriefDto? LastThread);
public sealed record ThreadBriefDto(Guid Id, string Title, DateTime LastPostAtUtc, string LastPostAuthor);
public sealed record ThreadSummaryDto(Guid Id, int CategoryId, string CategorySlug, string Title, AuthorDto Author, bool IsPinned, bool IsLocked,
    bool IsHidden, string? BugStatus, int ReplyCount, DateTime CreatedAtUtc, DateTime LastPostAtUtc, string LastPostAuthor);
public sealed record ThreadListResponse(CategoryDto Category, int Total, int Page, int PageSize, List<ThreadSummaryDto> Threads);
public sealed record PostDto(Guid Id, AuthorDto Author, bool IsOpening, string? Body, int LikeCount, bool LikedByMe, bool IsHidden, string? HiddenReason,
    DateTime CreatedAtUtc, DateTime? EditedAtUtc, bool CanEdit, bool CanDelete);
public sealed record ThreadResponse(ThreadSummaryDto Thread, int Total, int Page, int PageSize, List<PostDto> Posts, bool CanReply, string? ReplyBlockedReason);
public sealed record NewThreadRequest(string? Title, string? Body);
public sealed record PostWriteRequest(string? Body);
public sealed record ReportRequest(string? Reason, string? Note);
public sealed record ThreadModerationRequest(bool? Pinned, bool? Locked, bool? Hidden, string? BugStatus, int? CategoryId, string? Note);
public sealed record PostHideRequest(bool Hidden, string? Reason);
public sealed record ReportDto(long Id, Guid PostId, Guid ThreadId, string ThreadTitle, string PostExcerpt, AuthorDto PostAuthor, string Reporter,
    string Reason, string? Note, DateTime CreatedAtUtc, DateTime? ResolvedAtUtc, string? Resolution);
public sealed record ResolveReportRequest(string? Resolution, bool HidePost);
public sealed record MuteRequest(int Hours, string? Reason);
public sealed record ModerationLogDto(long Id, string Actor, string Action, string TargetType, string TargetId, string? Note, DateTime CreatedAtUtc);
public sealed record LikeResponse(int LikeCount, bool LikedByMe);

/// <summary>
/// Forum rules: anyone may read; writing needs an account that is not banned or muted, old enough
/// (or one that already played), and that respects the posting cooldowns. Hidden content is visible to staff only.
/// </summary>
public sealed class ForumService(GameDbContext db, TimeProvider clock)
{
    public const int ThreadPageSize = 20, PostPageSize = 20;
    public const int EditWindowMinutes = 15;
    public const int TitleMin = 5, TitleMax = 120, BodyMin = 2, BodyMax = 10_000;
    static readonly string[] ReportReasons = ["spam", "kasar", "lainnya"];

    DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Reading ----------

    public async Task<List<CategoryDto>> CategoriesAsync(bool staff, CancellationToken ct)
    {
        var categories = await db.ForumCategories.AsNoTracking().OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToListAsync(ct);
        var result = new List<CategoryDto>();
        foreach (var c in categories) result.Add(await CategoryDtoAsync(c, staff, ct));
        return result;
    }

    async Task<CategoryDto> CategoryDtoAsync(ForumCategory c, bool staff, CancellationToken ct)
    {
        var threads = db.ForumThreads.AsNoTracking().Where(t => t.CategoryId == c.Id && (staff || !t.IsHidden));
        var last = await threads.OrderByDescending(t => t.LastPostAtUtc)
            .Select(t => new ThreadBriefDto(t.Id, t.Title, t.LastPostAtUtc,
                db.Accounts.Where(a => a.Id == t.LastPostAuthorId).Select(a => a.Username).FirstOrDefault() ?? "?"))
            .FirstOrDefaultAsync(ct);
        int threadCount = await threads.CountAsync(ct);
        int replies = await threads.SumAsync(t => (int?)t.ReplyCount, ct) ?? 0;
        return new CategoryDto(c.Id, c.Slug, c.Name, c.Description, c.SortOrder, c.StaffOnlyThreads, c.IsBugReports, threadCount, threadCount + replies, last);
    }

    public async Task<ServiceResult<ThreadListResponse>> ThreadsAsync(string slug, bool staff, int page, string? sort, string? q, CancellationToken ct)
    {
        var category = await db.ForumCategories.AsNoTracking().SingleOrDefaultAsync(c => c.Slug == slug, ct);
        if (category == null) return ServiceResult<ThreadListResponse>.Fail(404, "category_missing", "Kategori tidak ditemukan.");

        var threads = db.ForumThreads.AsNoTracking().Where(t => t.CategoryId == category.Id && (staff || !t.IsHidden));
        string term = Portal.CleanText(q, false);
        if (term.Length > 0) threads = threads.Where(t => t.Title.ToLower().Contains(term.ToLower()));
        threads = sort == "new"
            ? threads.OrderByDescending(t => t.IsPinned).ThenByDescending(t => t.CreatedAtUtc)
            : threads.OrderByDescending(t => t.IsPinned).ThenByDescending(t => t.LastPostAtUtc);

        int p = Math.Max(0, page);
        int total = await threads.CountAsync(ct);
        var rows = await Summaries(threads.Skip(p * ThreadPageSize).Take(ThreadPageSize)).ToListAsync(ct);
        return ServiceResult<ThreadListResponse>.Ok(new ThreadListResponse(await CategoryDtoAsync(category, staff, ct), total, p, ThreadPageSize, rows));
    }

    public Task<List<ThreadSummaryDto>> RecentByAuthorAsync(Guid authorId, CancellationToken ct) =>
        Summaries(db.ForumThreads.AsNoTracking().Where(t => t.AuthorId == authorId && !t.IsHidden).OrderByDescending(t => t.CreatedAtUtc).Take(10)).ToListAsync(ct);

    public Task<List<ThreadSummaryDto>> RecentAsync(int count, CancellationToken ct) =>
        Summaries(db.ForumThreads.AsNoTracking().Where(t => !t.IsHidden).OrderByDescending(t => t.LastPostAtUtc).Take(count)).ToListAsync(ct);

    public async Task<ServiceResult<ThreadResponse>> ThreadAsync(Guid id, ClaimsPrincipal user, int page, CancellationToken ct)
    {
        bool staff = user.IsStaff();
        Guid? me = user.Identity?.IsAuthenticated == true ? user.AccountId() : null;
        var thread = await Summaries(db.ForumThreads.AsNoTracking().Where(t => t.Id == id && (staff || !t.IsHidden))).SingleOrDefaultAsync(ct);
        if (thread == null) return ServiceResult<ThreadResponse>.Fail(404, "thread_missing", "Thread tidak ditemukan.");

        var posts = db.ForumPosts.AsNoTracking().Where(p => p.ThreadId == id).OrderBy(p => p.CreatedAtUtc).ThenBy(p => !p.IsOpening);
        int total = await posts.CountAsync(ct);
        int pages = Math.Max(1, (total + PostPageSize - 1) / PostPageSize);
        int pageIndex = page < 0 ? pages - 1 : Math.Min(page, pages - 1);
        var rows = await posts.Skip(pageIndex * PostPageSize).Take(PostPageSize)
            .Select(p => new
            {
                Post = p,
                Author = db.Accounts.Where(a => a.Id == p.AuthorId).Select(a => new AuthorDto(a.Id, a.Username, a.Role.ToString())).FirstOrDefault(),
                Liked = me != null && db.ForumLikes.Any(l => l.PostId == p.Id && l.AccountId == me),
            })
            .ToListAsync(ct);

        var now = Now;
        var dtos = rows.Select(r =>
        {
            bool mine = me == r.Post.AuthorId;
            bool showBody = !r.Post.IsHidden || staff;
            return new PostDto(r.Post.Id, r.Author ?? new AuthorDto(r.Post.AuthorId, "?", "Player"), r.Post.IsOpening,
                showBody ? r.Post.Body : null, r.Post.LikeCount, r.Liked, r.Post.IsHidden, r.Post.HiddenReason,
                r.Post.CreatedAtUtc, r.Post.EditedAtUtc,
                CanEdit: !r.Post.IsHidden && (staff || mine && now - r.Post.CreatedAtUtc < TimeSpan.FromMinutes(EditWindowMinutes)),
                CanDelete: !r.Post.IsHidden && (staff || mine));
        }).ToList();

        string? blocked = me == null ? "Masuk untuk membalas." : thread.IsLocked && !staff ? "Thread ini dikunci." : await WriteBlockAsync(me.Value, user, ct);
        return ServiceResult<ThreadResponse>.Ok(new ThreadResponse(thread, total, pageIndex, PostPageSize, dtos, blocked == null, blocked));
    }

    IQueryable<ThreadSummaryDto> Summaries(IQueryable<ForumThread> threads) =>
        threads.Select(t => new ThreadSummaryDto(t.Id, t.CategoryId,
            db.ForumCategories.Where(c => c.Id == t.CategoryId).Select(c => c.Slug).FirstOrDefault() ?? "",
            t.Title,
            db.Accounts.Where(a => a.Id == t.AuthorId).Select(a => new AuthorDto(a.Id, a.Username, a.Role.ToString())).FirstOrDefault()
                ?? new AuthorDto(t.AuthorId, "?", "Player"),
            t.IsPinned, t.IsLocked, t.IsHidden, t.BugStatus, t.ReplyCount, t.CreatedAtUtc, t.LastPostAtUtc,
            db.Accounts.Where(a => a.Id == t.LastPostAuthorId).Select(a => a.Username).FirstOrDefault() ?? "?"));

    // ---------- Writing ----------

    /// <summary>Null when the account may write; otherwise the Indonesian reason.</summary>
    public async Task<string?> WriteBlockAsync(Guid accountId, ClaimsPrincipal user, CancellationToken ct)
    {
        var account = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId)
            .Select(a => new { a.IsBanned, a.CreatedAtUtc, a.ForumMutedUntilUtc, a.ForumMuteReason }).SingleOrDefaultAsync(ct);
        if (account == null || account.IsBanned) return "Akun ini diblokir.";
        if (account.ForumMutedUntilUtc > Now)
            return $"Kamu dilarang menulis di forum sampai {account.ForumMutedUntilUtc.Value.AddHours(7):dd-MM-yyyy HH:mm} WIB" +
                   (string.IsNullOrEmpty(account.ForumMuteReason) ? "." : $": {account.ForumMuteReason}");
        if (user.IsStaff()) return null;

        var settings = await db.PortalSettingsAsync(ct);
        bool oldEnough = Now - account.CreatedAtUtc >= TimeSpan.FromHours(settings.ForumMinAccountAgeHours);
        if (!oldEnough && !await db.CloudSaves.AnyAsync(s => s.AccountId == accountId, ct))
            return $"Akun baru bisa menulis di forum setelah {settings.ForumMinAccountAgeHours} jam, atau setelah bermain game sekali.";
        return null;
    }

    async Task<ServiceResult<T>?> CheckWriteAsync<T>(Guid me, ClaimsPrincipal user, bool thread, CancellationToken ct)
    {
        string? blocked = await WriteBlockAsync(me, user, ct);
        if (blocked != null) return ServiceResult<T>.Fail(403, "forum_write_blocked", blocked);
        if (user.IsStaff()) return null;

        var settings = await db.PortalSettingsAsync(ct);
        int cooldown = thread ? settings.ThreadCooldownSeconds : settings.ReplyCooldownSeconds;
        var since = Now.AddSeconds(-cooldown);
        bool recent = thread
            ? await db.ForumThreads.AnyAsync(t => t.AuthorId == me && t.CreatedAtUtc > since, ct)
            : await db.ForumPosts.AnyAsync(p => p.AuthorId == me && p.CreatedAtUtc > since, ct);
        return recent
            ? ServiceResult<T>.Fail(429, "forum_cooldown", $"Tunggu {cooldown} detik sebelum menulis lagi.", new Dictionary<string, object?> { ["retryAfterSeconds"] = cooldown })
            : null;
    }

    static Dictionary<string, string[]> ValidateBody(string body, Dictionary<string, string[]>? errors = null)
    {
        errors ??= new();
        if (body.Length is < BodyMin or > BodyMax) errors["body"] = [$"Isi {BodyMin}–{BodyMax:N0} karakter."];
        return errors;
    }

    public async Task<ServiceResult<ThreadSummaryDto>> CreateThreadAsync(string slug, NewThreadRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        var category = await db.ForumCategories.AsNoTracking().SingleOrDefaultAsync(c => c.Slug == slug, ct);
        if (category == null) return ServiceResult<ThreadSummaryDto>.Fail(404, "category_missing", "Kategori tidak ditemukan.");
        if (category.StaffOnlyThreads && !user.IsStaff())
            return ServiceResult<ThreadSummaryDto>.Fail(403, "staff_only", "Hanya pengurus desa yang bisa membuat thread di kategori ini.");
        if (await CheckWriteAsync<ThreadSummaryDto>(me, user, thread: true, ct) is { } refused) return refused;

        string title = Portal.CleanText(request.Title, false);
        string body = Portal.CleanText(request.Body, true);
        var errors = ValidateBody(body);
        if (title.Length is < TitleMin or > TitleMax) errors["title"] = [$"Judul {TitleMin}–{TitleMax} karakter."];
        if (errors.Count > 0) return ServiceResult<ThreadSummaryDto>.Invalid(errors);

        var now = Now;
        var thread = new ForumThread
        {
            CategoryId = category.Id, AuthorId = me, Title = title, CreatedAtUtc = now, LastPostAtUtc = now, LastPostAuthorId = me,
            BugStatus = category.IsBugReports ? BugStatus.New : null,
        };
        db.ForumThreads.Add(thread);
        db.ForumPosts.Add(new ForumPost { ThreadId = thread.Id, AuthorId = me, IsOpening = true, Body = body, CreatedAtUtc = now });
        await db.SaveChangesAsync(ct);
        return ServiceResult<ThreadSummaryDto>.Ok(await Summaries(db.ForumThreads.AsNoTracking().Where(t => t.Id == thread.Id)).SingleAsync(ct));
    }

    public async Task<ServiceResult<PostDto>> ReplyAsync(Guid threadId, PostWriteRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        bool staff = user.IsStaff();
        var thread = await db.ForumThreads.SingleOrDefaultAsync(t => t.Id == threadId && (staff || !t.IsHidden), ct);
        if (thread == null) return ServiceResult<PostDto>.Fail(404, "thread_missing", "Thread tidak ditemukan.");
        if (thread.IsLocked && !staff) return ServiceResult<PostDto>.Fail(403, "thread_locked", "Thread ini dikunci.");
        if (await CheckWriteAsync<PostDto>(me, user, thread: false, ct) is { } refused) return refused;

        string body = Portal.CleanText(request.Body, true);
        var errors = ValidateBody(body);
        if (errors.Count > 0) return ServiceResult<PostDto>.Invalid(errors);

        var now = Now;
        var post = new ForumPost { ThreadId = threadId, AuthorId = me, Body = body, CreatedAtUtc = now };
        db.ForumPosts.Add(post);
        thread.ReplyCount++;
        thread.LastPostAtUtc = now;
        thread.LastPostAuthorId = me;
        await db.SaveChangesAsync(ct);
        var author = await db.Accounts.AsNoTracking().Where(a => a.Id == me).Select(a => new AuthorDto(a.Id, a.Username, a.Role.ToString())).SingleAsync(ct);
        return ServiceResult<PostDto>.Ok(new PostDto(post.Id, author, false, body, 0, false, false, null, now, null, true, true));
    }

    public async Task<ServiceResult<PostDto>> EditAsync(Guid postId, PostWriteRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        bool staff = user.IsStaff();
        var post = await db.ForumPosts.SingleOrDefaultAsync(p => p.Id == postId, ct);
        if (post == null || post.IsHidden && !staff) return ServiceResult<PostDto>.Fail(404, "post_missing", "Postingan tidak ditemukan.");
        if (!staff)
        {
            if (post.AuthorId != me) return ServiceResult<PostDto>.Fail(403, "not_author", "Kamu hanya bisa menyunting postingan sendiri.");
            if (Now - post.CreatedAtUtc >= TimeSpan.FromMinutes(EditWindowMinutes))
                return ServiceResult<PostDto>.Fail(403, "edit_window_closed", $"Postingan hanya bisa disunting {EditWindowMinutes} menit setelah dikirim.");
            if (await WriteBlockAsync(me, user, ct) is { } blocked) return ServiceResult<PostDto>.Fail(403, "forum_write_blocked", blocked);
        }

        string body = Portal.CleanText(request.Body, true);
        var errors = ValidateBody(body);
        if (errors.Count > 0) return ServiceResult<PostDto>.Invalid(errors);
        post.Body = body;
        post.EditedAtUtc = Now;
        if (staff && post.AuthorId != me) db.Log(user, "post_edit", "post", post.Id, null, Now);
        await db.SaveChangesAsync(ct);

        var author = await db.Accounts.AsNoTracking().Where(a => a.Id == post.AuthorId).Select(a => new AuthorDto(a.Id, a.Username, a.Role.ToString())).SingleAsync(ct);
        bool liked = await db.ForumLikes.AnyAsync(l => l.PostId == post.Id && l.AccountId == me, ct);
        return ServiceResult<PostDto>.Ok(new PostDto(post.Id, author, post.IsOpening, post.Body, post.LikeCount, liked, post.IsHidden, post.HiddenReason,
            post.CreatedAtUtc, post.EditedAtUtc, true, true));
    }

    /// <summary>Authors "delete" by hiding (kept for moderation). Deleting the opening post hides the whole thread.</summary>
    public async Task<ServiceResult<bool>> DeleteAsync(Guid postId, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        bool staff = user.IsStaff();
        var post = await db.ForumPosts.SingleOrDefaultAsync(p => p.Id == postId && !p.IsHidden, ct);
        if (post == null) return ServiceResult<bool>.Fail(404, "post_missing", "Postingan tidak ditemukan.");
        if (post.AuthorId != me && !staff) return ServiceResult<bool>.Fail(403, "not_author", "Kamu hanya bisa menghapus postingan sendiri.");

        string reason = post.AuthorId == me ? "Dihapus oleh penulis." : "Dihapus oleh pengurus.";
        await SetHiddenAsync(post, true, reason, ct);
        if (post.AuthorId != me) db.Log(user, "post_delete", "post", post.Id, null, Now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    async Task SetHiddenAsync(ForumPost post, bool hidden, string? reason, CancellationToken ct)
    {
        if (post.IsHidden == hidden) return;
        post.IsHidden = hidden;
        post.HiddenReason = hidden ? reason : null;
        var thread = await db.ForumThreads.SingleAsync(t => t.Id == post.ThreadId, ct);
        if (post.IsOpening) thread.IsHidden = hidden;
        else
        {
            thread.ReplyCount = Math.Max(0, thread.ReplyCount + (hidden ? -1 : 1));
            // "Last post" must point at a visible post. The change to this post is not saved yet, so the
            // query treats it by the new value explicitly.
            Guid postId = post.Id;
            var last = await db.ForumPosts.AsNoTracking()
                .Where(p => p.ThreadId == thread.Id && (p.Id == postId ? !hidden : !p.IsHidden))
                .OrderByDescending(p => p.CreatedAtUtc).Select(p => new { p.CreatedAtUtc, p.AuthorId }).FirstOrDefaultAsync(ct);
            if (last != null) { thread.LastPostAtUtc = last.CreatedAtUtc; thread.LastPostAuthorId = last.AuthorId; }
        }
    }

    public async Task<ServiceResult<LikeResponse>> LikeAsync(Guid postId, bool like, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        if (!await db.ForumPosts.AnyAsync(p => p.Id == postId && !p.IsHidden, ct))
            return ServiceResult<LikeResponse>.Fail(404, "post_missing", "Postingan tidak ditemukan.");
        if (await db.Accounts.AnyAsync(a => a.Id == me && a.IsBanned, ct)) return ServiceResult<LikeResponse>.Fail(403, "forum_write_blocked", "Akun ini diblokir.");

        bool exists = await db.ForumLikes.AnyAsync(l => l.PostId == postId && l.AccountId == me, ct);
        if (like && !exists)
        {
            db.ForumLikes.Add(new ForumLike { PostId = postId, AccountId = me, CreatedAtUtc = Now });
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.ChangeTracker.Clear(); } // a double click raced; the like exists
        }
        else if (!like && exists)
        {
            await db.ForumLikes.Where(l => l.PostId == postId && l.AccountId == me).ExecuteDeleteAsync(ct);
        }

        // Recount instead of incrementing so the number can never drift.
        int count = await db.ForumLikes.CountAsync(l => l.PostId == postId, ct);
        await db.ForumPosts.Where(p => p.Id == postId).ExecuteUpdateAsync(s => s.SetProperty(p => p.LikeCount, count), ct);
        return ServiceResult<LikeResponse>.Ok(new LikeResponse(count, like));
    }

    public async Task<ServiceResult<bool>> ReportAsync(Guid postId, ReportRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var me = user.AccountId();
        var post = await db.ForumPosts.AsNoTracking().SingleOrDefaultAsync(p => p.Id == postId && !p.IsHidden, ct);
        if (post == null) return ServiceResult<bool>.Fail(404, "post_missing", "Postingan tidak ditemukan.");
        if (post.AuthorId == me) return ServiceResult<bool>.Fail(400, "own_post", "Tidak bisa melaporkan postingan sendiri.");
        string reason = request.Reason?.Trim().ToLowerInvariant() ?? "";
        if (!ReportReasons.Contains(reason)) return ServiceResult<bool>.Invalid(new Dictionary<string, string[]> { ["reason"] = ["Pilih alasan: spam, kasar atau lainnya."] });
        if (await db.ForumReports.AnyAsync(r => r.PostId == postId && r.ReporterId == me, ct))
            return ServiceResult<bool>.Fail(409, "already_reported", "Kamu sudah melaporkan postingan ini.");

        string note = Portal.CleanText(request.Note, false);
        db.ForumReports.Add(new ForumReport { PostId = postId, ReporterId = me, Reason = reason, Note = note.Length == 0 ? null : note[..Math.Min(300, note.Length)], CreatedAtUtc = Now });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return ServiceResult<bool>.Fail(409, "already_reported", "Kamu sudah melaporkan postingan ini."); }
        return ServiceResult<bool>.Ok(true);
    }

    // ---------- Moderation ----------

    public async Task<ServiceResult<ThreadSummaryDto>> ModerateThreadAsync(Guid id, ThreadModerationRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var thread = await db.ForumThreads.SingleOrDefaultAsync(t => t.Id == id, ct);
        if (thread == null) return ServiceResult<ThreadSummaryDto>.Fail(404, "thread_missing", "Thread tidak ditemukan.");
        var changes = new List<string>();
        var now = Now;

        if (request.Pinned is { } pinned && pinned != thread.IsPinned) { thread.IsPinned = pinned; changes.Add(pinned ? "sematkan" : "lepas sematan"); }
        if (request.Locked is { } locked && locked != thread.IsLocked) { thread.IsLocked = locked; changes.Add(locked ? "kunci" : "buka kunci"); }
        if (request.Hidden is { } hidden && hidden != thread.IsHidden)
        {
            var opening = await db.ForumPosts.SingleAsync(p => p.ThreadId == id && p.IsOpening, ct);
            opening.IsHidden = hidden;
            opening.HiddenReason = hidden ? "Disembunyikan oleh pengurus." : null;
            thread.IsHidden = hidden;
            changes.Add(hidden ? "sembunyikan" : "tampilkan");
        }
        if (request.CategoryId is { } categoryId && categoryId != thread.CategoryId)
        {
            var target = await db.ForumCategories.AsNoTracking().SingleOrDefaultAsync(c => c.Id == categoryId, ct);
            if (target == null) return ServiceResult<ThreadSummaryDto>.Fail(400, "category_missing", "Kategori tujuan tidak ditemukan.");
            thread.CategoryId = categoryId;
            thread.BugStatus = target.IsBugReports ? thread.BugStatus ?? BugStatus.New : null;
            changes.Add($"pindah ke {target.Name}");
        }
        if (request.BugStatus != null && request.BugStatus != thread.BugStatus)
        {
            if (thread.BugStatus == null) return ServiceResult<ThreadSummaryDto>.Fail(400, "not_bug_report", "Thread ini bukan laporan bug.");
            if (!BugStatus.All.Contains(request.BugStatus)) return ServiceResult<ThreadSummaryDto>.Invalid(new Dictionary<string, string[]> { ["bugStatus"] = [string.Join(", ", BugStatus.All)] });
            thread.BugStatus = request.BugStatus;
            changes.Add($"status bug {request.BugStatus}");
        }

        if (changes.Count > 0)
        {
            db.Log(user, "thread_moderate", "thread", id, string.Join(", ", changes) + (string.IsNullOrWhiteSpace(request.Note) ? "" : $" — {request.Note}"), now);
            await db.SaveChangesAsync(ct);
        }
        return ServiceResult<ThreadSummaryDto>.Ok(await Summaries(db.ForumThreads.AsNoTracking().Where(t => t.Id == id)).SingleAsync(ct));
    }

    public async Task<ServiceResult<bool>> HidePostAsync(Guid postId, PostHideRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var post = await db.ForumPosts.SingleOrDefaultAsync(p => p.Id == postId, ct);
        if (post == null) return ServiceResult<bool>.Fail(404, "post_missing", "Postingan tidak ditemukan.");
        string reason = Portal.CleanText(request.Reason, false);
        await SetHiddenAsync(post, request.Hidden, reason.Length == 0 ? "Disembunyikan oleh pengurus." : reason[..Math.Min(200, reason.Length)], ct);
        db.Log(user, request.Hidden ? "post_hide" : "post_unhide", "post", postId, reason, Now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    public Task<List<ReportDto>> ReportsAsync(bool open, CancellationToken ct)
    {
        var reports = db.ForumReports.AsNoTracking().Where(r => open ? r.ResolvedAtUtc == null : r.ResolvedAtUtc != null);
        return reports.OrderByDescending(r => r.Id).Take(200)
            .Join(db.ForumPosts, r => r.PostId, p => p.Id, (r, p) => new { r, p })
            .Select(x => new ReportDto(x.r.Id, x.p.Id, x.p.ThreadId,
                db.ForumThreads.Where(t => t.Id == x.p.ThreadId).Select(t => t.Title).FirstOrDefault() ?? "",
                x.p.Body.Length > 200 ? x.p.Body.Substring(0, 200) : x.p.Body,
                db.Accounts.Where(a => a.Id == x.p.AuthorId).Select(a => new AuthorDto(a.Id, a.Username, a.Role.ToString())).FirstOrDefault()
                    ?? new AuthorDto(x.p.AuthorId, "?", "Player"),
                db.Accounts.Where(a => a.Id == x.r.ReporterId).Select(a => a.Username).FirstOrDefault() ?? "?",
                x.r.Reason, x.r.Note, x.r.CreatedAtUtc, x.r.ResolvedAtUtc, x.r.Resolution))
            .ToListAsync(ct);
    }

    /// <summary>Closes every open report on the same post, optionally hiding the post.</summary>
    public async Task<ServiceResult<bool>> ResolveReportAsync(long id, ResolveReportRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        var report = await db.ForumReports.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
        if (report == null) return ServiceResult<bool>.Fail(404, "report_missing", "Laporan tidak ditemukan.");
        var now = Now;
        string resolution = Portal.CleanText(request.Resolution, false);
        if (resolution.Length == 0) resolution = request.HidePost ? "Postingan disembunyikan." : "Tidak melanggar aturan.";
        if (resolution.Length > 200) resolution = resolution[..200];

        if (request.HidePost)
        {
            var post = await db.ForumPosts.SingleAsync(p => p.Id == report.PostId, ct);
            // The resolution is shown to readers as the reason, so staff can say which rule was broken.
            await SetHiddenAsync(post, true, string.IsNullOrWhiteSpace(request.Resolution) ? "Disembunyikan karena laporan pemain." : resolution, ct);
        }
        var me = user.AccountId();
        await db.ForumReports.Where(r => r.PostId == report.PostId && r.ResolvedAtUtc == null).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.ResolvedAtUtc, now).SetProperty(r => r.ResolvedById, me).SetProperty(r => r.Resolution, resolution), ct);
        db.Log(user, "report_resolve", "post", report.PostId, resolution, now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }

    public async Task<ServiceResult<bool>> MuteAsync(Guid accountId, MuteRequest request, ClaimsPrincipal user, CancellationToken ct)
    {
        if (accountId == user.AccountId()) return ServiceResult<bool>.Fail(400, "self_mute", "Tidak bisa membisukan akun sendiri.");
        if (request.Hours is < 0 or > 24 * 365) return ServiceResult<bool>.Invalid(new Dictionary<string, string[]> { ["hours"] = ["0 (cabut) sampai 8760 jam."] });
        var target = await db.Accounts.SingleOrDefaultAsync(a => a.Id == accountId, ct);
        if (target == null) return ServiceResult<bool>.Fail(404, "account_missing", "Akun tidak ditemukan.");
        if (target.Role == AccountRole.Admin) return ServiceResult<bool>.Fail(403, "target_is_admin", "Admin tidak bisa dibisukan.");

        var now = Now;
        string reason = Portal.CleanText(request.Reason, false);
        target.ForumMutedUntilUtc = request.Hours == 0 ? null : now.AddHours(request.Hours);
        target.ForumMuteReason = request.Hours == 0 || reason.Length == 0 ? null : reason[..Math.Min(200, reason.Length)];
        db.Log(user, request.Hours == 0 ? "unmute" : "mute", "account", accountId, request.Hours == 0 ? null : $"{request.Hours} jam: {reason}", now);
        await db.SaveChangesAsync(ct);
        return ServiceResult<bool>.Ok(true);
    }
}
