using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Auth;

public static class GameClaims
{
    public const string Subject = JwtRegisteredClaimNames.Sub;
    public const string Name = "name";
    public const string Role = "role";
    public const string Client = "client";
}

public static class ClientKinds
{
    public const string Game = "game";
    public const string Web = "web";
    public static bool IsValid(string? client) => client is Game or Web;
}

public sealed class TokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    public static SymmetricSecurityKey SigningKey(JwtOptions o) => new(Encoding.UTF8.GetBytes(o.SigningKey));

    /// <summary>The staff role is only written into tokens of elevated sessions; otherwise the token says Player.</summary>
    public (string Token, DateTime ExpiresAtUtc) CreateAccessToken(Account account, string client, bool elevated)
    {
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(o.AccessTokenMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = o.Issuer,
            Audience = o.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(SigningKey(o), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [GameClaims.Subject] = account.Id.ToString(),
                [GameClaims.Name] = account.Username,
                [GameClaims.Role] = (elevated && Roles.IsStaff(account.Role) ? account.Role : AccountRole.Player).ToString(),
                [GameClaims.Client] = client,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }

    /// <summary>
    /// Short-lived single-purpose token (two-step challenge, password re-confirmation). Its audience
    /// differs from access tokens, so it can never be used as a bearer token.
    /// </summary>
    public (string Token, DateTime ExpiresAtUtc) CreatePurposeToken(Guid accountId, string purpose, TimeSpan lifetime, string? client = null)
    {
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var claims = new Dictionary<string, object> { [GameClaims.Subject] = accountId.ToString(), [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString() };
        if (client != null) claims[GameClaims.Client] = client;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = o.Issuer, Audience = $"{o.Audience}:{purpose}", IssuedAt = now, NotBefore = now, Expires = now + lifetime,
            SigningCredentials = new SigningCredentials(SigningKey(o), SecurityAlgorithms.HmacSha256), Claims = claims,
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), now + lifetime);
    }

    /// <summary>Returns the account id (and client) of a valid token for <paramref name="purpose"/>, else null.</summary>
    public async Task<(Guid AccountId, string? Client)?> ReadPurposeTokenAsync(string? token, string purpose)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var o = options.Value;
        var now = clock.GetUtcNow().UtcDateTime;
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = o.Issuer, ValidAudience = $"{o.Audience}:{purpose}", IssuerSigningKey = SigningKey(o), ValidAlgorithms = ["HS256"],
            // Checked against the app clock (tests move it), not the machine clock.
            LifetimeValidator = (notBefore, expires, _, _) => notBefore <= now.AddSeconds(30) && expires > now,
        });
        if (!result.IsValid || !result.Claims.TryGetValue(GameClaims.Subject, out var sub) || !Guid.TryParse(sub?.ToString(), out var id)) return null;
        return (id, result.Claims.TryGetValue(GameClaims.Client, out var client) ? client?.ToString() : null);
    }

    /// <summary>Returns the raw token for the client and the hash for the database.</summary>
    public (string Raw, string Hash) CreateRefreshToken()
    {
        string raw = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (raw, Hash(raw));
    }

    public static string Hash(string refreshToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
