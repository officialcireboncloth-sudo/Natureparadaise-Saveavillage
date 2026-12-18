using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Builds fishing data from Nature_Paradise_43_Fishing_Data (sheet "Data Tangkapan"): fish items and definitions,
// fish book portraits, bait kinds, junk weights and legendary offerings (assets), and fish zones + spot ids in Map
// (scene, left unsaved for the user). Rerunnable: existing assets are updated, not duplicated.
internal static class FishingDataBuilder
{
    const string Root = "Assets/Nature  Paradaise/";
    const string ItemFolder = Root + "Resources/Items/Fish";
    const string FishFolder = Root + "Resources/Fishing";
    const string BaitFolder = Root + "Resources/Items/Fishing/Bait";
    const string PortraitFolder = Root + "Resources/UI/FishBook/Portraits";
    const string PackPrefabs = Root + "Pack/Underwater life deluxe/Prefabs/Animals/";

    // No, name, habitat, min kg, max kg, price, zone, island, chance, best chance, best start, best end, difficulty,
    // prefab, existing asset to reuse (empty = new).
    static readonly string[] Rows =
    {
        "1|Carp|Lake|0.2|10|100|-|-|0.15|0.25|17|19|Mudah|Carp_prefab|River Carp",
        "2|Koi|Lake|0.15|7|350|-|-|0.07|0.12|9|11|Sedang|Koi_prefab|Koi",
        "3|Oreochromis|Lake|0.08|2|80|-|-|0.18|0.30|12|14|Mudah|Oreochromis_prefab|Tilapia",
        "4|Perch Fish|Lake|0.04|1.5|140|C-L01|C|0.13|0.22|16|18|Mudah|Perch_fish_prefab|Perch",
        "5|Rainbow Cichlid|Lake|0.003|0.04|220|C-L02|C|0.11|0.18|10|12|Mudah|Rainbow_cichlid_prefab|",
        "6|Discus|Lake|0.02|0.25|300|C-L01|C|0.07|0.12|9|11|Sedang|Discus_v1_prefab|",
        "7|Frontosa|Lake|0.04|0.9|400|C-L03|C|0.04|0.08|20|22|Sulit|Frontosa_prefab|",
        "8|Gold Redeye|Lake|0.003|0.035|450|C-L04|C|0.03|0.06|17|19|Sulit|Gold_redeye_fish_prefab|",
        "9|Nimbochromis|Lake|0.02|0.35|320|C-L02|C|0.09|0.15|11|13|Sedang|Nimbochromis_prefab|",
        "10|Trewavas Cichlid|Lake|0.008|0.08|280|C-L02|C|0.11|0.18|13|15|Sedang|Trewavas_cichlid_prefab|",
        "11|Red Eye Fish|River|0.003|0.035|70|C-R01|C|0.17|0.28|9|11|Mudah|Red_eye_fish_prefab|",
        "12|Black Redeye Fish|River|0.003|0.035|110|C-R02|C|0.13|0.22|11|13|Mudah|Black_redeye_fish_prefab|",
        "13|Trout|River|0.1|3.5|200|C-R03|C|0.10|0.18|17|19|Sedang|Trout_prefab|",
        "14|Pike|River|0.3|10|300|C-R04|C|0.07|0.12|16|18|Sulit|Pike_prefab|Pike",
        "15|Peacock Bass|River|0.25|5|350|C-R02|C|0.09|0.15|9|11|Sulit|Peacock_bass_prefab|",
        "16|Piranha|River|0.08|1|400|C-R05|C|0.11|0.18|16|18|Sedang|Piranha_prefab|",
        "17|Salmon|River|1|10|450|C-R03|C|0.06|0.10|18|20|Sulit|Salmon_prefab|",
        "18|Electric Catfish|River|0.2|8|650|C-R01|C|0.03|0.07|0|2|Sangat sulit|Electric_catfish_prefab|",
        "19|Arapaima|River|4|90|1200|C-R04|C|0.01|0.03|17|19|Ekstrem|Arapaima_prefab|",
        "20|Mackerel|Sea|0.08|0.9|90|A-S01|A|0.18|0.30|17|19|Mudah|Mackerel_prefab|Mackerel",
        "21|Black Spotted Grunt|Sea|0.05|1|130|A-S02|A|0.13|0.22|19|21|Mudah|Black_spotted_grunt_prefab|",
        "22|Siganus|Sea|0.06|0.8|150|B-S01|B|0.15|0.25|12|14|Mudah|Siganus_prefab|",
        "23|Siganus Guttatus|Sea|0.15|1.8|200|B-S02|B|0.12|0.20|9|11|Sedang|Siganus_guttatus_prefab|",
        "24|Siganus Javus|Sea|0.15|1.5|220|B-S03|B|0.11|0.18|11|13|Sedang|Siganus_javus_prefab|",
        "25|Clownfish|Sea|0.001|0.025|250|A-S03|A|0.09|0.15|10|12|Sedang|Clownfish_prefab|",
        "26|Butterfly Fish|Sea|0.01|0.2|280|A-S03|A|0.09|0.15|12|14|Sedang|Butterfly_fish_prefab|",
        "27|Foureye Butterfly Fish|Sea|0.01|0.08|350|A-S04|A|0.06|0.10|9|11|Sulit|Foureye_butterfly_fish_prefab|",
        "28|Yellow Tang|Sea|0.01|0.2|300|B-S01|B|0.09|0.15|13|15|Sedang|Yellowtang_prefab|",
        "29|Powderblue Tang|Sea|0.02|0.3|400|B-S02|B|0.06|0.10|10|12|Sulit|Powderblue_tang_prefab|",
        "30|Moorish Idol|Sea|0.02|0.25|450|C-S01|C|0.04|0.08|9|11|Sulit|Moorish_idol_prefab|",
        "31|Mandarin Fish|Sea|0.001|0.006|550|C-S01|C|0.02|0.05|17|19|Sulit|Mandarin_fish_v1_prefab|",
        "32|Emperor Angelfish|Sea|0.08|1.2|600|C-S02|C|0.04|0.07|12|14|Sulit|Emperor_angelfish_prefab|",
        "33|Orangespine Unicornfish|Sea|0.15|3.5|500|C-S02|C|0.07|0.12|11|13|Sulit|Orangespine_unicron_fish_prefab|",
        "34|Atlantic Cod|Sea|0.4|10|350|C-S03|C|0.09|0.15|21|23|Sulit|Atlantic_cod_prefab|",
        "35|Barracuda|Sea|0.3|20|700|C-S04|C|0.05|0.10|16|18|Sangat sulit|Barracuda_prefab|",
        "36|Mahi Mahi|Sea|1.5|25|900|AB-S01|AB|0.03|0.07|9|11|Sangat sulit|Mahi_mahi_prefab|Mahi-mahi",
        "37|Great White Shark|Sea|80|800|2500|C-S04|C|0.003|0.01|19|21|Ekstrem|Great_white_shark_prefab|",
    };

    // Zone id, name, island, water, x, z, radius. Positions read off the top-down map; snapped to the nearest
    // water of the right kind when built.
    static readonly string[] Zones =
    {
        "A-S01|Dermaga Pelabuhan|A|Ocean|588|162|35",
        "A-S02|Pantai Mercusuar|A|Ocean|200|350|40",
        "A-S03|Karang Barat Mercusuar|A|Ocean|192|275|35",
        "A-S04|Karang Utara Pulau A|A|Ocean|480|442|40",
        "AB-S01|Selat Laut Lepas A-B|AB|Ocean|225|456|40",
        "B-S01|Pesisir Selatan Pulau B|B|Ocean|222|515|40",
        "B-S02|Pesisir Timur Pulau B|B|Ocean|405|600|40",
        "B-S03|Pesisir Barat Pulau B|B|Ocean|55|638|40",
        "C-S01|Karang Dangkal Pantai Liar|C|Ocean|-35|755|40",
        "C-S02|Karang Sisi Timur Pulau C|C|Ocean|288|900|40",
        "C-S03|Laut Dalam Utara Pulau C|C|Ocean|108|1342|45",
        "C-S04|Laut Lepas Timur Pulau C|C|Ocean|296|1088|45",
        "C-L01|Selatan Danau Pegunungan|C|Lake|-30|903|25",
        "C-L02|Timur Danau Pegunungan|C|Lake|6|945|25",
        "C-L03|Tengah Danau Pegunungan|C|Lake|-33|943|18",
        "C-L04|Barat Danau Pegunungan|C|Lake|-72|945|25",
        "C-R01|Sungai Hilir Hutan Bambu|C|River|45|822|32",
        "C-R02|Sungai Tengah Hutan Lebat|C|River|120|880|30",
        "C-R03|Bawah Air Terjun Danau|C|River|40|972|30",
        "C-R04|Lubuk Hutan Lebat|C|River|141|948|28",
        "C-R05|Sungai Area Berburu|C|River|158|1035|35",
    };

    // Legendary offerings (sesajen), by fish asset name -> item asset name.
    static readonly string[] Offerings =
    {
        "Mangrove Rootwhisker|Spire Snail", "Fossilwake Gar|Duck Egg", "Giant Fish Kompasp|Ostrich Egg",
        "Sunpetal Koi|Sunflower", "Quartzback|Mountain Moss", "Galestrike Marlin|Goose Egg",
        "Coral Bastion|Ramshorn Snail", "Orchid Ambusher|Marigold", "Rustjaw Goliath|Durian Fruit",
        "Twinwick Gulper|Moonflower", "Jadecrest Ribbonfish|Sacred Flower", "Amethyst Rift Eel|Lake Snail",
        "Cinderfan Lionfish|Egg",
    };

    // Junk weights (relative; the junk share of a cast is 12% before bait).
    static readonly string[] Junk =
    {
        "Tin Can|4", "Plastic Bag|3", "Empty Bottle|2", "Old Sock|2", "Twig|1", "Old Boot|0.5", "Old Slipper|0.5", "Fish Bone|0.5",
    };

    // Spot ids lost in the merge, by location name (from main's Map.unity).
    static readonly string[] SpotIds =
    {
        "Pesisir Selatan Pulau C|pulau-c-pesisir-selatan", "Tepi Sungai Pulau A|pulau-a-sungai-bakau",
        "Teluk Berbatu Pulau C|pulau-c-teluk-berbatu", "Tanjung Timur Pulau B|pulau-b-tanjung-timur",
        "Selat Timur Pulau C|pulau-c-selat-timur", "Pesisir Utara Pulau B|pulau-b-pesisir-utara",
        "Teluk Dangkal Pulau B|pulau-b-teluk-dangkal", "Pesisir Tebing Barat Pulau C|pulau-c-tebing-barat",
        "Pesisir Utara Pulau C|pulau-c-pesisir-utara", "Ceruk Sungai Desa Pulau A|pulau-a-ceruk-desa",
        "Muara Pulau B|pulau-b-muara", "Danau Pegunungan Pulau C|pulau-c-danau-pegunungan",
    };

    internal static bool TryRun(string folder)
    {
        string data = Path.Combine(folder, "request-ikan43");
        if (File.Exists(data)) { File.Delete(data); File.WriteAllText(Path.Combine(folder, "ikan43.txt"), BuildAssets()); return true; }
        string test = Path.Combine(folder, "request-ujiikan");
        if (File.Exists(test)) { File.Delete(test); File.WriteAllText(Path.Combine(folder, "ujiikan.txt"), Simulate()); return true; }
        string castTest = Path.Combine(folder, "request-ujilempar");
        if (File.Exists(castTest))
        {
            File.Delete(castTest);
            // From each zone, walk to the nearest dry shore, stand there facing the water and cast.
            var sb = new StringBuilder();
            var player = new GameObject("CastTester") { hideFlags = HideFlags.HideAndDontSave };
            FishingWaterSurface.Invalidate();
            foreach (FishingArea area in Object.FindObjectsByType<FishingArea>(FindObjectsSortMode.None).OrderBy(a => a.ZoneId))
            {
                Vector3 c = area.transform.position;
                bool done = false;
                for (float r = 2f; r <= 60f && !done; r += 1f)
                    for (int k = 0; k < 24 && !done; k++)
                    {
                        float a = k * Mathf.PI * 2f / 24f;
                        Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                        if (FishingWaterSurface.TrySample(p, out _, out _)) continue;
                        float ground = FishingWaterSurface.GroundHeight(p);
                        if (float.IsNegativeInfinity(ground)) continue;
                        Vector3 stand = new Vector3(p.x, ground, p.z) - new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.5f;
                        stand.y = FishingWaterSurface.GroundHeight(stand);
                        player.transform.position = stand;
                        Vector3 facing = c - stand; facing.y = 0f;
                        bool ok = FishingSpot.TryFindCastPoint(player.transform, facing, 0.5f, out FishingSpot spot, out Vector3 point, out _);
                        sb.AppendLine($"{area.ZoneId}: berdiri ({stand.x:0},{stand.y:0.0},{stand.z:0}) -> {(ok ? $"{spot.LocationName} [{spot.WaterType}] titik ({point.x:0},{point.y:0.0},{point.z:0}) jarak {Vector3.Distance(new Vector3(stand.x, 0, stand.z), new Vector3(point.x, 0, point.z)):0.0} m" : "GAGAL")}");
                        done = true;
                    }
                if (!done) sb.AppendLine($"{area.ZoneId}: tidak ada daratan dalam 60 m");
            }
            Object.DestroyImmediate(player);
            File.WriteAllText(Path.Combine(folder, "ujilempar.txt"), sb.ToString());
            return true;
        }
        string readable = Path.Combine(folder, "request-airbaca");
        if (File.Exists(readable))
        {
            File.Delete(readable);
            var sb = new StringBuilder();
            foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.sharedMaterials.Any(m => FishingWaterSurface.TryGetWaterType(m, out _))) continue;
                Mesh mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                sb.AppendLine($"{FishingSetupTools.ObjPath(r.transform)} | mesh {(mesh != null ? mesh.name : "-")} readable {(mesh != null && mesh.isReadable)} | {AssetDatabase.GetAssetPath(mesh)} | {string.Join(",", r.sharedMaterials.Select(m => m != null ? m.name : "-"))}");
            }
            File.WriteAllText(Path.Combine(folder, "airbaca.txt"), sb.ToString());
            return true;
        }
        string zones = Path.Combine(folder, "request-zonaikan");
        if (File.Exists(zones)) { File.Delete(zones); File.WriteAllText(Path.Combine(folder, "zonaikan.txt"), BuildScene()); return true; }
        return false;
    }

    static FishingWaterType Water(string habitat) => habitat switch
    {
        "River" => FishingWaterType.River,
        "Lake" => FishingWaterType.Lake,
        "Pond" => FishingWaterType.Pond,
        _ => FishingWaterType.Ocean
    };

    static string ZoneName(string id)
    {
        string row = Zones.FirstOrDefault(z => z.StartsWith(id + "|"));
        return row != null ? row.Split('|')[1] : id;
    }

    static string Slug(string name) => new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray()).Trim('_');

    static string BuildAssets()
    {
        var report = new StringBuilder();
        var template = AssetDatabase.LoadAssetAtPath<FishDefinitionSO>(FishFolder + "/Pike.asset");
        var templateItem = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemFolder + "/Pike.asset");
        var excelNames = new HashSet<string>();
        foreach (string line in Rows)
        {
            string[] c = line.Split('|');
            string name = c[1], habitat = c[2], zone = c[6] == "-" ? "" : c[6], island = c[7] == "-" ? "" : c[7];
            float minKg = F(c[3]), maxKg = F(c[4]), chance = F(c[8]), best = F(c[9]);
            int price = int.Parse(c[5]), bestStart = int.Parse(c[10]), bestEnd = int.Parse(c[11]);
            string difficulty = c[12], prefabName = c[13], existing = c[14];
            string assetName = existing.Length > 0 ? existing : name;
            excelNames.Add(assetName);

            string itemPath = $"{ItemFolder}/{assetName}.asset";
            var item = AssetDatabase.LoadAssetAtPath<ItemSO>(itemPath);
            bool newItem = item == null;
            if (newItem)
            {
                item = Object.Instantiate(templateItem);
                item.itemId = "item." + Slug(name);
                item.itemName = name;
                item.icon = null;
                item.inventoryIllustration = null;
                AssetDatabase.CreateAsset(item, itemPath);
            }
            item.sellPrice = price;
            item.sellPricesByStars = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PackPrefabs + prefabName + ".prefab");
            if (prefab != null && (newItem || item.worldPrefab == null)) item.worldPrefab = prefab;
            if (prefab == null) report.AppendLine($"! prefab tidak ada: {prefabName}");

            string defPath = $"{FishFolder}/{assetName}.asset";
            var fish = AssetDatabase.LoadAssetAtPath<FishDefinitionSO>(defPath);
            if (fish == null)
            {
                fish = Object.Instantiate(template);
                fish.fishId = "fish." + Slug(name);
                AssetDatabase.CreateAsset(fish, defPath);
            }
            fish.item = item;
            fish.rarity = chance >= 0.12f ? FishRarity.Common : chance >= 0.07f ? FishRarity.Uncommon : FishRarity.Rare;
            FishingWaterType water = Water(habitat);
            fish.waterTypes = existing == "River Carp" ? FishingWaterMask.River | FishingWaterMask.Lake
                : (FishingWaterMask)(1 << (int)water);
            fish.seasons = CropSeason.All;
            fish.weather = FishingWeatherMask.All;
            fish.startHour = 0;
            fish.endHour = 24;
            fish.requiredRodLevel = maxKg > 50f && minKg > 5f ? 2 : 1;
            fish.requiredBait = null;
            fish.requiredSpotId = "";
            fish.requiredOffering = null;
            fish.encounterWeight = 1f;
            fish.minimumCastPower = 0f;
            fish.homeZones = zone;
            fish.homeIsland = island;
            fish.baseChance = chance;
            fish.bestChance = best;
            fish.bestStartHour = bestStart;
            fish.bestEndHour = bestEnd;
            fish.roamsAllIslands = difficulty == "Mudah";
            fish.favoriteBait = zone.Length == 0 ? FishingBaitKind.Pellet : water == FishingWaterType.Ocean ? FishingBaitKind.Shrimp : FishingBaitKind.Worm;
            fish.minimumWeightKg = minKg;
            fish.maximumWeightKg = maxKg;
            fish.minimumSizeCm = Mathf.Max(0.1f, FishMeasurement.SizeForWeightCm(item, minKg));
            fish.maximumSizeCm = Mathf.Max(fish.minimumSizeCm + 0.1f, FishMeasurement.SizeForWeightCm(item, maxKg));
            float span = fish.maximumSizeCm - fish.minimumSizeCm;
            fish.pondMediumSizeCm = fish.minimumSizeCm + span * 0.3f;
            fish.pondLargeSizeCm = fish.minimumSizeCm + span * 0.6f;
            fish.pondJumboSizeCm = fish.minimumSizeCm + span * 0.85f;
            Difficulty(fish, difficulty);
            fish.locationText = zone.Length > 0
                ? $"Pulau {island} · {ZoneName(zone)}"
                : $"{FishingArea.WaterLabel(water)} & sungai · semua pulau";
            item.inventoryDescription = $"{FishingArea.WaterLabel(water)} · {fish.locationText}. Berat {minKg:0.###}–{maxKg:0.###} kg.";
            EditorUtility.SetDirty(item);
            EditorUtility.SetDirty(fish);
            report.AppendLine($"{c[0],2} {name} -> {assetName} [{fish.rarity}] {fish.minimumSizeCm:0.#}-{fish.maximumSizeCm:0.#} cm, zona {zone}");
        }

        // Fish not in the sheet (Lake Bass, Tuna, Marlin) keep their data and get a location line.
        foreach (string guid in AssetDatabase.FindAssets("t:FishDefinitionSO", new[] { FishFolder }))
        {
            var fish = AssetDatabase.LoadAssetAtPath<FishDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (fish == null || excelNames.Contains(fish.name)) continue;
            if (fish.rarity == FishRarity.Legendary)
            {
                string spot = string.IsNullOrWhiteSpace(fish.requiredSpotId) ? "semua sungai" : SpotLabel(fish.requiredSpotId);
                fish.locationText = $"{spot} · {fish.startHour:00}-{fish.endHour:00}";
            }
            else
            {
                fish.homeZones = "";
                fish.homeIsland = "";
                fish.favoriteBait = (fish.waterTypes & FishingWaterMask.Ocean) != 0 ? FishingBaitKind.Shrimp : FishingBaitKind.Worm;
                fish.locationText = $"{Habitats(fish.waterTypes)} · semua pulau";
            }
            EditorUtility.SetDirty(fish);
        }

        // Legendary offerings.
        foreach (string pair in Offerings)
        {
            string[] p = pair.Split('|');
            var fish = AssetDatabase.LoadAssetAtPath<FishDefinitionSO>($"{FishFolder}/{p[0]}.asset");
            var offering = FindItem(p[1]);
            if (fish == null || offering == null) { report.AppendLine($"! sesajen gagal: {pair}"); continue; }
            fish.requiredOffering = offering;
            EditorUtility.SetDirty(fish);
        }

        // Junk weights.
        var table = AssetDatabase.LoadAssetAtPath<FishingCatchTable>(FishFolder + "/Catch Table.asset");
        if (table != null)
        {
            table.junk.Clear();
            foreach (string pair in Junk)
            {
                string[] p = pair.Split('|');
                var junkItem = AssetDatabase.LoadAssetAtPath<ItemSO>($"{Root}Resources/Items/Fishing/Junk/{p[0]}.asset");
                if (junkItem != null) table.junk.Add(new FishingCatchTable.JunkEntry { item = junkItem, weight = F(p[1]) });
            }
            EditorUtility.SetDirty(table);
        }

        // Bait kinds: Cacing, Udang, Pelet (Quality level), sold at the fishing counter.
        var quality = AssetDatabase.LoadAssetAtPath<ItemSO>(BaitFolder + "/Quality Bait.asset");
        var kinds = new[] { ("Worm Bait", "Umpan Cacing", FishingBaitKind.Worm, 110), ("Shrimp Bait", "Umpan Udang", FishingBaitKind.Shrimp, 130),
            ("Pellet Bait", "Umpan Pelet", FishingBaitKind.Pellet, 90) };
        var counter = AssetDatabase.LoadAssetAtPath<ShopCatalogSO>(Root + "Resources/Shops/Fishing Counter Catalog.asset");
        foreach (var (file, label, kind, price) in kinds)
        {
            string path = $"{BaitFolder}/{file}.asset";
            var bait = AssetDatabase.LoadAssetAtPath<ItemSO>(path);
            if (bait == null)
            {
                bait = Object.Instantiate(quality);
                bait.itemId = "item." + Slug(file);
                AssetDatabase.CreateAsset(bait, path);
            }
            bait.itemName = label + " Lv.2";
            bait.baitKind = kind;
            bait.buyPrice = price;
            bait.sellPrice = price / 5;
            bait.inventoryDescription = kind switch
            {
                FishingBaitKind.Worm => "Disukai ikan sungai dan danau (peluang x1,5).",
                FishingBaitKind.Shrimp => "Disukai ikan laut dan karang (peluang x1,5).",
                _ => "Disukai ikan kolam: Carp, Koi, Oreochromis (peluang x1,5)."
            };
            EditorUtility.SetDirty(bait);
            if (counter != null && counter.tabs != null && counter.tabs.Count > 0 && !counter.tabs[0].items.Contains(bait))
            {
                counter.tabs[0].items.Add(bait);
                EditorUtility.SetDirty(counter);
            }
        }

        AssetDatabase.SaveAssets();
        report.AppendLine(Portraits());
        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    static string SpotLabel(string spotId)
    {
        string row = SpotIds.FirstOrDefault(s => s.EndsWith("|" + spotId));
        return row != null ? row.Split('|')[0] : spotId;
    }

    static string Habitats(FishingWaterMask mask)
    {
        var parts = new List<string>();
        if ((mask & FishingWaterMask.River) != 0) parts.Add("Sungai");
        if ((mask & FishingWaterMask.Lake) != 0) parts.Add("Danau");
        if ((mask & FishingWaterMask.Pond) != 0) parts.Add("Kolam");
        if ((mask & FishingWaterMask.Ocean) != 0) parts.Add("Laut");
        return string.Join(" & ", parts);
    }

    static ItemSO FindItem(string assetName)
    {
        foreach (string guid in AssetDatabase.FindAssets(assetName + " t:ItemSO", new[] { Root + "Resources/Items" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == assetName) return AssetDatabase.LoadAssetAtPath<ItemSO>(path);
        }
        return null;
    }

    static void Difficulty(FishDefinitionSO fish, string difficulty)
    {
        (float zone, float speed, float gain, float loss, float wait) = difficulty switch
        {
            "Mudah" => (0.42f, 0.30f, 0.30f, 0.10f, 1f),
            "Sedang" => (0.36f, 0.38f, 0.28f, 0.12f, 1.2f),
            "Sulit" => (0.30f, 0.46f, 0.26f, 0.14f, 1.4f),
            "Sangat sulit" => (0.26f, 0.54f, 0.24f, 0.15f, 1.6f),
            _ => (0.22f, 0.62f, 0.22f, 0.16f, 1.8f),
        };
        fish.catchZoneSize = zone;
        fish.fishMoveSpeed = speed;
        fish.progressGainPerSecond = gain;
        fish.progressLossPerSecond = loss;
        fish.minimumBiteWait = 2f * wait;
        fish.maximumBiteWait = 5f * wait;
        fish.hookWindow = 1.25f;
        fish.timeLimit = 24f;
    }

    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

    // Fish book portraits for fish without one: the pack model rendered from the side on a clear background.
    static string Portraits()
    {
        var report = new StringBuilder();
        const int size = 512;
        const int layer = 31;
        var camGo = new GameObject("PortraitCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.cullingMask = 1 << layer;
        cam.nearClipPlane = 0.01f;
        cam.farClipPlane = 100f;
        var lightGo = new GameObject("PortraitLight") { hideFlags = HideFlags.HideAndDontSave };
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.3f;
        light.cullingMask = 1 << layer;
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        Vector3 stage = new Vector3(0f, -4000f, 0f);
        foreach (string guid in AssetDatabase.FindAssets("t:FishDefinitionSO", new[] { FishFolder }))
        {
            var fish = AssetDatabase.LoadAssetAtPath<FishDefinitionSO>(AssetDatabase.GUIDToAssetPath(guid));
            if (fish == null || fish.item == null || fish.item.worldPrefab == null) continue;
            string file = $"{PortraitFolder}/{fish.fishId}.png";
            if (File.Exists(file))
            {
                // Portrait already made: still give the fish item its icon (hotbar and inventory use it).
                var existing = (TextureImporter)AssetImporter.GetAtPath(file);
                if (existing != null && existing.spriteImportMode != SpriteImportMode.Single)
                { existing.spriteImportMode = SpriteImportMode.Single; existing.SaveAndReimport(); }
                var portrait = AssetDatabase.LoadAssetAtPath<Sprite>(file);
                if (fish.item.icon == null && portrait != null) { fish.item.icon = portrait; EditorUtility.SetDirty(fish.item); }
                continue;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(fish.item.worldPrefab);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.transform.position = stage;
            foreach (var animator in go.GetComponentsInChildren<Animator>()) animator.enabled = false;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) { Object.DestroyImmediate(go); continue; }
            Bounds b = renderers[0].bounds;
            foreach (Renderer r in renderers) b.Encapsulate(r.bounds);
            // Look across the fish: along the shorter horizontal axis, slightly from above.
            Vector3 side = b.size.x >= b.size.z ? Vector3.forward : Vector3.right;
            Vector3 dir = (side + Vector3.up * 0.25f).normalized;
            float extent = Mathf.Max(b.size.x, b.size.y, b.size.z);
            cam.orthographicSize = extent * 0.58f;
            cam.transform.position = b.center + dir * extent * 3f;
            cam.transform.LookAt(b.center);
            light.transform.rotation = Quaternion.LookRotation(-dir + Vector3.down * 0.8f);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            AssetDatabase.ImportAsset(file);
            var importer = (TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(file);
            if (fish.item.icon == null && sprite != null) { fish.item.icon = sprite; EditorUtility.SetDirty(fish.item); }
            report.AppendLine($"potret {fish.fishId}");
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
        Object.DestroyImmediate(lightGo);
        return report.ToString();
    }

    // 20 000 casts per zone (and once outside zones per island and water) at 12:00, sunny, rod Lv1 and Lv2,
    // without bait / Basic / Deluxe: share of each outcome, for checking and for the algorithm document.
    static string Simulate()
    {
        var report = new StringBuilder();
        var all = AssetDatabase.FindAssets("t:FishDefinitionSO", new[] { FishFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<FishDefinitionSO>(AssetDatabase.GUIDToAssetPath(g))).Where(f => f != null).ToList();
        var table = AssetDatabase.LoadAssetAtPath<FishingCatchTable>(FishFolder + "/Catch Table.asset");
        var spotJunk = new List<ItemSO>();
        var baits = new (string, ItemSO, int)[]
        {
            ("Tanpa umpan, joran Lv1", null, 1),
            ("Basic, joran Lv1", AssetDatabase.LoadAssetAtPath<ItemSO>(BaitFolder + "/Basic Bait.asset"), 1),
            ("Deluxe, joran Lv2", AssetDatabase.LoadAssetAtPath<ItemSO>(BaitFolder + "/Deluxe Bait.asset"), 2),
        };
        var places = new List<(string label, FishingArea area, string island, FishingWaterType water)>();
        foreach (FishingArea area in Object.FindObjectsByType<FishingArea>(FindObjectsSortMode.None).OrderBy(a => a.ZoneId))
            places.Add(($"{area.ZoneId} {area.DisplayName}", area, area.Island.Substring(0, 1), area.WaterType));
        foreach (string island in new[] { "A", "B", "C" })
            foreach (FishingWaterType water in new[] { FishingWaterType.Ocean, FishingWaterType.River, FishingWaterType.Lake })
                places.Add(($"Di luar zona · {FishingArea.WaterLabel(water)} Pulau {island}", null, island, water));
        var random = new System.Random(7);
        const int casts = 20000;
        foreach (var place in places)
        {
            report.AppendLine($"== {place.label}");
            foreach (var (label, bait, rod) in baits)
            {
                var eligible = all.Where(f => f.rarity != FishRarity.Legendary && f.IsAvailable(place.water, 1, 12, WeatherType.Sunny, rod)).ToList();
                var counts = new Dictionary<string, int>();
                int junk = 0, none = 0;
                for (int i = 0; i < casts; i++)
                {
                    var (fish, j) = FishingCatchTable.RollZoned(eligible, spotJunk, 0.12f, place.area, place.island, 12, bait, rod, 1,
                        (float)random.NextDouble(), (float)random.NextDouble());
                    if (fish != null) counts[fish.item.itemName] = counts.TryGetValue(fish.item.itemName, out int n) ? n + 1 : 1;
                    else if (j != null) junk++;
                    else none++;
                }
                string top = string.Join(", ", counts.OrderByDescending(p => p.Value).Take(8).Select(p => $"{p.Key} {100f * p.Value / casts:0.#}%"));
                report.AppendLine($"  {label}: ikan {100f * counts.Values.Sum() / casts:0.#}% · zonk {100f * junk / casts:0.#}% · kosong {100f * none / casts:0.#}%");
                report.AppendLine($"     {top}");
            }
        }
        return report.ToString();
    }

    // Scene: fish zones under "Zona Ikan" (snapped to water) and the spot ids lost in the merge. Not saved.
    static string BuildScene()
    {
        var report = new StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Zona Ikan");
        if (root != null) Undo.DestroyObjectImmediate(root);
        root = new GameObject("Zona Ikan");
        Undo.RegisterCreatedObjectUndo(root, "Zona Ikan");
        FishingWaterSurface.Invalidate();
        foreach (string line in Zones)
        {
            string[] c = line.Split('|');
            FishingWaterType type = (FishingWaterType)Enum.Parse(typeof(FishingWaterType), c[3]);
            Vector3 wanted = new Vector3(F(c[4]), 0f, F(c[5]));
            Vector3 best = wanted;
            float bestY = 0f, bestDistance = float.PositiveInfinity;
            for (float dx = -45f; dx <= 45f; dx += 1.5f)
                for (float dz = -45f; dz <= 45f; dz += 1.5f)
                {
                    float d = dx * dx + dz * dz;
                    if (d >= bestDistance) continue;
                    Vector3 p = wanted + new Vector3(dx, 0f, dz);
                    if (!FishingWaterSurface.TrySample(p, out float y, out FishingWaterType t) || t != type) continue;
                    best = p; bestY = y; bestDistance = d;
                }
            var zone = new GameObject($"{c[0]} {c[1]}");
            zone.transform.SetParent(root.transform, false);
            bool found = bestDistance < float.PositiveInfinity;
            zone.transform.position = new Vector3(best.x, found ? bestY : 16.48f, best.z);
            zone.AddComponent<FishingArea>().Configure(c[0], c[1], c[2], type, F(c[6]));
            report.AppendLine($"{c[0]} {c[1]}: {(found ? $"air {type} di ({best.x:0},{bestY:0.0},{best.z:0}), geser {Mathf.Sqrt(bestDistance):0.0} m" : "TIDAK ADA AIR " + type)}");
        }

        int fixedIds = 0;
        foreach (FishingSpot spot in Object.FindObjectsByType<FishingSpot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(spot);
            string location = so.FindProperty("locationName").stringValue;
            string row = SpotIds.FirstOrDefault(s => s.StartsWith(location + "|"));
            if (row == null || !string.IsNullOrEmpty(so.FindProperty("spotId").stringValue)) continue;
            so.FindProperty("spotId").stringValue = row.Split('|')[1];
            so.ApplyModifiedProperties();
            fixedIds++;
        }
        report.AppendLine($"spot id dipulihkan: {fixedIds}");
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        return report.ToString();
    }
}
