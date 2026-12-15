using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Admin;

public sealed record SetupStatusDto(bool Needed);
public sealed record SetupRequest(string? Code, string? Username, string? Email, string? Password);

public static class StaffSecurity
{
    public const string ReauthHeader = "X-Reauth-Token";

    /// <summary>
    /// Sensitive admin actions also need a fresh password (and two-step code) confirmation:
    /// a token from POST /api/auth/reauth, at most 5 minutes old, sent in the X-Reauth-Token header.
    /// </summary>
    public static TBuilder RequireReauth<TBuilder>(this TBuilder builder) where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (context, next) =>
        {
            var http = context.HttpContext;
            var tokens = http.RequestServices.GetRequiredService<TokenService>();
            var reauth = await tokens.ReadPurposeTokenAsync(http.Request.Headers[ReauthHeader].ToString(), AuthService.ReauthPurpose);
            if (reauth == null || reauth.Value.AccountId != http.User.AccountId())
                return ApiErrors.Problem(403, "reauth_required", "Konfirmasi password terlebih dahulu untuk tindakan ini.");
            return await next(context);
        });

    public static IEndpointRouteBuilder MapStaffSecurityEndpoints(this IEndpointRouteBuilder app)
    {
        // ---------- Second login step and re-confirmation ----------
        var auth = app.MapGroup("/api/auth").RequireRateLimiting(AuthEndpoints.RateLimitPolicy);
        auth.MapPost("/login/2fa", async (TwoFactorLoginRequest request, AuthService service, CancellationToken ct) =>
            (await service.LoginTwoFactorAsync(request, ct)).ToHttp());
        auth.MapPost("/reauth", async (ReauthRequest request, ClaimsPrincipal user, AuthService service, CancellationToken ct) =>
            (await service.ReauthAsync(user.AccountId(), request, ct)).ToHttp())
            .RequireAuthorization(Portal.Portal.StaffPolicy);

        // ---------- Two-step setup (any signed-in web account; required for admins) ----------
        var twoFactor = app.MapGroup("/api/account/2fa").RequireAuthorization();

        twoFactor.MapGet("/", async (ClaimsPrincipal user, GameDbContext db, TwoFactorService service, CancellationToken ct) =>
        {
            var account = await db.Accounts.AsNoTracking().SingleAsync(a => a.Id == user.AccountId(), ct);
            return Results.Ok(await service.StatusAsync(account, ct));
        });

        twoFactor.MapPost("/setup", async (ClaimsPrincipal user, GameDbContext db, TwoFactorService service, CancellationToken ct) =>
        {
            if (user.IsGameClient()) return ApiErrors.Problem(403, "web_only", "Atur verifikasi 2 langkah dari website.");
            var account = await db.Accounts.SingleAsync(a => a.Id == user.AccountId(), ct);
            if (account.TwoFactorEnabled) return ApiErrors.Problem(409, "already_enabled", "Verifikasi 2 langkah sudah aktif.");
            var setup = service.BeginSetup(account);
            await db.SaveChangesAsync(ct);
            return Results.Ok(setup);
        });

        twoFactor.MapPost("/enable", async (TwoFactorCodeRequest request, ClaimsPrincipal user, GameDbContext db, TwoFactorService service, CancellationToken ct) =>
        {
            var account = await db.Accounts.SingleAsync(a => a.Id == user.AccountId(), ct);
            if (account.TwoFactorEnabled) return ApiErrors.Problem(409, "already_enabled", "Verifikasi 2 langkah sudah aktif.");
            var codes = await service.ConfirmSetupAsync(account, request.Code, ct);
            if (codes == null) return ApiErrors.Problem(400, "invalid_code", "Kode salah. Pastikan jam di HP sudah benar lalu coba kode terbaru.");
            db.Audit(account.Id, "2fa_enable", "account", account.Id, null);
            await db.SaveChangesAsync(ct);
            // The current session was not verified with a code; staff powers start at the next login.
            return Results.Ok(new RecoveryCodesDto(codes));
        });

        twoFactor.MapPost("/disable", async (TwoFactorDisableRequest request, ClaimsPrincipal user, GameDbContext db, TwoFactorService service,
            Microsoft.AspNetCore.Identity.IPasswordHasher<Account> hasher, CancellationToken ct) =>
        {
            var account = await db.Accounts.SingleAsync(a => a.Id == user.AccountId(), ct);
            if (!account.TwoFactorEnabled) return Results.NoContent();
            if (Roles.RequiresTwoFactor(account.Role)) return ApiErrors.Problem(403, "two_factor_required", "Admin wajib memakai verifikasi 2 langkah.");
            bool ok = hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password ?? "") != Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed
                      && await service.VerifyAsync(account, request.Code, ct);
            if (!ok) return ApiErrors.Problem(401, "reauth_failed", "Password atau kode verifikasi salah.");
            await service.DisableAsync(account, ct);
            db.Audit(account.Id, "2fa_disable", "account", account.Id, null);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        twoFactor.MapPost("/recovery-codes", async (TwoFactorCodeRequest request, ClaimsPrincipal user, GameDbContext db, TwoFactorService service, CancellationToken ct) =>
        {
            var account = await db.Accounts.SingleAsync(a => a.Id == user.AccountId(), ct);
            if (!await service.VerifyAsync(account, request.Code, ct)) return ApiErrors.Problem(401, "invalid_code", "Kode verifikasi salah.");
            var codes = await service.NewRecoveryCodesAsync(account, ct);
            db.Audit(account.Id, "2fa_recovery_codes", "account", account.Id, null);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new RecoveryCodesDto(codes));
        });

        // ---------- First admin ----------
        var setup = app.MapGroup("/api/admin-setup").RequireRateLimiting(AuthEndpoints.RateLimitPolicy);
        setup.MapGet("/", async (AdminSetupService service, CancellationToken ct) => Results.Ok(new SetupStatusDto(await service.IsNeededAsync(ct))));
        setup.MapPost("/", async (SetupRequest request, AdminSetupService service, CancellationToken ct) => (await service.CreateOwnerAsync(request, ct)).ToHttp(201));

        return app;
    }
}

/// <summary>
/// Creates the first admin (the Owner) without config files: while no Owner exists the server prints a
/// one-time code in its console, and /admin/setup exchanges that code for the Owner account.
/// </summary>
public sealed class AdminSetupService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AdminSetupService> log)
{
    static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(30);
    const int MaxAttempts = 5;
    readonly SemaphoreSlim gate = new(1, 1);
    string? code;
    DateTime codeExpiresUtc;
    int attempts;

    public async Task<bool> IsNeededAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return !await scope.ServiceProvider.GetRequiredService<GameDbContext>().Accounts.AnyAsync(a => a.Role == AccountRole.Owner, ct);
    }

    /// <summary>Called at startup and whenever the code is used up or expired.</summary>
    public async Task AnnounceIfNeededAsync(CancellationToken ct = default)
    {
        if (!await IsNeededAsync(ct)) { code = null; return; }
        NewCode();
    }

    /// <summary>For tests and the console: the current code, creating one if needed.</summary>
    public string CurrentCode()
    {
        if (code == null || clock.GetUtcNow().UtcDateTime >= codeExpiresUtc) NewCode();
        return code!;
    }

    void NewCode()
    {
        const string alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        string raw = new(Enumerable.Range(0, 8).Select(_ => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]).ToArray());
        code = raw[..4] + "-" + raw[4..];
        codeExpiresUtc = clock.GetUtcNow().UtcDateTime + CodeLifetime;
        attempts = 0;
        log.LogWarning("""

            ==================================================================
              BELUM ADA ADMIN. Buka /admin/setup di browser dan masukkan kode:

                  {Code}

              Kode berlaku 30 menit dan hanya bisa dipakai sekali.
            ==================================================================
            """, code);
    }

    public async Task<ServiceResult<AuthResponse>> CreateOwnerAsync(SetupRequest request, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (!await IsNeededAsync(ct)) return ServiceResult<AuthResponse>.Fail(409, "setup_done", "Admin pertama sudah dibuat. Halaman ini tidak bisa dipakai lagi.");
            if (code == null || clock.GetUtcNow().UtcDateTime >= codeExpiresUtc)
            {
                NewCode();
                return ServiceResult<AuthResponse>.Fail(410, "setup_code_expired", "Kode sudah kedaluwarsa. Kode baru sudah dicetak di console server.");
            }
            string given = new((request.Code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());
            string expected = code.Replace("-", "");
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(given), Encoding.ASCII.GetBytes(expected)))
            {
                if (++attempts >= MaxAttempts)
                {
                    NewCode();
                    return ServiceResult<AuthResponse>.Fail(401, "setup_code_invalid", "Kode salah terlalu sering. Kode baru sudah dicetak di console server.");
                }
                return ServiceResult<AuthResponse>.Fail(401, "setup_code_invalid", "Kode setup salah.");
            }

            await using var scope = scopes.CreateAsyncScope();
            var auth = scope.ServiceProvider.GetRequiredService<AuthService>();
            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            var created = await auth.RegisterAsync(new RegisterRequest(request.Username, request.Email, request.Password, ClientKinds.Web), ct);
            if (!created.Succeeded) return created;

            var owner = await db.Accounts.SingleAsync(a => a.Id == created.Value!.Account.Id, ct);
            owner.Role = AccountRole.Owner;
            db.Audit(owner.Id, "owner_created", "account", owner.Id, "lewat halaman setup");
            await db.SaveChangesAsync(ct);
            code = null;
            log.LogInformation("Owner account {Username} created via setup page", owner.Username);
            // The session is not elevated yet: the Owner sets up two-step verification next.
            return ServiceResult<AuthResponse>.Ok(created.Value! with { Account = AccountDto.From(owner, false) });
        }
        finally
        {
            gate.Release();
        }
    }
}
