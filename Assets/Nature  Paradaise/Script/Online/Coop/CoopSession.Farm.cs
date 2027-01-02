using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>What is shared: soil and crops, animals, gifts; and what a guest may do on the host's farm.</summary>
public sealed partial class CoopSession
{
    sealed class HerdPlace { public Vector3 place; public float yaw; public bool inside; }
    sealed class Gift { public ItemSO item; public int count, quality; public float size, weight, until; }

    readonly Dictionary<string, HerdPlace> herd = new();
    readonly Dictionary<string, string> herdSent = new();
    readonly Dictionary<string, Gift> gifts = new();
    /// <summary>Things lying on the host's ground when the guest arrived; what the guest's own hunt drops later may be taken.</summary>
    readonly HashSet<int> hostsThings = new();

    // ---------- What guests may do ----------

    /// <summary>Hoeing, planting, fertilizing, harvesting: only on the own farm.</summary>
    public static bool MayFarm(bool tell = false)
    {
        if (!IsGuest || Working) return true;
        if (tell && Time.unscaledTime >= instance.nextRefusal)
        {
            instance.nextRefusal = Time.unscaledTime + 3f;
            Tell("Tamu tidak bisa berkebun di sini.");
        }
        return false;
    }

    /// <summary>
    /// The one gate for everything a player can press. A guest gets only what is listed here, so a new kind of chest,
    /// shop or machine is closed to guests until someone decides otherwise.
    /// </summary>
    public static bool Allows(Object owner)
    {
        if (!IsGuest) return true;
        if (Working) return false;
        return owner switch
        {
            FarmingTool or AnimalController or FishingSystem or HuntingWeapons or PlayerEatingSystem or WaterWell or PersonalAnimal or PlayerToolHotbar => true,
            WorldItemPickup pickup => !instance.hostsThings.Contains(pickup.GetInstanceID()),
            _ => false,
        };
    }

    void MarkHostsThings()
    {
        hostsThings.Clear();
        foreach (var pickup in WorldItemPickup.ActivePickups) if (pickup != null) hostsThings.Add(pickup.GetInstanceID());
    }

    // ---------- Fields ----------

    void TileTouched(FieldArea field, int x, int z) { if (IsHost && peers.Count > 0) touched[(field.FieldId, x, z)] = true; }

    void FlushTiles()
    {
        var byField = new Dictionary<string, Tiles>();
        int taken = 0;
        var done = new List<(string, int, int)>();
        foreach (var key in touched.Keys)
        {
            if (taken++ >= 120) break; // the rest follows in the next message
            done.Add(key);
            var tile = FieldArea.Find(key.Item1)?.CaptureTile(key.Item2, key.Item3);
            if (tile == null) continue;
            if (!byField.TryGetValue(key.Item1, out var list)) byField[key.Item1] = list = new Tiles { field = key.Item1 };
            list.tiles.Add(tile);
        }
        foreach (var key in done) touched.Remove(key);
        foreach (var list in byField.Values) link.Send("*", "tile", JsonUtility.ToJson(list));
    }

    /// <summary>A guest watered in the own view; the host does the same and answers with how the tile really is.</summary>
    public static void Watered(FieldArea field, int x, int z)
    {
        if (IsGuest && !Working && !instance.takingWorld) instance.Do(new Wish { v = "water", field = field.FieldId, x = x, z = z });
    }

    /// <summary>To the host's game, or kept by the server for an owner who is away.</summary>
    void Do(Wish wish)
    {
        if (HostAway) help.Add(new Help { key = System.Guid.NewGuid().ToString("N"), action = JsonUtility.ToJson(wish), gift = wish.v == "gift" ? wish.id : null });
        else link?.Send("host", "do", JsonUtility.ToJson(wish));
    }

    void Fulfil(Peer guest, Wish wish)
    {
        switch (wish.v)
        {
            case "water":
                // Not possible here: the guest's view was old, so it gets the true tile back.
                if (FieldArea.Find(wish.field)?.TryWater(wish.x, wish.z) == false) touched[(wish.field, wish.x, wish.z)] = true;
                return;
            case "pet": AnimalGrowthSystem.Find(wish.id)?.Pet(); return;
            case "talk": AnimalGrowthSystem.Find(wish.id)?.Interact(); return;
            case "gift": ReceiveGift(guest, wish); return;
            case "hit": HitBy(guest, wish); return;
            case "fish": FishSchools.TakenByGuest(wish.x, wish.z); return;
            case "shell": ShellTakenByGuest(wish); return;
        }
    }

    // ---------- Animals ----------

    /// <summary>Raised by the animal itself when someone brushed it or spent time with it.</summary>
    public static void AnimalCared(AnimalGrowthSystem animal, string how)
    {
        if (instance == null || Working && !IsHost) return;
        if (IsGuest) instance.Do(new Wish { v = how, id = animal.AnimalId });
        else if (IsHost && instance.link != null && instance.peers.Count > 0) instance.caredFor.Add(animal);
    }

    readonly HashSet<AnimalGrowthSystem> caredFor = new();

    void SendHerd()
    {
        foreach (var animal in caredFor) if (animal != null) link.Send("*", "animal", JsonUtility.ToJson(animal.Capture()));
        caredFor.Clear();
        var text = new StringBuilder();
        foreach (var routine in AnimalRoutine.Active)
        {
            if (routine == null || routine.Animal == null || !routine.isActiveAndEnabled) continue;
            Vector3 p = routine.transform.position;
            string line = string.Format(CultureInfo.InvariantCulture, "{0:0.00}\t{1:0.00}\t{2:0.00}\t{3:0}\t{4}", p.x, p.y, p.z, routine.transform.eulerAngles.y, routine.IsHoused ? 1 : 0);
            string id = routine.Animal.AnimalId;
            if (herdSent.TryGetValue(id, out string last) && last == line) continue;
            herdSent[id] = line;
            text.Append(id).Append('\t').Append(line).Append('\n');
        }
        if (text.Length > 0) link.Send("*", "herd", text.ToString());
    }

    void ReadHerd(string payload)
    {
        foreach (string line in payload.Split('\n'))
        {
            var part = line.Split('\t');
            if (part.Length < 6) continue;
            if (!herd.TryGetValue(part[0], out var place)) herd[part[0]] = place = new HerdPlace();
            place.place = new Vector3(Number(part[1]), Number(part[2]), Number(part[3]));
            place.yaw = Number(part[4]);
            place.inside = part[5] == "1";
        }
    }

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    public static bool TryGetHerdPlace(string id, out Vector3 place, out float yaw, out bool inside)
    {
        place = default; yaw = 0f; inside = false;
        if (instance == null || id == null || !instance.herd.TryGetValue(id, out var found)) return false;
        place = found.place; yaw = found.yaw; inside = found.inside;
        return true;
    }

    // ---------- Gifts ----------

    /// <summary>The item in the guest's hand goes into the host's mailbox. Returns what to tell the player when it cannot.</summary>
    public static string GiveHeldItem()
    {
        if (!IsGuest || Working) return "Hadiah hanya bisa diberikan saat berkunjung.";
        var bag = instance.player != null ? instance.player.GetComponent<Inventory>() : null;
        var hotbar = instance.player != null ? instance.player.GetComponent<InventoryHotbarUI>() : null;
        ItemStack held = hotbar != null ? hotbar.SelectedStack : null;
        if (bag == null || held?.item == null || held.count <= 0) return "Pegang dulu barang yang ingin kamu hadiahkan.";
        // A letter carries an item and its quality, not a fish's own length and weight.
        if (held.item.equippedTool != PlayerToolType.None && held.item.equippedTool != PlayerToolType.Seed) return "Alat tidak bisa dihadiahkan.";
        var gift = new Gift { item = held.item, count = held.count, quality = held.qualityStars, size = held.fishSizeCm, weight = held.fishWeightKg, until = Time.unscaledTime + 8f };
        if (!bag.RemoveFromSlot(hotbar.SelectedIndex, held.count)) return "Barang ini tidak bisa diambil dari tasmu.";
        string id = System.Guid.NewGuid().ToString("N");
        instance.gifts[id] = gift;
        instance.Do(new Wish { v = "gift", id = id, item = gift.item.Id, count = gift.count, quality = gift.quality });
        return null;
    }

    void ReceiveGift(Peer guest, Wish wish)
    {
        var item = ItemCatalog.Resolve(wish.item);
        bool ok = item != null && wish.count > 0 && wish.count <= 999;
        if (ok) MailService.SendCustom(guest.name, "Hadiah untukmu", $"Aku mampir ke kebunmu. Ini {item.itemName} dariku.", 0,
            new[] { new QuestItemReward { item = item, amount = wish.count, qualityStars = Mathf.Clamp(wish.quality, 0, 5) } });
        if (guest.id != null) link.Send(guest.id, "gift", JsonUtility.ToJson(new GiftReply { id = wish.id, ok = ok }));
    }

    void GiftAnswered(string id, bool ok)
    {
        if (!gifts.TryGetValue(id, out var gift)) return;
        gifts.Remove(id);
        if (ok) Tell($"{gift.item.itemName} ×{gift.count} dikirim ke kotak surat {HostName}.");
        else GiveBack(gift);
    }

    /// <summary>No answer from the host: the gift returns to the bag rather than vanish.</summary>
    void WatchGifts(float now)
    {
        if (gifts.Count == 0) return;
        foreach (var pair in new List<KeyValuePair<string, Gift>>(gifts))
            if (now >= pair.Value.until) { gifts.Remove(pair.Key); GiveBack(pair.Value); }
    }

    void RefundGifts()
    {
        foreach (var gift in gifts.Values) GiveBack(gift);
        gifts.Clear();
    }

    void GiveBack(Gift gift)
    {
        var bag = player != null ? player.GetComponent<Inventory>() : null;
        if (bag != null && bag.Add(gift.item, gift.count, gift.quality, gift.size, gift.weight)) Tell("Hadiah belum sampai, kembali ke tasmu.");
    }
}
