using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Visiting each other. Whoever is in the game is "home": friends knock and come in when the owner says yes, members of the
/// same group walk in, also when the owner is away (CoopSession.Away.cs). The owner's game (the host) decides everything
/// about the farm; guests see its state, help without being able to harm it, and tell the host what they did. A guest keeps the own bag, tools, energy and companions; the own farm is saved before leaving and is never
/// overwritten with someone else's: see <see cref="SaveManager.LoadVisit"/>.
/// </summary>
public sealed partial class CoopSession : MonoBehaviour
{
    public enum Role { None, Host, Guest }

    public sealed class Peer
    {
        public string id, name;
        public int avatar;
        public CoopAvatar body;
    }

    [Serializable] sealed class Who { public string id, name, host, hostName; public int avatar, hostAvatar; }
    [Serializable] sealed class Clock { public int day, hour, minute; }
    [Serializable] sealed class Tiles { public string field; public List<FieldTileSaveData> tiles = new(); }
    /// <summary>What a guest did or wants to do.</summary>
    [Serializable] sealed class Wish
    {
        public string v, field, id, item;
        public int x, z, count, quality;
        public float power, px, py, pz;
        public bool head;
    }
    [Serializable] sealed class GiftReply { public string id; public bool ok; }

    [Serializable] sealed class KnockReply { public string state; }

    static CoopSession instance;
    public static Role Now { get; private set; }
    public static bool IsGuest => Now == Role.Guest;
    public static bool IsHost => Now == Role.Host;
    /// <summary>Travelling or returning.</summary>
    public static bool Working { get; private set; }
    public static string HostName { get; private set; }
    /// <summary>Whose yes the player is waiting for; null when not at anyone's door.</summary>
    public static string WaitingFor { get; private set; }
    /// <summary>Who is at the own door, waiting for an answer.</summary>
    public static IReadOnlyList<Peer> Knocks => instance != null ? instance.knocks : Array.Empty<Peer>();
    public static IReadOnlyCollection<Peer> Peers => instance != null ? instance.peers.Values : Array.Empty<Peer>();
    /// <summary>Someone knocked, came or left, or the player did.</summary>
    public static event Action Changed;

    readonly Dictionary<string, Peer> peers = new();
    readonly List<string> early = new();
    readonly List<Peer> knocks = new();
    readonly Dictionary<(string, int, int), bool> touched = new();
    readonly HashSet<string> wantWorld = new();
    CoopLink link;
    PlayerController player;
    CoopPuppet puppet, mountPuppet;
    bool connecting, worldReady, worldTaken, takingWorld, givingWorld, leaving, worldChanged;
    int clockSent = -1, retries;
    float nextConnect;
    float nextMove, nextFlush, nextHerd, nextSave, morningAt, nextRefusal, nextBeat;
    string lastMove, hostId;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetDomain() { instance = null; Now = Role.None; Working = false; Changed = null; HostName = WaitingFor = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Kebun Bersama");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CoopSession>();
        go.AddComponent<CoopHud>();
    }

    void OnEnable()
    {
        FieldArea.TileTouched += TileTouched;
        ListenToGround(true);
        TimeManager.OnDay += NewDay;
        SceneManager.sceneLoaded += SceneLoaded;
    }

    void OnDisable()
    {
        FieldArea.TileTouched -= TileTouched;
        ListenToGround(false);
        TimeManager.OnDay -= NewDay;
        SceneManager.sceneLoaded -= SceneLoaded;
        link?.Close();
    }

    // Back at the title screen: the game world is gone, so there is nothing to load or save here.
    void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        WaitingFor = null;
        nextConnect = retries = 0;
        if (Now != Role.None) End();
    }

    static void Tell(string message) => GameplayInfoPanel.Notify(message, 4f);

    // ---------- Owner ----------

    static bool AtHome => instance != null && OnlineSession.IsSignedIn && SaveStorage.IsCloud && !Working &&
        SaveManager.Instance != null && !SaveManager.Instance.IsLoading && TimeManager.Instance != null;

    /// <summary>In the game and signed in means: at home, so friends can knock. Kept up quietly; without it one simply plays alone.</summary>
    async void ComeHome()
    {
        connecting = true;
        var opened = await CoopLink.Open("/api/coop/host");
        connecting = false;
        if (this == null || opened == null || !AtHome || Now != Role.None)
        {
            opened?.Close();
            nextConnect = Time.unscaledTime + Mathf.Min(120f, 5f * (1 << Mathf.Min(retries++, 5)));
            return;
        }
        link = opened;
        Now = Role.Host;
        clockSent = -1; morningAt = 0f; touched.Clear(); wantWorld.Clear(); herdSent.Clear();
        FetchHelp();
    }

    /// <summary>The owner's answer to someone at the door.</summary>
    public static void Answer(Peer asking, bool yes)
    {
        if (!IsHost || !instance.knocks.Remove(asking)) return;
        instance.link.Send("*", yes ? "let" : "deny", asking.id);
        Changed?.Invoke();
    }

    public static void SendHome(Peer guest) { if (IsHost) instance.link.Send("*", "kick", guest.id); }

    void NewDay()
    {
        // Everything changes overnight: crops, animals, shops, weather. The whole farm goes out anew once it has settled.
        if (IsHost) { touched.Clear(); ForgetGround(); morningAt = Time.unscaledTime + 1.5f; }
    }

    /// <summary>Called by SaveManager when a load has finished.</summary>
    public static void WorldLoaded()
    {
        if (instance == null) return;
        if (IsHost) { instance.touched.Clear(); instance.morningAt = Time.unscaledTime + 1f; }
        instance.worldChanged = true;
    }

    async void GiveWorld()
    {
        if (givingWorld) return;
        string json = SaveManager.Instance != null ? SaveManager.Instance.CaptureForGuests() : null;
        if (json == null) return; // loading or travelling: asked again next frame
        givingWorld = true;
        var to = wantWorld.ToArray();
        CompareAll(peers.Count > to.Length);
        wantWorld.Clear();
        var through = link;
        try
        {
            byte[] packed = await Task.Run(() => Pack(json));
            var sent = await OnlineSession.SendBytes("PUT", "/api/coop/world", packed);
            if (this == null || link != through) return;
            if (!sent.Ok) { Debug.LogWarning("[COOP] Kebun tidak terkirim: " + sent.Message); foreach (var id in to) wantWorld.Add(id); await Task.Delay(1500); return; }
            Debug.Log($"[COOP] Kebun dikirim: {json.Length / 1024} KB, dipadatkan {packed.Length / 1024} KB.");
            foreach (string id in to) through.Send(id, "world", "");
            clockSent = -1;
            herdSent.Clear();
        }
        finally { givingWorld = false; }
    }

    static byte[] Pack(string text)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, System.IO.Compression.CompressionLevel.Fastest)) { var raw = Encoding.UTF8.GetBytes(text); gzip.Write(raw, 0, raw.Length); }
        return packed.ToArray();
    }

    static string Unpack(byte[] packed)
    {
        using var gzip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    // ---------- Guest ----------

    /// <summary>Goes to someone's door and, when let in, visits. Null when the visit began or was called off; otherwise why not.</summary>
    public static async Task<string> Visit(string username)
    {
        if (IsGuest || Working || WaitingFor != null) return "Kamu sedang berkunjung.";
        if (!AtHome) return "Masuk ke akunmu dan tunggu kebunmu selesai dimuat.";
        if (Peers.Count > 0) return "Masih ada tamu di kebunmu.";
        WaitingFor = username; Changed?.Invoke();
        string state = null, problem = null;
        float until = Time.realtimeSinceStartup + 45f;
        while (state is null or "waiting")
        {
            var door = await OnlineSession.Send("POST", "/api/coop/knock/" + Uri.EscapeDataString(username));
            if (instance == null || WaitingFor != username) return null; // called off
            if (!door.Ok) { problem = door.Message; break; }
            state = JsonUtility.FromJson<KnockReply>(door.body).state;
            if (state == "waiting" && Time.realtimeSinceStartup > until) { problem = username + " belum menjawab. Coba lagi nanti."; break; }
        }
        WaitingFor = null;
        if (problem == null && !AtHome) problem = "Tunggu sampai kebunmu selesai dimuat.";
        if (problem == null && Peers.Count > 0) problem = "Masih ada tamu di kebunmu.";
        if (problem != null) { Changed?.Invoke(); return problem; }

        instance.End();
        Working = true; Changed?.Invoke();
        LoadingScreen.Show(instance);
        try
        {
            problem = state == "away" ? await instance.EnterAway(username) : await instance.Enter(username);
            if (problem != null)
            {
                bool changed = instance.worldTaken;
                instance.End();
                // Half a visit: the own farm was saved before it began, so it can simply be loaded again.
                if (changed) SaveManager.Instance?.LoadFromSlot(CloudSaveStore.FarmSlot);
            }
            return problem;
        }
        finally
        {
            Working = false;
            if (instance != null) LoadingScreen.Hide(instance);
            Changed?.Invoke();
        }
    }

    public static void StopWaiting() { WaitingFor = null; Changed?.Invoke(); }

    /// <summary>The own farm must be safe on the server before the world around the player is replaced.</summary>
    static async Task<string> KeepOwnFarm() =>
        SaveManager.Instance.SaveToSlot(CloudSaveStore.FarmSlot) && CloudSaveStore.Active != null && await CloudSaveStore.Active.Flush()
            ? null : "Kebunmu belum tersimpan, jadi kunjungan ditunda. Coba lagi sebentar lagi.";

    async Task<string> Enter(string username)
    {
        string problem = await KeepOwnFarm();
        if (problem != null) return problem;
        link = await CoopLink.Open("/api/coop/visit/" + Uri.EscapeDataString(username));
        if (link == null) return "Tidak bisa masuk ke kebun ini sekarang.";
        worldReady = false; early.Clear();
        link.Send("host", "ready", "");
        return await TakeWorld(false);
    }

    /// <summary>Waits for the host's farm and puts it around the player. Messages that arrive meanwhile are kept and applied after it.</summary>
    async Task<string> TakeWorld(bool stay)
    {
        takingWorld = true;
        try
        {
            float until = Time.realtimeSinceStartup + 40f;
            while (!worldReady)
            {
                if (this == null || link == null || link.Closed) return Farewell(link?.Reason);
                if (Time.realtimeSinceStartup > until) return "Pemilik kebun tidak menjawab. Coba lagi nanti.";
                await Task.Yield();
            }
            worldReady = false;
            var farm = await OnlineSession.SendBytes("GET", "/api/coop/world/" + hostId);
            if (!farm.Ok) return farm.Message;
            return await PutWorld(farm.bytes, stay);
        }
        finally { takingWorld = false; }
    }

    async Task<string> PutWorld(byte[] packed, bool stay)
    {
            string json = await Task.Run(() => Unpack(packed));
            var saves = SaveManager.Instance;
            while (saves != null && (saves.IsLoading || SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)) await Task.Yield();
            if (saves == null) return "Permainan ditutup.";
            Now = Role.Guest;
            TimeManager.Instance.SetFollowing(true);
            worldChanged = false;
            if (!saves.LoadVisit(json, stay)) return "Kebun ini tidak bisa dibuka di versi permainanmu.";
            worldTaken = true;
            while (saves != null && saves.IsLoading) await Task.Yield();
            if (!worldChanged) return "Kebun ini gagal dimuat.";
            if (!stay) SaveManager.PlaceAtHouse();
            MarkHostsThings();
            nextSave = Time.unscaledTime + 90f;
            return null;
    }

    static string Farewell(string reason) => reason switch
    {
        "kicked" => "Pemilik kebun memintamu pulang.",
        "closed" => "Pemilik kebun keluar dari permainan.",
        "full" => "Kebun ini sudah penuh.",
        "replaced" => "Akunmu masuk ke kebun ini dari perangkat lain.",
        _ => "Sambungan ke kebun terputus.",
    };

    public static void GoHome() { if (IsGuest) instance.Return(null); }

    /// <summary>Saves what the guest carries into the own farm, then loads that farm again.</summary>
    async void Return(string message)
    {
        if (leaving) return;
        leaving = Working = true;
        Changed?.Invoke();
        LoadingScreen.Show(this);
        try
        {
            var saves = SaveManager.Instance;
            while (saves != null && (saves.IsLoading || takingWorld || SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsTransitioning)) await Task.Yield();
            if (HostAway) await SendAllHelp();
            RefundGifts();
            bool saved = saves != null && saves.SaveToSlot(CloudSaveStore.FarmSlot);
            if (!saved) Debug.LogWarning("[COOP] Isi tas dari kunjungan tidak tersimpan.");
            End();
            if (saves == null) return;
            saves.LoadFromSlot(CloudSaveStore.FarmSlot);
            while (saves != null && saves.IsLoading) await Task.Yield();
            Tell(message ?? "Kamu kembali ke kebunmu.");
        }
        finally
        {
            leaving = Working = false;
            if (this != null) LoadingScreen.Hide(this);
            Changed?.Invoke();
        }
    }

    /// <summary>Leaves the shared farm without touching the world.</summary>
    void End()
    {
        link?.Close();
        link = null;
        Now = Role.None;
        HostName = hostId = null;
        TimeManager.Instance?.SetFollowing(false);
        foreach (var peer in peers.Values) if (peer.body != null) Destroy(peer.body.gameObject);
        peers.Clear(); early.Clear(); touched.Clear(); wantWorld.Clear(); herd.Clear(); herdSent.Clear(); hostsThings.Clear(); ForgetGround(); ForgetLive();
        knocks.Clear(); help.Clear();
        worldReady = worldTaken = HostAway = false; lastMove = null; retries = 0;
        nextConnect = Time.unscaledTime + 1f;
        Changed?.Invoke();
    }

    // ---------- Every frame ----------

    void Update()
    {
        if (link == null)
        {
            if (HostAway && IsGuest && !Working) AwayUpdate(Time.unscaledTime);
            else if (Now == Role.None && !connecting && Time.unscaledTime >= nextConnect && AtHome) ComeHome();
            return;
        }
        while (link != null && link.TryRead(out string message)) Receive(message);
        if (link == null) return;
        if (link.Closed) { Lost(); return; }
        if (Now == Role.None || Working && !IsHost) return;
        float now = Time.unscaledTime;
        if (now >= nextMove) { nextMove = now + .1f; SendMove(now); }
        if (IsHost) HostUpdate(now); else GuestUpdate(now);
    }

    void HostUpdate(float now)
    {
        if (morningAt > 0f && now >= morningAt)
        {
            morningAt = 0f;
            foreach (string id in peers.Keys) wantWorld.Add(id);
        }
        if (wantWorld.Count > 0) GiveWorld();
        if (peers.Count == 0) { touched.Clear(); if (guestsKnow) ForgetLive(); return; }
        var clock = TimeManager.Instance;
        if (clock != null && clockSent != clock.day * 1440 + clock.hour * 60 + clock.minute)
        {
            clockSent = clock.day * 1440 + clock.hour * 60 + clock.minute;
            link.Send("*", "clock", JsonUtility.ToJson(new Clock { day = clock.day, hour = clock.hour, minute = clock.minute }));
        }
        if (touched.Count > 0 && now >= nextFlush) { nextFlush = now + .12f; FlushTiles(); }
        if (now >= nextHerd) { nextHerd = now + .3f; SendHerd(); }
        SendWild(now);
        SendLive(now);
    }

    void GuestUpdate(float now)
    {
        WatchGifts(now);
        if (worldReady && !takingWorld) NextMorning();
        if (now >= nextSave && !takingWorld)
        {
            nextSave = now + 90f;
            SaveManager.Instance?.SaveGame();
        }
    }

    async void NextMorning()
    {
        string failed = await TakeWorld(true);
        if (this == null || !IsGuest) return;
        if (failed != null) { Return(failed); return; }
        player?.GetComponent<PlayerStatusSystem>()?.RestoreAfterSleep();
        ApplyEarly();
        Tell($"Pagi baru di kebun {HostName}.");
    }

    void Lost()
    {
        string reason = link.Reason;
        if (Working) return; // Enter() is waiting on this very link and reports it
        if (IsGuest) { Return(Farewell(reason)); return; }
        End();
        // Another device plays this account now; anything else is a hiccup and is tried again.
        if (reason == "replaced") nextConnect = float.MaxValue;
        else nextConnect = Time.unscaledTime + 3f;
    }

    // ---------- Messages ----------

    void Receive(string text)
    {
        int a = text.IndexOf('|'), b = a < 0 ? -1 : text.IndexOf('|', a + 1);
        if (b < 0) return;
        string from = text.Substring(0, a), kind = text.Substring(a + 1, b - a - 1), payload = text.Substring(b + 1);
        try
        {
            if (from == "server") FromServer(kind, payload);
            else if (kind == "mv") { if (peers.TryGetValue(from, out var peer) && (IsHost || IsGuest && !takingWorld)) Move(peer, payload); }
            else if (IsHost) FromGuest(from, kind, payload);
            else if (from == hostId)
            {
                if (kind == "world") { worldReady = true; return; }
                // Until the farm stands, changes wait; they are states, not steps, so repeating one the farm already has is harmless.
                // Where the wild animals are is told anew five times a second.
                if (worldReady || takingWorld || !IsGuest || Working) { if (kind is not ("wild" or "water")) early.Add(text); }
                else FromHost(kind, payload);
            }
        }
        catch (Exception e) when (e is ArgumentException or FormatException or IndexOutOfRangeException)
        {
            Debug.LogWarning($"[COOP] Pesan '{kind}' tidak terbaca: {e.Message}");
        }
    }

    void ApplyEarly()
    {
        var waiting = early.ToArray();
        early.Clear();
        foreach (string text in waiting) Receive(text);
    }

    void FromServer(string kind, string payload)
    {
        var who = JsonUtility.FromJson<Who>(payload);
        switch (kind)
        {
            case "open":
                retries = 0;
                if (string.IsNullOrEmpty(who.host)) break;
                hostId = who.host; HostName = who.hostName;
                Meet(who.host, who.hostName, who.hostAvatar);
                break;
            case "join":
                Meet(who.id, who.name, who.avatar);
                if (IsHost) Tell($"{who.name} datang ke kebunmu.");
                break;
            case "knock":
                if (knocks.Exists(k => k.id == who.id)) break;
                knocks.Add(new Peer { id = who.id, name = who.name, avatar = who.avatar });
                break;
            case "unknock": knocks.RemoveAll(k => k.id == who.id); break;
            case "helped": FetchHelp(); break;
            case "left":
                if (peers.TryGetValue(who.id, out var gone))
                {
                    if (gone.body != null) Destroy(gone.body.gameObject);
                    peers.Remove(who.id);
                    wantWorld.Remove(who.id);
                    Tell($"{who.name} pulang.");
                }
                break;
        }
        Changed?.Invoke();
    }

    void Meet(string id, string name, int avatar)
    {
        if (!peers.TryGetValue(id, out var peer)) peers[id] = peer = new Peer { id = id };
        peer.name = name; peer.avatar = avatar;
        lastMove = null; // the newcomer has to hear where this player stands
    }

    void FromHost(string kind, string payload)
    {
        if (FromHostGround(kind, payload) || FromHostLive(kind, payload)) return;
        switch (kind)
        {
            case "clock":
                var clock = JsonUtility.FromJson<Clock>(payload);
                TimeManager.Instance?.FollowClock(clock.hour, clock.minute);
                break;
            case "tile":
                var tiles = JsonUtility.FromJson<Tiles>(payload);
                var field = FieldArea.Find(tiles.field);
                if (field != null) foreach (var tile in tiles.tiles) field.ApplyTile(tile);
                break;
            case "herd": ReadHerd(payload); break;
            case "animal":
                var data = JsonUtility.FromJson<AnimalSaveData>(payload);
                AnimalGrowthSystem.Find(data.animalId)?.Restore(data);
                break;
            case "gift":
                var reply = JsonUtility.FromJson<GiftReply>(payload);
                GiftAnswered(reply.id, reply.ok);
                break;
        }
    }

    void FromGuest(string from, string kind, string payload)
    {
        if (!peers.TryGetValue(from, out var peer)) return;
        if (kind == "ready") { wantWorld.Add(from); return; }
        if (kind == "do") Fulfil(peer, JsonUtility.FromJson<Wish>(payload));
    }

    /// <summary>The visit is ready to be walked in: everything that came in during loading is applied now.</summary>
    void LateUpdate()
    {
        if (IsGuest && !Working && !takingWorld && !worldReady && early.Count > 0) ApplyEarly();
    }
}
