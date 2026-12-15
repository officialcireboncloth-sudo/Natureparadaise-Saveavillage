namespace NatureParadise.Api.Data;

public enum AccountRole
{
    Player = 0,
    Admin = 1,
    /// <summary>Looks after the forum and Kabar Desa; no access to the economy.</summary>
    Moderator = 2,
    /// <summary>The first admin, created at setup. Cannot be demoted or banned; the only one who manages admins.</summary>
    Owner = 3,
}

public static class Roles
{
    /// <summary>Admin powers: the economy, players, releases, settings.</summary>
    public static bool IsAdmin(AccountRole role) => role is AccountRole.Admin or AccountRole.Owner;
    public static bool IsStaff(AccountRole role) => role is AccountRole.Admin or AccountRole.Owner or AccountRole.Moderator;
    /// <summary>Roles that must use two-step verification before their powers are active.</summary>
    public static bool RequiresTwoFactor(AccountRole role) => IsAdmin(role);
}

/// <summary>One login shared by the game client and the web portal.</summary>
public sealed class Account
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = "";
    /// <summary>Uppercase copy used for case-insensitive uniqueness on every database provider.</summary>
    public string NormalizedUsername { get; set; } = "";
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public AccountRole Role { get; set; } = AccountRole.Player;
    public bool IsBanned { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntilUtc { get; set; }
    /// <summary>Forum-only mute; the account can still play.</summary>
    public DateTime? ForumMutedUntilUtc { get; set; }
    public string? ForumMuteReason { get; set; }

    /// <summary>Two-step verification (TOTP). Secrets are encrypted with ASP.NET Data Protection.</summary>
    public bool TwoFactorEnabled { get; set; }
    public string? TotpSecretProtected { get; set; }
    /// <summary>Secret shown during setup, until the first correct code confirms it.</summary>
    public string? TotpPendingSecretProtected { get; set; }
    /// <summary>Last accepted 30-second step, so one code cannot be used twice.</summary>
    public long TotpLastStep { get; set; }

    public List<RefreshToken> RefreshTokens { get; set; } = [];
}

/// <summary>
/// Long-lived token that buys new access tokens. Only its SHA-256 hash is stored, so a leaked
/// database row cannot be replayed. Tokens rotate on every refresh.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public Account Account { get; set; } = null!;
    public string TokenHash { get; set; } = "";
    /// <summary>"game" or "web"; the game allows one active device per account.</summary>
    public string Client { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevokeReason { get; set; }
    public Guid? ReplacedById { get; set; }
    /// <summary>
    /// Staff powers are active in this session (password + two-step for admins). Game sessions and
    /// sessions that skipped two-step act as a normal player.
    /// </summary>
    public bool Elevated { get; set; }
    /// <summary>When the staff session started; it ends after a fixed time even if it stays active.</summary>
    public DateTime? ElevatedSinceUtc { get; set; }

    public bool IsActive(DateTime nowUtc) => RevokedAtUtc == null && ExpiresAtUtc > nowUtc;
}

/// <summary>
/// The game's save file, stored on the server so players cannot edit it locally.
/// Slots 1-4 are manual saves and slot 5 is the autosave, matching SaveSlots in the Unity client.
/// </summary>
public sealed class CloudSave
{
    public Guid AccountId { get; set; }
    public int Slot { get; set; }
    public string Data { get; set; } = "";
    /// <summary>Incremented on every write; clients send the version they loaded to avoid overwriting newer progress.</summary>
    public int Version { get; set; }
    public int SizeBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
}
