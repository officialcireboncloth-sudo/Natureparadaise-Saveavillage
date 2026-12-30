using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where the lamps, bridges, benches, flowers and stones along the roads of the wild island (Pulau C) stand. Computed
/// from the painted road by WildRoadPlanner (editor), shown by <see cref="WildRoads"/>. Resources/World/Wild Road Plan.
/// </summary>
public sealed class WildRoadPlan : ScriptableObject
{
    public const string ResourcePath = "World/Wild Road Plan";

    [Serializable]
    public struct Model
    {
        public GameObject prefab;
        [Tooltip("Blocks the player: a slim post for lamps and signs, a box for benches.")]
        public bool post, box;
        [Tooltip("Pagar: memakai collider bawaan modelnya.")]
        public bool fence;
        [Tooltip("Small greenery: phones show only half of it.")]
        public bool small;
        [Tooltip("Butterflies like to stay around it.")]
        public bool flower;
        [Tooltip("Pohon: batangnya tidak ikut goyang saat tersentuh.")]
        public bool tree, blossom;
        [Tooltip("Pucuk bunga atau rumput tempat kupu-kupu hinggap (ruang lokal prefab).")]
        public List<Vector3> perches;
    }

    [Serializable]
    public struct Piece
    {
        public int model;
        public Vector3 position;
        public Quaternion rotation;
        public float scale;
    }

    [Serializable]
    public struct Bridge
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 scale;
    }

    /// <summary>A repaint of the road at runtime: along the points, either new dirt or the old dirt back to grass.</summary>
    [Serializable]
    public struct Stroke
    {
        public List<Vector2> points;
        public float halfWidth;
        public bool erase;
    }

    public enum StoneKind { Loose, Step }

    [Serializable]
    public struct Stone
    {
        public Vector3 position;
        public float yaw, size;
        public StoneKind kind;
    }

    [Header("Bentuk jalan (dipakai saat main, aset terrain tidak berubah)")]
    public List<Stroke> strokes = new();
    [Tooltip("Jalur ke puncak: xyz titik tengah jalan, w setengah lebar.")]
    public List<Vector4> trail = new();
    public int dirtLayer = 1, grassLayer;

    [Header("Batu tangga jalur puncak")]
    public Material stoneMaterial;
    public List<Vector2> stoneUvs = new();
    public List<Stone> stones = new();

    [Header("Padang savana")]
    public Vector2 savannaCentre, savannaSize;
    public List<Herd> herds = new();

    [Serializable]
    public struct Herd
    {
        public string kind;
        public List<GameObject> prefabs;
        public AnimationClip idle, eat, walk, run;
        public Vector2 home;
        public int count;
        public float scale, walkSpeed, runSpeed, shy, width;
    }

    [Tooltip("Pohon di pulau: dari sini daun berguguran.")]
    public List<Vector3> trees = new();
    [Tooltip("Pohon berbunga pink: kelopaknya yang gugur.")]
    public List<Vector3> blossoms = new();

    const float Shoulder = 2.6f;

    /// <summary>Ground height with the summit trail cut into the slope: level across the path, blended out beside it.</summary>
    public float Shaped(Vector2 p, float ground)
    {
        float best = float.MaxValue, height = 0f, half = 0f;
        for (int i = 1; i < trail.Count; i++)
        {
            Vector4 a = trail[i - 1], b = trail[i];
            Vector2 from = new(a.x, a.z), leg = new Vector2(b.x, b.z) - from;
            if (Mathf.Abs(p.x - a.x) > 12f || Mathf.Abs(p.y - a.z) > 12f) continue;
            float t = Mathf.Clamp01(Vector2.Dot(p - from, leg) / Mathf.Max(.0001f, leg.sqrMagnitude));
            float d = (p - from - leg * t).magnitude - Mathf.Lerp(a.w, b.w, t);
            if (d >= best) continue;
            best = d; height = Mathf.Lerp(a.y, b.y, t); half = 1f;
        }
        if (half == 0f || best > Shoulder) return ground;
        float blend = Mathf.Clamp01(best / Shoulder);
        return Mathf.Lerp(height, ground, blend * blend * (3f - 2f * blend));
    }

    /// <summary>Applies one stroke to terrain paint. maps covers the alphamap from (x0, z0); cell = metres per pixel.</summary>
    public void Paint(float[,,] maps, int x0, int z0, Vector2 origin, Vector2 cell, Stroke stroke)
    {
        int h = maps.GetLength(0), w = maps.GetLength(1), layers = maps.GetLength(2);
        float reach = stroke.halfWidth + .8f;
        for (int i = 1; i < stroke.points.Count; i++)
        {
            Vector2 a = stroke.points[i - 1], b = stroke.points[i], leg = b - a;
            int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - reach - origin.x) / cell.x) - x0), maxX = Mathf.Min(w - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + reach - origin.x) / cell.x) - x0);
            int minZ = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - reach - origin.y) / cell.y) - z0), maxZ = Mathf.Min(h - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + reach - origin.y) / cell.y) - z0);
            for (int z = minZ; z <= maxZ; z++)
            for (int x = minX; x <= maxX; x++)
            {
                var p = new Vector2(origin.x + (x + x0 + .5f) * cell.x, origin.y + (z + z0 + .5f) * cell.y);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, leg) / Mathf.Max(.0001f, leg.sqrMagnitude));
                float d = (p - a - leg * t).magnitude + (Mathf.PerlinNoise(p.x * .9f, p.y * .9f) - .5f) * .5f;
                float amount = Mathf.SmoothStep(1f, 0f, (d - stroke.halfWidth + .35f) / .7f);
                if (amount <= 0f) continue;
                if (stroke.erase)
                {
                    float moved = maps[z, x, dirtLayer] * amount;
                    maps[z, x, dirtLayer] -= moved;
                    maps[z, x, grassLayer] += moved;
                }
                else
                {
                    if (maps[z, x, dirtLayer] >= amount) continue;
                    float before = 1f - maps[z, x, dirtLayer], keep = before > .001f ? (1f - amount) / before : 0f;
                    for (int l = 0; l < layers; l++) if (l != dirtLayer) maps[z, x, l] *= keep;
                    maps[z, x, dirtLayer] = amount;
                }
            }
        }
    }

    /// <summary>0 outside the savanna, 1 well inside; the edge wanders.</summary>
    public float Savanna(Vector2 p)
    {
        if (savannaSize.x <= 0f) return 0f;
        Vector2 q = p - savannaCentre;
        float d = new Vector2(q.x / savannaSize.x, q.y / savannaSize.y).magnitude + (Mathf.PerlinNoise(p.x * .045f + 31f, p.y * .045f + 7f) - .5f) * .5f;
        return Mathf.SmoothStep(1f, 0f, (d - .72f) / .28f);
    }

    public GameObject bridgePrefab;
    public List<Bridge> bridges = new();
    public List<Model> models = new();
    public List<Piece> pieces = new();
}
