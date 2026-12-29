using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Economy;

public sealed class CatalogOptions
{
    /// <summary>
    /// Folder holding the balance CSVs exported from the Excel sheet (Items.csv, Settings/Shops.csv,
    /// Schedules/CafeMenu.csv). Relative paths start at the API's content root.
    /// </summary>
    public string CsvDirectory { get; set; } = "../../../Assets/Nature  Paradaise/Data/Balance";
}

public sealed record CatalogImportResult(int Items, int ShopOverrides, int CafeOffers, string Directory);

/// <summary>An item in the data sheet that the server catalog does not have yet.</summary>
public sealed record PendingCatalogItem(string ItemId, string DisplayName, string Category, int BuyPrice, int SellPrice);
public sealed record CatalogPendingResult(List<PendingCatalogItem> Items, string Directory);
public sealed record CatalogAddNewResult(List<PendingCatalogItem> Added, int ShopOverrides, int CafeOffers, int Fish);
public sealed record CatalogSyncResult(List<string> Added, List<string> Updated, int FishChanged);

/// <summary>Reads the game's balance CSVs into the catalog tables. Admin price edits are overwritten.</summary>
public sealed partial class CatalogImporter(GameDbContext db, IOptions<CatalogOptions> options, IWebHostEnvironment env, TimeProvider clock, ILogger<CatalogImporter> log)
{
    [GeneratedRegex(@"priceOverrides\.Array\.data\[(\d+)\]\.price$")]
    private static partial Regex OverridePriceSetting();

    [GeneratedRegex(@"Item: (.+?)\.?\s*$")]
    private static partial Regex OverrideItemName();

    public string Directory => Path.GetFullPath(Path.Combine(env.ContentRootPath, options.Value.CsvDirectory));

    /// <summary>Everything the sheet holds, read once for a full import or for adding new items.</summary>
    sealed record Sheet(Dictionary<string, CatalogItem> Items, List<ShopPriceOverride> Overrides, List<CafeOffer> Cafe, List<FishSpecies> Fish, string Directory);

    /// <summary>Items in Items.csv that are not in the catalog yet (added in Unity and exported, not imported).</summary>
    public async Task<CatalogPendingResult> PendingAsync(CancellationToken ct)
    {
        var sheet = ReadSheet();
        var known = (await db.CatalogItems.AsNoTracking().Select(i => i.ItemId).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        return new CatalogPendingResult(sheet.Items.Values.Where(i => !known.Contains(i.ItemId)).Select(Pending).ToList(), sheet.Directory);
    }

    /// <summary>
    /// Adds only the items the catalog does not have yet, with their shop prices, cafe offers and fish entries.
    /// Prices and settings of items already in the catalog are not touched.
    /// </summary>
    public async Task<CatalogAddNewResult> AddNewAsync(CancellationToken ct)
    {
        var sheet = ReadSheet();
        var known = (await db.CatalogItems.AsNoTracking().Select(i => i.ItemId).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var added = sheet.Items.Values.Where(i => !known.Contains(i.ItemId)).ToList();
        if (added.Count == 0) return new CatalogAddNewResult([], 0, 0, 0);

        var newIds = added.Select(i => i.ItemId).ToHashSet(StringComparer.Ordinal);
        var overrides = sheet.Overrides.Where(o => newIds.Contains(o.ItemId)).ToList();
        var cafeIds = (await db.CafeOffers.AsNoTracking().Select(o => o.OfferId).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var cafe = sheet.Cafe.Where(o => newIds.Contains(o.ItemId) && !cafeIds.Contains(o.OfferId)).ToList();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.CatalogItems.AddRange(added);
        db.ShopPriceOverrides.AddRange(overrides);
        db.CafeOffers.AddRange(cafe);
        // The fish table has nothing admins edit, so it simply follows Fish.csv.
        int fish = await ReplaceFishIfChangedAsync(sheet.Fish, ct);
        await db.SaveChangesAsync(ct);
        await db.EconomySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogVersion, x => x.CatalogVersion + 1), ct);
        await transaction.CommitAsync(ct);
        log.LogInformation("Barang baru dari CSV ditambahkan: {Items}", string.Join(", ", newIds));
        return new CatalogAddNewResult(added.Select(Pending).ToList(), overrides.Count, cafe.Count, fish);
    }

    /// <summary>
    /// Brings the catalog in line with the game's current data sheet, run when the server starts:
    /// new items are added with their sheet prices, existing items take the sheet's names, categories and
    /// flags, and the fish table follows Fish.csv. Prices of existing items and everything admins set in the
    /// panel are left alone.
    /// </summary>
    public async Task<CatalogSyncResult> SyncAsync(CancellationToken ct)
    {
        var sheet = ReadSheet();
        var existing = await db.CatalogItems.ToDictionaryAsync(i => i.ItemId, ct);
        var now = clock.GetUtcNow().UtcDateTime;

        var added = sheet.Items.Values.Where(i => !existing.ContainsKey(i.ItemId)).ToList();
        var updated = new List<string>();
        foreach (var item in sheet.Items.Values)
            if (existing.TryGetValue(item.ItemId, out var current) && CopyGameFields(item, current, now))
                updated.Add(item.ItemId);

        var newIds = added.Select(i => i.ItemId).ToHashSet(StringComparer.Ordinal);
        var cafeIds = (await db.CafeOffers.AsNoTracking().Select(o => o.OfferId).ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.CatalogItems.AddRange(added);
        db.ShopPriceOverrides.AddRange(sheet.Overrides.Where(o => newIds.Contains(o.ItemId)));
        db.CafeOffers.AddRange(sheet.Cafe.Where(o => newIds.Contains(o.ItemId) && !cafeIds.Contains(o.OfferId)));
        int fish = await ReplaceFishIfChangedAsync(sheet.Fish, ct);
        var result = new CatalogSyncResult(newIds.ToList(), updated, fish);
        if (added.Count == 0 && updated.Count == 0 && fish == 0) return result;

        await db.SaveChangesAsync(ct);
        await db.EconomySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogVersion, x => x.CatalogVersion + 1), ct);
        await transaction.CommitAsync(ct);
        log.LogInformation("Katalog disesuaikan dengan data game: {Added} barang baru ({AddedIds}), {Updated} barang diperbarui ({UpdatedIds}), {Fish} ikan berubah",
            added.Count, string.Join(", ", newIds), updated.Count, string.Join(", ", updated), fish);
        return result;
    }

    /// <summary>Copies what the game owns (not prices, not admin settings); true when something changed.</summary>
    static bool CopyGameFields(CatalogItem sheet, CatalogItem current, DateTime now)
    {
        bool changed = current.DisplayName != sheet.DisplayName || current.Category != sheet.Category
            || current.MaxStack != sheet.MaxStack || current.IsKeyItem != sheet.IsKeyItem
            || current.IsNotSellable != sheet.IsNotSellable || current.IsMutatedCrop != sheet.IsMutatedCrop
            || current.MutationSourceItemId != sheet.MutationSourceItemId;
        if (!changed) return false;
        current.DisplayName = sheet.DisplayName;
        current.Category = sheet.Category;
        current.MaxStack = sheet.MaxStack;
        current.IsKeyItem = sheet.IsKeyItem;
        current.IsNotSellable = sheet.IsNotSellable;
        current.IsMutatedCrop = sheet.IsMutatedCrop;
        current.MutationSourceItemId = sheet.MutationSourceItemId;
        current.UpdatedAtUtc = now;
        return true;
    }

    /// <summary>Replaces the fish table with the sheet's when they differ; returns how many entries were added, changed or removed.</summary>
    async Task<int> ReplaceFishIfChangedAsync(List<FishSpecies> sheetFish, CancellationToken ct)
    {
        static string Key(FishSpecies f) => string.Join('|', f.FishId, f.ItemId, f.Rarity, f.WaterTypes, f.Seasons, f.Weather,
            f.StartHour, f.EndHour, f.RequiredRodLevel, f.MinSizeCm.ToString(CultureInfo.InvariantCulture),
            f.MaxSizeCm.ToString(CultureInfo.InvariantCulture), f.RequiredBaitId, f.RequiredSpotId);

        var current = (await db.Fish.AsNoTracking().ToListAsync(ct)).Select(Key).ToHashSet(StringComparer.Ordinal);
        var wanted = sheetFish.Select(Key).ToHashSet(StringComparer.Ordinal);
        if (current.SetEquals(wanted)) return 0;

        var currentIds = current.Select(k => k[..k.IndexOf('|')]).ToHashSet(StringComparer.Ordinal);
        var wantedIds = wanted.Select(k => k[..k.IndexOf('|')]).ToHashSet(StringComparer.Ordinal);
        int changed = wanted.Except(current).Count() + currentIds.Except(wantedIds).Count();

        await db.Fish.ExecuteDeleteAsync(ct);
        db.Fish.AddRange(sheetFish);
        return changed;
    }

    static PendingCatalogItem Pending(CatalogItem i) => new(i.ItemId, i.DisplayName, i.Category, i.BuyPrice, i.SellPrice);

    Sheet ReadSheet()
    {
        string dir = Directory;
        string itemsPath = Path.Combine(dir, "Items.csv");
        if (!File.Exists(itemsPath)) throw new FileNotFoundException($"Items.csv tidak ditemukan di {dir}. Atur Catalog:CsvDirectory.");

        var now = clock.GetUtcNow().UtcDateTime;
        var items = new Dictionary<string, CatalogItem>(StringComparer.Ordinal);
        // Shops.csv names items by asset file name or display name; both map back to an item id.
        var idByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in ReadCsv(itemsPath))
        {
            string id = row.Get("item_id");
            if (string.IsNullOrWhiteSpace(id)) continue;
            items[id] = new CatalogItem
            {
                ItemId = id,
                DisplayName = row.Get("display_name"),
                Category = row.Get("category"),
                BuyPrice = row.Int("buy_price"),
                SellPrice = row.Int("sell_price"),
                SellPricesByStars = row.Get("sell_prices_by_stars"),
                MaxStack = Math.Max(1, row.Int("max_stack")),
                IsKeyItem = row.Bool("is_key_item"),
                IsNotSellable = row.Bool("is_not_sellable"),
                IsMutatedCrop = row.Bool("is_mutated_crop"),
                MutationSourceItemId = NullIfEmpty(row.Get("mutation_source_item_id")),
                UpdatedAtUtc = now,
            };
            idByName.TryAdd(Path.GetFileNameWithoutExtension(row.Get("asset_path")), id);
            idByName.TryAdd(row.Get("display_name"), id);
        }

        var overrides = new List<ShopPriceOverride>();
        string shopsPath = Path.Combine(dir, "Settings", "Shops.csv");
        if (File.Exists(shopsPath))
        {
            foreach (var row in ReadCsv(shopsPath))
            {
                if (!OverridePriceSetting().IsMatch(row.Get("setting"))) continue;
                int price = row.Int("value");
                var name = OverrideItemName().Match(row.Get("description"));
                if (price < 0 || !name.Success) continue;
                if (!idByName.TryGetValue(name.Groups[1].Value.Trim(), out var itemId))
                {
                    log.LogWarning("Shops.csv: item '{Name}' tidak ada di Items.csv, override dilewati", name.Groups[1].Value);
                    continue;
                }
                overrides.Add(new ShopPriceOverride { ShopName = row.Get("asset_name"), ItemId = itemId, Price = price });
            }
        }

        var cafe = new List<CafeOffer>();
        string cafePath = Path.Combine(dir, "Schedules", "CafeMenu.csv");
        if (File.Exists(cafePath))
            foreach (var row in ReadCsv(cafePath))
                if (row.Bool("enabled") && !string.IsNullOrWhiteSpace(row.Get("offer_id")))
                    cafe.Add(new CafeOffer { OfferId = row.Get("offer_id"), ItemId = row.Get("item_id"), Price = row.Int("price") });

        // Buku Ikan: the fish table lives next to the price sheet and is imported with it.
        var fish = new List<FishSpecies>();
        string fishPath = Path.Combine(dir, "Fish.csv");
        if (File.Exists(fishPath))
            foreach (var row in ReadCsv(fishPath))
                if (!string.IsNullOrWhiteSpace(row.Get("fish_id")))
                    fish.Add(new FishSpecies
                    {
                        FishId = row.Get("fish_id"), ItemId = row.Get("item_id"), Rarity = row.Get("rarity"),
                        WaterTypes = row.Get("water_types"), Seasons = row.Get("seasons"), Weather = row.Get("weather"),
                        StartHour = row.Int("start_hour"), EndHour = row.Int("end_hour"), RequiredRodLevel = row.Int("required_rod_level"),
                        MinSizeCm = row.Float("minimum_size_cm"), MaxSizeCm = row.Float("maximum_size_cm"),
                        RequiredBaitId = row.Get("required_bait_id"), RequiredSpotId = row.Get("required_spot_id"),
                    });
        return new Sheet(items, overrides, cafe, fish, dir);
    }

    /// <summary>Full import: the sheet's prices replace the catalog's (admin name, icon and shop rules stay).</summary>
    public async Task<CatalogImportResult> ImportAsync(CancellationToken ct)
    {
        var (items, overrides, cafe, fish, dir) = ReadSheet();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Fish.ExecuteDeleteAsync(ct);
        db.Fish.AddRange(fish);
        await db.ShopPriceOverrides.ExecuteDeleteAsync(ct);
        await db.CafeOffers.ExecuteDeleteAsync(ct);
        var existing = await db.CatalogItems.ToDictionaryAsync(i => i.ItemId, ct);
        foreach (var item in items.Values)
        {
            if (existing.TryGetValue(item.ItemId, out var current))
            {
                // The sheet owns prices and names; what admins set in the panel (name, icon, shop rules) stays.
                var entry = db.Entry(current);
                var kept = CatalogItem.AdminFields.ToDictionary(f => f, f => entry.Property(f).CurrentValue);
                entry.CurrentValues.SetValues(item);
                foreach (var (field, value) in kept) entry.Property(field).CurrentValue = value;
            }
            else db.CatalogItems.Add(item);
        }
        db.ShopPriceOverrides.AddRange(overrides);
        db.CafeOffers.AddRange(cafe);
        await db.SaveChangesAsync(ct);
        await db.EconomySettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.CatalogVersion, x => x.CatalogVersion + 1), ct);
        await transaction.CommitAsync(ct);

        log.LogInformation("Katalog diimpor dari {Dir}: {Items} item, {Overrides} harga toko, {Cafe} menu cafe, {Fish} ikan", dir, items.Count, overrides.Count, cafe.Count, fish.Count);
        return new CatalogImportResult(items.Count, overrides.Count, cafe.Count, dir);
    }

    static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // ---------- Minimal RFC 4180 CSV reader (quoted fields, doubled quotes, newlines in quotes) ----------

    public sealed class CsvRow(Dictionary<string, int> header, List<string> cells)
    {
        public string Get(string column) => header.TryGetValue(column, out int i) && i < cells.Count ? cells[i].Trim() : "";
        public int Int(string column) => int.TryParse(Get(column), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
        public float Float(string column) => float.TryParse(Get(column), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
        public bool Bool(string column) => Get(column).Equals("TRUE", StringComparison.OrdinalIgnoreCase);
    }

    public static IEnumerable<CsvRow> ReadCsv(string path)
    {
        string text = File.ReadAllText(path, Encoding.UTF8).TrimStart('﻿');
        var rows = Parse(text);
        if (rows.Count == 0) yield break;
        var header = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows[0].Count; i++) header.TryAdd(rows[0][i].Trim(), i);
        for (int r = 1; r < rows.Count; r++)
            if (rows[r].Count > 1 || rows[r].Count == 1 && rows[r][0].Length > 0)
                yield return new CsvRow(header, rows[r]);
    }

    static List<List<string>> Parse(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else cell.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString()); cell.Clear();
                rows.Add(row); row = [];
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
