using UnityEngine;

/// <summary>Available equipment tiers and the descriptions shown before and after an upgrade.</summary>
public static class ToolProgression
{
    public const int MaxLevel = 2;

    public static bool HasUpgrade(PlayerToolType tool) => tool is PlayerToolType.Hoe or PlayerToolType.WateringCan
        or PlayerToolType.Sickle or PlayerToolType.Axe or PlayerToolType.Hammer or PlayerToolType.FishingRod;

    /// <summary>The axe and the hammer go to Lv.5 (each level works faster); other tools stop at <see cref="MaxLevel"/>.</summary>
    public const int AxeMaxLevel = 5, HammerMaxLevel = 5;
    public static int MaxLevelFor(PlayerToolType tool) => tool == PlayerToolType.Axe ? AxeMaxLevel : tool == PlayerToolType.Hammer ? HammerMaxLevel : MaxLevel;

    public static int ClampLevel(PlayerToolType tool, int level) =>
        HasUpgrade(tool) ? Mathf.Clamp(level, 1, MaxLevelFor(tool)) : Mathf.Max(1, level);

    // Share of the level-1 hit count each axe level needs: big tree 10 → 10/8/6/5/3, medium 7 → 7/6/5/4/3.
    static readonly float[] AxeHitShare = { 1f, .8f, .6f, .45f, .3f };
    public static int AxeHits(int levelOneHits, int axeLevel) =>
        Mathf.Max(1, Mathf.CeilToInt(levelOneHits * AxeHitShare[Mathf.Clamp(axeLevel, 1, AxeMaxLevel) - 1] - .001f));

    // The rocks of the wild island. Hits needed at hammer Lv.1..5; 0 = the hammer is too weak.
    static readonly int[] SmallRockHits = { 4, 3, 2, 2, 1 }, MediumRockHits = { 0, 0, 6, 4, 3 }, LargeRockHits = { 0, 0, 0, 0, 8 };
    public static int RockHits(GatherableRockSize size, int hammerLevel) =>
        (size == GatherableRockSize.Large ? LargeRockHits : size == GatherableRockSize.Medium ? MediumRockHits : SmallRockHits)[Mathf.Clamp(hammerLevel, 1, HammerMaxLevel) - 1];
    /// <summary>The hammer level a rock asks for: small 1, medium 3, large 5.</summary>
    public static int RockLevel(GatherableRockSize size) => size == GatherableRockSize.Large ? 5 : size == GatherableRockSize.Medium ? 3 : 1;
    /// <summary>Stones a rock gives when it breaks: small 2, medium 5, large 10.</summary>
    public static int RockStones(GatherableRockSize size) => size == GatherableRockSize.Large ? 10 : size == GatherableRockSize.Medium ? 5 : 2;
    /// <summary>Stamina for one blow, from StaminaActions.csv.</summary>
    public static float RockStamina(GatherableRockSize size) => StaminaBalance.Current.Cost(size == GatherableRockSize.Large ? "hit_wild_rock_large" : size == GatherableRockSize.Medium ? "hit_wild_rock_medium" : "hit_wild_rock_small");
    public static string RockName(GatherableRockSize size) => size == GatherableRockSize.Large ? "Batu Besar" : size == GatherableRockSize.Medium ? "Batu Sedang" : "Batu Kecil";

    public static int ItemLevel(ItemSO item, PlayerStatusSystem player)
    {
        if (item == null) return 0;
        if (item.IsSprinkler) return item.sprinklerLevel;
        return HasUpgrade(item.equippedTool) ? player?.GetToolLevel(item.equippedTool) ?? 1 : 0;
    }

    public static bool IsForSale(ItemSO item) => item != null && item.sprinklerLevel <= MaxLevel;

    public static int HitDamage(int baseDamage, int level) => Mathf.Max(1, baseDamage) * Mathf.Clamp(level, 1, HammerMaxLevel);

    public static string Describe(PlayerToolType tool, int level)
    {
        bool upgraded = level >= 2;
        if (tool == PlayerToolType.Axe)
            return level <= 1 ? "Pohon besar 10 pukulan, sedang 7"
                : $"Pohon besar {AxeHits(10, level)} pukulan, sedang {AxeHits(7, level)}";
        if (tool == PlayerToolType.Hammer)
        {
            string text = $"Batu kecil {RockHits(GatherableRockSize.Small, level)} pukulan";
            if (level >= 3) text += $", sedang {RockHits(GatherableRockSize.Medium, level)}";
            return level >= 5 ? text + $", besar {RockHits(GatherableRockSize.Large, level)}" : text;
        }
        return tool switch
        {
            PlayerToolType.Hoe => upgraded ? "Cangkul hingga 3 petak berjajar" : "Cangkul 1 petak",
            PlayerToolType.WateringCan => upgraded ? "Kapasitas air +50%" : "Kapasitas air standar",
            PlayerToolType.Sickle => upgraded ? "Jangkauan sabit +0,20 m" : "Jangkauan sabit standar",
            PlayerToolType.Axe => upgraded ? "Daya tebang 2× per pukulan" : "Daya tebang standar",

            PlayerToolType.FishingRod => upgraded ? "Bisa mendapat ikan yang perlu joran Lv.2" : "Bisa mendapat ikan yang perlu joran Lv.1",
            _ => string.Empty
        };
    }

    public static string DescribeSprinkler(int level) => $"Siram otomatis {FarmPlacement.CoverageCount(level)} petak per hari";
}

