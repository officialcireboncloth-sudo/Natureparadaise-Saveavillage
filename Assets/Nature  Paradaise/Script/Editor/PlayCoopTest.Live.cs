using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;

// The seventh word of the request is "langsung": what the owner puts down or builds during a visit, and the life in the water.
internal static partial class PlayCoopTest
{
    static PropertySite Site(string id) => Object.FindObjectsByType<PropertySite>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(s => s.SiteId == id);
    static bool Placed(string id) => PlacedWorldItem.CaptureAll().Any(p => p.id == id);

    static IEnumerator RunLive(string[] how, PlayerController player)
    {
        Vector3 field = Ground(new Vector3(212f, 0f, 958f)), wet = field;
        for (var e = Go(player, field); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => CoopSession.IsHost && FishSchools.SpotCount > 0, 15f, "di rumah, titik ikan ada"); e.MoveNext();) yield return e.Current;
        yield return 2f;
        for (float r = 60f; r < 260f && wet == field; r += 4f)
            for (int a = 0; a < 360 && wet == field; a += 6)
            {
                Vector3 p = field + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                if (WildRoads.OnIsland(p) && FishingWaterSurface.TrySample(p, out _, out var type) && type != FishingWaterType.Ocean && FishSchools.SpeciesNear(p, 5f) != null)
                    for (int b = 0; b < 360; b += 30)
                    {
                        Vector3 bank = Ground(p + Quaternion.Euler(0f, b, 0f) * Vector3.forward * 9f);
                        if (Dry(bank)) { wet = bank; break; }
                    }
            }
        Check("tepi air ditemukan", wet != field);
        Say($"DEKAT {At(Ground(field + new Vector3(-.9f, 0f, 2f)))}"); Say($"AIR {At(wet)}");
        for (var e = Until(() => CoopSession.Knocks.Count == 1, 25f, "teman mengetuk"); e.MoveNext();) yield return e.Current;
        CoopSession.Answer(CoopSession.Knocks[0], true);
        for (var e = Until(() => CoopSession.Peers.Count == 1 && CoopSession.Peers.First().body != null && Flat(CoopSession.Peers.First().body.Feet.position, field) < 4f, 25f, "tamu di sampingku"); e.MoveNext();) yield return e.Current;
        yield return 1.5f; ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "coop_papan_nama.png"), 2); yield return .6f;

        var seedling = Resources.LoadAll<ItemSO>("").First(i => i.treeDefinition != null);
        var planted = PlacedWorldItem.Spawn(seedling, 1, Ground(field + new Vector3(-2.5f, 0f, 1f)), Quaternion.identity, false);
        string plantId = planted.Capture().id;
        Say("TANAM " + plantId);
        yield return 1.5f;
        var log = WorldGatherable.SpawnLoosePickup(Resources.LoadAll<ItemSO>("").First(i => i.worldPrefab != null && i.treeDefinition == null), 2, field + new Vector3(-6f, .4f, 3f));
        yield return 2.5f;
        Object.Destroy(log.gameObject);
        yield return 1.5f;
        var catalog = Resources.Load<BuildingCatalogSO>("Buildings/Field Building Catalog");
        var plan = Enumerable.Range(0, catalog.Count).Select(catalog.GetAt).FirstOrDefault(d => d.buildingId.Contains("coop")) ?? catalog.GetAt(0);
        Say("GEDUNG " + plan.buildingId + " " + At(Ground(field + new Vector3(-7f, 0f, 9f))));
        Say("KE-AIR");
        for (var e = Until(() => File.Exists(Path.Combine(Folder, "coop-air-siap")), 30f, "tamu melihat ikan"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => CoopSession.Peers.Count == 0, 20f, "tamu pulang"); e.MoveNext();) yield return e.Current;

        Say("GILIRAN");
        for (var e = Until(() => File.Exists(Path.Combine(Folder, "coop-tuan-siap")), 30f, "teman ada di rumahnya"); e.MoveNext();) yield return e.Current;
        Object.Destroy(planted.gameObject);
        yield return .3f;
        Task<string> doing = CoopSession.Visit(how[3]);
        while (!doing.IsCompleted) yield return .1f;
        Check("masuk: " + (doing.Result ?? "ok"), CoopSession.IsGuest && WildShare.Following);
        if (!CoopSession.IsGuest) yield break;
        for (var e = Go(player, field); e.MoveNext();) yield return e.Current;
        Check("pohon belum ada di kebun teman", !Placed(plantId));
        Say("SAMPAI");
        for (var e = Until(() => Placed(plantId), 8f, "pohon yang baru ditanam pemilik langsung terlihat"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => Site("farm-world-building-uji") is { } s && s.GetComponentsInChildren<Renderer>().Any(r => r.enabled), 10f, "bangunan baru langsung terlihat"); e.MoveNext();) yield return e.Current;
        yield return .7f; Photo("tanam"); yield return .4f;
        foreach (var root in new[] { PlacedWorldItem.Active.First(p => p.Capture().id == plantId).transform, Site("farm-world-building-uji").transform })
        {
            var seen = root.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            Bounds b = seen.Length > 0 ? seen[0].bounds : default;
            foreach (var r in seen) b.Encapsulate(r.bounds);
            Say($"terlihat {root.name}: {seen.Length} bagian, tengah {b.center}, ukuran {b.size}, layar {Camera.main.WorldToViewportPoint(b.center)}");
        }
        Say("CABUT");
        for (var e = Until(() => !Placed(plantId), 8f, "pohon yang dicabut hilang"); e.MoveNext();) yield return e.Current;
        for (var e = Go(player, wet); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => FishSchools.ActiveFishCount > 0, 10f, "ikan pemilik terlihat"); e.MoveNext();) yield return e.Current;
        yield return 2f;
        var told = File.ReadAllText(Path.Combine(Folder, "coop-air-siap")).Split(' ').Select(int.Parse).ToArray(); // fish, small creatures
        Check($"jumlah ikan sama dengan pemilik ({FishSchools.ActiveFishCount} dari {told[0]})", FishSchools.ActiveFishCount == told[0]);
        var life = Object.FindFirstObjectByType<WaterLife>();
        int small = ((ICollection)typeof(WaterLife).GetField("owners", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(life)).Count;
        Check($"katak dan kepiting sama ({small} dari {told[1]})", small == told[1]);
        yield return .3f;
        CoopSession.GoHome();
        for (var e = Until(Home, 40f, "pulang"); e.MoveNext();) yield return e.Current;
        yield return 2f;
        Check("bangunan dan pohon teman tidak terbawa pulang", !Placed(plantId) && (Site("farm-world-building-uji") == null || !Site("farm-world-building-uji").GetComponentsInChildren<Renderer>().Any(r => r.enabled)));
        for (var e = Go(player, wet); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => FishSchools.ActiveFishCount > 0, 8f, "ikan sendiri berenang lagi"); e.MoveNext();) yield return e.Current;
        Say("SELESAI");
        yield return 1f;
        var flush = CloudSaveStore.Active.Flush();
        while (!flush.IsCompleted) yield return .1f;
    }
}
