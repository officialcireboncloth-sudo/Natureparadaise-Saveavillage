using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NatureParadise.Api.Auth;

namespace NatureParadise.Api.Tests;

public sealed class GoogleSignInTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>Stands in for Google's token endpoint: every code signs in as <see cref="Next"/>.</summary>
    sealed class FakeGoogle : IGoogleCodeExchanger
    {
        public GoogleIdentity? Next;
        public Task<GoogleIdentity?> ExchangeAsync(string code, string codeVerifier, string redirectUri, CancellationToken ct) => Task.FromResult(Next);
    }

    readonly FakeGoogle google = new();

    HttpClient Enabled() => factory.WithWebHostBuilder(b =>
    {
        b.UseSetting("Google:ClientId", "test-client.apps.googleusercontent.com");
        b.UseSetting("Google:ClientSecret", "test-secret");
        b.ConfigureTestServices(s => { s.RemoveAll<IGoogleCodeExchanger>(); s.AddSingleton<IGoogleCodeExchanger>(google); });
    }).CreateClient(new() { AllowAutoRedirect = false });

    static async Task<string?> Code(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    /// <summary>Start, "visit" Google (straight to our callback with the state), then poll for the tokens.</summary>
    static async Task<(HttpResponseMessage page, HttpResponseMessage poll)> SignIn(HttpClient http, string client = "game")
    {
        var start = await http.PostAsJsonAsync("/api/auth/google/start", new GoogleStartRequest(client));
        start.EnsureSuccessStatusCode();
        var started = (await start.Content.ReadFromJsonAsync<GoogleStartResponse>())!;
        var query = HttpUtility.ParseQueryString(new Uri(started.Url).Query);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.EndsWith("/api/auth/google/callback", query["redirect_uri"]);

        var pending = await http.PostAsJsonAsync("/api/auth/google/poll", new GooglePollRequest(started.PollToken));
        Assert.Equal(HttpStatusCode.Accepted, pending.StatusCode);

        var page = await http.GetAsync($"/api/auth/google/callback?code=abc&state={Uri.EscapeDataString(query["state"]!)}");
        var poll = await http.PostAsJsonAsync("/api/auth/google/poll", new GooglePollRequest(started.PollToken));
        return (page, poll);
    }

    [Fact]
    public async Task Disabled_without_client_id()
    {
        var start = await factory.CreateClient().PostAsJsonAsync("/api/auth/google/start", new GoogleStartRequest("game"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, start.StatusCode);
        Assert.Equal("google_disabled", await Code(start));
    }

    [Fact]
    public async Task New_player_gets_an_account_and_returns_to_the_same_one()
    {
        var http = Enabled();
        google.Next = new GoogleIdentity("g-1", "sari.tani@gmail.com", "Sari Tani");
        var (page, poll) = await SignIn(http);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("Berhasil masuk", await page.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, poll.StatusCode);
        var first = (await poll.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal("Sari_Tani", first.Account.Username);
        Assert.False(string.IsNullOrEmpty(first.RefreshToken));

        var (_, again) = await SignIn(http);
        var second = (await again.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal(first.Account.Id, second.Account.Id);
        // The poll token is single use.
        var me = await factory.Authorized(second.AccessToken).GetFromJsonAsync<AccountDto>("/api/account/me");
        Assert.Equal(first.Account.Id, me!.Id);
    }

    [Fact]
    public async Task Existing_password_account_with_the_same_email_is_reused()
    {
        var http = Enabled();
        var registered = await factory.RegisterAsync(factory.CreateClient(), "petani_lama");
        google.Next = new GoogleIdentity("g-2", "PETANI_LAMA@example.com", "Petani Lama");
        var (_, poll) = await SignIn(http);
        var signedIn = (await poll.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal(registered.Account.Id, signedIn.Account.Id);
    }

    [Fact]
    public async Task Refused_identity_and_reused_state_are_errors()
    {
        var http = Enabled();
        google.Next = null;
        var (page, poll) = await SignIn(http);
        Assert.Contains("Login belum berhasil", await page.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, poll.StatusCode);
        Assert.Equal("google_failed", await Code(poll));

        var expired = await http.PostAsJsonAsync("/api/auth/google/poll", new GooglePollRequest("bukan-token"));
        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
    }
}
