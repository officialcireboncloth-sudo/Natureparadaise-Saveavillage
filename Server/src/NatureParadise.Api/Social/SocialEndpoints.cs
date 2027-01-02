using System.Security.Claims;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Social;

/// <summary>Stream, player profiles and private chat. Everything here needs a signed-in account.</summary>
public static class SocialEndpoints
{
    public static IEndpointRouteBuilder MapSocialEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Stream ----------
        var stream = app.MapGroup("/api/stream").RequireAuthorization().WithTags("Stream");
        stream.MapGet("/", async (DateTime? before, string? author, string? feed, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            Results.Ok(await s.FeedAsync(user, before?.ToUniversalTime(), author, ct, feed)));
        // JSON {body, mood, kind}, or a form with the same fields plus "image" for a gameplay picture.
        stream.MapPost("/", async (HttpRequest request, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
        {
            if (!request.HasFormContentType)
            {
                var body = await request.ReadFromJsonAsync<StatusWriteRequest>(ct);
                return body == null ? ApiErrors.Problem(400, "body_missing", "Isi status kosong.") : (await s.PostAsync(body, user, ct)).ToHttp(StatusCodes.Status201Created);
            }
            var form = await request.ReadFormAsync(ct);
            byte[]? image = null;
            if (form.Files.GetFile("image") is { Length: > 0 } file)
            {
                if (file.Length > MediaEndpoints.MaxBytes) return ApiErrors.Problem(413, "file_too_large", "Foto maksimal 2 MB.");
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer, ct);
                image = buffer.ToArray();
            }
            return (await s.PostAsync(new StatusWriteRequest(form["body"], form["mood"], form["kind"]), user, ct, image)).ToHttp(StatusCodes.Status201Created);
        }).DisableAntiforgery();
        stream.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.GetAsync(id, user, ct)).ToHttp());
        stream.MapPut("/{id:guid}/save", async (Guid id, StatusSaveRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.SaveAsync(id, body.Save, user, ct)).ToHttp());
        stream.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.DeleteAsync(id, user, ct)).ToHttp());
        stream.MapPut("/{id:guid}/like", async (Guid id, StatusLikeRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.LikeAsync(id, body.Like, user, ct)).ToHttp());
        stream.MapGet("/{id:guid}/comments", async (Guid id, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.CommentsAsync(id, user, ct)).ToHttp());
        stream.MapPost("/{id:guid}/comments", async (Guid id, CommentWriteRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.CommentAsync(id, body, user, ct)).ToHttp(StatusCodes.Status201Created));
        stream.MapDelete("/comments/{id:guid}", async (Guid id, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.DeleteCommentAsync(id, user, ct)).ToHttp());

        app.MapPost("/api/social/reports", async (SocialReportRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.ReportAsync(body, user, ct)).ToHttp(StatusCodes.Status201Created)).RequireAuthorization().WithTags("Stream");

        // ---------- Profiles ----------
        var players = app.MapGroup("/api/players").RequireAuthorization().WithTags("Players");
        players.MapGet("/", async (string? q, ClaimsPrincipal user, ProfileService p, CancellationToken ct) =>
            Results.Ok(await p.SearchAsync(q, user.AccountId(), ct)));
        players.MapGet("/me/settings", async (ClaimsPrincipal user, ProfileService p, CancellationToken ct) =>
            Results.Ok(await p.SettingsAsync(user.AccountId(), ct)));
        players.MapPut("/me/settings", async (ProfileSettingsDto body, ClaimsPrincipal user, ProfileService p, CancellationToken ct) =>
            (await p.SaveSettingsAsync(user.AccountId(), body, ct)).ToHttp());
        players.MapGet("/me/friends", async (ClaimsPrincipal user, HomeService h, CancellationToken ct) =>
            Results.Ok(await h.FriendsAsync(user.AccountId(), ct)));
        players.MapGet("/me/home", async (ClaimsPrincipal user, HomeService h, CancellationToken ct) =>
            Results.Ok(await h.SidebarAsync(user.AccountId(), ct)));
        players.MapPut("/{username}/follow", async (string username, FollowRequest body, ClaimsPrincipal user, HomeService h, CancellationToken ct) =>
            (await h.FollowAsync(username, body.Follow, user, ct)).ToHttp());
        players.MapGet("/{username}", async (string username, ClaimsPrincipal user, ProfileService p, CancellationToken ct) =>
            (await p.ProfileAsync(username, user, ct)).ToHttp());

        // ---------- Chat ----------
        var chat = app.MapGroup("/api/chat").RequireAuthorization().WithTags("Chat");
        chat.MapGet("/conversations", async (ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            Results.Ok(await c.ConversationsAsync(user.AccountId(), ct)));
        chat.MapGet("/with/{username}", async (string username, long? before, ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            (await c.ThreadAsync(username, user.AccountId(), before, ct)).ToHttp());
        chat.MapPost("/with/{username}", async (string username, MessageWriteRequest body, ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            (await c.SendAsync(username, body, user.AccountId(), ct)).ToHttp(StatusCodes.Status201Created));
        chat.MapPost("/with/{username}/read", async (string username, ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            (await c.MarkReadAsync(username, user.AccountId(), ct)).ToHttp());
        chat.MapGet("/updates", async (long? after, int? unread, bool? wait, long? groupAfter, ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            Results.Ok(await c.UpdatesAsync(user.AccountId(), after ?? 0, unread ?? -1, wait ?? false, ct, groupAfter ?? -1)));

        // ---------- Group chat ----------
        var groups = chat.MapGroup("/groups");
        groups.MapGet("", async (ClaimsPrincipal user, GroupChatService g, CancellationToken ct) => Results.Ok(await g.ListAsync(user.AccountId(), ct)));
        groups.MapPost("", async (GroupCreateRequest body, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.CreateAsync(body, user.AccountId(), ct)).ToHttp(StatusCodes.Status201Created));
        groups.MapGet("/{id:guid}", async (Guid id, long? before, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.ThreadAsync(id, user.AccountId(), before, ct)).ToHttp());
        groups.MapPut("/{id:guid}", async (Guid id, GroupUpdateRequest body, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.UpdateAsync(id, body, user.AccountId(), ct)).ToHttp());
        groups.MapDelete("/{id:guid}", async (Guid id, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.DeleteAsync(id, user.AccountId(), ct)).ToHttp());
        groups.MapPost("/{id:guid}/messages", async (Guid id, MessageWriteRequest body, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.SendAsync(id, body, user.AccountId(), ct)).ToHttp(StatusCodes.Status201Created));
        groups.MapPost("/{id:guid}/read", async (Guid id, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.MarkReadAsync(id, user.AccountId(), ct)).ToHttp());
        groups.MapPost("/{id:guid}/members", async (Guid id, GroupMembersRequest body, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.AddAsync(id, body, user.AccountId(), ct)).ToHttp());
        groups.MapDelete("/{id:guid}/members/{username}", async (Guid id, string username, ClaimsPrincipal user, GroupChatService g, CancellationToken ct) =>
            (await g.RemoveAsync(id, username, user.AccountId(), ct)).ToHttp());
        chat.MapGet("/blocks", async (ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            Results.Ok(await c.BlocksAsync(user.AccountId(), ct)));
        chat.MapPut("/blocks/{username}", async (string username, BlockRequest body, ClaimsPrincipal user, ChatService c, CancellationToken ct) =>
            (await c.BlockAsync(username, body.Blocked, user.AccountId(), ct)).ToHttp());

        // ---------- Moderation ----------
        var staff = app.MapGroup("/api/staff/social").RequireAuthorization(Portal.Portal.StaffPolicy).WithTags("Stream moderation");
        staff.MapGet("/reports", async (bool? open, StreamService s, CancellationToken ct) => Results.Ok(await s.ReportsAsync(open ?? true, ct)));
        staff.MapPost("/reports/{id:long}/resolve", async (long id, SocialResolveRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.ResolveReportAsync(id, body, user, ct)).ToHttp());
        staff.MapPut("/{type}/{id}/hidden", async (string type, string id, HiddenRequest body, ClaimsPrincipal user, StreamService s, CancellationToken ct) =>
            (await s.HideAsync(type, id, body.Hidden, user, ct)).ToHttp());

        return app;
    }
}
