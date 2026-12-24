using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class RareMushroomSaveData
{
    public int calendarSeed;
    public List<string> gatheredIds;
    public List<string> missedIds;
}

internal static class RareMushroomProgress
{
    const int LegacyCalendarSeed = 18427;
    static readonly HashSet<string> Gathered = new(StringComparer.Ordinal);
    static readonly HashSet<string> Missed = new(StringComparer.Ordinal);
    static int calendarSeed;

    internal static int GatheredCount => Gathered.Count;
    internal static int CalendarSeed
    {
        get
        {
            if (calendarSeed == 0)
            {
                calendarSeed = Guid.NewGuid().GetHashCode();
                if (calendarSeed == 0) calendarSeed = LegacyCalendarSeed;
            }
            return calendarSeed;
        }
    }

    internal static bool IsResolved(string itemId) => Gathered.Contains(itemId) || Missed.Contains(itemId);
    internal static bool WasCollected(string itemId) => Gathered.Contains(itemId);
    internal static bool TryGather(string itemId, bool recoverMissed = false)
    {
        if ((!recoverMissed && Missed.Contains(itemId)) || !Gathered.Add(itemId)) return false;
        Missed.Remove(itemId);
        return true;
    }
    internal static void MarkMissed(string itemId)
    {
        if (!Gathered.Contains(itemId)) Missed.Add(itemId);
    }

    internal static RareMushroomSaveData Capture() => new()
    {
        calendarSeed = CalendarSeed,
        gatheredIds = new List<string>(Gathered),
        missedIds = new List<string>(Missed)
    };

    internal static void Restore(RareMushroomSaveData data)
    {
        calendarSeed = data != null && data.calendarSeed != 0 ? data.calendarSeed : LegacyCalendarSeed;
        Gathered.Clear();
        Missed.Clear();
        if (data?.gatheredIds != null) Gathered.UnionWith(data.gatheredIds);
        if (data?.missedIds != null) Missed.UnionWith(data.missedIds);
    }

    internal static void Clear()
    {
        calendarSeed = 0;
        Gathered.Clear();
        Missed.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetSession() => Clear();
}

/// <summary>One hidden ground pickup with a single date chosen for the lifetime of the character.</summary>
public sealed class RareMushroomSpawn : ScheduledRarePickup
{
    [SerializeField] int[] candidateDates = Array.Empty<int>();

    internal bool TryGetWindow(int seed, out int begin, out int end)
    {
        begin = end = 0;
        if (candidateDates == null || candidateDates.Length == 0) return false;

        uint selection = unchecked((uint)(seed ^ (year * 16777619)));
        int date = candidateDates[selection % (uint)candidateDates.Length];
        return TryGetDateWindow(date, out begin, out end);
    }

    protected override bool TryGetActiveWindow(out int begin, out int end) =>
        TryGetWindow(RareMushroomProgress.CalendarSeed, out begin, out end);
    protected override bool WasCollected(string itemId) => RareMushroomProgress.WasCollected(itemId);
    protected override bool IsResolved(string itemId) => RareMushroomProgress.IsResolved(itemId);
    protected override void MarkExpired(string itemId) => RareMushroomProgress.MarkMissed(itemId);

    protected override void RecordPickup(string itemId, bool fromDebug)
    {
        if (!RareMushroomProgress.TryGather(itemId, recoverMissed: fromDebug)) return;
        var status = SaveManager.Instance?.playerStatus;
        if (status == null) status = FindFirstObjectByType<PlayerStatusSystem>();
        if (status == null) return;
        status.ApplyStaminaTier();
        GameplayInfoPanel.Notify($"Stamina maksimum +{status.RareMushroomBonusPerItem:0} permanen");
    }
}
