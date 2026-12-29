using System.Collections.Generic;
using UnityEngine;

/// <summary>Look of the letter paper in the mailbox: who it is from decides the stationery.</summary>
public enum MailStationery { Desa, Pribadi, Toko, Hadiah }

/// <summary>
/// A letter that arrives in the player's mailbox (Kotak Surat). Story letters and rewards are made as
/// assets in Resources/Mail. A letter is delivered once: on a day, when a story flag is set, when a quest
/// is completed, or when a dialogue/quest sends it on purpose (<see cref="autoDeliver"/> off).
/// </summary>
[CreateAssetMenu(menuName = "Nature Paradise/Mail/Surat", fileName = "Surat Baru")]
public sealed class MailLetterSO : ScriptableObject
{
    [Tooltip("Stable id stored in saves, e.g. mail.welcome. Never change it after release.")]
    public string letterId;

    [Header("Isi Surat")]
    public string sender = "Kepala Desa";
    public string subject = "Surat";
    [TextArea(6, 18)] public string body;
    public string signOff = "Salam hangat,";
    public MailStationery stationery = MailStationery.Desa;

    [Header("Hadiah (diambil dari surat)")]
    public List<QuestItemReward> itemRewards = new();
    [Min(0)] public int goldReward;

    [Header("Pengiriman otomatis")]
    [Tooltip("Off: the letter only arrives when a dialogue command or quest sends it.")]
    public bool autoDeliver = true;
    [Tooltip("Arrives in the morning of this day or later. 0 = any day.")]
    [Min(0)] public int deliverOnDay;
    [Tooltip("Arrives only once this dialogue flag is true.")]
    public string requiredFlag;
    [Tooltip("Arrives only once this quest is completed.")]
    public QuestDefinitionSO requiredQuest;

    [Header("Cerita")]
    [Tooltip("Flag set to true when the player reads the letter, to move the story on.")]
    public string setFlagOnRead;

    public string Id => string.IsNullOrWhiteSpace(letterId) ? "mail." + name.Trim().ToLowerInvariant().Replace(' ', '_') : letterId.Trim();
    public bool HasReward => goldReward > 0 || (itemRewards != null && itemRewards.Exists(r => r != null && r.item != null && r.amount > 0));
}
