using UnityEngine;

/// <summary>
/// The glow of lamps, fires and windows of an area, drawn as soft light without real lights, so that a phone can show all of
/// them (real lights: only the nearest few, see <see cref="OutdoorNightLighting"/>). By day nothing of it is drawn.
/// </summary>
public sealed class NightGlow : MonoBehaviour
{
    public Renderer[] shown;
    static readonly int Night = Shader.PropertyToID("_NP_GlowNight");
    GardenLightingProfile profile;
    float next;
    bool on = true;

    void OnEnable() => next = 0f;
    void OnDisable() => Shader.SetGlobalFloat(Night, 0f);

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + .1f;
        if (profile == null) profile = Resources.Load<GardenLightingProfile>("World/Garden Lighting");
        float hour = TimeManager.Instance != null ? TimeManager.Instance.CurrentTimeHours : 12f;
        float night = 1f - DayNightCycle.GetDaylightWeight(hour, profile != null ? profile.dawnHour : 5f, profile != null ? profile.duskHour : 18f);
        Shader.SetGlobalFloat(Night, night);
        if (night > .002f == on) return;
        on = !on;
        foreach (Renderer r in shown) if (r != null) r.enabled = on;
    }
}
