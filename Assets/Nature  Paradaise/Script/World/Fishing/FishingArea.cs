using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zona ikan di peta (kode dari Nature_Paradise_43_Fishing_Data, mis. "C-R03"). Ikan yang zona rumahnya di sini
/// paling sering muncul; zona juga tampil di peta dunia dan namanya dipakai di Buku Ikan.
/// </summary>
[DisallowMultipleComponent]
public sealed class FishingArea : MonoBehaviour
{
    static readonly List<FishingArea> Registry = new();

    [SerializeField] string zoneId = "X-00";
    [SerializeField] string displayName = "Zona Ikan";
    [SerializeField, Tooltip("A, B, C atau gabungan seperti AB.")] string island = "A";
    [SerializeField] FishingWaterType waterType = FishingWaterType.Ocean;
    [SerializeField, Min(5f)] float radius = 35f;

    public string ZoneId => zoneId;
    public string DisplayName => displayName;
    public string Island => island;
    public FishingWaterType WaterType => waterType;
    public float Radius => radius;
    public static IReadOnlyList<FishingArea> All => Registry;

    public void Configure(string id, string label, string islandCode, FishingWaterType type, float zoneRadius)
    {
        zoneId = id;
        displayName = label;
        island = islandCode;
        waterType = type;
        radius = Mathf.Max(5f, zoneRadius);
    }

    void OnEnable() => Registry.Add(this);
    void OnDisable() => Registry.Remove(this);

    /// <summary>Nearest zone of this water type whose circle holds the point, or null.</summary>
    public static FishingArea Find(Vector3 point, FishingWaterType type)
    {
        FishingArea best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (FishingArea area in Registry)
        {
            if (area == null || area.waterType != type) continue;
            Vector3 offset = area.transform.position - point;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > area.radius || distance >= bestDistance) continue;
            best = area;
            bestDistance = distance;
        }
        return best;
    }

    /// <summary>
    /// Pulau tempat titik berada (laut di sekitarnya ikut pulau terdekat). Batas utara-selatan antar pulau
    /// mengikuti posisi pulau setelah didekatkan: A di selatan, B di tengah, C di utara.
    /// </summary>
    public static string IslandAt(Vector3 point) => point.z < 457f ? "A" : point.z < 722f ? "B" : "C";

    public static string WaterLabel(FishingWaterType type) => type switch
    {
        FishingWaterType.River => "Sungai",
        FishingWaterType.Lake => "Danau",
        FishingWaterType.Pond => "Kolam",
        _ => "Laut"
    };

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
