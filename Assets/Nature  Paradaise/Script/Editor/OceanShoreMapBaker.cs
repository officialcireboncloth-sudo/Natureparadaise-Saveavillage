using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class OceanShoreMapBaker
{
    private const string MenuPath = "Nature Paradise/Map/Bake Ocean Shore Map";
    private const string MapPath = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    private const string OceanFolder = "Assets/Nature  Paradaise/Material/World/Ocean";
    private const string MaterialPath = OceanFolder + "/M_Laut_Map.mat";
    private const string ShoreMapPath = OceanFolder + "/Peta_Kedalaman_Laut.png";

    private const float MaxDepth = 12f;
    private const float MaxShoreDistance = 32f;
    // Shore distance is stored signed (negative on land) and shifted by this much, so the waterline lies
    // between texels and bilinear filtering draws it as a smooth curve instead of 0.8 m stair steps.
    private const float ShoreOffset = 4f;
    private const float TerrainBorderFade = 16f;
    private const float PreferredMetresPerTexel = 0.8f;
    private const int MaxSize = 2048;

    [MenuItem(MenuPath)]
    private static void Bake()
    {
        Scene scene = SceneManager.GetSceneByPath(MapPath);
        if (!scene.isLoaded)
        {
            Debug.LogError("Open Map.unity before baking the ocean shoreline.");
            return;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        MeshRenderer[] ocean = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(false))
            .Where(renderer => renderer.name == "Water")
            .ToArray();
        Terrain[] terrains = Terrain.activeTerrains
            .Where(terrain => terrain.gameObject.scene == scene && terrain.terrainData != null)
            .ToArray();
        if (material == null || ocean.Length != 1 || terrains.Length == 0)
        {
            Debug.LogError("The ocean bake needs one active Water mesh, the ocean material and at least one Terrain in Map.");
            return;
        }

        float seaLevel = ocean[0].transform.position.y;
        Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.GetPosition();
            Vector3 end = origin + terrain.terrainData.size;
            minimum = Vector2.Min(minimum, new Vector2(origin.x, origin.z));
            maximum = Vector2.Max(maximum, new Vector2(end.x, end.z));
        }

        // A border at full offshore depth also supplies the clamped value outside the map.
        Vector2 border = Vector2.one * (MaxShoreDistance + 4f);
        minimum -= border;
        Vector2 span = maximum + border - minimum;
        float cellSize = Mathf.Max(PreferredMetresPerTexel, Mathf.Max(span.x, span.y) / MaxSize);
        int width = Mathf.Min(MaxSize, Mathf.CeilToInt(span.x / cellSize));
        int height = Mathf.Min(MaxSize, Mathf.CeilToInt(span.y / cellSize));
        var depth = new float[width * height];
        Array.Fill(depth, MaxDepth);
        var terrainInfluence = new float[depth.Length];
        foreach (Terrain terrain in terrains)
            SampleTerrain(terrain, seaLevel, minimum, cellSize, width, height, depth, terrainInfluence);

        if (!Array.Exists(depth, value => value <= 0f))
        {
            Debug.LogError("No coastline was found above the current Water level.");
            return;
        }

        float[] distance = SignedShoreDistance(depth, width, height, cellSize);
        var pixels = new Color32[depth.Length];
        for (int index = 0; index < pixels.Length; index++)
        {
            float shoreline = Mathf.Max(0f, distance[index]);
            // Fade raw height data into a continuous shore profile across Terrain tile edges.
            float shoreDepth = 0.08f + shoreline * 0.42f;
            float colorDepth = Mathf.Lerp(shoreDepth, Mathf.Max(0f, depth[index]), terrainInfluence[index]);
            pixels[index] = new Color32(Encode(colorDepth, MaxDepth),
                Encode(distance[index] + ShoreOffset, MaxShoreDistance + ShoreOffset), 0, 255);
        }

        Texture2D map = SaveMap(pixels, width, height);
        material.SetTexture("_ShoreMap", map);
        material.SetVector("_ShoreMapRect", new Vector4(minimum.x, minimum.y,
            1f / (width * cellSize), 1f / (height * cellSize)));
        material.SetVector("_ShoreMapRange", new Vector4(MaxDepth, MaxShoreDistance + ShoreOffset, 0f, ShoreOffset));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log($"Ocean shore map baked from {terrains.Length} terrains at {width} × {height} ({map.format}).", material);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBake()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetSceneByPath(MapPath).isLoaded;
    }

    private static void SampleTerrain(Terrain terrain, float seaLevel, Vector2 minimum,
        float cellSize, int width, int height, float[] depth, float[] terrainInfluence)
    {
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.GetPosition();
        Vector3 size = data.size;
        int resolution = data.heightmapResolution;
        int holesResolution = data.holesResolution;
        float[,] heights = data.GetHeights(0, 0, resolution, resolution);
        bool[,] ground = data.GetHoles(0, 0, holesResolution, holesResolution);

        int xMin = Mathf.Max(0, Mathf.CeilToInt((origin.x - minimum.x) / cellSize - 0.5f));
        int zMin = Mathf.Max(0, Mathf.CeilToInt((origin.z - minimum.y) / cellSize - 0.5f));
        int xMax = Mathf.Min(width, Mathf.CeilToInt((origin.x + size.x - minimum.x) / cellSize - 0.5f));
        int zMax = Mathf.Min(height, Mathf.CeilToInt((origin.z + size.z - minimum.y) / cellSize - 0.5f));
        for (int z = zMin; z < zMax; z++)
        {
            float v = (minimum.y + (z + 0.5f) * cellSize - origin.z) / size.z;
            float mapZ = Mathf.Clamp01(v) * (resolution - 1);
            int lowerZ = Mathf.Min((int)mapZ, resolution - 2);
            int holeZ = Mathf.Clamp((int)(v * holesResolution), 0, holesResolution - 1);
            for (int x = xMin; x < xMax; x++)
            {
                float u = (minimum.x + (x + 0.5f) * cellSize - origin.x) / size.x;
                int holeX = Mathf.Clamp((int)(u * holesResolution), 0, holesResolution - 1);
                if (!ground[holeZ, holeX])
                    continue;

                float mapX = Mathf.Clamp01(u) * (resolution - 1);
                int lowerX = Mathf.Min((int)mapX, resolution - 2);
                float a = Mathf.Lerp(heights[lowerZ, lowerX], heights[lowerZ, lowerX + 1], mapX - lowerX);
                float b = Mathf.Lerp(heights[lowerZ + 1, lowerX], heights[lowerZ + 1, lowerX + 1], mapX - lowerX);
                float worldHeight = origin.y + Mathf.Lerp(a, b, mapZ - lowerZ) * size.y;
                int index = z * width + x;
                float sample = seaLevel - worldHeight;
                if (sample >= depth[index])
                    continue;

                depth[index] = sample;
                float borderX = Mathf.Min(u, 1f - u) * size.x;
                float borderZ = Mathf.Min(v, 1f - v) * size.z;
                float t = Mathf.Clamp01(Mathf.Min(borderX, borderZ) / TerrainBorderFade);
                terrainInfluence[index] = t * t * (3f - 2f * t);
            }
        }
    }

    // Metres to the waterline: positive in the water, negative on land. The waterline is placed between a
    // land and a water texel where the terrain height crosses the sea level, then the field is smoothed so
    // the chamfer distance does not show its 45° facets.
    private static float[] SignedShoreDistance(float[] depth, int width, int height, float step)
    {
        float[] toLand = ShoreDistance(depth, width, height, step, water: true);
        float[] toWater = ShoreDistance(depth, width, height, step, water: false);
        var signed = new float[depth.Length];
        for (int index = 0; index < depth.Length; index++)
        {
            bool wet = depth[index] > 0f;
            // Sub-texel crossing: how far this texel's height is from sea level, compared with a neighbour across the line.
            float across = wet ? toLand[index] : toWater[index];
            float fraction = 0.5f;
            if (across <= step * 1.01f)
            {
                float other = OppositeNeighbourDepth(depth, width, height, index, wet);
                float total = Mathf.Abs(depth[index]) + Mathf.Abs(other);
                if (total > 1e-4f)
                    fraction = Mathf.Clamp(Mathf.Abs(depth[index]) / total, 0.05f, 0.95f);
            }
            float metres = across - step + fraction * step;
            signed[index] = wet ? metres : -metres;
        }
        return Blur(Blur(signed, width, height), width, height);
    }

    private static float OppositeNeighbourDepth(float[] depth, int width, int height, int index, bool wet)
    {
        int x = index % width, z = index / width;
        float best = 0f;
        bool found = false;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if ((dx == 0 && dz == 0) || (dx != 0 && dz != 0)) continue;
            int nx = x + dx, nz = z + dz;
            if (nx < 0 || nz < 0 || nx >= width || nz >= height) continue;
            float d = depth[nz * width + nx];
            if ((d > 0f) == wet) continue;
            if (!found || Mathf.Abs(d) < Mathf.Abs(best)) { best = d; found = true; }
        }
        return best;
    }

    private static float[] Blur(float[] field, int width, int height)
    {
        var result = new float[field.Length];
        for (int z = 0; z < height; z++)
        for (int x = 0; x < width; x++)
        {
            float sum = 0f, weight = 0f;
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = Mathf.Clamp(x + dx, 0, width - 1), nz = Mathf.Clamp(z + dz, 0, height - 1);
                float w = (dx == 0 ? 2f : 1f) * (dz == 0 ? 2f : 1f);
                sum += field[nz * width + nx] * w;
                weight += w;
            }
            result[z * width + x] = sum / weight;
        }
        return result;
    }

    // Distance from each texel to the nearest texel of the other kind (land for water, water for land).
    private static float[] ShoreDistance(float[] depth, int width, int height, float step, bool water)
    {
        var distance = new float[depth.Length];
        for (int index = 0; index < depth.Length; index++)
            distance[index] = (depth[index] > 0f) != water ? 0f : MaxShoreDistance + step;

        // Propagate distance across orthogonal and diagonal neighbors in opposite passes.
        Sweep(0, 0, 1);
        Sweep(width - 1, height - 1, -1);
        return distance;

        void Sweep(int startX, int startZ, int direction)
        {
            float diagonal = step * Mathf.Sqrt(2f);
            for (int z = startZ; z >= 0 && z < height; z += direction)
            {
                int neighborZ = z - direction;
                for (int x = startX; x >= 0 && x < width; x += direction)
                {
                    int index = z * width + x;
                    float nearest = distance[index];
                    if (nearest == 0f)
                        continue;

                    int previousX = x - direction;
                    if (previousX >= 0 && previousX < width)
                        nearest = Mathf.Min(nearest, distance[z * width + previousX] + step);
                    if (neighborZ >= 0 && neighborZ < height)
                    {
                        int row = neighborZ * width;
                        nearest = Mathf.Min(nearest, distance[row + x] + step);
                        if (x > 0)
                            nearest = Mathf.Min(nearest, distance[row + x - 1] + diagonal);
                        if (x + 1 < width)
                            nearest = Mathf.Min(nearest, distance[row + x + 1] + diagonal);
                    }
                    distance[index] = nearest;
                }
            }
        }
    }

    private static byte Encode(float value, float range)
    {
        return (byte)Mathf.RoundToInt(Mathf.Clamp01(value / range) * 255f);
    }

    private static Texture2D SaveMap(Color32[] pixels, int width, int height)
    {
        byte[] png = ImageConversion.EncodeArrayToPNG(pixels,
            UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, (uint)width, (uint)height);
        File.WriteAllBytes(ShoreMapPath, png);

        AssetDatabase.ImportAsset(ShoreMapPath, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(ShoreMapPath);
        importer.sRGBTexture = false;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.alphaSource = TextureImporterAlphaSource.None;
        var settings = importer.GetDefaultPlatformTextureSettings();
        settings.maxTextureSize = MaxSize;
        settings.format = TextureImporterFormat.RG16;
        settings.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ShoreMapPath);
    }
}

