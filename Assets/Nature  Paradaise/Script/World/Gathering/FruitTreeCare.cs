using System;

/// <summary>Persistent care for one fruit cycle. Expiring fertilizer is independent of the harvest reset.</summary>
[Serializable]
public sealed class FruitTreeCare
{
    public int version;
    public int days,boostedDays,minimumSoil=100;
    /// <summary>Days with water and on fertile soil, and the percent of every fertilized day together.</summary>
    public int wateredDays,fertileDays,fertilizerPoints;
    /// <summary>Days on worn out soil: most of them poor, and no tree gets more than three stars.</summary>
    public int poorDays;
    /// <summary>Days on dead soil: most of them so, and the tree gets one star.</summary>
    public int deadDays;
    public int fertilizerLevel,fertilizerDaysRemaining,lastSampleDay=-1;
    public float mutationRoll=-1;
    public bool mutationRollReady;
    public bool FertilizerActive=>fertilizerLevel>0&&fertilizerDaysRemaining>0;
    public FruitTreeCare Copy()=>(FruitTreeCare)MemberwiseClone();
    public bool ApplyFertilizer(int level,int duration)
    {
        if(FertilizerActive||level<1||duration<1)return false;
        fertilizerLevel=level;fertilizerDaysRemaining=duration;return true;
    }
    /// <summary>Older saves kept no water: who fertilized is taken to have watered as well.</summary>
    void Upgrade()
    {
        if(version>=2)return;
        if(version==1){wateredDays=boostedDays;fertilizerPoints=boostedDays*6;fertileDays=minimumSoil>=50?days:0;}
        version=2;
    }
    public void RecordDay(int soil,int day,bool watered=false)
    {
        if(lastSampleDay==day)return;
        Upgrade();lastSampleDay=day;days++;
        if(watered)wateredDays++;
        if(soil>=50)fertileDays++;
        if(FieldSoilRulesSO.DefaultCondition(soil)==FieldSoilCondition.Poor)poorDays++;
        if(soil<=0)deadDays++;
        if(FertilizerActive){boostedDays++;fertilizerPoints+=Math.Min(5,fertilizerLevel)*2;}
        minimumSoil=Math.Min(minimumSoil,Math.Max(0,Math.Min(100,soil)));
    }
    public void FinishDay()
    {
        fertilizerDaysRemaining=Math.Max(0,fertilizerDaysRemaining-1);
        if(fertilizerDaysRemaining==0)fertilizerLevel=0;
    }
    /// <summary>The growth bonus of all days on average, 0 to 35 percent: water 20, fertile soil 5, fertilizer up to 10.</summary>
    public float Score
    {
        get
        {
            if(days<=0)return 0;
            if(version<2){var copy=Copy();copy.Upgrade();return copy.Score;}
            return (20f*wateredDays+5f*fertileDays+fertilizerPoints)/days;
        }
    }
    /// <summary>Average bonus from which a second, third, fourth and fifth star is given; the last leaves room for a slip or two.</summary>
    public static readonly float[] StarsFrom={10f,18f,26f,34f};
    public int Stars
    {
        get{int stars=1;float score=Score+.0001f;foreach(float from in StarsFrom)if(score>=from)stars++;return deadDays*2>days?Math.Min(1,stars):poorDays*2>days?Math.Min(3,stars):stars;}
    }
    /// <summary>For the eye: nothing yet before the first day is over.</summary>
    public int ShownStars=>days<=0?0:Stars;
    static int Share(int part,int all)=>all<=0?0:(int)Math.Round(100.0*Math.Min(part,all)/all);
    public int WaterShare=>Share(wateredDays,days);
    public int SoilShare=>Share(fertileDays,days);
    public int FertilizerShare=>Share(fertilizerPoints,days*10);
    public FruitTreeCare NextCycle()=>new()
    {fertilizerLevel=fertilizerLevel,fertilizerDaysRemaining=fertilizerDaysRemaining,lastSampleDay=lastSampleDay};
}
