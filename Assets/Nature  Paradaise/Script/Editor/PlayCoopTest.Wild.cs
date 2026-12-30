using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

// The seventh word of the request is "liar": only the wilderness of a visit, first as its owner, then as a guest.
internal static partial class PlayCoopTest
{
    static Vector3 Ground(Vector3 at) { at.y = FishingWaterSurface.GroundHeight(at); return at; }
    static string At(Vector3 p) => $"{p.x:0.00} {p.y:0.00} {p.z:0.00}";
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    static bool Dry(Vector3 p) => !float.IsNegativeInfinity(p.y) && !FishingWaterSurface.TrySample(p, out _, out _) && !Physics.CheckSphere(p + Vector3.up * 1.2f, .7f, ~0, QueryTriggerInteraction.Ignore);

    static IEnumerator Go(PlayerController player, Vector3 to)
    {
        SceneTransitionManager.Instance.FastTravelToWorld(to + Vector3.up * .1f, Quaternion.identity);
        yield return 1f;
        for (var e = Until(() => !SceneTransitionManager.Instance.IsTransitioning && Flat(player.transform.position, to) < 4f, 15f, "pindah tempat"); e.MoveNext();) yield return e.Current;
        yield return 2f;
    }

    static IEnumerator RunWild(string[] how, PlayerController player)
    {
        var status = player.GetComponent<PlayerStatusSystem>();
        Vector3 field = Ground(new Vector3(212f, 0f, 958f));
        for (var e = Go(player, field); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => CoopSession.IsHost, 15f, "di rumah"); e.MoveNext();) yield return e.Current;
        Vector3 far = field;
        for (int i = 0; i < 400; i++)
        {
            Vector3 p = Ground(field + Quaternion.Euler(0f, i * 23f, 0f) * Vector3.forward * (110f + i * .1f));
            if (!WildRoads.OnIsland(p) || !Dry(p) || Mathf.Abs(Ground(p + Vector3.right * 8f).y - p.y) > 1.5f || !Dry(Ground(p + Vector3.right * 8f))) continue;
            far = p; break;
        }
        Vector3 beside = Ground(field + new Vector3(1.8f, 0f, .6f));
        Say($"DEKAT {At(beside)}"); Say($"JAUH {At(far)}");
        for (var e = Until(() => CoopSession.Knocks.Count == 1, 25f, "teman mengetuk"); e.MoveNext();) yield return e.Current;
        CoopSession.Answer(CoopSession.Knocks[0], true);
        for (var e = Until(() => CoopSession.Peers.Count == 1 && CoopSession.Peers.First().body != null && Flat(CoopSession.Peers.First().body.Feet.position, beside) < 1f, 25f, "tamu berdiri di sampingku"); e.MoveNext();) yield return e.Current;
        yield return 1.5f; ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "coop_papan_nama.png"), 2); yield return .6f;
        Say("PERGI");
        var guest = CoopSession.Peers.First().body;
        for (var e = Until(() => Flat(guest.Feet.position, far) < 1f, 15f, "tamu jauh dari pemilik"); e.MoveNext();) yield return e.Current;
        yield return 4f;
        int around = Quarry.All.Count(q => Flat(q.Root.position, far) < 80f);
        Say($"hewan buruan di sekitar tamu: {around}; {AmbientWildlife.DebugReport()}");
        Check("babi hutan muncul dekat tamu", HostileWildlife.DebugSpawn(true, far + new Vector3(8f, 0f, 0f), 270f, 8));
        var boar = Quarry.All.OrderBy(q => Flat(q.Root.position, far)).First(q => q.Name.Contains("Babi"));
        float whole = boar.Health;
        for (var e = Until(() => boar.HurtAt > 0f && boar.Health < whole, 20f, "panah tamu melukai babi milik pemilik"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => boar.Dead, 25f, "tamu menumbangkan babi"); e.MoveNext();) yield return e.Current;

        // What the owner does to trees and rocks.
        var tree = WorldTree.Active.Where(t => t.GrowthState == TreeGrowthState.Standing && t.GrownEnoughToChop && t.MinimumAxeLevel <= 1 && t.isActiveAndEnabled).OrderBy(t => Flat(t.transform.position, player.transform.position)).First();
        var rock = WorldGatherable.Active.Where(r => r.CanHammer && r.Id.StartsWith("pulau-c-batu")).OrderBy(r => Flat(r.transform.position, player.transform.position)).First();
        string treeId = tree.Capture().id;
        Say("POHON " + treeId); Say("BATU " + rock.Id); Say($"DEKATPOHON {At(tree.transform.position)}");
        Vector3 trunk = tree.transform.position, stone = rock.transform.position;
        tree.Chop(1); yield return .5f;
        rock.Hammer(null, 1); yield return .5f;
        for (int i = 0; i < 60 && tree.GrowthState == TreeGrowthState.Standing && !tree.IsTransitioning; i++) tree.Chop(5);
        for (var e = Until(() => tree.GrowthState == TreeGrowthState.Stump, 8f, "pohon tumbang di permainan pemilik"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => CoopSession.Peers.Count == 0, 30f, "tamu pulang"); e.MoveNext();) yield return e.Current;
        yield return 6f;
        Check("hewan di tempat tamu tadi sudah tidak dihidupkan", Quarry.All.All(q => Flat(q.Root.position, player.transform.position) < 130f));

        // The other way round.
        Say("GILIRAN");
        for (var e = Until(() => File.Exists(Path.Combine(Folder, "coop-tuan-siap")), 30f, "teman ada di rumahnya"); e.MoveNext();) yield return e.Current;
        int ownDay = TimeManager.Instance.day;
        Task<string> doing = CoopSession.Visit(how[3]);
        while (!doing.IsCompleted) yield return .1f;
        Check("masuk: " + (doing.Result ?? "ok"), CoopSession.IsGuest && WildShare.Following);
        if (!CoopSession.IsGuest) yield break;
        for (var e = Go(player, field); e.MoveNext();) yield return e.Current;
        Say("SAMPAI");
        for (var e = Until(() => Quarry.All.Count == 3 && Quarry.All.All(q => q.Remote), 15f, "hanya hewan pemilik yang tampil: babi, rusa, serigala"); e.MoveNext();) yield return e.Current;
        Say("terlihat: " + string.Join("; ", Quarry.All.Select(q => $"{q.Name} Lv.{q.Level} {q.Health:0}/{q.MaxHealth:0}")));
        if (Quarry.All.Count == 0) yield break;
        yield return 2.5f;
        var pig = Quarry.All.First(q => q.Name.Contains("Babi"));
        Check($"babi berjalan seperti di permainan pemilik ({Flat(pig.Root.position, field):0.0} m)", Mathf.Abs(Flat(pig.Root.position, field) - 6f) < 1.5f);
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "coop_hewan_pemilik.png"), 2); yield return .6f;
        float before = pig.Health, life = status.Health;
        pig.Hit(20f, player.transform.position, pig.Centre, false);
        Check("kena panah di layarku, belum mati", pig.Health < before && !pig.Dead);
        for (var e = Until(() => pig.Dead, 12f, "tumbang setelah pemilik bilang begitu"); e.MoveNext();) yield return e.Current;
        yield return .8f; Photo("tumbang"); yield return .3f;
        var bag = player.GetComponent<Inventory>();
        var meat = HuntingItems.Load().meat;
        for (var e = Until(() => bag.slots.Any(s => s?.item == meat && s.count >= 3), 8f, "hasil buruan masuk tas tamu"); e.MoveNext();) yield return e.Current;
        for (var e = Until(() => status.Health < life, 8f, "serudukan dari permainan pemilik terasa"); e.MoveNext();) yield return e.Current;
        for (var e = Go(player, Ground(trunk + new Vector3(3f, 0f, -3f))); e.MoveNext();) yield return e.Current;
        System.Func<WorldTree> mine = () => WorldTree.Active.FirstOrDefault(t => t.isActiveAndEnabled && t.Capture().id == treeId);
        for (var e = Until(() => mine() != null, 10f, "pohon ada di dekatku"); e.MoveNext();) yield return e.Current;
        if (mine() == null) yield break;
        Check("di kebun pemilik pohonnya masih tegak", mine().GrowthState == TreeGrowthState.Standing);
        int wood = bag.slots.Where(s => s?.item != null && s.item.Id.Contains("wood")).Sum(s => s.count);
        Say("TEBANG");
        for (var e = Until(() => mine() != null && mine().IsTransitioning, 10f, "pohon rebah di depan tamu"); e.MoveNext();) yield return e.Current;
        yield return .5f; Photo("rebah"); yield return .3f;
        for (var e = Until(() => mine() != null && mine().GrowthState == TreeGrowthState.Stump, 8f, "tinggal tunggul"); e.MoveNext();) yield return e.Current;
        yield return .5f;
        Check("tamu tidak dapat kayu dari itu", bag.slots.Where(s => s?.item != null && s.item.Id.Contains("wood")).Sum(s => s.count) == wood);
        string rockId = rock.Id;
        for (var e = Until(() => WorldGatherable.Active.Any(r => r.Id == rockId && !r.IsAvailable), 8f, "batu pecah juga"); e.MoveNext();) yield return e.Current;
        CoopSession.GoHome();
        for (var e = Until(Home, 40f, "pulang"); e.MoveNext();) yield return e.Current;
        yield return 3f;
        Check("hari dan hewan sendiri lagi", TimeManager.Instance.day == ownDay && !WildShare.Following && Quarry.All.All(q => !q.Remote));
        Check("batu sendiri seperti semula", WorldGatherable.Active.Any(r => r.Id == rockId && r.IsAvailable));
        Say("SELESAI");
        yield return 2f;
        var flush = CloudSaveStore.Active.Flush();
        while (!flush.IsCompleted) yield return .1f;
    }
}
