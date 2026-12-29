using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Data;
using NatureParadise.Api.Portal;
using NatureParadise.Api.Saves;

namespace NatureParadise.Api.Tests;

public sealed class PortalTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    async Task<(HttpClient Http, AuthResponse Auth)> Account(string name, string client = "web")
    {
        var auth = await factory.RegisterAsync(factory.CreateClient(), name, client);
        return (factory.Authorized(auth.AccessToken), auth);
    }

    async Task<HttpClient> Login(string name, string client = "web")
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { login = name, password = "Rahasia123", client });
        response.EnsureSuccessStatusCode();
        return factory.Authorized((await response.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
    }

    /// <summary>Uploading a farm counts as having played, which unlocks the forum for new accounts.</summary>
    static async Task UploadFarm(HttpClient http, object? fishCollection = null)
    {
        string data = JsonSerializer.Serialize(new { gold = 0, day = 1, hasSlotInventory = true, inventorySlots = Array.Empty<object>(), fishCollection });
        var response = await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, data));
        response.EnsureSuccessStatusCode();
    }

    static async Task<string?> Code(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    async Task<HttpClient> Moderator(string name)
    {
        var (_, auth) = await Account(name);
        var admin = await Admin();
        var promote = await admin.PostAsJsonAsync($"/api/admin/accounts/{auth.Account.Id}/role", new RoleRequest("Moderator"));
        Assert.Equal(HttpStatusCode.NoContent, promote.StatusCode);
        return await Login(name); // the role travels in the token
    }

    Task<HttpClient> Admin() => factory.OwnerAsync().ContinueWith(t => t.Result.Http);

    [Fact]
    public async Task Empty_database_is_seeded_with_categories_pages_and_the_fish_book()
    {
        var client = factory.CreateClient();
        var categories = await client.GetFromJsonAsync<List<CategoryDto>>("/api/forum/categories");
        Assert.Contains(categories!, c => c.Slug == "pengumuman" && c.StaffOnlyThreads);
        Assert.Contains(categories!, c => c.Slug == "laporan-bug" && c.IsBugReports);

        var news = await client.GetFromJsonAsync<ArticlePage>("/api/articles?kind=news");
        Assert.Contains(news!.Items, a => a.Slug == "portal-desa-dibuka");
        var guides = await client.GetFromJsonAsync<ArticlePage>("/api/articles?kind=guide");
        Assert.True(guides!.Items.Count >= 3);
        Assert.Equal(guides.Items.OrderBy(a => a.SortOrder).Select(a => a.Slug), guides.Items.Select(a => a.Slug));

        var fish = await client.GetFromJsonAsync<List<FishDto>>("/api/fish");
        Assert.Equal(23, fish!.Count);
        // Legendary fish name the bait and the fishing spot they need.
        var eel = fish.Single(f => f.FishId == "fish.amethyst_rift_eel");
        Assert.Equal(("item.bait_deluxe", "pulau-c-tebing-barat"), (eel.BaitId, eel.SpotId));
        Assert.Equal("Deluxe Bait Lv.4", eel.BaitName);
        Assert.Null(fish.Single(f => f.FishId == "fish.pike").BaitId);
        var pike = fish.Single(f => f.FishId == "fish.pike");
        Assert.Equal("Rare", pike.Rarity);
        Assert.Equal((6, 10), (pike.StartHour, pike.EndHour));
        Assert.True(pike.SellPrice > 0);
        Assert.Equal("Legendary", fish.Last().Rarity);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/portal/stats")).StatusCode);
    }

    [Fact]
    public async Task New_accounts_must_play_before_posting_and_cooldowns_apply()
    {
        var (fresh, _) = await Account("warga_baru");
        var blocked = await fresh.PostAsJsonAsync("/api/forum/categories/umum/threads", new NewThreadRequest("Halo semuanya", "Salam kenal!"));
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal("forum_write_blocked", await Code(blocked));

        var (player, _) = await Account("petani_forum", "game");
        await UploadFarm(player);
        var created = await player.PostAsJsonAsync("/api/forum/categories/umum/threads", new NewThreadRequest("Tips panen jagung", "Siram tiap pagi."));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var thread = (await created.Content.ReadFromJsonAsync<ThreadSummaryDto>())!;

        var tooSoon = await player.PostAsJsonAsync("/api/forum/categories/umum/threads", new NewThreadRequest("Thread kedua", "Isi"));
        Assert.Equal((HttpStatusCode)429, tooSoon.StatusCode);
        Assert.Equal("forum_cooldown", await Code(tooSoon));

        var staffOnly = await player.PostAsJsonAsync("/api/forum/categories/pengumuman/threads", new NewThreadRequest("Pengumuman palsu", "Isi"));
        Assert.Equal("staff_only", await Code(staffOnly));

        // The author is still in the reply cooldown after posting; another player answers.
        var (other, _) = await Account("tetangga_forum", "game");
        await UploadFarm(other);
        var invalid = await other.PostAsJsonAsync($"/api/forum/threads/{thread.Id}/posts", new PostWriteRequest(" "));
        Assert.Equal("validation_failed", await Code(invalid));

        var later = await other.PostAsJsonAsync($"/api/forum/threads/{thread.Id}/posts", new PostWriteRequest("Terima kasih semuanya!"));
        Assert.Equal(HttpStatusCode.Created, later.StatusCode);

        var view = await factory.CreateClient().GetFromJsonAsync<ThreadResponse>($"/api/forum/threads/{thread.Id}");
        Assert.Equal(1, view!.Thread.ReplyCount);
        Assert.Equal(2, view.Posts.Count);
        Assert.False(view.CanReply);
        Assert.Equal("Masuk untuk membalas.", view.ReplyBlockedReason);
    }

    [Fact]
    public async Task Edit_window_likes_reports_and_moderation_work_together()
    {
        var (author, _) = await Account("penulis_forum", "game");
        await UploadFarm(author);
        var (reader, _) = await Account("pembaca_forum", "game");
        await UploadFarm(reader);
        var mod = await Moderator("moderator_desa");

        var thread = (await (await author.PostAsJsonAsync("/api/forum/categories/tips-trik/threads",
            new NewThreadRequest("Cara cepat dapat ikan", "Pakai **umpan** terbaik."))).Content.ReadFromJsonAsync<ThreadSummaryDto>())!;
        var opening = (await factory.CreateClient().GetFromJsonAsync<ThreadResponse>($"/api/forum/threads/{thread.Id}"))!.Posts.Single();

        Assert.Equal(HttpStatusCode.OK, (await author.PutAsJsonAsync($"/api/forum/posts/{opening.Id}", new PostWriteRequest("Pakai umpan terbaik!"))).StatusCode);
        Assert.Equal("not_author", await Code(await reader.PutAsJsonAsync($"/api/forum/posts/{opening.Id}", new PostWriteRequest("Diubah orang lain"))));

        var like = await (await reader.PostAsync($"/api/forum/posts/{opening.Id}/like", null)).Content.ReadFromJsonAsync<LikeResponse>();
        Assert.Equal(1, like!.LikeCount);
        await reader.PostAsync($"/api/forum/posts/{opening.Id}/like", null);
        var unlike = await (await reader.DeleteAsync($"/api/forum/posts/{opening.Id}/like")).Content.ReadFromJsonAsync<LikeResponse>();
        Assert.Equal(0, unlike!.LikeCount);

        Assert.Equal(HttpStatusCode.NoContent, (await reader.PostAsJsonAsync($"/api/forum/posts/{opening.Id}/report", new ReportRequest("spam", "iklan"))).StatusCode);
        Assert.Equal("already_reported", await Code(await reader.PostAsJsonAsync($"/api/forum/posts/{opening.Id}/report", new ReportRequest("spam", null))));
        Assert.Equal("own_post", await Code(await author.PostAsJsonAsync($"/api/forum/posts/{opening.Id}/report", new ReportRequest("spam", null))));

        Assert.Equal(HttpStatusCode.Forbidden, (await reader.GetAsync("/api/staff/forum/reports")).StatusCode);
        var reports = await mod.GetFromJsonAsync<List<ReportDto>>("/api/staff/forum/reports");
        var report = reports!.Single(r => r.PostId == opening.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await mod.PostAsJsonAsync($"/api/staff/forum/reports/{report.Id}/resolve", new ResolveReportRequest(null, true))).StatusCode);

        // Hiding the opening post hides the thread from players but not from staff.
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"/api/forum/threads/{thread.Id}")).StatusCode);
        var staffView = await mod.GetFromJsonAsync<ThreadResponse>($"/api/forum/threads/{thread.Id}");
        Assert.True(staffView!.Posts[0].IsHidden);
        Assert.NotNull(staffView.Posts[0].Body);

        var restored = await mod.PostAsJsonAsync($"/api/staff/forum/threads/{thread.Id}", new ThreadModerationRequest(true, true, false, null, null, "tidak apa-apa"));
        var summary = (await restored.Content.ReadFromJsonAsync<ThreadSummaryDto>())!;
        Assert.True(summary.IsPinned && summary.IsLocked && !summary.IsHidden);
        Assert.Equal("thread_locked", await Code(await reader.PostAsJsonAsync($"/api/forum/threads/{thread.Id}/posts", new PostWriteRequest("Balasan"))));

        var me = await reader.GetFromJsonAsync<AccountDto>("/api/account/me");
        Assert.Equal(HttpStatusCode.NoContent, (await mod.PostAsJsonAsync($"/api/staff/forum/mute/{me!.Id}", new MuteRequest(2, "spam"))).StatusCode);
        var muted = await reader.PostAsJsonAsync("/api/forum/categories/umum/threads", new NewThreadRequest("Aku dibisukan?", "Coba"));
        Assert.Equal("forum_write_blocked", await Code(muted));

        var log = await mod.GetFromJsonAsync<List<ModerationLogDto>>("/api/staff/moderation-log");
        Assert.Contains(log!, l => l.Action == "mute" && l.Actor == "moderator_desa");
        Assert.Contains(log!, l => l.Action == "report_resolve");
    }

    [Fact]
    public async Task Bug_reports_get_a_status_that_only_staff_change()
    {
        var (player, _) = await Account("pelapor_bug", "game");
        await UploadFarm(player);
        var mod = await Moderator("moderator_bug");
        var thread = (await (await player.PostAsJsonAsync("/api/forum/categories/laporan-bug/threads",
            new NewThreadRequest("Ikan hilang dari tas", "Langkah: 1. pancing 2. simpan"))).Content.ReadFromJsonAsync<ThreadSummaryDto>())!;
        Assert.Equal(BugStatus.New, thread.BugStatus);

        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync($"/api/staff/forum/threads/{thread.Id}", new ThreadModerationRequest(null, null, null, "diperbaiki", null, null))).StatusCode);
        var fixedThread = await (await mod.PostAsJsonAsync($"/api/staff/forum/threads/{thread.Id}",
            new ThreadModerationRequest(null, null, null, BugStatus.Fixed, null, null))).Content.ReadFromJsonAsync<ThreadSummaryDto>();
        Assert.Equal(BugStatus.Fixed, fixedThread!.BugStatus);
    }

    [Fact]
    public async Task Staff_write_articles_drafts_stay_private_and_players_cannot_write()
    {
        var mod = await Moderator("penulis_kabar");
        var (player, _) = await Account("bukan_penulis");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync("/api/staff/articles", new ArticleWriteRequest("news", null, "Judul", "", "Isi", null, 0, true))).StatusCode);

        var invalid = await mod.PostAsJsonAsync("/api/staff/articles", new ArticleWriteRequest("lain", "Slug Salah!", "x", "", "", null, 0, false));
        using (var problem = JsonDocument.Parse(await invalid.Content.ReadAsStringAsync()))
        {
            var errors = problem.RootElement.GetProperty("errors");
            foreach (var field in new[] { "kind", "title", "body", "slug" }) Assert.True(errors.TryGetProperty(field, out _), field);
        }

        var draft = await mod.PostAsJsonAsync("/api/staff/articles", new ArticleWriteRequest("news", null, "Festival Panen Raya!", "Akhir pekan ini", "## Acara\n\n- lomba", null, 0, false));
        Assert.Equal(HttpStatusCode.Created, draft.StatusCode);
        var article = (await draft.Content.ReadFromJsonAsync<ArticleDto>())!;
        Assert.Equal("festival-panen-raya", article.Slug);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/articles/festival-panen-raya")).StatusCode);

        var publish = await mod.PutAsJsonAsync($"/api/staff/articles/{article.Id}", new ArticleWriteRequest("news", article.Slug, article.Title, article.Summary, article.Body, null, 0, true));
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);
        var published = await factory.CreateClient().GetFromJsonAsync<ArticleDto>("/api/articles/festival-panen-raya");
        Assert.Equal("penulis_kabar", published!.AuthorName);
        Assert.NotNull(published.PublishedAtUtc);

        var duplicate = await mod.PostAsJsonAsync("/api/staff/articles", new ArticleWriteRequest("news", "festival-panen-raya", "Lain", "", "Isi", null, 0, true));
        Assert.Equal("validation_failed", await Code(duplicate));
    }

    [Fact]
    public async Task Only_real_images_can_be_uploaded_and_they_are_served_safely()
    {
        var mod = await Moderator("pengunggah");
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

        static MultipartFormDataContent Form(byte[] bytes, string name, string type)
        {
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(type);
            return new MultipartFormDataContent { { file, "file", name } };
        }

        var uploaded = await mod.PostAsync("/api/staff/media", Form(png, "titik.png", "image/png"));
        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        var media = (await uploaded.Content.ReadFromJsonAsync<MediaDto>())!;

        var svg = "<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray();
        var refused = await mod.PostAsync("/api/staff/media", Form(svg, "gambar.png", "image/png"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, refused.StatusCode);

        var served = await factory.CreateClient().GetAsync(media.Url);
        Assert.Equal("image/png", served.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", served.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(png, await served.Content.ReadAsByteArrayAsync());

        var gallery = await mod.PostAsJsonAsync("/api/staff/gallery", new GalleryWriteRequest(media.Id, "Kebun di pagi hari", 1));
        Assert.Equal(HttpStatusCode.Created, gallery.StatusCode);
        Assert.Contains(await factory.CreateClient().GetFromJsonAsync<List<GalleryDto>>("/api/gallery") ?? [], g => g.Caption == "Kebun di pagi hari");
    }

    [Fact]
    public async Task Fish_collection_and_records_come_from_farm_saves()
    {
        var (angler, _) = await Account("pemancing", "game");
        await UploadFarm(angler, new[]
        {
            new { fishId = "fish.koi", itemId = "item.koi", caughtCount = 3, largestSizeCm = 48.25f },
            new { fishId = "fish.pike", itemId = "item.pike", caughtCount = 1, largestSizeCm = 70f },
        });

        var mine = await angler.GetFromJsonAsync<List<FishCaughtDto>>("/api/fish/mine");
        Assert.Equal(3, mine!.Single(f => f.FishId == "fish.koi").CaughtCount);
        var records = await factory.CreateClient().GetFromJsonAsync<List<FishRecordDto>>("/api/fish/records");
        Assert.Contains(records!, r => r.FishId == "fish.pike" && r.Username == "pemancing" && r.SizeCm == 70f);

        var profile = await factory.CreateClient().GetFromJsonAsync<ProfileDto>("/api/profiles/PEMANCING");
        Assert.Equal(2, profile!.FishSpeciesCaught);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/fish/mine")).StatusCode);
    }

    [Fact]
    public async Task Releases_drive_the_download_page_and_the_game_version_check()
    {
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/releases/latest")).StatusCode);

        var insecure = await admin.PostAsJsonAsync("/api/admin/releases", new ReleaseWriteRequest("1.0.3", "windows", "http://contoh.test/game.zip", 100, null, "", true));
        Assert.Equal("validation_failed", await Code(insecure));
        var created = await admin.PostAsJsonAsync("/api/admin/releases",
            new ReleaseWriteRequest("1.0.10", "windows", "https://contoh.itch.io/nature-paradise", 123_456_789, new string('a', 64), "Perbaikan bug", true));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var settings = await admin.GetFromJsonAsync<PortalSettings>("/api/admin/portal-settings");
        settings!.MinGameVersion = "1.0.9";
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync("/api/admin/portal-settings", settings)).StatusCode);

        var old = await factory.CreateClient().GetFromJsonAsync<VersionCheckDto>("/api/game/version-check?version=1.0.2");
        Assert.True(old!.UpdateRequired);
        Assert.Equal("https://contoh.itch.io/nature-paradise", old.DownloadUrl);
        var current = await factory.CreateClient().GetFromJsonAsync<VersionCheckDto>("/api/game/version-check?version=1.0.10");
        Assert.False(current!.UpdateRequired || current.UpdateAvailable);
    }

    [Theory]
    [InlineData("1.0.10", "1.0.9", 1)]
    [InlineData("1.0", "1.0.0", 0)]
    [InlineData("0.9.9", "1.0", -1)]
    [InlineData("", "1.0", -1)]
    [InlineData("1.2.0-beta", "1.2.0", 0)]
    public void Versions_compare_numerically(string left, string right, int expected) =>
        Assert.Equal(expected, Math.Sign(SiteEndpoints.Compare(left, right)));

    [Fact]
    public async Task Admin_cannot_change_own_role_and_demotion_ends_sessions()
    {
        var admin = await Admin();
        var me = await admin.GetFromJsonAsync<AccountDto>("/api/account/me");
        Assert.Equal("self_role", await Code(await admin.PostAsJsonAsync($"/api/admin/accounts/{me!.Id}/role", new RoleRequest("Player"))));

        var (_, auth) = await Account("mantan_moderator");
        await admin.PostAsJsonAsync($"/api/admin/accounts/{auth.Account.Id}/role", new RoleRequest("Moderator"));
        var refreshToken = (await (await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { login = "mantan_moderator", password = "Rahasia123", client = "web" }))
            .Content.ReadFromJsonAsync<AuthResponse>())!.RefreshToken;
        await admin.PostAsJsonAsync($"/api/admin/accounts/{auth.Account.Id}/role", new RoleRequest("Player"));

        var refresh = await factory.CreateClient().PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(refreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        Assert.Equal("validation_failed", await Code(await admin.PostAsJsonAsync($"/api/admin/accounts/{auth.Account.Id}/role", new RoleRequest("Raja"))));
    }
}

/// <summary>Time-based forum rules. Separate database and clock, so moving time cannot disturb other tests.</summary>
public sealed class PortalClockTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task Account_age_unlocks_posting_and_edits_close_after_fifteen_minutes()
    {
        var fresh = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), "baru_sekali", "web")).AccessToken);
        var author = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), "penulis_waktu", "game")).AccessToken);
        string farm = JsonSerializer.Serialize(new { gold = 0, hasSlotInventory = true, inventorySlots = Array.Empty<object>() });
        (await author.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, farm))).EnsureSuccessStatusCode();

        var thread = (await (await author.PostAsJsonAsync("/api/forum/categories/umum/threads", new NewThreadRequest("Selamat pagi desa", "Halo!")))
            .Content.ReadFromJsonAsync<ThreadSummaryDto>())!;
        var opening = (await factory.CreateClient().GetFromJsonAsync<ThreadResponse>($"/api/forum/threads/{thread.Id}"))!.Posts.Single();
        Assert.Equal(HttpStatusCode.Forbidden, (await fresh.PostAsJsonAsync($"/api/forum/threads/{thread.Id}/posts", new PostWriteRequest("Halo juga"))).StatusCode);

        factory.Clock.Advance(TimeSpan.FromMinutes(16));
        var late = await author.PutAsJsonAsync($"/api/forum/posts/{opening.Id}", new PostWriteRequest("Terlambat"));
        Assert.Equal(HttpStatusCode.Forbidden, late.StatusCode);
        Assert.Contains("edit_window_closed", await late.Content.ReadAsStringAsync());

        factory.Clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(HttpStatusCode.Created, (await fresh.PostAsJsonAsync($"/api/forum/threads/{thread.Id}/posts", new PostWriteRequest("Halo juga"))).StatusCode);
    }
}
