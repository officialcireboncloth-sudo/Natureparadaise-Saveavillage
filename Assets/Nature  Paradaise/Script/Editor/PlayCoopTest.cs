using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

// "request-tescoop" in Temp/WaterPreview, one line: server|name|password|friend|friend who refuses|member of the same group. Enters Play mode with a test account
// on a local test server (never the player's own: address and remembered login are put back afterwards) and plays with
// the other player, run by a script outside Unity: as owner, as guest, and on the farm of someone who is away. Report: tescoop.txt (DONE at the end).
[InitializeOnLoad]
internal static partial class PlayCoopTest
{
    const string Key = "PlayCoopTest.On", What = "PlayCoopTest.What", Login = "PlayCoopTest.Login";
    const string RememberPref = "NatureParadise.RefreshToken";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static IEnumerator script;
    static float waitUntil;
    static int errors;

    static PlayCoopTest()
    {
        EditorApplication.update += Update;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredEditMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            string login = SessionState.GetString(Login, "");
            if (login != "") { PlayerPrefs.SetString(RememberPref, login); PlayerPrefs.Save(); }
        };
    }

    static void Say(string text) => File.AppendAllText(Path.Combine(Folder, "tescoop.txt"), text + "\n");
    static void Photo(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"coop_{name}.png"));
    static void Check(string what, bool ok) => Say((ok ? "LULUS " : "GAGAL ") + what);

    static void Update()
    {
        string request = Path.Combine(Folder, "request-tescoop");
        if (!EditorApplication.isPlaying)
        {
            if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            string text;
            try { text = File.ReadAllText(request).Trim(); }
            catch (IOException) { return; }
            SessionState.SetString(What, text);
            File.Delete(request);
            File.WriteAllText(Path.Combine(Folder, "tescoop.txt"), "");
            SessionState.SetString(Login, PlayerPrefs.GetString(RememberPref, ""));
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
            return;
        }
        if (!SessionState.GetBool(Key, false)) return;
        if (script == null)
        {
            script = Run(SessionState.GetString(What, "").Split('|'));
            Application.logMessageReceived += (text, stack, type) =>
            {
                if (type is LogType.Exception or LogType.Error && errors++ < 12) Say($"LOG {type}: {text}\n{string.Join("\n", stack.Split('\n').Take(4))}");
            };
        }
        if (Time.realtimeSinceStartup < waitUntil) return;
        try
        {
            if (!script.MoveNext()) { Finish(); return; }
        }
        catch (Exception e) { Say("GAGAL " + e); Finish(); return; }
        waitUntil = Time.realtimeSinceStartup + (script.Current is float f ? f : 0f);
    }

    static void Finish()
    {
        Say("DONE");
        script = null;
        EditorApplication.ExitPlaymode();
    }

    static IEnumerator Until(Func<bool> ready, float seconds, string what)
    {
        float end = Time.realtimeSinceStartup + seconds;
        while (!ready() && Time.realtimeSinceStartup < end) yield return .1f;
        Check(what, ready());
    }

    static string Bag(Inventory bag) => string.Join(",", bag.slots.Select(s => s?.item == null ? "-" : s.item.Id + "x" + s.count));

    static bool Tile(FieldArea area, int x, int z, out FieldTileSaveData tile) => (tile = area.CaptureTile(x, z)) != null;

    static bool FreeTile(out FieldArea field, out int x, out int z, Func<FieldTileSaveData, bool> fits)
    {
        foreach (var area in FieldArea.ActiveAreas)
            for (int i = 0; i < 40; i++)
                for (int j = 0; j < 40; j++)
                    if (Tile(area, i, j, out var tile) && fits(tile)) { field = area; x = i; z = j; return true; }
        field = null; x = z = 0;
        return false;
    }

    static IEnumerator Run(string[] how)
    {
        PlayerController player = null;
        while ((player = UnityEngine.Object.FindFirstObjectByType<PlayerController>()) == null || SaveManager.Instance == null || TimeManager.Instance == null) yield return .3f;
        yield return 4f;
        typeof(OnlineConfig).GetField("baseUrl", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, how[0]);
        Task<ApiResponse> call = OnlineSession.Login(how[1], how[2], false);
        while (!call.IsCompleted) yield return .1f;
        Check("masuk akun uji: " + call.Result.Message, call.Result.Ok);
        PlayerPrefs.SetString(RememberPref, SessionState.GetString(Login, ""));
        call = CloudSaveStore.Download();
        while (!call.IsCompleted) yield return .1f;
        var bag = player.GetComponent<Inventory>();
        var clock = TimeManager.Instance;
        for (var e = Until(() => !SaveManager.Instance.IsLoading && !SceneTransitionManager.Instance.IsTransitioning, 20f, "dunia siap"); e.MoveNext();) yield return e.Current;
        if (SceneTransitionManager.Instance.IsInsideInterior) { SceneTransitionManager.Instance.FastTravelToWorld(new Vector3(20f, 80f, 860f), Quaternion.identity); yield return 5f; }

        if (how.Length > 6 && how[6] == "langsung") { for (var e = RunLive(how, player); e.MoveNext();) yield return e.Current; yield break; }
        if (how.Length > 6 && how[6] == "liar") { for (var e = RunWild(how, player); e.MoveNext();) yield return e.Current; yield break; }

        // ----- At home -----
        for (var e = Until(() => CoopSession.IsHost, 15f, "ada di rumah tanpa menekan apa pun"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => MailService.Capture().entries.Any(m => m.subject == "Hadiah untukmu"), 15f, "hadiah saat pemilik offline masuk kotak surat"); e.MoveNext();) yield return e.Current;
        FreeTile(out var field, out int x, out int z, t => t.state == TileState.Empty);
        field.TryHoe(x, z);
        var at = field.GridToWorld(x, z);
        SceneTransitionManager.Instance.FastTravelToWorld(at + new Vector3(0f, .1f, -1.5f), Quaternion.identity);
        yield return 4f;
        FreeTile(out var other, out int ox, out int oz, t => t.state == TileState.Empty);
        Say("BARANG " + bag.slots.First(s => s?.item != null).item.Id);
        Say($"PETAK {field.FieldId} {x} {z} {at.x:0.00} {at.y:0.00} {at.z:0.00}");
        Say($"LARANG {other.FieldId} {ox} {oz}");
        for (var e = Until(() => CoopSession.Knocks.Count == 1, 20f, "teman pertama mengetuk"); e.MoveNext();) yield return e.Current;
        yield return .5f; Photo("ketuk"); yield return .5f;
        CoopSession.Answer(CoopSession.Knocks[0], false);
        Check("ditolak: tidak masuk", CoopSession.Peers.Count == 0 && CoopSession.Knocks.Count == 0);
        Say("DITOLAK");
        for (var e = Until(() => CoopSession.Knocks.Count == 1, 20f, "teman kedua mengetuk"); e.MoveNext();) yield return e.Current;
        CoopSession.Answer(CoopSession.Knocks[0], true);
        for (var e = Until(() => CoopSession.Peers.Count == 1 && CoopSession.Peers.First().body != null, 25f, "diizinkan: tamu masuk dan terlihat"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => Tile(field, x, z, out var t) && (t.waterSourcesToday & CropWaterSource.WateringCan) != 0, 15f, "tamu menyiram petak"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => MailService.Capture().entries.Count(m => m.subject == "Hadiah untukmu") == 2, 15f, "hadiah tamu masuk kotak surat"); e.MoveNext();) yield return e.Current;
        yield return 1.5f;
        Check("tamu tidak bisa mencangkul", Tile(other, ox, oz, out var kept) && kept.state == TileState.Empty);
        if (ConnectDock.OpenSocial == null)
        {
            var dock = new GameObject("Dok Uji");
            dock.AddComponent<ConnectDock>();
            ConnectSocialUI.Attach(dock);
            yield return .3f;
        }
        ConnectDock.OpenSocial(ConnectDock.Page.Teman);
        yield return 2.5f; Photo("teman"); yield return .5f;
        ConnectDock.CloseSocial();
        CoopSession.SendHome(CoopSession.Peers.First());
        for (var e = Until(() => CoopSession.Peers.Count == 0, 10f, "tamu diminta pulang"); e.MoveNext();) yield return e.Current;

        // ----- Visiting a friend -----
        Say("GILIRAN");
        for (var e = Until(() => File.Exists(Path.Combine(Folder, "coop-tuan-siap")), 40f, "teman ada di rumahnya"); e.MoveNext();) yield return e.Current;
        int ownDay = clock.day;
        string ownBag = Bag(bag);
        Vector3 ownPlace = player.transform.position;
        Task<string> doing = CoopSession.Visit(how[4]);
        while (!doing.IsCompleted) yield return .1f;
        Check("ditolak teman: " + doing.Result, doing.Result != null && CoopSession.Now != CoopSession.Role.Guest && Bag(bag) == ownBag);
        ConnectDock.OpenSocial(ConnectDock.Page.Teman);
        yield return 2.5f; Photo("kunjungi"); yield return .5f;
        var press = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None)
            .FirstOrDefault(b => b.name == "Visit" && b.transform.parent.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == how[3]));
        Check("tombol Kunjungi ada", press != null);
        if (press == null) yield break;
        press.onClick.Invoke();
        yield return 1f; Photo("menunggu"); yield return .3f;
        for (var e = Until(() => CoopSession.IsGuest && !CoopSession.Working && !CoopSession.HostAway, 40f, "Kunjungi ditekan, diizinkan, masuk"); e.MoveNext();) yield return e.Current;
        if (!CoopSession.IsGuest) yield break;
        PlayerSpawnPoint.TryGet("player-house-exit", out var door);
        yield return 1f;
        Check($"muncul di depan rumah ({Vector3.Distance(player.transform.position, door.transform.position):0.0} m)", Vector3.Distance(player.transform.position, door.transform.position) < 3f);
        Check("hari tuan rumah tampil, tas tetap milik tamu", clock.day == 12 && Bag(bag) == ownBag);
        for (var e = Until(() => clock.hour == 15 && clock.minute == 20, 15f, "jam mengikuti tuan rumah"); e.MoveNext();) yield return e.Current;
        Photo("tamu"); yield return .3f;
        var spot = FieldArea.Find(field.FieldId);
        Check("menyiram diterima", spot.TryWater(x, z));
        FreeTile(out var free, out int fx, out int fz, t => t.state == TileState.Empty);
        Check("tidak bisa mencangkul, memanen, menanam", !free.TryHoe(fx, fz) && !CoopSession.MayFarm());
        Say("PAGI");
        for (var e = Until(() => clock.day == 13 && !SaveManager.Instance.IsLoading, 40f, "pagi baru dari tuan rumah"); e.MoveNext();) yield return e.Current;
        yield return 1f;
        CoopSession.GoHome();
        for (var e = Until(Home, 40f, "pulang"); e.MoveNext();) yield return e.Current;
        yield return 1f;
        Check("kembali ke hari, tas, dan tempat sendiri", clock.day == ownDay && Bag(bag) == ownBag && Vector3.Distance(player.transform.position, ownPlace) < 3f);

        // ----- Same group, owner away -----
        doing = CoopSession.Visit(how[5]);
        while (!doing.IsCompleted) yield return .1f;
        Check("satu grup, pemilik offline: " + (doing.Result ?? "ok"), CoopSession.IsGuest && CoopSession.HostAway);
        if (!CoopSession.IsGuest) yield break;
        yield return 1f;
        Check($"kebun terakhir pemilik (hari {clock.day})", clock.day == 20);
        spot = FieldArea.Find(field.FieldId);
        Check("menyiram", spot.TryWater(x, z));
        FreeTile(out free, out fx, out fz, t => t.state == TileState.Empty);
        Check("tidak bisa mencangkul", !free.TryHoe(fx, fz));
        int minute = clock.minute;
        for (var e = Until(() => clock.minute != minute, 9f, "jam tetap jalan saat pemilik offline"); e.MoveNext();) yield return e.Current;
        clock.hour = 23; clock.minute = 50;
        for (var e = Until(() => clock.hour == 0, 9f, "lewat tengah malam"); e.MoveNext();) yield return e.Current;
        Check("tanggal maju untuk tamu", clock.day == 21);
        var animal = AnimalGrowthSystem.Find("uji-sapi");
        animal.Pet();
        Check("mengelus hewan", animal.PetToday);
        var hotbar = player.GetComponent<InventoryHotbarUI>();
        int held = Enumerable.Range(0, 8).First(i => bag.GetSlot(i)?.item != null && bag.GetSlot(i).item.equippedTool == PlayerToolType.None);
        typeof(InventoryHotbarUI).GetField("selectedIndex", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(hotbar, held);
        Check("memberi hadiah", CoopSession.GiveHeldItem() == null);
        string without = Bag(bag);
        yield return 1f; Photo("offline"); yield return .3f;
        CoopSession.GoHome();
        for (var e = Until(Home, 40f, "pulang dari kebun offline"); e.MoveNext();) yield return e.Current;
        yield return 1f;
        Check("hari sendiri, hadiah sudah keluar dari tas", clock.day == ownDay && Bag(bag) == without && without != ownBag);
        for (var e = Until(() => CoopSession.IsHost, 15f, "ada di rumah lagi, bisa diketuk"); e.MoveNext();) yield return e.Current;
        Say("SELESAI");
        yield return 2.5f;
        var flush = CloudSaveStore.Active.Flush();
        while (!flush.IsCompleted) yield return .1f;
    }

    static bool Home() => !CoopSession.IsGuest && !CoopSession.Working && !SaveManager.Instance.IsLoading;
}
