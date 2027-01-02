using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Saves;

namespace NatureParadise.Api.Tests;

public sealed class SaveTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    const string SampleSave = "{\"gold\":500,\"day\":3,\"hour\":8,\"minute\":0}";

    [Fact]
    public async Task Save_round_trip_with_versioning()
    {
        var session = await factory.RegisterAsync(factory.CreateClient(), "penabung");
        var http = factory.Authorized(session.AccessToken);

        var created = await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, SampleSave));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(1, (await created.Content.ReadFromJsonAsync<SaveSummary>())!.Version);

        var updated = await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(1, SampleSave.Replace("500", "650")));
        Assert.Equal(2, (await updated.Content.ReadFromJsonAsync<SaveSummary>())!.Version);

        var loaded = await http.GetFromJsonAsync<SaveDocument>("/api/saves/1");
        Assert.Equal(2, loaded!.Version);
        Assert.Contains("650", loaded.Data);

        var list = await http.GetFromJsonAsync<List<SaveSummary>>("/api/saves");
        Assert.Single(list!);
    }

    [Fact]
    public async Task Stale_device_cannot_overwrite_newer_save()
    {
        var session = await factory.RegisterAsync(factory.CreateClient(), "dua_perangkat");
        var http = factory.Authorized(session.AccessToken);
        await http.PutAsJsonAsync("/api/saves/5", new SaveWriteRequest(0, SampleSave));
        await http.PutAsJsonAsync("/api/saves/5", new SaveWriteRequest(1, SampleSave));

        var stale = await http.PutAsJsonAsync("/api/saves/5", new SaveWriteRequest(1, SampleSave));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var body = JsonDocument.Parse(await stale.Content.ReadAsStringAsync());
        Assert.Equal(2, body.RootElement.GetProperty("currentVersion").GetInt32());

        var doubleCreate = await http.PutAsJsonAsync("/api/saves/5", new SaveWriteRequest(0, SampleSave));
        Assert.Equal(HttpStatusCode.Conflict, doubleCreate.StatusCode);
    }

    [Fact]
    public async Task Players_cannot_see_each_others_saves()
    {
        var owner = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), "pemilik")).AccessToken);
        var other = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), "tetangga")).AccessToken);
        await owner.PutAsJsonAsync("/api/saves/2", new SaveWriteRequest(0, SampleSave));

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync("/api/saves/2")).StatusCode);
        Assert.Empty((await other.GetFromJsonAsync<List<SaveSummary>>("/api/saves"))!);
    }

    [Theory]
    [InlineData(0, SampleSave, HttpStatusCode.BadRequest)]
    [InlineData(6, SampleSave, HttpStatusCode.BadRequest)]
    [InlineData(1, "bukan json", HttpStatusCode.BadRequest)]
    [InlineData(1, "[1,2,3]", HttpStatusCode.BadRequest)]
    public async Task Invalid_slot_or_data_is_rejected(int slot, string data, HttpStatusCode expected)
    {
        var http = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), $"salah{slot}{data.Length}")).AccessToken);
        Assert.Equal(expected, (await http.PutAsJsonAsync($"/api/saves/{slot}", new SaveWriteRequest(0, data))).StatusCode);
    }

    [Fact]
    public async Task Oversized_save_is_rejected()
    {
        var http = factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), "kebesaran")).AccessToken);
        string huge = "{\"x\":\"" + new string('a', 2 * 1024 * 1024) + "\"}";
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, huge))).StatusCode);
    }
}
