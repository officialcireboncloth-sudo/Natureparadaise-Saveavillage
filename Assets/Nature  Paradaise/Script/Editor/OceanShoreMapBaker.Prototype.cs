using System;
using UnityEditor;
using UnityEngine;

internal static partial class OceanShoreMapBaker
{
    /// <summary>The same shore map, for one island outside Map.unity: its own picture and its own sea material.</summary>
    internal static void BakeOne(Terrain terrain, float seaLevel, string mapPath, Material material, Func<float, float, float> stream)
    {
        Vector3 origin = terrain.GetPosition(), size = terrain.terrainData.size;
        Vector2 border = Vector2.one * (MaxShoreDistance + 4f);
        Vector2 minimum = new Vector2(origin.x, origin.z) - border;
        Vector2 span = new Vector2(size.x, size.z) + border * 2f;
        const float cell = .5f;
        int width = Mathf.CeilToInt(span.x / cell), height = Mathf.CeilToInt(span.y / cell);
        var depth = new float[width * height];
        Array.Fill(depth, MaxDepth);
        var influence = new float[depth.Length];
        SampleTerrain(terrain, seaLevel, minimum, cell, width, height, depth, influence);
        float[] distance = SignedShoreDistance(depth, width, height, cell);
        var pixels = new Color32[depth.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            // A stream is too narrow for the swash of the sea: it counts as lying a few metres off the shore.
            float calm = stream(minimum.x + (i % width + .5f) * cell, minimum.y + (i / width + .5f) * cell);
            distance[i] += calm * 4.5f;
            depth[i] = Mathf.Max(depth[i], calm * 1.3f);
            float shore = .08f + Mathf.Max(0f, distance[i]) * .42f;
            pixels[i] = new Color32(Encode(Mathf.Lerp(shore, Mathf.Max(0f, depth[i]), influence[i]), MaxDepth),
                Encode(distance[i] + ShoreOffset, MaxShoreDistance + ShoreOffset), 0, 255);
        }
        material.SetTexture("_ShoreMap", SaveMap(mapPath, pixels, width, height, TextureImporterFormat.RGB24, MaxSize));
        material.SetVector("_ShoreMapRect", new Vector4(minimum.x, minimum.y, 1f / (width * cell), 1f / (height * cell)));
        material.SetVector("_ShoreMapRange", new Vector4(MaxDepth, MaxShoreDistance + ShoreOffset, 0f, ShoreOffset));
        material.SetTexture("_SwampCutout", null);
        material.SetVector("_SwampCutoutRect", Vector4.zero);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
    }
}
