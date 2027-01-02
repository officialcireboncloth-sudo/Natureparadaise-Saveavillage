using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Aturan umpan, sesajen legendary, dan colokan kuota legendary. Angka di sini sama dengan dokumen algoritma
/// mancing; ubah di sini bila balance berubah.
/// </summary>
public static class FishingRules
{
    // Tanpa umpan, Basic, Quality, Premium, Deluxe.
    static readonly float[] CatchMultiplier = { 0.6f, 1f, 1.2f, 1.4f, 1.6f };
    static readonly float[] BaitWeightCapKg = { 1f, 5f, 15f, 50f, float.MaxValue };
    static readonly float[] SizeBias = { 2.2f, 1.7f, 1.3f, 1f, 0.75f };

    public const float RodLevelOneCapKg = 5f;
    public const float FavoriteBaitMultiplier = 1.5f;
    public const float OutsideZoneMultiplier = 0.35f;
    public const float OtherIslandMultiplier = 0.2f;

    static int Level(ItemSO bait) => bait != null && bait.IsFishingBait ? Mathf.Clamp((int)bait.fishingBaitLevel, 0, 4) : 0;

    public static float CatchMultiplierFor(ItemSO bait) => CatchMultiplier[Level(bait)];
    public static float SizeBiasFor(ItemSO bait) => SizeBias[Level(bait)];

    /// <summary>Heaviest fish the rod and bait can land together.</summary>
    public static float WeightCapKg(ItemSO bait, int rodLevel) =>
        Mathf.Min(BaitWeightCapKg[Level(bait)], rodLevel <= 1 ? RodLevelOneCapKg : float.MaxValue);

    public static float DefaultChance(FishRarity rarity) => rarity switch
    {
        FishRarity.Common => 0.08f,
        FishRarity.Uncommon => 0.05f,
        FishRarity.Rare => 0.025f,
        _ => 0f
    };

    /// <summary>Peluang satu jenis ikan (bukan legendary) pada lemparan ini, sebelum dinormalisasi.</summary>
    public static float FishChance(FishDefinitionSO fish, FishingArea area, string island, int hour, ItemSO bait, int rodLevel, int skillLevel)
    {
        if (fish == null || fish.rarity == FishRarity.Legendary) return 0f;
        if (fish.MinimumWeightKg > WeightCapKg(bait, rodLevel)) return 0f;
        float baseChance = fish.baseChance > 0f ? fish.baseChance : DefaultChance(fish.rarity);
        float chance;
        if (area != null && fish.IsHome(area.ZoneId))
            chance = fish.InBestHours(hour) && fish.bestChance > 0f ? Mathf.Max(fish.bestChance, baseChance) : baseChance;
        else if (string.IsNullOrWhiteSpace(fish.homeZones))
            // Tanpa zona rumah (ikan kolam Excel dan ikan lama): ada di mana-mana, tapi tidak mengalahkan ikan zona.
            chance = fish.LivesOnIsland(island) ? baseChance * OutsideZoneMultiplier : fish.roamsAllIslands ? baseChance * OtherIslandMultiplier : 0f;
        else if (fish.LivesOnIsland(island))
            chance = baseChance * OutsideZoneMultiplier;
        else
            chance = fish.roamsAllIslands ? baseChance * OtherIslandMultiplier : 0f;
        chance *= CatchMultiplierFor(bait) * Mathf.Max(0.01f, fish.encounterWeight);
        if (bait != null && bait.baitKind != FishingBaitKind.None && bait.baitKind == fish.favoriteBait)
            chance *= FavoriteBaitMultiplier;
        return chance * (1f + Mathf.Max(0, skillLevel - 1) * 0.01f);
    }
}

/// <summary>Sesajen legendary: item yang dicemplungkan di spot berlaku sampai hari berganti.</summary>
public static class FishingOffering
{
    static readonly Dictionary<string, int> given = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => given.Clear();

    public static bool Has(string spotId, int day) =>
        !string.IsNullOrWhiteSpace(spotId) && given.TryGetValue(spotId, out int offeredDay) && offeredDay == day;

    public static void Give(string spotId, int day)
    {
        if (!string.IsNullOrWhiteSpace(spotId)) given[spotId] = day;
    }
}

/// <summary>
/// Colokan kuota global ikan legendary (diisi backend). Bawaan: stok selalu ada. Backend mengganti
/// <see cref="HasStock"/> dengan sisa kuota dan memakai <see cref="Caught"/> untuk mengklaim satu ekor di server.
/// </summary>
public static class LegendaryFishQuota
{
    public static Func<FishDefinitionSO, bool> HasStock = _ => true;
    public static event Action<FishDefinitionSO> Caught;

    internal static void ReportCaught(FishDefinitionSO fish)
    {
        if (fish != null && fish.rarity == FishRarity.Legendary) Caught?.Invoke(fish);
    }
}
