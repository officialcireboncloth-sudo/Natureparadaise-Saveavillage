using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace NatureParadise.Api.Data;

public sealed class GameDbContext(DbContextOptions<GameDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CloudSave> CloudSaves => Set<CloudSave>();
    public DbSet<CatalogItem> CatalogItems => Set<CatalogItem>();
    public DbSet<CatalogIcon> CatalogIcons => Set<CatalogIcon>();
    public DbSet<ShopPriceOverride> ShopPriceOverrides => Set<ShopPriceOverride>();
    public DbSet<CafeOffer> CafeOffers => Set<CafeOffer>();
    public DbSet<EconomySettings> EconomySettings => Set<EconomySettings>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<VillageTreasury> Treasury => Set<VillageTreasury>();
    public DbSet<LedgerEntry> Ledger => Set<LedgerEntry>();
    public DbSet<MarketListing> Listings => Set<MarketListing>();
    public DbSet<MarketTrade> Trades => Set<MarketTrade>();
    public DbSet<MailboxItem> Mailbox => Set<MailboxItem>();
    public DbSet<EconomyFlag> Flags => Set<EconomyFlag>();
    public DbSet<MediaAsset> Media => Set<MediaAsset>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<GalleryImage> Gallery => Set<GalleryImage>();
    public DbSet<ForumCategory> ForumCategories => Set<ForumCategory>();
    public DbSet<ForumThread> ForumThreads => Set<ForumThread>();
    public DbSet<ForumPost> ForumPosts => Set<ForumPost>();
    public DbSet<ForumLike> ForumLikes => Set<ForumLike>();
    public DbSet<ForumReport> ForumReports => Set<ForumReport>();
    public DbSet<StatusPost> StatusPosts => Set<StatusPost>();
    public DbSet<StatusComment> StatusComments => Set<StatusComment>();
    public DbSet<StatusLike> StatusLikes => Set<StatusLike>();
    public DbSet<StatusBookmark> StatusBookmarks => Set<StatusBookmark>();
    public DbSet<PlayerFollow> PlayerFollows => Set<PlayerFollow>();
    public DbSet<PlayerProfile> PlayerProfiles => Set<PlayerProfile>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<DirectMessage> DirectMessages => Set<DirectMessage>();
    public DbSet<ChatGroup> ChatGroups => Set<ChatGroup>();
    public DbSet<ChatGroupMember> ChatGroupMembers => Set<ChatGroupMember>();
    public DbSet<GroupMessage> GroupMessages => Set<GroupMessage>();
    public DbSet<FarmHelp> FarmHelp => Set<FarmHelp>();
    public DbSet<PlayerBlock> PlayerBlocks => Set<PlayerBlock>();
    public DbSet<SocialReport> SocialReports => Set<SocialReport>();
    public DbSet<AuditLog> AuditLog => Set<AuditLog>();
    public DbSet<StaffRecoveryCode> RecoveryCodes => Set<StaffRecoveryCode>();
    /// <summary>Data Protection keys (encrypt two-step secrets); kept in the database so they survive redeploys.</summary>
    public DbSet<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey> DataProtectionKeys => Set<Microsoft.AspNetCore.DataProtection.EntityFrameworkCore.DataProtectionKey>();
    public DbSet<FishSpecies> Fish => Set<FishSpecies>();
    public DbSet<GameRelease> Releases => Set<GameRelease>();
    public DbSet<PortalSettings> PortalSettings => Set<PortalSettings>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // SQLite returns DateTime with Kind=Unspecified; everything here is UTC, so say so on read.
        configuration.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configuration.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.Username).HasMaxLength(20).IsRequired();
            e.Property(a => a.NormalizedUsername).HasMaxLength(20).IsRequired();
            e.Property(a => a.Email).HasMaxLength(254).IsRequired();
            e.Property(a => a.NormalizedEmail).HasMaxLength(254).IsRequired();
            e.Property(a => a.PasswordHash).HasMaxLength(512).IsRequired();
            e.HasIndex(a => a.NormalizedUsername).IsUnique();
            e.HasIndex(a => a.NormalizedEmail).IsUnique();
        });

        model.Entity<RefreshToken>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(t => t.Client).HasMaxLength(16).IsRequired();
            e.Property(t => t.RevokeReason).HasMaxLength(64);
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => new { t.AccountId, t.Client });
            e.HasOne(t => t.Account).WithMany(a => a.RefreshTokens).HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<CloudSave>(e =>
        {
            e.HasKey(s => new { s.AccountId, s.Slot });
            e.Property(s => s.Data).IsRequired();
            e.Property(s => s.Sha256).HasMaxLength(64).IsRequired();
            e.HasOne<Account>().WithMany().HasForeignKey(s => s.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<CatalogItem>(e =>
        {
            e.HasKey(i => i.ItemId);
            e.Property(i => i.ItemId).HasMaxLength(80);
            e.Property(i => i.DisplayName).HasMaxLength(120);
            e.Property(i => i.Category).HasMaxLength(40);
            e.Property(i => i.SellPricesByStars).HasMaxLength(80);
            e.Property(i => i.MutationSourceItemId).HasMaxLength(80);
            e.Property(i => i.NameOverride).HasMaxLength(Economy.CatalogLimits.NameLength);
            e.Property(i => i.DescriptionOverride).HasMaxLength(Economy.CatalogLimits.DescriptionLength);
        });
        model.Entity<CatalogIcon>(e =>
        {
            e.HasKey(i => i.ItemId);
            e.Property(i => i.ItemId).HasMaxLength(80);
        });
        model.Entity<ShopPriceOverride>(e =>
        {
            e.HasKey(o => o.Id);
            e.Property(o => o.ShopName).HasMaxLength(120);
            e.Property(o => o.ItemId).HasMaxLength(80);
            e.HasIndex(o => o.ItemId);
        });
        model.Entity<CafeOffer>(e =>
        {
            e.HasKey(o => o.OfferId);
            e.Property(o => o.OfferId).HasMaxLength(80);
            e.Property(o => o.ItemId).HasMaxLength(80);
        });
        model.Entity<EconomySettings>(e => e.HasKey(s => s.Id));
        model.Entity<VillageTreasury>(e => e.HasKey(t => t.Id));

        model.Entity<Wallet>(e =>
        {
            e.HasKey(w => w.AccountId);
            e.HasOne<Account>().WithOne().HasForeignKey<Wallet>(w => w.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<LedgerEntry>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.ClientTxId).HasMaxLength(64);
            e.Property(l => l.Reason).HasMaxLength(40);
            e.Property(l => l.ItemId).HasMaxLength(80);
            e.Property(l => l.RejectCode).HasMaxLength(40);
            e.Property(l => l.Note).HasMaxLength(200);
            e.HasIndex(l => new { l.AccountId, l.ClientTxId }).IsUnique();
            e.HasIndex(l => new { l.AccountId, l.CreatedAtUtc });
        });

        model.Entity<MarketListing>(e =>
        {
            e.HasKey(l => l.Id);
            e.Property(l => l.ItemId).HasMaxLength(80);
            e.HasIndex(l => new { l.Status, l.ItemId });
            e.HasIndex(l => new { l.SellerId, l.Status });
            e.HasOne<Account>().WithMany().HasForeignKey(l => l.SellerId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<MarketTrade>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.ItemId).HasMaxLength(80);
            e.HasIndex(t => new { t.ItemId, t.CreatedAtUtc });
            e.HasIndex(t => t.BuyerId);
            e.HasIndex(t => t.SellerId);
        });

        model.Entity<MailboxItem>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.ItemId).HasMaxLength(80);
            e.Property(m => m.Source).HasMaxLength(32);
            e.HasIndex(m => new { m.AccountId, m.ClaimedAtUtc });
            e.HasOne<Account>().WithMany().HasForeignKey(m => m.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<EconomyFlag>(e =>
        {
            e.HasKey(f => f.Id);
            e.Property(f => f.Code).HasMaxLength(40);
            e.Property(f => f.Detail).HasMaxLength(400);
            e.HasIndex(f => new { f.AccountId, f.ResolvedAtUtc });
            e.HasOne<Account>().WithMany().HasForeignKey(f => f.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Account>().Property(a => a.ForumMuteReason).HasMaxLength(200);
        model.Entity<Account>().Property(a => a.TotpSecretProtected).HasMaxLength(1000);
        model.Entity<Account>().Property(a => a.TotpPendingSecretProtected).HasMaxLength(1000);
        ConfigurePortal(model);
    }

    static void ConfigurePortal(ModelBuilder model)
    {
        model.Entity<MediaAsset>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.ContentType).HasMaxLength(40).IsRequired();
            e.Property(m => m.Sha256).HasMaxLength(64).IsRequired();
            e.Property(m => m.OriginalName).HasMaxLength(200);
            e.HasIndex(m => m.CreatedAtUtc);
        });

        model.Entity<Article>(e =>
        {
            e.HasKey(a => a.Id);
            e.Property(a => a.Slug).HasMaxLength(100).IsRequired();
            e.Property(a => a.Title).HasMaxLength(150).IsRequired();
            e.Property(a => a.Summary).HasMaxLength(400);
            e.Property(a => a.Body).IsRequired();
            e.HasIndex(a => a.Slug).IsUnique();
            e.HasIndex(a => new { a.Kind, a.Published, a.PublishedAtUtc });
        });

        model.Entity<GalleryImage>(e =>
        {
            e.HasKey(g => g.Id);
            e.Property(g => g.Caption).HasMaxLength(200);
            e.HasOne<MediaAsset>().WithMany().HasForeignKey(g => g.MediaId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ForumCategory>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Slug).HasMaxLength(60).IsRequired();
            e.Property(c => c.Name).HasMaxLength(80).IsRequired();
            e.Property(c => c.Description).HasMaxLength(300);
            e.HasIndex(c => c.Slug).IsUnique();
        });

        model.Entity<ForumThread>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Title).HasMaxLength(120).IsRequired();
            e.Property(t => t.BugStatus).HasMaxLength(20);
            e.HasIndex(t => new { t.CategoryId, t.IsHidden, t.LastPostAtUtc });
            e.HasIndex(t => new { t.AuthorId, t.CreatedAtUtc });
            e.HasOne<ForumCategory>().WithMany().HasForeignKey(t => t.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Account>().WithMany().HasForeignKey(t => t.AuthorId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ForumPost>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Body).IsRequired();
            e.Property(p => p.HiddenReason).HasMaxLength(200);
            e.HasIndex(p => new { p.ThreadId, p.CreatedAtUtc });
            e.HasIndex(p => new { p.AuthorId, p.CreatedAtUtc });
            e.HasOne<ForumThread>().WithMany().HasForeignKey(p => p.ThreadId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Account>().WithMany().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.NoAction);
        });

        model.Entity<ForumLike>(e =>
        {
            e.HasKey(l => new { l.PostId, l.AccountId });
            e.HasOne<ForumPost>().WithMany().HasForeignKey(l => l.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ForumReport>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.Reason).HasMaxLength(20).IsRequired();
            e.Property(r => r.Note).HasMaxLength(300);
            e.Property(r => r.Resolution).HasMaxLength(200);
            e.HasIndex(r => new { r.ResolvedAtUtc, r.CreatedAtUtc });
            e.HasIndex(r => new { r.PostId, r.ReporterId }).IsUnique();
            e.HasOne<ForumPost>().WithMany().HasForeignKey(r => r.PostId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<StatusPost>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Body).HasMaxLength(Social.SocialLimits.StatusLength).IsRequired();
            e.Property(p => p.Mood).HasMaxLength(20);
            e.Property(p => p.Kind).HasMaxLength(10).IsRequired();
            e.HasIndex(p => p.CreatedAtUtc);
            e.HasIndex(p => new { p.AuthorId, p.CreatedAtUtc });
            e.HasOne<Account>().WithMany().HasForeignKey(p => p.AuthorId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<StatusComment>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Body).HasMaxLength(Social.SocialLimits.CommentLength).IsRequired();
            e.HasIndex(c => new { c.StatusId, c.CreatedAtUtc });
            e.HasIndex(c => new { c.AuthorId, c.CreatedAtUtc });
            e.HasOne<StatusPost>().WithMany().HasForeignKey(c => c.StatusId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Account>().WithMany().HasForeignKey(c => c.AuthorId).OnDelete(DeleteBehavior.NoAction);
        });

        model.Entity<StatusLike>(e =>
        {
            e.HasKey(l => new { l.StatusId, l.AccountId });
            e.HasOne<StatusPost>().WithMany().HasForeignKey(l => l.StatusId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<StatusBookmark>(e =>
        {
            e.HasKey(b => new { b.AccountId, b.StatusId });
            e.HasIndex(b => new { b.AccountId, b.CreatedAtUtc });
            e.HasOne<StatusPost>().WithMany().HasForeignKey(b => b.StatusId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PlayerFollow>(e =>
        {
            e.HasKey(f => new { f.FollowerId, f.FolloweeId });
            e.HasIndex(f => f.FolloweeId);
            e.HasOne<Account>().WithMany().HasForeignKey(f => f.FollowerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Account>().WithMany().HasForeignKey(f => f.FolloweeId).OnDelete(DeleteBehavior.NoAction);
        });

        model.Entity<PlayerProfile>(e =>
        {
            e.HasKey(p => p.AccountId);
            e.Property(p => p.Bio).HasMaxLength(Social.SocialLimits.BioLength);
            e.HasOne<Account>().WithOne().HasForeignKey<PlayerProfile>(p => p.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Conversation>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => new { c.LowId, c.HighId }).IsUnique();
            e.HasIndex(c => new { c.HighId, c.LastMessageAtUtc });
            e.HasIndex(c => new { c.LowId, c.LastMessageAtUtc });
        });

        model.Entity<DirectMessage>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Body).HasMaxLength(Social.SocialLimits.MessageLength).IsRequired();
            e.HasIndex(m => new { m.ConversationId, m.Id });
            e.HasIndex(m => new { m.RecipientId, m.ReadAtUtc });
            e.HasIndex(m => new { m.SenderId, m.CreatedAtUtc });
            e.HasOne<Conversation>().WithMany().HasForeignKey(m => m.ConversationId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<ChatGroup>(e =>
        {
            e.HasKey(g => g.Id);
            e.Property(g => g.Name).HasMaxLength(Social.GroupLimits.NameLength).IsRequired();
            e.Property(g => g.Icon).HasMaxLength(16).IsRequired();
            e.HasIndex(g => g.OwnerId);
        });

        model.Entity<ChatGroupMember>(e =>
        {
            e.HasKey(m => new { m.GroupId, m.AccountId });
            e.HasIndex(m => m.AccountId);
            e.HasOne<ChatGroup>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Account>().WithMany().HasForeignKey(m => m.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<GroupMessage>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Body).HasMaxLength(Social.SocialLimits.MessageLength).IsRequired();
            e.Property(m => m.Kind).HasMaxLength(10).IsRequired();
            e.HasIndex(m => new { m.GroupId, m.Id });
            e.HasIndex(m => new { m.SenderId, m.CreatedAtUtc });
            e.HasOne<ChatGroup>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<FarmHelp>(e =>
        {
            e.HasKey(h => h.Id);
            e.Property(h => h.Key).HasMaxLength(40).IsRequired();
            e.Property(h => h.Action).HasMaxLength(Coop.CoopLimits.MaxHelpLength).IsRequired();
            e.HasIndex(h => new { h.HostId, h.Id });
            e.HasIndex(h => new { h.GuestId, h.Key }).IsUnique();
            e.HasOne<Account>().WithMany().HasForeignKey(h => h.HostId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Account>().WithMany().HasForeignKey(h => h.GuestId).OnDelete(DeleteBehavior.NoAction);
        });

        model.Entity<PlayerBlock>(e =>
        {
            e.HasKey(b => new { b.BlockerId, b.BlockedId });
            e.HasIndex(b => b.BlockedId);
        });

        model.Entity<SocialReport>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.TargetType).HasMaxLength(10).IsRequired();
            e.Property(r => r.TargetId).HasMaxLength(40).IsRequired();
            e.Property(r => r.Reason).HasMaxLength(20).IsRequired();
            e.Property(r => r.Note).HasMaxLength(300);
            e.Property(r => r.Resolution).HasMaxLength(200);
            e.HasIndex(r => new { r.ResolvedAtUtc, r.CreatedAtUtc });
            e.HasIndex(r => new { r.TargetType, r.TargetId, r.ReporterId }).IsUnique();
        });

        model.Entity<AuditLog>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Action).HasMaxLength(40).IsRequired();
            e.Property(m => m.TargetType).HasMaxLength(20).IsRequired();
            e.Property(m => m.TargetId).HasMaxLength(64).IsRequired();
            e.Property(m => m.Note).HasMaxLength(300);
            e.Property(m => m.Before).HasMaxLength(4000);
            e.Property(m => m.After).HasMaxLength(4000);
            e.Property(m => m.IpAddress).HasMaxLength(64);
            e.HasIndex(m => m.CreatedAtUtc);
            e.HasIndex(m => new { m.ActorId, m.CreatedAtUtc });
            e.HasIndex(m => new { m.Action, m.CreatedAtUtc });
        });

        model.Entity<StaffRecoveryCode>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.CodeHash).HasMaxLength(64).IsRequired();
            e.HasIndex(c => c.AccountId);
            e.HasOne<Account>().WithMany().HasForeignKey(c => c.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<FishSpecies>(e =>
        {
            e.HasKey(f => f.FishId);
            e.Property(f => f.FishId).HasMaxLength(80);
            e.Property(f => f.ItemId).HasMaxLength(80);
            e.Property(f => f.Rarity).HasMaxLength(20);
            e.Property(f => f.WaterTypes).HasMaxLength(80);
            e.Property(f => f.Seasons).HasMaxLength(80);
            e.Property(f => f.Weather).HasMaxLength(80);
            e.Property(f => f.RequiredBaitId).HasMaxLength(80);
            e.Property(f => f.RequiredSpotId).HasMaxLength(80);
        });

        model.Entity<GameRelease>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.Version).HasMaxLength(30).IsRequired();
            e.Property(r => r.Platform).HasMaxLength(20).IsRequired();
            e.Property(r => r.DownloadUrl).HasMaxLength(500).IsRequired();
            e.Property(r => r.Sha256).HasMaxLength(64);
            e.Property(r => r.Notes).HasMaxLength(4000);
            e.HasIndex(r => new { r.Platform, r.Published, r.CreatedAtUtc });
        });

        model.Entity<PortalSettings>(e =>
        {
            e.HasKey(s => s.Id);
            e.Property(s => s.MinGameVersion).HasMaxLength(30);
        });
    }
}
