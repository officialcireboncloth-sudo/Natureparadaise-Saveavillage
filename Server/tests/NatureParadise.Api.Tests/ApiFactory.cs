using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NatureParadise.Api.Auth;

namespace NatureParadise.Api.Tests;

/// <summary>Runs the real API against a throwaway SQLite file per test class.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    readonly string dbPath = Path.Combine(Path.GetTempPath(), $"np-test-{Guid.NewGuid():N}.db");
    public const string AdminUsername = "admin_np";
    /// <summary>Tests move time forward with this instead of waiting.</summary>
    public MutableClock Clock { get; } = new();

    /// <summary>The real balance CSVs from the Unity project, found by walking up from the test binaries.</summary>
    static string BalanceDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Assets"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? ".", "Assets", "Nature  Paradaise", "Data", "Balance");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("Database:ConnectionString", $"Data Source={dbPath};Pooling=False");
        builder.UseSetting("Database:AutoCreate", "true");
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-0123456789-abcdefghijklmnop");
        builder.UseSetting("Security:AuthRequestsPerMinute", "10000");
        builder.UseSetting("Security:MaxFailedLogins", "3");
        builder.UseSetting("Catalog:CsvDirectory", BalanceDirectory());
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(dbPath); } catch (IOException) { }
    }

    public async Task<AuthResponse> RegisterAsync(HttpClient client, string username, string client_ = "game", string password = "Rahasia123")
    {
        var response = await client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(username, $"{username}@example.com", password, client_));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public HttpClient Authorized(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    readonly SemaphoreSlim ownerGate = new(1, 1);
    StaffLogin? owner;

    /// <summary>
    /// The Owner, created through the setup page with two-step verification, signed in on the web.
    /// Its client also carries a password re-confirmation token, so sensitive endpoints just work.
    /// </summary>
    public async Task<StaffLogin> OwnerAsync()
    {
        await ownerGate.WaitAsync();
        try
        {
            if (owner != null) return owner;
            var setup = Services.GetRequiredService<NatureParadise.Api.Admin.AdminSetupService>();
            var created = await CreateClient().PostAsJsonAsync("/api/admin-setup",
                new NatureParadise.Api.Admin.SetupRequest(setup.CurrentCode(), AdminUsername, $"{AdminUsername}@example.com", "Rahasia123"));
            created.EnsureSuccessStatusCode();
            var auth = (await created.Content.ReadFromJsonAsync<AuthResponse>())!;
            return owner = await EnableTwoFactorAndLoginAsync(auth, AdminUsername);
        }
        finally { ownerGate.Release(); }
    }

    /// <summary>Turns on two-step for a freshly signed-in web account, then signs in again with it.</summary>
    public async Task<StaffLogin> EnableTwoFactorAndLoginAsync(AuthResponse auth, string username)
    {
        var http = Authorized(auth.AccessToken);
        var setup = (await (await http.PostAsync("/api/account/2fa/setup", null)).Content.ReadFromJsonAsync<TwoFactorSetupDto>())!;
        if (!setup.QrCodeDataUrl.StartsWith("data:image/png;base64,")) throw new InvalidOperationException("QR code missing.");
        var enable = await http.PostAsJsonAsync("/api/account/2fa/enable", new TwoFactorCodeRequest(Totp.Code(setup.Secret, Totp.Step(Clock.GetUtcNow()))));
        enable.EnsureSuccessStatusCode();
        var codes = (await enable.Content.ReadFromJsonAsync<RecoveryCodesDto>())!.RecoveryCodes;
        var login = new StaffLogin(this, auth.Account.Id, username, new Queue<string>(codes));
        await login.SignInAsync();
        return login;
    }
}

/// <summary>A signed-in staff member. Codes for two-step come from the recovery codes (the test clock does not move).</summary>
public sealed class StaffLogin(ApiFactory factory, Guid id, string username, Queue<string> recoveryCodes)
{
    public Guid Id { get; } = id;
    public string Username { get; } = username;
    public HttpClient Http { get; private set; } = null!;
    public string AccessToken { get; private set; } = "";
    public AuthResponse LastAuth { get; private set; } = null!;

    public async Task<string> NextCodeAsync()
    {
        if (recoveryCodes.Count == 1)
        {
            // Trade the last code for a fresh set.
            var renewed = await Bare().PostAsJsonAsync("/api/account/2fa/recovery-codes", new TwoFactorCodeRequest(recoveryCodes.Dequeue()));
            renewed.EnsureSuccessStatusCode();
            foreach (var code in (await renewed.Content.ReadFromJsonAsync<RecoveryCodesDto>())!.RecoveryCodes) recoveryCodes.Enqueue(code);
        }
        return recoveryCodes.Dequeue();
    }

    public async Task SignInAsync()
    {
        var client = factory.CreateClient();
        var first = (await (await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Username, "Rahasia123", "web"))).Content.ReadFromJsonAsync<AuthResponse>())!;
        if (!first.TwoFactorRequired) throw new InvalidOperationException("Expected a two-step challenge.");
        var second = await client.PostAsJsonAsync("/api/auth/login/2fa", new TwoFactorLoginRequest(first.ChallengeToken, await NextCodeAsync()));
        second.EnsureSuccessStatusCode();
        LastAuth = (await second.Content.ReadFromJsonAsync<AuthResponse>())!;
        AccessToken = LastAuth.AccessToken;
        Http = Bare();
        Http.DefaultRequestHeaders.Add(NatureParadise.Api.Admin.StaffSecurity.ReauthHeader, await ReauthTokenAsync());
    }

    /// <summary>A client with the access token only (no re-confirmation header).</summary>
    public HttpClient Bare() => factory.Authorized(AccessToken);

    public async Task<string> ReauthTokenAsync()
    {
        var response = await Bare().PostAsJsonAsync("/api/auth/reauth", new ReauthRequest("Rahasia123", await NextCodeAsync()));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ReauthResponse>())!.ReauthToken;
    }
}

public sealed class MutableClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}
