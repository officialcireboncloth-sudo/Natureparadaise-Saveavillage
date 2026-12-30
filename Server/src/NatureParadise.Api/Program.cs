using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NatureParadise.Api;
using NatureParadise.Api.Admin;
using NatureParadise.Api.Auth;
using NatureParadise.Api.Coop;
using NatureParadise.Api.Data;
using NatureParadise.Api.Economy;
using NatureParadise.Api.Portal;
using NatureParadise.Api.Saves;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;

services.Configure<DatabaseOptions>(builder.Configuration.GetSection("Database"));
services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
services.Configure<SecurityOptions>(builder.Configuration.GetSection("Security"));
services.Configure<SaveOptions>(builder.Configuration.GetSection("Saves"));
services.Configure<CatalogOptions>(builder.Configuration.GetSection("Catalog"));
services.Configure<EconomyDefaults>(builder.Configuration.GetSection("Economy"));
services.Configure<GoogleOptions>(builder.Configuration.GetSection("Google"));
services.AddHttpClient("google", c => c.Timeout = TimeSpan.FromSeconds(15));
services.AddSingleton<IGoogleCodeExchanger, GoogleCodeExchanger>();
services.AddSingleton<GoogleSignInStore>();
services.AddSingleton(TimeProvider.System);
services.AddHttpContextAccessor();
services.AddSingleton<AuditInterceptor>();

services.AddDbContext<GameDbContext>((sp, options) =>
{
    var db = sp.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    if (string.IsNullOrWhiteSpace(db.ConnectionString))
        throw new InvalidOperationException("Database:ConnectionString belum diisi.");
    switch (db.Provider.ToLowerInvariant())
    {
        case "sqlite": options.UseSqlite(db.ConnectionString); break;
        case "postgres": options.UseNpgsql(db.ConnectionString); break;
        default: throw new InvalidOperationException($"Database:Provider '{db.Provider}' tidak dikenal. Pakai Sqlite atau Postgres.");
    }
    options.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
});
// Encrypts two-step secrets; keys live in the database so they survive container rebuilds.
services.AddDataProtection().PersistKeysToDbContext<GameDbContext>().SetApplicationName("NatureParadise");
services.AddScoped<TwoFactorService>();
services.AddSingleton<AdminSetupService>();

services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
services.AddSingleton<TokenService>();
services.AddScoped<AuthService>();
services.AddScoped<CatalogImporter>();
services.AddScoped<EconomyService>();
services.AddScoped<WalletService>();
services.AddScoped<MarketService>();
services.AddHostedService<ListingExpiryService>();
services.AddScoped<ForumService>();
services.AddScoped<NatureParadise.Api.Social.StreamService>();
services.AddScoped<NatureParadise.Api.Social.ProfileService>();
services.AddScoped<NatureParadise.Api.Social.ChatService>();
services.AddSingleton<NatureParadise.Api.Social.ChatNotifier>();
services.AddSingleton<NatureParadise.Api.Social.PresenceTracker>();
services.AddScoped<NatureParadise.Api.Social.HomeService>();
services.AddScoped<NatureParadise.Api.Social.GroupChatService>();
services.AddMemoryCache();
services.AddSingleton<CoopHub>();

services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new()
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = TokenService.SigningKey(jwt),
            ValidAlgorithms = ["HS256"],
            NameClaimType = GameClaims.Name,
            RoleClaimType = GameClaims.Role,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
services.AddAuthorization(o =>
{
    // Roles come from the token, and are re-checked against the database so a demoted or banned
    // staff member loses access at once instead of when the 15-minute token expires.
    o.AddPolicy(AdminEndpoints.OwnerPolicy, p => p.RequireRole(nameof(AccountRole.Owner)).RequireAssertion(StaffStillValid));
    o.AddPolicy(AdminEndpoints.Policy, p => p.RequireRole(nameof(AccountRole.Owner), nameof(AccountRole.Admin)).RequireAssertion(StaffStillValid));
    o.AddPolicy(Portal.StaffPolicy, p => p.RequireRole(nameof(AccountRole.Owner), nameof(AccountRole.Admin), nameof(AccountRole.Moderator)).RequireAssertion(StaffStillValid));
});

services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthEndpoints.RateLimitPolicy, context =>
    {
        int limit = context.RequestServices.GetRequiredService<IOptions<SecurityOptions>>().Value.AuthRequestsPerMinute;
        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) });
    });
});

// On the VPS the API sits behind a reverse proxy on the same machine; trust its client-IP header
// (only loopback proxies are trusted by default) so rate limits apply per player, not per proxy.
services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Behind Caddy in docker-compose the proxy is another container, not loopback. Only enable this when
    // the API port is reachable solely through that proxy, otherwise clients could fake their IP.
    if (builder.Configuration.GetValue<bool>("ReverseProxy:TrustForwardedHeaders"))
    {
        o.KnownNetworks.Clear();
        o.KnownProxies.Clear();
    }
});
services.AddProblemDetails();

var app = builder.Build();

ValidateSecrets(app);
await EnsureDatabaseAsync(app);
if (args.Length > 0 && args[0] == "create-admin")
{
    Environment.ExitCode = await AdminCli.CreateOwnerAsync(app.Services, args);
    return;
}
await app.Services.GetRequiredService<AdminSetupService>().AnnounceIfNeededAsync();

app.UseForwardedHeaders();
app.UseExceptionHandler();
// The web portal (wwwroot) is served from the same origin as the API, so it needs no CORS.
app.UseDefaultFiles();
// Scripts, styles and pages are re-checked on every load (cheap with ETag), so players never run a mix of an
// old and a new version after an update. Fonts and item icons rarely change and may be cached for a day.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context =>
    {
        string ext = Path.GetExtension(context.File.Name).ToLowerInvariant();
        context.Context.Response.Headers.CacheControl = ext is ".js" or ".css" or ".html" or ".json" ? "no-cache" : "public, max-age=86400";
    },
});
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();
// Remember who is active (for "Teman Online"); the chat long poll counts too, so an open portal tab stays online.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true && Guid.TryParse(context.User.FindFirst(NatureParadise.Api.Auth.GameClaims.Subject)?.Value, out var accountId))
        context.RequestServices.GetRequiredService<NatureParadise.Api.Social.PresenceTracker>()
            .Touch(accountId, NatureParadise.Api.Economy.EconomyEndpoints.IsGameClient(context.User));
    await next();
});

// The console message points to /admin/setup; the panel page lives at /admin/ with hash routes.
app.MapGet("/admin/setup", () => Results.Redirect("/admin/#/setup"));
app.MapGet("/api/health", (TimeProvider clock) => Results.Ok(new { status = "ok", timeUtc = clock.GetUtcNow().UtcDateTime }));
app.MapAuthEndpoints();
app.MapSaveEndpoints();
app.MapEconomyEndpoints();
app.MapAdminEndpoints();
app.MapTeamEndpoints();
app.MapStaffSecurityEndpoints();
app.MapMediaEndpoints();
app.MapArticleEndpoints();
app.MapForumEndpoints();
app.MapFishEndpoints();
NatureParadise.Api.Social.SocialEndpoints.MapSocialEndpoints(app);
app.MapSiteEndpoints();
app.MapCoopEndpoints();

app.Run();

static async Task<bool> StaffStillValid(Microsoft.AspNetCore.Authorization.AuthorizationHandlerContext context)
{
    if (context.Resource is not HttpContext http || !Guid.TryParse(context.User.FindFirst(GameClaims.Subject)?.Value, out var id)) return false;
    var db = http.RequestServices.GetRequiredService<GameDbContext>();
    var account = await db.Accounts.AsNoTracking().Where(a => a.Id == id).Select(a => new { a.Role, a.IsBanned }).SingleOrDefaultAsync();
    return account != null && !account.IsBanned && context.User.IsInRole(account.Role.ToString());
}

static void ValidateSecrets(WebApplication app)
{
    var jwt = app.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
    if (jwt.SigningKey.Length < 32)
        throw new InvalidOperationException("Jwt:SigningKey minimal 32 karakter. Di server, isi lewat variabel lingkungan Jwt__SigningKey.");
    if (!app.Environment.IsDevelopment() && jwt.SigningKey.StartsWith(JwtOptions.DevKeyPrefix, StringComparison.Ordinal))
        throw new InvalidOperationException("Kunci JWT development tidak boleh dipakai di luar Development.");
}

static async Task EnsureDatabaseAsync(WebApplication app)
{
    var options = app.Services.GetRequiredService<IOptions<DatabaseOptions>>().Value;
    if (!options.AutoCreate) return;
    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<GameDbContext>().Database;
    // PostgreSQL (the VPS) is upgraded with migrations so player data survives schema changes.
    // SQLite is only for local testing and tests: it is created from the model in one go.
    if (database.IsNpgsql()) await database.MigrateAsync();
    else if (!await database.EnsureCreatedAsync())
        await SqliteSchemaUpgrade.RunAsync(scope.ServiceProvider.GetRequiredService<GameDbContext>(), app.Logger);
    await EconomyStartup.SeedAsync(app.Services);
    await PortalStartup.SeedAsync(app.Services);
}

/// <summary>Exposed for integration tests (WebApplicationFactory).</summary>
public partial class Program;
