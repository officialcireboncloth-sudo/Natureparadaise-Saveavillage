using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[RequireComponent(typeof(Volume))]
public sealed class GardenWorldLook : MonoBehaviour
{
    public GardenLightingProfile profile;
    Volume volume;
    Bloom bloom;
    ColorAdjustments grade;
    float baseBloom, baseThreshold, baseExposure;
    // Local post-processing boxes placed in the world (e.g. "Summer Post Processing" over Pulau B) switched to
    // ACES tonemapping and a dark vignette at their edges, so walking towards some buildings or the bridge
    // suddenly darkened the picture. In play they are turned off, so this one look applies everywhere.
    readonly System.Collections.Generic.List<Volume> outdoorLooks = new();
    static readonly int NoonGrassPeakId = Shader.PropertyToID("_NPNoonGrassPeak");
    void OnDisable() => Shader.SetGlobalFloat(NoonGrassPeakId, 0);
    void OnEnable()
    {
        volume = GetComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 5;
        if (profile != null) volume.sharedProfile = profile.postProcessing;
        if (Application.isPlaying && profile != null)
        {
            // Volume.profile clones the components; time-of-day adjustments never write the authored asset.
            var runtimeProfile = volume.profile;
            if (runtimeProfile.TryGet(out bloom))
            { baseBloom = bloom.intensity.value; baseThreshold = bloom.threshold.value; }
            if (runtimeProfile.TryGet(out grade)) baseExposure = grade.postExposure.value;
            outdoorLooks.Clear();
            foreach (Volume local in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (local == volume || local.isGlobal || local.gameObject.scene != gameObject.scene) continue;
                local.weight = 0f;
                outdoorLooks.Add(local);
            }
        }
    }
    void LateUpdate()
    {
        bool outdoors = WeatherSystem.IsPlayerOutdoors();
        if (volume != null) volume.weight = outdoors ? 1 : 0;
        foreach (Volume look in outdoorLooks)
            if (look != null) look.weight = 0f;
        if (!Application.isPlaying || profile == null || !profile.useTimeOfDayPalette)
        { Shader.SetGlobalFloat(NoonGrassPeakId, 0); return; }
        float peak = TimeManager.Instance != null ? DayNightCycle.GetNoonPeakWeight(TimeManager.Instance.CurrentTimeHours) : 0;
        // Clouds soften the noon glow instead of making rain look like full summer sun.
        if (WeatherSystem.Instance != null && WeatherSystem.Instance.CurrentWeather != WeatherType.Sunny)
            peak *= WeatherSystem.Instance.CurrentWeather == WeatherType.PartlyCloudy ? .65f : .25f;
        Shader.SetGlobalFloat(NoonGrassPeakId, WeatherSystem.IsPlayerOutdoors() ? peak : 0);
        if (bloom != null)
        {
            bloom.intensity.Override(Mathf.Lerp(baseBloom, profile.noonBloomIntensity, peak));
            bloom.threshold.Override(Mathf.Lerp(baseThreshold, profile.noonBloomThreshold, peak));
        }
        float night = TimeManager.Instance != null ? 1f - DayNightCycle.GetDaylightWeight(
            TimeManager.Instance.CurrentTimeHours, profile.dawnHour, profile.duskHour) : 0;
        // Modest night grading leaves local warm lamps visible, without boosting the entire landscape.
        if (bloom != null) bloom.threshold.Override(Mathf.Lerp(bloom.threshold.value, 1.3f, night));
        if (grade != null) grade.postExposure.Override(baseExposure + profile.noonExposureBoost * peak - .3f * night);
    }
}
