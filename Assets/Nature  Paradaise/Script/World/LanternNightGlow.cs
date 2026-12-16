using UnityEngine;

/// <summary>
/// Kaca lentera (material ber-emission) hanya bercahaya saat malam, sama seperti lampu yang dinyalakan
/// OutdoorNightLighting. Siang hari kaca tampak seperti kaca biasa. Satu cek ringan tiap 0,5 detik.
/// </summary>
[DisallowMultipleComponent]
public sealed class LanternNightGlow : MonoBehaviour
{
    [SerializeField] string glowMaterialName = "Kaca";
    [SerializeField, Range(0f, 1f)] float dayGlow = 0.05f;

    readonly System.Collections.Generic.List<(Renderer renderer, int index, Color emission)> glows = new();
    MaterialPropertyBlock block;
    float nextTick, applied = -1f;
    GardenLightingProfile profile;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        block = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = r.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null && materials[i].name.Contains(glowMaterialName) && materials[i].HasProperty(EmissionId))
                    glows.Add((r, i, materials[i].GetColor(EmissionId)));
        }
    }

    void Update()
    {
        if (Time.unscaledTime < nextTick || glows.Count == 0) return;
        nextTick = Time.unscaledTime + 0.5f;
        if (profile == null) profile = Resources.Load<GardenLightingProfile>("World/Garden Lighting");
        float hour = TimeManager.Instance != null ? TimeManager.Instance.CurrentTimeHours : 12f;
        float night = 1f - DayNightCycle.GetDaylightWeight(hour,
            profile != null ? profile.dawnHour : 5f, profile != null ? profile.duskHour : 18f);
        float glow = Mathf.Lerp(dayGlow, 1f, night);
        if (Mathf.Abs(glow - applied) < 0.01f) return;
        applied = glow;
        foreach (var (renderer, index, emission) in glows)
        {
            if (renderer == null) continue;
            renderer.GetPropertyBlock(block, index);
            block.SetColor(EmissionId, emission * glow);
            renderer.SetPropertyBlock(block, index);
        }
    }
}
