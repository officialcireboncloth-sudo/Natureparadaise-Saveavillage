using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api.Data;
using NatureParadise.Api.Infrastructure;

namespace NatureParadise.Api.Auth;

/// <summary>
/// "Masuk dengan Google". Set Google__ClientId and Google__ClientSecret (an OAuth client of type
/// "Web application" in Google Cloud) and register <c>{PublicBaseUrl}/api/auth/google/callback</c> as its
/// redirect URI. Without a client id the feature reports itself as disabled.
/// </summary>
public sealed class GoogleOptions
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    /// <summary>Public address of this server, e.g. https://natureparadise.example. Empty: taken from the request.</summary>
    public string PublicBaseUrl { get; set; } = "";
    public bool Enabled => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}

/// <summary>What Google vouches for: a stable account id and a verified email address.</summary>
public sealed record GoogleIdentity(string Subject, string Email, string? Name);

/// <summary>Turns the authorization code from the callback into the signed-in Google identity.</summary>
public interface IGoogleCodeExchanger
{
    /// <returns>The identity, or null when Google refused the code or the email is not verified.</returns>
    Task<GoogleIdentity?> ExchangeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct);
}

public sealed class GoogleCodeExchanger(IHttpClientFactory http, IOptions<GoogleOptions> options, TimeProvider clock,
    ILogger<GoogleCodeExchanger> log) : IGoogleCodeExchanger
{
    public async Task<GoogleIdentity?> ExchangeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct)
    {
        var google = options.Value;
        using var response = await http.CreateClient("google").PostAsync("https://oauth2.googleapis.com/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["code"] = code,
                ["client_id"] = google.ClientId,
                ["client_secret"] = google.ClientSecret,
                ["redirect_uri"] = redirectUri,
                ["grant_type"] = "authorization_code",
                ["code_verifier"] = codeVerifier,
            }), ct);
        if (!response.IsSuccessStatusCode)
        {
            log.LogWarning("Google token exchange failed with {Status}", (int)response.StatusCode);
            return null;
        }
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (!body.RootElement.TryGetProperty("id_token", out var idToken)) return null;

        // The ID token came straight from Google's token endpoint over TLS, so (per OpenID Connect Core 3.1.3.7)
        // its signature need not be checked again; the claims below still are.
        var parts = idToken.GetString()?.Split('.');
        if (parts is not { Length: 3 }) return null;
        using var claims = JsonDocument.Parse(Base64UrlDecode(parts[1]));
        var c = claims.RootElement;
        string? Str(string name) => c.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        bool verified = c.TryGetProperty("email_verified", out var ev) && (ev.ValueKind == JsonValueKind.True || ev.ToString() == "true");
        long exp = c.TryGetProperty("exp", out var e) && e.TryGetInt64(out var x) ? x : 0;
        string? iss = Str("iss");
        if (iss is not ("https://accounts.google.com" or "accounts.google.com") || Str("aud") != google.ClientId
            || exp <= clock.GetUtcNow().ToUnixTimeSeconds() || !verified
            || string.IsNullOrEmpty(Str("sub")) || string.IsNullOrEmpty(Str("email")))
            return null;
        return new GoogleIdentity(Str("sub")!, Str("email")!, Str("name"));
    }

    static byte[] Base64UrlDecode(string value)
    {
        string s = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

/// <summary>
/// Sign-ins in progress. The game starts one, opens the returned URL in the browser, and polls with its
/// private poll token until the browser's callback has finished. Entries live ten minutes, in memory.
/// </summary>
public sealed class GoogleSignInStore(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    public sealed class Pending
    {
        public required string State { get; init; }
        public required string PollHash { get; init; }
        public required string CodeVerifier { get; init; }
        public required string Client { get; init; }
        public required DateTime ExpiresAtUtc { get; init; }
        public bool Used { get; set; }
        /// <summary>Set by the callback: the tokens, or an error for the game to show.</summary>
        public AuthResponse? Result { get; set; }
        public (int Status, string Code, string Message)? Error { get; set; }
    }

    readonly ConcurrentDictionary<string, Pending> byState = new();
    readonly ConcurrentDictionary<string, Pending> byPoll = new();

    DateTime Now => clock.GetUtcNow().UtcDateTime;

    public (Pending pending, string pollToken) Start(string client)
    {
        Sweep();
        string poll = Random();
        var pending = new Pending
        {
            State = Random(), PollHash = TokenService.Hash(poll), CodeVerifier = Random(),
            Client = client, ExpiresAtUtc = Now + Lifetime,
        };
        byState[pending.State] = pending;
        byPoll[pending.PollHash] = pending;
        return (pending, poll);
    }

    public Pending? ByState(string? state) =>
        state != null && byState.TryGetValue(state, out var p) && p.ExpiresAtUtc > Now ? p : null;

    public Pending? ByPoll(string? pollToken) =>
        !string.IsNullOrEmpty(pollToken) && byPoll.TryGetValue(TokenService.Hash(pollToken), out var p) && p.ExpiresAtUtc > Now ? p : null;

    public void Remove(Pending pending)
    {
        byState.TryRemove(pending.State, out _);
        byPoll.TryRemove(pending.PollHash, out _);
    }

    void Sweep()
    {
        foreach (var (key, p) in byState) if (p.ExpiresAtUtc <= Now) { byState.TryRemove(key, out _); byPoll.TryRemove(p.PollHash, out _); }
    }

    static string Random() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Challenge(string verifier) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

public sealed record GoogleStartRequest(string? Client);
public sealed record GoogleStartResponse(string Url, string PollToken, int ExpiresInSeconds, int PollIntervalSeconds);
public sealed record GooglePollRequest(string? PollToken);

public static class GoogleSignInEndpoints
{
    public static void Map(IEndpointRouteBuilder app, RouteGroupBuilder auth)
    {
        auth.MapPost("/google/start", (GoogleStartRequest request, HttpContext http, GoogleSignInStore store, IOptions<GoogleOptions> options) =>
        {
            var google = options.Value;
            if (!google.Enabled) return ApiErrors.Problem(503, "google_disabled", "Login dengan Google belum diaktifkan di server.");
            if (!ClientKinds.IsValid(request.Client)) return ApiErrors.Problem(400, "validation_failed", "Client harus \"game\" atau \"web\".");
            var (pending, poll) = store.Start(request.Client!);
            string url = "https://accounts.google.com/o/oauth2/v2/auth?" + string.Join("&", new Dictionary<string, string>
            {
                ["client_id"] = google.ClientId,
                ["redirect_uri"] = RedirectUri(http, google),
                ["response_type"] = "code",
                ["scope"] = "openid email profile",
                ["state"] = pending.State,
                ["code_challenge"] = GoogleSignInStore.Challenge(pending.CodeVerifier),
                ["code_challenge_method"] = "S256",
                ["prompt"] = "select_account",
            }.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value)));
            return Results.Ok(new GoogleStartResponse(url, poll, (int)GoogleSignInStore.Lifetime.TotalSeconds, 2));
        });

        auth.MapGet("/google/callback", async (string? code, string? state, string? error, HttpContext http, GoogleSignInStore store,
            IGoogleCodeExchanger exchanger, AuthService service, IOptions<GoogleOptions> options, CancellationToken ct) =>
        {
            var pending = store.ByState(state);
            if (pending == null || pending.Used)
                return Page(false, "Tautan login ini sudah kedaluwarsa. Kembali ke game dan tekan \"Masuk dengan Google\" lagi.");
            pending.Used = true;
            if (!string.IsNullOrEmpty(error) || string.IsNullOrEmpty(code))
            {
                pending.Error = (401, "google_cancelled", "Login Google dibatalkan.");
                return Page(false, "Login dibatalkan. Kamu bisa menutup halaman ini.");
            }
            var identity = await exchanger.ExchangeAsync(code, pending.CodeVerifier, RedirectUri(http, options.Value), ct);
            if (identity == null)
            {
                pending.Error = (401, "google_failed", "Google tidak bisa memastikan akunmu. Coba lagi.");
                return Page(false, "Google tidak bisa memastikan akunmu. Kembali ke game dan coba lagi.");
            }
            var result = await service.GoogleSignInAsync(identity, pending.Client, ct);
            if (!result.Succeeded)
            {
                pending.Error = (result.Status, result.Code!, result.Message!);
                return Page(false, result.Message!);
            }
            pending.Result = result.Value;
            return Page(true, $"Kamu masuk sebagai {result.Value!.Account.Username}. Kembali ke game, halaman ini boleh ditutup.");
        });

        // Polled every couple of seconds, so it sits outside the strict /api/auth rate limit; the poll token is
        // 256 random bits and only its hash is kept.
        app.MapPost("/api/auth/google/poll", (GooglePollRequest request, GoogleSignInStore store) =>
        {
            var pending = store.ByPoll(request.PollToken);
            if (pending == null) return ApiErrors.Problem(410, "google_expired", "Waktu login Google habis. Coba lagi.");
            if (pending.Error is { } e) { store.Remove(pending); return ApiErrors.Problem(e.Status, e.Code, e.Message); }
            if (pending.Result == null) return Results.Json(new { status = "pending" }, statusCode: 202);
            store.Remove(pending);
            return Results.Ok(pending.Result);
        }).WithTags("Auth");
    }

    static string RedirectUri(HttpContext http, GoogleOptions google)
    {
        string root = string.IsNullOrWhiteSpace(google.PublicBaseUrl) ? $"{http.Request.Scheme}://{http.Request.Host}" : google.PublicBaseUrl.TrimEnd('/');
        return root + "/api/auth/google/callback";
    }

    static IResult Page(bool ok, string message)
    {
        string title = ok ? "Berhasil masuk" : "Login belum berhasil";
        string html = $$"""
            <!DOCTYPE html><html lang="id"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
            <title>Nature Paradise · {{title}}</title>
            <style>body{margin:0;min-height:100vh;display:grid;place-items:center;background:#e9e3d2;font-family:"Noto Sans",system-ui,sans-serif;color:#2b3024}
            .card{background:#f8f3e8;border-radius:24px;padding:40px 44px;max-width:420px;text-align:center;box-shadow:0 10px 30px rgba(20,30,10,.15)}
            .mark{width:64px;height:64px;border-radius:50%;margin:0 auto 18px;display:grid;place-items:center;font-size:32px;color:#fff;background:{{(ok ? "#5c9445" : "#c0623f")}}}
            h1{font-size:24px;margin:0 0 10px}p{margin:0;color:#6b6b5e;line-height:1.5}</style></head>
            <body><div class="card"><div class="mark">{{(ok ? "&#10003;" : "!")}}</div><h1>{{title}}</h1><p>{{WebUtility.HtmlEncode(message)}}</p></div></body></html>
            """;
        return Results.Content(html, "text/html; charset=utf-8");
    }
}

public sealed partial class AuthService
{
    [GeneratedRegex("[^A-Za-z0-9_]")]
    private static partial Regex NotUsernameChar();

    /// <summary>
    /// Signs in the account with Google's verified email, or creates one. A new account gets a username made
    /// from the Google name and an unusable random password (it signs in with Google). Staff powers are never
    /// granted through Google: staff keep using password and two-step on the website.
    /// </summary>
    public async Task<ServiceResult<AuthResponse>> GoogleSignInAsync(GoogleIdentity identity, string client, CancellationToken ct)
    {
        string normalizedEmail = identity.Email.Trim().ToUpperInvariant();
        var account = await db.Accounts.SingleOrDefaultAsync(a => a.NormalizedEmail == normalizedEmail, ct);
        if (account == null)
        {
            account = new Account
            {
                Username = await FreeUsernameAsync(identity, ct),
                Email = identity.Email.Trim(),
                NormalizedEmail = normalizedEmail,
                CreatedAtUtc = Now,
            };
            account.NormalizedUsername = account.Username.ToUpperInvariant();
            account.PasswordHash = hasher.HashPassword(account, Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
            db.Accounts.Add(account);
            log.LogInformation("Account {AccountId} created with Google as {Username}", account.Id, account.Username);
        }
        else if (account.IsBanned)
            return ServiceResult<AuthResponse>.Fail(403, "account_banned", "Akun ini diblokir.");

        account.LastLoginAtUtc = Now;
        account.FailedLoginCount = 0;
        account.LockoutUntilUtc = null;
        if (client == ClientKinds.Game && securityOptions.Value.SingleGameSession && db.Entry(account).State != EntityState.Added)
            await RevokeActiveAsync(account.Id, ClientKinds.Game, RevokedElsewhere, ct);
        var response = IssueTokens(account, client, elevated: false);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ServiceResult<AuthResponse>.Fail(409, "account_taken", "Akun sedang dibuat dari perangkat lain. Coba lagi.");
        }
        return ServiceResult<AuthResponse>.Ok(response);
    }

    async Task<string> FreeUsernameAsync(GoogleIdentity identity, CancellationToken ct)
    {
        string source = !string.IsNullOrWhiteSpace(identity.Name) ? identity.Name! : identity.Email.Split('@')[0];
        string stem = NotUsernameChar().Replace(source.Replace(' ', '_'), "").Trim('_');
        if (stem.Length > 16) stem = stem[..16];
        if (stem.Length < 3) stem = "Petani";
        if (!await db.Accounts.AnyAsync(a => a.NormalizedUsername == stem.ToUpperInvariant(), ct)) return stem;
        for (int i = 0; i < 20; i++)
        {
            string candidate = stem + System.Security.Cryptography.RandomNumberGenerator.GetInt32(10, 9999);
            if (!await db.Accounts.AnyAsync(a => a.NormalizedUsername == candidate.ToUpperInvariant(), ct)) return candidate;
        }
        return "Petani" + System.Security.Cryptography.RandomNumberGenerator.GetInt32(100000, 999999);
    }
}
