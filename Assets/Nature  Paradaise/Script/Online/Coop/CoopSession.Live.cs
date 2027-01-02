using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// What the owner puts down, builds, buys or takes away while someone is visiting. Each kind of thing is compared with
/// what guests already have a few times a second and only the difference is told; the farm itself (soil, crops, trees,
/// rocks, grass) has its own messages. Also the small life in the water.
/// </summary>
public sealed partial class CoopSession
{
    [Serializable] sealed class Gone { public string what, id; }
    [Serializable] sealed class Ponds { public List<FishPondSaveData> all; }
    [Serializable] sealed class Eggs { public List<EggIncubatorSaveData> all; }

    /// <summary>One kind of thing: its name in messages, how to list it as (id, what matters about it, everything about it), and what guests know.</summary>
    sealed class Part
    {
        public string kind;
        public Action<List<(string id, string sign, object data)>> list;
        public readonly Dictionary<string, string> known = new();
    }

    readonly List<(string id, string sign, object data)> found = new();
    readonly HashSet<string> present = new();
    readonly List<string> missing = new();
    Part[] parts;
    int nextPart;
    float nextLive, nextWater;
    bool guestsKnow;
    string waterSent;

    static string Spot(Vector3 p) => $"{p.x:0.0} {p.y:0.0} {p.z:0.0}";

    // The first two are looked at every other time: things put down and things lying about.
    Part[] Parts => parts ??= new[]
    {
        new Part { kind = "place", list = to => { foreach (var d in PlacedWorldItem.CaptureAll()) to.Add((d.id, $"{d.itemId} {d.amount} {Spot(d.position)} {d.eulerAngles.y:0}", d)); } },
        new Part { kind = "loose", list = to => { foreach (var d in WorldItemPickup.CaptureLoose()) to.Add((d.id, $"{d.itemId} {d.amount} {Spot(d.position)}", d)); } },
        new Part { kind = "site", list = to => { foreach (var d in PropertySite.CaptureAll()) to.Add((d.siteId, $"{d.buildingId} {d.state} {d.currentLevel} {d.pendingLevel} {d.completionDay} {d.unlocked} {Spot(d.placementPosition)} {d.placementRotation.eulerAngles.y:0}", d)); } },
        new Part { kind = "fixed", list = to => { foreach (var d in BuildingSite.CaptureAll()) to.Add((d.siteId, $"{d.buildingId} {d.state} {d.currentLevel} {d.pendingLevel} {d.completionDay} {d.unlocked}", d)); } },
        new Part { kind = "house", list = to => { var d = PlayerHouseController.Instance != null ? PlayerHouseController.Instance.Capture() : null; if (d != null) to.Add(("house", $"{d.state} {d.currentLevel} {d.pendingLevel} {d.completionDay} {d.refrigeratorLevel}", d)); } },
        new Part { kind = "beast", list = to => { foreach (var d in AnimalGrowthSystem.CaptureAll()) if (!string.IsNullOrEmpty(d.animalId)) to.Add((d.animalId, "", d)); } },
        new Part { kind = "dung", list = to => { var d = AnimalManureSystem.Capture(); var ids = new StringBuilder(); foreach (var one in d.drops) ids.Append(one.id); to.Add(("all", ids.ToString(), d)); } },
        new Part { kind = "pond", list = to => { var d = new Ponds { all = FishPondService.Capture() }; to.Add(("all", JsonUtility.ToJson(d), d)); } },
        new Part { kind = "egg", list = to => { var d = new Eggs { all = EggIncubator.CaptureAll() }; to.Add(("all", JsonUtility.ToJson(d), d)); } },
        new Part { kind = "shell", list = to => { foreach (var d in TerrainShellSpawner.CaptureAll()) to.Add((d.terrainId, $"{d.day} {d.collectedCells.Count}", d)); } },
    };

    // ---------- Owner ----------

    void SendLive(float now)
    {
        if (guestsKnow && now >= nextLive && !SaveManager.Instance.IsLoading && (SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsTransitioning))
        {
            nextLive = now + .2f;
            int turn = nextPart++, rest = Parts.Length - 2;
            Compare(Parts[turn % 2 == 0 ? turn / 2 % 2 : 2 + turn / 2 % rest], true);
        }
        if (now < nextWater || link.Busy) return;
        nextWater = now + .33f;
        if (player == null) return;
        WildShare.Gather(player.transform, false);
        var text = new StringBuilder();
        WaterLife.Report(text);
        FishSchools.Report(text);
        string water = text.ToString();
        if (water == waterSent && water.Length == 0) return;
        waterSent = water;
        link.Send("*", "water", water);
    }

    /// <summary>Called right before the whole farm is taken for someone: from here on, differences count from that farm.</summary>
    void CompareAll(bool tell)
    {
        foreach (var part in Parts) Compare(part, tell && guestsKnow);
        guestsKnow = true;
    }

    void ForgetLive()
    {
        guestsKnow = false;
        waterSent = null;
        if (parts != null) foreach (var part in parts) part.known.Clear();
    }

    void Compare(Part part, bool tell)
    {
        found.Clear(); present.Clear(); missing.Clear();
        part.list(found);
        foreach (var (id, sign, data) in found)
        {
            if (string.IsNullOrEmpty(id) || !present.Add(id)) continue;
            if (part.known.TryGetValue(id, out string had) && had == sign) continue;
            part.known[id] = sign;
            if (tell) link.Send("*", part.kind, JsonUtility.ToJson(data));
        }
        foreach (string id in part.known.Keys) if (!present.Contains(id)) missing.Add(id);
        foreach (string id in missing)
        {
            part.known.Remove(id);
            if (tell) link.Send("*", "gone", JsonUtility.ToJson(new Gone { what = part.kind, id = id }));
        }
        found.Clear();
    }

    // ---------- Guest ----------

    bool FromHostLive(string kind, string payload)
    {
        switch (kind)
        {
            case "water": ReadWater(payload); return true;
            case "place": Keep(PlacedWorldItem.Echo(JsonUtility.FromJson<PlacedItemSaveData>(payload))); return true;
            case "loose": Keep(WorldItemPickup.Echo(JsonUtility.FromJson<LoosePickupSaveData>(payload))); return true;
            case "site": PropertySite.RestoreThese(new List<PropertySiteSaveData> { JsonUtility.FromJson<PropertySiteSaveData>(payload) }); return true;
            case "fixed": BuildingSite.RestoreAll(new List<BuildingSiteSaveData> { JsonUtility.FromJson<BuildingSiteSaveData>(payload) }); return true;
            case "house": if (PlayerHouseController.Instance != null) PlayerHouseController.Instance.Restore(JsonUtility.FromJson<PlayerHouseSaveData>(payload)); return true;
            case "beast": AnimalGrowthSystem.EchoArrival(JsonUtility.FromJson<AnimalSaveData>(payload)); return true;
            case "dung": AnimalManureSystem.Restore(JsonUtility.FromJson<AnimalManureSaveData>(payload)); return true;
            case "pond": FishPondService.Restore(JsonUtility.FromJson<Ponds>(payload).all); return true;
            case "egg": EggIncubator.RestoreAll(JsonUtility.FromJson<Eggs>(payload).all); return true;
            case "shell": TerrainShellSpawner.Echo(JsonUtility.FromJson<TerrainShellSaveData>(payload)); return true;
            case "gone":
                var gone = JsonUtility.FromJson<Gone>(payload);
                switch (gone.what)
                {
                    case "place": PlacedWorldItem.EchoGone(gone.id); break;
                    case "loose": WorldItemPickup.EchoGone(gone.id); break;
                    case "beast": AnimalGrowthSystem.EchoGone(gone.id); break;
                    case "site": PropertySite.RestoreThese(new List<PropertySiteSaveData> { new() { siteId = gone.id, buildingId = "", unlocked = true } }); break;
                }
                return true;
        }
        return false;
    }

    /// <summary>The owner's things stay the owner's.</summary>
    void Keep(WorldItemPickup pickup) { if (pickup != null) hostsThings.Add(pickup.GetInstanceID()); }

    static void ReadWater(string payload)
    {
        if (!WildShare.Following) return;
        WaterLife.BeginRead();
        FishSchools.BeginRead();
        foreach (string line in payload.Split('\n'))
        {
            var part = line.Split('\t');
            if (part.Length < 3) continue;
            if (part[0] == "c") WaterLife.Follow(part);
            else if (part[0] == "f") FishSchools.Follow(part);
        }
        WaterLife.EndRead();
        FishSchools.EndRead();
    }

    /// <summary>A guest's fish or shell is gone for everyone there.</summary>
    public static void FishTaken(int spot, int index)
    {
        if (IsGuest && !Working && !HostAway) instance.Do(new Wish { v = "fish", x = spot, z = index });
    }

    public static void ShellTaken(string terrain, Vector2Int cell)
    {
        if (IsGuest && !Working && !HostAway) instance.Do(new Wish { v = "shell", id = terrain, x = cell.x, z = cell.y });
    }

    static void ShellTakenByGuest(Wish wish) => TerrainShellSpawner.Echo(new TerrainShellSaveData
        { terrainId = wish.id, day = TimeManager.Instance.day, collectedCells = new List<Vector2Int> { new(wish.x, wish.z) } });
}
