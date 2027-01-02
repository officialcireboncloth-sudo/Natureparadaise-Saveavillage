using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-jalanprototipe" in Temp/WaterPreview, with the prototype scene open: enters Play mode and walks every road and
// doorway both ways, then pushes against the edge all along the roads. Report: jalanprototipe.txt (DONE at the end).
internal static partial class PulauPrototipe
{
    [InitializeOnLoad]
    static class Walk
    {
        const string Key = "PulauPrototipe.Walk";
        static string Report => Path.Combine(Folder, "jalanprototipe.txt");
        sealed class Trip { public string name; public List<Vector2> route; public Vector2 push; }

        static List<Trip> trips;
        static float look, wettest; static int looks, wet; static Vector2 wettestAt;
        static int shot = -1, index, point, reached, held, shots;
        static int tour, part; static float tourAt, usualBias; static UnityEngine.Rendering.RenderPipelineAsset usual;
        static (string name, float x, float y)[] Tour;
        static readonly (string name, float x, float y)[] Night = { ("alun", 724, 480), ("alun_tengah", 724, 442), ("alun_utara", 724, 340), ("alun_tepi", 640, 470), ("arena", 300, 262), ("pasar", 690, 350), ("sesembahan", 724, 236), ("rumah", 446, 462), ("rumah2", 283, 542), ("kolam", 610, 545), ("terjun", 598, 512), ("dermaga_batu", 945, 992), ("toko_ikan", 1026, 1054), ("taman", 880, 540), ("kopi", 1124, 428), ("klinik", 1196, 428), ("api", 1042, 900), ("dermaga", 965, 1010), ("pulau", 1290, 1005), ("ombak", 1408, 868), ("tepi", 1372, 640), ("teras", 600, 1000), ("jaring", 517, 968), ("bulan", 64, 494), ("teh", 853, 546), ("pohon", 1186, 694) };
        static readonly (string name, float x, float y)[] Day = { ("alun", 724, 480), ("alun_tengah", 724, 442), ("alun_utara", 724, 340), ("alun_tepi", 640, 470), ("batu_barat", 540, 407), ("batu_timur", 1072, 540), ("rumput", 1172, 680), ("rumput2", 214, 262), ("arena", 300, 262), ("tangga1", 555, 190), ("tangga2", 1073, 350), ("desa", 230, 520), ("timurlaut", 1280, 240), ("kolam", 610, 545), ("terjun", 598, 512), ("dermaga_batu", 945, 992), ("toko_ikan", 1026, 1054), ("ladang", 716, 985), ("pasar", 690, 350), ("pantai", 1140, 885), ("laut", 1140, 930), ("laut2", 1215, 925), ("ombak", 1408, 868), ("tepi", 1372, 640), ("kincir", 204, 746), ("gembala", 1220, 690), ("teras", 600, 1000), ("bulan", 64, 494), ("teh", 853, 546) };
        static float began, progress, best, ready;

        static Walk() => EditorApplication.update += Tick;

        static void Tick()
        {
            string request = Path.Combine(Folder, "request-jalanprototipe");
            if (!EditorApplication.isPlaying)
            {
                var first = UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene;
                if (first != null && !EditorApplication.isPlayingOrWillChangePlaymode && AssetDatabase.GetAssetPath(first) == ScenePath) UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene = null;
                if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                SessionState.SetString(Key + ".Only", File.ReadAllText(request).Trim());
                File.Delete(request);
                File.WriteAllText(Report, "");
                trips = null; Tour = Day; tour = part = 0; tourAt = 0f; ready = 0f; reached = held = shots = 0; bout = boutPart = 0; boutAt = 0f;
                UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
                SessionState.SetBool(Key, true);
                EditorApplication.EnterPlaymode();
                return;
            }
            if (!SessionState.GetBool(Key, false)) return;
            var player = Object.FindFirstObjectByType<PlayerController>();
            if (ready == 0f) ready = Time.realtimeSinceStartup;
            float since = Time.realtimeSinceStartup - ready;
            if (player == null) { if (since > 20f) End(player, "GAGAL tidak ada pemain"); return; }
            if (since < 6f) return;
            Tour ??= Day;
            if (tour < Tour.Length && trips == null && SessionState.GetString(Key + ".Only", "") is var asked && (asked == "" || asked.StartsWith("foto")))
            {
                if (tourAt == 0f) { if (tour == 0) { Hour(); if (SessionState.GetString(Key + ".Only", "").Contains("hp")) AsPhone(); Measure(); FindFlights(new StringBuilder()); } Put(player, new Vector2(Tour[tour].x, Tour[tour].y)); tourAt = Time.realtimeSinceStartup; }
                else if (Time.realtimeSinceStartup - tourAt > (part == 0 ? night || Tour[tour].name.StartsWith("pakan") ? 3.2f : 1.9f : .2f))
                {
                    var land = Terrain.activeTerrain; int all = UnityStats.triangles / 1000;
                    if (part == 0) { whole = all; if (!night) Say("   " + MorningLife.Report(out _)); Say($"{Tour[tour].name}: {all} ribu segitiga, {UnityStats.batches} batch, {UnityStats.setPassCalls} setpass"); Say(Weigh(Camera.main, SessionState.GetString(Key + ".Only", "").Contains("rinci"))); Shot((night ? "malam_" : "main_") + Tour[tour].name); land.drawTreesAndFoliage = false; }
                    else if (part == 1) { bare = all; land.drawHeightmap = false; }
                    else { if (Tour[tour].name.StartsWith("pakan")) Pull(player); Say($"   rumput {whole - bare}rb, tanah {bare - all}rb, sisanya {all}rb dalam {UnityStats.batches} batch"); land.drawTreesAndFoliage = land.drawHeightmap = true; tour++; }
                    part = (part + 1) % 3; tourAt = part == 0 ? 0f : Time.realtimeSinceStartup;
                }
                return;
            }
            if (SessionState.GetString(Key + ".Only", "").StartsWith("foto")) { End(player, "DONE"); return; }
            if (SessionState.GetString(Key + ".Only", "").StartsWith("duduk")) { SitTest(player); return; }
            if (SessionState.GetString(Key + ".Only", "").StartsWith("tanding")) { ArenaTest(player); return; }
            if (trips == null)
            {
                Say($"mulai di {player.transform.position}, SaveManager {(Object.FindFirstObjectByType<SaveManager>() == null ? "tidak ada" : "ADA")}, kamera {Camera.main.name}");
                Measure(); FindFlights(new StringBuilder());
                string only = SessionState.GetString(Key + ".Only", "");
                trips = Trips().Where(t => only == "" || only.Split(',').Any(o => (t.name + " ").Contains(o + " "))).ToList();
                Shot("uji_alun");
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
                Time.captureDeltaTime = .06f;
                index = -1; Next(player); return;
            }
            if (since > 240f) { End(player, $"WAKTU HABIS di {index}/{trips.Count}"); return; }
            if (index >= trips.Count) { Say($"laut terlihat di {wet} dari {looks} titik utara, terbanyak {wettest * 100f:0}% di {wettestAt.x:0},{wettestAt.y:0}"); Say($"jalan sampai {reached}, tertahan di tepi {held}"); End(player, "DONE"); return; }
            var clock = TimeManager.Instance; if (clock != null && clock.hour != 9) clock.hour = 9; // the day runs fast here; at night the player falls asleep
            Step(player);
        }

        static List<(SeatSpot spot, int seat)> sits; static int sitAt, sitPart; static float sitWhen; static int sat; static Vector3 swungFrom;
        /// <summary>Walks up to a seat, uses the prompt as a finger would, looks where the body is, and stands up with the joystick.</summary>
        static void SitTest(PlayerController player)
        {
            float now = Time.realtimeSinceStartup; bool all = SessionState.GetString(Key + ".Only", "").Contains("semua");
            if (sits == null || sitAt == 0 && sitPart == 0 && sitWhen == 0f)
            {
                var spots = Object.FindObjectsByType<SeatSpot>(FindObjectsSortMode.InstanceID).OrderBy(s => s.name).ToList(); if (!all) spots = spots.GroupBy(s => s.name).Select(g => g.First()).ToList();
                sits = spots.SelectMany(s => Enumerable.Range(0, all ? s.seats.Count : 1).Select(i => (s, i))).ToList(); sitWhen = now; sat = 0; Say($"{spots.Count} benda, {sits.Count} tempat"); QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            }
            if (sitAt >= sits.Count) { Say($"duduk dan berdiri berhasil {sat} dari {sits.Count}"); sits = null; sitAt = sitPart = 0; sitWhen = 0f; End(player, "DONE"); return; }
            var clock = TimeManager.Instance; if (clock != null && clock.hour != 9) clock.hour = 9;
            var (spot, i) = sits[sitAt]; Vector3 seat = spot.SeatWorld(i), front = spot.Front(i); string what = $"{spot.name} {i} di {Plan(seat).x:0},{Plan(seat).y:0}"; void Skip(string why) { Say($"GAGAL {what}: {why}"); spot.GetUp(); sitAt++; sitPart = 0; sitWhen = now; }
            if (sitPart == 0)
            {
                Vector3 side = spot.kind == SeatSpot.Kind.Hammock ? Vector3.Cross(Vector3.up, front) : front; var body = player.GetComponent<CharacterController>(); body.enabled = false; bool ok = false;
                foreach (float turn in new[] { 0f, 50f, -50f, 90f, -90f, 180f }) { foreach (float far in new[] { .8f, 1.05f, 1.25f }) { Vector3 p = seat + Quaternion.Euler(0f, turn, 0f) * side * far; if (!Physics.Raycast(p + Vector3.up * .8f, Vector3.down, out var hit, 2f, ~(1 << 4), QueryTriggerInteraction.Ignore)) continue; p = hit.point + Vector3.up * .06f; if (Physics.CheckCapsule(p + Vector3.up * .32f, p + Vector3.up * 1.2f, .24f, ~(1 << 4), QueryTriggerInteraction.Ignore)) continue; player.transform.position = p; ok = true; break; } if (ok) break; }
                body.enabled = true; Object.FindFirstObjectByType<TopDownCameraFollow>()?.SetTarget(player.transform); if (!ok) { Skip("tidak ada tempat berdiri di dekatnya"); return; } sitPart = 1; sitWhen = now; return;
            }
            if (sitPart == 1) { if (WorldInteractionPrompt.TryGetDisplayedTarget(out var owner, out _, out _) && owner == spot && now - sitWhen > .15f) { WorldInteractionPrompt.InvokeDisplayedAction(); if (SeatSpot.Current != spot) { Skip("tombol tidak membuat duduk"); return; } sitPart = 2; sitWhen = now; } else if (now - sitWhen > 1.5f) Skip($"tulisan tidak muncul, yang tampil {(owner == null ? "-" : owner.name)}, jarak {(player.transform.position - seat).magnitude:0.0}"); return; }
            var pose = player.GetComponent<PlayerBedSitPose>();
            if (sitPart == 2) { if (now - sitWhen < (all ? .75f : 1.9f)) return; float nearest = Enumerable.Range(0, spot.seats.Count).Min(k => (pose.Hips - spot.HipsWorld(k)).magnitude); if (!pose.IsSeated || nearest > .12f) { Skip($"badan {nearest:0.00} m dari dudukan"); return; } if (!all) Close(player, "duduk_" + spot.name.Replace(' ', '_'), seat, spot.kind == SeatSpot.Kind.Hammock ? Vector3.Cross(Vector3.up, front) : front); player.SetMobileMovement(new Vector2(.1f, 1f)); sitPart = 3; sitWhen = now; return; }
            if (now - sitWhen > .06f) player.SetMobileMovement(Vector2.zero); if (SeatSpot.Current == null && now - sitWhen > .1f) { bool free = !player.IsMovementLocked && player.CharacterAnimator.enabled; if (!free) { Skip("tetap terkunci sesudah berdiri"); return; } sat++; sitAt++; sitPart = 0; sitWhen = now; } else if (now - sitWhen > 1.5f) Skip("tidak mau berdiri");
        }
        static void Close(PlayerController player, string name, Vector3 at, Vector3 front)
        {
            var c = new GameObject("dekat").AddComponent<Camera>(); c.enabled = false; c.nearClipPlane = .05f; c.farClipPlane = 120f; c.clearFlags = CameraClearFlags.Skybox; c.fieldOfView = 36f; Vector3 from = (front.z > .2f ? new Vector3(front.x + .9f, 0f, -.9f) : new Vector3(front.x * .6f + .45f, 0f, -.8f)).normalized; c.transform.position = at + from * 3.3f + Vector3.up * 1.9f; c.transform.LookAt(at + Vector3.up * .25f);
            var target = new RenderTexture(900, 700, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; c.targetTexture = target; c.Render(); RenderTexture.active = target; var image = new Texture2D(900, 700, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 900, 700), 0, 0); image.Apply(); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG()); c.targetTexture = null; Object.Destroy(image); target.Release(); Object.Destroy(c.gameObject);
        }

        static int bout, boutPart, boutShots; static readonly List<int> drawn = new(); static float boutAt, boutFrom, holdAt; static bool sound = true;
        /// <summary>"tanding": asks for a match at the gate as a player would, fights it with the real bow and looks whether everything is as before afterwards. One match for each strength.</summary>
        static void ArenaTest(PlayerController player)
        {
            var m = ArenaMatch.Instance; float now = Time.realtimeSinceStartup; void Go(int part) { boutPart = part; boutAt = now; } void Screen(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png")); void Bad(string why) { Say("GAGAL " + why); sound = false; }
            if (m == null) { End(player, "GAGAL tidak ada arena"); return; } var clock = TimeManager.Instance; if (clock != null && clock.hour != 9) clock.hour = 9;
            if (boutPart == 0) { if (bout == 0 && boutAt == 0f) { sound = true; if (SessionState.GetString(Key + ".Only", "").Contains("hp")) AsPhone(); } if (bout > 2) { bout = 0; boutAt = 0f; Time.timeScale = 1f; End(player, sound ? "DONE" : "GAGAL ada yang salah\nDONE"); return; } Put(player, new Vector2(300f, 308f)); Object.FindFirstObjectByType<TopDownCameraFollow>()?.SetTarget(player.transform); boutShots = 0; drawn.Clear(); Go(1); return; }
            if (boutPart == 1) { if (WorldInteractionPrompt.TryGetDisplayedTarget(out var owner, out _, out _) && owner == m && now - boutAt > .4f) { WorldInteractionPrompt.InvokeDisplayedAction(); if (m.phase != ArenaMatch.Phase.Choosing) { Bad("panel tidak terbuka"); End(player, "DONE"); } Go(2); } else if (now - boutAt > 6f) { Bad("tulisan di gerbang tidak muncul"); End(player, "DONE"); } return; }
            if (boutPart == 2) { if (now - boutAt < .9f) return; if (boutShots == 0) { boutShots = 1; Screen("tanding_pilih"); return; } if (now - boutAt < 1.2f) return; m.grade = bout; m.Begin(); Say($"{ArenaMatch.Grades[bout].name}: {m.units.Count} petarung, hewan tiap orang {m.Count}, senjata {player.GetComponent<PlayerToolHotbar>().SelectedTool}"); if (m.units.Count != 16) Bad("jumlah petarung bukan 16"); Say("   segitiga: " + string.Join(", ", m.units.GroupBy(u => u.name).Select(g => g.Key + " " + g.First().root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.sharedMesh != null).Sum(r => Enumerable.Range(0, r.sharedMesh.subMeshCount).Sum(i => (long)r.sharedMesh.GetIndexCount(i)) / 3) / 1000 + "rb"))); Go(3); boutShots = 0; return; }
            if (m.Fighting) drawn.Add(UnityStats.triangles / 1000);
            if (m.phase == ArenaMatch.Phase.Count) { if (boutShots == 0 && now - boutAt > 1.1f) { boutShots = 1; if (bout == 0) Screen("tanding_hitung"); } boutFrom = Time.time; return; }
            if (m.phase == ArenaMatch.Phase.Fight)
            {
                float t = Time.time - boutFrom; if (boutShots < 5 && t > new[] { 0f, 1.6f, 5f, 11f, 20f }[Mathf.Clamp(boutShots, 0, 4)]) { boutShots++; Screen($"tanding_{bout}_{boutShots}");  }
                foreach (var u in m.units) { Vector3 d = u.At - m.Middle; d.y = 0f; if (d.magnitude > m.radius + .3f && !(u.fighter != null && u.Out)) Bad($"{u.name} keluar ring {d.magnitude:0.0} m"); if (!u.player && Mathf.Abs(u.At.y - m.Middle.y) > .3f) Bad($"{u.name} tidak di tanah {u.At.y - m.Middle.y:0.00}"); }
                if (boutShots >= 5) Time.timeScale = 2f; var foe = m.units.Where(u => u.team == 1 && !u.Out).OrderBy(u => (u.At - player.transform.position).sqrMagnitude).FirstOrDefault(); if (foe == null || m.Hero.Out) { HuntingWeapons.DebugHold = false; return; }
                HuntingWeapons.DebugTarget = foe.Centre + foe.Pace * .2f; if (Time.time > holdAt) { HuntingWeapons.DebugHold = !HuntingWeapons.DebugHold; holdAt = Time.time + (HuntingWeapons.DebugHold ? 1f : .15f); }
                Vector3 away = player.transform.position - foe.At, side = Vector3.Cross(Vector3.up, away).normalized, f = Camera.main.transform.forward, r = Camera.main.transform.right; f.y = r.y = 0f; Vector3 go = (away.magnitude < 3.5f ? away.normalized : Vector3.zero) + side * .5f + (m.Middle - player.transform.position) * .08f; player.SetMobileMovement(Vector2.ClampMagnitude(new Vector2(Vector3.Dot(go, r.normalized), Vector3.Dot(go, f.normalized)), 1f)); return;
            }
            HuntingWeapons.DebugHold = false; HuntingWeapons.DebugTarget = null; Time.timeScale = 1f; player.SetMobileMovement(Vector2.zero);
            if (m.phase == ArenaMatch.Phase.Over)
            {
                if (boutPart == 3) { Say($"   hasil {m.Result}, {Time.time - boutFrom:0} detik, sisa waktu {m.Left:0}, tenaga: " + string.Join(", ", m.units.Where(u => u.pet == null).Select(u => $"{u.name} {u.Health:0}/{u.Most:0}")) + $"; hewan {m.units.Count(u => u.team == 0 && u.pet != null && !u.Out)} lawan {m.units.Count(u => u.team == 1 && u.pet != null && !u.Out)}, umumnya {drawn.OrderBy(d => d).ElementAtOrDefault(drawn.Count / 2)}, puncak {drawn.DefaultIfEmpty().Max()} ribu segitiga"); Go(4); return; }
                if (boutPart == 4 && now - boutAt > .8f) { Screen("tanding_hasil_" + bout); Go(5); return; } if (boutPart == 5 && now - boutAt > .3f) { m.Finish(); Go(6); } return;
            }
            if (boutPart == 6 && now - boutAt > 7f)
            {
                if (m.units.Count > 0 || Object.FindObjectsByType<WildPet>(FindObjectsSortMode.None).Any(p => p.name.StartsWith("Petarung"))) Bad("hewan arena tertinggal"); if (player.IsMovementLocked) Bad("pemain tetap terkunci"); if (!player.CharacterAnimator.enabled) Bad("gerak pemain mati"); if (Quarry.All.Any(q => q.Root == null || q.Root.name.StartsWith("Petarung"))) Bad("sasaran tertinggal"); if (m.barrier.activeSelf) Bad("pintu tetap tertutup"); if (WorldInteractionPrompt.IsSuppressed) Bad("tulisan tetap disembunyikan");
                foreach (var f in m.fighters) if ((f.transform.position - f.Home).magnitude > .3f) Bad($"{f.who} belum kembali, {(f.transform.position - f.Home).magnitude:0.0} m"); var s = player.GetComponent<PlayerStatusSystem>(); Say($"   sesudahnya: senjata {player.GetComponent<PlayerToolHotbar>().SelectedTool}, darah {s.Health:0}/{s.MaxHealth:0}, tenaga {s.Stamina:0}/{s.MaxStamina:0}"); bout++; Go(0);
            }
        }

        static List<Trip> Trips()
        {
            var list = new List<Trip>();
            for (int i = 0; i < Roads.Length; i++)
            {
                List<Vector2> line = Even(Curve(Roads[i], false), 8f);
                list.Add(new Trip { name = $"jalan {i}", route = line });
                // Back again only over the climbs.
                foreach (Flight f in flights.Where(f => line.Any(q => (q - f.line[f.line.Count / 2]).magnitude < 5f)))
                    list.Add(new Trip { name = $"tangga jalan {i} turun", route = Enumerable.Reverse(Even(f.line, 6f)).ToList() });
                for (int k = 3; k < line.Count - 3; k += 12)
                {
                    Vector2 way = (line[k + 1] - line[k]).normalized;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Vector2 out_ = new Vector2(-way.y, way.x) * side, probe = line[k] + out_ * (RoadWidth * .5f + 16f);
                        if (Danger(probe) > 2f && Closed(probe) > 5f) list.Add(new Trip { name = $"tepi jalan {i}", route = new List<Vector2> { line[k] }, push = out_ });
                    }
                }
            }
            for (int i = 0; i < Doorways.Length; i++) list.Add(new Trip { name = $"halaman {i}", route = Even(Curve(Doorways[i], false), 8f) });
            for (int i = 0; i < Stairs.Length; i++) list.Add(new Trip { name = $"tangga besar {i}", route = new List<Vector2> { Stairs[i].foot + (Stairs[i].foot - Stairs[i].top).normalized * 6f, Stairs[i].top - (Stairs[i].foot - Stairs[i].top).normalized * 8f } });
            list.Add(new Trip { name = "sesembahan", route = Even(new List<Vector2> { new(724, 246), new(724, 181) }, 6f) });
            list.Add(new Trip { name = "dermaga", route = Even(new List<Vector2> { new(960, 955), new(964, 985), new(968, 1050) }, 6f) });
            list.Add(new Trip { name = "toko ikan", route = Even(new List<Vector2> { new(964, 960), new(968, 1000), new(968, 1054), new(1004, 1055), new(1016, 1055), new(1040, 1053), new(1046, 1058) }, 6f) });
            list.Add(new Trip { name = "kepala dermaga", route = Even(new List<Vector2> { new(968, 1040), new(968, 1052), new(950, 1054), new(990, 1054) }, 6f) });
            list.Add(new Trip { name = "pulau kecil", route = Even(new List<Vector2> { new(1232, 868), new(1241, 886), new(1283, 978), new(1290, 990), new(1300, 1024) }, 6f) });
            list.Add(new Trip { name = "pemecah ombak", route = Even(new List<Vector2> { new(1318, 763), new(1344, 803), new(1390, 825), new(1405, 842), new(1390, 862), new(1391, 882), new(1406, 896), new(1424, 895), new(1438, 882) }, 6f) });
            list.Add(new Trip { name = "tepi laut", route = Even(new List<Vector2> { new(1348, 556), new(1376, 566), new(1370, 610), new(1363, 650), new(1362, 690), new(1350, 716), new(1338, 750), new(1330, 780), new(1344, 803) }, 6f) });
            for (int i = 0; i < Trails.Length; i++) list.Add(new Trip { name = $"cozy {i}", route = Even(Curve(Trails[i], false), 6f) });
            if (ArenaStands) list.Add(new Trip { name = "arena", route = Even(new List<Vector2> { new(860, 940), new(858, 916), new(858, 891), new(858, 852), new(820, 852), new(858, 852), new(858, 898), new(858, 920) }, 6f) });
            if (ArenaStands) foreach (float a in new[] { 20f, 100f, 200f, 300f }) list.Add(new Trip { name = "tembok arena", route = new List<Vector2> { ArenaAt + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) * 40f }, push = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad)) });
            list.Add(new Trip { name = "pijakan", route = Even(new List<Vector2> { CrossWest, CrossEast }, 6f) });
            list.Add(new Trip { name = "papan kolam", route = Enumerable.Range(0, 14).Select(i => { float a = Mathf.Lerp(-34f, 20f, i / 13f) * Mathf.Deg2Rad; Vector2 way = new(-Mathf.Cos(a), Mathf.Sin(a)); float d = 20f; while (PondOut(Pond + way * d) < 7f) d += .5f; return Pond + way * d; }).ToList() });
            return list;
        }

        static int whole, bare; static bool night;
        /// <summary>"malam" in the request: other places, at nine in the evening; "jam 18" any other hour.</summary>
        static void Pull(PlayerController player)
        {
            var near = WorldGatherable.Active.Where(g => g.name == "Rumput Pakan").OrderBy(g => (g.transform.position - player.transform.position).sqrMagnitude).ToList(); if (near.Count == 0) { Say("GAGAL tidak ada rumput pakan"); return; }
            foreach (var r in near[0].GetComponentsInChildren<Renderer>(true)) Say($"   {r.name}: nyala {r.enabled}, aktif {r.gameObject.activeInHierarchy}, terlihat {r.isVisible}, di {r.bounds.center} besar {r.bounds.size}, bahan {(r.sharedMaterial == null ? "-" : r.sharedMaterial.name + " " + r.sharedMaterial.shader.name)}, lapis {r.gameObject.layer}, pemain {player.transform.position}, layar {Camera.main.WorldToViewportPoint(r.bounds.center)}");
            var tool = player.GetComponentInChildren<PlayerGatheringTool>(); int before = Object.FindObjectsByType<WorldItemPickup>(FindObjectsSortMode.None).Length; bool could = near[0].CanPull, sickle = near[0].CanSickle, done = near[0].Pull(tool);
            Say($"rumput pakan {near.Count}, jarak {(near[0].transform.position - player.transform.position).magnitude:0.0} m, bisa dicabut {could}, disabit {sickle}, dicabut {done}, habis {!near[0].IsAvailable}, barang jatuh {Object.FindObjectsByType<WorldItemPickup>(FindObjectsSortMode.None).Length - before}, alat {(tool == null ? "tidak ada" : "ada, bawa " + (tool.IsCarrying ? "rumput" : "-"))}");
        }
        static void Hour()
        {
            string words = SessionState.GetString(Key + ".Only", ""); night = words.Contains("malam"); Tour = night ? Night : Day; var fodder = Object.FindFirstObjectByType<WildFodder>();
            if (!night && fodder != null) Tour = Tour.Concat(new[] { 4, 30 }.Select(i => ("pakan" + i, fodder.places[i].x / Metre - Margin - 7f, Sheet.y - Margin - fodder.places[i].z / Metre + 6f))).ToArray(); if (words.Contains("pakan")) Tour = Tour.Where(t => t.name.StartsWith("pakan")).ToArray(); int at = words.IndexOf("jam "), hour = at >= 0 ? int.Parse(words.Substring(at + 4).Split(' ')[0]) : night ? 21 : 9;
            if (TimeManager.Instance != null) TimeManager.Instance.SetClockSameDay(hour); Say($"jam {hour}, {(TimeManager.Instance == null ? "tanpa jam" : "ada jam")}, lampu {Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length}");
        }
        /// <summary>The settings a phone uses (quality level "Mobile"); this editor only knows the one for a PC.</summary>
        static void AsPhone()
        {
            usual = QualitySettings.renderPipeline; usualBias = QualitySettings.lodBias;
            QualitySettings.renderPipeline = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(Root + "/Settings/Graphics/Mobile_RPAsset.asset"); QualitySettings.lodBias = 1f; Say("mutu HP");
        }

        static int casts; static string said = "";
        static void Next(PlayerController player)
        {
            if (++index >= trips.Count) return;
            Put(player, trips[index].route[0]);
            point = 1; best = 9999f; began = progress = Time.time;
        }

        static void Put(PlayerController player, Vector2 start)
        {
            Vector3 at = InWorld(start, 0f);
            bool hit = Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out RaycastHit ground, 80f, ~(1 << 4), QueryTriggerInteraction.Ignore);
            var body = player.GetComponent<CharacterController>();
            body.enabled = false; player.transform.position = hit ? ground.point + Vector3.up * .06f : at; body.enabled = true;
        }

        static Vector2 Plan(Vector3 p) => new(p.x / Metre - Margin, Sheet.y - Margin - p.z / Metre);

        static void Step(PlayerController player)
        {
            Trip t = trips[index];
            var status = player.GetComponent<PlayerStatusSystem>();
            if (status != null) { status.RestoreStamina(99f); status.Heal(99f); }
            Vector2 at = Plan(player.transform.position);
            if (t.push != Vector2.zero)
            {
                if (Time.time - began > 1.8f)
                {
                    float past = Mathf.Min(Closed(at), Danger(at) + 3f);
                    if (past > 6f) Say($"GAGAL {t.name}: keluar di {at.x:0},{at.y:0} ({past * Metre:0.0} m dari tepi)"); else held++;
                    Next(player); return;
                }
                Go(player, t.push); return;
            }
            if (at.y < 480f && Time.time > look)
            {
                look = Time.time + .5f; looks++;
                float sea = SeaInView(player.transform.position);
                if (sea > 0f) { wet++; if (sea > wettest) { wettest = sea; wettestAt = at; } if (sea > .05f && at.y < 420f) Say($"laut terlihat {sea * 100f:0}% di {at.x:0},{at.y:0}"); }
            }
            Vector2 to = t.route[Mathf.Min(point, t.route.Count - 1)] - at;
            if (to.magnitude < best - .3f) { best = to.magnitude; progress = Time.time; }
            if (to.magnitude < 3f) { point++; best = 9999f; progress = Time.time; }
            if (t.name == "pemecah ombak" && point >= t.route.Count - 7 && (point == t.route.Count || at.x is > 1404f and < 1412f && at.y > 890f)) { Vector3 way = at.x < 1420f ? Vector3.back : Vector3.right; bool can = FishingSpot.TryFindCastPoint(player.transform, way, out var spot, out Vector3 bait); bool wet = can && (Terrain.activeTerrain.SampleHeight(bait) + Terrain.activeTerrain.transform.position.y) < Sea - 1f; if (casts++ < 40 && !said.Contains(spot != null ? spot.name : "tidak ada")) { said += spot != null ? spot.name : "tidak ada"; Say($"mancing di {at.x:0},{at.y:0}: {(spot != null ? spot.name : "tidak ada")}, kail {(bait - player.transform.position).magnitude:0.0} m, air dalam {wet}"); } }
            if (point >= t.route.Count) { reached++; Next(player); return; }
            if (Time.time - progress > 2.5f) { Say($"GAGAL {t.name}: tersangkut di {at.x:0},{at.y:0} tinggi {player.transform.position.y - Sea:0.0} menuju {t.route[point].x:0},{t.route[point].y:0}, dekat: " + string.Join(", ", Physics.OverlapSphere(player.transform.position + Vector3.up * .8f, 1.1f).Where(c => c.gameObject != player.gameObject).Select(c => c.name).Distinct())); Next(player); return; }
            if (shots < 3 && t.name.Contains("turun") && point == 2) { shots++; Shot("uji_tangga" + shots); }
            if (t.name.StartsWith("tangga besar") && shot != index && Time.time - began > 1.4f) { shot = index; Shot("uji_" + t.name.Replace(' ', '_')); }
            Go(player, to.normalized);
        }

        static void Go(PlayerController player, Vector2 way)
        {
            Vector3 to = new(way.x, 0f, -way.y), f = Camera.main.transform.forward, r = Camera.main.transform.right;
            f.y = r.y = 0f; f.Normalize(); r.Normalize();
            player.SetMobileSprint(true);
            player.SetMobileMovement(new Vector2(Vector3.Dot(to, r), Vector3.Dot(to, f)));
        }

        static void Shot(string name)
        {
            Camera c = Camera.main;
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            c.targetTexture = target; c.Render(); c.targetTexture = null;
            RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
            Object.Destroy(image); target.Release();
        }

        static void End(PlayerController player, string text)
        {
            if (player != null) player.SetMobileMovement(Vector2.zero);
            Time.captureDeltaTime = 0f;
            if (usual != null) { QualitySettings.renderPipeline = usual; QualitySettings.lodBias = usualBias; usual = null; }
            Say(text);
            SessionState.SetBool(Key, false);
            EditorApplication.ExitPlaymode();
        }

        static void Say(string line) => File.AppendAllText(Report, line + "\n");
    }
}
