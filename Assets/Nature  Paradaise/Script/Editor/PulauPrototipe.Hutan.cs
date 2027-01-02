using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Where the great field lay before the square: two lanes of houses, an arena, a few fruit trees, and in the south-west a small wood
// with a pond in it. A row of stepping stones winds through the trees.
internal static partial class PulauPrototipe
{
    static readonly Vector2[] Thicket = P(478,824, 540,822, 640,826, 700,824, 704,880, 700,936, 640,938, 580,924, 524,890, 488,852);
    static readonly Vector2 WoodPond = new(592, 859), WoodPondSize = new(31, 17);
    static readonly Vector2[] WoodTrail = P(716,884, 692,890, 660,904, 612,912, 566,903, 534,880, 522,850, 538,814);
    /// <summary>Above zero outside: pixels to the water of the pond in the wood.</summary>
    static float WoodPondOut(Vector2 p) { Vector2 d = p - WoodPond; return (new Vector2(d.x / WoodPondSize.x, d.y / WoodPondSize.y).magnitude - 1f) * WoodPondSize.y * (1f + .1f * Noise(p, 21f)); }

    /// <summary>The fir of the pack is a giant that we use at a third of its size, but its wind stays that of a giant and pulls it all to one side. Ours hardly moves.</summary>
    static GameObject CalmFir(GameObject fir)
    {
        string path = $"{Home}/Cemara Tenang.prefab"; var copy = Object.Instantiate(fir); copy.name = "Cemara Tenang"; var made = new Dictionary<Material, Material>();
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m =>
        {
            if (m == null || made.TryGetValue(m, out var own)) return m == null ? null : made[m]; string at = $"{Home}/{m.name} Tenang.mat"; own = AssetDatabase.LoadAssetAtPath<Material>(at); if (own == null) { own = new Material(m); AssetDatabase.CreateAsset(own, at); } own.shader = m.shader; own.CopyPropertiesFromMaterial(m);
            foreach (var (key, part) in new[] { ("_WindTreeAmplitude", .15f), ("_WindTreeFlexibility", .15f), ("_WindLeafAmplitude", .22f), ("_WindLeafOffset", .08f), ("_WindLeafTurbulence", .3f) }) if (own.HasProperty(key)) own.SetFloat(key, m.GetFloat(key) * part); EditorUtility.SetDirty(own); AssetDatabase.SaveAssetIfDirty(own); return made[m] = own;
        }).ToArray();
        foreach (var g in copy.GetComponentsInChildren<LODGroup>(true)) { var l = g.GetLODs(); for (int i = 0; i < l.Length; i++) l[i].screenRelativeTransitionHeight *= .3f; g.SetLODs(l); }
        var prefab = PrefabUtility.SaveAsPrefabAsset(copy, path); Object.DestroyImmediate(copy); return prefab;
    }

    static void SmallWood(Transform island, StringBuilder log)
    {
        var root = new GameObject("Hutan Kecil").transform; root.SetParent(island, false); var r = new System.Random(8087); float R() => (float)r.NextDouble(); var inside = Field2.Area(Thicket.ToList(), 60f);
        Vector3 On(Vector2 p, float up = 0f) => InWorld(p, High(p) + up); var before = flowers.ToDictionary(f => f.Key, f => f.Value); flowers.Clear();
        float Trail(Vector2 p) { float d = 99f; for (int i = 0; i + 1 < WoodTrail.Length; i++) d = Mathf.Min(d, Away(p, WoodTrail[i], WoodTrail[i + 1])); return d; }
        string[] kinds = { "P_OakTree_07_Summer", "P_BirchTree_06_Summer", "P_BirchTree_02_Summer", "P_OakTree_02_Summer", "P_FirTree_01_Summer" }; float[] sizes = { .74f, .74f, .7f, .66f, .36f }; var trees = new List<Vector2>(); int plants = 0;
        GameObject Kind(string n) => Painted(AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Pack/Angry Mesh/Stylized Pack - Meadow Environment/Prefabs/Trees/Trees - Summer/{n}.prefab") ?? AssetDatabase_Tree(n)); var wood_ = kinds.Select(Kind).ToArray(); wood_[4] = CalmFir(wood_[4]);
        for (int i = 0; i < 9000 && trees.Count < 84; i++)
        {
            Vector2 p = new(476f + R() * 230f, 820f + R() * 120f); if (inside[p] < 1f || !Spot(p, 4f) || Wet(p) < RiverHalf + 6f || Trail(p) < 7f || PlacesAway(p) < 6f || !Clear(p, 5f) || trees.Any(t => (t - p).sqrMagnitude < Mathf.Pow(Mathf.Lerp(17f, 8.5f, Smooth(-.25f, .3f, Noise(p + Vector2.one * 210f, 34f))), 2f))) continue; // they stand in groups, with light between them
            // None right before the trail, the pond or the seat, or one would see only leaves.
            bool hides = false; for (float up = 6f; up <= 22f && !hides; up += 4f) { Vector2 q = p - Vector2.up * up; hides = Trail(q) < 4f || WoodPondOut(q) < -3f; } if (hides && R() < .9f || Mathf.Abs(p.x - WoodPond.x) < 40f && p.y > WoodPond.y && p.y < WoodPond.y + 74f) continue;
            float which = Noise(p + Vector2.one * 40f, 44f) + .25f * (R() - .5f); int k = which < -.22f ? 4 : which < -.02f ? 0 : which < .14f ? 1 : which < .3f ? 3 : 2; trees.Add(p); float youth = R() < .3f ? .5f + .2f * R() : .88f + .4f * R();
            var go = Stand(root, wood_[k], On(p, -.08f), R() * 360f, Vector3.one * (sizes[k] * youth)); crowns.Add(On(p)); tall.Add(go.transform);
            foreach (var m in go.GetComponentsInChildren<MeshRenderer>()) m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; float real = go.transform.lossyScale.y; var c = go.AddComponent<CapsuleCollider>(); c.radius = .3f / real; c.height = 3f / real; c.center = Vector3.up * (1.2f / real);
        }
        string[] low = { "Rumput Daun", "Tanaman Daun A", "Tanaman Daun B", "Semak Hijau 2", "Semak Limau 1", "Rumput Daun", "Semak Hijau 5" }, bloom = { "Daisy", "Bunga Ungu", "Bunga Biru", "Bunga Pink" }; var taken = new List<Vector2>();
        for (int i = 0; i < 9000 && plants < 400; i++)
        {
            Vector2 p = new(476f + R() * 230f, 820f + R() * 120f); if (inside[p] < -4f || !Spot(p, 1.5f) || Wet(p) < RiverHalf + 2.5f || Trail(p) < 4f || PlacesAway(p) < 3f || !Clear(p, 1f) || !trees.Any(t => (t - p).sqrMagnitude < 46f) && Noise(p, 15f) < .08f && WoodPondOut(p) > 9f || taken.Any(t => (t - p).sqrMagnitude < 7f)) continue; // round the trunks, in drifts and at the pond; open moss between
            taken.Add(p); Flower(Trail(p) < 8f && R() < .6f ? bloom[r.Next(bloom.Length)] : low[r.Next(low.Length)], p, .8f + .35f * R(), -.05f); plants++;
        }
        foreach (var (cell, l) in flowers) Bunch(root, $"Semak_Hutan_{cell.x}_{cell.y}", l, false);
        foreach (var (cell, l) in before) if (flowers.TryGetValue(cell, out var mine)) mine.AddRange(l); else flowers[cell] = l;

        // What lies on the ground of a wood: stumps, a log, mushrooms in small rings.
        GameObject Find(string n) => AssetDatabase.FindAssets(n + " t:prefab").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith("/" + n + ".prefab")).Select(AssetDatabase.LoadAssetAtPath<GameObject>).FirstOrDefault(); int found = 0;
        void Lay(string n, Vector2 p, float turn, float size, bool solid) { var prefab = Find(n); if (prefab == null || !Spot(p, 1.5f) || Wet(p) < RiverHalf + 2f) return; var go = Stand(root, Painted(prefab), On(p, -.03f), turn, Vector3.one * size, solid); found++; if (!solid) foreach (var m in go.GetComponentsInChildren<Renderer>()) m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        foreach (var (n, x, y, t) in new[] { ("P_Stump_01_Summer", 640f, 890f, 20f), ("P_Stump_02_Summer", 546f, 872f, 140f), ("P_Stump_01_Summer", 676f, 916f, 80f), ("P_Log_01_Summer", 548f, 903f, 74f), ("P_Log_02_Summer", 507f, 872f, 130f), ("P_Log_02_Summer", 654f, 870f, 20f), ("P_Stump_02_Summer", 618f, 884f, 10f) }) Lay(n, new(x, y), t, 1f, true);
        // Stones along both sides of the trodden path, now close together, now far apart.
        { var c = new Craft(4711); int stones = 0; foreach (Vector2 q in Even(Curve(WoodTrail, false), 3.4f)) foreach (int s in new[] { -1, 1 }) { if (Noise(q + Vector2.one * (s * 70f), 12f) < .02f) continue; Vector2 p = q + new Vector2(R() - .5f, s * (5.4f + 1.6f * R())); if (Trail(p) < 4.6f || Wet(p) < RiverHalf + 3f || DeckAway(p) < 2f) continue; float size = .1f + .2f * R() * R(); c.Ball(On(p, size * .25f), size, R() < .5f ? Tone.Stone2 : Tone.Stone, 7, .7f); if (R() < .3f) c.Ball(On(p + new Vector2(1.6f, .4f)), size * .6f, Tone.Wall, 6, .7f); stones++; } if (stones > 0) Shown(root, "Batu Jalan Hutan", c.Keep("Batu_Jalan_Hutan"), homePaint).receiveShadows = true; }
        string[] caps_ = { "P_Mushroom_Red_07_Summer", "P_Mushroom_Brown_05_Summer", "P_Mushroom_Red_06_Summer", "P_Mushroom_Brown_12_Summer" };
        foreach (var (x, y) in new[] { (648f, 896f), (552f, 878f), (684f, 920f), (506f, 846f), (606f, 928f), (668f, 846f) }) for (int k = 0; k < 4; k++) Lay(caps_[(k + (int)x) % 4], new Vector2(x, y) + new Vector2(Mathf.Cos(k * 1.7f), Mathf.Sin(k * 1.7f)) * (2f + R() * 2.5f), R() * 360f, .9f + .4f * R(), false);

        const string wet = Root + "/mesh/World/WaterPlants/Rawa15/"; string[] afloat = { "Seroja", "Seroja", "Kiambang" }, bank = { "EkorKucing", "IrisKuning", "Papirus", "Pontederia" }; int shown = 0; var set = new List<Vector2>();
        for (int i = 0; i < 500 && shown < 34; i++)
        {
            Vector2 p = WoodPond + new Vector2(R() - .5f, R() - .5f) * 72f; float o = WoodPondOut(p); bool edge = shown % 2 == 1; if (edge ? o is < -2.5f or > .8f : o > -5f) continue; if (set.Any(q => (q - p).sqrMagnitude < 34f)) continue; set.Add(p);
            var go = ThingAt(wet + (edge ? bank[shown / 2 % 4] : afloat[shown / 2 % 3]) + ".prefab", InWorld(p, edge ? High(p) : .02f), R() * 360f, .95f + .3f * R()); Brighten(go); foreach (var m in go.GetComponentsInChildren<Renderer>()) m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; shown++;
        }
        log.AppendLine($"hutan kecil: {trees.Count} pohon, {plants} tanaman, {found} tunggul dan jamur, {shown} tanaman air");
    }
}
