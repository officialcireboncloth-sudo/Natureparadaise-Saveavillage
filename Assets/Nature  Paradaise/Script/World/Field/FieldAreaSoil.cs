using System;
using System.Linq;
using UnityEngine;

public sealed partial class FieldArea
{
    [Header("Whole Field Soil / Scanner")]
    [Tooltip("ID unik untuk scanner: 1 = Field 1, 2 = Field 2. Setelah duplicate, ubah ID ini. 0 mempertahankan soil tile legacy (mis. greenhouse). Jangan ubah ID setelah membuat save.")]
    [SerializeField, Min(0)] int fieldNumber;
    [Tooltip("Batch tanah: field dengan nomor batch yang sama berbagi satu kesuburan dan satu pupuk. 0 = batch sendiri.")]
    [SerializeField, Min(0)] int soilBatch;
    [Tooltip("Aturan bersama; kondisi dan penurunan kesuburan bisa di-tuning tanpa mengubah ukuran grid.")]
    [SerializeField] FieldSoilRulesSO fieldSoilRules;
    FieldSoilState fieldSoil;
    bool soilTransactionInProgress;
    int careSoilDay=-1,careSoilFertility;
    /// <summary>Same completed-day soil sample for crops and trees, regardless of event subscriber order.</summary>
    public int FertilityForCare(int calendarDay,int x,int z)
    {
        if(!UsesFieldSoil)return TryGetSnapshot(x,z,out var tile)?tile.SoilDurability:0;
        if(careSoilDay!=calendarDay)
        {careSoilFertility=SoilSnapshot.Fertility;careSoilDay=calendarDay;}
        return careSoilFertility;
    }

    public int FieldNumber => fieldNumber;
    public bool UsesFieldSoil => fieldNumber > 0;
    public int BatchNumber => soilBatch > 0 ? soilBatch : fieldNumber;
    public string SoilDisplayName => UsesFieldSoil ? "Batch " + BatchNumber : name;
    bool SameBatch(FieldArea other) => other != null && other.UsesFieldSoil && other.BatchNumber == BatchNumber;
    public bool IsSoilLocked => UsesFieldSoil && fieldSoil != null && fieldSoil.IsRestoring;
    public event Action<FieldArea> SoilChanged;
    public FieldSoilSnapshot SoilSnapshot
    {
        get
        {
            InitializeFieldSoil();
            return new FieldSoilSnapshot(this, fieldSoil, fieldSoilRules);
        }
    }

    void InitializeFieldSoil()
    {
        if (fieldSoilRules == null)
            fieldSoilRules = Resources.Load<FieldSoilRulesSO>("Profiles/Farming/Field Soil Rules");
        if (fieldSoil == null)
            fieldSoil = new FieldSoilState
            {
                fertility = Mathf.Clamp(fieldSoilRules != null ? fieldSoilRules.initialFertility : 80, 0, 80),
                lastProcessedDay = TimeManager.Instance != null ? Mathf.Max(1, TimeManager.Instance.day) : 1
            };
    }

    public static bool ValidateSoilIdentities(out string problem)
    {
        for (int i = 0; i < ActiveAreasInternal.Count; i++)
        {
            var field = ActiveAreasInternal[i];
            if (field == null) continue;
            if (string.IsNullOrWhiteSpace(field.FieldId))
            { problem = "Field ID belum diisi pada " + field.name; return false; }
            for (int j = i + 1; j < ActiveAreasInternal.Count; j++)
            {
                var other = ActiveAreasInternal[j];
                if (other == null) continue;
                if (field.FieldId == other.FieldId || field.UsesFieldSoil && other.UsesFieldSoil && field.fieldNumber == other.fieldNumber)
                { problem = $"Field ID kembar: {field.SoilDisplayName} ({field.name} / {other.name}). Ubah Field Number di Inspector."; return false; }
            }
        }
        problem = null;
        return true;
    }

    public static bool TryGetByNumber(int number, out FieldArea field)
    {
        field = null;
        if (number < 1) return false;
        foreach (var area in ActiveAreasInternal)
        {
            if (area == null || area.fieldNumber != number) continue;
            if (field != null) { field = null; return false; }
            field = area;
        }
        return field != null;
    }

    public bool CanBeginSoilRestoration(out string reason)
    {
        InitializeFieldSoil();
        reason = null;
        if (!UsesFieldSoil) reason = "Atur Field Number terlebih dahulu";
        else if (!ValidateSoilIdentities(out reason)) return false;
        else if (IsSoilLocked) reason = "Batch ini sedang dipulihkan";
        else if (fieldSoil.fertility >= FieldSoilState.MaximumFertility) reason = "Tanahnya masih subur penuh";
        else if (tiles == null) reason = "Ladang belum siap";
        else
            // Trees, sprinklers and buildings may stay; only what was sown has to be off the soil.
            foreach (var field in ActiveAreasInternal)
                if (SameBatch(field) && field.HasCrops) { reason = "Panen dulu tanaman di batch ini"; break; }
        return reason == null;
    }

    bool HasCrops
    {
        get
        {
            if (tiles != null) foreach (int index in activeTileIndices) if (tiles[index].HasCrop) return true;
            return false;
        }
    }

    /// <summary>One bag for the whole batch, large or small; it is taken only after every check has passed.</summary>
    public bool TryBeginSoilRestoration(Inventory inventory, ItemSO restorer, out string reason)
    {
        reason = null;
        if (soilTransactionInProgress) { reason = "Pemulihan sedang diproses"; return false; }
        if (!CoopSession.MayFarm(true)) { reason = "Tamu tidak bisa memulihkan tanah"; return false; }
        if (inventory == null || restorer == null || !restorer.IsSoilRestorer)
        { reason = "Pilih pupuk tanah dulu"; return false; }
        if (!CanBeginSoilRestoration(out reason)) return false;
        if (inventory.GetCount(restorer) < 1) { reason = "Pupuk ini tidak ada di tas"; return false; }
        soilTransactionInProgress = true;
        try
        {
            if (!inventory.Remove(restorer, 1)) { reason = "Pupuk ini tidak ada di tas"; return false; }
            int today = TimeManager.Instance != null ? TimeManager.Instance.day : fieldSoil.lastProcessedDay;
            if (!fieldSoil.BeginRestoration(restorer.soilRestorationDays, restorer.Id, today, restorer.soilRestorePercent))
            {
                inventory.Add(restorer, 1);
                reason = "Pemulihan belum bisa dimulai";
                return false;
            }
            ShareSoil();
            return true;
        }
        finally { soilTransactionInProgress = false; }
    }

    /// <summary>Gives the soil of this field to all others of its batch.</summary>
    void ShareSoil()
    {
        foreach (var field in ActiveAreasInternal.ToArray())
        {
            if (!SameBatch(field)) continue;
            if (field != this) field.fieldSoil = fieldSoil.Copy();
            field.SoilChanged?.Invoke(field);
        }
    }

    public void AdvanceFieldSoilToDay(int day)
    {
        if (!UsesFieldSoil) return;
        InitializeFieldSoil();
        FertilityForCare(day-1,0,0);
        if (day <= fieldSoil.lastProcessedDay) return;
        bool used = HasCrops;
        foreach (var field in ActiveAreasInternal)
        {
            if (field == this || !SameBatch(field) || field.fieldSoil == null) continue;
            // Another field of the batch has settled this day already.
            if (field.fieldSoil.lastProcessedDay >= day) { fieldSoil = field.fieldSoil.Copy(); SoilChanged?.Invoke(this); return; }
            used |= field.HasCrops;
            if (field.fieldSoil.fertility < fieldSoil.fertility) fieldSoil = field.fieldSoil.Copy();
        }
        int percent = fieldSoilRules != null ? fieldSoilRules.lossPerSeasonPercent : 25;
        if (fieldSoil.AdvanceToDay(day, used, FieldSoilRulesSO.DailyLoss(day - 1, percent)))
            SoilChanged?.Invoke(this);
    }

    void RestoreFieldSoil(FieldSaveData data)
    {
        careSoilDay=-1;
        if (!UsesFieldSoil) return;
        InitializeFieldSoil();
        if (data.soil != null) fieldSoil = data.soil.Copy();
        else
        {
            // Old saves keep crop/tile coordinates and receive a conservative field-wide average.
            long total = (long)80 * columns * rows;
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (var tile in data.tiles)
                if (tile != null && tile.hasSoilDurability && InBounds(tile.x, tile.z) && seen.Add(ToIndex(tile.x, tile.z)))
                    total += Mathf.Clamp(tile.soilDurability, 0, 80) - 80;
            fieldSoil = new FieldSoilState
            {
                fertility = (int)(total / Math.Max(1, columns * rows)),
                lastProcessedDay = TimeManager.Instance != null ? Mathf.Max(1, TimeManager.Instance.day) : 1
            };
        }
        SoilChanged?.Invoke(this);
    }

    public bool DebugSetFieldFertility(int value)
    {
        if (!PropertySite.DebugShortcutsEnabled || !UsesFieldSoil || IsSoilLocked) return false;
        InitializeFieldSoil();
        fieldSoil.fertility = Mathf.Clamp(value, 0, 80); fieldSoil.wear = 0;
        ShareSoil();
        return true;
    }
}
