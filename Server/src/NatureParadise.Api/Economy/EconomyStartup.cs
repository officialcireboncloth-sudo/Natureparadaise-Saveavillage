using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api.Data;

namespace NatureParadise.Api.Economy;

/// <summary>Defaults for the economy settings row, used only when the database is first created.</summary>
public sealed class EconomyDefaults
{
    public long StartingGold { get; set; } = 10_000;
    public int SalesTaxPercent { get; set; } = 5;
    public int ListingFeePercent { get; set; } = 1;
}

public static class EconomyStartup
{
    /// <summary>Creates the settings and treasury rows and imports the catalog when it is empty.</summary>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<GameDbContext>();
        var clock = sp.GetRequiredService<TimeProvider>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("EconomyStartup");

        if (!await db.EconomySettings.AnyAsync(ct))
        {
            var defaults = sp.GetRequiredService<IOptions<EconomyDefaults>>().Value;
            db.EconomySettings.Add(new EconomySettings
            {
                StartingGold = defaults.StartingGold,
                SalesTaxPercent = defaults.SalesTaxPercent,
                ListingFeePercent = defaults.ListingFeePercent,
            });
        }
        if (!await db.Treasury.AnyAsync(ct))
            db.Treasury.Add(new VillageTreasury { Balance = 0, UpdatedAtUtc = clock.GetUtcNow().UtcDateTime });
        await db.SaveChangesAsync(ct);

        if (await db.CatalogItems.AnyAsync(ct)) return;
        var importer = sp.GetRequiredService<CatalogImporter>();
        try { await importer.ImportAsync(ct); }
        catch (FileNotFoundException error)
        {
            log.LogWarning("Katalog kosong dan CSV tidak ditemukan: {Message}", error.Message);
        }
    }
}

/// <summary>Closes expired market listings every few minutes so unsold items reach the sellers' mailboxes.</summary>
public sealed class ListingExpiryService(IServiceScopeFactory scopes, ILogger<ListingExpiryService> log) : BackgroundService
{
    static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<MarketService>().ExpireDueAsync(stoppingToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                log.LogError(error, "Gagal memproses listing kedaluwarsa");
            }
        }
    }
}
