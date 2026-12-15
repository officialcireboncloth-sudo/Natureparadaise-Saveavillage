using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Saves;
using NatureParadise.Api.Social;

namespace NatureParadise.Api.Tests;

public sealed class SocialTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary>A player who has played once (a cloud save), which unlocks writing for new accounts.</summary>
    async Task<HttpClient> Player(string name, object? save = null)
    {
        var http = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), name, "web")).AccessToken);
        string data = JsonSerializer.Serialize(save ?? new { gold = 0, day = 1, hasSlotInventory = true, inventorySlots = Array.Empty<object>() });
        (await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, data))).EnsureSuccessStatusCode();
        return http;
    }

    static async Task<string?> Code(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    [Fact]
    public async Task Group_chat_has_members_unread_counts_and_owner_rules()
    {
        var owner = await Player("grup_ketua");
        var dina = await Player("grup_dina");
        var eko = await Player("grup_eko");
        var fajar = await Player("grup_fajar");
        // Fajar blocked the owner, so the owner cannot put him in a group.
        (await fajar.PutAsJsonAsync("/api/chat/blocks/grup_ketua", new BlockRequest(true))).EnsureSuccessStatusCode();

        Assert.Equal("validation_failed", await Code(await owner.PostAsJsonAsync("/api/chat/groups", new GroupCreateRequest("ab", null, ["grup_dina"]))));
        Assert.Equal("no_members", await Code(await owner.PostAsJsonAsync("/api/chat/groups", new GroupCreateRequest("Sendiri", null, ["grup_fajar", "tidak_ada"]))));

        var created = await owner.PostAsJsonAsync("/api/chat/groups", new GroupCreateRequest("  Petani Kubis  ", "sprout", ["grup_dina", "grup_fajar"]));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var group = (await created.Content.ReadFromJsonAsync<GroupThreadDto>())!;
        Assert.Equal(("Petani Kubis", "sprout", true), (group.Name, group.Icon, group.IsOwner));
        Assert.Equal(["grup_ketua", "grup_dina"], group.Members.Select(m => m.Player.Username).OrderBy(n => n != "grup_ketua").ToArray());
        Assert.All(group.Messages, m => Assert.Equal("system", m.Kind));

        // Eko is not a member: the group does not exist for him.
        Assert.Equal(HttpStatusCode.NotFound, (await eko.GetAsync($"/api/chat/groups/{group.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await eko.PostAsJsonAsync($"/api/chat/groups/{group.Id}/messages", new MessageWriteRequest("halo"))).StatusCode);

        (await owner.PostAsJsonAsync($"/api/chat/groups/{group.Id}/messages", new MessageWriteRequest("Besok panen bareng?"))).EnsureSuccessStatusCode();
        var dinaList = (await dina.GetFromJsonAsync<List<GroupSummaryDto>>("/api/chat/groups"))!;
        var summary = Assert.Single(dinaList);
        Assert.Equal((1, "Besok panen bareng?", "grup_ketua"), (summary.Unread, summary.LastMessage, summary.LastSender));
        Assert.Equal(1, (await dina.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);
        (await dina.PostAsync($"/api/chat/groups/{group.Id}/read", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await dina.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);

        // Any member may add players; only the owner may rename or remove others.
        var add = (await (await dina.PostAsJsonAsync($"/api/chat/groups/{group.Id}/members", new GroupMembersRequest(["grup_eko", "grup_dina"]))).Content.ReadFromJsonAsync<GroupAddResultDto>())!;
        Assert.Equal(["grup_eko"], add.Added);
        Assert.Equal("grup_dina", Assert.Single(add.Skipped).Username);
        Assert.Equal(HttpStatusCode.Forbidden, (await dina.PutAsJsonAsync($"/api/chat/groups/{group.Id}", new GroupUpdateRequest("Ganti", null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dina.DeleteAsync($"/api/chat/groups/{group.Id}/members/grup_eko")).StatusCode);
        (await owner.PutAsJsonAsync($"/api/chat/groups/{group.Id}", new GroupUpdateRequest("Kelompok Tani", null))).EnsureSuccessStatusCode();

        // Eko joined after the first message: it is history, not unread.
        Assert.Equal(0, (await eko.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);
        var ekoThread = (await eko.GetFromJsonAsync<GroupThreadDto>($"/api/chat/groups/{group.Id}"))!;
        Assert.Equal("Kelompok Tani", ekoThread.Name);
        Assert.Contains(ekoThread.Messages, m => m.Kind == "text" && m.Body == "Besok panen bareng?");

        // A member Dina blocked shows up as a placeholder for her, and does not count as unread.
        (await dina.PutAsJsonAsync("/api/chat/blocks/grup_eko", new BlockRequest(true))).EnsureSuccessStatusCode();
        var ekoMsg = (await (await eko.PostAsJsonAsync($"/api/chat/groups/{group.Id}/messages", new MessageWriteRequest("Aku ikut!"))).Content.ReadFromJsonAsync<GroupMessageDto>())!;
        var dinaView = (await dina.GetFromJsonAsync<GroupThreadDto>($"/api/chat/groups/{group.Id}"))!.Messages.Single(m => m.Id == ekoMsg.Id);
        Assert.True(dinaView.FromBlocked);
        Assert.Equal("", dinaView.Body);
        Assert.Equal(0, (await dina.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);
        Assert.Equal(1, (await owner.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);

        // Members can report group messages; outsiders cannot.
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("groupmessage", ekoMsg.Id.ToString(), "spam", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await fajar.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("groupmessage", ekoMsg.Id.ToString(), "spam", null))).StatusCode);

        // The owner leaves: the longest-standing member takes over. Then the owner removes Eko.
        (await owner.DeleteAsync($"/api/chat/groups/{group.Id}/members/grup_ketua")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/chat/groups/{group.Id}")).StatusCode);
        var dinaNow = (await dina.GetFromJsonAsync<GroupThreadDto>($"/api/chat/groups/{group.Id}"))!;
        Assert.True(dinaNow.IsOwner);
        (await dina.DeleteAsync($"/api/chat/groups/{group.Id}/members/grup_eko")).EnsureSuccessStatusCode();
        Assert.Empty((await eko.GetFromJsonAsync<List<GroupSummaryDto>>("/api/chat/groups"))!);

        (await dina.DeleteAsync($"/api/chat/groups/{group.Id}")).EnsureSuccessStatusCode();
        Assert.Empty((await dina.GetFromJsonAsync<List<GroupSummaryDto>>("/api/chat/groups"))!);
    }

    [Fact]
    public async Task Stream_needs_an_account_and_statuses_get_likes_and_comments()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/stream")).StatusCode);

        var ana = await Player("stream_ana");
        var budi = await Player("stream_budi");
        var posted = await ana.PostAsJsonAsync("/api/stream", new StatusWriteRequest("  Panen kubis pertama! ", "panen"));
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var status = (await posted.Content.ReadFromJsonAsync<StatusDto>())!;
        Assert.Equal("Panen kubis pertama!", status.Body);

        // Cooldown between statuses, and unknown moods are refused.
        Assert.Equal("social_cooldown", await Code(await ana.PostAsJsonAsync("/api/stream", new StatusWriteRequest("Lagi", null))));
        Assert.Equal("validation_failed", await Code(await budi.PostAsJsonAsync("/api/stream", new StatusWriteRequest("Halo", "marah"))));

        (await budi.PutAsJsonAsync($"/api/stream/{status.Id}/like", new StatusLikeRequest(true))).EnsureSuccessStatusCode();
        (await budi.PostAsJsonAsync($"/api/stream/{status.Id}/comments", new CommentWriteRequest("Mantap!"))).EnsureSuccessStatusCode();

        var feed = (await budi.GetFromJsonAsync<StreamPage>("/api/stream"))!;
        var seen = feed.Items.Single(s => s.Id == status.Id);
        Assert.Equal(1, seen.LikeCount);
        Assert.True(seen.LikedByMe);
        Assert.Equal(1, seen.CommentCount);
        Assert.Equal("Mantap!", Assert.Single(seen.Comments).Body);
        Assert.False(seen.CanDelete);
        Assert.True(feed.CanPost);

        // Budi cannot delete Ana's status; Ana can delete Budi's comment under her own status.
        Assert.Equal(HttpStatusCode.Forbidden, (await budi.DeleteAsync($"/api/stream/{status.Id}")).StatusCode);
        (await ana.DeleteAsync($"/api/stream/comments/{seen.Comments[0].Id}")).EnsureSuccessStatusCode();
        var after = (await ana.GetFromJsonAsync<StreamPage>("/api/stream?author=stream_ana"))!;
        Assert.Equal(0, Assert.Single(after.Items).CommentCount);
    }

    [Fact]
    public async Task Reported_status_can_be_hidden_by_staff()
    {
        var cici = await Player("stream_cici");
        var dodi = await Player("stream_dodi");
        var status = (await (await cici.PostAsJsonAsync("/api/stream", new StatusWriteRequest("Beli koin murah di situs X", null))).Content.ReadFromJsonAsync<StatusDto>())!;
        Assert.Equal("own_content", await Code(await cici.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("status", status.Id.ToString(), "spam", null))));
        Assert.Equal(HttpStatusCode.Created, (await dodi.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("status", status.Id.ToString(), "spam", "Iklan"))).StatusCode);
        Assert.Equal("already_reported", await Code(await dodi.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("status", status.Id.ToString(), "spam", null))));

        Assert.Equal(HttpStatusCode.Forbidden, (await dodi.GetAsync("/api/staff/social/reports")).StatusCode);
        var admin = (await factory.OwnerAsync()).Http;
        var report = (await admin.GetFromJsonAsync<List<SocialReportDto>>("/api/staff/social/reports"))!.Single(r => r.TargetId == status.Id.ToString());
        (await admin.PostAsJsonAsync($"/api/staff/social/reports/{report.Id}/resolve", new SocialResolveRequest(true, null))).EnsureSuccessStatusCode();

        var feed = (await dodi.GetFromJsonAsync<StreamPage>("/api/stream?author=stream_cici"))!;
        Assert.Empty(feed.Items);
    }

    [Fact]
    public async Task Profile_reads_the_save_and_respects_privacy_settings()
    {
        var save = new
        {
            gold = 999, day = 23, hasSlotInventory = true, backpackLevel = 2, hasFishingProgress = true, fishingLevel = 4,
            villageProgress = new { level = 3 }, playerHouse = new { currentLevel = 2 },
            inventorySlots = new object[] { new { itemId = "item.egg", count = 5 }, new { itemId = "item.egg", count = 3 }, new { itemId = "item.spinach", count = 2 } },
            animals = new object[] { new { animalType = 0 }, new { animalType = 0 }, new { animalType = 4 } },
            personalAnimals = new object[] { new { species = 0, tamed = true }, new { species = 1, tamed = false } },
            fishCollection = new object[] { new { fishId = "a", caughtCount = 2 }, new { fishId = "b", caughtCount = 0 } },
            questSystem = new { quests = new object[] { new { questId = "q1", status = 4 }, new { questId = "q2", status = 2 } } },
            toolLevels = new object[] { new { tool = 1, level = 3 } },
        };
        var eka = await Player("profil_eka", save);
        var fani = await Player("profil_fani");

        var seen = (await fani.GetFromJsonAsync<PlayerProfileDto>("/api/players/profil_eka"))!;
        Assert.False(seen.IsMe);
        Assert.Null(seen.Settings);
        var g = seen.Game!;
        Assert.Equal(23, g.Day);
        Assert.Equal(3, g.VillageLevel);
        Assert.Equal(4, g.FishingLevel);
        Assert.Equal(2, g.HouseLevel);
        Assert.Equal(1, g.FishSpecies);
        Assert.Equal(1, g.QuestsCompleted);
        Assert.Equal(1, g.QuestsActive);
        Assert.Equal(8, g.Bag!.Single(b => b.ItemId == "item.egg").Count);
        Assert.Contains(g.Animals!, a => a.Key == "Ayam" && a.Count == 2);
        Assert.Equal("Anjing", Assert.Single(g.Companions!).Key);
        Assert.Equal(new ToolLevel("Cangkul", 3), Assert.Single(g.Tools!));
        Assert.Null(g.Marriage);
        Assert.True(seen.CanMessage);

        // Eka hides the bag and gold, then closes the profile.
        var settings = (await eka.GetFromJsonAsync<ProfileSettingsDto>("/api/players/me/settings"))! with { ShowInventory = false, ShowGold = false, Bio = "Petani kubis" };
        (await eka.PutAsJsonAsync("/api/players/me/settings", settings)).EnsureSuccessStatusCode();
        seen = (await fani.GetFromJsonAsync<PlayerProfileDto>("/api/players/profil_eka"))!;
        Assert.Null(seen.Game!.Bag);
        Assert.Null(seen.Game.Gold);
        Assert.Equal(23, seen.Game.Day);
        Assert.Equal("Petani kubis", seen.Bio);
        Assert.NotNull((await eka.GetFromJsonAsync<PlayerProfileDto>("/api/players/profil_eka"))!.Game!.Bag); // the owner always sees everything

        (await eka.PutAsJsonAsync("/api/players/me/settings", settings with { Visibility = "private" })).EnsureSuccessStatusCode();
        seen = (await fani.GetFromJsonAsync<PlayerProfileDto>("/api/players/profil_eka"))!;
        Assert.True(seen.IsPrivate);
        Assert.Null(seen.Game);
        Assert.Equal("", seen.Bio);

        Assert.Equal("validation_failed", await Code(await eka.PutAsJsonAsync("/api/players/me/settings", settings with { Avatar = 99 })));
    }

    [Fact]
    public async Task Players_chat_privately_and_blocking_stops_messages()
    {
        var gita = await Player("chat_gita");
        var hadi = await Player("chat_hadi");
        var outsider = await Player("chat_ika");

        var sent = await gita.PostAsJsonAsync("/api/chat/with/chat_hadi", new MessageWriteRequest("Halo, mau tukar telur?"));
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);
        var updates = (await hadi.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!;
        Assert.Equal(1, updates.Unread);

        var conversations = (await hadi.GetFromJsonAsync<List<ConversationDto>>("/api/chat/conversations"))!;
        var conv = Assert.Single(conversations);
        Assert.Equal("chat_gita", conv.With.Username);
        Assert.Equal(1, conv.Unread);

        var thread = (await hadi.GetFromJsonAsync<ChatThreadDto>("/api/chat/with/chat_gita"))!;
        Assert.False(Assert.Single(thread.Messages).Mine);
        (await hadi.PostAsync("/api/chat/with/chat_gita/read", null)).EnsureSuccessStatusCode();
        Assert.Equal(0, (await hadi.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.Unread);
        Assert.Empty((await outsider.GetFromJsonAsync<List<ConversationDto>>("/api/chat/conversations"))!);

        // A waiting long poll wakes up when a message arrives.
        long latest = (await gita.GetFromJsonAsync<ChatUpdatesDto>("/api/chat/updates"))!.LatestId;
        var waiting = gita.GetFromJsonAsync<ChatUpdatesDto>($"/api/chat/updates?after={latest}&unread=0&wait=true");
        await Task.Delay(200);
        (await hadi.PostAsJsonAsync("/api/chat/with/chat_gita", new MessageWriteRequest("Boleh!"))).EnsureSuccessStatusCode();
        var woke = await waiting.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(woke!.LatestId > latest);
        Assert.Equal(1, woke.Unread);

        // Hadi blocks Gita: she can no longer write to him, nor he to her until he unblocks.
        (await hadi.PutAsJsonAsync("/api/chat/blocks/chat_gita", new BlockRequest(true))).EnsureSuccessStatusCode();
        Assert.Equal("message_blocked", await Code(await gita.PostAsJsonAsync("/api/chat/with/chat_hadi", new MessageWriteRequest("Halo?"))));
        Assert.Equal("message_blocked", await Code(await hadi.PostAsJsonAsync("/api/chat/with/chat_gita", new MessageWriteRequest("Halo?"))));
        Assert.False((await gita.GetFromJsonAsync<PlayerProfileDto>("/api/players/chat_hadi"))!.CanMessage);
        (await hadi.PutAsJsonAsync("/api/chat/blocks/chat_gita", new BlockRequest(false))).EnsureSuccessStatusCode();
        (await gita.PostAsJsonAsync("/api/chat/with/chat_hadi", new MessageWriteRequest("Terima kasih"))).EnsureSuccessStatusCode();

        // Messages turned off: strangers are refused, but an existing chat can still be answered.
        var settings = (await hadi.GetFromJsonAsync<ProfileSettingsDto>("/api/players/me/settings"))!;
        (await hadi.PutAsJsonAsync("/api/players/me/settings", settings with { AllowMessages = false })).EnsureSuccessStatusCode();
        Assert.Equal("message_blocked", await Code(await outsider.PostAsJsonAsync("/api/chat/with/chat_hadi", new MessageWriteRequest("Hai"))));
        (await gita.PostAsJsonAsync("/api/chat/with/chat_hadi", new MessageWriteRequest("Sampai jumpa"))).EnsureSuccessStatusCode();

        // Only the recipient can report a message.
        var message = (await hadi.GetFromJsonAsync<ChatThreadDto>("/api/chat/with/chat_gita"))!.Messages.Last(m => !m.Mine);
        Assert.Equal("target_missing", await Code(await outsider.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("message", message.Id.ToString(), "kasar", null))));
        Assert.Equal(HttpStatusCode.Created, (await hadi.PostAsJsonAsync("/api/social/reports", new SocialReportRequest("message", message.Id.ToString(), "kasar", null))).StatusCode);
    }

    [Fact]
    public async Task Following_fills_the_following_tab_and_photos_invites_and_saves_work()
    {
        var eka = await Player("home_eka", new { gold = 0, day = 3, hasSlotInventory = true,
            inventorySlots = new object[] { new { itemId = "item.cabbage", count = 4 }, new { itemId = "item.apple_fruit_mutation", count = 1 } },
            personalAnimals = new object[] { new { species = 0, tamed = true }, new { species = 1, tamed = false } },
            toolLevels = new object[] { new { tool = 1, level = 2 }, new { tool = 3, level = 1 } } });
        var fani = await Player("home_fani");
        var gita = await Player("home_gita");

        // A gameplay photo (checked by content) with an "Ajak Main" invite.
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
        using var form = new MultipartFormDataContent { { new StringContent("Ayo mancing bareng!"), "body" }, { new StringContent("invite"), "kind" },
            { new ByteArrayContent(png), "image", "shot.png" } };
        var posted = await fani.PostAsync("/api/stream", form);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
        var invite = (await posted.Content.ReadFromJsonAsync<StatusDto>())!;
        Assert.Equal("invite", invite.Kind);
        Assert.NotNull(invite.ImageUrl);
        Assert.Equal("image/png", (await fani.GetAsync(invite.ImageUrl)).Content.Headers.ContentType?.MediaType);

        using var bad = new MultipartFormDataContent { { new StringContent("Bukan gambar"), "body" }, { new ByteArrayContent("<svg/>"u8.ToArray()), "image", "x.svg" } };
        Assert.Equal("validation_failed", await Code(await gita.PostAsync("/api/stream", bad)));
        (await gita.PostAsJsonAsync("/api/stream", new StatusWriteRequest("Status Gita", null))).EnsureSuccessStatusCode();

        // Eka follows Fani only: the Mengikuti tab shows Fani's status and not Gita's.
        var follow = await eka.PutAsJsonAsync("/api/players/home_fani/follow", new FollowRequest(true));
        Assert.Equal(1, (await follow.Content.ReadFromJsonAsync<FollowResponse>())!.Followers);
        Assert.Equal("self", await Code(await eka.PutAsJsonAsync("/api/players/home_eka/follow", new FollowRequest(true))));
        var following = (await eka.GetFromJsonAsync<StreamPage>("/api/stream?feed=following"))!;
        Assert.Contains(following.Items, s => s.Id == invite.Id);
        Assert.DoesNotContain(following.Items, s => s.Author.Username == "home_gita");

        // Saving a status puts it in the Disimpan tab for Eka only.
        (await eka.PutAsJsonAsync($"/api/stream/{invite.Id}/save", new StatusSaveRequest(true))).EnsureSuccessStatusCode();
        Assert.True((await eka.GetFromJsonAsync<StatusDto>($"/api/stream/{invite.Id}"))!.SavedByMe);
        Assert.Single((await eka.GetFromJsonAsync<StreamPage>("/api/stream?feed=saved"))!.Items);
        Assert.Empty((await fani.GetFromJsonAsync<StreamPage>("/api/stream?feed=saved"))!.Items);

        // Fani is online (she just used the portal) and shows as Eka's friend; the collection reads Eka's save.
        var home = (await eka.GetFromJsonAsync<HomeSidebarDto>("/api/players/me/home"))!;
        var friend = Assert.Single(home.Friends);
        Assert.Equal("home_fani", friend.Player.Username);
        Assert.True(friend.Online);
        Assert.Equal(1, home.FollowingCount);
        Assert.NotNull(home.Collection);
        Assert.Equal(1, home.Collection!.Pets);
        Assert.Equal(2, home.Collection.Tools);
        Assert.Equal(1, home.Collection.Crops);
        Assert.Equal(1, home.Collection.RareItems);
        Assert.InRange(home.Challenge.Progress, 0, home.Challenge.Target);

        var profile = (await fani.GetFromJsonAsync<PlayerProfileDto>("/api/players/home_eka"))!;
        Assert.Equal(1, profile.Following);
        var friends = (await fani.GetFromJsonAsync<FriendsDto>("/api/players/me/friends"))!;
        Assert.True(Assert.Single(friends.Followers).FollowsMe);

        // Deleting the status also deletes its photo.
        (await fani.DeleteAsync($"/api/stream/{invite.Id}")).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await fani.GetAsync(invite.ImageUrl)).StatusCode);
    }

    [Fact]
    public void Weeks_start_on_monday_in_western_indonesia_time()
    {
        var expected = new DateTime(2026, 12, 13, 17, 0, 0, DateTimeKind.Utc); // Monday 14 Dec 00:00 WIB
        Assert.Equal(expected, HomeService.WeekStartUtc(new DateTime(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(expected, HomeService.WeekStartUtc(new DateTime(2026, 12, 13, 18, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(expected.AddDays(-7), HomeService.WeekStartUtc(new DateTime(2026, 12, 13, 16, 0, 0, DateTimeKind.Utc)));
        Assert.True(CropItems.IsCrop("item.apple_fruit_mutation"));
        Assert.True(CropItems.IsCrop("item.cabbage"));
        Assert.False(CropItems.IsCrop("item.milk"));
    }
}
