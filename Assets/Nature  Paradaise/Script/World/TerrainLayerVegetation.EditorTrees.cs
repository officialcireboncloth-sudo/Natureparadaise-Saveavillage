#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TreeLayerRule = TerrainVegetationProfile.TreeLayerRule;

public sealed partial class TerrainLayerVegetation
{
    void UpdatePaintInEditor()
    {
        if (this != null && !Application.IsPlaying(gameObject) && HasTreePaintRules())
            ProcessPendingPaint();
    }

    void RefreshAfterUndo()
    {
        if (Application.IsPlaying(gameObject) || !HasTreePaintRules() || terrain == null || terrain.terrainData == null)
            return;
        var data = terrain.terrainData;
        needsPaintSync = true;
        QueueRegion(new RectInt(0, 0, data.alphamapWidth, data.alphamapHeight), data.alphamapWidth, data.alphamapHeight);
    }

    bool HasTreePaintRules() => profile != null &&
        (IsTreePaintRule(profile.trees) ||
         Array.Exists(profile.additionalTreeLayers ?? Array.Empty<TreeLayerRule>(), IsTreePaintRule));

    static bool IsTreePaintRule(TreeLayerRule rule) =>
        rule?.terrainLayer != null && rule.prefabs != null && rule.prefabs.Length > 0;

    void RebuildPaintedTrees(RectInt region)
    {
        if (Application.IsPlaying(gameObject) || !HasTreePaintRules() || region.width <= 0 || region.height <= 0)
            return;
        var data = terrain.terrainData;
        var layers = data.terrainLayers;
        var rules = new List<(TreeLayerRule rule, int layer, int seed)>();
        AddRule(profile.trees, profile.seed);
        var additional = profile.additionalTreeLayers ?? Array.Empty<TreeLayerRule>();
        for (int i = 0; i < additional.Length; i++)
            AddRule(additional[i], profile.seed + (i + 1) * 113);

        if (rules.Count == 0 && paintedTrees.Count == 0) return;

        void AddRule(TreeLayerRule rule, int seed)
        {
            if (!IsTreePaintRule(rule)) return;
            int layer = Array.IndexOf(layers, rule.terrainLayer);
            if (layer >= 0) rules.Add((rule, layer, seed));
        }

        int width = data.detailWidth;
        int height = data.detailHeight;
        var obsolete = new HashSet<(GameObject, Vector2Int)>();
        var retained = new List<PaintedTree>(paintedTrees.Count);
        foreach (var tree in paintedTrees)
        {
            var key = (tree.prefab, tree.position);
            var cell = DetailCell(tree.position.x / 1000000f, tree.position.y / 1000000f, width, height);
            if (region.Contains(cell)) obsolete.Add(key);
            else retained.Add(tree);
        }
        int ownedOutsideRegion = retained.Count;

        var prototypes = new List<TreePrototype>(data.treePrototypes);
        var instances = new List<TreeInstance>();
        var occupied = new HashSet<Vector2Int>();
        foreach (var tree in data.treeInstances)
        {
            var key = PositionKey(tree.position.x, tree.position.z);
            if (tree.prototypeIndex >= 0 && tree.prototypeIndex < prototypes.Count &&
                obsolete.Remove((prototypes[tree.prototypeIndex].prefab, key)))
                continue;
            instances.Add(tree);
            occupied.Add(key);
        }
        int previousPrototypeCount = prototypes.Count;
        if (rules.Count > 0)
        {
            var exclusions = FindObjectsByType<TerrainVegetationExclusion>(FindObjectsSortMode.None);
            var fields = FindObjectsByType<FieldArea>(FindObjectsSortMode.None);
            var modelHeights = new Dictionary<GameObject, float>();
            int alphaWidth = data.alphamapWidth, alphaHeight = data.alphamapHeight;
            int x0 = Mathf.FloorToInt(region.xMin * (float)alphaWidth / width);
            int z0 = Mathf.FloorToInt(region.yMin * (float)alphaHeight / height);
            int x1 = Mathf.Min(alphaWidth, Mathf.CeilToInt(region.xMax * (float)alphaWidth / width));
            int z1 = Mathf.Min(alphaHeight, Mathf.CeilToInt(region.yMax * (float)alphaHeight / height));
            var paint = data.GetAlphamaps(x0, z0, x1 - x0, z1 - z0);
            foreach (var (rule, layer, seed) in rules)
            {
                float spacing = Mathf.Max(2, rule.spacing);
                int minStems = Mathf.Max(1, rule.stemsPerSite.x);
                int maxStems = Mathf.Max(minStems, rule.stemsPerSite.y);
                float radius = maxStems > 1 ? Mathf.Max(0, rule.clusterRadius) : 0;
                // Include neighbouring sites whose outer stems can land inside this paint region.
                int firstX = Mathf.Max(0, Mathf.FloorToInt((region.xMin * data.size.x / width - radius) / spacing));
                int firstZ = Mathf.Max(0, Mathf.FloorToInt((region.yMin * data.size.z / height - radius) / spacing));
                int lastX = Mathf.Min(Mathf.CeilToInt(data.size.x / spacing),
                    Mathf.CeilToInt((region.xMax * data.size.x / width + radius) / spacing));
                int lastZ = Mathf.Min(Mathf.CeilToInt(data.size.z / spacing),
                    Mathf.CeilToInt((region.yMax * data.size.z / height + radius) / spacing));
                for (int z = firstZ; z < lastZ; z++)
                for (int x = firstX; x < lastX; x++)
                {
                    float centreU = (x + .17f + .66f * Random01(x, z, seed + 41)) * spacing / data.size.x;
                    float centreV = (z + .17f + .66f * Random01(x, z, seed + 43)) * spacing / data.size.z;
                    if (centreU >= 1 || centreV >= 1) continue;
                    AddStem(rule, layer, x, z, seed, centreU, centreV);
                    if (radius == 0) continue;

                    int stemCount = minStems + Mathf.FloorToInt(Random01(x, z, seed + 73) * (maxStems - minStems + 1));
                    float heading = Random01(x, z, seed + 79);
                    for (int stem = 1; stem < stemCount; stem++)
                    {
                        int stemSeed = seed + stem * 587;
                        float angle = (heading + (stem - 1 + .3f * Random01(x, z, stemSeed + 83)) / (stemCount - 1)) * 2 * Mathf.PI;
                        float distance = radius * Mathf.Lerp(.55f, 1, Random01(x, z, stemSeed + 89));
                        AddStem(rule, layer, x, z, stemSeed,
                            centreU + Mathf.Cos(angle) * distance / data.size.x,
                            centreV + Mathf.Sin(angle) * distance / data.size.z);
                    }
                }
            }

            void AddStem(TreeLayerRule rule, int layer, int x, int z, int seed, float u, float v)
            {
                if (u < 0 || v < 0 || u >= 1 || v >= 1 || !region.Contains(DetailCell(u, v, width, height))) return;
                int px = Mathf.Clamp(Mathf.FloorToInt(u * alphaWidth), x0, x1 - 1) - x0;
                int pz = Mathf.Clamp(Mathf.FloorToInt(v * alphaHeight), z0, z1 - 1) - z0;
                if (paint[pz, px, layer] < rule.minimumPaintWeight || data.GetSteepness(u, v) > rule.maximumSlope ||
                    data.IsHole(Mathf.FloorToInt(u * data.holesResolution), Mathf.FloorToInt(v * data.holesResolution))) return;
                float elevation = data.GetInterpolatedHeight(u, v);
                var point = terrain.transform.position + new Vector3(u * data.size.x, elevation, v * data.size.z);
                if (elevation < rule.minimumTerrainHeight || Blocked(point, exclusions, fields)) return;
                var prefab = PickTreePrefab(rule, elevation, x, z, seed);
                var key = PositionKey(u, v);
                if (prefab == null || !occupied.Add(key)) return;
                int index = prototypes.FindIndex(p => p.prefab == prefab);
                if (index < 0)
                {
                    index = prototypes.Count;
                    prototypes.Add(new TreePrototype { prefab = prefab });
                }
                float scale = PickTreeScale(rule, prefab, modelHeights, x, z, seed);
                instances.Add(new TreeInstance
                {
                    position = new Vector3(u, elevation / data.size.y, v), prototypeIndex = index,
                    rotation = Random01(x, z, seed + 59) * Mathf.PI * 2,
                    widthScale = scale, heightScale = scale, color = Color.white, lightmapColor = Color.white
                });
                retained.Add(new PaintedTree { prefab = prefab, position = key });
            }
        }
        if (retained.Count == ownedOutsideRegion && paintedTrees.Count == ownedOutsideRegion) return;
        if (prototypes.Count != previousPrototypeCount) data.treePrototypes = prototypes.ToArray();
        data.SetTreeInstances(instances.ToArray(), false);
        paintedTrees = retained;
        terrain.Flush();
        EditorUtility.SetDirty(data);
        EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    static GameObject PickTreePrefab(TreeLayerRule rule, float elevation, int x, int z, int seed)
    {
        float roll = Random01(x, z, seed + 67) * 100f;
        foreach (var variant in rule.modelVariations ?? Array.Empty<TerrainVegetationProfile.TreeModelVariation>())
        {
            if (variant?.prefab == null || elevation < variant.elevationRange.x || elevation > variant.elevationRange.y)
                continue;
            roll -= Mathf.Clamp(variant.percentage, 0, 100);
            if (roll < 0) return variant.prefab;
        }
        int index = Mathf.FloorToInt(Random01(x, z, seed + 47) * rule.prefabs.Length);
        return rule.prefabs[index];
    }

    static float PickTreeScale(TreeLayerRule rule, GameObject prefab,
        Dictionary<GameObject, float> modelHeights, int x, int z, int seed)
    {
        float sample = Random01(x, z, seed + 53);
        var bands = rule.sizeBands;
        if (bands == null || bands.Length == 0) return Mathf.Lerp(.72f, 1.04f, sample);

        float total = 0;
        foreach (var band in bands)
            if (band != null && band.heightRange.x > 0 && band.heightRange.y >= band.heightRange.x)
                total += Mathf.Max(0, band.percentage);

        float roll = Random01(x, z, seed + 71) * total;
        foreach (var band in bands)
        {
            if (band == null || band.percentage <= 0 || band.heightRange.x <= 0 || band.heightRange.y < band.heightRange.x)
                continue;
            roll -= band.percentage;
            if (roll >= 0) continue;
            if (!modelHeights.TryGetValue(prefab, out float height))
            {
                height = GetTreeModelHeight(prefab);
                modelHeights.Add(prefab, height);
            }
            if (height > 0) return Mathf.Lerp(band.heightRange.x, band.heightRange.y, sample) / height;
            break;
        }
        return Mathf.Lerp(.72f, 1.04f, sample);
    }

    static float GetTreeModelHeight(GameObject prefab)
    {
        var lodGroup = prefab.GetComponentInChildren<LODGroup>(true);
        var renderers = lodGroup != null && lodGroup.lodCount > 0
            ? lodGroup.GetLODs()[0].renderers
            : prefab.GetComponentsInChildren<Renderer>(true);
        float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
        foreach (var renderer in renderers)
        {
            if (renderer == null) continue;
            var bounds = renderer.localBounds;
            var matrix = renderer.localToWorldMatrix;
            float y = matrix.MultiplyPoint3x4(bounds.center).y;
            float radius = Mathf.Abs(matrix.m10) * bounds.extents.x + Mathf.Abs(matrix.m11) * bounds.extents.y +
                           Mathf.Abs(matrix.m12) * bounds.extents.z;
            bottom = Mathf.Min(bottom, y - radius);
            top = Mathf.Max(top, y + radius);
        }
        return Mathf.Max(0, top - bottom);
    }

    static Vector2Int DetailCell(float u, float v, int w, int h) => new(Mathf.FloorToInt(u * w), Mathf.FloorToInt(v * h));
    static Vector2Int PositionKey(float u, float v) => new(Mathf.RoundToInt(u * 1000000), Mathf.RoundToInt(v * 1000000));
}
#endif
