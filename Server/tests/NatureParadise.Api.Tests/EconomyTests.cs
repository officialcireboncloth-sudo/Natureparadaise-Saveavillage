using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Saves;

namespace NatureParadise.Api.Tests;

public sealed class EconomyTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    static int txCounter;
    static GameTransaction Tx(long amount, string reason, string? item = null, int qty = 0, string? refId = null, string? id = null) =>
        new(id ?? $"tx-{Interlocked.Increment(ref txCounter)}-{Guid.NewGuid():N}", amount, reason, item, qty, 0, refId);

    static async Task<WalletResponse> Send(HttpClient http, params GameTransaction[] txs)
    {
        var response = await http.PostAsJsonAsync("/api/wallet/transactions", new GameTransactionBatch([.. txs]));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<WalletResponse>())!;
    }

    async Task<HttpClient> Player(string name, string client = "game") =>
        factory.Authorized((await factory.RegisterAsync(factory.CreateClient(), name, client)).AccessToken);

    /// <summary>A minimal farm save in SaveManager's format holding the given stacks.</summary>
    static string FarmSave(params (string ItemId, int Count, int Quality, int Slot)[] stacks) =>
        JsonSerializer.Serialize(new
        {
            gold = 0, day = 1, hour = 8, minute = 0, hasSlotInventory = true,
            inventorySlots = stacks.Select(s => new { itemId = s.ItemId, assetName = "", itemName = "", count = s.Count, slotIndex = s.Slot, qualityStars = s.Quality, fishSizeCm = 0f, fishWeightKg = 0f }),
        });

    static async Task<string?> Code(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() : null;
    }

    [Fact]
    public async Task Catalog_is_imported_from_the_balance_csvs()
    {
        var catalog = await factory.CreateClient().GetFromJsonAsync<CatalogResponse>("/api/catalog");
        Assert.True(catalog!.Items.Count > 200);
        var milk = catalog.Items.Single(i => i.ItemId == "item.milk");
        Assert.Equal(400, milk.SellPrice);
        Assert.True(milk.Tradeable);
        Assert.Equal(200, milk.MinPrice);   // 50% of 400
        Assert.Equal(1200, milk.MaxPrice);  // 300% of 400
        Assert.Equal([55, 66, 83, 99, 121], catalog.Items.Single(i => i.ItemId == "item.apple_fruit").SellPricesByStars);
    }

    [Fact]
    public async Task New_wallet_starts_with_starting_gold_and_spending_is_checked()
    {
        var http = await Player("dompet_baru");
        Assert.Equal(10_000, (await http.GetFromJsonAsync<BalanceDto>("/api/wallet"))!.Balance);

        var result = await Send(http,
            Tx(-50, "shop_buy", "item.seed", 10),   // 10 seeds x 5 G: fair
            Tx(-10, "shop_buy", "item.seed", 10),   // underpaying: rejected
            Tx(-50, "shop_buy", "item.stone", 1),   // Blacksmith override price 50
            Tx(-20_000, "building"));               // more than the balance
        Assert.Equal([true, false, true, false], result.Results.Select(r => r.Accepted));
        Assert.Equal("price_mismatch", result.Results[1].Code);
        Assert.Equal("insufficient_funds", result.Results[3].Code);
        Assert.Equal(9_900, result.Balance);
    }

    [Fact]
    public async Task Income_is_capped_by_catalog_prices_and_refunds_must_match_a_purchase()
    {
        var http = await Player("pedagang");
        var spend = Tx(-50, "shop_buy", "item.seed", 10);
        var result = await Send(http,
            Tx(800, "sell_shop", "item.milk", 2),
            Tx(1_700, "sell_shop", "item.milk", 2),   // above 5★ (2 × 800)
            Tx(121, "sell_shop", "item.apple_fruit", 1),
            spend,
            Tx(50, "refund", refId: spend.ClientTxId),
            Tx(50, "refund", refId: spend.ClientTxId),
            Tx(5_000, "debug_grant"));
        Assert.Equal([true, false, true, true, true, false, false], result.Results.Select(r => r.Accepted));
        Assert.Equal("refund_duplicate", result.Results[5].Code);
        Assert.Equal("reason_not_allowed", result.Results[6].Code);
        Assert.Equal(10_000 + 800 + 121, result.Balance);
    }

    [Fact]
    public async Task Sale_ceiling_follows_the_game_quality_star_rules_per_category()
    {
        var http = await Player("bintang_lima");
        var result = await Send(http,
            Tx(24, "sell_shop", "item.spinach", 1),              // crop 12 G, 5★ = 2×
            Tx(25, "sell_shop", "item.spinach", 1),
            Tx(180, "sell_market_stand", "item.egg", 1),         // animal product 100 G, 5★ = 1.8×
            Tx(181, "sell_market_stand", "item.egg", 1),
            Tx(121, "shipping", "item.apple_fruit", 1),          // star prices from the sheet: 5★ = 121
            Tx(122, "shipping", "item.apple_fruit", 1),
            Tx(363, "sell_shop", "item.apple_fruit_mutation", 1), // mutation = 3× the source's best
            Tx(364, "sell_shop", "item.apple_fruit_mutation", 1),
            Tx(432, "sell_shop", "item.lake_bass", 1),           // fish 120 G × 4★ (1.8) × jumbo (2)
            Tx(433, "sell_shop", "item.lake_bass", 1));
        Assert.Equal([true, false, true, false, true, false, true, false, true, false], result.Results.Select(r => r.Accepted));
        Assert.All(result.Results.Where(r => !r.Accepted), r => Assert.Equal("price_mismatch", r.Code));
        Assert.Equal(10_000 + 24 + 180 + 121 + 363 + 432, result.Balance);
    }

    [Fact]
    public async Task Large_sale_within_catalog_price_is_not_blocked_by_the_generic_income_cap()
    {
        var http = await Player("pengirim_besar");
        // 300 milk at 400 G is above MaxEarnPerTransaction (100.000) but matches the catalog.
        var result = await Send(http,
            Tx(120_000, "shipping", "item.milk", 300),
            Tx(120_000, "quest_reward"));
        Assert.Equal([true, false], result.Results.Select(r => r.Accepted));
        Assert.Equal("income_too_large", result.Results[1].Code);
        Assert.Equal(10_000 + 120_000, result.Balance);
    }

    [Fact]
    public async Task Same_transaction_id_is_applied_once()
    {
        var http = await Player("kirim_ulang");
        var tx = Tx(-100, "building");
        await Send(http, tx);
        var again = await Send(http, tx);
        Assert.True(again.Results[0].Accepted);
        Assert.Equal(9_900, again.Balance);
    }

    [Fact]
    public async Task Web_client_cannot_send_game_transactions()
    {
        var web = await Player("hanya_web", "web");
        var response = await web.PostAsJsonAsync("/api/wallet/transactions", new GameTransactionBatch([Tx(100, "quest_reward")]));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Player_can_sell_own_bag_items_from_the_portal_while_the_game_is_closed()
    {
        var web = await Player("jual_web", "web");
        await web.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave(("item.milk", 7, 0, 4), ("item.milk", 2, 3, 5), ("item.egg", 3, 0, 6))));

        var sellable = (await web.GetFromJsonAsync<SellableDto>("/api/market/sellable"))!;
        Assert.True(sellable.HasSave);
        Assert.False(sellable.GameOnline);
        var milk = sellable.Items.Single(i => i.ItemId == "item.milk" && i.Quality == 0);
        Assert.Equal(7, milk.Count);
        Assert.True(milk.Tradeable);
        Assert.InRange(milk.SuggestedPrice, milk.MinPrice, milk.MaxPrice);
        Assert.Equal(2, sellable.Items.Single(i => i.ItemId == "item.milk" && i.Quality == 3).Count);

        var created = await web.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.milk", 0, 5, 500));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(2, (await web.GetFromJsonAsync<SellableDto>("/api/market/sellable"))!.Items.Single(i => i.ItemId == "item.milk" && i.Quality == 0).Count);

        // Once the game is in use with this account, the portal stops taking items out of the save.
        var game = factory.Authorized((await (await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new { login = "jual_web", password = "Rahasia123", client = "game" })).Content.ReadFromJsonAsync<NatureParadise.Api.Auth.AuthResponse>())!.AccessToken);
        (await game.GetAsync("/api/wallet")).EnsureSuccessStatusCode();
        Assert.True((await web.GetFromJsonAsync<SellableDto>("/api/market/sellable"))!.GameOnline);
        Assert.Equal("game_running", await Code(await web.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.egg", 0, 1, 500))));
        // The game itself may still sell.
        Assert.Equal(HttpStatusCode.Created, (await game.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.milk", 0, 2, 500))).StatusCode);
    }

    [Fact]
    public async Task Market_listing_escrows_save_items_and_purchase_pays_seller_minus_tax()
    {
        var seller = await Player("penjual_susu");
        await seller.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave(("item.milk", 7, 0, 4), ("item.milk", 2, 3, 5))));

        // Too cheap, and more than the save holds.
        Assert.Equal("price_out_of_range", await Code(await seller.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.milk", 0, 5, 100))));
        Assert.Equal("item_not_owned", await Code(await seller.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.milk", 0, 8, 500))));

        var created = await seller.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.milk", 0, 5, 500));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var listing = (await created.Content.ReadFromJsonAsync<CreateListingResponse>())!;
        Assert.Equal(25, listing.FeePaid);                 // 1% of 2,500
        Assert.Equal(10_000 - 25, listing.Balance);
        Assert.Equal(2, listing.SaveVersion);

        var save = (await seller.GetFromJsonAsync<SaveDocument>("/api/saves/1"))!;
        Assert.Equal(2, SaveInventory.Count(save.Data, "item.milk", 0));   // 7 - 5
        Assert.Equal(2, SaveInventory.Count(save.Data, "item.milk", 3));   // other quality untouched

        var buyer = await Player("pembeli_web", "web");
        var listed = await buyer.GetFromJsonAsync<List<ListingDto>>("/api/market/listings?itemId=item.milk");
        Assert.Contains(listed!, l => l.Id == listing.Listing.Id && l.SellerName == "penjual_susu" && !l.Mine);

        var bought = await buyer.PostAsJsonAsync($"/api/market/listings/{listing.Listing.Id}/buy", new BuyRequest(3));
        Assert.Equal(HttpStatusCode.OK, bought.StatusCode);
        Assert.Equal(10_000 - 1_500, (await bought.Content.ReadFromJsonAsync<BuyResponse>())!.Balance);

        Assert.Equal(10_000 - 25 + 1_500 - 75, (await seller.GetFromJsonAsync<BalanceDto>("/api/wallet"))!.Balance); // 5% tax

        // The seller sees what was sold and how much gold already reached the wallet; buyers do not.
        var mine = (await seller.GetFromJsonAsync<List<ListingDto>>("/api/market/listings/mine"))!.Single(l => l.Id == listing.Listing.Id);
        Assert.Equal((3, 1_425L, 75L, 25L), (mine.Sold, mine.Earned, mine.TaxPaid, mine.FeePaid));
        Assert.Equal(["pembeli_web"], mine.Buyers);
        Assert.Equal(0, (await buyer.GetFromJsonAsync<List<ListingDto>>("/api/market/listings?itemId=item.milk"))!.Single(l => l.Id == listing.Listing.Id).Earned);
        var sale = (await seller.GetFromJsonAsync<List<TradeDto>>("/api/market/trades/mine"))!.Single();
        Assert.Equal(("pembeli_web", false), (sale.Counterparty, sale.Bought));
        var treasury = await buyer.GetFromJsonAsync<BalanceDto>("/api/wallet");
        Assert.True(treasury!.Treasury >= 100);

        var mail = await buyer.GetFromJsonAsync<List<MailboxDto>>("/api/mailbox");
        Assert.Single(mail!);
        Assert.Equal(3, mail![0].Quantity);
        // Collecting is game-only; the web buyer sees it waiting.
        Assert.Equal(HttpStatusCode.Forbidden, (await buyer.PostAsync($"/api/mailbox/{mail[0].Id}/claim", null)).StatusCode);

        Assert.Equal("own_listing", await Code(await seller.PostAsJsonAsync($"/api/market/listings/{listing.Listing.Id}/buy", new BuyRequest(1))));
        Assert.Equal("not_enough_stock", await Code(await buyer.PostAsJsonAsync($"/api/market/listings/{listing.Listing.Id}/buy", new BuyRequest(5))));

        // Cancelling returns the 2 unsold units to the seller's mailbox, which the game can collect.
        var cancelled = await seller.PostAsync($"/api/market/listings/{listing.Listing.Id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        var returned = (await seller.GetFromJsonAsync<List<MailboxDto>>("/api/mailbox"))!.Single();
        Assert.Equal((2, "listing_cancelled"), (returned.Quantity, returned.Source));
        Assert.Equal(HttpStatusCode.OK, (await seller.PostAsync($"/api/mailbox/{returned.Id}/claim", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsync($"/api/mailbox/{returned.Id}/claim", null)).StatusCode);
    }

    [Fact]
    public async Task Stale_game_save_cannot_restore_escrowed_items()
    {
        var seller = await Player("penjual_curang");
        await seller.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave(("item.egg", 10, 0, 4))));
        var created = await seller.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.egg", 0, 10, 100));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        // The game still thinks it is on version 1 and tries to upload the eggs back.
        var stale = await seller.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(1, FarmSave(("item.egg", 10, 0, 4))));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Expired_listing_returns_items_to_mailbox()
    {
        var seller = await Player("penjual_lupa");
        await seller.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave(("item.wood", 20, 0, 4))));
        Assert.Equal(HttpStatusCode.Created, (await seller.PostAsJsonAsync("/api/market/listings", new CreateListingRequest("item.wood", 0, 20, 4))).StatusCode);

        factory.Clock.Advance(TimeSpan.FromHours(49));
        try
        {
            var mine = await seller.GetFromJsonAsync<List<ListingDto>>("/api/market/listings/mine");
            Assert.Equal("Expired", mine!.Single().Status);
            var mail = (await seller.GetFromJsonAsync<List<MailboxDto>>("/api/mailbox"))!.Single();
            Assert.Equal((20, "listing_expired"), (mail.Quantity, mail.Source));
        }
        finally
        {
            factory.Clock.Advance(TimeSpan.FromHours(-49));
        }
    }

    [Fact]
    public async Task Farm_reset_restores_starting_gold_once_per_cooldown()
    {
        var http = await Player("petani_ulang");
        await Send(http, Tx(-4_000, "building"));
        await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave()));

        var reset = await http.PostAsync("/api/farm/reset", null);
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        Assert.Equal(10_000, (await http.GetFromJsonAsync<BalanceDto>("/api/wallet"))!.Balance);
        Assert.Empty((await http.GetFromJsonAsync<List<SaveSummary>>("/api/saves"))!);

        await http.PutAsJsonAsync("/api/saves/1", new SaveWriteRequest(0, FarmSave()));
        var again = await http.PostAsync("/api/farm/reset", null);
        Assert.Equal("farm_reset_cooldown", await Code(again));
    }

    [Fact]
    public async Task Admin_sees_stats_and_can_change_prices_but_players_cannot()
    {
        var player = await Player("bukan_admin", "web");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync("/api/admin/stats")).StatusCode);

        var admin = (await factory.OwnerAsync()).Http;
        var stats = await admin.GetFromJsonAsync<StatsDto>("/api/admin/stats");
        Assert.True(stats!.Accounts >= 2);

        var before = (await factory.CreateClient().GetFromJsonAsync<CatalogResponse>("/api/catalog"))!.Version;
        var update = await admin.PutAsJsonAsync("/api/admin/catalog/item.egg", new CatalogPriceUpdate(0, 120, null));
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var after = (await factory.CreateClient().GetFromJsonAsync<CatalogResponse>("/api/catalog"))!;
        Assert.True(after.Version > before);
        Assert.Equal(120, after.Items.Single(i => i.ItemId == "item.egg").SellPrice);

        var flagged = await Player("terlalu_kaya");
        await Send(flagged, Tx(999_999, "quest_reward"));
        var flags = await admin.GetFromJsonAsync<List<FlagDto>>("/api/admin/flags");
        Assert.Contains(flags!, f => f.Username == "terlalu_kaya" && f.Code == "income_too_large");
    }
}
