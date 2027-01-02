using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-pohon" in Temp/WaterPreview: fells a small and a big tree (stump as wide as the trunk, there at once, down quickly), walks behind
// trees (they turn see-through and come back) and through the gate of the hens' yard. Report: pohon.txt, pictures: hari_pohon_*.png.
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static bool Felling => SessionState.GetBool(Key + ".Pohon", false);
        static float WideOf(WorldTree t, string name) { var s = t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name.StartsWith(name)); var r = s != null ? s.GetComponentInChildren<Renderer>(true) : null; return r == null ? -1f : Mathf.Max(r.bounds.size.x, r.bounds.size.z); }
        static IEnumerator Trees_()
        {
            yield return 2f; TimeManager.Instance?.SetClockSameDay(11);
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("tampilan")) { for (var e = Looks_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("stasiun")) { for (var e = Station_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("bawaan")) { for (var e = Carry_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("tanam")) { for (var e = Crops_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("rapi")) { for (var e = Neat_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("karakter")) { for (var e = Parts_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("alat")) { for (var e = Tools_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu")) && System.IO.File.ReadAllText(System.IO.Path.Combine(Folder, "hanya-menu")).Contains("buat")) { for (var e = Make_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-menu"))) { for (var e = Menu_(); e.MoveNext();) yield return e.Current; yield break; }
            if (System.IO.File.Exists(System.IO.Path.Combine(Folder, "hanya-suara"))) { for (var e = Sounds_(); e.MoveNext();) yield return e.Current; yield break; }
            var all = WorldTree.Active.Where(t => t != null && t.GrowthState == TreeGrowthState.Standing && t.GrownEnoughToChop && t.MinimumAxeLevel <= 1).ToList(); float High_(WorldTree t) => t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds.size.y).DefaultIfEmpty(0f).Max();
            var ordered = all.OrderBy(High_).ToList(); Say($"pohon bisa ditebang {all.Count}"); int n = 0;
            foreach (var tree in new[] { ordered.FirstOrDefault(), ordered.ElementAtOrDefault(ordered.Count / 2), ordered.LastOrDefault() }.Distinct())
            {
                if (!Check("ada pohon", tree != null)) continue; n++; Vector3 p = tree.transform.position; float high = High_(tree); Stand(South(p, 1.3f), p); yield return .6f; Shot($"pohon_{n}a_berdiri");
                int hits = 0; while (!tree.IsTransitioning && tree.GrowthState == TreeGrowthState.Standing && hits < 30) { tree.Chop(1); hits++; yield return .12f; }
                bool stump = tree.GetComponentsInChildren<Transform>().Any(x => x.name.StartsWith("Stump")); float began = Time.time; Shot($"pohon_{n}b_tumbang"); while (tree.IsTransitioning && Time.time - began < 4f) yield return .02f; float took = Time.time - began; yield return .3f; Shot($"pohon_{n}c_tunggul"); float wide = WideOf(tree, "Stump");
                Check($"{tree.name} ({high:0.0} m): tunggul muncul saat tumbang", stump); Check("   cepat rebah", took < 1.1f, $"{took:0.00} detik"); Check("   tunggul pas", wide > .05f && wide < Mathf.Clamp(high * .24f, .5f, 1.6f), $"lebar {wide:0.00} m"); yield return .5f;
            }
            // One sweep of the sickle, one sound.
            var tufts = WorldGatherable.Active.Where(g => g != null && g.CanSickle && g.transform.parent != null && g.transform.parent.name.StartsWith("Rumput Ladang")).ToList(); var mown = tufts.OrderByDescending(g => tufts.Count(o => (o.transform.position - g.transform.position).magnitude < 1.4f)).Take(3).ToList(); var heard = new System.Collections.Generic.List<string>(); void Hear(FarmEffect e) => heard.Add(e.ToString()); FarmActionEffects.Heard += Hear; int fallen = 0; void Fell(FarmEffect e, Vector3 _) { if (e == FarmEffect.Sickle) fallen++; } FarmActionEffects.Emitted += Fell;
            foreach (var g in mown.Where(g => g != null && g.CanSickle)) { if (!Tool(PlayerToolType.Sickle)) break; Vector3 p = g.transform.position; Stand(South(p, .75f), p); yield return .5f; int before = tufts.Count(x => x != null && x.IsAvailable); heard.Clear(); fallen = 0; Use(); yield return 2f; int cut = before - tufts.Count(x => x != null && x.IsAvailable); Check("tiap rumput satu bunyi, tanpa bunyi depan", heard.Count == fallen && heard.All(h => h == "Sickle") && cut > 0, $"{cut} rumpun, bunyi: {string.Join(", ", heard)}"); }
            // The other tools: one use, one sound.
            var status = Me.GetComponent<PlayerStatusSystem>(); Me.GetComponent<WateringCanSystem>().Refill(); FieldArea.TryGetAt(InWorld(new Vector2(330, 392), FarmHigh), out var field, out int gx, out int gz);
            var rock = WorldGatherable.Active.Where(g => g != null && g.CanHammer && g.Sized && g.MinimumHammerLevel <= 1).OrderBy(g => (g.transform.position - Me.transform.position).sqrMagnitude).FirstOrDefault(); var trunk = WorldTree.Active.Where(t => t != null && t.name.StartsWith("Pohon Ladang") && t.GrowthState == TreeGrowthState.Standing && t.GrownEnoughToChop && t.MinimumAxeLevel <= 1).OrderByDescending(High_).FirstOrDefault();
            foreach (var (tool, at, far, want) in new[] { (PlayerToolType.Hoe, field.GridToWorld(gx, gz), 1f, "Hoe"), (PlayerToolType.WateringCan, field.GridToWorld(gx, gz), 1f, "Water"), (PlayerToolType.Hammer, rock.transform.position, 1.1f, "Hammer"), (PlayerToolType.Axe, trunk.transform.position, 1.25f, "Axe") })
            { status.RestoreStamina(999f); if (!Check(tool + " di tas", Tool(tool))) continue; Stand(South(at, far), at); yield return .6f; heard.Clear(); Use(); yield return 2.4f; Check($"sekali pakai {tool} satu bunyi", heard.Count == 1 && heard[0].StartsWith(want), string.Join(", ", heard)); }
            var clips = AssetDatabase.LoadAssetAtPath<FarmActionEffectsCatalog>(Root + "/Resources/Effects/FarmActionEffects.asset"); foreach (var (effect, longest) in new[] { (FarmEffect.Axe, .03f), (FarmEffect.Hammer, .03f), (FarmEffect.HammerBreak, .03f), (FarmEffect.Hoe, .03f), (FarmEffect.Shear, .03f), (FarmEffect.Water, .03f), (FarmEffect.Sickle, .06f), (FarmEffect.FishCast, .06f) }) { var c = clips.Audio(effect).clip; var (lead, blow) = FarmActionEffects.TimesOf(c); Check($"suara {c.name} langsung terdengar", c.length > .1f && blow - lead <= longest, $"{(blow - lead) * 1000f:0} ms, panjang {c.length:0.00} s"); }
            FarmActionEffects.Heard -= Hear; FarmActionEffects.Emitted -= Fell;
            // Behind the trees of the island.
            var group = Object.FindFirstObjectByType<VeiledTrees>(); int tried = 0, seen = 0, back = 0;
            if (Check("pohon pulau terdaftar", group != null && group.trees.Length > 100, group == null ? "" : group.trees.Length + " pohon"))
                foreach (var t in group.trees.Where(t => t != null).OrderBy(t => Mathf.Sin(t.position.x * 12.7f)).Take(14))
                {
                    Vector3 p = t.position; Vector3? back_ = null; foreach (float away in new[] { 1.5f, 2.5f, 3.5f, 4.5f, 6f }) if (TrulyHidden(t, p + Vector3.forward * away, -Camera.main.transform.forward) > .8f) { back_ = p + Vector3.forward * away; break; }
                    if (back_ == null) { Say($"   {t.name}: tidak pernah menutupi pemain"); continue; } Stand(back_.Value, back_.Value + Vector3.forward); yield return .9f; tried++; if (TreeVeil.Count > 0) seen++; else Say($"   tidak tembus: {t.name} di {p}"); if (tried <= 5) Shot("pohon_tembus" + tried);
                    Stand(HouseFront(), HouseFront() + Vector3.back); yield return .8f; if (TreeVeil.Count == 0) back++;
                }
            Check("pohon jadi tembus pandang", seen == tried && tried > 0, $"{seen} dari {tried}"); Check("pohon kembali utuh", back == tried, $"{back} dari {tried}");
            // Beside and in front of the trees: whole as long as the player is in plain view. Compared with the real triangles.
            var veil = Object.FindFirstObjectByType<TreeVeil>(); var body = Object.FindFirstObjectByType<PlayerController>().transform; Vector3 eyes = -Camera.main.transform.forward; int plain = 0, wrong = 0, covered = 0, missed = 0, shot = 0;
            var near = group.trees.Where(t => t != null).Select(t => (Component)t).OrderBy(t => Mathf.Sin(t.transform.position.x * 7.3f)).Take(12).Concat(WorldTree.Active.Where(t => t != null && t.GrowthState == TreeGrowthState.Standing && High_(t) > 5f).Take(8)).ToList();
            foreach (var t in near)
            {
                foreach (var off in new[] { new Vector2(-1.4f, -.2f), new Vector2(1.4f, -.2f), new Vector2(0f, -1.2f), new Vector2(-2.5f, .5f), new Vector2(2.5f, .5f), new Vector2(0f, 1.5f), new Vector2(0f, 3.5f), new Vector2(-1.5f, 3f), new Vector2(1.5f, 5f) })
                {
                    Vector3 at = t.transform.position + new Vector3(off.x, 0f, off.y), was = body.position; float truth = TrulyHidden(t, at, eyes); body.position = at; float says = veil.Hidden(t); body.position = was;
                    if (truth <= .15f) { plain++; if (says > .4f) { wrong++; Say($"   pudar padahal terlihat: {t.name} {off} sebenarnya {truth:0.00} dikira {says:0.00}"); } } else if (truth >= .85f) { covered++; if (says <= .4f) { missed++; Say($"   tertutup tapi tidak pudar: {t.name} {off} sebenarnya {truth:0.00} dikira {says:0.00}"); } }
                }
                yield return .02f;
            }
            Check("pohon tetap utuh kalau pemain terlihat", plain > 10 && wrong <= plain * .05f, $"salah {wrong} dari {plain}"); Check("pohon pudar kalau pemain tertutup", covered > 10 && missed <= covered * .12f, $"terlewat {missed} dari {covered}");
            foreach (var t in near.Where(t => t is WorldTree).Take(3)) { Vector3 p = t.transform.position, at = p + new Vector3(-1.4f, 0f, -.2f); Stand(at, at + Vector3.back); yield return .9f; Say($"   di samping {t.name}: pudar {veil.Shows(t)}, tertutup {veil.Hidden(t):0.00}"); Shot("pohon_samping" + ++shot); }
            // The gate.
            var gate = Object.FindFirstObjectByType<YardGate>();
            if (Check("pintu kandang ada", gate != null)) { Vector3 g = gate.transform.position; Stand(g + Vector3.back * 4f, g); yield return 1f; Check("pintu tertutup", gate.stop.enabled); Shot("pohon_kandang1"); Stand(g + Vector3.back * 1.2f, g); yield return .9f; Check("pintu terbuka", !gate.stop.enabled); Shot("pohon_kandang2"); Stand(g + Vector3.forward * 2.6f, g); yield return 1f; Check("pintu menutup lagi", gate.stop.enabled); }
            foreach (var (x, y, n_) in new[] { (584f, 786f, 1), (592f, 682f, 2), (664f, 682f, 3) }) { Vector3 h = InWorld(new Vector2(x, y), 8f); if (Physics.Raycast(h + Vector3.up * 20f, Vector3.down, out var g_, 60f, ~(1 << 4), QueryTriggerInteraction.Ignore)) h = g_.point; Stand(h, h + Vector3.forward); yield return 1.6f; Shot("pohon_asap" + n_); }
            var arena = GameObject.Find("Arena"); if (!Check("arena ada", arena != null)) yield break; Vector3 mid = arena.transform.position; Stand(mid, mid + Vector3.forward); yield return 1f; for (int i = 0; i < 3; i++) { Shot("pohon_panji" + i); yield return .4f; }
        }
        /// <summary>The sounds of the list: every file there, and each heard when the thing happens.</summary>
        static IEnumerator Sounds_()
        {
            var heard = new System.Collections.Generic.List<string>(); void Hear(string s) => heard.Add(s); HuntSounds.Heard += Hear; var status = Me.GetComponent<PlayerStatusSystem>();
            foreach (string name in new[] { "Langkah/Rumput", "Langkah/Tanah", "Langkah/Pasir", "Langkah/Kayu", "Langkah/Batu", "Langkah/Air", "Langkah/Salju", "Hewan/Kuda Ringkik", "Hewan/Kuda Jalan", "Hewan/Kuda Lari", "Hewan/Anjing", "Hewan/Anjing Merintih", "Hewan/Kucing", "Hewan/Babi Hutan", "Hewan/Babi Hutan Jerit", "Hewan/Serigala Gigit", "Hewan/Buaya Desis", "Hewan/Buaya Gigit", "Hewan/Buaya Ciprat", "Pemain/Makan", "Pemain/Kena", "Pemain/Pingsan", "Pemain/Siulan", "Pemain/Lonceng", "Suasana/Ranting", "Suasana/Ombak", "UI/Koin", "UI/Peti Buka", "UI/Peti Tutup", "Fishing/Lempar", "Fishing/Gulung Senar", "Fishing/Ikan Terangkat", "Berburu/Growl", "Berburu/Collect", "Berburu/Clang", "Berburu/Chirp", "Musik/music_summer_day", "Musik/music_summer_night" }) if (HuntSounds.Recorded(name) == null) Check("file suara " + name, false);
            // What is underfoot, all over the island.
            var kinds = new SortedDictionary<string, int>(); var built = new SortedDictionary<string, int>();
            for (float x = 20f; x < 1400f; x += 22f) for (float y = 20f; y < 1100f; y += 22f)
            { Vector3 h = InWorld(new Vector2(x, y), 8f); if (!Physics.Raycast(h + Vector3.up * 30f, Vector3.down, out var g, 90f, ~(1 << 4), QueryTriggerInteraction.Ignore)) continue; string k = FootstepAudio.GroundUnder(g.point); kinds[k] = kinds.TryGetValue(k, out int n) ? n + 1 : 1; if (k is "Kayu" or "Batu" && g.collider is not TerrainCollider) { string who = k + ":" + g.collider.name; built[who] = built.TryGetValue(who, out int m) ? m + 1 : 1; } }
            Say("   tanah di pulau: " + string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}"))); Say("   benda: " + string.Join(", ", built.OrderByDescending(k => k.Value).Take(40).Select(k => $"{k.Key} {k.Value}"))); Check("jenis langkah dikenali", kinds.ContainsKey("Rumput") && kinds.ContainsKey("Tanah") && kinds.ContainsKey("Pasir") && kinds.ContainsKey("Batu"));
            Stand(HouseFront(), HouseFront() + Vector3.back); yield return .4f; int steps = FootstepAudio.Steps; Vector3 began_ = Me.transform.position; for (var e = Walk(InWorld(new Vector2(372, 336), FarmHigh), "tes langkah"); e.MoveNext();) yield return e.Current; for (var e = Walk(HouseFront(), "tes langkah balik"); e.MoveNext();) yield return e.Current; float far_ = (InWorld(new Vector2(372, 336), FarmHigh) - began_).magnitude * 2f; Check("langkah terdengar saat berjalan", FootstepAudio.Steps - steps >= far_ / .91f * .7f, $"{FootstepAudio.Steps - steps} langkah untuk {far_:0.0} m, terakhir di {FootstepAudio.LastGround}");
            // Body, purse and chest.
            heard.Clear(); status.TakeDamage(6f); yield return .3f; Check("suara kena serang", heard.Contains("Pemain/Kena"), string.Join(", ", heard));
            var food = AssetDatabase.FindAssets("t:ItemSO", new[] { Root + "/Resources/Items" }).Select(g => AssetDatabase.LoadAssetAtPath<ItemSO>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(i => i != null && !i.increasesStaminaTier && !i.IsRawFood && i.healthRestore > 0f); var eat = Me.GetComponent<PlayerEatingSystem>(); if (food != null && eat != null) { Me.GetComponent<Inventory>().Add(food, 1); heard.Clear(); bool ate = eat.TryEat(food); yield return .3f; Check("suara makan", ate && heard.Contains("Pemain/Makan"), $"{food.itemName} {ate}"); } else Say("   tidak ada makanan untuk dites");
            if (ScoreManager.Instance != null) { heard.Clear(); ScoreManager.Instance.points += 5; yield return .3f; Check("suara koin", heard.Contains("UI/Koin")); }
            var bin = Object.FindFirstObjectByType<ShippingBin>(); if (bin != null) { Stand(South(bin.transform.position, 1.3f), bin.transform.position); yield return .5f; heard.Clear(); StorageChestUI.Show(bin); yield return .5f; bool open = StorageChestUI.IsOpen; if (open) StorageChestUI.Instance.Close(); yield return .5f; Check("suara peti dibuka dan ditutup", heard.Contains("UI/Peti Buka") && heard.Contains("UI/Peti Tutup"), $"terbuka {open}: {string.Join(", ", heard)}"); }
            // Weather.
            var sky = Object.FindFirstObjectByType<WeatherSystem>(); if (Check("sistem cuaca ada", sky != null))
            {
                Stand(HouseFront(), HouseFront() + Vector3.back); foreach (var (kind, word) in new[] { (WeatherType.Drizzle, "gerimis"), (WeatherType.Rain, "hujan"), (WeatherType.HeavyRain, "deras"), (WeatherType.Blizzard, "salju"), (WeatherType.Cyclone, "angin") })
                { sky.SetDebugWeather(kind); yield return 4f; string now = WorldAudio.Report; var m = System.Text.RegularExpressions.Regex.Match(now, @"\b" + word + @" (\d+[.,]\d+)"); Check("suara " + kind, m.Success && float.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) > .05f, now); }
                sky.SetDebugWeather(WeatherType.Sunny); yield return 1f;
            }
            // A horse, brought here for the test only.
            var mare = AssetDatabase.FindAssets("t:Prefab", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.Contains("orse") || p.Contains("Kuda")).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(p => p != null && p.TryGetComponent(out PersonalAnimal a) && a.Species == CompanionSpecies.Horse);
            if (mare == null) Say("   tidak ada prefab kuda untuk dites");
            else
            {
                var go = Object.Instantiate(mare, Me.transform.position + Vector3.right * 1.5f, Quaternion.identity); yield return 1f; heard.Clear(); bool up = go.GetComponent<PersonalAnimal>().TryMount(Me.GetComponent<PlayerController>()); yield return 2.5f; if (!up) Say("   kuda tes tidak bisa dinaiki, suaranya belum dites");
                else { Check("suara kuda meringkik", heard.Contains("Hewan/Kuda Ringkik")); string hooves = "-"; for (int i = 0; i < 40 && hooves == "-"; i++) { go.transform.position += Vector3.left * .12f; yield return .02f; hooves = LifeSounds.Hooves; } Check("suara derap kuda", hooves != "-", hooves); }
            }
            HuntSounds.Heard -= Hear;
        }
        static Vector3 HouseFront() => InWorld(HouseDoor + new Vector2(0f, 16f), FarmHigh + .1f);
    }
}
