using System;
using UnityEngine;

/// <summary>
/// Gives an area the bright leaves and lawn of the wild island (Pulau C), for scenes that WildRoads does not look after.
/// The change of season brings new, darker ground layers: they get the tint again, or the blades stand out from the soil.
/// </summary>
[ExecuteAlways]
public sealed class MeadowGlow : MonoBehaviour
{
    public Vector4 area;
    public Color tint = Color.white;
    public Color grassTint = Color.white;
    public Terrain ground;

    static MeadowGlow active;
    TerrainLayer[] before;

    void OnEnable()
    {
        active = this;
        Shader.SetGlobalVector("_NP_LeafGlowArea", area);
        Shader.SetGlobalVector("_NP_LeafGlow", tint);
        if (Application.isPlaying && ground != null) before = ground.terrainData.terrainLayers;
    }

    void OnDisable()
    {
        if (active == this) active = null;
        // The terrain asset is shared with the editor: leave it as it was.
        if (Application.isPlaying && before != null && ground != null) ground.terrainData.terrainLayers = before;
        before = null;
    }

    /// <summary>Called after a season has put its own grass on this terrain.</summary>
    public static void TintGround(Terrain terrain)
    {
        if (active == null || active.ground != terrain || terrain == null) return;
        TerrainLayer[] layers = terrain.terrainData.terrainLayers;
        for (int i = 0; i < layers.Length; i++)
        {
            TerrainLayer from = layers[i];
            if (from == null || !from.name.EndsWith("_Runtime", StringComparison.Ordinal)) continue;
            TerrainLayer made = Instantiate(from);
            made.name = from.name + " (Meadow)"; made.hideFlags = HideFlags.HideAndDontSave;
            Color c = active.grassTint;
            made.diffuseRemapMax = Vector4.Scale(from.diffuseRemapMax, new Vector4(c.r, c.g, c.b, 1f));
            layers[i] = made;
        }
        terrain.terrainData.terrainLayers = layers;
    }
}
