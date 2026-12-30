using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The meadow of <see cref="WildRoads"/>: replaces the grass painted on the island with the lawn and flowers of the
/// <see cref="MeadowCoverPlan"/>. Only on the terrain copy that exists while playing, a piece per frame.
/// </summary>
public sealed partial class WildRoads
{
    const int Block = 64;
    static float CoverDistance => Mobile ? 30f : 58f;
    static float CoverDensity => Mobile ? .5f : 1f;
    MeadowCoverPlan cover;

    /// <summary>How far the meadow has grown, for tests: 1 = done.</summary>
    public static float MeadowGrown { get; private set; }

    bool GrowMeadow(TerrainData data)
    {
        if (cover == null) cover = Resources.Load<MeadowCoverPlan>(MeadowCoverPlan.ResourcePath);
        if (cover == null || cover.width != data.detailWidth || cover.height != data.detailHeight || cover.grass == null) return false;
        var kinds = new DetailPrototype[cover.plants.Count];
        for (int i = 0; i < kinds.Length; i++)
        {
            MeadowCoverPlan.Plant plant = cover.plants[i];
            if (plant.prefab == null) return false;
            kinds[i] = new DetailPrototype
            {
                prototype = Mobile && plant.phone != null ? plant.phone : plant.prefab, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minWidth = plant.size.x, maxWidth = plant.size.y, minHeight = plant.size.x, maxHeight = plant.size.y,
                noiseSeed = 31 + i * 17, noiseSpread = .3f, density = 1f, healthyColor = Color.white, dryColor = Color.white,
                positionJitter = 1f, alignToGround = plant.species > 0 ? .3f : .8f, holeEdgePadding = .1f
            };
        }
        TintGround(island);
        data.detailPrototypes = kinds;
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        island.detailObjectDistance = CoverDistance;
        island.detailObjectDensity = CoverDensity;
        ClearOldGreenery(island.GetPosition(), data.size);
        if (Mobile) LightenForPhone();
        MeadowGrown = 0f;
        StartCoroutine(Grow(data, root));
        return true;
    }

    const string Tinted = " (Meadow)";
    readonly Dictionary<TerrainLayer, TerrainLayer> tints = new();

    /// <summary>Brighter grass and a warmer road on this island only; again after every change of season, which brings new layers.</summary>
    public static void TintGround(Terrain terrain)
    {
        if (instance == null || instance.cover == null || terrain == null || terrain != instance.island) return;
        Vector3 o = terrain.GetPosition(), size = terrain.terrainData.size;
        Shader.SetGlobalVector("_NP_LeafGlowArea", new Vector4(o.x, o.z, o.x + size.x, o.z + size.z));
        Shader.SetGlobalVector("_NP_LeafGlow", instance.cover.leafTint);
        TerrainLayer[] layers = terrain.terrainData.terrainLayers;
        for (int i = 0; i < layers.Length; i++)
        {
            TerrainLayer from = layers[i];
            if (from == null || from.name.Contains(Tinted)) continue;
            bool dirt = i == instance.plan.dirtLayer, grass = from.diffuseTexture != null && from.diffuseTexture.name.IndexOf("grass", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!dirt && !grass) continue;
            if (!instance.tints.TryGetValue(from, out TerrainLayer made) || made == null)
            {
                made = Instantiate(from);
                made.name = from.name + Tinted;
                Color tint = dirt ? instance.cover.dirtTint : instance.cover.grassTint;
                made.diffuseRemapMax = Vector4.Scale(from.diffuseRemapMax, new Vector4(tint.r, tint.g, tint.b, 1f));
                instance.tints[from] = made;
            }
            layers[i] = made;
        }
        terrain.terrainData.terrainLayers = layers;
    }

    /// <summary>Phones draw the island's trees with their simpler models sooner, and small stones without a shadow.</summary>
    void LightenForPhone()
    {
        island.treeLODBiasMultiplier = 1f / PhoneLod;
        GameObject stones = GameObject.Find("Hiasan Pantai/Batu Kecil");
        if (stones == null) return;
        foreach (Renderer r in stones.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Beach greenery that was strewn up into the meadow would stand out there; on the beach it stays.</summary>
    void ClearOldGreenery(Vector3 o, Vector3 size)
    {
        foreach (string name in new[] { "Rumput Pantai", "Tanaman Berdaun" })
        {
            GameObject group = GameObject.Find("Hiasan Pantai/" + name);
            if (group == null) continue;
            foreach (Transform t in group.transform)
            {
                Vector3 p = t.position;
                int x = (int)((p.x - o.x) / size.x * cover.width), z = (int)((p.z - o.z) / size.z * cover.height);
                if (x >= 0 && z >= 0 && x < cover.width && z < cover.height && cover.grass[z * cover.width + x] > 40) t.gameObject.SetActive(false);
            }
        }
    }

    IEnumerator Grow(TerrainData data, Transform life)
    {
        int w = cover.width, h = cover.height, kinds = cover.plants.Count, done = 0, all = ((w + Block - 1) / Block) * ((h + Block - 1) / Block);
        Vector3 o = island.GetPosition();
        var cell = new Vector2(data.size.x / w, data.size.z / h);
        var counts = new int[kinds][,];
        var pattern = new float[cover.patterns.Count];
        for (int z0 = 0; z0 < h; z0 += Block)
        for (int x0 = 0; x0 < w; x0 += Block)
        {
            if (life == null || data == null) yield break; // the island was unloaded meanwhile
            int bw = Mathf.Min(Block, w - x0), bh = Mathf.Min(Block, h - z0);
            for (int k = 0; k < kinds; k++)
                if (counts[k] == null || counts[k].GetLength(0) != bh || counts[k].GetLength(1) != bw) counts[k] = new int[bh, bw];
                else System.Array.Clear(counts[k], 0, counts[k].Length);
            for (int z = 0; z < bh; z++)
            for (int x = 0; x < bw; x++)
            {
                int at = (z + z0) * w + x + x0;
                if (cover.grass[at] == 0) continue;
                float px = o.x + (x + x0 + .5f) * cell.x, pz = o.z + (z + z0 + .5f) * cell.y;
                if (HighFalls.InPool(px, pz) || HighFalls.OnFootpath(px, pz)) continue;
                for (int n = 0; n < pattern.Length; n++) pattern[n] = Mathf.PerlinNoise(px / cover.patterns[n] + 71.3f * n + 200f, pz / cover.patterns[n] + 37.9f * n + 200f);
                for (int k = 0; k < kinds; k++)
                {
                    MeadowCoverPlan.Plant plant = cover.plants[k];
                    if (plant.species > 0 && plant.species != cover.species[at]) continue;
                    float share = plant.species > 0 || plant.pattern < 0 ? 1f : Mathf.InverseLerp(plant.share.x, plant.share.y, pattern[plant.pattern]);
                    if (share <= 0f) continue;
                    float expected = plant.perSquare * cell.x * cell.y * share * ((plant.species > 0 ? cover.bloom[at] : cover.grass[at]) / 255f);
                    int whole = (int)expected;
                    counts[k][z, x] = Mathf.Min(16, whole + (TerrainLayerVegetation.Random01(x + x0, z + z0, 811 + k * 97) < expected - whole ? 1 : 0));
                }
            }
            for (int k = 0; k < kinds; k++) data.SetDetailLayer(x0, z0, k, counts[k]);
            MeadowGrown = ++done / (float)all;
            yield return null;
        }
    }
}
