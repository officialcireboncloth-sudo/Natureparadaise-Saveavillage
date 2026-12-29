using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public sealed class MailRewardSaveData
{
    public string itemId;
    public int amount;
    public int qualityStars;
}

[Serializable]
public sealed class MailEntrySaveData
{
    /// <summary>Letter asset id; empty for letters written by the game at runtime (text kept below).</summary>
    public string letterId;
    public string uid;
    public int day;
    public bool read;
    public bool claimed;
    // Runtime letters only.
    public string sender, subject, body;
    public int stationery;
    public int gold;
    public List<MailRewardSaveData> items;
}

[Serializable]
public sealed class MailSaveData
{
    public List<MailEntrySaveData> entries = new();
}

/// <summary>One letter in the mailbox, read from its asset or from the save.</summary>
public sealed class MailEntry
{
    public string Uid, LetterId, Sender, Subject, Body, SignOff, FlagOnRead;
    public MailStationery Stationery;
    public int Day, Gold;
    public bool Read, Claimed;
    public List<QuestItemReward> Items = new();
    public bool HasReward => Gold > 0 || Items.Count > 0;
    public bool RewardWaiting => HasReward && !Claimed;
}

/// <summary>
/// The player's mail: which letters have arrived, been read and had their gifts taken. Letters are delivered
/// by the mailbox each morning and whenever it notices a story flag or quest it waits for. Stored in the farm save.
/// </summary>
public static class MailService
{
    const string RewardReason = "mail_reward";
    static readonly List<MailEntry> inbox = new();
    static Dictionary<string, MailLetterSO> letters;

    /// <summary>Raised when letters arrive, are read or are claimed.</summary>
    public static event Action Changed;

    public static IReadOnlyList<MailEntry> Inbox => inbox;
    public static int UnreadCount => inbox.Count(e => !e.Read);
    public static bool HasNews => inbox.Any(e => !e.Read || e.RewardWaiting);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain()
    {
        inbox.Clear();
        letters = null;
        Changed = null;
    }

    static Dictionary<string, MailLetterSO> Letters
    {
        get
        {
            if (letters != null) return letters;
            letters = new Dictionary<string, MailLetterSO>(StringComparer.OrdinalIgnoreCase);
            foreach (var letter in Resources.LoadAll<MailLetterSO>("Mail"))
                if (letter != null && !letters.ContainsKey(letter.Id)) letters[letter.Id] = letter;
            return letters;
        }
    }

    static int Today => TimeManager.Instance != null ? Mathf.Max(1, TimeManager.Instance.day) : 1;

    // ---------- Delivery ----------

    /// <summary>Delivers every automatic letter whose day, flag and quest conditions are met.</summary>
    public static void DeliverDue()
    {
        int arrived = 0;
        foreach (var letter in Letters.Values)
            if (letter.autoDeliver && !Has(letter.Id) && Ready(letter) && Add(letter, true)) arrived++;
        if (arrived > 0) Changed?.Invoke();
    }

    /// <summary>Sends a letter asset now (dialogue command, quest reward). Each letter arrives only once.</summary>
    public static bool Send(MailLetterSO letter)
    {
        if (letter == null || Has(letter.Id)) return false;
        bool added = Add(letter, true);
        if (added) Changed?.Invoke();
        return added;
    }

    /// <summary>Sends a letter by asset id, e.g. from a script that has no reference to the asset.</summary>
    public static bool Send(string letterId) => Letters.TryGetValue(letterId ?? "", out var letter) && Send(letter);

    /// <summary>Sends a letter written by the game (not an asset), e.g. a thank-you with a gift.</summary>
    public static void SendCustom(string sender, string subject, string body, int gold = 0,
        IEnumerable<QuestItemReward> items = null, MailStationery stationery = MailStationery.Pribadi)
    {
        inbox.Add(new MailEntry
        {
            Uid = Guid.NewGuid().ToString("N"), Sender = sender, Subject = subject, Body = body, SignOff = "",
            Stationery = stationery, Day = Today, Gold = Mathf.Max(0, gold),
            Items = items?.Where(r => r?.item != null && r.amount > 0).ToList() ?? new List<QuestItemReward>(),
        });
        Notify(sender, subject);
        Changed?.Invoke();
    }

    public static bool Has(string letterId) => inbox.Any(e => string.Equals(e.LetterId, letterId, StringComparison.OrdinalIgnoreCase));

    static bool Ready(MailLetterSO letter)
    {
        if (letter.deliverOnDay > 0 && Today < letter.deliverOnDay) return false;
        if (!string.IsNullOrWhiteSpace(letter.requiredFlag) && (DialogueService.Instance == null || !DialogueService.Instance.GetFlag(letter.requiredFlag))) return false;
        if (letter.requiredQuest != null && (QuestService.Instance == null || QuestService.Instance.GetStatus(letter.requiredQuest) != QuestStatus.Completed)) return false;
        return true;
    }

    static bool Add(MailLetterSO letter, bool announce)
    {
        inbox.Add(FromAsset(letter, Guid.NewGuid().ToString("N"), Today));
        Notify(letter.sender, letter.subject, announce);
        return true;
    }

    static void Notify(string sender, string subject, bool announce = true)
    {
        if (announce) SaveLoadFeedback.Instance?.ShowMessage($"Surat baru dari {sender}: {subject}");
    }

    static MailEntry FromAsset(MailLetterSO letter, string uid, int day) => new()
    {
        Uid = uid, LetterId = letter.Id, Sender = letter.sender, Subject = letter.subject, Body = letter.body,
        SignOff = letter.signOff, FlagOnRead = letter.setFlagOnRead, Stationery = letter.stationery, Day = day,
        Gold = Mathf.Max(0, letter.goldReward),
        Items = (letter.itemRewards ?? new List<QuestItemReward>()).Where(r => r?.item != null && r.amount > 0).ToList(),
    };

    // ---------- Reading and gifts ----------

    public static void MarkRead(MailEntry entry)
    {
        if (entry == null || entry.Read) return;
        entry.Read = true;
        if (!string.IsNullOrWhiteSpace(entry.FlagOnRead)) DialogueService.Instance?.SetFlag(entry.FlagOnRead, true);
        Changed?.Invoke();
    }

    /// <summary>Puts the letter's gifts in the bag and pays its gold; nothing is given when the bag is full.</summary>
    public static bool TryClaim(MailEntry entry, Inventory inventory, out string message)
    {
        message = "";
        if (entry == null || !entry.RewardWaiting) return false;
        if (entry.Items.Count > 0 && inventory == null) { message = "Tas tidak ditemukan."; return false; }

        var given = new List<QuestItemReward>();
        foreach (var reward in entry.Items)
        {
            if (!inventory.Add(reward.item, reward.amount, reward.qualityStars))
            {
                foreach (var back in given) inventory.Remove(back.item, back.amount);
                message = "Tas penuh. Kosongkan slot dulu, hadiahnya tetap menunggu di surat.";
                return false;
            }
            given.Add(reward);
        }
        if (entry.Gold > 0) ScoreManager.Instance?.AddPoints(entry.Gold, RewardReason);
        entry.Claimed = true;
        entry.Read = true;
        message = "Hadiah dimasukkan ke tas" + (entry.Gold > 0 ? $" dan {entry.Gold:N0} G diterima." : ".");
        Changed?.Invoke();
        return true;
    }

    /// <summary>Removes read letters without waiting gifts, to tidy the mailbox.</summary>
    public static int ClearRead()
    {
        int removed = inbox.RemoveAll(e => e.Read && !e.RewardWaiting);
        if (removed > 0) Changed?.Invoke();
        return removed;
    }

    // ---------- Save ----------

    public static MailSaveData Capture() => new()
    {
        entries = inbox.Select(e => new MailEntrySaveData
        {
            letterId = e.LetterId, uid = e.Uid, day = e.Day, read = e.Read, claimed = e.Claimed,
            // Asset letters are re-read from their asset; only runtime letters keep their text.
            sender = e.LetterId == null ? e.Sender : null,
            subject = e.LetterId == null ? e.Subject : null,
            body = e.LetterId == null ? e.Body : null,
            stationery = (int)e.Stationery,
            gold = e.LetterId == null ? e.Gold : 0,
            items = e.LetterId == null
                ? e.Items.Select(r => new MailRewardSaveData { itemId = r.item.Id, amount = r.amount, qualityStars = r.qualityStars }).ToList()
                : null,
        }).ToList(),
    };

    public static void Restore(MailSaveData data)
    {
        inbox.Clear();
        foreach (var saved in data?.entries ?? new List<MailEntrySaveData>())
        {
            if (saved == null) continue;
            MailEntry entry;
            if (!string.IsNullOrEmpty(saved.letterId))
            {
                if (!Letters.TryGetValue(saved.letterId, out var letter)) continue; // letter removed from the game
                entry = FromAsset(letter, saved.uid, saved.day);
            }
            else
            {
                entry = new MailEntry
                {
                    Uid = saved.uid, Sender = saved.sender, Subject = saved.subject, Body = saved.body, SignOff = "",
                    Stationery = (MailStationery)saved.stationery, Day = saved.day, Gold = Mathf.Max(0, saved.gold),
                    Items = (saved.items ?? new List<MailRewardSaveData>())
                        .Select(r => new QuestItemReward { item = ItemCatalog.Resolve(r.itemId), amount = r.amount, qualityStars = r.qualityStars })
                        .Where(r => r.item != null && r.amount > 0).ToList(),
                };
            }
            entry.Uid ??= Guid.NewGuid().ToString("N");
            entry.Read = saved.read;
            entry.Claimed = saved.claimed;
            inbox.Add(entry);
        }
        Changed?.Invoke();
    }
}
