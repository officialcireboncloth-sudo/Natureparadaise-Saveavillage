using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The wilderness and the ground of a visit: wild animals (<see cref="WildShare"/>), hits on them, their bites and what
/// they leave; trees, rocks and grass that the owner works on while someone is there.
/// </summary>
public sealed partial class CoopSession
{
    [Serializable] sealed class BiteNote { public float power, x, z; public int love; public string text, verb; }
    [Serializable] sealed class LootNote { public int meat, hide, fang; }
    [Serializable] sealed class GrassNote { public string terrain; public List<string> patches = new(); }

    readonly HashSet<WorldTree> workedTrees = new();
    readonly HashSet<WorldGatherable> workedRocks = new();
    readonly Dictionary<string, GrassNote> cutGrass = new();
    float nextWild, nextGround, wildSentAt;
    string wildSent;

    void ListenToGround(bool on)
    {
        WorldTree.Touched -= TreeTouched;
        WorldGatherable.Touched -= RockTouched;
        TerrainDetailGrassManager.Touched -= GrassTouched;
        if (!on) return;
        WorldTree.Touched += TreeTouched;
        WorldGatherable.Touched += RockTouched;
        TerrainDetailGrassManager.Touched += GrassTouched;
    }

    bool HasGuests => IsHost && peers.Count > 0;
    void TreeTouched(WorldTree tree) { if (HasGuests) workedTrees.Add(tree); }
    void RockTouched(WorldGatherable rock) { if (HasGuests) workedRocks.Add(rock); }
    void GrassTouched(string terrain, string patch)
    {
        if (!HasGuests) return;
        if (!cutGrass.TryGetValue(terrain, out var note)) cutGrass[terrain] = note = new GrassNote { terrain = terrain };
        note.patches.Add(patch);
    }

    void ForgetGround() { workedTrees.Clear(); workedRocks.Clear(); cutGrass.Clear(); wildSent = null; }

    // ---------- Owner ----------

    /// <summary>Guests who are outdoors, for the animals to notice.</summary>
    public static void GuestsOutside(List<CoopAvatar> into)
    {
        if (instance == null) return;
        foreach (var peer in instance.peers.Values) if (peer.body != null && peer.body.Outside) into.Add(peer.body);
    }

    void SendWild(float now)
    {
        if (now >= nextGround)
        {
            nextGround = now + .1f;
            foreach (var tree in workedTrees) if (tree != null) link.Send("*", "tree", JsonUtility.ToJson(tree.Capture()));
            foreach (var rock in workedRocks) if (rock != null) link.Send("*", "rock", JsonUtility.ToJson(rock.Capture()));
            foreach (var grass in cutGrass.Values) link.Send("*", "grass", JsonUtility.ToJson(grass));
            workedTrees.Clear(); workedRocks.Clear(); cutGrass.Clear();
        }
        if (now < nextWild || link.Busy) return;
        nextWild = now + .2f;
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        string text = WildShare.Report(player.transform);
        if (text == wildSent && now - wildSentAt < 1f) return;
        wildSent = text;
        wildSentAt = now;
        link.Send("*", "wild", text);
    }

    Peer PeerOf(CoopAvatar body)
    {
        foreach (var peer in peers.Values) if (peer.body == body) return peer;
        return null;
    }

    /// <summary>A wild animal got a guest.</summary>
    public static void Bite(CoopAvatar guest, float power, int love, Vector3 way, string text, string verb)
    {
        var peer = IsHost ? instance.PeerOf(guest) : null;
        if (peer != null) instance.link.Send(peer.id, "bite", JsonUtility.ToJson(new BiteNote { power = power, love = love, x = way.x, z = way.z, text = text, verb = verb }));
    }

    /// <summary>What a hunted animal leaves goes to the one who walks up to it.</summary>
    public static void GiveLoot(CoopAvatar guest, int meat, int hide, int fang)
    {
        var peer = IsHost ? instance.PeerOf(guest) : null;
        if (peer != null) instance.link.Send(peer.id, "loot", JsonUtility.ToJson(new LootNote { meat = meat, hide = hide, fang = fang }));
    }

    void HitBy(Peer guest, Wish wish)
    {
        if (guest.body == null || !int.TryParse(wish.id, out int id)) return;
        Quarry quarry = Quarry.All.Find(q => q.Id == id);
        // No weapon does more than this, and none reaches farther.
        if (quarry == null || quarry.Dead || quarry.Remote || !(wish.power > 0f) || (quarry.Root.position - guest.body.Feet.position).magnitude > 90f) return;
        var point = quarry.Centre + Vector3.ClampMagnitude(new Vector3(wish.px, wish.py, wish.pz), 3f);
        quarry.Hit(Mathf.Min(wish.power, 80f), guest.body.Feet.position, point, wish.head);
        Vector3 way = quarry.Root.position - guest.body.Feet.position;
        way.y = 0f;
        HuntSounds.Play(quarry.Dead ? HuntSounds.Kind.Down : HuntSounds.Kind.Hit, point, .5f);
        HuntEffects.Impact(point, way.normalized, .5f, wish.head, quarry.Dead);
        HuntEffects.Flash(quarry.Root);
    }

    // ---------- Guest ----------

    /// <summary>The guest's arrow, stone or spear met one of the owner's animals. point is told from the animal, which may have moved on there.</summary>
    public static void Struck(Quarry quarry, float power, Vector3 point, bool head)
    {
        if (!IsGuest || Working || HostAway) return;
        Vector3 from = point - quarry.Centre;
        instance.Do(new Wish { v = "hit", id = quarry.Id.ToString(), power = power, px = from.x, py = from.y, pz = from.z, head = head });
    }

    bool FromHostGround(string kind, string payload)
    {
        switch (kind)
        {
            case "wild": WildShare.Read(payload); return true;
            case "tree": WorldTree.Echo(JsonUtility.FromJson<TreeSaveData>(payload)); return true;
            case "rock": WorldGatherable.Echo(JsonUtility.FromJson<GatherableSaveData>(payload)); return true;
            case "grass":
                var grass = JsonUtility.FromJson<GrassNote>(payload);
                TerrainDetailGrassManager.Echo(grass.terrain, grass.patches);
                return true;
            case "bite":
                var bite = JsonUtility.FromJson<BiteNote>(payload);
                HostileWildlife.HurtPlayer(bite.power, bite.love, new Vector3(bite.x, 0f, bite.z), bite.text, bite.verb);
                return true;
            case "loot": TakeLoot(JsonUtility.FromJson<LootNote>(payload)); return true;
        }
        return false;
    }

    void TakeLoot(LootNote loot)
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        var bag = player != null ? player.GetComponent<Inventory>() : null;
        HuntingItems items = HuntingItems.Load();
        if (bag == null || items == null) return;
        void Take(ItemSO item, int count)
        {
            if (item == null || count <= 0) return;
            if (bag.CanAdd(item, count) && bag.Add(item, count)) GameplayInfoPanel.NotifyItem(bag, item, count);
            // A full bag: it waits on the ground in front of the guest.
            else WorldGatherable.SpawnLoosePickup(item, count, player.transform.position + player.transform.forward + Vector3.up * .4f);
        }
        Take(items.meat, loot.meat); Take(items.hide, loot.hide); Take(items.fang, loot.fang);
        HuntSounds.Play(HuntSounds.Kind.Collect, player.transform.position, .5f);
    }
}
