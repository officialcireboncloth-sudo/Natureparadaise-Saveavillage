using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Auth;

namespace NatureParadise.Api.Tests;

public sealed class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    static async Task<string?> ErrorCode(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var code) ? code.GetString() : null;
    }

    [Fact]
    public async Task Register_then_login_with_username_or_email_from_game_and_web()
    {
        var http = factory.CreateClient();
        var registered = await factory.RegisterAsync(http, "petani_satu");
        Assert.Equal("petani_satu", registered.Account.Username);
        Assert.False(string.IsNullOrEmpty(registered.AccessToken));

        var byName = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("PETANI_SATU", "Rahasia123", "web"));
        Assert.Equal(HttpStatusCode.OK, byName.StatusCode);
        var byEmail = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("petani_satu@example.com", "Rahasia123", "game"));
        Assert.Equal(HttpStatusCode.OK, byEmail.StatusCode);

        var session = (await byEmail.Content.ReadFromJsonAsync<AuthResponse>())!;
        var me = await factory.Authorized(session.AccessToken).GetFromJsonAsync<AccountDto>("/api/account/me");
        Assert.Equal(registered.Account.Id, me!.Id);
    }

    [Fact]
    public async Task Duplicate_username_and_weak_input_are_rejected()
    {
        var http = factory.CreateClient();
        await factory.RegisterAsync(http, "kembar");

        var duplicate = await http.PostAsJsonAsync("/api/auth/register", new RegisterRequest("KEMBAR", "lain@example.com", "Rahasia123", "web"));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("username_taken", await ErrorCode(duplicate));

        var weak = await http.PostAsJsonAsync("/api/auth/register", new RegisterRequest("a b", "bukan-email", "pendek", "konsol"));
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        var body = await weak.Content.ReadAsStringAsync();
        Assert.Contains("username", body);
        Assert.Contains("email", body);
        Assert.Contains("password", body);
        Assert.Contains("client", body);
    }

    [Fact]
    public async Task Wrong_password_locks_account_after_limit()
    {
        var http = factory.CreateClient();
        await factory.RegisterAsync(http, "lupa_sandi");

        for (int i = 0; i < 3; i++)
        {
            var wrong = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("lupa_sandi", "Salah1234", "web"));
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }
        var locked = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("lupa_sandi", "Rahasia123", "web"));
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.Equal("account_locked", await ErrorCode(locked));
    }

    [Fact]
    public async Task Unknown_account_gets_same_error_as_wrong_password()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest("tidak_ada", "Rahasia123", "web"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("invalid_credentials", await ErrorCode(response));
    }

    [Fact]
    public async Task Refresh_rotates_token_and_reuse_ends_every_session()
    {
        var http = factory.CreateClient();
        var first = await factory.RegisterAsync(http, "rotasi", "web");

        var refreshed = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);

        var reused = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(first.RefreshToken));
        Assert.Equal("refresh_token_reused", await ErrorCode(reused));

        // The stolen-copy response also revokes the legitimate newer token.
        var afterReuse = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(second.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task Game_login_on_second_device_ends_first_game_session_but_not_web()
    {
        var http = factory.CreateClient();
        var deviceA = await factory.RegisterAsync(http, "dua_hp", "game");
        var web = (await (await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("dua_hp", "Rahasia123", "web"))).Content.ReadFromJsonAsync<AuthResponse>())!;
        var deviceB = await http.PostAsJsonAsync("/api/auth/login", new LoginRequest("dua_hp", "Rahasia123", "game"));
        Assert.Equal(HttpStatusCode.OK, deviceB.StatusCode);

        var oldGame = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(deviceA.RefreshToken));
        Assert.Equal("session_replaced", await ErrorCode(oldGame));
        var webStill = await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(web.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, webStill.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_refresh_token_and_protected_routes_need_a_token()
    {
        var http = factory.CreateClient();
        var session = await factory.RegisterAsync(http, "keluar", "web");
        Assert.Equal(HttpStatusCode.NoContent, (await http.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(session.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(session.RefreshToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await http.GetAsync("/api/account/me")).StatusCode);
    }
}
