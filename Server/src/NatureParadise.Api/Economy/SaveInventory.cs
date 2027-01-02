using System.Text.Json;
using System.Text.Json.Nodes;

namespace NatureParadise.Api.Economy;

/// <summary>
/// Reads and edits the inventory inside a stored save (SaveManager's JSON: <c>inventorySlots</c>
/// entries with itemId, count and qualityStars). Lets the server take listed items out of the
/// player's save itself, so an item can only be sold once.
/// </summary>
public static class SaveInventory
{
    /// <summary>Every item stack in the bag, merged per item and quality.</summary>
    public static List<(string ItemId, int Quality, int Count)> Stacks(string saveJson)
    {
        JsonArray? slots;
        try { slots = Slots(JsonNode.Parse(saveJson)); }
        catch (JsonException) { return []; }
        if (slots == null) return [];
        return slots.OfType<JsonObject>()
            .Select(s => (Id: s["itemId"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null,
                Quality: s["qualityStars"] is JsonValue q && q.GetValueKind() == JsonValueKind.Number ? q.GetValue<int>() : 0,
                Count: s["count"] is JsonValue c && c.GetValueKind() == JsonValueKind.Number ? c.GetValue<int>() : 0))
            .Where(s => !string.IsNullOrEmpty(s.Id) && s.Count > 0)
            .GroupBy(s => (s.Id!, s.Quality))
            .Select(g => (g.Key.Item1, g.Key.Quality, g.Sum(s => s.Count)))
            .ToList();
    }

    public static int Count(string saveJson, string itemId, int quality)
    {
        var slots = Slots(JsonNode.Parse(saveJson));
        return slots == null ? 0 : Matching(slots, itemId, quality).Sum(s => s["count"]!.GetValue<int>());
    }

    /// <summary>Removes <paramref name="quantity"/> units, emptying later slots first. Returns null if the save holds fewer.</summary>
    public static string? Remove(string saveJson, string itemId, int quality, int quantity)
    {
        var root = JsonNode.Parse(saveJson);
        var slots = Slots(root);
        if (slots == null) return null;
        var matching = Matching(slots, itemId, quality).OrderByDescending(s => s["slotIndex"]?.GetValue<int>() ?? 0).ToList();
        if (matching.Sum(s => s["count"]!.GetValue<int>()) < quantity) return null;

        int remaining = quantity;
        foreach (var slot in matching)
        {
            if (remaining == 0) break;
            int count = slot["count"]!.GetValue<int>();
            int take = Math.Min(count, remaining);
            remaining -= take;
            if (take == count) slots.Remove(slot);
            else slot["count"] = count - take;
        }
        return root!.ToJsonString();
    }

    static JsonArray? Slots(JsonNode? root)
    {
        if (root is not JsonObject obj) return null;
        if (obj["hasSlotInventory"] is not JsonValue flag || flag.GetValueKind() != JsonValueKind.True) return null;
        return obj["inventorySlots"] as JsonArray;
    }

    static IEnumerable<JsonObject> Matching(JsonArray slots, string itemId, int quality) =>
        slots.OfType<JsonObject>().Where(s =>
            s["itemId"]?.GetValue<string>() == itemId &&
            (s["qualityStars"]?.GetValue<int>() ?? 0) == quality &&
            s["count"] is JsonValue c && c.GetValueKind() == JsonValueKind.Number && c.GetValue<int>() > 0);
}
