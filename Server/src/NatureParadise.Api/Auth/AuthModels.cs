using NatureParadise.Api.Data;

namespace NatureParadise.Api.Auth;

public sealed record RegisterRequest(string? Username, string? Email, string? Password, string? Client);

/// <summary><c>Login</c> accepts a username or an email address.</summary>
public sealed record LoginRequest(string? Login, string? Password, string? Client);

public sealed record RefreshRequest(string? RefreshToken);

/// <summary>
/// <c>Role</c> is the role active in this session: staff only after their login checks passed
/// (two-step for admins, never in the game). <c>AccountRole</c> is the role stored on the account.
/// </summary>
public sealed record AccountDto(Guid Id, string Username, string Email, string Role, DateTime CreatedAtUtc,
    string AccountRole, bool TwoFactorEnabled, bool TwoFactorSetupRequired)
{
    public static AccountDto From(Account a, bool elevated) => new(a.Id, a.Username, a.Email,
        (elevated && Roles.IsStaff(a.Role) ? a.Role : Data.AccountRole.Player).ToString(), a.CreatedAtUtc,
        a.Role.ToString(), a.TwoFactorEnabled, Roles.RequiresTwoFactor(a.Role) && !a.TwoFactorEnabled);
}

/// <summary>
/// When <c>TwoFactorRequired</c> is true the tokens are empty: send the code with <c>ChallengeToken</c>
/// to /api/auth/login/2fa to finish signing in.
/// </summary>
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    AccountDto Account,
    bool TwoFactorRequired = false,
    string? ChallengeToken = null);

public sealed record TwoFactorLoginRequest(string? ChallengeToken, string? Code);
public sealed record ReauthRequest(string? Password, string? Code);
public sealed record ReauthResponse(string ReauthToken, DateTime ExpiresAtUtc);
