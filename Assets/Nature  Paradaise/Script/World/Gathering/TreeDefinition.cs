using System;
using UnityEngine;

public enum TreeLifeStage { Seed, Sprout, Sapling, Young, Growing, Mature, FruitGrowing, HarvestReady }
public enum TreeFruitStage { Dormant, Flowering, Growing, Ready }

[Serializable]
public sealed class TreeStageVisual
{
    public TreeLifeStage stage;
    [Min(0)] public int fromGrowthDay;
    public GameObject model;
    public Vector3 scale = Vector3.one;
}

/// <summary>Balancing dan slot model tiap spesies; umur kalender terpisah dari growth.</summary>
[CreateAssetMenu(menuName = "Game/Farming/Tree Definition")]
public sealed class TreeDefinition : ScriptableObject
{
    public string treeType;
    [Min(1)] public int matureDays = 60;
    public bool wildTree;
    public bool regrowAfterFelling;
    public ItemSO woodItem;
    public ItemSO fruitItem;
    public bool useFruitCare;
    public ItemSO mutationFruitItem;
    [Range(0f,1f)] public float fruitMutationChance=.01f;
    public int[] fruitAmountsByStars={5,7,10,15,20};
    public bool UsesFruitCare=>useFruitCare&&!wildTree&&fruitItem!=null;
    public int HarvestAmount(int stars)=>UsesFruitCare&&fruitAmountsByStars!=null&&fruitAmountsByStars.Length==5
        ?Mathf.Max(1,fruitAmountsByStars[Mathf.Clamp(stars,1,5)-1]):Mathf.Max(1,fruitAmount);
    public CropSeason fruitSeasons = CropSeason.All;
    [Min(1)] public int floweringDays = 2;
    [Min(1)] public int fruitGrowthDays = 3;
    [Min(1)] public int fruitAmount = 1;
    [Min(0)] public int waterUntilGrowthDay = 42;
    [Min(0)] public int dryGraceDays = 1;
    [Range(0f, 1f)] public float dryGrowthMultiplier = 0.25f;
    [Range(0f, 1f)] public float youngStormDamageChance = 0.15f;
    [Min(0)] public int stormDamage = 10;
    public CropSeason acceleratedSeasons;
    [Min(1f)] public float seasonalGrowthMultiplier = 1.15f;
    public TreeStageVisual[] stages;
    public GameObject stumpModel;

    public int StageIndex(float progress,TreeFruitStage fruit=TreeFruitStage.Dormant)
    {
        if (stages == null || stages.Length == 0) return -1;
        if(UsesFruitCare)
        {
            if(fruit==TreeFruitStage.Ready)return Math.Min(4,stages.Length-1);
            if(fruit==TreeFruitStage.Growing)return Math.Min(3,stages.Length-1);
            if(stages.Length>1&&progress<stages[1].fromGrowthDay)return 0;
            return stages.Length>2&&progress>=stages[2].fromGrowthDay?2:Math.Min(1,stages.Length-1);
        }
        int best = 0;
        int mature = -1;
        for (int i = 0; i < stages.Length; i++)
        {
            TreeStageVisual visual = stages[i];
            switch (visual.stage)
            {
                case TreeLifeStage.FruitGrowing:
                    if (progress >= matureDays && fruit == TreeFruitStage.Growing) return i;
                    break;
                case TreeLifeStage.HarvestReady:
                    if (progress >= matureDays && fruit == TreeFruitStage.Ready) return i;
                    break;
                case TreeLifeStage.Mature:
                    if (progress >= matureDays && mature < 0) mature = i;
                    break;
                default:
                    if (visual.fromGrowthDay <= progress && visual.fromGrowthDay >= stages[best].fromGrowthDay) best = i;
                    break;
            }
        }
        return mature >= 0 ? mature : best;
    }
    public Vector3 VisualScale(float growth,TreeFruitStage fruit)
    {
        int index=StageIndex(growth,fruit);if(index<0)return Vector3.one;
        float multiplier=UsesFruitCare&&index==2?.45f+.55f*Mathf.Clamp01((growth-stages[2].fromGrowthDay)/Mathf.Max(1,matureDays-stages[2].fromGrowthDay)):1;
        return stages[index].scale*multiplier;
    }
}

/// <summary>Data ringan yang sama untuk pohon scene, item tertanam, dan record Terrain jauh.</summary>
[Serializable]
public sealed class TreeProgress
{
    public int plantedDay = 1;
    public int age;
    public float growth;
    public int lastProcessedDay;
    public int wateredDay = -1;
    public int dryDays;
    public int health = 100;
    public int fruitProgress;
    public TreeFruitStage fruitStage;
    public FruitTreeCare care;
    // A legacy tree cannot receive perfect credit for growth that predates the ledger.
    public FruitTreeCare Care=>care??=new FruitTreeCare
    {version=growth>0?1:0,days=Mathf.CeilToInt(Mathf.Max(0,growth)),minimumSoil=growth>0?0:100};
    public TreeProgress Copy(){var copy=(TreeProgress)MemberwiseClone();copy.care=care?.Copy();return copy;}
    // 1 = wild trees use the 3-stage, 60-day forest growth. Older saves stored 28 days as fully grown.
    public int scheme;
    public void MigrateWild(TreeDefinition definition)
    {
        if (scheme >= 1 || definition == null) return;
        scheme = 1;
        if (definition.wildTree && !definition.UsesFruitCare && growth >= 28f) growth = Mathf.Max(growth, definition.matureDays);
    }
    public bool Mature(TreeDefinition definition) => growth >= definition.matureDays;

    public static TreeProgress Create(TreeDefinition definition, int day, bool mature) => new()
    {
        plantedDay = mature && definition != null ? day - definition.matureDays : day,
        age = mature && definition != null ? definition.matureDays : 0,
        lastProcessedDay = day - 1,
        scheme = 1,
        growth = mature && definition != null ? definition.matureDays : 0
    };

    internal bool TryDebugAdvanceFruitStage(TreeDefinition definition, bool harvestReady)
    {
        if (!definition.UsesFruitCare || definition.stages is not { Length: >= 5 } ||
            fruitStage == TreeFruitStage.Ready)
            return false;

        int nextStage = harvestReady ? 4 : definition.StageIndex(growth, fruitStage) + 1;
        // Capture legacy care before changing growth so skipped days don't affect quality.
        _ = Care;
        switch (nextStage)
        {
            case 1:
            case 2:
                growth = Mathf.Max(growth, definition.stages[nextStage].fromGrowthDay);
                break;
            case 3:
                growth = Mathf.Max(growth, definition.matureDays);
                fruitProgress = definition.floweringDays;
                fruitStage = TreeFruitStage.Growing;
                break;
            case 4:
                growth = Mathf.Max(growth, definition.matureDays);
                fruitProgress = definition.floweringDays + definition.fruitGrowthDays;
                fruitStage = TreeFruitStage.Ready;
                break;
        }
        return true;
    }

    public void Advance(TreeDefinition definition, int day, WeatherType weather, bool sprinkler, float damageRoll,int soilFertility=0)
    {
        if (definition == null || day <= lastProcessedDay) return;
        lastProcessedDay = day;
        age = Mathf.Max(0, day - plantedDay + 1);
        if(definition.UsesFruitCare)
        {
            // Old saves with forming/ready fruit already describe mature trees.
            if(fruitStage!=TreeFruitStage.Dormant)growth=Mathf.Max(growth,definition.matureDays);
            bool matureBefore=Mature(definition);
            bool season=(definition.fruitSeasons&CropDataSO.GetSeasonForDay(day))!=0;
            bool active=!matureBefore||season&&fruitStage!=TreeFruitStage.Ready;
            if(active)Care.RecordDay(soilFertility,day);
            Care.FinishDay();
            if(!matureBefore)
            {growth=Mathf.Min(definition.matureDays,growth+1);return;}
            if(!season){fruitProgress=0;fruitStage=TreeFruitStage.Dormant;return;}
            if(fruitStage==TreeFruitStage.Ready)return;
            fruitProgress++;
            fruitStage=fruitProgress>=definition.floweringDays+definition.fruitGrowthDays?TreeFruitStage.Ready:
                fruitProgress>=definition.floweringDays?TreeFruitStage.Growing:TreeFruitStage.Flowering;
            return;
        }
        bool watered = wateredDay == day || WeatherSystem.IsRainWeather(weather) || sprinkler || definition.wildTree;
        dryDays = watered ? 0 : dryDays + 1;
        bool mature = Mature(definition);
        if (!mature)
        {
            if (WeatherSystem.IsStormWeather(weather) && damageRoll < definition.youngStormDamageChance)
                health = Mathf.Max(1, health - definition.stormDamage);
            else if (watered) health = Mathf.Min(100, health + 5);
            float gain = growth >= definition.waterUntilGrowthDay || watered || dryDays <= definition.dryGraceDays
                ? 1f : definition.dryGrowthMultiplier;
            if ((definition.acceleratedSeasons & CropDataSO.GetSeasonForDay(day)) != 0)
                gain *= definition.seasonalGrowthMultiplier;
            growth = Mathf.Min(definition.matureDays, growth + gain * health / 100f);
            return;
        }
        if (definition.fruitItem == null || (definition.fruitSeasons & CropDataSO.GetSeasonForDay(day)) == 0)
        {
            fruitProgress = 0;
            fruitStage = TreeFruitStage.Dormant;
            return;
        }
        if (fruitStage == TreeFruitStage.Ready) return;
        fruitProgress++;
        fruitStage = fruitProgress >= definition.floweringDays + definition.fruitGrowthDays
            ? TreeFruitStage.Ready : fruitProgress >= definition.floweringDays ? TreeFruitStage.Growing : TreeFruitStage.Flowering;
    }
}
