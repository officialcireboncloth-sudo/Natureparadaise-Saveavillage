using UnityEngine;

/// <summary>Available equipment tiers and the descriptions shown before and after an upgrade.</summary>
public static class ToolProgression
{
    public const int MaxLevel = 2;

    public static bool HasUpgrade(PlayerToolType tool) => tool is PlayerToolType.Hoe or PlayerToolType.WateringCan
        or PlayerToolType.Sickle or PlayerToolType.Axe or PlayerToolType.Hammer or PlayerToolType.FishingRod;

    public static int ClampLevel(PlayerToolType tool, int level) =>
        HasUpgrade(tool) ? Mathf.Clamp(level, 1, MaxLevel) : Mathf.Max(1, level);

    public static int ItemLevel(ItemSO item, PlayerStatusSystem player)
    {
        if (item == null) return 0;
        if (item.IsSprinkler) return item.sprinklerLevel;
        return HasUpgrade(item.equippedTool) ? player?.GetToolLevel(item.equippedTool) ?? 1 : 0;
    }

    public static bool IsForSale(ItemSO item) => item != null && !item.isRareFlower && item.sprinklerLevel <= MaxLevel;

    public static int HitDamage(int baseDamage, int level) => Mathf.Max(1, baseDamage) * Mathf.Clamp(level, 1, MaxLevel);

    public static string Describe(PlayerToolType tool, int level)
    {
        bool upgraded = level >= 2;
        return tool switch
        {
            PlayerToolType.Hoe => upgraded ? "Cangkul hingga 3 petak berjajar" : "Cangkul 1 petak",
            PlayerToolType.WateringCan => upgraded ? "Kapasitas air +50%" : "Kapasitas air standar",
            PlayerToolType.Sickle => upgraded ? "Jangkauan sabit +0,20 m" : "Jangkauan sabit standar",
            PlayerToolType.Axe => upgraded ? "Daya tebang 2× per pukulan" : "Daya tebang standar",
            PlayerToolType.Hammer => upgraded ? "Daya pecah 2× per pukulan" : "Daya pecah standar",
            PlayerToolType.FishingRod => upgraded ? "Bisa mendapat ikan yang perlu joran Lv.2" : "Bisa mendapat ikan yang perlu joran Lv.1",
            _ => string.Empty
        };
    }

    public static string DescribeSprinkler(int level) => $"Siram otomatis {FarmPlacement.CoverageCount(level)} petak per hari";
}

