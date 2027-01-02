using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static partial class OceanShoreMapBaker
{
    private const string MenuPath = "Nature Paradise/Map/Bake Ocean Shore Map";
    private const string MapPath = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    private const string OceanFolder = "Assets/Nature  Paradaise/Material/World/Ocean";
    private const string MaterialPath = OceanFolder + "/M_Laut_Map.mat";
    private const string ShoreMapPath = OceanFolder + "/Peta_Kedalaman_Laut.png";
    private const string SwampMaterialPath = "Assets/Nature  Paradaise/Map/TerrainData/Pulau_C/M_Rawa_Pulau_C.mat";
    private const string SwampCutoutPath = OceanFolder + "/Mask_Rawa_Pulau_C.png";

    private const float MaxDepth = 12f;
    private const float MaxShoreDistance = 32f;
    // Shore distance is stored signed (negative on land) and shifted by this much, so the waterline lies
    // between texels and bilinear filtering draws it as a smooth curve instead of 0.8 m stair steps.
    private const float ShoreOffset = 4f;
    private const float TerrainBorderFade = 16f;
    private const float PreferredMetresPerTexel = 0.8f;
    private const int MaxSize = 2048;
    private const float SwampCutoutCellSize = 0.25f;
    private const float SwampEdgePadding = 0.04f;
    private const int SwampCutoutMaxSize = 1024;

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
        // Blue: where rivers flow, so the sea can run up into each river mouth and the river can fade into it.
        MeshRenderer[] rivers = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(false))
            .Where(renderer => renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null
                && renderer.sharedMaterial.shader.name.Contains("River"))
            .ToArray();
        float[] riverMask = RiverMask(rivers, minimum, cellSize, width, height);
        float[] riverMouth = RiverMouth(riverMask, distance, width, height, cellSize);
        var pixels = new Color32[depth.Length];
        for (int index = 0; index < pixels.Length; index++)
        {
            float shoreline = Mathf.Max(0f, distance[index]);
            // Fade raw height data into a continuous shore profile across Terrain tile edges.
            float shoreDepth = 0.08f + shoreline * 0.42f;
            float colorDepth = Mathf.Lerp(shoreDepth, Mathf.Max(0f, depth[index]), terrainInfluence[index]);
            pixels[index] = new Color32(Encode(colorDepth, MaxDepth),
                Encode(distance[index] + ShoreOffset, MaxShoreDistance + ShoreOffset), Encode(riverMouth[index], 1f), 255);
        }

        Texture2D map = SaveMap(ShoreMapPath, pixels, width, height, TextureImporterFormat.RGB24, MaxSize);
        material.SetTexture("_ShoreMap", map);
        material.SetVector("_ShoreMapRect", new Vector4(minimum.x, minimum.y,
            1f / (width * cellSize), 1f / (height * cellSize)));
        material.SetVector("_ShoreMapRange", new Vector4(MaxDepth, MaxShoreDistance + ShoreOffset, 0f, ShoreOffset));
        BakeSwampCutout(scene, material);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        foreach (Material river in rivers.Select(renderer => renderer.sharedMaterial).Distinct())
        {
            river.SetTexture("_ShoreMap", map);
            river.SetVector("_ShoreMapRect", material.GetVector("_ShoreMapRect"));
            river.SetVector("_ShoreMapRange", material.GetVector("_ShoreMapRange"));
            EditorUtility.SetDirty(river);
            AssetDatabase.SaveAssetIfDirty(river);
        }
        Debug.Log($"Ocean shore map baked from {terrains.Length} terrains at {width} × {height} ({map.format}).", material);
    }

    [MenuItem(MenuPath, true)]
    private static bool CanBake()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && SceneManager.GetSceneByPath(MapPath).isLoaded;
    }

    private static void BakeSwampCutout(Scene scene, Material oceanMaterial)
    {
        Material swampMaterial = AssetDatabase.LoadAssetAtPath<Material>(SwampMaterialPath);
        if (swampMaterial == null)
            return;

        var triangles = new List<Vector2>();
        Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (MeshRenderer renderer in scene.GetRootGameObjects()
                     .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(false)))
        {
            if (!renderer.enabled)
                continue;

            int slot = Array.IndexOf(renderer.sharedMaterials, swampMaterial);
            if (slot < 0 || !renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;

            Mesh mesh = filter.sharedMesh;
            int submesh = Mathf.Min(slot, mesh.subMeshCount - 1);
            if (!mesh.isReadable || submesh < 0 || mesh.GetTopology(submesh) != MeshTopology.Triangles)
            {
                Debug.LogWarning("The ocean cutout needs a readable triangle mesh for the swamp. Kept the current mask.", renderer);
                return;
            }

            Vector3[] vertices = mesh.vertices;
            Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
            foreach (int index in mesh.GetIndices(submesh))
            {
                Vector3 vertex = toWorld.MultiplyPoint3x4(vertices[index]);
                var point = new Vector2(vertex.x, vertex.z);
                triangles.Add(point);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }
        }

        if (triangles.Count == 0)
        {
            oceanMaterial.SetTexture("_SwampCutout", null);
            oceanMaterial.SetVector("_SwampCutoutRect", Vector4.zero);
            return;
        }

        // Rasterize the actual swamp submesh, including the openings around dry islands.
        Vector2 border = Vector2.one * (SwampCutoutCellSize * 3f);
        minimum -= border;
        Vector2 span = maximum + border - minimum;
        float cellSize = Mathf.Max(SwampCutoutCellSize, Mathf.Max(span.x, span.y) / SwampCutoutMaxSize);
        int width = Mathf.Min(SwampCutoutMaxSize, Mathf.CeilToInt(span.x / cellSize));
        int height = Mathf.Min(SwampCutoutMaxSize, Mathf.CeilToInt(span.y / cellSize));
        var pixels = new Color32[width * height];
        for (int index = 0; index < triangles.Count; index += 3)
        {
            RasterizeSwampTriangle(triangles[index], triangles[index + 1], triangles[index + 2],
                minimum, cellSize, width, height, pixels);
        }

        Texture2D mask = SaveMap(SwampCutoutPath, pixels, width, height, TextureImporterFormat.R8, SwampCutoutMaxSize);
        oceanMaterial.SetTexture("_SwampCutout", mask);
        oceanMaterial.SetVector("_SwampCutoutRect", new Vector4(minimum.x, minimum.y,
            1f / (width * cellSize), 1f / (height * cellSize)));
    }

    private static void RasterizeSwampTriangle(Vector2 a, Vector2 b, Vector2 c, Vector2 origin,
        float step, int width, int height, Color32[] pixels)
    {
        Vector2 ab = b - a;
        Vector2 bc = c - b;
        Vector2 ca = a - c;
        float area = Cross(ab, c - a);
        if (Mathf.Abs(area) < 0.000001f)
            return;

        float winding = Mathf.Sign(area);
        Vector2 padding = Vector2.one * SwampEdgePadding;
        Vector2 lo = (Vector2.Min(a, Vector2.Min(b, c)) - padding - origin) / step;
        Vector2 hi = (Vector2.Max(a, Vector2.Max(b, c)) + padding - origin) / step;
        int xMin = Mathf.Max(0, Mathf.CeilToInt(lo.x - 0.5f));
        int zMin = Mathf.Max(0, Mathf.CeilToInt(lo.y - 0.5f));
        int xMax = Mathf.Min(width - 1, Mathf.FloorToInt(hi.x - 0.5f));
        int zMax = Mathf.Min(height - 1, Mathf.FloorToInt(hi.y - 0.5f));
        float abLimit = -SwampEdgePadding * ab.magnitude;
        float bcLimit = -SwampEdgePadding * bc.magnitude;
        float caLimit = -SwampEdgePadding * ca.magnitude;
        for (int z = zMin; z <= zMax; z++)
        {
            for (int x = xMin; x <= xMax; x++)
            {
                Vector2 point = origin + new Vector2(x + 0.5f, z + 0.5f) * step;
                if (winding * Cross(ab, point - a) >= abLimit
                    && winding * Cross(bc, point - b) >= bcLimit
                    && winding * Cross(ca, point - c) >= caLimit)
                {
                    pixels[z * width + x] = new Color32(255, 0, 0, 255);
                }
            }
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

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
                // Ground the artist never raised (height 0, the flat floor of the terrain tile) is open sea,
                // not shallows: otherwise the bare corner of a tile shows as a pale square in the sea.
                if (Mathf.Max(Mathf.Max(heights[lowerZ, lowerX], heights[lowerZ, lowerX + 1]),
                        Mathf.Max(heights[lowerZ + 1, lowerX], heights[lowerZ + 1, lowerX + 1])) < 0.0005f)
                    continue;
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

    // Fills the texels covered by river meshes (seen from above), then softens the edge by a couple of metres.
    private static float[] RiverMask(MeshRenderer[] rivers, Vector2 minimum, float cellSize, int width, int height)
    {
        var mask = new float[width * height];
        foreach (MeshRenderer river in rivers)
        {
            Mesh mesh = river.GetComponent<MeshFilter>() != null ? river.GetComponent<MeshFilter>().sharedMesh : null;
            if (mesh == null || !mesh.isReadable) continue;
            Vector3[] vertices = mesh.vertices;
            var points = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 world = river.transform.TransformPoint(vertices[i]);
                points[i] = new Vector2((world.x - minimum.x) / cellSize - 0.5f, (world.z - minimum.y) / cellSize - 0.5f);
            }
            int[] triangles = mesh.triangles;
            for (int t = 0; t < triangles.Length; t += 3)
            {
                Vector2 a = points[triangles[t]], b = points[triangles[t + 1]], c = points[triangles[t + 2]];
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int x1 = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int y1 = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float w0 = ((b.x - x) * (c.y - y) - (c.x - x) * (b.y - y)) / area;
                    float w1 = ((c.x - x) * (a.y - y) - (a.x - x) * (c.y - y)) / area;
                    if (w0 >= -0.02f && w1 >= -0.02f && w0 + w1 <= 1.02f) mask[y * width + x] = 1f;
                }
            }
        }
        // Two box-blur passes of 2 texels each way soften the river outline to a smooth falloff.
        var buffer = new float[mask.Length];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float sum = 0f; int count = 0;
                for (int k = -2; k <= 2; k++) { int xx = x + k; if (xx < 0 || xx >= width) continue; sum += mask[y * width + xx]; count++; }
                buffer[y * width + x] = sum / count;
            }
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float sum = 0f; int count = 0;
                for (int k = -2; k <= 2; k++) { int yy = y + k; if (yy < 0 || yy >= height) continue; sum += buffer[yy * width + x]; count++; }
                mask[y * width + x] = sum / count;
            }
        }
        return mask;
    }

    // 1 where a river meets the open sea, falling to 0 about 12 m upstream (measured along the river, so a
    // channel that runs near the coast does not count as a mouth). The sea runs up the river there.
    private const float MouthLength = 12f;
    private static float[] RiverMouth(float[] river, float[] distance, int width, int height, float cellSize)
    {
        var along = new float[river.Length];
        for (int i = 0; i < along.Length; i++)
            along[i] = distance[i] > 3f ? 0f : float.PositiveInfinity;
        bool Passable(int i) => river[i] > 0.15f || distance[i] > -1f;
        float diagonal = cellSize * 1.41421356f;
        for (int pass = 0; pass < 6; pass++)
        {
            for (int y = 1; y < height - 1; y++)
            for (int x = 1; x < width - 1; x++)
            {
                int i = y * width + x;
                if (!Passable(i)) continue;
                float best = along[i];
                best = Mathf.Min(best, along[i - 1] + cellSize);
                best = Mathf.Min(best, along[i - width] + cellSize);
                best = Mathf.Min(best, along[i - width - 1] + diagonal);
                best = Mathf.Min(best, along[i - width + 1] + diagonal);
                along[i] = best;
            }
            for (int y = height - 2; y >= 1; y--)
            for (int x = width - 2; x >= 1; x--)
            {
                int i = y * width + x;
                if (!Passable(i)) continue;
                float best = along[i];
                best = Mathf.Min(best, along[i + 1] + cellSize);
                best = Mathf.Min(best, along[i + width] + cellSize);
                best = Mathf.Min(best, along[i + width + 1] + diagonal);
                best = Mathf.Min(best, along[i + width - 1] + diagonal);
                along[i] = best;
            }
        }
        var mouth = new float[river.Length];
        for (int i = 0; i < mouth.Length; i++)
            mouth[i] = river[i] * Mathf.Clamp01(1f - along[i] / MouthLength);
        return mouth;
    }

    private static byte Encode(float value, float range)
    {
        return (byte)Mathf.RoundToInt(Mathf.Clamp01(value / range) * 255f);
    }

    private static Texture2D SaveMap(string path, Color32[] pixels, int width, int height,
        TextureImporterFormat format, int maxSize)
    {
        byte[] png = ImageConversion.EncodeArrayToPNG(pixels,
            UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm, (uint)width, (uint)height);
        File.WriteAllBytes(path, png);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.mipmapEnabled = false;
        importer.isReadable = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.alphaSource = TextureImporterAlphaSource.None;
        var settings = importer.GetDefaultPlatformTextureSettings();
        settings.maxTextureSize = maxSize;
        settings.format = format;
        settings.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}

