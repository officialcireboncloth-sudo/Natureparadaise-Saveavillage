namespace NatureParadise.Api.Data;

/// <summary>One row per item from Items.csv. Admins may edit prices after import.</summary>
public sealed class CatalogItem
{
    public string ItemId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Category { get; set; } = "";
    public int BuyPrice { get; set; }
    public int SellPrice { get; set; }
    /// <summary>Five values for 1-5 stars, "|"-separated, empty when the item uses SellPrice only.</summary>
    public string SellPricesByStars { get; set; } = "";
    public int MaxStack { get; set; }
    public bool IsKeyItem { get; set; }
    public bool IsNotSellable { get; set; }
    public bool IsMutatedCrop { get; set; }
    public string? MutationSourceItemId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    // ---- Set by admins in the panel; a CSV import keeps them. Null/0/false = use the game's own value. ----
    /// <summary>Name shown in the game instead of the item asset's name.</summary>
    public string? NameOverride { get; set; }
    /// <summary>Description shown in the game instead of the item asset's description.</summary>
    public string? DescriptionOverride { get; set; }
    /// <summary>Taken out of every shop in the game (players keep what they own and can still sell it).</summary>
    public bool ShopHidden { get; set; }
    /// <summary>How many one player may buy from the shops per day (WIB); 0 = no limit.</summary>
    public int ShopDailyLimit { get; set; }
    /// <summary>Version of the uploaded icon in <see cref="CatalogIcon"/>; 0 = the game's own icon.</summary>
    public int IconVersion { get; set; }

    public static readonly string[] AdminFields = [nameof(NameOverride), nameof(DescriptionOverride), nameof(ShopHidden), nameof(ShopDailyLimit), nameof(IconVersion)];
}

/// <summary>Icon uploaded by an admin, replacing the item's picture in the game and on the website.</summary>
public sealed class CatalogIcon
{
    public string ItemId { get; set; } = "";
    public byte[] Png { get; set; } = [];
    public int Version { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Shop-specific price from Shops.csv ("priceOverrides"); -1 in the sheet means "use the item price" and is not stored.</summary>
public sealed class ShopPriceOverride
{
    public int Id { get; set; }
    public string ShopName { get; set; } = "";
    public string ItemId { get; set; } = "";
    public int Price { get; set; }
}

public sealed class CafeOffer
{
    public string OfferId { get; set; } = "";
    public string ItemId { get; set; } = "";
    public int Price { get; set; }
}

/// <summary>Tunable economy rules, a single row (Id = 1) editable from the admin panel.</summary>
public sealed class EconomySettings
{
    public int Id { get; set; } = 1;
    public long StartingGold { get; set; } = 10_000;
    public int SalesTaxPercent { get; set; } = 5;
    public int ListingFeePercent { get; set; } = 1;
    public int MinPricePercent { get; set; } = 50;
    public int MaxPricePercent { get; set; } = 300;
    public int ListingHours { get; set; } = 48;
    public int MaxActiveListings { get; set; } = 10;
    /// <summary>Any single income above this is rejected.</summary>
    public long MaxEarnPerTransaction { get; set; } = 100_000;
    /// <summary>Income above this in 24 hours is accepted but flagged for an admin.</summary>
    public long DailyEarnSoftCap { get; set; } = 300_000;
    public int FarmResetCooldownHours { get; set; } = 24;
    /// <summary>Bumped on every catalog or settings change so clients know to re-download.</summary>
    public int CatalogVersion { get; set; } = 1;
}

public sealed class Wallet
{
    public Guid AccountId { get; set; }
    public long Balance { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public DateTime? LastFarmResetUtc { get; set; }
}

/// <summary>Kas Desa: collects listing fees and sales tax. Single row (Id = 1).</summary>
public sealed class VillageTreasury
{
    public int Id { get; set; } = 1;
    public long Balance { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

public enum LedgerStatus { Accepted = 0, Rejected = 1 }

/// <summary>
/// Every gold movement. Player wallets: AccountId set. Treasury movements: AccountId null and
/// IsTreasury true. Rejected game requests are kept too, for the admin's audit view.
/// </summary>
public sealed class LedgerEntry
{
    public long Id { get; set; }
    public Guid? AccountId { get; set; }
    public bool IsTreasury { get; set; }
    /// <summary>Idempotency key sent by the game; unique per account.</summary>
    public string? ClientTxId { get; set; }
    public long Amount { get; set; }
    public long BalanceAfter { get; set; }
    public string Reason { get; set; } = "";
    public string? ItemId { get; set; }
    public int Quantity { get; set; }
    public LedgerStatus Status { get; set; }
    public string? RejectCode { get; set; }
    public string? Note { get; set; }
    public long? RefundOfId { get; set; }
    public DateTime? RefundedAtUtc { get; set; }
    public Guid? ListingId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public enum ListingStatus { Active = 0, SoldOut = 1, Cancelled = 2, Expired = 3 }

public sealed class MarketListing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SellerId { get; set; }
    public string ItemId { get; set; } = "";
    public int Quality { get; set; }
    public int Quantity { get; set; }
    public int Remaining { get; set; }
    public long UnitPrice { get; set; }
    public long FeePaid { get; set; }
    public ListingStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
}

public sealed class MarketTrade
{
    public long Id { get; set; }
    public Guid ListingId { get; set; }
    public Guid BuyerId { get; set; }
    public Guid SellerId { get; set; }
    public string ItemId { get; set; } = "";
    public int Quality { get; set; }
    public int Quantity { get; set; }
    public long UnitPrice { get; set; }
    public long Total { get; set; }
    public long Tax { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Items waiting to be collected in the game (purchases, cancelled or expired listings).</summary>
public sealed class MailboxItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AccountId { get; set; }
    public string ItemId { get; set; } = "";
    public int Quality { get; set; }
    public int Quantity { get; set; }
    /// <summary>purchase, listing_cancelled or listing_expired.</summary>
    public string Source { get; set; } = "";
    public Guid? ListingId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ClaimedAtUtc { get; set; }
}

/// <summary>Suspicious economy activity for an admin to review; never blocks the player by itself.</summary>
public sealed class EconomyFlag
{
    public long Id { get; set; }
    public Guid AccountId { get; set; }
    public string Code { get; set; } = "";
    public string Detail { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
}
