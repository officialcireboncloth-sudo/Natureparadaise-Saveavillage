using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;

namespace NatureParadise.Api.Tests;

public sealed class CatalogEditingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    static GameTransaction Buy(string itemId, int qty, long price) => new($"buy-{Guid.NewGuid():N}", -price * qty, "shop_buy", itemId, qty, 0, null);

    async Task<HttpClient> Player(string name) =>
        factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), name, "game")).AccessToken);

    static async Task<WalletResponse> Send(HttpClient http, params GameTransaction[] txs)
    {
        var response = await http.PostAsJsonAsync("/api/wallet/transactions", new GameTransactionBatch([.. txs]));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WalletResponse>())!;
    }

    async Task<CatalogResponse> Catalog() => (await factory.CreateClient().GetFromJsonAsync<CatalogResponse>("/api/catalog"))!;

    /// <summary>Just enough of a PNG for the server's header check.</summary>
    static byte[] Png(int width, int height)
    {
        var bytes = new byte[40];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    static MultipartFormDataContent IconForm(byte[] data)
    {
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new("image/png");
        return new MultipartFormDataContent { { file, "icon", "icon.png" } };
    }

    [Fact]
    public async Task Name_description_and_shop_rules_reach_the_public_catalog_and_survive_an_import()
    {
        var admin = (await factory.OwnerAsync()).Http;
        int version = (await Catalog()).Version;

        var saved = await admin.PutAsJsonAsync("/api/admin/catalog/item.cucumber/details",
            new CatalogDetailsUpdate("  Timun Segar ", "Renyah dan dingin.", true, 5));
        saved.EnsureSuccessStatusCode();

        var catalog = await Catalog();
        Assert.True(catalog.Version > version);
        var cucumber = catalog.Items.Single(i => i.ItemId == "item.cucumber");
        Assert.Equal("Timun Segar", cucumber.DisplayName);
        Assert.Equal("Timun", cucumber.GameName);
        Assert.Equal("Timun Segar", cucumber.NameOverride);
        Assert.Equal("Renyah dan dingin.", cucumber.DescriptionOverride);
        Assert.True(cucumber.ShopHidden);
        Assert.Equal(5, cucumber.ShopDailyLimit);

        (await admin.PostAsJsonAsync("/api/admin/catalog/import", new { })).EnsureSuccessStatusCode();
        cucumber = (await Catalog()).Items.Single(i => i.ItemId == "item.cucumber");
        Assert.Equal("Timun Segar", cucumber.NameOverride);
        Assert.True(cucumber.ShopHidden);

        // Empty values (or the sheet's own name) mean "use the game's".
        (await admin.PutAsJsonAsync("/api/admin/catalog/item.cucumber/details", new CatalogDetailsUpdate("Timun", " ", false, 0))).EnsureSuccessStatusCode();
        cucumber = (await Catalog()).Items.Single(i => i.ItemId == "item.cucumber");
        Assert.Null(cucumber.NameOverride);
        Assert.Null(cucumber.DescriptionOverride);
        Assert.Equal("Timun", cucumber.DisplayName);

        var tooLong = await admin.PutAsJsonAsync("/api/admin/catalog/item.cucumber/details", new CatalogDetailsUpdate(new string('a', 61), null, false, -1));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task Hidden_items_and_daily_limits_are_enforced_on_shop_purchases()
    {
        var admin = (await factory.OwnerAsync()).Http;
        (await admin.PutAsJsonAsync("/api/admin/catalog/item.eggplant_seed/details", new CatalogDetailsUpdate(null, null, true, 0))).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync("/api/admin/catalog/item.seed/details", new CatalogDetailsUpdate(null, null, false, 5))).EnsureSuccessStatusCode();
        var seedPrice = (await Catalog()).Items.Single(i => i.ItemId == "item.seed").BuyPrice;
        var eggplantPrice = (await Catalog()).Items.Single(i => i.ItemId == "item.eggplant_seed").BuyPrice;

        var http = await Player("pembeli_terbatas");
        var result = await Send(http, Buy("item.eggplant_seed", 1, eggplantPrice), Buy("item.seed", 3, seedPrice), Buy("item.seed", 2, seedPrice), Buy("item.seed", 1, seedPrice));
        Assert.Equal([false, true, true, false], result.Results.Select(r => r.Accepted));
        Assert.Equal("not_for_sale", result.Results[0].Code);
        Assert.Equal("daily_limit", result.Results[3].Code);

        var today = await http.GetFromJsonAsync<ShopTodayDto>("/api/wallet/shop-today");
        Assert.Equal(5, today!.Items.Single(i => i.ItemId == "item.seed").Quantity);
        Assert.DoesNotContain(today.Items, i => i.ItemId == "item.eggplant_seed");

        (await admin.PutAsJsonAsync("/api/admin/catalog/item.seed/details", new CatalogDetailsUpdate(null, null, false, 0))).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync("/api/admin/catalog/item.eggplant_seed/details", new CatalogDetailsUpdate(null, null, false, 0))).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task New_items_in_the_sheet_are_listed_and_added_without_touching_edited_prices()
    {
        var admin = (await factory.OwnerAsync()).Http;
        // An admin price edit that a full import would overwrite.
        (await admin.PutAsJsonAsync("/api/admin/catalog/item.milk", new { buyPrice = 0, sellPrice = 444, sellPricesByStars = (int[]?)null })).EnsureSuccessStatusCode();
        // Pretend the team added two items in Unity: they are in Items.csv but not in the catalog.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            await db.Fish.Where(f => f.ItemId == "item.lake_bass").ExecuteDeleteAsync();
            await db.CatalogItems.Where(i => i.ItemId == "item.kiwi" || i.ItemId == "item.lake_bass").ExecuteDeleteAsync();
        }

        var pending = await admin.GetFromJsonAsync<CatalogPendingResult>("/api/admin/catalog/pending");
        Assert.Equal(["item.kiwi", "item.lake_bass"], pending!.Items.Select(i => i.ItemId).Order());

        int version = (await Catalog()).Version;
        var added = await (await admin.PostAsJsonAsync("/api/admin/catalog/add-new", new { })).Content.ReadFromJsonAsync<CatalogAddNewResult>();
        Assert.Equal(2, added!.Added.Count);
        Assert.Equal(1, added.Fish);

        var catalog = await Catalog();
        Assert.True(catalog.Version > version);
        Assert.Contains(catalog.Items, i => i.ItemId == "item.kiwi");
        Assert.Equal(444, catalog.Items.Single(i => i.ItemId == "item.milk").SellPrice);
        Assert.Empty((await admin.GetFromJsonAsync<CatalogPendingResult>("/api/admin/catalog/pending"))!.Items);

        // Nothing new: nothing changes.
        var again = await (await admin.PostAsJsonAsync("/api/admin/catalog/add-new", new { })).Content.ReadFromJsonAsync<CatalogAddNewResult>();
        Assert.Empty(again!.Added);
        Assert.Equal(catalog.Version, (await Catalog()).Version);
    }

    [Fact]
    public async Task Startup_sync_follows_the_game_sheet_but_keeps_admin_prices()
    {
        // A catalog made from an older sheet: an old name, an admin price, a missing item and an outdated fish.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            await db.CatalogItems.Where(i => i.ItemId == "item.fishing_junk_tin_can")
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.DisplayName, "Tin Can").SetProperty(i => i.SellPrice, 7));
            await db.CatalogItems.Where(i => i.ItemId == "item.coral_bastion").ExecuteDeleteAsync();
            await db.Fish.Where(f => f.FishId == "fish.giant_fish_kompasp")
                .ExecuteUpdateAsync(s => s.SetProperty(f => f.RequiredRodLevel, 1).SetProperty(f => f.RequiredBaitId, ""));
        }

        int version = (await Catalog()).Version;
        using (var scope = factory.Services.CreateScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<CatalogImporter>().SyncAsync(default);
            Assert.Contains("item.coral_bastion", result.Added);
            Assert.Contains("item.fishing_junk_tin_can", result.Updated);
            Assert.Equal(1, result.FishChanged);

            var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
            var tinCan = await db.CatalogItems.AsNoTracking().SingleAsync(i => i.ItemId == "item.fishing_junk_tin_can");
            Assert.Equal(("Kaleng Bekas", 7), (tinCan.DisplayName, tinCan.SellPrice));
            var giant = await db.Fish.AsNoTracking().SingleAsync(f => f.FishId == "fish.giant_fish_kompasp");
            Assert.Equal((2, "item.bait_quality"), (giant.RequiredRodLevel, giant.RequiredBaitId));
        }
        int synced = (await Catalog()).Version;
        Assert.True(synced > version);

        // Already in line: nothing changes, so game clients do not download the catalog again.
        using (var scope = factory.Services.CreateScope())
        {
            var again = await scope.ServiceProvider.GetRequiredService<CatalogImporter>().SyncAsync(default);
            Assert.Equal((0, 0, 0), (again.Added.Count, again.Updated.Count, again.FishChanged));
        }
        Assert.Equal(synced, (await Catalog()).Version);
    }

    [Fact]
    public void Daily_limits_reset_at_midnight_WIB()
    {
        // 16:59 UTC = 23:59 WIB, still the same day; 17:00 UTC = 00:00 WIB the next day.
        Assert.Equal(new DateTime(2026, 12, 14, 17, 0, 0), CatalogEditing.WibDayStartUtc(new DateTime(2026, 12, 15, 16, 59, 0)));
        Assert.Equal(new DateTime(2026, 12, 15, 17, 0, 0), CatalogEditing.WibDayStartUtc(new DateTime(2026, 12, 15, 17, 0, 0)));
    }

    [Fact]
    public async Task Uploaded_icons_are_served_with_a_version_and_can_be_removed()
    {
        var admin = (await factory.OwnerAsync()).Http;
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/admin/catalog/item.egg/icon", IconForm([1, 2, 3, 4]))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/admin/catalog/item.egg/icon", IconForm(Png(2048, 2048)))).StatusCode);

        var png = Png(128, 128);
        var uploaded = await admin.PutAsync("/api/admin/catalog/item.egg/icon", IconForm(png));
        uploaded.EnsureSuccessStatusCode();
        var egg = (await Catalog()).Items.Single(i => i.ItemId == "item.egg");
        Assert.True(egg.IconVersion > 0);

        var icon = await factory.CreateClient().GetAsync($"/api/catalog/item.egg/icon?v={egg.IconVersion}");
        icon.EnsureSuccessStatusCode();
        Assert.Equal("image/png", icon.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await icon.Content.ReadAsByteArrayAsync());
        Assert.Contains("immutable", icon.Headers.CacheControl!.ToString());

        // Players cannot change icons.
        var player = await Player("bukan_admin");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PutAsync("/api/admin/catalog/item.egg/icon", IconForm(png))).StatusCode);

        (await admin.DeleteAsync("/api/admin/catalog/item.egg/icon")).EnsureSuccessStatusCode();
        Assert.Equal(0, (await Catalog()).Items.Single(i => i.ItemId == "item.egg").IconVersion);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync("/api/catalog/item.egg/icon")).StatusCode);
    }

    [Fact]
    public async Task Sqlite_upgrade_adds_missing_tables_and_columns_and_keeps_rows()
    {
        string path = Path.Combine(Path.GetTempPath(), $"np-upgrade-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<GameDbContext>().UseSqlite($"Data Source={path};Pooling=False").Options;
        try
        {
            await using (var db = new GameDbContext(options))
            {
                await db.Database.EnsureCreatedAsync();
                db.CatalogItems.Add(new CatalogItem { ItemId = "item.test", DisplayName = "Uji", Category = "Food", SellPrice = 7 });
                await db.SaveChangesAsync();
                // Make it look like a database from before this feature.
                await db.Database.ExecuteSqlRawAsync("DROP TABLE \"CatalogIcons\"");
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"CatalogItems\" DROP COLUMN \"ShopHidden\"");
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"CatalogItems\" DROP COLUMN \"NameOverride\"");
            }
            await using (var db = new GameDbContext(options))
            {
                await SqliteSchemaUpgrade.RunAsync(db, NullLogger.Instance);
                var item = await db.CatalogItems.SingleAsync();
                Assert.Equal(7, item.SellPrice);
                Assert.False(item.ShopHidden);
                Assert.Null(item.NameOverride);
                db.CatalogIcons.Add(new CatalogIcon { ItemId = "item.test", Png = [1], Version = 1 });
                await db.SaveChangesAsync();
            }
        }
        finally { SqliteConnection.ClearAllPools(); File.Delete(path); }
    }
}
