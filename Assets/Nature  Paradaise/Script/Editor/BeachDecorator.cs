using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dresses every beach in Map with palms, rock groups, beach grass, leafy plants, fallen coconuts and pebble
// patches, so the sand looks lived in instead of empty. Only on sand (TL_Sand), away from buildings, paths,
// river mouths and steep ground. Deterministic: running it again rebuilds the same "Hiasan Pantai" group.
internal static class BeachDecorator
{
    private const string MenuPath = "Nature Paradise/Map/Decorate Beaches";
    private const string MapPath = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    private const string Root = "Hiasan Pantai";
    private const string OceanFolder = "Assets/Nature  Paradaise/Material/World/Ocean";

    private sealed class Kind
    {
        public string Name;
        public string[] Prefabs;
        public Vector2 Size;          // target size (largest horizontal extent, or height when ByHeight)
        public bool ByHeight;
        public Vector2 Inland;        // metres from the waterline
        public float Spacing;         // minimum distance to another of the same kind
        public float Chance;          // per candidate point, before the clustering noise
        public float Cluster;         // how strongly the clustering noise gates it (0 = even spread)
        public float Sink;            // metres pushed into the sand
        public bool Collider;
        public bool Tilt;
        public bool SinkByHeight;     // Sink is a fraction of the object's height (half-buried boulders)
    }

    private static readonly Kind[] Kinds =
    {
        new Kind { Name = "Batu Besar", Prefabs = new[] {
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB01.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB02.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB07.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpC02.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpC04.fbx" },
            Size = new Vector2(1.8f, 3.4f), Inland = new Vector2(3f, 16f), Spacing = 10f, Chance = 0.05f, Cluster = 0.55f, Sink = 0.3f, SinkByHeight = true, Collider = true },
        new Kind { Name = "Pohon Kelapa", Prefabs = new[] { "Assets/Nature  Paradaise/Prefabs/Trees/Coconut/NP_Coconut_Mature.prefab" },
            Size = new Vector2(6.5f, 9.5f), ByHeight = true, Inland = new Vector2(3f, 22f), Spacing = 7f, Chance = 0.10f, Cluster = 0.45f, Sink = 0.1f, Collider = true, Tilt = true },
        new Kind { Name = "Batu Kecil", Prefabs = new[] {
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB01.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB02.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpB07.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpC02.fbx",
                "Assets/Nature  Paradaise/Pack/SoStylized/Environment/Rocks/Spire/Meshes/SM_RockSpire_RockClumpC04.fbx" },
            Size = new Vector2(0.5f, 1.2f), Inland = new Vector2(0.5f, 15f), Spacing = 3.5f, Chance = 0.10f, Cluster = 0.55f, Sink = 0.25f, SinkByHeight = true },
        new Kind { Name = "Petak Kerikil", Prefabs = new[] {
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Rocks/TFP_Rocks_01A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Rocks/TFP_Rocks_02A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Rocks/TFP_Rocks_03A.prefab" },
            Size = new Vector2(0.35f, 0.75f), Inland = new Vector2(2f, 12f), Spacing = 9f, Chance = 0.04f, Cluster = 0.4f, Sink = 0.02f },
        new Kind { Name = "Tanaman Berdaun", Prefabs = new[] {
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Leafy_Plant_01A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Leafy_Plant_02A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Leafy_Plant_03A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Leafy_Plant_04A.prefab" },
            Size = new Vector2(1.4f, 2.4f), Inland = new Vector2(4f, 22f), Spacing = 3f, Chance = 0.12f, Cluster = 0.6f, Sink = 0.03f },
        new Kind { Name = "Rumput Pantai", Prefabs = new[] {
                "Assets/Nature  Paradaise/Art/StylizedMeadow/Prefabs/Grass_Rosette_A.prefab",
                "Assets/Nature  Paradaise/Art/StylizedMeadow/Prefabs/Grass_Rosette_B.prefab",
                "Assets/Nature  Paradaise/Art/StylizedMeadow/Prefabs/Grass_Rosette_C.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Grass_Patch_01A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Grass/TFP_Grass_Patch_03A.prefab" },
            Size = new Vector2(1.0f, 1.7f), Inland = new Vector2(2.5f, 22f), Spacing = 1.3f, Chance = 0.45f, Cluster = 0.65f, Sink = 0.02f },
        new Kind { Name = "Kelapa Jatuh", Prefabs = new[] {
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Props/Produce/TFP_Coconut_01A.prefab",
                "Assets/Nature  Paradaise/Pack/Toon Series/Toon Farm Pack/Prefabs/Props/Produce/TFP_Coconut_Open_01A.prefab" },
            Size = new Vector2(0.28f, 0.34f), Inland = new Vector2(4f, 16f), Spacing = 6f, Chance = 0f, Sink = 0.05f },
    };

    [MenuItem(MenuPath)]
    public static void Decorate()
    {
        Scene scene = SceneManager.GetSceneByPath(MapPath);
        if (!scene.isLoaded) { Debug.LogError("Open Map.unity before decorating the beaches."); return; }
        bool wasDirty = scene.isDirty;

        Material sea = AssetDatabase.LoadAssetAtPath<Material>(OceanFolder + "/M_Laut_Map.mat");
        var shore = new Texture2D(2, 2);
        shore.LoadImage(File.ReadAllBytes(OceanFolder + "/Peta_Kedalaman_Laut.png"));
        Vector4 rect = sea.GetVector("_ShoreMapRect"), range = sea.GetVector("_ShoreMapRange");

        GameObject old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == Root);
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject(Root);
        SceneManager.MoveGameObjectToScene(root, scene);
        var groups = Kinds.ToDictionary(k => k, k => { var g = new GameObject(k.Name); g.transform.SetParent(root.transform, false); return g.transform; });
        var prefabs = Kinds.ToDictionary(k => k, k => k.Prefabs.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null).ToArray());
        var placed = Kinds.ToDictionary(k => k, k => new List<Vector3>());
        var all = new List<(Vector3 position, float radius)>();
        var random = new System.Random(20261216);
        int[] counts = new int[Kinds.Length];
        int skippedBusy = 0;

        foreach (Terrain terrain in Terrain.activeTerrains.Where(t => t.gameObject.scene == scene))
        {
            TerrainData data = terrain.terrainData;
            int sand = System.Array.FindIndex(data.terrainLayers, l => l != null && l.name.ToLowerInvariant().Contains("sand"));
            if (sand < 0) continue;
            float[,,] splat = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
            Vector3 origin = terrain.GetPosition();
            const float step = 1.2f;
            for (float x = 2f; x < data.size.x - 2f; x += step)
            for (float z = 2f; z < data.size.z - 2f; z += step)
            {
                var point = new Vector3(origin.x + x + (float)(random.NextDouble() - 0.5) * step, 0f,
                    origin.z + z + (float)(random.NextDouble() - 0.5) * step);
                Color c = shore.GetPixelBilinear((point.x - rect.x) * rect.z, (point.z - rect.y) * rect.w);
                float inland = -(c.g * range.y - range.w);
                if (inland < 0.5f || inland > 22f || c.b > 0.02f) continue;
                float u = (point.x - origin.x) / data.size.x, v = (point.z - origin.z) / data.size.z;
                int ax = Mathf.Clamp((int)(u * data.alphamapWidth), 0, data.alphamapWidth - 1);
                int az = Mathf.Clamp((int)(v * data.alphamapHeight), 0, data.alphamapHeight - 1);
                float sandWeight = splat[az, ax, sand];
                if (sandWeight < 0.15f) continue;
                if (data.GetSteepness(u, v) > 22f) continue;
                point.y = terrain.SampleHeight(point) + origin.y;

                // Clusters: slow noise decides where groups of rocks, grass and palms gather.
                float cluster = Mathf.PerlinNoise(point.x * 0.045f + 11.3f, point.z * 0.045f + 7.1f);
                float fine = Mathf.PerlinNoise(point.x * 0.21f + 3.7f, point.z * 0.21f + 19.4f);
                foreach (Kind kind in Kinds)
                {
                    if (kind.Chance <= 0f || prefabs[kind].Length == 0) continue;
                    if (inland < kind.Inland.x || inland > kind.Inland.y) continue;
                    // Rocks and pebbles lie on the sand; plants also grow where the sand blends into grass.
                    bool plant = kind.Name == "Pohon Kelapa" || kind.Name == "Tanaman Berdaun" || kind.Name == "Rumput Pantai" || kind.Name == "Batu Besar";
                    if (sandWeight < (plant ? 0.15f : 0.6f)) continue;
                    float gate = Mathf.Lerp(1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.72f, kind.Name == "Rumput Pantai" ? fine * 0.5f + cluster * 0.5f : cluster)), kind.Cluster);
                    // Grass and leafy plants thicken towards the grass line behind the beach.
                    if (kind.Name == "Rumput Pantai" || kind.Name == "Tanaman Berdaun")
                        gate *= Mathf.Lerp(0.25f, 1f, Mathf.InverseLerp(kind.Inland.x, kind.Inland.y, inland));
                    if (random.NextDouble() > kind.Chance * gate) continue;
                    if (placed[kind].Any(p => (p - point).sqrMagnitude < kind.Spacing * kind.Spacing)) continue;
                    float radius = kind.Size.y * (kind.ByHeight ? 0.12f : 0.5f);
                    if (all.Any(o => (o.position - point).sqrMagnitude < (o.radius + radius) * (o.radius + radius) * 0.6f)) { BusyBy["(dekat hiasan lain) " + kind.Name] = BusyBy.TryGetValue("(dekat hiasan lain) " + kind.Name, out int c0) ? c0 + 1 : 1; continue; }
                    if (Busy(point, kind.ByHeight ? radius + 1.5f : (kind.SinkByHeight ? 0.3f : Mathf.Min(radius, 0.8f)))) { skippedBusy++; continue; }
                    Place(kind, prefabs[kind], point, groups[kind], random);
                    placed[kind].Add(point); all.Add((point, radius));
                    counts[System.Array.IndexOf(Kinds, kind)]++;

                    if (kind.Name == "Pohon Kelapa")
                    {
                        // A couple of fallen coconuts and a leafy plant at the foot of each palm.
                        Kind nut = Kinds.First(k => k.Name == "Kelapa Jatuh"), leafy = Kinds.First(k => k.Name == "Tanaman Berdaun");
                        int nuts = random.Next(0, 3);
                        for (int n = 0; n < nuts; n++)
                        {
                            Vector3 at = point + Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0) * Vector3.forward * (0.9f + (float)random.NextDouble() * 1.2f);
                            at.y = terrain.SampleHeight(at) + origin.y;
                            Place(nut, prefabs[nut], at, groups[nut], random); counts[System.Array.IndexOf(Kinds, nut)]++;
                        }
                        if (random.NextDouble() < 0.6)
                        {
                            Vector3 at = point + Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0) * Vector3.forward * 1.1f;
                            at.y = terrain.SampleHeight(at) + origin.y;
                            Place(leafy, prefabs[leafy], at, groups[leafy], random); counts[System.Array.IndexOf(Kinds, leafy)]++;
                        }
                    }
                    else if (kind.Name == "Petak Kerikil")
                    {
                        // A loose patch of flat grey pebbles in the sand, like the reference.
                        int stones = random.Next(6, 12);
                        for (int n = 0; n < stones; n++)
                        {
                            Vector3 at = point + Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0) * Vector3.forward * ((float)random.NextDouble() * 1.6f);
                            at.y = terrain.SampleHeight(at) + origin.y;
                            GameObject pebble = Place(kind, prefabs[kind], at, groups[kind], random);
                            pebble.transform.localScale = Vector3.Scale(pebble.transform.localScale, new Vector3(1f, 0.45f, 1f));
                            counts[System.Array.IndexOf(Kinds, kind)]++;
                        }
                    }
                    else if (kind.Name == "Batu Besar")
                    {
                        // Big rocks sit in a little family of smaller stones.
                        Kind small = Kinds.First(k => k.Name == "Batu Kecil");
                        int stones = random.Next(1, 4);
                        for (int n = 0; n < stones; n++)
                        {
                            Vector3 at = point + Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0) * Vector3.forward * (1.0f + (float)random.NextDouble() * 1.3f);
                            at.y = terrain.SampleHeight(at) + origin.y;
                            Place(small, prefabs[small], at, groups[small], random); counts[System.Array.IndexOf(Kinds, small)]++;
                        }
                    }
                    break;
                }
            }
        }
        Object.DestroyImmediate(shore);

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        EditorSceneManager.MarkSceneDirty(scene);
        // Save only if the scene had no other unsaved changes, so nobody's own edits get saved by surprise.
        if (!wasDirty) EditorSceneManager.SaveScene(scene);
        string summary = string.Join(", ", Kinds.Select((k, i) => $"{k.Name} {counts[i]} (prefab {prefabs[k].Length})"));
        Debug.Log($"Beaches decorated: {summary} (skipped near buildings/objects: {skippedBusy}). Scene {(wasDirty ? "left unsaved because it already had changes" : "saved")}.");
        File.WriteAllText(Path.Combine("Temp/WaterPreview", "hias.txt"), summary + $"\nbusy {skippedBusy}\nsaved {!wasDirty}\n" + string.Join("\n", BusyBy.OrderByDescending(p => p.Value).Take(25).Select(p => $"{p.Value} {p.Key}")));
        BusyBy.Clear();
    }

    [MenuItem(MenuPath, true)]
    private static bool CanDecorate() => !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetSceneByPath(MapPath).isLoaded;

    private static readonly Dictionary<string, int> BusyBy = new Dictionary<string, int>();

    // Anything solid nearby (buildings, fences, bridges, existing trees) that is not the terrain itself.
    private static bool Busy(Vector3 point, float radius)
    {
        foreach (Collider other in Physics.OverlapSphere(point + Vector3.up * 1.2f, radius + 0.8f, ~0, QueryTriggerInteraction.Ignore))
            // Ground-like meshes spanning a whole beach are not obstacles.
            if (!(other is TerrainCollider) && other.gameObject.layer != LayerMask.NameToLayer("Water")
                && other.bounds.size.x < 30f && other.bounds.size.z < 30f)
            {
                string key = other.name + " (" + other.GetType().Name + ", layer " + LayerMask.LayerToName(other.gameObject.layer) + ")";
                BusyBy[key] = BusyBy.TryGetValue(key, out int n) ? n + 1 : 1;
                return true;
            }
        return false;
    }

    private static GameObject Place(Kind kind, GameObject[] prefabs, Vector3 point, Transform parent, System.Random random)
    {
        GameObject prefab = prefabs[random.Next(prefabs.Length)];
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        instance.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f));
        Bounds bounds = Measure(instance);
        float current = kind.ByHeight ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z);
        float target = Mathf.Lerp(kind.Size.x, kind.Size.y, (float)random.NextDouble());
        if (current > 0.001f) instance.transform.localScale = Vector3.one * (target / current);
        if (kind.SinkByHeight)
            instance.transform.rotation = Quaternion.Euler((float)(random.NextDouble() - 0.5) * 20f, (float)random.NextDouble() * 360f, (float)(random.NextDouble() - 0.5) * 20f);
        if (kind.Tilt)
            instance.transform.rotation = Quaternion.Euler((float)(random.NextDouble() - 0.5) * 12f, (float)random.NextDouble() * 360f, (float)(random.NextDouble() - 0.5) * 12f);
        // Stand on the ground: the bottom of the mesh on the sand, a little sunk in.
        bounds = Measure(instance);
        float sink = kind.SinkByHeight ? kind.Sink * bounds.size.y : kind.Sink * instance.transform.localScale.y;
        instance.transform.position += Vector3.up * (point.y - bounds.min.y - sink);
        if (kind.Collider && instance.GetComponentInChildren<Collider>() == null)
        {
            var capsule = instance.AddComponent<CapsuleCollider>();
            float scale = instance.transform.localScale.y;
            capsule.radius = (kind.ByHeight ? 0.35f : Mathf.Max(bounds.size.x, bounds.size.z) * 0.4f) / scale;
            capsule.height = (kind.ByHeight ? 3f : bounds.size.y) / scale;
            capsule.center = Vector3.up * capsule.height * 0.5f;
        }
        return instance;
    }

    private static Bounds Measure(GameObject instance)
    {
        Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(instance.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }
}
