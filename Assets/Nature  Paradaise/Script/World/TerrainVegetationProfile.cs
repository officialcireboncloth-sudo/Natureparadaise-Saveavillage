using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Nature Paradise/World/Terrain Vegetation Profile")]
public sealed class TerrainVegetationProfile : ScriptableObject
{
    [Serializable]
    public sealed class Variant
    {
        [Tooltip("Single mesh prefab. Setup can extract a Terrain detail prefab from a pack LOD prefab.")]
        public GameObject prefab;
        [Min(0)] public float weight = 1;
        public Vector2 widthScale = new(.9f, 1.15f);
        public Vector2 heightScale = new(.85f, 1.15f);
    }
    [Serializable]
    public sealed class LayerRule
    {
        public string name = "Grass";
        public bool enabled = true;
        public TerrainLayer terrainLayer;
        public TerrainLayer[] additionalTerrainLayers = Array.Empty<TerrainLayer>();
        [Tooltip("Optional: match every Terrain Layer using this diffuse texture.")]
        public Texture2D diffuseTexture;
        [Range(0, 1)] public float minimumPaintWeight = .65f;
        [Tooltip("When enabled, density is the total number of clumps per square metre, shared between variants. Native coverage is calibrated for each mesh size.")]
        public bool useWorldDensity = true;
        [Min(0)] public float density = .14f;
        [Range(0, 90)] public float maximumSlope = 35;
        [Min(0)] public float minimumTerrainHeight;
        [Min(.1f)] public float clusterSize = 8;
        [Range(0, 1)] public float clusterVariation = .15f;
        public List<Variant> variants = new();
    }

    [Serializable]
    public sealed class TreeModelVariation
    {
        public GameObject prefab;
        [Tooltip("Chance to use this model at an eligible tree site. The remaining sites use the main prefabs.")]
        [Range(0, 100)] public float percentage = 10;
        [Tooltip("Minimum and maximum elevation in metres above the Terrain origin.")]
        public Vector2 elevationRange = new(0, 128);
    }

    [Serializable]
    public sealed class TreeSizeBand
    {
        public string name;
        [Tooltip("Share of trees in this size band. The bands are normalized to a total of 100%.")]
        [Range(0, 100)] public float percentage;
        [Tooltip("Target height range in metres. The prefab is scaled uniformly to match.")]
        public Vector2 heightRange;
    }

    [Serializable]
    public sealed class TreeLayerRule
    {
        [Tooltip("Paint this layer to scatter native Terrain tree instances in Edit Mode.")]
        public TerrainLayer terrainLayer;
        public GameObject[] prefabs = Array.Empty<GameObject>();
        public TreeModelVariation[] modelVariations = Array.Empty<TreeModelVariation>();
        public TreeSizeBand[] sizeBands = Array.Empty<TreeSizeBand>();
        [Tooltip("Distance between scatter sites, in metres.")]
        [Min(2)] public float spacing = 8;
        [Tooltip("Inclusive number of trees per scatter site. Use 1 to scatter individual trees.")]
        public Vector2Int stemsPerSite = Vector2Int.one;
        [Tooltip("Maximum distance from the site centre for additional stems, in metres.")]
        [Min(0)] public float clusterRadius;
        [Range(0, 1)] public float minimumPaintWeight = .62f;
        [Range(0, 90)] public float maximumSlope = 30;
        [Min(0)] public float minimumTerrainHeight;
    }
    public int seed = 7331;
    [Min(1)] public float drawDistance = 80;
    [Range(0, 1)] public float densityMultiplier = 1;
    [Tooltip("Used only if terrain has no detail grid. Existing hand-painted details are preserved.")]
    public int initialResolution = 512;
    [Range(8, 128)] public int patchResolution = 16;
    public List<LayerRule> rules = new();
    public TreeLayerRule trees = new();
    public TreeLayerRule[] additionalTreeLayers = Array.Empty<TreeLayerRule>();
}
