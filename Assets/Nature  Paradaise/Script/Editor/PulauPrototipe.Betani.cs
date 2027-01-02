using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The farm as it is played: 15 fields of 16 x 15 plots, the player's house with its five levels, sell box and mailbox, and trees, rocks
// and grass round the fields that can be felled, broken and cut. Nothing here saves: there is no SaveManager on this island.
internal static partial class PulauPrototipe
{
    const string FieldPath = Home + "/Petak_Ladang.prefab", HoePath = Home + "/Bekas_Cangkul.prefab";
    static readonly Color SoilDry = new(.70f, .495f, .268f), SoilHoed = new(.59f, .385f, .225f), SoilWet = new(.76f, .75f, .8f);
    static readonly Vector2 HouseDoor = new(375, 289), SellBox = new(396, 328), PostBox = new(360.5f, 326.5f);
    /// <summary>The yard of the player's house: a square hedge with room for the largest house, open towards the farm.</summary>
    static readonly Rect HomeYard = Rect.MinMaxRect(315.25f, 246, 423.25f, 322);
    /// <summary>How far the middle of each house lies west of its door, in metres: every level stands in the middle of the yard.</summary>
    static readonly float[] HomeMiddle = { 1.15f, 2f, 1.9f, 1.35f, .7f };
    static float YardOut(Vector2 p) => Outside(p, HomeYard);

    /// <summary>Copies the field out of the map once; the map is only read.</summary>
    static void BorrowField(StringBuilder log)
    {
        if (File.Exists(FieldPath) && File.Exists(HoePath)) return;
        const string map = Root + "/Map/Scenes/World/Map.unity"; Scene scene = SceneManager.GetSceneByPath(map); bool wasOpen = scene.isLoaded; if (!wasOpen) scene = EditorSceneManager.OpenScene(map, OpenSceneMode.Additive);
        try
        {
            var field = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FieldArea>(true)).OrderBy(f => f.FieldNumber).First(); var mark = (GameObject)new SerializedObject(field).FindProperty("hoeMarkPrefab").objectReferenceValue;
            var copy = Object.Instantiate(mark); copy.name = mark.name; copy.transform.localScale = mark.transform.lossyScale; var made = PrefabUtility.SaveAsPrefabAsset(copy, HoePath); Object.DestroyImmediate(copy);
            copy = Object.Instantiate(field.gameObject); copy.name = "Petak Ladang"; copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); copy.transform.localScale = Vector3.one; foreach (var e in copy.GetComponents<TerrainVegetationExclusion>()) Object.DestroyImmediate(e);
            Set(copy.GetComponent<FieldArea>(), s => { s.FindProperty("hoeMarkPrefab").objectReferenceValue = made; s.FindProperty("lodTarget").objectReferenceValue = null; }); PrefabUtility.SaveAsPrefabAsset(copy, FieldPath); Object.DestroyImmediate(copy); log.AppendLine("petak ladang disalin dari Map");
        }
        finally { if (!wasOpen) EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>The game's costs and times for each level, without its house models.</summary>
    static BuildingDefinitionSO HouseDefinition()
    {
        string path = Home + "/Rumah_Pemain.asset"; var mine = AssetDatabase.LoadAssetAtPath<BuildingDefinitionSO>(path); if (mine == null) { mine = Object.Instantiate(Resources.Load<BuildingDefinitionSO>("Buildings/Player House Building")); AssetDatabase.CreateAsset(mine, path); }
        var s = new SerializedObject(mine); var p = s.GetIterator(); while (p.Next(true)) { if (p.name == "completedPrefab") p.objectReferenceValue = null; if (p.name == "requiredVillageLevel") p.intValue = 0; /* this island has no village level yet */ } s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(mine); AssetDatabase.SaveAssetIfDirty(mine); return mine;
    }

    static List<GameObject> homeLevels = new();
    /// <summary>Only the first level is seen; the controller shows the others when the house has been built on.</summary>
    static void HomeLevels() { for (int i = 1; i < homeLevels.Count; i++) if (homeLevels[i] != null) homeLevels[i].SetActive(false); }

    /// <summary>The same soil runs out unevenly into the grass, with tufts along it, so that the farm does not end like a ruler.</summary>
    static void RaggedSoil(Transform root, Material soil)
    {
        float l = Tilth.xMin, t = Tilth.yMin, r = Tilth.xMax, b = Tilth.yMax, nx = Tilth.x + 80f, ny = Tilth.y + 225f; var corner = new Vector2[] { new(l, t), new(r, t), new(r, b), new(nx, b), new(nx, ny), new(l, ny), new(l, t) };
        var line = new List<Vector2>(); for (int i = 0; i + 1 < corner.Length; i++) { int n = Mathf.RoundToInt((corner[i + 1] - corner[i]).magnitude / 1.25f); for (int k = 0; k < n; k++) line.Add(Vector2.Lerp(corner[i], corner[i + 1], k / (float)n)); }
        bool Soil(Vector2 p) => Tilth.Contains(p) && !(p.x < nx && p.y > ny); var at = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); int many = line.Count; var random = new System.Random(77); float R() => (float)random.NextDouble(); const float wide = 1000f;
        void Dot(Vector2 p) { Vector3 w = InWorld(p, FarmHigh + .018f); at.Add(w); uv.Add(new Vector2(w.x, w.z) / wide + Vector2.one * .5f); }
        for (int i = 0; i < many; i++)
        {
            Vector2 p = line[i], way = (line[(i + 3) % many] - line[(i + many - 3) % many]).normalized, out_ = new(way.y, -way.x); if (Soil(p + out_ * 2f)) out_ = -out_;
            float far = Mathf.Max(.7f, 4.6f + 5.5f * Noise(p, 23f) + 2.6f * Noise(p + Vector2.one * 71f, 7f) + 1.1f * Noise(p + Vector2.one * 300f, 2.3f)); Dot(p - out_ * .6f); Dot(p + out_ * far * .5f); Vector2 rim = p + out_ * far; Dot(rim);
            if (R() < .11f) Flower(R() < .8f ? "Rumput Daun" : "Daisy", rim + out_ * (.2f + .8f * R()), .55f + .35f * R(), -.04f);
            int a = i * 3, c = (i + 1) % many * 3; for (int k = 0; k < 2; k++) foreach (var (u, v, w) in new[] { (a + k, c + k, c + k + 1), (a + k, c + k + 1, a + k + 1) }) { tri.Add(u); tri.Add(v); tri.Add(w); }
        }
        // Every face looks up.
        for (int k = 0; k < tri.Count; k += 3) if (Vector3.Cross(at[tri[k + 1]] - at[tri[k]], at[tri[k + 2]] - at[tri[k]]).y < 0f) (tri[k + 1], tri[k + 2]) = (tri[k + 2], tri[k + 1]);
        var mesh = new Mesh { name = "Tepi Tanah" }; mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.SetNormals(Enumerable.Repeat(Vector3.up, at.Count).ToList()); mesh.RecalculateTangents(); mesh.RecalculateBounds();
        var go = new GameObject("Tepi Tanah Ladang", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false); go.GetComponent<MeshFilter>().sharedMesh = Keep(mesh); var paint = go.GetComponent<MeshRenderer>(); paint.sharedMaterial = soil; paint.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var skirt = go.AddComponent<SoilSkirt>(); skirt.size = Vector2.one * wide; skirt.feather = .01f; skirt.corner = 0f; FieldGroundSurface.ApplyEdges(paint, skirt.size, .01f, 0f);
    }

    /// <summary>The loose stones of the farm in the warm light grey of the cliffs, with the colour of the soil at the foot.</summary>
    static Material FarmStone()
    {
        string path = Home + "/M_Batu_Ladang.mat"; var from = Painted(Granite(true)); var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(from); AssetDatabase.CreateAsset(m, path); }
        m.shader = from.shader; m.CopyPropertiesFromMaterial(from); m.SetColor("_Dark", new Color(.66f, .625f, .56f)); m.SetColor("_Light", new Color(.88f, .84f, .755f)); m.SetColor("_Edge", new Color(.98f, .95f, .88f)); m.SetColor("_Soil", new Color(.66f, .48f, .28f)); m.SetFloat("_MossAmount", .3f); m.SetFloat("_Strokes", .7f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    /// <summary>A fallen piece of trunk in the wood of the house: bark, pale ends with rings, the stub of a branch.</summary>
    static GameObject WildLog(int which)
    {
        if (homePaint == null) HomePaint(); var c = new Craft(900 + which); float half = which == 3 ? .42f : .62f, r = which == 1 ? .15f : which == 2 ? .1f : .18f; Vector3 a = new(-half, r, 0f), b = new(half, r, which == 2 ? .1f : 0f); c.Log(a, b, r); c.Log(b, a, r * .995f);
        if (which < 3) { Vector3 s = Vector3.Lerp(a, b, which == 1 ? .66f : .4f); c.Log(s + new Vector3(.13f, r * 1.15f, -r * 1.35f), s, r * .42f); } if (which == 2) { Vector3 s = Vector3.Lerp(a, b, .72f); c.Log(s + new Vector3(.16f, r * .7f, r * 2.6f), s, r * .38f); }
        var go = new GameObject("Kayu Ladang " + which, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = c.Keep("Kayu_Ladang_" + which); go.GetComponent<MeshRenderer>().sharedMaterial = homePaint; var made = PrefabUtility.SaveAsPrefabAsset(go, $"{Home}/Kayu Ladang {which}.prefab"); Object.DestroyImmediate(go); return made;
    }

    static void PlayFarm(Transform island, StringBuilder log)
    {
        var root = new GameObject("Betani").transform; root.SetParent(island, false); Vector3 On(Vector2 p, float up = 0f) => InWorld(p, High(p) + up); Physics.SyncTransforms();
        // Fields. They are small so that far ones can sleep; together they are one even piece of soil.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FieldPath); int number = 0;
        // In the editor the fields wear the same soil as in play.
        string soilPath = Home + "/Tanah_Ladang.mat"; var tones = AssetDatabase.LoadAssetAtPath<FieldSoilVisualProfile>(Home + "/Tanah_Pulau.asset"); if (tones == null) { tones = Object.Instantiate(Resources.Load<FieldSoilVisualProfile>("Profiles/Field Soil Visuals")); AssetDatabase.CreateAsset(tones, Home + "/Tanah_Pulau.asset"); }
        // Three calm browns: light and warm as it lies, deeper when hoed, dark when watered or rained on. Plots next to each other grow together.
        tones.shader = Shader.Find("Nature Paradise/Soil State Sunlit"); tones.useCozyPalette = true; tones.fieldTint = SoilDry; tones.hoedTint = SoilHoed; tones.wetMultiplier = SoilWet; tones.textureContrast = .1f; tones.soilVariation = .06f; tones.fieldTextureSize = 2f; tones.furrows = .05f; tones.fieldFeather = .45f; tones.fieldBorderPadding = .5f; tones.joinTiles = true; tones.tileInset = -.09f; tones.tileFeather = .13f; tones.tileCornerRadius = .16f; tones.wetEdgeBlend = .01f; tones.drySmoothness = .02f; tones.wetSmoothness = .2f; EditorUtility.SetDirty(tones); AssetDatabase.SaveAssetIfDirty(tones);
        var look = FieldGroundSurface.CreateMaterial(null, true, Vector3.zero, tones); var soil = AssetDatabase.LoadAssetAtPath<Material>(soilPath); if (soil == null) { AssetDatabase.CreateAsset(look, soilPath); soil = look; } else { soil.shader = look.shader; soil.CopyPropertiesFromMaterial(look); soil.renderQueue = look.renderQueue; Object.DestroyImmediate(look); }
        for (int row = 0; row < 4; row++) for (int k = 0; k < 4; k++)
        {
            if (row == 3 && k == 0) continue; // the lily pond
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root); number++; go.name = "Petak Ladang " + number; go.SetActive(true); Vector2 middle = new(Tilth.x + (k + .5f) * 80f, Tilth.y + (row + .5f) * 75f); go.transform.position = On(middle, .02f);
            Set(go.GetComponent<FieldArea>(), s => { s.FindProperty("columns").intValue = 16; s.FindProperty("rows").intValue = 15; s.FindProperty("fieldNumber").intValue = number; s.FindProperty("soilBatch").intValue = SoilBatch(row, k); s.FindProperty("fieldId").stringValue = "pulau-ladang-" + number; s.FindProperty("visualDistance").floatValue = 30f; s.FindProperty("soilVisualProfile").objectReferenceValue = tones; });
            go.GetComponent<FieldArea>().SendMessage("OnValidate", SendMessageOptions.DontRequireReceiver); var face = go.transform.Find("FieldSurface"); if (face != null && face.TryGetComponent<MeshRenderer>(out var paint)) { paint.sharedMaterial = soil; FieldGroundSurface.ApplyEdges(paint, new Vector2(16f, 15f), .01f, 0f); var hold = face.gameObject.AddComponent<SoilSkirt>(); hold.size = new Vector2(16f, 15f); hold.feather = .01f; hold.corner = 0f; hold.editorOnly = true; }
        }

        // The house: all five levels stand on the same spot; the controller shows the right one.
        var home = new GameObject("Rumah Pemain"); home.transform.SetParent(root, false); home.transform.position = On(HouseDoor); var levels = new List<GameObject>(); Bounds first = default;
        for (int level = 1; level <= 5; level++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Raise("Pemain" + level)), home.transform); Vector2 at = new(HomeYard.center.x + HomeMiddle[level - 1] / Metre, HouseDoor.y); Vector3 p = On(at); p.y = Sea + FarmHigh + .44f; go.transform.position = p; if (level == 1) first = Box(go); levels.Add(go);
            Bounds all = Box(go); float west = (all.min.x - p.x) / Metre, south = (p.z - all.min.z) / Metre; built.Add(new Rect(at.x + west, at.y + south - all.size.z / Metre, all.size.x / Metre, all.size.z / Metre)); houses.Add(go); log.AppendLine($"rumah pemain Lv.{level}: {Box(go).size.x:0.0} x {Box(go).size.z:0.0} m, tinggi {Box(go).size.y:0.0}, tengah {(all.center.x - On(HomeYard.center).x):0.00} m dari tengah pagar");
            var door = new GameObject("Pintu Rumah"); door.transform.SetParent(go.transform, false); door.transform.position = new Vector3(p.x, Sea + FarmHigh + 1.4f, p.z - .85f); var gate = door.AddComponent<BoxCollider>(); gate.isTrigger = true; gate.size = new Vector3(1.6f, 2f, 1.2f); door.AddComponent<HouseScenePortal>().Configure(false, HouseRooms, "house-interior-entry", "player-house-exit");
        }
        homeLevels = levels;
        home.AddComponent<PlayerHouseController>().Configure(HouseDefinition(), levels, null);
        HouseCounterPlace(root, log);
        foreach (string id in new[] { "player-house-exit", "player-home" }) { var spot = new GameObject("Titik " + id); spot.transform.SetParent(home.transform, false); spot.transform.SetPositionAndRotation(On(HouseDoor + new Vector2(0f, 23f), .05f), Quaternion.Euler(0f, 180f, 0f)); spot.AddComponent<PlayerSpawnPoint>().Configure(id); }

        GameObject Ready(string path, Vector2 p, float turn) { var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Root + path), root); go.SetActive(true); go.transform.SetPositionAndRotation(On(p), Quaternion.Euler(0f, turn, 0f)); return go; }
        var box = Ready("/Prefabs/World/ShippingBin.prefab", SellBox, 180f); var post = Ready("/Prefabs/World/KotakSurat.prefab", PostBox, 180f); Wooden(box); Bricked(post); SoilStation(root, log); log.AppendLine($"kotak jual {Box(box).size}, kotak surat {Box(post).size}"); YardHedge(root, log);

        // Trees to fell: some in the meadow behind the plots, some along the eastern rocks, none where it would hide the player.
        var r = new System.Random(515); float R() => (float)r.NextDouble(); int trees = 0, rocks = 0; var busy = new List<Vector2> { HouseDoor + new Vector2(0f, -20f), SellBox, PostBox, SoilSpot };
        foreach (var (kind, x, y) in new[] { ("OakTree_07", 160f, 322f), ("BirchTree_06", 186f, 312f), ("BirchTree_02", 214f, 300f), ("OakTree_02", 238f, 290f), ("BirchTree_07", 256f, 272f), ("OakTree_07", 282f, 264f), ("BirchTree_06", 300f, 252f), ("OakTree_02", 452f, 258f), ("BirchTree_02", 478f, 272f), ("OakTree_07", 496f, 292f), ("BirchTree_07", 498f, 330f), ("BirchTree_06", 494f, 372f), ("OakTree_02", 492f, 410f), ("BirchTree_02", 490f, 446f), ("BirchTree_07", 474f, 560f) })
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Resources/Prefabs/Trees/P_{kind}_Summer_Interactive.prefab"); if (source == null) { log.AppendLine("pohon tidak ada: " + kind); continue; } Vector2 p = new(x, y); trees++; busy.Add(p);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source, root); go.name = "Pohon Ladang " + trees; go.SetActive(true); go.transform.SetPositionAndRotation(On(p, -.05f), Quaternion.Euler(0f, R() * 360f, 0f)); foreach (var t in go.GetComponentsInChildren<WorldTree>(true)) Set(t, s => { s.FindProperty("treeId").stringValue = "pulau-ladang-pohon-" + trees; var grown = s.FindProperty("progress"); grown.FindPropertyRelative("growth").floatValue = 200f; grown.FindPropertyRelative("age").intValue = 200; grown.FindPropertyRelative("scheme").intValue = 1; }); crowns.Add(On(p));
        }
        var places = new GameObject("Batu Ladang (muncul saat main)").AddComponent<FarmRocks>(); places.transform.SetParent(root, false); places.rockLook = FarmStone();
        foreach (var (x, y, w) in new[] { (174f, 326f, 1.1f), (204f, 318f, .8f), (232f, 314f, 1.5f), (270f, 300f, .9f), (276f, 306f, .7f), (303f, 290f, 1.2f), (450f, 276f, .9f), (464f, 296f, 1.4f), (470f, 303f, .8f), (474f, 350f, 1f), (478f, 394f, .8f), (470f, 432f, 1.3f), (464f, 440f, .7f), (468f, 520f, .9f), (124f, 366f, .1f) }) { if (w < .5f) continue; Vector2 p = new(x, y); places.rocks.Add(new FarmRocks.Spot { at = On(p, -.06f), width = w, turn = R() * 360f }); busy.Add(p); rocks++; }

        // Fodder and flowers in the meadow; the soil itself stays clean.
        var fodder = new GameObject("Rumput Ladang (muncul saat main)").AddComponent<WildFodder>(); fodder.transform.SetParent(root, false); fodder.id = "pulau-ladang"; fodder.grass = AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/Materials/Grass.asset"); fodder.clump = FodderClump();
        bool Meadow(Vector2 p, float room) => estate[p] > 5f && Outside(p, Tilth) > 7f && lanes[p] > 7f && Wet(p) > RiverHalf + 9f && RidgeAway(p) > 3f && DeckAway(p) > 6f && Stairs.All(s => Away(p, s.top, s.foot) > s.width * .5f + 5f) && YardOut(p) > 4f && busy.All(b => (b - p).sqrMagnitude > room * room);
        var tufts = new List<Vector2>(); for (int i = 0; i < 3000 && tufts.Count < 72; i++) { Vector2 m = new(120f + R() * 390f, 240f + R() * 400f); if (Noise(m, 40f) < -.05f || !Meadow(m, 7f)) continue; for (int k = 0; k < 4 && tufts.Count < 72; k++) { Vector2 p = m + new Vector2(R() - .5f, R() - .5f) * 11f; if (!Meadow(p, 6f) || tufts.Any(t => (t - p).sqrMagnitude < 9f)) continue; tufts.Add(p); fodder.places.Add(On(p, -.03f)); } }
        var before = flowers.ToDictionary(f => f.Key, f => f.Value); flowers.Clear(); int blooms = 0; string[] bloom = { "Daisy", "Bunga Pink", "Bunga Kuning", "Bunga Ungu", "Bunga Biru" }, bush = { "Semak Hijau 2", "Semak Limau 1", "Semak Putih", "Semak Hijau 5" };
        RaggedSoil(root, soil);
        for (int i = 0; i < 5000 && blooms < 170; i++) { Vector2 p = new(120f + R() * 390f, 240f + R() * 400f); if (Noise(p + Vector2.one * 330f, 24f) < .16f || !Meadow(p, 5f) || tufts.Any(t => (t - p).sqrMagnitude < 14f)) continue; Flower(bloom[Mathf.Abs((int)(Noise(p + Vector2.one * 900f, 50f) * 6f)) % bloom.Length], p, .9f + .3f * R()); blooms++; }
        // The yard, the same on both sides: beds in two rows along the hedge and before the deck, a colour at a time; the way from the gate to the steps stays free.
        void Blooms(Vector2 from, Vector2 to, Vector2 inward, int first)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / 2.5f)); Vector2 step = (to - from) / n;
            for (int i = 0; i <= n; i++) for (int row = 0; row < 2; row++) { if (row == 1 && i == n) continue; Flower(bloom[(first + i / 4) % bloom.Length], from + step * (i + row * .5f) + inward * (row * 1.9f) + new Vector2(R() - .5f, R() - .5f) * .5f, row == 0 ? .95f : .8f, -.04f); }
        }
        Rect h = HomeYard; foreach (int s in new[] { -1, 1 })
        {
            float side = s < 0 ? h.xMin + 4.4f : h.xMax - 4.4f; Vector2 inside = new(-s, 0f);
            Blooms(new Vector2(side, h.yMin + 9f), new Vector2(side, h.yMax - 13f), inside, 0);
            Blooms(new Vector2(side - s * 5f, h.yMin + 4.4f), new Vector2(h.center.x + s * 1.3f, h.yMin + 4.4f), Vector2.up, 1);
            Blooms(new Vector2(side - s * 8f, h.yMax - 4.2f), new Vector2(HouseDoor.x + s * 15f, h.yMax - 4.2f), Vector2.down, 0);
            Flower(bush[2], new Vector2(side - s * .6f, h.yMin + 5f), .75f, -.04f);
            StreetLamp(root, "Lampu_Desa", On(new Vector2(side - s * 1.2f, h.yMax - 6f)), s > 0 ? 180f : 0f).name = "Lampu_Desa";
        }
        Blooms(new Vector2(HouseDoor.x - 26f, HouseDoor.y + 16.6f), new Vector2(HouseDoor.x - 12f, HouseDoor.y + 16.6f), Vector2.up, 1); Blooms(new Vector2(HouseDoor.x + 11f, HouseDoor.y + 16.6f), new Vector2(HouseDoor.x + 16f, HouseDoor.y + 16.6f), Vector2.up, 1);
        foreach (var (cell, l) in flowers) Bunch(root, $"Bunga_Ladang_{cell.x}_{cell.y}", l, false); foreach (var (cell, l) in before) if (flowers.TryGetValue(cell, out var mine)) mine.AddRange(l); else flowers[cell] = l;
        // Frogs on the banks of the lily pond and the pond in the wood.
        var frogs = new GameObject("Katak (muncul saat main)").AddComponent<PondFrogs>(); frogs.transform.SetParent(root, false); frogs.model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/mesh/World/SatwaLiar/Katak.prefab"); frogs.waterHeight = Sea - .02f; frogs.size = 1.7f; Vector2 lilyMiddle = new(145f, 623f);
        foreach (var (middle, count) in new[] { (lilyMiddle, 5), (WoodPond, 4) }) for (int i = 0; i < count; i++) { float a = (i + R() * .5f) * Mathf.PI * 2f / count; Vector2 way = new(Mathf.Cos(a), Mathf.Sin(a)); for (float far = 8f; far < 60f; far += 1f) { Vector2 p = middle + way * far; if (Wet(p) < RiverHalf + 2.5f || High(p) < .35f) continue; frogs.homes.Add(On(p)); frogs.ponds.Add(InWorld(middle, 0f)); break; } }
        log.AppendLine($"katak {frogs.homes.Count}");
        // Where nobody hoes, the farm goes wild again.
        var wild = new GameObject("Ladang Liar (tumbuh saat main)").AddComponent<FieldOvergrowth>(); wild.transform.SetParent(root, false); wild.grass = fodder.grass; wild.rockLook = FarmStone(); wild.wildTree = AssetDatabase.LoadAssetAtPath<TreeDefinition>(Root + "/Resources/Trees/Wild Forest.asset");
        GameObject Model(string path) { var m = AssetDatabase.LoadAssetAtPath<GameObject>(Root + path); if (m == null) log.AppendLine("model tidak ada: " + path); return m; } ItemSO Item(string path) => AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/" + path + ".asset");
        var bag = Item("Fishing/Junk/Plastic Bag");
        foreach (var rule in wild.rules) switch (rule.kind)
        {
            case FieldOvergrowth.Growth.Grass: rule.models = new[] { fodder.clump }; break;
            case FieldOvergrowth.Growth.Weed: rule.models = new[] { "Tanaman Daun A", "Tanaman Daun B", "Semak Hijau 2" }.Select(Meadowy).Where(m => m != null).Select(m => Painted(m)).ToArray(); break;
            case FieldOvergrowth.Growth.Wood: rule.models = Enumerable.Range(1, 3).Select(WildLog).ToArray(); rule.items = new[] { Item("Materials/Wood") }; break;
            case FieldOvergrowth.Growth.Tree: rule.models = new[] { "BirchTree_02", "BirchTree_06", "OakTree_02", "OakTree_07", "FirTree_01" }.Select(n => FellableTree($"P_{n}_Summer")).Where(m => m != null).ToArray(); break;
            case FieldOvergrowth.Growth.Litter: rule.models = new[] { bag.worldPrefab, Model("/Art/Fishing/Catch Models/Junk/Empty Bottle/Empty Bottle.prefab") }; rule.items = new[] { bag, Item("Fishing/Junk/Empty Bottle") }; break;
        }
        Rect Ground(float x0, float y0, float x1, float y1) { Vector3 a = InWorld(new Vector2(x0, y1), 0f), b = InWorld(new Vector2(x1, y0), 0f); return Rect.MinMaxRect(a.x, a.z, b.x, b.z); } wild.clearAtStart.Add(Ground(322f, 340f, 428f, 404f)); wild.clearAtStart.Add(Ground(300f, 340f, 440f, 372f));
        log.AppendLine($"betani: {number} petak ladang, pohon {trees}, batu {rocks}, rumput {tufts.Count}, bunga {blooms}");
    }
}
