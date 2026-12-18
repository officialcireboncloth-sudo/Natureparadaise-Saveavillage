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
    static void ResetCache()
    {
        cachedFish = null;
        openWater = null;
    }

    // Open water: anywhere on the sea, a river or a lake outside the marked spots. One hidden, inactive spot is
    // moved to each such cast (inactive so it never joins the registry, map markers or cues).
    const float OpenWaterReach = 11f;
    const float OpenWaterFirstReach = 6f;
    const float OpenWaterStep = 0.5f;
    static FishingSpot openWater;
    FishingArea area;
    bool areaResolved;
    internal bool IsOpenWater { get; private set; }

    /// <summary>Zona ikan tempat spot ini berada (null di luar zona).</summary>
    public FishingArea Area
    {
        get
        {
            if (!areaResolved) { area = FishingArea.Find(transform.position, waterType); areaResolved = true; }
            return area;
        }
    }

    public string Island => FishingArea.IslandAt(transform.position);

    static FishingSpot OpenWaterSpot
    {
        get
        {
            if (openWater != null) return openWater;
            var go = new GameObject("Open Water Fishing") { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            openWater = go.AddComponent<FishingSpot>();
            openWater.IsOpenWater = true;
            openWater.maximumCastDistance = OpenWaterReach;
            openWater.baseJunkChance = 0.12f;
            return openWater;
        }
    }

    static bool TryOpenWater(Vector3 origin, Vector3 facing, float power, out FishingSpot spot, out Vector3 point, out float reach)
    {
        spot = null;
        point = default;
        reach = 0f;
        float first = -1f, last = -1f, surface = 0f;
        FishingWaterType type = FishingWaterType.Ocean;
        for (float distance = MinimumCastDistance + OpenWaterStep; distance <= OpenWaterReach; distance += OpenWaterStep)
        {
            if (FishingWaterSurface.TrySample(origin + facing * distance, out float y, out FishingWaterType sampleType) &&
                (first < 0f || sampleType == type))
            {
                if (first < 0f)
                {
                    if (distance > OpenWaterFirstReach) break;
                    first = distance;
                    surface = y;
                    type = sampleType;
                }
                last = distance;
            }
            else if (first >= 0f) break;
        }
        if (first < 0f || Mathf.Abs(surface - origin.y) > ShoreHeightAllowance + 1.5f) return false;
        reach = Mathf.Clamp01(power);
        point = origin + facing * Mathf.Lerp(first, last, reach);
        point.y = surface;

        spot = OpenWaterSpot;
        spot.transform.position = new Vector3(point.x, surface - LandingOffset, point.z);
        spot.waterType = type;
        spot.area = FishingArea.Find(point, type);
        spot.areaResolved = true;
        spot.locationName = spot.area != null ? spot.area.DisplayName : $"{FishingArea.WaterLabel(type)} Pulau {FishingArea.IslandAt(point)}";
        return true;
    }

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

        if (spot == null) return TryOpenWater(origin, facing, power, out spot, out point, out reach);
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
                definition.MatchesCast(spotId, bait, reach) &&
                (definition.requiredOffering == null || FishingOffering.Has(definition.fishId, day)))
                result.Add(definition);
        return result;
    }

    /// <summary>A legendary of this place that still wants this item as today's offering.</summary>
    internal FishDefinitionSO LegendaryWanting(ItemSO offering, int day)
    {
        if (offering == null) return null;
        foreach (var fish in FishDefinitions)
            if (fish != null && fish.rarity == FishRarity.Legendary && fish.requiredOffering == offering &&
                (string.IsNullOrWhiteSpace(fish.requiredSpotId) ? fish.CanSpawnIn(waterType) : fish.requiredSpotId == spotId) &&
                !FishingOffering.Has(fish.fishId, day))
                return fish;
        return null;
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
        return FishingCatchTable.RollZoned(eligible, junkPool, baseJunkChance, Area, Island, hour,
            bait, rodLevel, skillLevel, Random.value, Random.value);
    }

    internal string GetLegendaryHint(int day = -1)
    {
        if (string.IsNullOrWhiteSpace(spotId)) return string.Empty;
        foreach (var fish in FishDefinitions)
        {
            if (fish == null || fish.rarity != FishRarity.Legendary || fish.requiredSpotId != spotId)
                continue;
            string bait = fish.requiredBait != null ? $" · {fish.requiredBait.itemName}" : string.Empty;
            string reach = fish.minimumCastPower >= 0.67f ? " · Lempar jauh" : string.Empty;
            string offering = fish.requiredOffering == null ? string.Empty
                : day >= 0 && FishingOffering.Has(fish.fishId, day) ? " · Sesajen diterima"
                : $" · Sesajen {fish.requiredOffering.itemName}";
            return $"{fish.startHour:00}:00-{fish.endHour:00}:00 · Joran Lv.{fish.requiredRodLevel}{bait}{reach}{offering}";
        }
        return string.Empty;
    }
}
