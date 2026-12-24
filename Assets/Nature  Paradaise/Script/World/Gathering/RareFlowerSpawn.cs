using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class RareFlowerSaveData
{
    public List<string> pickedIds = new();
    public List<NpcLoveSaveData> loveProgress = new();
}

[Serializable]
public sealed class NpcLoveSaveData
{
    public string speakerId;
    public int percent;
}

internal static class RareFlowerProgress
{
    internal const int GiftBonus = 50;
    internal const int MaximumLove = 100;
    static readonly HashSet<string> Picked = new(StringComparer.Ordinal);
    static readonly Dictionary<string, int> Love = new(StringComparer.Ordinal);

    internal static bool WasPicked(string itemId) => Picked.Contains(itemId);
    internal static void RecordPickup(string itemId) => Picked.Add(itemId);

    internal static bool CanReceive(DialogueSpeakerSO speaker) => speaker != null && !speaker.isPlayer &&
        speaker.acceptsRareFlowers && !string.IsNullOrWhiteSpace(speaker.speakerId);

    internal static int GetLove(DialogueSpeakerSO speaker) => Love.GetValueOrDefault(speaker.speakerId);

    internal static bool TryGive(Inventory inventory, NPCGiftSelection request, out string message)
    {
        if (!CanReceive(request?.Recipient))
        {
            message = "NPC ini tidak menerima bunga langka.";
            return false;
        }

        var recipient = request.Recipient;
        int current = GetLove(recipient);
        if (current >= MaximumLove)
        {
            message = $"Love Progress {recipient.displayName} sudah {MaximumLove}%.";
            return false;
        }

        var slot = inventory != null ? inventory.GetSlot(request.InventorySlot) : null;
        if (slot?.item == null || !slot.item.isRareFlower || slot.item != request.Item || slot.count < 1 ||
            slot.qualityStars != request.QualityStars)
        {
            message = "Bunga pilihan sudah tidak ada di slot itu.";
            return false;
        }

        // Inventory publishes its change synchronously. Subscribers should see the updated relationship too.
        int updated = Mathf.Min(MaximumLove, current + GiftBonus);
        Love[recipient.speakerId] = updated;
        if (!inventory.RemoveFromSlot(request.InventorySlot))
        {
            Love[recipient.speakerId] = current;
            message = "Bunga gagal diambil dari tas.";
            return false;
        }

        message = $"{recipient.displayName} menerima {request.Item.itemName}. Love Progress {current}% → {updated}%.";
        return true;
    }

    internal static RareFlowerSaveData Capture()
    {
        var data = new RareFlowerSaveData { pickedIds = new List<string>(Picked) };
        foreach (var pair in Love)
            data.loveProgress.Add(new NpcLoveSaveData { speakerId = pair.Key, percent = pair.Value });
        return data;
    }

    internal static void Restore(RareFlowerSaveData data)
    {
        Clear();
        if (data?.pickedIds != null) Picked.UnionWith(data.pickedIds);
        if (data?.loveProgress == null) return;
        foreach (var npc in data.loveProgress)
            if (npc != null && !string.IsNullOrWhiteSpace(npc.speakerId))
                Love[npc.speakerId] = Mathf.Clamp(npc.percent, 0, MaximumLove);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Clear()
    {
        Picked.Clear();
        Love.Clear();
    }
}

public sealed class RareFlowerSpawn : ScheduledRarePickup
{
    [SerializeField, Range(1, 31)] int date = 1;

    protected override bool TryGetActiveWindow(out int begin, out int end) => TryGetDateWindow(date, out begin, out end);
    protected override bool WasCollected(string itemId) => RareFlowerProgress.WasPicked(itemId);
    protected override void RecordPickup(string itemId, bool fromDebug) => RareFlowerProgress.RecordPickup(itemId);
}
