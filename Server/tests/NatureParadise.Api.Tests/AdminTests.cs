using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Portal;

namespace NatureParadise.Api.Tests;

public sealed class TotpTests
{
    // RFC 6238 test secret "12345678901234567890" in base32.
    const string RfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1234567890L, "005924")]
    public void Matches_the_rfc_test_vectors(long unixSeconds, string expected) =>
        Assert.Equal(expected, Totp.Code(RfcSecret, Totp.Step(DateTimeOffset.FromUnixTimeSeconds(unixSeconds))));

    [Fact]
    public void A_code_cannot_be_used_twice()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1234567890);
        string code = Totp.Code(RfcSecret, Totp.Step(now));
        var step = Totp.Verify(RfcSecret, code, now, 0);
        Assert.NotNull(step);
        Assert.Null(Totp.Verify(RfcSecret, code, now, step!.Value));
        Assert.Null(Totp.Verify(RfcSecret, "000000", now, 0));
    }
}

/// <summary>First admin, two-step, staff powers, re-confirmation, team rules and the audit log.</summary>
public sealed class AdminTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    static async Task<string?> Code(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    async Task<AuthResponse> Login(string name, string client = "web") =>
        (await (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(name, "Rahasia123", client))).Content.ReadFromJsonAsync<AuthResponse>())!;

    /// <summary>Registers an account and has the Owner give it a role.</summary>
    async Task<AuthResponse> Staff(string name, string role)
    {
        var auth = await factory.RegisterAsync(factory.CreateClient(), name, "web");
        var owner = await factory.OwnerAsync();
        var promote = await owner.Http.PostAsJsonAsync($"/api/admin/accounts/{auth.Account.Id}/role", new RoleRequest(role));
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        return await Login(name);
    }

    [Fact]
    public async Task Setup_page_needs_the_console_code_and_closes_after_the_owner_exists()
    {
        var client = factory.CreateClient();
        var owner = await factory.OwnerAsync();
        Assert.False((await client.GetFromJsonAsync<SetupStatusDto>("/api/admin-setup"))!.Needed);
        var again = await client.PostAsJsonAsync("/api/admin-setup", new SetupRequest("AAAA-BBBB", "penyusup", "penyusup@example.com", "Rahasia123"));
        Assert.Equal("setup_done", await Code(again));

        var team = await owner.Http.GetFromJsonAsync<List<StaffMemberDto>>("/api/admin/team");
        var me = team!.Single(m => m.Id == owner.Id);
        Assert.Equal("Owner", me.Role);
        Assert.True(me.TwoFactorEnabled);
    }

    [Fact]
    public async Task Wrong_setup_code_is_refused()
    {
        using var fresh = new ApiFactory();
        var client = fresh.CreateClient();
        Assert.True((await client.GetFromJsonAsync<SetupStatusDto>("/api/admin-setup"))!.Needed);
        var wrong = await client.PostAsJsonAsync("/api/admin-setup", new SetupRequest("AAAA-BBBB", "pemilik", "pemilik@example.com", "Rahasia123"));
        Assert.Equal("setup_code_invalid", await Code(wrong));
        Assert.True((await client.GetFromJsonAsync<SetupStatusDto>("/api/admin-setup"))!.Needed);
    }

    [Fact]
    public async Task Staff_powers_need_two_step_for_admins_and_never_reach_the_game()
    {
        var owner = await factory.OwnerAsync();

        // Game login of the Owner: a player token, and no two-step challenge.
        var game = await Login(ApiFactory.AdminUsername, "game");
        Assert.False(game.TwoFactorRequired);
        Assert.Equal("Player", game.Account.Role);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.Authorized(game.AccessToken).GetAsync("/api/admin/stats")).StatusCode);

        // Web login: password only gives a challenge, not tokens.
        var web = await Login(ApiFactory.AdminUsername);
        Assert.True(web.TwoFactorRequired);
        Assert.Equal("", web.AccessToken);
        var wrong = await factory.CreateClient().PostAsJsonAsync("/api/auth/login/2fa", new TwoFactorLoginRequest(web.ChallengeToken, "000000"));
        Assert.Equal("invalid_code", await Code(wrong));

        // A new admin without two-step acts as a player until it is set up.
        var admin = await Staff("admin_baru", "Admin");
        Assert.True(admin.Account.TwoFactorSetupRequired);
        Assert.Equal("Player", admin.Account.Role);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.Authorized(admin.AccessToken).GetAsync("/api/admin/stats")).StatusCode);
        var verified = await factory.EnableTwoFactorAndLoginAsync(admin, "admin_baru");
        Assert.Equal("Admin", verified.LastAuth.Account.Role);
        Assert.Equal(HttpStatusCode.OK, (await verified.Http.GetAsync("/api/admin/stats")).StatusCode);
        // Staff sessions end after 30 minutes without activity.
        Assert.True(verified.LastAuth.RefreshTokenExpiresAtUtc <= factory.Clock.GetUtcNow().UtcDateTime.AddMinutes(31));
        // Admins cannot switch two-step off.
        var disable = await verified.Bare().PostAsJsonAsync("/api/account/2fa/disable", new TwoFactorDisableRequest("Rahasia123", await verified.NextCodeAsync()));
        Assert.Equal("two_factor_required", await Code(disable));

        // Moderators get their powers on the web without two-step.
        var moderator = await Staff("moderator_web", "Moderator");
        Assert.Equal("Moderator", moderator.Account.Role);
        Assert.Equal(HttpStatusCode.OK, (await factory.Authorized(moderator.AccessToken).GetAsync("/api/staff/forum/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.Authorized(moderator.AccessToken).GetAsync("/api/admin/stats")).StatusCode);

        var failures = await owner.Http.GetFromJsonAsync<AuditPageDto>("/api/admin/audit?action=staff_login_failed");
        Assert.Contains(failures!.Entries, e => e.TargetId == owner.Id.ToString() && e.ActorId == null);
    }

    [Fact]
    public async Task Sensitive_actions_need_password_confirmation_and_are_audited_with_before_and_after()
    {
        var owner = await factory.OwnerAsync();
        var player = await factory.RegisterAsync(factory.CreateClient(), "pemain_hadiah", "game");

        var noConfirm = await owner.Bare().PostAsJsonAsync($"/api/admin/accounts/{player.Account.Id}/adjust", new AdjustRequest(500, "hadiah lomba"));
        Assert.Equal("reauth_required", await Code(noConfirm));
        var badConfirm = await owner.Bare().PostAsJsonAsync("/api/auth/reauth", new ReauthRequest("SalahPassword1", await owner.NextCodeAsync()));
        Assert.Equal("reauth_failed", await Code(badConfirm));

        var ok = await owner.Http.PostAsJsonAsync($"/api/admin/accounts/{player.Account.Id}/adjust", new AdjustRequest(500, "hadiah lomba"));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        var log = (await owner.Http.GetFromJsonAsync<AuditPageDto>($"/api/admin/audit?action=gold_adjust&targetId={player.Account.Id}"))!;
        var entry = Assert.Single(log.Entries);
        Assert.Equal(ApiFactory.AdminUsername, entry.Actor);
        Assert.Contains("\"balance\":", entry.Before);
        Assert.Contains("\"amount\":500", entry.After);
        // The IP comes from the connection (TestServer has none); the time is stamped by the same interceptor.
        Assert.NotEqual(default, entry.CreatedAtUtc);

        var settings = await owner.Http.GetFromJsonAsync<JsonElement>("/api/admin/settings");
        var changed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(settings.GetRawText())!;
        changed["salesTaxPercent"] = JsonSerializer.SerializeToElement(7);
        Assert.Equal(HttpStatusCode.OK, (await owner.Http.PutAsJsonAsync("/api/admin/settings", changed)).StatusCode);
        var settingsLog = (await owner.Http.GetFromJsonAsync<AuditPageDto>("/api/admin/audit?action=economy_settings"))!.Entries.First();
        Assert.Contains("\"salesTaxPercent\":5", settingsLog.Before);
        Assert.Contains("\"salesTaxPercent\":7", settingsLog.After);

        // The log has no way to be changed or deleted.
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await owner.Http.DeleteAsync("/api/admin/audit")).StatusCode);
    }

    [Fact]
    public async Task Only_the_owner_manages_admins_and_the_owner_cannot_be_touched()
    {
        var owner = await factory.OwnerAsync();
        var admin = await factory.EnableTwoFactorAndLoginAsync(await Staff("admin_kedua", "Admin"), "admin_kedua");
        var target = await factory.RegisterAsync(factory.CreateClient(), "calon_pengurus", "web");

        Assert.Equal("owner_only", await Code(await admin.Http.PostAsJsonAsync($"/api/admin/accounts/{target.Account.Id}/role", new RoleRequest("Admin"))));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.Http.PostAsJsonAsync($"/api/admin/accounts/{target.Account.Id}/role", new RoleRequest("Moderator"))).StatusCode);
        Assert.Equal("target_is_owner", await Code(await admin.Http.PostAsJsonAsync($"/api/admin/accounts/{owner.Id}/role", new RoleRequest("Player"))));
        Assert.Equal("target_is_owner", await Code(await admin.Http.PostAsJsonAsync($"/api/admin/accounts/{owner.Id}/ban", new BanRequest(true))));
        Assert.Equal("validation_failed", await Code(await owner.Http.PostAsJsonAsync($"/api/admin/accounts/{target.Account.Id}/role", new RoleRequest("Owner"))));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.Http.PostAsync($"/api/admin/accounts/{target.Account.Id}/reset-2fa", null)).StatusCode);
    }

    [Fact]
    public async Task Demoted_staff_lose_access_at_once_even_with_a_valid_token()
    {
        var owner = await factory.OwnerAsync();
        var moderator = await Staff("moderator_lama", "Moderator");
        var http = factory.Authorized(moderator.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/api/staff/forum/reports")).StatusCode);

        await owner.Http.PostAsJsonAsync($"/api/admin/accounts/{moderator.Account.Id}/role", new RoleRequest("Player"));
        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/staff/forum/reports")).StatusCode);

        var dashboard = await owner.Http.GetFromJsonAsync<DashboardDto>("/api/admin/dashboard");
        Assert.Contains(dashboard!.RecentActions, a => a.Action == "role_change");
    }
}
