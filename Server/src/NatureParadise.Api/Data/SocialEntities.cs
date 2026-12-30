namespace NatureParadise.Api.Data;

/// <summary>A short status in the Portal Desa stream. Only signed-in players can read the stream.</summary>
public sealed class StatusPost
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = "";
    /// <summary>Optional mood/tag shown as a pixel sticker (see Social.StatusMoods).</summary>
    public string? Mood { get; set; }
    /// <summary>"status" for a normal post, "invite" for an "Ajak Main" call to play together.</summary>
    public string Kind { get; set; } = "status";
    /// <summary>Optional gameplay picture (a MediaAsset uploaded together with the status).</summary>
    public Guid? ImageMediaId { get; set; }
    public int LikeCount { get; set; }
    public int CommentCount { get; set; }
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class StatusComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid StatusId { get; set; }
    public Guid AuthorId { get; set; }
    public string Body { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class StatusLike
{
    public Guid StatusId { get; set; }
    public Guid AccountId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>A status the player saved ("Simpan") to read again later. Private to that player.</summary>
public sealed class StatusBookmark
{
    public Guid StatusId { get; set; }
    public Guid AccountId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>One player following another: the followee's statuses fill the "Mengikuti" tab, and followed players are "Teman".</summary>
public sealed class PlayerFollow
{
    public Guid FollowerId { get; set; }
    public Guid FolloweeId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public enum ProfileVisibility
{
    /// <summary>Every signed-in player can see the profile.</summary>
    Players = 0,
    /// <summary>Only the owner (and staff) can see it.</summary>
    Private = 1,
}

/// <summary>What a player shares on the portal. A missing row means the defaults.</summary>
public sealed class PlayerProfile
{
    public Guid AccountId { get; set; }
    public string Bio { get; set; } = "";
    /// <summary>Index into the pixel avatar set drawn by the portal.</summary>
    public int Avatar { get; set; }
    public ProfileVisibility Visibility { get; set; }
    public bool ShowGold { get; set; } = true;
    public bool ShowInventory { get; set; } = true;
    public bool ShowAnimals { get; set; } = true;
    public bool ShowProgress { get; set; } = true;
    public bool AllowMessages { get; set; } = true;
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>A private chat between two players. LowId is always the smaller id, so each pair has one row.</summary>
public sealed class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid LowId { get; set; }
    public Guid HighId { get; set; }
    public DateTime LastMessageAtUtc { get; set; }
    public long LastMessageId { get; set; }
}

public sealed class DirectMessage
{
    public long Id { get; set; }
    public Guid ConversationId { get; set; }
    public Guid SenderId { get; set; }
    public Guid RecipientId { get; set; }
    public string Body { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ReadAtUtc { get; set; }
}

/// <summary>Group chat for discussion. The owner manages it; any member can add players.</summary>
public sealed class ChatGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    /// <summary>One of <see cref="Social.GroupLimits.Icons"/>.</summary>
    public string Icon { get; set; } = "leaf";
    public Guid OwnerId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastMessageAtUtc { get; set; }
    public long LastMessageId { get; set; }
}

public sealed class ChatGroupMember
{
    public Guid GroupId { get; set; }
    public Guid AccountId { get; set; }
    public DateTime JoinedAtUtc { get; set; }
    /// <summary>Newest group message this member has seen; later ones count as unread.</summary>
    public long LastReadId { get; set; }
}

public sealed class GroupMessage
{
    public long Id { get; set; }
    public Guid GroupId { get; set; }
    public Guid SenderId { get; set; }
    /// <summary>"text", or "system" for notices such as "X menambahkan Y".</summary>
    public string Kind { get; set; } = "text";
    public string Body { get; set; } = "";
    public bool IsHidden { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>
/// Something a member of the same group did on a farm while its owner was away (watering, petting, a gift). The owner's
/// game carries it out at the next start and then removes it, so nobody else ever writes in a player's save.
/// </summary>
public sealed class FarmHelp
{
    public long Id { get; set; }
    public Guid HostId { get; set; }
    public Guid GuestId { get; set; }
    /// <summary>Made by the guest's game, so a request sent twice counts once.</summary>
    public string Key { get; set; } = "";
    public string Action { get; set; } = "";
    public bool IsGift { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>The blocker no longer receives messages from, or sees statuses of, the blocked player.</summary>
public sealed class PlayerBlock
{
    public Guid BlockerId { get; set; }
    public Guid BlockedId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>A player's report of a status, comment or private message, handled by staff.</summary>
public sealed class SocialReport
{
    public long Id { get; set; }
    /// <summary>"status", "comment", "message" (private) or "groupmessage".</summary>
    public string TargetType { get; set; } = "";
    public string TargetId { get; set; } = "";
    public Guid TargetAuthorId { get; set; }
    public Guid ReporterId { get; set; }
    public string Reason { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public Guid? ResolvedById { get; set; }
    public string? Resolution { get; set; }
}
