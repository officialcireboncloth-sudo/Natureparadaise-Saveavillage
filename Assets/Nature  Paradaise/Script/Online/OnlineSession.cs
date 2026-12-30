using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The signed-in account and its tokens. The game is online-only: gameplay starts after
/// <see cref="SignIn"/> succeeds and the cloud saves are downloaded.
/// </summary>
public static class OnlineSession
{
    const string RefreshPrefKey = "NatureParadise.RefreshToken";
    const string Client = "game";

    static string accessToken, refreshToken;
    static DateTime accessExpiresUtc;
    static Task<ApiResponse> refreshInFlight;
    /// <summary>Changes on every sign-in/out so stale async work can tell it belongs to an old session.</summary>
    public static int Generation { get; private set; }

    public static OnlineAccount Account { get; private set; }
    public static bool IsSignedIn => Account != null && refreshToken != null;
    public static bool HasRememberedLogin => !string.IsNullOrEmpty(PlayerPrefs.GetString(RefreshPrefKey, ""));
    /// <summary>Message to show on the login screen after the player was signed out by the server.</summary>
    public static string PendingSignOutMessage { get; set; }

    /// <summary>Raised when the server ends the session (other device, ban, expired). Argument: message for the player.</summary>
    public static event Action<string> SessionEnded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain()
    {
        accessToken = refreshToken = null; Account = null; refreshInFlight = null;
        PendingSignOutMessage = null; SessionEnded = null; Generation++;
    }

    public static Task<ApiResponse> Login(string login, string password, bool remember) =>
        Authenticate("/api/auth/login", new LoginBody { login = login, password = password, client = Client }, remember);

    public static Task<ApiResponse> Register(string username, string email, string password, bool remember) =>
        Authenticate("/api/auth/register", new RegisterBody { username = username, email = email, password = password, client = Client }, remember);

    [Serializable] sealed class GoogleStartBody { public string client; }
    [Serializable] sealed class GoogleStartDto { public string url, pollToken; public int expiresInSeconds, pollIntervalSeconds; }
    [Serializable] sealed class GooglePollBody { public string pollToken; }

    /// <summary>
    /// "Masuk dengan Google": the server returns Google's sign-in page, which opens in the system browser;
    /// the game then polls until the browser has finished (or <paramref name="cancelled"/> says to stop).
    /// </summary>
    public static async Task<ApiResponse> GoogleSignIn(bool remember, Func<bool> cancelled)
    {
        var start = await ApiClient.Send("POST", "/api/auth/google/start", new GoogleStartBody { client = Client });
        if (!start.Ok) return start;
        var started = start.Read<GoogleStartDto>();
        Application.OpenURL(started.url);

        var until = DateTime.UtcNow.AddSeconds(Mathf.Max(30, started.expiresInSeconds));
        int interval = Mathf.Clamp(started.pollIntervalSeconds, 1, 10) * 1000;
        while (DateTime.UtcNow < until)
        {
            await Task.Delay(interval);
            if (cancelled != null && cancelled()) return ApiResponse.Failed("Login Google dibatalkan.");
            var poll = await ApiClient.Send("POST", "/api/auth/google/poll", new GooglePollBody { pollToken = started.pollToken });
            if (poll.status == 202 || poll.networkError) continue; // still in the browser, or a brief connection drop
            if (poll.Ok) Accept(poll.Read<AuthResult>(), remember);
            return poll;
        }
        return ApiResponse.Failed("Waktu login Google habis. Coba lagi.");
    }

    /// <summary>Signs in with the refresh token remembered from an earlier "Ingat saya" login.</summary>
    public static async Task<ApiResponse> ResumeRemembered()
    {
        string saved = PlayerPrefs.GetString(RefreshPrefKey, "");
        if (string.IsNullOrEmpty(saved)) return ApiResponse.Failed("Tidak ada login tersimpan.");
        var response = await ApiClient.Send("POST", "/api/auth/refresh", new RefreshBody { refreshToken = saved });
        if (response.Ok) Accept(response.Read<AuthResult>(), remember: true);
        else if (!response.Retryable) Forget();
        return response;
    }

    /// <summary>Calls an endpoint as the signed-in player, renewing the access token when needed.</summary>
    public static async Task<ApiResponse> Send(string method, string path, object body = null)
    {
        if (!IsSignedIn) return ApiResponse.Failed("Belum login.");
        int generation = Generation;

        if (DateTime.UtcNow >= accessExpiresUtc.AddSeconds(-60))
        {
            var renewed = await RenewAccessToken();
            if (!renewed.Ok) return renewed;
        }

        var response = await ApiClient.Send(method, path, body, accessToken);
        if (response.status == 401 && generation == Generation && IsSignedIn)
        {
            var renewed = await RenewAccessToken();
            if (!renewed.Ok) return renewed;
            response = await ApiClient.Send(method, path, body, accessToken);
        }
        return response;
    }

    /// <summary>A token that is still good for a while, for connections that are not plain requests. Null when signed out.</summary>
    public static async Task<string> FreshToken()
    {
        if (!IsSignedIn) return null;
        if (DateTime.UtcNow >= accessExpiresUtc.AddSeconds(-60) && !(await RenewAccessToken()).Ok) return null;
        return accessToken;
    }

    public static async Task<ApiResponse> SendBytes(string method, string path, byte[] data = null)
    {
        string token = await FreshToken();
        return token == null ? ApiResponse.Failed("Belum login.") : await ApiClient.SendBytes(method, path, data, token);
    }

    /// <summary>Player chose to log out: revoke the token on the server and forget it locally.</summary>
    public static async Task SignOut()
    {
        string token = refreshToken;
        Clear();
        Forget();
        if (token != null) await ApiClient.Send("POST", "/api/auth/logout", new RefreshBody { refreshToken = token });
    }

    /// <summary>The server rejected this session; drop it and tell the game to return to the login screen.</summary>
    public static void EndSession(string message)
    {
        if (!IsSignedIn) return;
        Clear();
        Forget();
        PendingSignOutMessage = message;
        Debug.LogWarning("[ONLINE] Sesi berakhir: " + message);
        SessionEnded?.Invoke(message);
    }

    static async Task<ApiResponse> Authenticate(string path, object body, bool remember)
    {
        var response = await ApiClient.Send("POST", path, body);
        if (response.Ok) Accept(response.Read<AuthResult>(), remember);
        return response;
    }

    static Task<ApiResponse> RenewAccessToken()
    {
        // Several requests may notice the expiry at once; they all wait for a single refresh
        // because the server treats a second use of the same refresh token as theft.
        if (refreshInFlight == null || refreshInFlight.IsCompleted) refreshInFlight = RenewOnce();
        return refreshInFlight;
    }

    static async Task<ApiResponse> RenewOnce()
    {
        int generation = Generation;
        bool remember = HasRememberedLogin;
        var response = await ApiClient.Send("POST", "/api/auth/refresh", new RefreshBody { refreshToken = refreshToken });
        if (generation != Generation) return ApiResponse.Failed("Sesi sudah berganti.");
        if (response.Ok) Accept(response.Read<AuthResult>(), remember);
        else if (!response.Retryable) EndSession(response.Message);
        return response;
    }

    static void Accept(AuthResult result, bool remember)
    {
        Generation++;
        Account = result.account;
        accessToken = result.accessToken;
        refreshToken = result.refreshToken;
        accessExpiresUtc = ParseUtc(result.accessTokenExpiresAtUtc, DateTime.UtcNow.AddMinutes(5));
        if (remember) PlayerPrefs.SetString(RefreshPrefKey, refreshToken);
        else PlayerPrefs.DeleteKey(RefreshPrefKey);
        PlayerPrefs.Save();
    }

    static void Clear()
    {
        Generation++;
        Account = null;
        accessToken = refreshToken = null;
        CloudSaveStore.Deactivate();
        OnlineWallet.Reset();
    }

    static void Forget()
    {
        PlayerPrefs.DeleteKey(RefreshPrefKey);
        PlayerPrefs.Save();
    }

    public static DateTime ParseUtc(string value, DateTime fallback) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : fallback;
}
