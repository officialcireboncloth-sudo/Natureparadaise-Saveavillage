using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// Where the game finds the backend. Order: <c>-server=URL</c> command-line argument, the
/// <c>NatureParadise.ServerUrl</c> PlayerPrefs key, then the local test server.
/// </summary>
public static class OnlineConfig
{
    public const string LocalServer = "http://localhost:5080";
    public const string ServerPrefKey = "NatureParadise.ServerUrl";
    static string baseUrl;

    public static string BaseUrl => baseUrl ??= Resolve();

    static string Resolve()
    {
        foreach (string arg in Environment.GetCommandLineArgs())
            if (arg.StartsWith("-server=", StringComparison.OrdinalIgnoreCase))
                return arg.Substring("-server=".Length).TrimEnd('/');
        string saved = PlayerPrefs.GetString(ServerPrefKey, "");
        return string.IsNullOrWhiteSpace(saved) ? LocalServer : saved.TrimEnd('/');
    }

    /// <summary>Another server for testing, remembered on this device. Nothing changes when the address makes no sense.</summary>
    public static void Use(string address)
    {
        address = (address ?? "").Trim().TrimEnd('/');
        if (address.Length > 0 && !address.Contains("://")) address = "http://" + address;
        if (address.Length > 0 && (!Uri.TryCreate(address, UriKind.Absolute, out Uri uri) || uri.Scheme != "http" && uri.Scheme != "https")) return;
        PlayerPrefs.SetString(ServerPrefKey, address);
        PlayerPrefs.Save();
        baseUrl = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => baseUrl = null;
}

/// <summary>Problem details returned by the server; <c>code</c> is stable, <c>detail</c> is shown to the player.</summary>
[Serializable]
public sealed class ApiProblem
{
    public string code, detail, title;
    public int status, currentVersion, retryAfterSeconds;
}

public sealed class ApiResponse
{
    public long status;
    public string body;
    /// <summary>The raw answer, only for <see cref="ApiClient.SendBytes"/>.</summary>
    public byte[] bytes;
    public bool networkError;
    public string networkMessage;
    ApiProblem problem;

    public bool Ok => !networkError && status >= 200 && status < 300;
    /// <summary>The server could not be reached or failed internally; the request is safe to retry.</summary>
    public bool Retryable => networkError || status >= 500 || status == 429 && Problem?.code != "account_locked";
    public ApiProblem Problem => problem ??= ParseProblem();
    public string ErrorCode => networkError ? "network_error" : !string.IsNullOrEmpty(Problem?.code) ? Problem.code : $"http_{status}";

    public string Message
    {
        get
        {
            if (networkError) return "Tidak bisa terhubung ke server. Periksa koneksi internet lalu coba lagi.";
            if (!string.IsNullOrEmpty(Problem?.detail)) return Problem.detail;
            if (status == 429) return "Terlalu banyak percobaan. Tunggu sebentar lalu coba lagi.";
            return $"Server mengalami gangguan ({status}). Coba lagi nanti.";
        }
    }

    public T Read<T>() => JsonUtility.FromJson<T>(body);

    ApiProblem ParseProblem()
    {
        if (string.IsNullOrEmpty(body) || body[0] != '{') return null;
        try { return JsonUtility.FromJson<ApiProblem>(body); }
        catch (ArgumentException) { return null; }
    }

    public static ApiResponse Failed(string message) => new() { networkError = true, networkMessage = message };
}

/// <summary>Thin JSON-over-HTTP wrapper. Awaiting it resumes on Unity's main thread.</summary>
public static class ApiClient
{
    public const int TimeoutSeconds = 20;

    public static Task<ApiResponse> Send(string method, string path, object body = null, string bearerToken = null) =>
        Run(method, path, body == null ? null : Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)), "application/json", bearerToken, false);

    /// <summary>For large packed data (a shared farm) instead of JSON.</summary>
    public static Task<ApiResponse> SendBytes(string method, string path, byte[] data, string bearerToken) =>
        Run(method, path, data, "application/octet-stream", bearerToken, true);

    static Task<ApiResponse> Run(string method, string path, byte[] data, string contentType, string bearerToken, bool raw)
    {
        var request = new UnityWebRequest(OnlineConfig.BaseUrl + path, method)
        {
            downloadHandler = new DownloadHandlerBuffer(),
            timeout = raw ? 60 : TimeoutSeconds,
        };
        if (data != null)
        {
            request.uploadHandler = new UploadHandlerRaw(data);
            request.SetRequestHeader("Content-Type", contentType);
        }
        request.SetRequestHeader("Accept", "application/json");
        if (!string.IsNullOrEmpty(bearerToken)) request.SetRequestHeader("Authorization", "Bearer " + bearerToken);

        var completion = new TaskCompletionSource<ApiResponse>();
        UnityWebRequestAsyncOperation operation;
        try
        {
            operation = request.SendWebRequest();
        }
        catch (InvalidOperationException error)
        {
            // Thrown when Player Settings forbid plain HTTP (release builds must use https).
            Debug.LogError($"[ONLINE] {method} {path} diblokir: {error.Message}");
            request.Dispose();
            return Task.FromResult(ApiResponse.Failed(error.Message));
        }

        operation.completed += _ =>
        {
            var response = new ApiResponse { status = request.responseCode, body = raw && request.responseCode < 300 ? null : request.downloadHandler?.text, bytes = raw ? request.downloadHandler?.data : null };
            if (request.result is UnityWebRequest.Result.ConnectionError or UnityWebRequest.Result.DataProcessingError)
            {
                response.networkError = true;
                response.networkMessage = request.error;
                Debug.LogWarning($"[ONLINE] {method} {path} gagal: {request.error}");
            }
            request.Dispose();
            completion.SetResult(response);
        };
        return completion.Task;
    }
}

// ---------- Wire formats (field names match the server's camelCase JSON) ----------

[Serializable]
public sealed class OnlineAccount
{
    public string id, username, email, role, createdAtUtc;
}

[Serializable]
public sealed class AuthResult
{
    public string accessToken, accessTokenExpiresAtUtc, refreshToken, refreshTokenExpiresAtUtc;
    public OnlineAccount account;
}

[Serializable] sealed class LoginBody { public string login, password, client; }
[Serializable] sealed class RegisterBody { public string username, email, password, client; }
[Serializable] sealed class RefreshBody { public string refreshToken; }

[Serializable]
public sealed class SaveSummaryDto
{
    public int slot, version, sizeBytes;
    public string sha256, updatedAtUtc;
}

/// <summary>JsonUtility cannot read a top-level array, so the list is wrapped before parsing.</summary>
[Serializable] sealed class SaveSummaryList { public SaveSummaryDto[] items; }

[Serializable]
public sealed class SaveDocumentDto
{
    public int slot, version;
    public string updatedAtUtc, data;
}

[Serializable] sealed class SaveWriteBody { public int expectedVersion; public string data; }
