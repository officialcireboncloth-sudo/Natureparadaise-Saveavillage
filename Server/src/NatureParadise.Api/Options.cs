namespace NatureParadise.Api;

public sealed class DatabaseOptions
{
    /// <summary>"Sqlite" for local testing, "Postgres" for the VPS.</summary>
    public string Provider { get; set; } = "Sqlite";
    public string ConnectionString { get; set; } = "";
    /// <summary>
    /// Creates the schema on startup when the database is empty. Fine for local testing; production
    /// will switch to EF Core migrations before real player data exists.
    /// </summary>
    public bool AutoCreate { get; set; }
}

public sealed class JwtOptions
{
    public const string DevKeyPrefix = "DEV-ONLY-";
    public string Issuer { get; set; } = "NatureParadise";
    public string Audience { get; set; } = "NatureParadise.Clients";
    /// <summary>HMAC-SHA256 key, at least 32 characters. Production reads it from the Jwt__SigningKey environment variable.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 30;
}

public sealed class SecurityOptions
{
    public int MaxFailedLogins { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
    /// <summary>Requests per minute per IP on /api/auth.</summary>
    public int AuthRequestsPerMinute { get; set; } = 20;
    /// <summary>A new game login signs the account out of the game on other devices.</summary>
    public bool SingleGameSession { get; set; } = true;
}

public sealed class SaveOptions
{
    public int ManualSlots { get; set; } = 4;
    /// <summary>The autosave lives in the slot after the manual ones, as in the Unity client.</summary>
    public int AutoSaveSlot => ManualSlots + 1;
    public int MaxSaveBytes { get; set; } = 2 * 1024 * 1024;
}
