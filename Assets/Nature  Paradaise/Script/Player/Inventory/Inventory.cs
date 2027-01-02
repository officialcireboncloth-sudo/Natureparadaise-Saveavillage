using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Inventory fixed-capacity. Satu ItemStack merepresentasikan satu slot grid.
/// </summary>
public class Inventory : MonoBehaviour
{
    [Header("Backpack Grid")]
    [Tooltip("Jumlah slot tas awal. Default 16 ditampilkan sebagai 2 baris x 8 kolom.")]
    [SerializeField, Min(8)] int baseBagSlotCount = 16;
    [Tooltip("Bonus slot kumulatif per Bag Level. Default: 0, +8, +12, +16.")]
    [SerializeField] List<int> backpackBonusSlots = new() { 0, 8, 12, 16 };
    [Tooltip("Level tas aktif yang menentukan bonus kapasitas.")]
    [SerializeField, Min(0)] int backpackLevel;
    [SerializeField, Min(0)] int maximumBackpackLevel = 3;
    [SerializeField, Range(1, 8)] int hotbarSlotCount = 8;
    [Tooltip("Item awal game. Delapan item pertama masuk hotbar; sisanya masuk grid tas.")]
    [SerializeField] List<ItemSO> startingHotbarItems = new();

    // Dipertahankan agar data scene lama dengan field capacity tidak rusak.
    [SerializeField, HideInInspector] int capacity = 20;

    [Tooltip("Slot tetap. Delapan slot pertama adalah hotbar; sisanya adalah grid tas utama.")]
    public List<ItemStack> slots = new();

    public int BagColumnCount => 8;
    public int BagRowCount => Mathf.CeilToInt(MainCapacity / (float)BagColumnCount);
    // Bag slots per level (hotbar slots are extra): Lv1 10, Lv2 15, Lv3 20, Lv4 30, Lv5 50.
    // Fixed here so the old per-scene base+bonus table no longer decides capacity.
    static readonly int[] BagSlotsByLevel = { 10, 15, 20, 30, 50 };
    public const int MaxBackpackLevel = 4;
    // DEBUG: tas sementara dipaksa langsung level 5 (50 slot). Kembalikan ke 0 sebelum rilis / saat reset.
    public const int DebugMinBackpackLevel = 4;
    public static int BagSlotsAtLevel(int level) => BagSlotsByLevel[Mathf.Clamp(level, 0, MaxBackpackLevel)];
    public int MainCapacity => BagSlotsAtLevel(backpackLevel);
    public int HotbarSlotCount => Mathf.Clamp(hotbarSlotCount, 1, 8);
    public int Capacity => MainCapacity + HotbarSlotCount;
    public int BackpackLevel => backpackLevel;
    public bool HasStarterPitchfork { get; private set; }
    public bool HasStarterMilker { get; private set; }
    public bool HasHuntingKit { get; private set; }
    /// <summary>Capacity used to validate an incoming save without resizing the live inventory.</summary>
    public int CapacityAtBackpackLevel(int level) => BagSlotsAtLevel(level)+HotbarSlotCount;

    /// <summary>Commits a fully resolved save in one notification, preserving stacks larger than a newer limit by splitting them beforehand.</summary>
    public void RestoreContents(int level,List<ItemStack> restored)
    {
        int targetLevel=Mathf.Clamp(level,DebugMinBackpackLevel,MaxBackpackLevel);
        if(restored==null || restored.Count!=CapacityAtBackpackLevel(targetLevel))throw new ArgumentException("Invalid prepared inventory capacity.");
        foreach(var stack in restored)
            if(stack!=null && (stack.item==null || stack.count<=0 || stack.count>stack.item.StackLimit))throw new ArgumentException("Invalid prepared inventory stack.");
        backpackLevel=targetLevel;
        slots=new List<ItemStack>(restored);
        foreach(var stack in slots)if(stack!=null)stack.fishWeightKg=NormalizeFishWeight(stack.item,stack.fishSizeCm,stack.fishWeightKg);
        NormalizeSlots();
        OnInventoryChanged?.Invoke();
    }
    public int UsedSlots
    {
        get
        {
            int count = 0;
            for (int i = 0; i < slots.Count; i++)
                if (IsValid(slots[i])) count++;
            return count;
        }
    }

    /// <summary>
    /// Dipanggil setiap kali isi inventory bertambah / berkurang / dibersihkan.
    /// HUD bisa berlangganan ke event ini.
    /// </summary>
    public event Action OnInventoryChanged;

    void Awake()
    {
        NormalizeSlots();
        GrantStartingHotbarIfEmpty();
    }

    void Start()
    {
        // Beberapa komponen legacy menormalisasi inventory pada Awake. Jalankan
        // sekali lagi setelah seluruh Awake selesai agar loadout game baru stabil.
        GrantStartingHotbarIfEmpty();
        RestoreStarterPitchfork(HasStarterPitchfork);
        RestoreStarterMilker(HasStarterMilker);
        RestoreHuntingKit(HasHuntingKit);
        OnInventoryChanged?.Invoke();
    }

    /// <summary>One-time starter/migration grant; owned or stored pitchforks are never duplicated.</summary>
    public void RestoreStarterPitchfork(bool alreadyGranted)
    {
        HasStarterPitchfork = alreadyGranted;
        if (alreadyGranted || GetComponent<PlayerController>() == null) return;
        var fork = Resources.Load<ItemSO>("Items/Tools/Pitchfork Tool");
        if (fork == null) return;
        if (GetCount(fork) > 0) { HasStarterPitchfork = true; return; }
        foreach (var entry in ToolStorageService.Entries)
            if (entry != null && entry.item == fork && entry.count > 0) { HasStarterPitchfork = true; return; }
        foreach (var entry in HouseStorageService.Entries)
            if (entry != null && entry.item == fork && entry.count > 0) { HasStarterPitchfork = true; return; }
        // Mark before Add publishes inventory events; a full bag keeps the migration pending.
        HasStarterPitchfork = true;
        if (!Add(fork, 1)) HasStarterPitchfork = false;
    }

    /// <summary>Grants one starter Milker to new and legacy saves, respecting both storage chests and a full bag.</summary>
    public void RestoreStarterMilker(bool alreadyGranted)
    {
        HasStarterMilker = alreadyGranted;
        if (alreadyGranted || GetComponent<PlayerController>() == null) return;
        var item = Resources.Load<ItemSO>("Items/Tools/Milker Tool");
        if (item == null) return;
        if (GetCount(item) > 0) { HasStarterMilker = true; return; }
        foreach (var entry in ToolStorageService.Entries)
            if (entry != null && entry.item == item && entry.count > 0) { HasStarterMilker = true; return; }
        foreach (var entry in HouseStorageService.Entries)
            if (entry != null && entry.item == item && entry.count > 0) { HasStarterMilker = true; return; }
        HasStarterMilker = true;
        if (!Add(item, 1)) HasStarterMilker = false;
    }

    /// <summary>Bow with arrows, slingshot with pebbles and spears, once for new and old saves alike. What does not fit
    /// into a full bag is given the next time the game is loaded.</summary>
    public void RestoreHuntingKit(bool alreadyGranted)
    {
        HasHuntingKit = alreadyGranted;
        if (alreadyGranted || GetComponent<PlayerController>() == null) return;
        HuntingItems hunting = HuntingItems.Load();
        if (hunting == null) return;
        // Set before Add publishes inventory events.
        HasHuntingKit = true;
        bool all = true;
        void Give(ItemSO item, int amount)
        {
            if (item == null) return;
            int missing = amount - GetCount(item);
            foreach (var entry in ToolStorageService.Entries) if (entry != null && entry.item == item) missing -= entry.count;
            foreach (var entry in HouseStorageService.Entries) if (entry != null && entry.item == item) missing -= entry.count;
            if (missing > 0 && (!CanAdd(item, missing) || !Add(item, missing))) all = false;
        }
        Give(Resources.Load<ItemSO>("Items/Tools/Bow Tool"), 1);
        Give(Resources.Load<ItemSO>("Items/Tools/Slingshot Tool"), 1);
        Give(hunting.spear, 10);
        Give(hunting.arrow, 30);
        Give(hunting.stone, 20);
        HasHuntingKit = all;
    }

    /// <summary>
    /// Menjamin ukuran slot dan loadout awal sudah siap sebelum UI pertama digambar.
    /// Aman dipanggil beberapa kali karena item awal hanya diberikan saat inventory kosong.
    /// </summary>
    public void EnsureStartupLoadout()
    {
        NormalizeSlots();
        GrantStartingHotbarIfEmpty();
    }

    /*------------- Tambah item -------------*/
    /// <summary>Menambahkan seluruh jumlah dengan mengisi stack kompatibel lalu slot kosong.</summary>
    public bool Add(ItemSO item, int amount = 1, int qualityStars = 0, float fishSizeCm = 0f, float fishWeightKg = 0f)
    {
        if (item == null || amount <= 0)
            return false;

        NormalizeSlots();
        fishWeightKg = NormalizeFishWeight(item, fishSizeCm, fishWeightKg);
        int stackLimit = item.StackLimit;
        if (OverCarryLimit(item, amount)) return false;
        int freeSpace = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            ItemStack slot = slots[i];
            if (IsCompatible(slot, item, qualityStars, fishSizeCm, fishWeightKg))
                freeSpace += Mathf.Max(0, stackLimit - slot.count);
        }

        for (int i = 0; i < slots.Count; i++)
            if (!IsValid(slots[i])) freeSpace += stackLimit;
        if (freeSpace < amount)
            return false;

        int remaining = amount;
        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            ItemStack slot = slots[i];
            if (!IsCompatible(slot, item, qualityStars, fishSizeCm, fishWeightKg) || slot.count >= stackLimit)
                continue;

            int added = Mathf.Min(remaining, stackLimit - slot.count);
            slot.count += added;
            remaining -= added;
        }

        for (int i = 0; i < slots.Count && remaining > 0; i++)
        {
            if (IsValid(slots[i])) continue;
            int added = Mathf.Min(remaining, stackLimit);
            slots[i] = new ItemStack { item = item, count = added, qualityStars = qualityStars, fishSizeCm = fishSizeCm, fishWeightKg = fishWeightKg };
            remaining -= added;
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    bool OverCarryLimit(ItemSO item, int amount) => item.CarryLimit != int.MaxValue && (long)GetCount(item) + amount > item.CarryLimit;

    /*------------- Kurangi / hapus item -------------*/
    /// <summary>Mengurangi jumlah item dari beberapa stack jika totalnya mencukupi.</summary>
    public bool Remove(ItemSO item, int amount = 1)
    {
        if (item == null || amount <= 0 || GetCount(item) < amount)
            return false;

        int remaining = amount;
        // Exact item first; then its kinds (e.g. a "Kayu" cost takes leftover generic wood before Kayu Birch/Oak/...).
        for (int pass = 0; pass < 2 && remaining > 0; pass++)
        for (int i = slots.Count - 1; i >= 0 && remaining > 0; i--)
        {
            ItemStack slot = slots[i];
            if (!IsValid(slot) || (pass == 0 ? slot.item != item : slot.item == item || !slot.item.Satisfies(item)))
                continue;

            int removed = Mathf.Min(remaining, slot.count);
            slot.count -= removed;
            remaining -= removed;
            if (slot.count <= 0)
                slots[i] = null;
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    /*------------- Ambil jumlah item tertentu -------------*/
    /// <summary>Menghitung total item pada seluruh slot bag dan hotbar.</summary>
    public int GetCount(ItemSO item)
    {
        int total = 0;
        for (int i = 0; i < slots.Count; i++)
            if (IsValid(slots[i]) && slots[i].item.Satisfies(item))
                total += slots[i].count;
        return total;
    }

    /// <summary>Mengambil slot berdasarkan index atau null jika di luar kapasitas.</summary>
    public ItemStack GetSlot(int index)
    {
        return index >= 0 && index < slots.Count ? slots[index] : null;
    }

    /// <summary>Mensimulasikan kapasitas stack tanpa mengubah inventory.</summary>
    public bool CanAdd(ItemSO item, int amount = 1, int qualityStars = 0, float fishSizeCm = 0f, float fishWeightKg = 0f)
    {
        if (item == null || amount <= 0)
            return false;

        NormalizeSlots();
        if (OverCarryLimit(item, amount)) return false;
        fishWeightKg = NormalizeFishWeight(item, fishSizeCm, fishWeightKg);
        int freeSpace = 0;
        for (int i = 0; i < slots.Count; i++)
            if (!IsValid(slots[i]))
                freeSpace += item.StackLimit;
            else if (IsCompatible(slots[i], item, qualityStars, fishSizeCm, fishWeightKg))
                freeSpace += Mathf.Max(0, item.StackLimit - slots[i].count);
        return freeSpace >= amount;
    }

    bool batchCommitInProgress;
    /// <summary>Commit all normal/mutation stacks once, or leave every slot untouched.</summary>
    public bool TryAddBatch(IReadOnlyList<ItemStack> incoming)
    {
        if(batchCommitInProgress||incoming==null||incoming.Count==0)return false;
        NormalizeSlots();
        var prepared=new List<ItemStack>(slots.Count);
        foreach(var s in slots)prepared.Add(!IsValid(s)?null:new ItemStack
        {item=s.item,count=s.count,qualityStars=s.qualityStars,fishSizeCm=s.fishSizeCm,fishWeightKg=s.fishWeightKg});
        foreach(var entry in incoming)
        {
            if(entry?.item==null||entry.count<=0)return false;
            int left=entry.count,quality=Mathf.Clamp(entry.qualityStars,0,5);
            float size=Mathf.Max(0,entry.fishSizeCm),weight=NormalizeFishWeight(entry.item,size,entry.fishWeightKg);
            for(int i=0;i<prepared.Count&&left>0;i++)
                if(IsCompatible(prepared[i],entry.item,quality,size,weight))
                {int n=Mathf.Min(left,Mathf.Max(0,entry.item.StackLimit-prepared[i].count));prepared[i].count+=n;left-=n;}
            for(int i=0;i<prepared.Count&&left>0;i++)
                if(prepared[i]==null)
                {int n=Mathf.Min(left,entry.item.StackLimit);prepared[i]=new ItemStack{item=entry.item,count=n,qualityStars=quality,fishSizeCm=size,fishWeightKg=weight};left-=n;}
            if(left>0)return false;
            if(entry.item.CarryLimit!=int.MaxValue)
            {
                int carried=0;
                foreach(var s in prepared)if(s?.item==entry.item)carried+=s.count;
                if(carried>entry.item.CarryLimit)return false;
            }
        }
        batchCommitInProgress=true;
        try{RestoreContents(BackpackLevel,prepared);return true;}
        finally{batchCommitInProgress=false;}
    }

    /// <summary>Menyortir area bag berdasarkan kategori tanpa mengubah slot hotbar.</summary>
    public void SortByCategory()
    {
        List<ItemStack> occupied = new();
        // Hotbar tidak ikut disortir agar tool/item aktif tidak berpindah tanpa
        // persetujuan player. Hanya grid tas utama yang dirapikan.
        for (int i = HotbarSlotCount; i < slots.Count; i++)
            if (IsValid(slots[i])) occupied.Add(slots[i]);

        occupied.Sort((a, b) =>
        {
            int category = a.item.category.CompareTo(b.item.category);
            return category != 0
                ? category
                : string.Compare(a.item.itemName, b.item.itemName, StringComparison.OrdinalIgnoreCase);
        });
        for (int i = HotbarSlotCount; i < slots.Count; i++)
            slots[i] = null;
        for (int i = 0; i < occupied.Count && HotbarSlotCount + i < slots.Count; i++)
            slots[HotbarSlotCount + i] = occupied[i];
        OnInventoryChanged?.Invoke();
    }

    /*------------- Kosongkan seluruh inventory -------------*/
    public void Clear()
    {
        slots.Clear();
        while (slots.Count < Capacity) slots.Add(null);
        OnInventoryChanged?.Invoke();
    }

    /// <summary>Mengatur level tas berdasarkan tabel bonus slot modular.</summary>
    public void SetBackpackLevel(int level)
    {
        backpackLevel = Mathf.Clamp(level, DebugMinBackpackLevel, MaxBackpackLevel);
        NormalizeSlots();
        OnInventoryChanged?.Invoke();
    }

    /// <summary>Menambah level backpack dan membangun ulang kapasitas grid jika belum maksimum.</summary>
    public bool TryUpgradeBackpack()
    {
        if (backpackLevel >= MaxBackpackLevel)
            return false;
        SetBackpackLevel(backpackLevel + 1);
        return true;
    }

    /// <summary>
    /// Mengurangi stack dari slot tertentu. Dipakai held-item agar item yang terlihat
    /// di hotbar sama dengan stack yang benar-benar di-drop atau di-place.
    /// </summary>
    public bool RemoveFromSlot(int slotIndex, int amount = 1)
    {
        NormalizeSlots();
        if (slotIndex < 0 || slotIndex >= slots.Count || amount <= 0)
            return false;

        ItemStack slot = slots[slotIndex];
        if (!IsValid(slot) || slot.count < amount)
            return false;

        slot.count -= amount;
        if (slot.count <= 0)
            slots[slotIndex] = null;

        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>Dipakai SaveManager untuk mengembalikan posisi slot persis.</summary>
    public bool TrySetSlot(int index, ItemSO item, int amount, int qualityStars = 0, float fishSizeCm = 0f, float fishWeightKg = 0f)
    {
        NormalizeSlots();
        if (index < 0 || index >= Capacity || item == null || amount <= 0 || IsValid(slots[index]))
            return false;
        slots[index] = new ItemStack
        {
            item = item,
            count = Mathf.Min(amount, item.StackLimit),
            qualityStars = Mathf.Clamp(qualityStars, 0, 5),
            fishSizeCm = Mathf.Max(0f, fishSizeCm),
            fishWeightKg = NormalizeFishWeight(item, fishSizeCm, fishWeightKg)
        };
        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>Menukar dua slot untuk drag-and-drop bag/hotbar.</summary>
    public bool SwapSlots(int first, int second)
    {
        NormalizeSlots();
        if (first < 0 || second < 0 || first >= Capacity || second >= Capacity || first == second)
            return false;
        (slots[first], slots[second]) = (slots[second], slots[first]);
        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>Moves a hotbar stack into the bag: first onto the same things, then to an empty place. Returns how many moved; the rest stays.</summary>
    public int StoreInBag(int hotbarIndex)
    {
        NormalizeSlots();
        if (hotbarIndex < 0 || hotbarIndex >= HotbarSlotCount || !IsValid(slots[hotbarIndex])) return 0;
        ItemStack held = slots[hotbarIndex];
        int before = held.count, limit = held.item.StackLimit;
        for (int i = HotbarSlotCount; i < slots.Count && held.count > 0; i++)
        {
            ItemStack slot = slots[i];
            if (!IsCompatible(slot, held.item, held.qualityStars, held.fishSizeCm, held.fishWeightKg) || slot.count >= limit) continue;
            int part = Mathf.Min(limit - slot.count, held.count);
            slot.count += part; held.count -= part;
        }
        int moved = before - held.count;
        if (held.count == 0) slots[hotbarIndex] = null;
        else for (int i = HotbarSlotCount; i < slots.Count; i++)
        {
            if (IsValid(slots[i])) continue;
            slots[i] = held; slots[hotbarIndex] = null; moved = before; break;
        }
        if (moved > 0) OnInventoryChanged?.Invoke();
        return moved;
    }

    void GrantStartingHotbarIfEmpty()
    {
        if (UsedSlots > 0 || startingHotbarItems == null) return;
        int count = Mathf.Min(Capacity, startingHotbarItems.Count);
        for (int i = 0; i < count; i++)
        {
            ItemSO item = startingHotbarItems[i];
            if (item != null) slots[i] = new ItemStack { item = item, count = 1 };
        }
    }

    void NormalizeSlots()
    {
        baseBagSlotCount = Mathf.Max(8, baseBagSlotCount);
        maximumBackpackLevel = Mathf.Max(0, maximumBackpackLevel);
        backpackLevel = Mathf.Clamp(backpackLevel, DebugMinBackpackLevel, MaxBackpackLevel);
        hotbarSlotCount = 8;
        capacity = Capacity;

        if (slots.Count > Capacity)
            slots.RemoveRange(Capacity, slots.Count - Capacity);
        while (slots.Count < Capacity)
            slots.Add(null);

        // Data scene/save lama mungkin menyimpan satu stack di atas batas baru.
        for (int i = 0; i < slots.Count; i++)
        {
            ItemStack slot = slots[i];
            if (!IsValid(slot))
            {
                // Seragamkan slot rusak/legacy menjadi kosong agar UI tidak menerima
                // ItemStack tanpa ItemSO.
                slots[i] = null;
                continue;
            }

            int limit = slot.item.StackLimit;
            if (slot.count <= limit)
                continue;

            int overflow = slot.count - limit;
            slot.count = limit;
            for (int empty = 0; empty < slots.Count && overflow > 0; empty++)
            {
                if (IsValid(slots[empty])) continue;
                int split = Mathf.Min(overflow, limit);
                slots[empty] = new ItemStack
                {
                    item = slot.item,
                    count = split,
                    qualityStars = slot.qualityStars,
                    fishSizeCm = slot.fishSizeCm,
                    fishWeightKg = slot.fishWeightKg
                };
                overflow -= split;
            }

            // Jangan menghilangkan data lama jika kapasitas belum cukup.
            if (overflow > 0)
                slot.count += overflow;
        }
    }

    int GetBackpackBonus(int level)
    {
        int safeLevel = Mathf.Clamp(level, 0, maximumBackpackLevel);
        if (backpackBonusSlots != null && safeLevel < backpackBonusSlots.Count)
            return Mathf.Max(0, backpackBonusSlots[safeLevel]);

        // Fallback menjaga asset lama tetap mempunyai kapasitas masuk akal jika
        // tabel bonus belum lengkap di Inspector.
        return safeLevel * BagColumnCount;
    }

    static bool IsValid(ItemStack slot) => slot != null && slot.item != null && slot.count > 0;

    static float NormalizeFishWeight(ItemSO item, float fishSizeCm, float fishWeightKg) =>
        item != null && item.category == ItemCategory.Fish && fishSizeCm > 0f
            ? fishWeightKg > 0f ? fishWeightKg : FishMeasurement.EstimateWeightKg(item, fishSizeCm)
            : 0f;

    static bool IsCompatible(ItemStack slot, ItemSO item, int qualityStars, float fishSizeCm, float fishWeightKg) =>
        IsValid(slot) && slot.item == item && slot.qualityStars == qualityStars &&
        Mathf.Abs(slot.fishSizeCm - fishSizeCm) < 0.01f && Mathf.Abs(slot.fishWeightKg - fishWeightKg) < 0.001f;
}

/*=========================================================
 *  STRUKTUR ITEM + JUMLAH
 *========================================================*/
[System.Serializable]
/// <summary>Pasangan item dan jumlah yang disimpan pada satu slot inventory.</summary>
public class ItemStack
{
    public ItemSO item;
    public int count;
    [Range(0, 5)] public int qualityStars;
    [Min(0f)] public float fishSizeCm;
    [Min(0f)] public float fishWeightKg;
    public string DisplayName => item == null ? string.Empty : item.itemName +
        (qualityStars > 0 ? (item.category == ItemCategory.AnimalProduct || item.isAnimalProduct)
            ? $" [{AnimalCareCatalog.QualityName(qualityStars)}]" : $" (kualitas {qualityStars})" : string.Empty) +
        (item.category == ItemCategory.Fish && fishSizeCm > 0f ? $" [{fishSizeCm:0.#} cm | {fishWeightKg:0.00} kg]" : string.Empty);
}
