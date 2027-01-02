using System;

/// <summary>Good from about two thirds, medium about half, poor about a quarter. On dead soil everything still grows, but badly.</summary>
public enum FieldSoilCondition { Poor, Medium, Good }

/// <summary>One persistent soil record per field, independent of its tile count.</summary>
[Serializable]
public sealed class FieldSoilState
{
    public const int MaximumFertility = 80;
    public int fertility = MaximumFertility;
    public int remainingDays;
    public int lastProcessedDay = 1;
    public int restorationStartedDay;
    public string restorationItemId;
    /// <summary>What is used up of the next point; what the soil had and will have when it is being restored.</summary>
    public float wear;
    public int restoreFrom, restoreTo, restoreDays;

    public bool IsRestoring => remainingDays > 0;

    public FieldSoilState Copy()
    {
        var copy = (FieldSoilState)MemberwiseClone();
        copy.Normalize();
        return copy;
    }

    public void Normalize()
    {
        fertility = Math.Max(0, Math.Min(MaximumFertility, fertility));
        remainingDays = Math.Max(0, remainingDays);
        lastProcessedDay = Math.Max(1, lastProcessedDay);
        if (!IsRestoring) restorationItemId = null;
        else if (restoreTo <= 0) { restoreFrom = fertility; restoreTo = MaximumFertility; restoreDays = remainingDays; }
    }

    /// <param name="percent">How much of the full soil comes back at the most; 0 or 100 restores all of it.</param>
    public bool BeginRestoration(int duration, string itemId, int today, int percent = 100)
    {
        Normalize();
        if (duration < 1 || IsRestoring || fertility >= MaximumFertility) return false;
        remainingDays = restoreDays = duration;
        restoreFrom = fertility; wear = 0;
        restoreTo = percent <= 0 ? MaximumFertility : Math.Min(MaximumFertility, fertility + (int)Math.Round(MaximumFertility * percent / 100.0));
        restorationItemId = itemId;
        restorationStartedDay = Math.Max(1, today);
        lastProcessedDay = Math.Max(lastProcessedDay, restorationStartedDay);
        return true;
    }

    /// <summary>Idempotent at each calendar boundary; loading never consumes another day.</summary>
    public bool AdvanceToDay(int day, bool hasCrops, float lossPerOccupiedDay)
    {
        Normalize();
        if (day <= lastProcessedDay) return false;
        int elapsed = day - lastProcessedDay;
        lastProcessedDay = day;
        if (IsRestoring)
        {
            remainingDays = Math.Max(0, remainingDays - elapsed);
            if (!IsRestoring)
            {
                fertility = restoreTo;
                restorationItemId = null; restoreTo = restoreFrom = restoreDays = 0;
            }
            else fertility = restoreFrom + (restoreTo - restoreFrom) * (restoreDays - remainingDays) / Math.Max(1, restoreDays);
        }
        else if (hasCrops)
        {
            wear += Math.Max(0f, lossPerOccupiedDay) * elapsed;
            int loss = (int)Math.Floor(wear + .0005f); wear -= loss;
            fertility = Math.Max(0, fertility - loss);
        }
        return true;
    }
}

/// <summary>Read-only scanner data. Percent is absolute fertility, e.g. 25 / 80.</summary>
public readonly struct FieldSoilSnapshot
{
    public readonly int FieldNumber, Fertility, RemainingDays;
    public readonly string FieldId, DisplayName, RestorationItemId;
    public readonly int TargetFertility, TotalDays;
    public int Percent => (int)Math.Round(Fertility * 100.0 / MaximumFertility);
    public int TargetPercent => (int)Math.Round(TargetFertility * 100.0 / MaximumFertility);
    public bool IsDead => Fertility <= 0 && !IsRestoring;
    /// <summary>The most stars a harvest can get that grew on soil like this.</summary>
    public int MostStars => Fertility <= 0 ? 1 : Condition == FieldSoilCondition.Good ? 5 : Condition == FieldSoilCondition.Medium ? 4 : 3;
    public readonly FieldSoilCondition Condition;
    public readonly float QualityContributionPercent;
    public bool IsRestoring => RemainingDays > 0;
    public int MaximumFertility => FieldSoilState.MaximumFertility;

    public FieldSoilSnapshot(FieldArea field, FieldSoilState state, FieldSoilRulesSO rules)
    {
        FieldNumber = field.FieldNumber;
        FieldId = field.FieldId;
        DisplayName = field.SoilDisplayName;
        Fertility = state.fertility;
        RemainingDays = state.remainingDays;
        RestorationItemId = state.restorationItemId;
        TargetFertility = state.IsRestoring ? state.restoreTo : state.fertility;
        TotalDays = state.restoreDays;
        Condition = rules != null ? rules.GetCondition(Fertility) : FieldSoilRulesSO.DefaultCondition(Fertility);
        QualityContributionPercent = rules != null ? rules.GetQualityContribution(Fertility)
            : Math.Max(0, Math.Min(80, Fertility)) / 80f * 40f;
    }

    public string ConditionName => IsDead ? "Mati" : Condition == FieldSoilCondition.Good ? "Subur"
        : Condition == FieldSoilCondition.Medium ? "Sedang" : "Kurus";
}
