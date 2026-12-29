using System;
using UnityEngine;

/// <summary>
/// Expanding rings drawn by the ocean, lake and river shaders (WaterCommon.hlsl) where the player
/// wades, a line is cast or a fish is caught. Positions go to a small global ring buffer.
/// </summary>
public static class WaterRipples
{
    // Must match NP_WATER_RIPPLES in Material/World/WaterCommon.hlsl.
    const int Count = 8;
    static readonly int RipplesId = Shader.PropertyToID("_NPWaterRipples");
    static readonly Vector4[] ripples = new Vector4[Count];
    static int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Array.Clear(ripples, 0, Count);
        next = 0;
        Shader.SetGlobalVectorArray(RipplesId, ripples);
    }

    /// <summary>Starts a ring on the water surface at <paramref name="surface"/>; strength 0–1 sets size and brightness.</summary>
    public static void Emit(Vector3 surface, float strength = 1f)
    {
        if (!Application.isPlaying) return;
        // URP feeds _Time.y from Time.time (not time since level load): after starting from the main menu the two
        // differ by the time spent in the menu, which made every ring look already expired.
        ripples[next] = new Vector4(surface.x, surface.z, Time.time, Mathf.Clamp01(strength));
        next = (next + 1) % Count;
        Shader.SetGlobalVectorArray(RipplesId, ripples);
    }
}
