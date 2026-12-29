using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Auth;

public static class AuthEndpoints
{
    public const string RateLimitPolicy = "auth";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth").RequireRateLimiting(RateLimitPolicy).WithTags("Auth");

        auth.MapPost("/register", async (RegisterRequest request, AuthService service, CancellationToken ct) =>
            (await service.RegisterAsync(request, ct)).ToHttp(StatusCodes.Status201Created));

        auth.MapPost("/login", async (LoginRequest request, AuthService service, CancellationToken ct) =>
            (await service.LoginAsync(request, ct)).ToHttp());

        auth.MapPost("/refresh", async (RefreshRequest request, AuthService service, CancellationToken ct) =>
            (await service.RefreshAsync(request, ct)).ToHttp());

        auth.MapPost("/logout", async (RefreshRequest request, AuthService service, CancellationToken ct) =>
        {
            await service.LogoutAsync(request, ct);
            return Results.NoContent();
        });

        GoogleSignInEndpoints.Map(app, auth);

        auth.MapPost("/logout-all", async (ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
        {
            await service.LogoutEverywhereAsync(user.AccountId(), ct);
            return Results.NoContent();
        }).RequireAuthorization();

        app.MapGet("/api/account/me", async (ClaimsPrincipal user, GameDbContext db, CancellationToken ct) =>
        {
            var account = await db.Accounts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == user.AccountId(), ct);
            if (account == null) return ApiErrors.Problem(401, "account_missing", "Akun tidak ditemukan.");
            if (account.IsBanned) return ApiErrors.Problem(403, "account_banned", "Akun ini diblokir.");
            return Results.Ok(AccountDto.From(account, elevated: !user.IsInRole(nameof(AccountRole.Player))));
        }).RequireAuthorization().WithTags("Account");

        return app;
    }

    public static Guid AccountId(this ClaimsPrincipal user) =>
        Guid.Parse(user.FindFirstValue(GameClaims.Subject) ?? throw new InvalidOperationException("Token has no subject."));
}
