using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NatureParadise.Api.Coop;

/// <summary>
/// The farm of a player who is not in the game, taken from the last save, as members of the same group may see it.
/// </summary>
public static class AwayFarm
{
    /// <summary>
    /// Only what stands on the farm. Everything else in a save (bag, money, chests, letters, quests) stays private, and so
    /// does any field added later until it is listed here.
    /// </summary>
    static readonly string[] Shown =
    [
        "day", "hour", "minute", "hasWeather", "weatherManualOverride", "weatherSeed", "weatherDay", "currentWeather", "tomorrowWeather",
        "previousWeather", "weatherCleanupDay", "aquariums", "fishPonds", "fields", "buildings", "fixedBuildingSites", "playerHouse",
        "villageProgress", "gatherables", "terrainDetailGrass", "terrainShells", "placedItems", "loosePickups", "trees", "fertilizerProcessors",
        "feedMakers", "feedSilos", "animals", "eggIncubators", "animalManure", "animalHomes", "tameableCreatures", "marketStands", "shippingBins",
    ];

    /// <summary>Gzipped, like the farm an owner hands over. Null when the save cannot be read.</summary>
    public static byte[]? Pack(string save)
    {
        try
        {
            if (JsonNode.Parse(save) is not JsonObject all || all["day"] == null) return null;
            var farm = new JsonObject();
            foreach (string name in Shown)
                if (all.TryGetPropertyValue(name, out var value)) farm[name] = value?.DeepClone();
            // Goods waiting to be sold must not be sold a second time in a guest's game.
            foreach (string name in (string[])["marketStands", "shippingBins"])
                if (farm[name] is JsonArray stands) foreach (var stand in stands) if (stand is JsonObject o) o["listings"] = new JsonArray();
            using var packed = new MemoryStream();
            using (var zip = new GZipStream(packed, CompressionLevel.Fastest, true)) JsonSerializer.Serialize(zip, farm);
            return packed.ToArray();
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>Is this one of the few things that may be done for an absent owner? Nothing here can take or destroy.</summary>
    public static bool IsHelp(string? action, out bool gift)
    {
        gift = false;
        if (string.IsNullOrEmpty(action) || action.Length > CoopLimits.MaxHelpLength) return false;
        try
        {
            using var doc = JsonDocument.Parse(action);
            string? what = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("v", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            gift = what == "gift";
            return what is "water" or "pet" or "talk" or "gift";
        }
        catch (JsonException) { return false; }
    }
}
