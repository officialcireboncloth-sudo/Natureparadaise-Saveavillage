using System.Net.Mail;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Auth;

public sealed partial class AuthService(
    GameDbContext db,
    TokenService tokens,
    IPasswordHasher<Account> hasher,
    IOptions<JwtOptions> jwtOptions,
    IOptions<SecurityOptions> securityOptions,
    TwoFactorService twoFactor,
    TimeProvider clock,
    ILogger<AuthService> log)
{
    const string RevokedRotated = "rotated";
    const string RevokedLogout = "logout";
    const string RevokedElsewhere = "signed_in_elsewhere";
    const string RevokedReuse = "reuse_detected";
    public const string ChallengePurpose = "2fa", ReauthPurpose = "reauth";
    /// <summary>A staff session ends after this long without activity (its refresh token expires)…</summary>
    public static readonly TimeSpan StaffIdleTimeout = TimeSpan.FromMinutes(30);
    /// <summary>…and after this long in total, even when active.</summary>
    public static readonly TimeSpan StaffSessionLimit = TimeSpan.FromHours(12);

    // Verifying against a fixed hash when the account does not exist keeps response time the same,
    // so attackers cannot probe which usernames are registered by timing the login.
    static string? dummyHash;

    DateTime Now => clock.GetUtcNow().UtcDateTime;

    [GeneratedRegex("^[A-Za-z0-9_]{3,20}$")]
    private static partial Regex UsernamePattern();

    public async Task<ServiceResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        string username = request.Username?.Trim() ?? "";
        string email = request.Email?.Trim() ?? "";
        string password = request.Password ?? "";
        var errors = new Dictionary<string, string[]>();

        if (!UsernamePattern().IsMatch(username))
            errors["username"] = ["Username 3-20 karakter, hanya huruf, angka, dan garis bawah (_)."];
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            errors["email"] = ["Format email tidak valid."];
        var passwordProblem = CheckPassword(password);
        if (passwordProblem != null) errors["password"] = [passwordProblem];
        if (!ClientKinds.IsValid(request.Client))
            errors["client"] = ["Client harus \"game\" atau \"web\"."];
        if (errors.Count > 0) return ServiceResult<AuthResponse>.Invalid(errors);

        string normalizedUsername = username.ToUpperInvariant();
        string normalizedEmail = email.ToUpperInvariant();
        if (await db.Accounts.AnyAsync(a => a.NormalizedUsername == normalizedUsername, ct))
            return ServiceResult<AuthResponse>.Fail(409, "username_taken", "Username sudah dipakai.");
        if (await db.Accounts.AnyAsync(a => a.NormalizedEmail == normalizedEmail, ct))
            return ServiceResult<AuthResponse>.Fail(409, "email_taken", "Email sudah terdaftar.");

        var account = new Account
        {
            Username = username,
            NormalizedUsername = normalizedUsername,
            Email = email,
            NormalizedEmail = normalizedEmail,
            CreatedAtUtc = Now,
            LastLoginAtUtc = Now,
        };
        account.PasswordHash = hasher.HashPassword(account, password);
        db.Accounts.Add(account);
        var response = IssueTokens(account, request.Client!, elevated: false);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Two registrations raced past the checks above; the unique indexes decided the winner.
            return ServiceResult<AuthResponse>.Fail(409, "account_taken", "Username atau email sudah terdaftar.");
        }

        log.LogInformation("Account {AccountId} registered as {Username}", account.Id, account.Username);
        return ServiceResult<AuthResponse>.Ok(response);
    }

    public async Task<ServiceResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        string login = request.Login?.Trim() ?? "";
        string password = request.Password ?? "";
        if (login.Length == 0 || password.Length == 0 || !ClientKinds.IsValid(request.Client))
            return ServiceResult<AuthResponse>.Invalid(new Dictionary<string, string[]>
            {
                ["login"] = ["Isi username/email, password, dan client (\"game\" atau \"web\")."],
            });

        string normalized = login.ToUpperInvariant();
        var account = await db.Accounts.SingleOrDefaultAsync(
            a => a.NormalizedUsername == normalized || a.NormalizedEmail == normalized, ct);

        if (account == null)
        {
            dummyHash ??= hasher.HashPassword(new Account(), "timing-equaliser-password-1");
            hasher.VerifyHashedPassword(new Account(), dummyHash, password);
            return InvalidCredentials();
        }

        var security = securityOptions.Value;
        if (account.LockoutUntilUtc is { } until && until > Now)
            return ServiceResult<AuthResponse>.Fail(429, "account_locked",
                "Terlalu banyak percobaan login. Coba lagi nanti.",
                new Dictionary<string, object?> { ["retryAfterSeconds"] = (int)Math.Ceiling((until - Now).TotalSeconds) });

        var verdict = hasher.VerifyHashedPassword(account, account.PasswordHash, password);
        if (verdict == PasswordVerificationResult.Failed)
        {
            account.FailedLoginCount++;
            if (account.FailedLoginCount >= security.MaxFailedLogins)
            {
                account.FailedLoginCount = 0;
                account.LockoutUntilUtc = Now.AddMinutes(security.LockoutMinutes);
                log.LogWarning("Account {AccountId} locked after repeated failed logins", account.Id);
            }
            if (Roles.IsStaff(account.Role))
                db.Audit(null, "staff_login_failed", "account", account.Id, $"password salah untuk {account.Username}");
            await db.SaveChangesAsync(ct);
            return InvalidCredentials();
        }

        // Ban status is revealed only after a correct password, so it does not leak account existence.
        if (account.IsBanned)
            return ServiceResult<AuthResponse>.Fail(403, "account_banned", "Akun ini diblokir.");

        if (verdict == PasswordVerificationResult.SuccessRehashNeeded)
            account.PasswordHash = hasher.HashPassword(account, password);
        account.FailedLoginCount = 0;
        account.LockoutUntilUtc = null;

        // Staff on the website with two-step on: the password alone is not enough.
        if (request.Client == ClientKinds.Web && Roles.IsStaff(account.Role) && account.TwoFactorEnabled)
        {
            await db.SaveChangesAsync(ct);
            var (challenge, _) = tokens.CreatePurposeToken(account.Id, ChallengePurpose, TimeSpan.FromMinutes(5), request.Client);
            return ServiceResult<AuthResponse>.Ok(new AuthResponse("", default, "", default, AccountDto.From(account, false), true, challenge));
        }

        account.LastLoginAtUtc = Now;
        if (request.Client == ClientKinds.Game && security.SingleGameSession)
            await RevokeActiveAsync(account.Id, ClientKinds.Game, RevokedElsewhere, ct);

        // Moderators without two-step get their powers on the website; admins must set up two-step first
        // and meanwhile act as a player. The game never carries staff powers.
        bool elevated = request.Client == ClientKinds.Web && Roles.IsStaff(account.Role) && !Roles.RequiresTwoFactor(account.Role);
        var response = IssueTokens(account, request.Client!, elevated);
        if (elevated) db.Audit(account.Id, "staff_login", "account", account.Id, null);
        await db.SaveChangesAsync(ct);
        return ServiceResult<AuthResponse>.Ok(response);
    }

    /// <summary>Second step of a staff login: the code from the authenticator app or a recovery code.</summary>
    public async Task<ServiceResult<AuthResponse>> LoginTwoFactorAsync(TwoFactorLoginRequest request, CancellationToken ct)
    {
        var challenge = await tokens.ReadPurposeTokenAsync(request.ChallengeToken, ChallengePurpose);
        if (challenge == null)
            return ServiceResult<AuthResponse>.Fail(401, "challenge_expired", "Waktu verifikasi habis. Silakan login lagi.");
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.Id == challenge.Value.AccountId, ct);
        if (account == null) return InvalidCredentials();
        if (account.IsBanned) return ServiceResult<AuthResponse>.Fail(403, "account_banned", "Akun ini diblokir.");
        if (account.LockoutUntilUtc is { } until && until > Now)
            return ServiceResult<AuthResponse>.Fail(429, "account_locked", "Terlalu banyak percobaan login. Coba lagi nanti.",
                new Dictionary<string, object?> { ["retryAfterSeconds"] = (int)Math.Ceiling((until - Now).TotalSeconds) });

        if (!await twoFactor.VerifyAsync(account, request.Code, ct))
        {
            account.FailedLoginCount++;
            if (account.FailedLoginCount >= securityOptions.Value.MaxFailedLogins)
            {
                account.FailedLoginCount = 0;
                account.LockoutUntilUtc = Now.AddMinutes(securityOptions.Value.LockoutMinutes);
            }
            db.Audit(null, "staff_login_failed", "account", account.Id, $"kode 2 langkah salah untuk {account.Username}");
            await db.SaveChangesAsync(ct);
            return ServiceResult<AuthResponse>.Fail(401, "invalid_code", "Kode verifikasi salah.");
        }

        account.FailedLoginCount = 0;
        account.LastLoginAtUtc = Now;
        var response = IssueTokens(account, challenge.Value.Client ?? ClientKinds.Web, elevated: true);
        db.Audit(account.Id, "staff_login", "account", account.Id, "dengan verifikasi 2 langkah");
        await db.SaveChangesAsync(ct);
        return ServiceResult<AuthResponse>.Ok(response);
    }

    /// <summary>Re-checks password (and two-step code) before a sensitive action; returns a 5-minute token.</summary>
    public async Task<ServiceResult<ReauthResponse>> ReauthAsync(Guid accountId, ReauthRequest request, CancellationToken ct)
    {
        var account = await db.Accounts.SingleAsync(a => a.Id == accountId, ct);
        if (account.LockoutUntilUtc is { } until && until > Now)
            return ServiceResult<ReauthResponse>.Fail(429, "account_locked", "Terlalu banyak percobaan. Coba lagi nanti.");
        bool passwordOk = hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password ?? "") != PasswordVerificationResult.Failed;
        bool codeOk = !account.TwoFactorEnabled || await twoFactor.VerifyAsync(account, request.Code, ct);
        if (!passwordOk || !codeOk)
        {
            account.FailedLoginCount++;
            if (account.FailedLoginCount >= securityOptions.Value.MaxFailedLogins)
            {
                account.FailedLoginCount = 0;
                account.LockoutUntilUtc = Now.AddMinutes(securityOptions.Value.LockoutMinutes);
            }
            db.Audit(accountId, "reauth_failed", "account", accountId, null);
            await db.SaveChangesAsync(ct);
            return ServiceResult<ReauthResponse>.Fail(401, "reauth_failed", account.TwoFactorEnabled ? "Password atau kode verifikasi salah." : "Password salah.");
        }
        account.FailedLoginCount = 0;
        await db.SaveChangesAsync(ct);
        var (token, expires) = tokens.CreatePurposeToken(accountId, ReauthPurpose, TimeSpan.FromMinutes(5));
        return ServiceResult<ReauthResponse>.Ok(new ReauthResponse(token, expires));
    }

    public async Task<ServiceResult<AuthResponse>> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return InvalidRefresh();

        string hash = TokenService.Hash(request.RefreshToken);
        var stored = await db.RefreshTokens.Include(t => t.Account).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored == null) return InvalidRefresh();

        if (stored.RevokedAtUtc != null)
        {
            if (stored.RevokeReason == RevokedElsewhere)
                return ServiceResult<AuthResponse>.Fail(401, "session_replaced", "Akun ini login di perangkat lain.");
            if (stored.RevokeReason == RevokedRotated)
                return await ReuseDetectedAsync(stored.AccountId, ct);
            return InvalidRefresh();
        }
        if (stored.ExpiresAtUtc <= Now)
            return ServiceResult<AuthResponse>.Fail(401, "refresh_token_expired", "Sesi sudah berakhir. Silakan login lagi.");
        if (stored.Account.IsBanned)
            return ServiceResult<AuthResponse>.Fail(403, "account_banned", "Akun ini diblokir.");
        bool elevated = stored.Elevated && Roles.IsStaff(stored.Account.Role);
        if (elevated && stored.ElevatedSinceUtc + StaffSessionLimit <= Now)
            return ServiceResult<AuthResponse>.Fail(401, "staff_session_expired", "Sesi pengurus sudah berakhir. Silakan login lagi.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var replacementId = Guid.NewGuid();
        // Claim the old token atomically: if two refreshes race with the same token, only one wins
        // and the loser is treated as token reuse.
        int claimed = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAtUtc, Now)
                .SetProperty(t => t.RevokeReason, RevokedRotated)
                .SetProperty(t => t.ReplacedById, replacementId), ct);
        if (claimed == 0)
        {
            await transaction.RollbackAsync(ct);
            return await ReuseDetectedAsync(stored.AccountId, ct);
        }

        var response = IssueTokens(stored.Account, stored.Client, elevated, replacementId, stored.ElevatedSinceUtc);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ServiceResult<AuthResponse>.Ok(response);
    }

    public async Task LogoutAsync(RefreshRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return;
        string hash = TokenService.Hash(request.RefreshToken);
        await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, Now).SetProperty(t => t.RevokeReason, RevokedLogout), ct);
    }

    public Task LogoutEverywhereAsync(Guid accountId, CancellationToken ct) => RevokeActiveAsync(accountId, null, RevokedLogout, ct);

    AuthResponse IssueTokens(Account account, string client, bool elevated, Guid? refreshTokenId = null, DateTime? elevatedSince = null)
    {
        elevated &= Roles.IsStaff(account.Role) && client != ClientKinds.Game;
        var (accessToken, accessExpires) = tokens.CreateAccessToken(account, client, elevated);
        var (raw, hash) = tokens.CreateRefreshToken();
        // Staff sessions slide: each refresh extends them by the idle timeout only.
        var refreshExpires = elevated ? Now + StaffIdleTimeout : Now.AddDays(jwtOptions.Value.RefreshTokenDays);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = refreshTokenId ?? Guid.NewGuid(),
            AccountId = account.Id,
            TokenHash = hash,
            Client = client,
            CreatedAtUtc = Now,
            ExpiresAtUtc = refreshExpires,
            Elevated = elevated,
            ElevatedSinceUtc = elevated ? elevatedSince ?? Now : null,
        });
        return new AuthResponse(accessToken, accessExpires, raw, refreshExpires, AccountDto.From(account, elevated));
    }

    Task<int> RevokeActiveAsync(Guid accountId, string? client, string reason, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.AccountId == accountId && t.RevokedAtUtc == null && (client == null || t.Client == client))
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAtUtc, Now).SetProperty(t => t.RevokeReason, reason), ct);

    /// <summary>
    /// A rotated token came back, so someone holds a copy of it. Ending every session forces the
    /// real owner to log in again and locks the copy out.
    /// </summary>
    async Task<ServiceResult<AuthResponse>> ReuseDetectedAsync(Guid accountId, CancellationToken ct)
    {
        await RevokeActiveAsync(accountId, null, RevokedReuse, ct);
        log.LogWarning("Refresh token reuse for account {AccountId}; all sessions revoked", accountId);
        return ServiceResult<AuthResponse>.Fail(401, "refresh_token_reused", "Sesi tidak valid. Silakan login lagi.");
    }

    static string? CheckPassword(string password)
    {
        if (password.Length < 8 || password.Length > 128) return "Password 8-128 karakter.";
        if (!password.Any(char.IsLetter) || !password.Any(char.IsDigit)) return "Password harus berisi huruf dan angka.";
        return null;
    }

    static ServiceResult<AuthResponse> InvalidCredentials() =>
        ServiceResult<AuthResponse>.Fail(401, "invalid_credentials", "Username/email atau password salah.");

    static ServiceResult<AuthResponse> InvalidRefresh() =>
        ServiceResult<AuthResponse>.Fail(401, "invalid_refresh_token", "Sesi tidak valid. Silakan login lagi.");
}
