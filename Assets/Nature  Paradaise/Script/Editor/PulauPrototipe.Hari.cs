using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-hari" in Temp/WaterPreview: plays one whole day on the island with the player's own buttons: out of bed, out of the door, hoe,
// plant, water, sickle, hammer, axe, sell box, mailbox, back in, to bed, and looks what the next morning brings. Writes hari.txt and hari_*.png.
internal static partial class PulauPrototipe
{
    [InitializeOnLoad]
    static partial class FullDay
    {
        const string Key = "PulauPrototipe.Hari"; static bool Building => SessionState.GetBool(Key + ".Naik", false); static string Report => Path.Combine(Folder, Building ? "naik.txt" : Felling ? "pohon.txt" : "hari.txt");
        static IEnumerator run; static double wait; static int good, bad;
        static FullDay() => EditorApplication.update += Tick;
        static void Say(string s) => File.AppendAllText(Report, s + "\n");
        static bool Check(string what, bool ok, string more = "") { if (ok) good++; else bad++; Say($"{(ok ? "OK   " : "GAGAL")} {what} {more}"); return ok; }

        static void Tick()
        {
            string request = Path.Combine(Folder, "request-hari");
            if (!EditorApplication.isPlaying)
            {
                run = null; if (!SessionState.GetBool(Key, false) && EditorSceneManager.playModeStartScene != null && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetBool(Key + ".First", false)) { EditorSceneManager.playModeStartScene = null; SessionState.SetBool(Key + ".First", false); }
                bool enlarge = !File.Exists(request) && File.Exists(Path.Combine(Folder, "request-naik")); if (enlarge) request = Path.Combine(Folder, "request-naik"); bool fell = !File.Exists(request) && File.Exists(Path.Combine(Folder, "request-pohon")); if (fell) request = Path.Combine(Folder, "request-pohon"); if (!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
                SessionState.SetBool(Key + ".Naik", enlarge); SessionState.SetBool(Key + ".Pohon", fell); File.Delete(request); File.WriteAllText(Report, ""); EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(fell && File.Exists(Path.Combine(Folder, "hanya-menu")) && File.ReadAllText(Path.Combine(Folder, "hanya-menu")).Contains("peta") ? Root + "/Map/Scenes/World/Map.unity" : ScenePath); SessionState.SetBool(Key, true); SessionState.SetBool(Key + ".First", true); EditorApplication.EnterPlaymode(); return;
            }
            if (!SessionState.GetBool(Key, false)) return;
            if (run == null) { run = Building ? Enlarge() : Felling ? Trees_() : Day(); wait = EditorApplication.timeSinceStartup + 7; good = bad = 0; Application.logMessageReceived += Heard; }
            if (EditorApplication.timeSinceStartup < wait) return;
            try { if (run.MoveNext()) { wait = EditorApplication.timeSinceStartup + (run.Current is float f ? f : 0f); return; } }
            catch (System.Exception e) { Say("GAGAL tes berhenti: " + e); }
            Say($"berhasil {good}, gagal {bad}"); Say("DONE"); Application.logMessageReceived -= Heard; SessionState.SetBool(Key, false); EditorApplication.ExitPlaymode();
        }
        static int errors; static void Heard(string text, string where, LogType type) { if (type is LogType.Error or LogType.Exception && errors++ < 12) Say("   galat: " + text.Split('\n')[0] + " | " + (where ?? "").Split('\n').FirstOrDefault()); }

        static PlayerController Me => Object.FindFirstObjectByType<PlayerController>();
        static void Shot(string name)
        {
            var c = Camera.main; if (c == null) return; var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; c.targetTexture = target; c.Render(); c.targetTexture = null; RenderTexture.active = target;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply(); RenderTexture.active = null; File.WriteAllBytes(Path.Combine(Folder, "hari_" + name + ".png"), image.EncodeToPNG()); Object.Destroy(image); target.Release();
        }
        static void Stand(Vector3 at, Vector3 look)
        {
            ToolPointer.DebugPoint = look; var me = Me; if (Physics.Raycast(at + Vector3.up * 1.6f, Vector3.down, out var hit, 6f, ~(1 << 4), QueryTriggerInteraction.Ignore)) at = hit.point; var body = me.GetComponent<CharacterController>(); body.enabled = false; me.transform.position = at + Vector3.up * .05f; body.enabled = true; me.FaceTowardsInteraction(look); if (SceneTransitionManager.Instance == null || !SceneTransitionManager.Instance.IsInsideInterior) Object.FindFirstObjectByType<TopDownCameraFollow>()?.SetTarget(me.transform);
        }
        static bool Tool(PlayerToolType tool)
        {
            var bag = Me.GetComponent<Inventory>(); var bar = Me.GetComponent<InventoryHotbarUI>(); for (int i = 0; i < bag.HotbarSlotCount; i++) if (bag.GetSlot(i)?.item?.equippedTool == tool) { bar.SelectSlot(i); return true; }
            Me.GetComponent<PlayerToolHotbar>().SelectTool(tool); return false;
        }
        static void Use() => Me.GetComponent<PlayerToolHotbar>().RequestUseTool();
        static bool Press(Object owner) { if (WorldInteractionPrompt.TryGetDisplayedTarget(out var shown, out _, out _) && shown == owner) return WorldInteractionPrompt.InvokeDisplayedAction(); return false; }
        static int Things() => Me.GetComponent<Inventory>().slots.Where(s => s?.item != null).Sum(s => s.count);
        static string Bag() => string.Join(", ", Me.GetComponent<Inventory>().slots.Where(s => s?.item != null).Select(s => s.item.itemName + " x" + s.count));
        static Vector3 South(Vector3 p, float far) => p + Vector3.back * far;

        static IEnumerator Walk(Vector3 goal, string what)
        {
            var me = Me; double end = EditorApplication.timeSinceStartup + 14; float last = 99f;
            while (EditorApplication.timeSinceStartup < end) { Vector3 d = goal - me.transform.position; d.y = 0f; last = d.magnitude; if (last < .35f) break; var c = Camera.main.transform; Vector3 f = Vector3.ProjectOnPlane(c.forward, Vector3.up).normalized, r = Vector3.ProjectOnPlane(c.right, Vector3.up).normalized; d.Normalize(); me.SetMobileMovement(new Vector2(Vector3.Dot(d, r), Vector3.Dot(d, f))); yield return 0f; }
            me.SetMobileMovement(Vector2.zero); Check("jalan kaki " + what, last < .6f, $"sisa {last:0.0} m"); yield return .2f;
        }

        static IEnumerator Enter()
        {
            var door = Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None).First(p => p.name == "Pintu Rumah"); Stand(South(door.transform.position, 1.6f), door.transform.position); yield return .6f;
            bool pressed = false; for (int i = 0; i < 20 && !pressed; i++) { pressed = Press(door); if (!pressed) yield return .1f; } Check("tombol masuk rumah", pressed);
            for (int i = 0; i < 160 && !(SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior && !SceneTransitionManager.Instance.IsTransitioning); i++) yield return .1f; Check("berada di dalam rumah", SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior, $"sedang pindah {SceneTransitionManager.Instance?.IsTransitioning}, ruang {string.Join("+", Enumerable.Range(0, UnityEngine.SceneManagement.SceneManager.sceneCount).Select(i => UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name))}"); yield return 1f;
        }

        static IEnumerator Day()
        {
            errors = 0; var clock = TimeManager.Instance; var saves = Directory.GetFiles(Application.persistentDataPath, "*.json").ToDictionary(f => f, File.GetLastWriteTimeUtc);
            Object.FindFirstObjectByType<WeatherSystem>()?.SetDebugWeather(WeatherType.Sunny); clock.SetClockSameDay(6); Check("mulai di depan rumah", (Me.transform.position - InWorld(HouseDoor, FarmHigh)).magnitude < 5f, $"pukul {clock.hour}, hari {clock.day}"); Shot("01_depan_rumah"); Say("tas: " + Bag());
            for (var e = Enter(); e.MoveNext();) yield return e.Current; Shot("02_dalam_rumah");
            // Out of the door again.
            var exit = Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None).FirstOrDefault(p => p.name != "Pintu Rumah"); if (Check("pintu keluar ada", exit != null))
            {
                bool pressed = false; for (int i = 0; i < 25 && !pressed; i++) { pressed = Press(exit); if (!pressed) { if (i == 5) Stand(exit.transform.position + (Me.transform.position - exit.transform.position).normalized * 1f, exit.transform.position); yield return .1f; } } Check("tombol keluar rumah", pressed);
                for (int i = 0; i < 80 && (SceneTransitionManager.Instance.IsInsideInterior || SceneTransitionManager.Instance.IsTransitioning); i++) yield return .1f; Check("kembali di depan rumah", (Me.transform.position - InWorld(HouseDoor, FarmHigh)).magnitude < 5f);
            }
            yield return .6f; for (var e = Walk(InWorld(new Vector2(372, 336), FarmHigh), "dari rumah ke ladang"); e.MoveNext();) yield return e.Current;

            // Hoe, plant, water on three plots next to each other.
            clock.SetClockSameDay(8); var bag = Me.GetComponent<Inventory>(); var status = Me.GetComponent<PlayerStatusSystem>(); var seed = AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/Farming/Seeds/Cauliflower Seed.asset"); foreach (var s in bag.slots) if (s?.item != null && s.item.IsSeed) { seed = s.item; break; } if (bag.GetCount(seed) < 6) bag.Add(seed, 6); Say("bibit " + seed.itemName + ", stamina " + status.Stamina);
            FieldArea.TryGetAt(InWorld(new Vector2(330, 392), FarmHigh), out var field, out int gx, out int gz); if (!Check("petak ladang ditemukan", field != null)) yield break; Say($"   {field.name} petak {gx},{gz}; semua bidang {Object.FindObjectsByType<FieldArea>(FindObjectsSortMode.None).Length}, nomor sah {FieldArea.ValidateSoilIdentities(out string trouble)} {trouble}");
            Check("cangkul di tas", Tool(PlayerToolType.Hoe));
            for (int k = 0; k < 3; k++) { Vector3 p = field.GridToWorld(gx + k, gz); Stand(South(p, 1f), p); yield return .35f; Use(); yield return .4f; if (k == 1) Shot("03_mencangkul"); yield return 1.9f; }
            int State(TileState want) => Enumerable.Range(0, 3).Count(k => field.TryGetSnapshot(gx + k, gz, out var t) && t.State == want); Check("mencangkul 3 petak", State(TileState.Hoed) == 3, State(TileState.Hoed) + " jadi"); Shot("04_tercangkul");
            int at = -1; for (int i = 0; i < bag.HotbarSlotCount; i++) if (bag.GetSlot(i)?.item == seed) at = i; if (at < 0) { int free = -1, from = -1; for (int i = 0; i < bag.slots.Count; i++) { if (bag.GetSlot(i)?.item == seed) from = i; } for (int i = bag.HotbarSlotCount - 1; i >= 0; i--) if (bag.GetSlot(i)?.item == null || bag.GetSlot(i).item.equippedTool == PlayerToolType.None) { free = i; break; } if (free < 0) free = bag.HotbarSlotCount - 1; if (from >= 0 && bag.SwapSlots(from, free)) at = free; }
            Me.GetComponent<InventoryHotbarUI>().SelectSlot(at); yield return .3f; for (int k = 0; k < 3; k++) { Vector3 p = field.GridToWorld(gx + k, gz); Stand(South(p, 1f), p); yield return .35f; Use(); yield return 2.3f; } Check("menanam 3 bibit", State(TileState.Planted) == 3, State(TileState.Planted) + " jadi");
            Check("penyiram di tas", Tool(PlayerToolType.WateringCan)); Me.GetComponent<WateringCanSystem>().Refill(); for (int k = 0; k < 3; k++) { Vector3 p = field.GridToWorld(gx + k, gz); Stand(South(p, 1f), p); yield return .35f; Use(); yield return 1f; if (k == 1) Shot("05_menyiram"); yield return 2f; }
            int Wetted() => Enumerable.Range(0, 3).Count(k => field.TryGetSnapshot(gx + k, gz, out var t) && t.WateredToday); Check("menyiram 3 petak", Wetted() == 3, Wetted() + " basah"); Shot("06_tersiram");

            // Sickle: how many clumps one sweep takes.
            clock.SetClockSameDay(11); int had = Things(); var tufts = WorldGatherable.Active.Where(g => g != null && g.CanSickle && g.transform.parent != null && g.transform.parent.name.StartsWith("Rumput Ladang")).ToList(); Say($"rumput bisa disabit di ladang {tufts.Count}"); var tuft = tufts.OrderByDescending(g => tufts.Count(o => (o.transform.position - g.transform.position).magnitude < 1.4f)).FirstOrDefault();
            if (Check("rumput ladang ada", tuft != null)) { Check("sabit di tas", Tool(PlayerToolType.Sickle)); Vector3 p = tuft.transform.position; Stand(South(p, .75f), p); yield return .5f; int before = tufts.Count(g => g != null && g.IsAvailable); Use(); yield return .5f; Shot("07_menyabit"); yield return 1.6f; int cut = before - tufts.Count(g => g != null && g.IsAvailable); Check("menyabit rumput", cut > 0, $"{cut} rumpun sekali ayun, barang di tas {had} jadi {Things()}"); }
            // The mouse: the cursor on a plot beside the player, not before them.
            {
                Vector3 spot = field.GridToWorld(gx + 5, gz + 1); Stand(field.GridToWorld(gx + 3, gz + 1), field.GridToWorld(gx + 3, gz + 3)); Tool(PlayerToolType.Hoe); yield return .4f; ToolPointer.DebugPoint = spot; yield return .3f; Use(); yield return 2.4f; ToolPointer.DebugPoint = null;
                Check("mencangkul petak yang ditunjuk kursor", field.TryGetSnapshot(gx + 5, gz + 1, out var aimed) && aimed.State == TileState.Hoed);
            }
            // The farm goes wild: what stands there from the start, what each tool does to it, what forty idle days bring.
            var wild = Object.FindFirstObjectByType<FieldOvergrowth>(); if (Check("ladang liar ada", wild != null))
            {
                string Now() => string.Join(", ", ((FieldOvergrowth.Growth[])System.Enum.GetValues(typeof(FieldOvergrowth.Growth))).Select(k => $"{k} {wild.Count(k)}")); int All() => ((FieldOvergrowth.Growth[])System.Enum.GetValues(typeof(FieldOvergrowth.Growth))).Sum(k => wild.Count(k)); Say("   awal: " + Now()); Check("dari awal sudah ada yang liar", All() > 120);
                Stand(InWorld(new Vector2(300, 420), FarmHigh), InWorld(new Vector2(300, 400), FarmHigh)); yield return 1.2f; Shot("18_ladang_liar");
                WorldGatherable Near(string name) => wild.GetComponentsInChildren<WorldGatherable>().Where(g => g.name == name && g.IsAvailable).OrderBy(g => (g.transform.position - Me.transform.position).sqrMagnitude).FirstOrDefault();
                foreach (var (name, tool) in new[] { ("Kayu Tumbang", PlayerToolType.Axe), ("Batu Liar", PlayerToolType.Hammer), ("Gulma Liar", PlayerToolType.Sickle) })
                {
                    status.RestoreStamina(999f); var thing = Near(name); if (!Check(name + " ada", thing != null)) continue; int bagged = Things(); Tool(tool); Vector3 p = thing.transform.position; Stand(South(p, 1.15f), p); yield return .5f; if (name == "Kayu Tumbang") Shot("19_kayu"); int blows = 0; while (thing != null && thing.IsAvailable && blows < 16) { Use(); blows++; yield return 1.9f; if (blows == 5) { var near = thing.GetInteractionPoint(Me.transform.position + Vector3.up * .6f) - Me.transform.position; Say($"   {name}: jarak {new Vector2(near.x, near.z).magnitude:0.00} tinggi {near.y:0.00}, jalan {PlayerToolApproach.For(Me).IsActive}, terkunci {Me.IsMovementLocked}, petunjuk {WorldInteractionPrompt.IsDisplayedFor(Me.GetComponent<PlayerGatheringTool>())}, boleh {WorldInteractionPrompt.AllowsAction(Me.GetComponent<PlayerGatheringTool>())}, jangkau {PlayerToolApproach.InReach(Me.transform, near + Me.transform.position, .75f, thing.transform)}, sisa {thing.name} {thing.CanHammer}"); } } yield return .6f; Check($"{name} dibersihkan dengan {tool}", (thing == null || !thing.IsAvailable) && Things() > bagged, $"{blows} pukulan, tas bertambah {Things() - bagged}");
                }
                var litter = Near("Sampah Plastik"); if (Check("sampah ada", litter != null)) { int bagged = Things(); Vector3 p = litter.transform.position; Stand(South(p, .9f), p); yield return .5f; Shot("20_sampah"); FieldArea.TryGetAt(p, out var under, out int ux, out int uz); Check("petak bersampah tidak bisa dicangkul", FieldOvergrowth.Blocks(under, ux, uz)); litter.Pull(Me.GetComponent<PlayerGatheringTool>()); yield return .5f; Check("sampah masuk tas", Things() > bagged); }
                // Plots: one planted, one only hoed.
                field.TryHoe(gx + 7, gz); int before = All(); for (int day = 0; day < 40; day++) wild.Tomorrow(); yield return .5f; Say("   40 hari tidak diurus: " + Now()); Check("yang tidak diurus makin liar", All() > before); Check("tanaman tidak diganggu", State(TileState.Planted) == 3); Check("pohon kecil bertambah", wild.Count(FieldOvergrowth.Growth.Tree) > 15); Stand(InWorld(new Vector2(300, 420), FarmHigh), InWorld(new Vector2(300, 400), FarmHigh)); yield return .8f; Shot("21_40_hari");
            }
            // Hammer: the stones have to land in the bag by themselves.
            had = Things(); var rock = WorldGatherable.Active.Where(g => g != null && g.CanHammer && g.Sized && g.MinimumHammerLevel <= 1).OrderBy(g => (g.transform.position - Me.transform.position).sqrMagnitude).FirstOrDefault();
            if (Check("batu ladang ada", rock != null, $"semua {WorldGatherable.Active.Count(g => g != null && g.CanHammer)}")) { Check("palu di tas", Tool(PlayerToolType.Hammer)); Vector3 p = rock.transform.position; Stand(South(p, 1.1f), p); yield return .5f; Shot("08_batu"); int blows = 0; while (rock != null && rock.IsAvailable && blows < 14) { Use(); blows++; yield return 1.9f; } yield return 2f; Check("memecah batu", rock == null || !rock.IsAvailable, blows + " pukulan"); Check("batu masuk tas sendiri", Things() > had, $"{had} jadi {Things()}"); }
            // Axe.
            had = Things(); status.RestoreStamina(999f); var tree = Object.FindObjectsByType<WorldTree>(FindObjectsSortMode.None).Where(t => t.transform.root != null && t.gameObject.name.StartsWith("Pohon Ladang")).OrderBy(t => t.transform.position.z).FirstOrDefault();
            if (Check("pohon ladang ada", tree != null)) { Check("kapak di tas", Tool(PlayerToolType.Axe)); Vector3 p = tree.transform.position; Stand(South(p, 1.25f), p); yield return .5f; Shot("09_pohon"); Say($"   pohon {tree.name} di {tree.transform.position}, pemain {Me.transform.position}, siap ditebang {tree.GrownEnoughToChop}, kapak minimal {tree.MinimumAxeLevel}, tenaga {status.Stamina}"); int blows = 0; while (tree.GrowthState == TreeGrowthState.Standing && !tree.IsTransitioning && blows < 22) { Use(); blows++; for (int i = 0; i < 18 && !tree.IsTransitioning; i++) yield return .1f; } yield return .75f; Shot("10_pohon_roboh"); yield return 2.5f; Check("menebang pohon", tree.GrowthState != TreeGrowthState.Standing, blows + " ayunan"); Check("kayu masuk tas sendiri", Things() > had, $"{had} jadi {Things()}"); Shot("11_tunggul"); }
            Say("tas: " + Bag());

            // Sell box and mailbox by the house.
            clock.SetClockSameDay(17); var box = Object.FindFirstObjectByType<ShippingBin>(); int money = ScoreManager.Instance != null ? ScoreManager.Instance.points : -1, value = 0;
            if (Check("kotak jual ada", box != null)) { yield return 2f; Stand(South(box.transform.position, 1.3f), box.transform.position); yield return .6f; Shot("12_kotak_jual"); bool open = false; for (int i = 0; i < 15 && !open; i++) { open = Press(box); if (!open) yield return .1f; } yield return .5f; Check("kotak jual terbuka", open && ShippingBin.BlocksWorldPointer, $"tombol {open}, layar {ShippingBin.BlocksWorldPointer}, terkunci {Me.IsMovementLocked}, jarak {Vector3.Distance(Me.transform.position, box.transform.position):0.0} m"); int sold = 0; for (int i = 0; i < bag.slots.Count && sold < 2; i++) { var s = bag.GetSlot(i); if (s?.item != null && s.item.equippedTool == PlayerToolType.None && !s.item.IsSeed && s.item.CanSellAtMarket && box.TryDeposit(i, s.count)) sold++; } value = box.PendingEstimatedValue; Check("menaruh barang jualan", sold > 0, $"{sold} jenis, nilai {value} G"); box.ClosePanel(); yield return .4f; }
            var post = Object.FindFirstObjectByType<Mailbox>(); if (Check("kotak surat ada", post != null)) { Stand(South(post.transform.position, 1.2f), post.transform.position); yield return .6f; Shot("13_kotak_surat"); Check("tombol kotak surat muncul", WorldInteractionPrompt.TryGetDisplayedTarget(out var shown, out _, out _) && shown is Component k && k.GetComponentInParent<Mailbox>() != null); }
            clock.SetClockSameDay(20); yield return 1f; Stand(InWorld(HouseDoor + new Vector2(0f, 22f), FarmHigh), InWorld(HouseDoor, FarmHigh)); yield return 1.2f; Shot("14_malam");

            // To bed.
            for (var e = Enter(); e.MoveNext();) yield return e.Current; var bed = Object.FindFirstObjectByType<PlayerBed>(); int today = clock.day;
            if (Check("kasur ada", bed != null))
            {
                var life = Me.GetComponent<PlayerLifeCycle>(); var b = bed.GetComponent<Collider>().bounds; bool shown = false; foreach (var side in new[] { Vector3.right * (b.extents.x + .5f), Vector3.left * (b.extents.x + .5f), Vector3.back * (b.extents.z + .5f) }) { Vector3 p = b.center + side; if (Physics.CheckCapsule(p + Vector3.up * .5f, p + Vector3.up * 1.3f, .25f, ~0, QueryTriggerInteraction.Ignore)) continue; Stand(p + Vector3.up * .2f, b.center); for (int i = 0; i < 12 && !shown; i++) { yield return .1f; shown = Press(bed); } if (shown) break; }
                Check("tombol kasur", shown); yield return .6f; Shot("15_kasur"); if (Check("menu tidur terbuka", BedRestMenu.IsOpen)) BedRestMenu.Instance.Choose(0); for (int i = 0; i < 250 && (i < 10 || life.IsBusy); i++) yield return .1f; Check("tidur sampai pagi", clock.day == today + 1 && clock.hour is >= 5 and <= 8, $"hari {today} jadi {clock.day}, pukul {clock.hour}:{clock.minute:00}"); Check("bisa bergerak lagi", !life.IsBusy && !Me.IsMovementLocked, $"stamina {status.Stamina}/{status.MaxStamina}"); Shot("16_pagi_di_kamar");
            }
            Check("uang jualan masuk", ScoreManager.Instance != null && ScoreManager.Instance.points >= money + value && value > 0, $"{money} jadi {(ScoreManager.Instance != null ? ScoreManager.Instance.points : -1)}");
            exit = Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None).FirstOrDefault(p => p.name != "Pintu Rumah"); if (exit != null) { Vector3 inside = Object.FindObjectsByType<PlayerSpawnPoint>(FindObjectsSortMode.None).Where(s => s.gameObject.scene == exit.gameObject.scene).Select(s => s.transform.position).OrderBy(q => (q - exit.transform.position).sqrMagnitude).DefaultIfEmpty(exit.transform.position + Vector3.forward).First(); Stand(inside, exit.transform.position); for (int i = 0; i < 25 && !Press(exit); i++) yield return .1f; for (int i = 0; i < 80 && (SceneTransitionManager.Instance.IsInsideInterior || SceneTransitionManager.Instance.IsTransitioning); i++) yield return .1f; }
            Check("keluar rumah pagi berikutnya", !SceneTransitionManager.Instance.IsInsideInterior); int grown = 0; for (int k = 0; k < 3; k++) if (field.TryGetSnapshot(gx + k, gz, out var t)) { Say($"   tanaman {k}: {t.State}, tumbuh {t.GrowthDays} hari, tahap {t.GrowthStage}, disiram hari ini {t.WateredToday}"); if (t.GrowthDays > 0f) grown++; } Check("tanaman tumbuh semalam", grown == 3, grown + " dari 3"); Vector3 seen = field.GridToWorld(gx + 1, gz); Stand(South(seen, 1.6f), seen); yield return 1f; Shot("17_tanaman_besok");
            Check("file simpanan asli tidak tersentuh", saves.All(s => File.GetLastWriteTimeUtc(s.Key) == s.Value), saves.Count + " file"); Say("galat di konsol: " + errors);
        }
    }
}
