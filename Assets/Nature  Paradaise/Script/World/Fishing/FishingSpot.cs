using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
/// <summary>Zona mandiri yang menerima cast dan menentukan pool ikan.</summary>
public sealed class FishingSpot : MonoBehaviour
{
    static readonly List<FishingSpot> Registry = new();
    static FishDefinitionSO[] cachedFish;
    const float MinimumCastDistance = 1f;
    const float LandingOffset = 0.06f;
    const float ShoreHeightAllowance = 4.5f;

    [SerializeField, Min(0.5f), Tooltip("Radius zona dalam meter. Position menentukan pusat dan tinggi zona.")]
    float radius = 1.5f;
    [SerializeField, Min(MinimumCastDistance)] float maximumCastDistance = 12f;
    [SerializeField] string locationName;
    [SerializeField, Tooltip("ID unik untuk ikan yang hanya muncul di spot ini.")] string spotId;

    [SerializeField, Tooltip("Tipe perairan untuk menyaring daftar ikan zona ini.")]
    FishingWaterType waterType = FishingWaterType.Lake;
    [SerializeField, Tooltip("Kosong memakai semua ikan yang cocok dengan tipe air. Isi untuk membatasi spesies di spot ini.")]
    List<FishDefinitionSO> fishPool = new();
    [Header("Junk Loot")]
    [SerializeField, Range(0f, 1f)] float baseJunkChance = 0.12f;
    [SerializeField] List<ItemSO> junkPool = new();
    FishingSpotCue cue;
    string mapMarkerId;

    public string LocationName => string.IsNullOrWhiteSpace(locationName) ? waterType switch
    {
        FishingWaterType.River => "Sungai",
        FishingWaterType.Lake => "Danau",
        FishingWaterType.Pond => "Kolam",
        _ => "Laut"
    } : locationName;
    public string SpotId => spotId;
    public FishingWaterType WaterType => waterType;
    public IReadOnlyList<FishDefinitionSO> FishPool => fishPool;
    public float MaximumCastDistance => maximumCastDistance;
    public float Radius => radius;
    public Vector3 LandingCenter => transform.position + Vector3.up * LandingOffset;
    internal static IReadOnlyList<FishingSpot> All => Registry;
    internal string MapMarkerId => mapMarkerId ??= "fishing." +
        (string.IsNullOrWhiteSpace(spotId) ? SceneObjectPath(transform) : spotId);
    IEnumerable<FishDefinitionSO> FishDefinitions => fishPool.Count > 0
        ? fishPool
        : cachedFish ??= Resources.LoadAll<FishDefinitionSO>("Fishing");

    public void ConfigureLocation(FishingWaterType type, string displayName, float zoneRadius = 1.5f)
    {
        waterType = type;
        locationName = displayName;
        radius = Mathf.Max(0.5f, zoneRadius);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => cachedFish = null;

    void OnEnable() => Registry.Add(this);

    void OnDisable()
    {
        Registry.Remove(this);
        cue?.Hide();
    }

    static string SceneObjectPath(Transform target)
    {
        return target.parent == null ? target.gameObject.scene.name + "/" + target.name :
            SceneObjectPath(target.parent) + "/" + target.name;
    }

    internal static FishingSpot FindNearby(Vector3 position)
    {
        FishingSpot closest = null;
        float nearestDistanceSquared = float.PositiveInfinity;
        foreach (var spot in Registry)
        {
            Vector3 offset = spot.LandingCenter - position;
            float distanceSquared = offset.x * offset.x + offset.z * offset.z;
            float reach = spot.maximumCastDistance + spot.radius;
            if (Mathf.Abs(offset.y) > ShoreHeightAllowance || distanceSquared > reach * reach ||
                distanceSquared >= nearestDistanceSquared) continue;
            closest = spot;
            nearestDistanceSquared = distanceSquared;
        }
        return closest;
    }

    internal void ShowCue(Camera camera, Vector3 playerPosition, bool readyToCast, bool showBadge)
    {
        Vector3 offset = LandingCenter - playerPosition;
        if (camera == null || (!readyToCast && (Mathf.Abs(offset.y) > 10f || offset.sqrMagnitude > 26f * 26f)))
        {
            cue?.Hide();
            return;
        }
        if (cue == null)
            cue = new FishingSpotCue(transform);
        cue.Refresh(camera, LandingCenter, radius, readyToCast, showBadge);
    }

    internal void HideCue() => cue?.Hide();

    public static bool TryFindCastPoint(Transform player, Vector3 facing, out FishingSpot spot, out Vector3 point)
        => TryFindCastPoint(player, facing, 1f, out spot, out point, out _);

    public static bool TryFindCastPoint(Transform player, Vector3 facing, float power, out FishingSpot spot, out Vector3 point, out float reach)
    {
        spot = null;
        point = default;
        reach = 0f;
        if (player == null) return false;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.01f)
        {
            facing = player.forward;
            facing.y = 0f;
            if (facing.sqrMagnitude < 0.01f) return false;
        }
        facing.Normalize();
        Vector3 origin = player.position;
        float firstDistance = float.PositiveInfinity;
        float lastDistance = 0f;
        float nearestHeightDifference = float.PositiveInfinity;
        // Intersect the horizontal aim with each zone's circle in world space.
        foreach (FishingSpot entry in Registry)
        {
            if (entry == null) continue;
            Vector3 offset = entry.transform.position - origin;
            float along = offset.x * facing.x + offset.z * facing.z;
            float across = offset.x * facing.z - offset.z * facing.x;
            float halfSpanSquared = entry.radius * entry.radius - across * across;
            if (halfSpanSquared < 0f) continue;

            float halfSpan = Mathf.Sqrt(halfSpanSquared);
            float near = Mathf.Max(MinimumCastDistance, along - halfSpan);
            float far = Mathf.Min(entry.maximumCastDistance, along + halfSpan);
            float heightDifference = Mathf.Abs(offset.y);
            if (near > far || near > firstDistance || (near == firstDistance && heightDifference >= nearestHeightDifference)) continue;

            spot = entry;
            firstDistance = near;
            lastDistance = far;
            nearestHeightDifference = heightDifference;
        }

        if (spot == null) return false;
        reach = Mathf.Clamp01(power);
        point = origin + facing * Mathf.Lerp(firstDistance, lastDistance, reach);
        point.y = spot.LandingCenter.y;
        return true;
    }

    public List<FishDefinitionSO> GetEligibleFish(int day, int hour, WeatherType weather, int rodLevel,
        ItemSO bait = null, float reach = 1f)
    {
        List<FishDefinitionSO> result = new();
        foreach (FishDefinitionSO definition in FishDefinitions)
            if (definition != null && definition.IsAvailable(waterType, day, hour, weather, rodLevel) &&
                definition.MatchesCast(spotId, bait, reach))
                result.Add(definition);
        return result;
    }

    internal List<FishDefinitionSO> GetRareFishForTesting()
    {
        List<FishDefinitionSO> result = new();
        foreach (FishDefinitionSO definition in FishDefinitions)
            if (definition != null && definition.rarity >= FishRarity.Rare && definition.CanSpawnIn(waterType))
                result.Add(definition);
        return result;
    }

    internal (FishDefinitionSO fish, ItemSO junk) RollCatch(int day, int hour, WeatherType weather,
        int rodLevel, ItemSO bait, float reach, int skillLevel)
    {
        var eligible = GetEligibleFish(day, hour, weather, rodLevel, bait, reach);
        return FishingCatchTable.Roll(eligible, junkPool, baseJunkChance, bait, skillLevel,
            Random.value, Random.value);
    }

    internal string GetLegendaryHint()
    {
        if (string.IsNullOrWhiteSpace(spotId)) return string.Empty;
        foreach (var fish in FishDefinitions)
        {
            if (fish == null || fish.rarity != FishRarity.Legendary || fish.requiredSpotId != spotId)
                continue;
            string bait = fish.requiredBait != null ? $" · {fish.requiredBait.itemName}" : string.Empty;
            string reach = fish.minimumCastPower >= 0.67f ? " · Lempar jauh" : string.Empty;
            return $"{fish.startHour:00}:00-{fish.endHour:00}:00 · Joran Lv.{fish.requiredRodLevel}{bait}{reach}";
        }
        return string.Empty;
    }
}
