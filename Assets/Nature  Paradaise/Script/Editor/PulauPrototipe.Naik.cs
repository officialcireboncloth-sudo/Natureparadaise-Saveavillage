using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-naik" in Temp/WaterPreview: buys furniture and has the house enlarged from level 1 to 5 at the counter of the building shop,
// walks in on every level and looks whether only what was bought stands there. Report: naik.txt, pictures: hari_naik_*.png.
internal static partial class PulauPrototipe
{
    static partial class FullDay
    {
        static IEnumerator Leave()
        {
            var exit = Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None).FirstOrDefault(p => p.name != "Pintu Rumah"); if (!Check("pintu keluar ada", exit != null)) yield break; bool pressed = false;
            for (int i = 0; i < 30 && !pressed; i++) { pressed = Press(exit); if (!pressed) { if (i == 5) Stand(exit.transform.position + (Me.transform.position - exit.transform.position).normalized, exit.transform.position); yield return .1f; } } Check("keluar rumah", pressed); for (int i = 0; i < 80 && (SceneTransitionManager.Instance.IsInsideInterior || SceneTransitionManager.Instance.IsTransitioning); i++) yield return .1f; yield return .4f;
        }
        static void Screen_(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "hari_naik_" + name + ".png"));
        /// <summary>Which sets stand in the room that is open now.</summary>
        static string Standing() => string.Join(",", Object.FindObjectsByType<HouseFurnishingSet>(FindObjectsSortMode.None).Where(s => s.pieces.All(p => p != null && p.activeInHierarchy)).Select(s => s.id).OrderBy(s => s));

        static IEnumerator Enlarge()
        {
            errors = 0; var clock = TimeManager.Instance; var house = PlayerHouseController.Instance; var shop = Object.FindFirstObjectByType<HouseShop>(); var bag = Me.GetComponent<Inventory>(); if (!Check("toko rumah dan rumah ada", shop != null && house != null)) yield break; Object.FindFirstObjectByType<WeatherSystem>()?.SetDebugWeather(WeatherType.Sunny); clock.SetClockSameDay(10);
            // The counter itself.
            Stand(South(shop.transform.position, 1.8f), shop.transform.position); yield return 1f; Shot("naik_toko"); bool pressed = false; for (int i = 0; i < 20 && !pressed; i++) { pressed = Press(shop); if (!pressed) yield return .1f; } Check("tombol toko bangunan", pressed && shop.IsOpen, $"jarak {(Me.transform.position - shop.transform.position).magnitude:0.0} m"); if (!shop.IsOpen) shop.Open(); yield return .5f; Screen_("menu_rumah"); yield return .5f;
            int gold = ScoreManager.Instance.points; if (gold > 0) ScoreManager.Instance.TrySpendPoints(gold, "tes"); shop.Page(true); shop.Choose(0); Check("tanpa uang ditolak", !shop.Order() && !house.Owns("rug")); ScoreManager.Instance.AddPoints(60000, "tes"); gold = ScoreManager.Instance.points; Check("beli karpet", shop.Order() && house.Owns("rug") && ScoreManager.Instance.points == gold - 100, $"{gold} jadi {ScoreManager.Instance.points}"); gold = ScoreManager.Instance.points;
            Check("tidak bisa beli dua kali", !shop.Order() && ScoreManager.Instance.points == gold); shop.Choose(4); Check("dapur ditolak di level 1", !shop.Order() && !house.Owns("kitchen")); yield return .3f; Screen_("menu_isi"); yield return .5f; shop.Close(); Check("menu tertutup, bisa bergerak", !shop.IsOpen && !Me.IsMovementLocked);
            string[] buy = { "", "", "fridge", "sofa,kitchen", "aquarium,study", "dining" }; string expected = "rug";
            for (int level = 1; level <= 5; level++)
            {
                if (level > 1)
                {
                    foreach (var cost in BuildingCostUtility.Aggregate(house.NextLevel)) bag.Add(cost.Key, cost.Value); shop.Open(); shop.Page(false); shop.Choose(level - 1); bool ordered = shop.Order(); Check($"pesan rumah Lv.{level}", ordered && house.IsUnderConstruction, ordered ? "" : string.Join(", ", BuildingCostUtility.Aggregate(house.NextLevel).Select(c => $"{c.Key.itemName} {bag.GetCount(c.Key)}/{c.Value}"))); if (shop.IsOpen) shop.Close(); if (!ordered) yield break;
                    clock.SetClockSameDay(12); yield return .4f; if (level == 2) { Stand(InWorld(HouseDoor + new Vector2(0f, 30f), FarmHigh), InWorld(HouseDoor, FarmHigh)); yield return .8f; Shot("naik_dibangun"); }
                    int from = clock.day; for (int i = 0; i < 40 && house.IsUnderConstruction; i++) { clock.SetClockSameDay(17); yield return .15f; if (house.IsUnderConstruction) clock.AdvanceToNextDay(8); yield return .2f; } for (int i = 0; i < 60 && house.IsUnderConstruction; i++) yield return .2f; Check($"rumah Lv.{level} selesai", house.CurrentLevel == level && !house.IsUnderConstruction, $"{clock.day - from} hari, {house.Construction?.Status}"); if (house.CurrentLevel != level) yield break;
                    foreach (string id in buy[level].Split(',')) { Check("beli " + id, HouseFurnishing.TryBuy(id, out string why), why ?? ""); expected += "," + id; }
                }
                clock.SetClockSameDay(11); Stand(InWorld(HouseDoor + new Vector2(0f, 30f), FarmHigh), InWorld(HouseDoor, FarmHigh)); yield return 1f; Shot($"naik_rumah_{level}"); var door = Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None).First(p => p.name == "Pintu Rumah");
                // Up the steps on foot.
                for (var e = Walk(door.transform.position + Vector3.back * .3f, $"naik tangga Lv.{level}"); e.MoveNext();) yield return e.Current; for (var e = Enter(); e.MoveNext();) yield return e.Current; yield return .6f; string stands = Standing(), want = string.Join(",", expected.Split(',').OrderBy(s => s)); Check($"isi rumah Lv.{level} sesuai yang dibeli", stands == want, $"ada [{stands}], harus [{want}]"); Shot($"naik_isi_{level}"); for (var e = Leave(); e.MoveNext();) yield return e.Current;
            }
            // What is written down comes back.
            var kept = JsonUtility.FromJson<PlayerHouseSaveData>(JsonUtility.ToJson(house.Capture())); house.Restore(kept); Check("level dan isi rumah ikut tersimpan", house.CurrentLevel == 5 && expected.Split(',').All(house.Owns)); clock.SetClockSameDay(20); Stand(InWorld(HouseDoor + new Vector2(0f, 30f), FarmHigh), InWorld(HouseDoor, FarmHigh)); yield return 1.2f; Shot("naik_malam"); Say("galat di konsol: " + errors);
        }
    }
}
