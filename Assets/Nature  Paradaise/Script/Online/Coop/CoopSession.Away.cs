using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Visiting while the owner is not in the game: members of the same group walk through the farm as it was last saved, at
/// that hour. What they do for it waits on the server, and the owner's own game carries it out at the next start.
/// </summary>
public sealed partial class CoopSession
{
    [Serializable] sealed class Help { public string key, action; [NonSerialized] public string gift; }
    [Serializable] sealed class HelpRequest { public List<Help> items; }
    [Serializable] sealed class Helped { public long id; public string name, action; }
    [Serializable] sealed class HelpedList { public Helped[] items; }
    [Serializable] sealed class HelpedUntil { public long lastId; }

    /// <summary>Nobody leads this farm now, so its animals follow their own routine here.</summary>
    public static bool HostAway { get; private set; }
    /// <summary>The newest help this farm has had; saved with it, so the same help never counts twice.</summary>
    public static long HelpedUpTo;

    readonly List<Help> help = new();
    bool sendingHelp, fetchingHelp;
    float nextHelp;

    // ---------- Guest ----------

    async Task<string> EnterAway(string username)
    {
        string problem = await KeepOwnFarm();
        if (problem != null) return problem;
        var farm = await OnlineSession.SendBytes("GET", "/api/coop/away/" + Uri.EscapeDataString(username));
        if (!farm.Ok) return farm.Message;
        HostName = username;
        HostAway = true;
        Quarry.BeginVisit();
        return await PutWorld(farm.bytes, false);
    }

    void AwayUpdate(float now)
    {
        if (now >= nextHelp && help.Count > 0) { nextHelp = now + 3f; SendHelp(); }
        if (now < nextSave) return;
        nextSave = now + 90f;
        SaveManager.Instance?.SaveGame();
    }

    async void SendHelp() => await SendSomeHelp();

    /// <summary>True when something left the list, whether the server took it or refused it.</summary>
    async Task<bool> SendSomeHelp()
    {
        if (sendingHelp || help.Count == 0) return false;
        sendingHelp = true;
        try
        {
            // A gift goes alone: its answer decides whether the item is gone from the bag.
            var part = help[0].gift != null ? help.GetRange(0, 1) : help.TakeWhile(h => h.gift == null).Take(60).ToList();
            var sent = await OnlineSession.Send("POST", "/api/coop/away/" + Uri.EscapeDataString(HostName), new HelpRequest { items = part });
            if (this == null || !HostAway || sent.networkError || sent.status >= 500) return false; // tried again; the keys keep it from counting twice
            help.RemoveRange(0, part.Count);
            if (part[0].gift != null) GiftAnswered(part[0].gift, sent.Ok);
            if (!sent.Ok) Tell(sent.Message);
            return true;
        }
        finally { sendingHelp = false; }
    }

    async Task SendAllHelp()
    {
        float until = Time.realtimeSinceStartup + 10f;
        while (help.Count > 0 && Time.realtimeSinceStartup < until)
            if (!await SendSomeHelp()) await Task.Delay(300);
    }

    // ---------- Owner ----------

    async void FetchHelp()
    {
        if (fetchingHelp) return;
        fetchingHelp = true;
        try
        {
            var answer = await OnlineSession.Send("GET", "/api/coop/helped");
            var items = answer.Ok ? JsonUtility.FromJson<HelpedList>(answer.body).items : null;
            if (items == null || items.Length == 0) return;
            while (this != null && IsHost && !AtHome) await Task.Yield();
            if (this == null || !IsHost) return;
            var done = new Dictionary<string, (int water, int animals, int gifts)>();
            foreach (var item in items)
            {
                if (item.id <= HelpedUpTo) continue;
                HelpedUpTo = item.id;
                Wish wish;
                try { wish = JsonUtility.FromJson<Wish>(item.action); }
                catch (ArgumentException) { continue; }
                Fulfil(new Peer { name = item.name }, wish);
                done.TryGetValue(item.name, out var n);
                if (wish.v == "water") n.water++; else if (wish.v == "gift") n.gifts++; else n.animals++;
                done[item.name] = n;
            }
            foreach (var pair in done)
            {
                var what = new List<string>();
                if (pair.Value.water > 0) what.Add($"menyiram {pair.Value.water} petak");
                if (pair.Value.animals > 0) what.Add("merawat hewanmu");
                if (pair.Value.gifts > 0) what.Add("meninggalkan hadiah di kotak surat");
                GameplayInfoPanel.Notify($"{pair.Key} mampir saat kamu pergi: {string.Join(", ", what)}.", 7f);
            }
            // Forgotten by the server only once this farm is safely saved with it.
            if (SaveManager.Instance.SaveToSlot(CloudSaveStore.FarmSlot) && CloudSaveStore.Active != null && await CloudSaveStore.Active.Flush())
                await OnlineSession.Send("POST", "/api/coop/helped", new HelpedUntil { lastId = items[^1].id });
        }
        finally { fetchingHelp = false; }
    }
}
