using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NatureParadise.Api.Social;

namespace NatureParadise.Api.Tests;

public sealed class CoopTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    sealed record Farmer(string Name, string Token, Guid Id, HttpClient Http);

    async Task<Farmer> FarmerAsync(string name)
    {
        var auth = await factory.RegisterAsync(factory.CreateClient(), name, "game");
        return new Farmer(name, auth.AccessToken, auth.Account.Id, factory.Authorized(auth.AccessToken));
    }

    static async Task BefriendAsync(Farmer a, Farmer b)
    {
        (await a.Http.PutAsJsonAsync($"/api/players/{b.Name}/follow", new FollowRequest(true))).EnsureSuccessStatusCode();
        (await b.Http.PutAsJsonAsync($"/api/players/{a.Name}/follow", new FollowRequest(true))).EnsureSuccessStatusCode();
    }

    async Task<WebSocket> ConnectAsync(Farmer who, string path)
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Authorization = "Bearer " + who.Token;
        return await client.ConnectAsync(new Uri("ws://localhost/api/coop/" + path), Limit());
    }

    static CancellationToken Limit() => new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;
    static Task Say(WebSocket s, string text) => s.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, Limit());

    /// <summary>The next message, or "closed:reason".</summary>
    static async Task<string> Hear(WebSocket s)
    {
        var buffer = new byte[300_000];
        int n = 0;
        while (true)
        {
            var part = await s.ReceiveAsync(new ArraySegment<byte>(buffer, n, buffer.Length - n), Limit());
            if (part.MessageType == WebSocketMessageType.Close) return "closed:" + s.CloseStatusDescription;
            n += part.Count;
            if (part.EndOfMessage) return Encoding.UTF8.GetString(buffer, 0, n);
        }
    }

    static async Task<string?> Code(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    static async Task<string?> Knock(Farmer who, string owner)
    {
        using var r = await who.Http.PostAsync("/api/coop/knock/" + owner, null);
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("state", out var s) ? s.GetString() : doc.RootElement.GetProperty("code").GetString();
    }

    static async Task<string> Doors(Farmer f)
    {
        using var doc = JsonDocument.Parse(await f.Http.GetStringAsync("/api/coop/doors"));
        return string.Join(",", doc.RootElement.GetProperty("doors").EnumerateArray().Select(d => d.GetProperty("owner").GetProperty("username").GetString() + (d.GetProperty("online").GetBoolean() ? "+" : "-") + (d.GetProperty("free").GetBoolean() ? "grup" : "teman")));
    }

    /// <summary>Knocks, and the owner says yes.</summary>
    static async Task Admit(WebSocket owner, Farmer guest, string name)
    {
        var asking = Knock(guest, name);
        Assert.StartsWith("server|knock|", await Hear(owner));
        await Say(owner, "*|let|" + guest.Id);
        Assert.Equal("in", await asking);
    }

    static async Task GroupAsync(Farmer owner, params string[] members) =>
        (await owner.Http.PostAsJsonAsync("/api/chat/groups", new { name = "Klan Uji", icon = "leaf", members })).EnsureSuccessStatusCode();

    static async Task SaveFarmAsync(Farmer who) => (await who.Http.PutAsJsonAsync("/api/saves/1", new
    {
        expectedVersion = 0,
        data = "{\"day\":5,\"hour\":9,\"gold\":777,\"inventorySlots\":[{\"itemId\":\"rahasia\"}],\"mail\":{\"entries\":[]},\"fields\":[{\"fieldId\":\"f\"}],\"shippingBins\":[{\"id\":\"b\",\"listings\":[{\"itemId\":\"telur\"}]}]}",
    })).EnsureSuccessStatusCode();

    [Fact]
    public async Task Friends_knock_and_enter_only_with_the_owners_yes()
    {
        var host = await FarmerAsync("cpa_host"); var friend = await FarmerAsync("cpa_teman"); var stranger = await FarmerAsync("cpa_asing");
        await BefriendAsync(host, friend);
        Assert.Equal("coop_away", await Knock(friend, "cpa_host"));
        Assert.Equal("", await Doors(friend));

        using var room = await ConnectAsync(host, "host");
        Assert.StartsWith("server|open|", await Hear(room));
        Assert.Equal("cpa_host+teman", await Doors(friend));
        Assert.Equal("coop_strangers", await Knock(stranger, "cpa_host"));
        await stranger.Http.PutAsJsonAsync("/api/players/cpa_host/follow", new FollowRequest(true)); // one-sided is not friendship
        Assert.Equal("coop_strangers", await Knock(stranger, "cpa_host"));
        Assert.Equal("coop_own_farm", await Knock(host, "cpa_host"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostAsync("/api/coop/knock/cpa_host", null)).StatusCode);

        // Without a yes the door stays shut, also for someone who skips knocking.
        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(friend, "visit/cpa_host"));
        await Say(room, "*|let|" + friend.Id); // nobody is asking: means nothing later
        await Admit(room, friend, "cpa_host");
        using (var inside = await ConnectAsync(friend, "visit/cpa_host"))
        {
            Assert.Contains("cpa_host", await Hear(inside));
            Assert.StartsWith("server|join|", await Hear(room));
            await inside.CloseAsync(WebSocketCloseStatus.NormalClosure, "", Limit());
        }
        Assert.StartsWith("server|left|", await Hear(room));

        // One yes is one visit. This time the owner says no, and is left in peace for a while.
        await Assert.ThrowsAnyAsync<Exception>(() => ConnectAsync(friend, "visit/cpa_host"));
        var asking = Knock(friend, "cpa_host");
        Assert.StartsWith("server|knock|", await Hear(room));
        await Say(room, "*|deny|" + friend.Id);
        Assert.Equal("coop_refused", await asking);
        Assert.Equal("coop_refused", await Knock(friend, "cpa_host"));

        await host.Http.PutAsJsonAsync("/api/chat/blocks/cpa_teman", new BlockRequest(true));
        Assert.Equal("coop_away", await Knock(friend, "cpa_host"));
    }

    [Fact]
    public async Task An_unanswered_knock_disappears_from_the_owners_screen()
    {
        var host = await FarmerAsync("cpd_host"); var friend = await FarmerAsync("cpd_teman");
        await BefriendAsync(host, friend);
        using var room = await ConnectAsync(host, "host"); await Hear(room);
        Assert.Equal("waiting", await Knock(friend, "cpd_host"));
        Assert.StartsWith("server|knock|", await Hear(room));
        Assert.StartsWith("server|unknock|", await Hear(room));
    }

    [Fact]
    public async Task Same_group_visits_without_asking_and_while_the_owner_is_away()
    {
        var host = await FarmerAsync("cpe_host"); var mate = await FarmerAsync("cpe_klan"); var friend = await FarmerAsync("cpe_teman");
        await SaveFarmAsync(host);
        await BefriendAsync(host, friend);
        await GroupAsync(host, "cpe_klan");
        Assert.Equal("cpe_host-grup", await Doors(mate));
        Assert.Equal("away", await Knock(mate, "cpe_host"));
        Assert.Equal("coop_away", await Knock(friend, "cpe_host"));
        Assert.Equal("coop_away", await Code(await friend.Http.GetAsync("/api/coop/away/cpe_host")));

        // The farm, and nothing that is private.
        await using var zip = new GZipStream(new MemoryStream(await mate.Http.GetByteArrayAsync("/api/coop/away/cpe_host")), CompressionMode.Decompress);
        string farm = await new StreamReader(zip).ReadToEndAsync();
        Assert.Contains("\"fieldId\":\"f\"", farm); Assert.Contains("\"day\":5", farm);
        Assert.DoesNotContain("777", farm); Assert.DoesNotContain("rahasia", farm); Assert.DoesNotContain("mail", farm); Assert.DoesNotContain("telur", farm);

        // Help is kept for the owner; the same help twice counts once; anything that could harm is refused.
        object Help(string key, string action) => new { items = new[] { new { key, action } } };
        const string water = "{\"v\":\"water\",\"field\":\"f\",\"x\":1,\"z\":2}";
        Assert.Equal(HttpStatusCode.NoContent, (await mate.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("a", water))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await mate.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("a", water))).StatusCode);
        foreach (string bad in new[] { "hoe", "plant", "harvest", "cut", "" })
            Assert.Equal("coop_help_invalid", await Code(await mate.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("b" + bad, $"{{\"v\":\"{bad}\"}}"))));
        Assert.Equal("coop_away", await Code(await friend.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("c", water))));
        for (int i = 0; i < 20; i++) (await mate.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("g" + i, "{\"v\":\"gift\"}"))).EnsureSuccessStatusCode();
        Assert.Equal("coop_help_enough", await Code(await mate.Http.PostAsJsonAsync("/api/coop/away/cpe_host", Help("g20", "{\"v\":\"gift\"}"))));

        using var waiting = JsonDocument.Parse(await host.Http.GetStringAsync("/api/coop/helped"));
        var items = waiting.RootElement.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(21, items.Count);
        Assert.Equal(("cpe_klan", water), (items[0].GetProperty("name").GetString(), items[0].GetProperty("action").GetString()));
        await host.Http.PostAsJsonAsync("/api/coop/helped", new { lastId = items[^1].GetProperty("id").GetInt64() });
        Assert.Contains("\"items\":[]", await host.Http.GetStringAsync("/api/coop/helped"));

        // Owner in the game: straight in, nobody has to answer.
        using var room = await ConnectAsync(host, "host"); await Hear(room);
        Assert.Equal("in", await Knock(mate, "cpe_host"));
        using var inside = await ConnectAsync(mate, "visit/cpe_host");
        Assert.Contains("cpe_host", await Hear(inside));
        Assert.StartsWith("server|join|", await Hear(room));
    }

    [Fact]
    public async Task Being_put_in_a_group_by_a_stranger_does_not_open_the_farm()
    {
        var host = await FarmerAsync("cpf_host"); var stranger = await FarmerAsync("cpf_asing");
        await SaveFarmAsync(host);
        await GroupAsync(stranger, "cpf_host");
        Assert.Equal("coop_strangers", await Knock(stranger, "cpf_host"));
        Assert.Equal("coop_strangers", await Code(await stranger.Http.GetAsync("/api/coop/away/cpf_host")));
        Assert.Equal("", await Doors(stranger));
        // The other way round it does: whoever makes a group has chosen it.
        await SaveFarmAsync(stranger);
        Assert.Equal("away", await Knock(host, "cpf_asing"));
    }

    [Fact]
    public async Task Farm_is_handed_over_and_messages_carry_their_true_sender()
    {
        var host = await FarmerAsync("cpb_host"); var ani = await FarmerAsync("cpb_ani"); var budi = await FarmerAsync("cpb_budi");
        await BefriendAsync(host, ani); await BefriendAsync(host, budi);
        using var h = await ConnectAsync(host, "host"); await Hear(h);

        using var packed = new MemoryStream();
        await using (var zip = new GZipStream(packed, CompressionLevel.Fastest, true)) zip.Write(Encoding.UTF8.GetBytes("{\"day\":3,\"padding\":\"kebun\"}"));
        Assert.Equal("coop_world_invalid", await Code(await host.Http.PutAsync("/api/coop/world", new ByteArrayContent(new byte[64]))));
        Assert.Equal(HttpStatusCode.NoContent, (await host.Http.PutAsync("/api/coop/world", new ByteArrayContent(packed.ToArray()))).StatusCode);
        Assert.Equal("coop_not_open", await Code(await ani.Http.PutAsync("/api/coop/world", new ByteArrayContent(packed.ToArray()))));
        Assert.Equal("coop_not_inside", await Code(await ani.Http.GetAsync($"/api/coop/world/{host.Id}")));

        await Admit(h, ani, "cpb_host");
        using var a = await ConnectAsync(ani, "visit/cpb_host");
        Assert.Contains("cpb_host", await Hear(a));
        Assert.Contains("cpb_ani", await Hear(h));
        Assert.Equal(packed.ToArray(), await ani.Http.GetByteArrayAsync($"/api/coop/world/{host.Id}"));

        await Admit(h, budi, "cpb_host");
        using var b = await ConnectAsync(budi, "visit/cpb_host");
        await Hear(b);
        Assert.Contains("cpb_ani", await Hear(b));   // the newcomer learns who is already here
        Assert.Contains("cpb_budi", await Hear(a));
        Assert.Contains("cpb_budi", await Hear(h));

        // Moving reaches everyone; a wish reaches only the host; host-only messages from a guest go nowhere.
        await Say(a, "*|mv|1,2,3");
        Assert.Equal($"{ani.Id}|mv|1,2,3", await Hear(h));
        Assert.Equal($"{ani.Id}|mv|1,2,3", await Hear(b));
        await Say(a, "*|tile|palsu");
        await Say(a, "*|kick|" + budi.Id);
        await Say(a, "*|do|siram");
        Assert.Equal($"{ani.Id}|do|siram", await Hear(h));
        await Say(h, "*|tile|{\"x\":1}");
        Assert.Equal($"{host.Id}|tile|{{\"x\":1}}", await Hear(a));
        Assert.Equal($"{host.Id}|tile|{{\"x\":1}}", await Hear(b)); // and nothing slipped in before it
        await Say(h, $"{ani.Id}|hai|khusus");
        Assert.Equal($"{host.Id}|hai|khusus", await Hear(a));

        // Sent home by the owner: the connection ends and the door stays shut.
        await Say(h, "*|kick|" + ani.Id);
        Assert.Equal("closed:kicked", await Hear(a));
        Assert.StartsWith("server|left|", await Hear(b));
        Assert.StartsWith("server|left|", await Hear(h));
        Assert.Equal("coop_refused", await Knock(ani, "cpb_host"));

        // The host leaves: the farm closes for everybody.
        await h.CloseAsync(WebSocketCloseStatus.NormalClosure, "", Limit());
        Assert.Equal("closed:closed", await Hear(b));
        Assert.Equal("coop_away", await Knock(budi, "cpb_host"));
    }

    [Fact]
    public async Task Farm_fills_up_and_floods_or_oversized_messages_end_the_connection()
    {
        var host = await FarmerAsync("cpc_host"); var one = await FarmerAsync("cpc_satu"); var two = await FarmerAsync("cpc_dua");
        await GroupAsync(host, "cpc_satu", "cpc_dua");
        using var h = await ConnectAsync(host, "host?guests=1"); await Hear(h);
        using var a = await ConnectAsync(one, "visit/cpc_host"); await Hear(a);
        Assert.Equal("coop_full", await Knock(two, "cpc_host"));
        Assert.Equal("in", await Knock(one, "cpc_host")); // its own place
        await Say(a, "*|say|" + new string('x', 9000));
        Assert.Equal("closed:too_large", await Hear(a));

        for (int i = 0; i < 50 && await Knock(two, "cpc_host") == "coop_full"; i++) await Task.Delay(20);
        using var b = await ConnectAsync(two, "visit/cpc_host"); await Hear(b);
        try { for (int i = 0; i < 400; i++) await Say(b, "*|mv|0"); } catch (Exception e) when (e is WebSocketException or IOException or InvalidOperationException) { }
        Assert.Equal("closed:too_many", await Hear(b));
    }
}
