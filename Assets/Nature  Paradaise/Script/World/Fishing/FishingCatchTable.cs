using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Game/Fishing/Catch Table")]
public sealed class FishingCatchTable : ScriptableObject
{
    [Serializable]
    public sealed class JunkEntry
    {
        public ItemSO item;
        [Min(0f)] public float weight = 1f;
    }

    public const string ResourcePath = "Fishing/Catch Table";
    [Range(0f, 1f)] public float legendaryChance = 0.0001f;
    [Range(0f, 1f)] public float rareChance = 0.04f;
    [Range(0f, 1f)] public float noBiteChance = 0.20f;
    public List<JunkEntry> junk = new();

    static FishingCatchTable cached;
    static ItemSO[] legacyJunk;
    public static FishingCatchTable Load() => cached != null
        ? cached
        : cached = Resources.Load<FishingCatchTable>(ResourcePath);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        cached = null;
        legacyJunk = null;
    }

    public static (FishDefinitionSO fish, ItemSO junk) Roll(IReadOnlyList<FishDefinitionSO> eligible,
        IReadOnlyList<ItemSO> spotJunk, float spotJunkChance, ItemSO bait, int skillLevel,
        float bucketRoll, float outcomeRoll)
    {
        var table = Load();
        var legendary = new List<FishDefinitionSO>();
        var rare = new List<FishDefinitionSO>();
        var ordinary = new List<FishDefinitionSO>();
        foreach (var fish in eligible)
        {
            switch (fish.rarity)
            {
                case FishRarity.Legendary: legendary.Add(fish); break;
                case FishRarity.Rare: rare.Add(fish); break;
                default: ordinary.Add(fish); break;
            }
        }

        // Exclusive rolls keep Legendary at its configured per-cast probability regardless of pool size.
        if (legendary.Count > 0 && Take(ref bucketRoll, table != null ? table.legendaryChance : 0.0001f))
            return (PickFish(legendary, null, 1, outcomeRoll), null);

        var junk = PickJunk(spotJunk, table, outcomeRoll);
        float reduction = bait != null ? Mathf.Clamp01(bait.baitJunkReduction) : 0f;
        if (junk != null && Take(ref bucketRoll, Mathf.Clamp01(spotJunkChance) * (1f - reduction)))
            return (null, junk);

        float rareMultiplier = (bait != null ? bait.GetBaitRarityMultiplier(FishRarity.Rare) : 1f) *
            (1f + Mathf.Max(0, skillLevel - 1) * 0.03f);
        if (rare.Count > 0 && Take(ref bucketRoll, Mathf.Min(0.15f, (table != null ? table.rareChance : 0.04f) * rareMultiplier)))
            return (PickFish(rare, bait, skillLevel, outcomeRoll), null);

        if (Take(ref bucketRoll, table != null ? table.noBiteChance : 0.20f))
            return (null, null);

        return (PickFish(ordinary, bait, skillLevel, outcomeRoll), null);
    }

    /// <summary>
    /// Undian per lemparan (dokumen algoritma mancing): legendary (syarat lengkap + kuota) → zonk → ikan menurut
    /// peluang zona/pulau/umpan → sisanya tidak menggigit. Satu angka acak, peluang tiap tahap tidak saling ganggu.
    /// </summary>
    public static (FishDefinitionSO fish, ItemSO junk) RollZoned(IReadOnlyList<FishDefinitionSO> eligible,
        IReadOnlyList<ItemSO> spotJunk, float spotJunkChance, FishingArea area, string island, int hour,
        ItemSO bait, int rodLevel, int skillLevel, float roll, float pick)
    {
        var table = Load();
        var legendary = new List<FishDefinitionSO>();
        var fish = new List<FishDefinitionSO>();
        var chances = new List<float>();
        float fishTotal = 0f;
        foreach (var definition in eligible)
        {
            if (definition == null) continue;
            if (definition.rarity == FishRarity.Legendary)
            {
                if (LegendaryFishQuota.HasStock == null || LegendaryFishQuota.HasStock(definition)) legendary.Add(definition);
                continue;
            }
            float chance = FishingRules.FishChance(definition, area, island, hour, bait, rodLevel, skillLevel);
            if (chance <= 0f) continue;
            fish.Add(definition);
            chances.Add(chance);
            fishTotal += chance;
        }

        float legendaryChance = legendary.Count > 0 ? (table != null ? table.legendaryChance : 0.0001f) : 0f;
        if (Take(ref roll, legendaryChance))
            return (PickFish(legendary, null, 1, pick), null);

        var junk = PickJunk(spotJunk, table, pick);
        float reduction = bait != null ? Mathf.Clamp01(bait.baitJunkReduction) : 0f;
        float junkChance = junk != null ? Mathf.Clamp01(spotJunkChance) * (1f - reduction) : 0f;
        if (Take(ref roll, junkChance))
            return (null, junk);

        float room = Mathf.Max(0f, 1f - legendaryChance - junkChance);
        float scale = fishTotal > room && fishTotal > 0f ? room / fishTotal : 1f;
        for (int index = 0; index < fish.Count; index++)
            if (Take(ref roll, chances[index] * scale))
                return (fish[index], null);
        return (null, null);
    }

    static bool Take(ref float roll, float probability)
    {
        if (roll < probability) return true;
        roll -= probability;
        return false;
    }

    static ItemSO PickJunk(IReadOnlyList<ItemSO> spotJunk, FishingCatchTable table, float roll)
    {
        if (spotJunk != null && spotJunk.Count > 0)
            return PickWeighted(spotJunk, item => item != null ? WeightFor(table, item) : 0f, roll);
        if (table != null && table.junk.Count > 0)
            return PickWeighted(table.junk, entry => entry?.item != null ? entry.weight : 0f, roll)?.item;
        legacyJunk ??= Resources.LoadAll<ItemSO>("Items/Fishing/Junk");
        return PickWeighted(legacyJunk, item => item != null ? 1f : 0f, roll);
    }

    static float WeightFor(FishingCatchTable table, ItemSO item) =>
        table != null ? table.junk.Find(entry => entry != null && entry.item == item)?.weight ?? 1f : 1f;

    internal static FishDefinitionSO PickFish(IReadOnlyList<FishDefinitionSO> candidates, ItemSO bait, int level, float roll) =>
        PickWeighted(candidates, fish => Mathf.Max(0.01f, fish.encounterWeight) *
            (bait != null ? bait.GetBaitRarityMultiplier(fish.rarity) : 1f) *
            (1f + Mathf.Max(0, level - 1) * 0.015f * (int)fish.rarity), roll);

    static T PickWeighted<T>(IReadOnlyList<T> candidates, Func<T, float> weight, float sample) where T : class
    {
        float total = 0f;
        foreach (T candidate in candidates)
            total += Mathf.Max(0f, weight(candidate));
        if (total <= 0f) return null;
        float roll = sample * total;
        T last = null;
        foreach (T candidate in candidates)
        {
            float current = Mathf.Max(0f, weight(candidate));
            if (current <= 0f) continue;
            last = candidate;
            if (roll < current) return candidate;
            roll -= current;
        }
        return last;
    }
}

