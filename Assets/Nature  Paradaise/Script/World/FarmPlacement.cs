using System.Collections.Generic;
using UnityEngine;

/// <summary>Aturan grid bersama untuk sprinkler dan bibit pohon persisten.</summary>
public static class FarmPlacement
{
    public static IEnumerable<Vector2Int> Offsets(int level)
    {
        level = Mathf.Clamp(level, 1, 5);
        int radius = level <= 2 ? 1 : level == 3 ? 2 : level == 4 ? 3 : 5;
        for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                int distance = Mathf.Abs(x) + Mathf.Abs(z);
                if (distance == 0) continue;
                // Lv2 extends the four neighbours with two front diagonals.
                if (distance <= radius || level == 2 && z == 1 && Mathf.Abs(x) == 1)
                    yield return new Vector2Int(x, z);
            }
    }

    public static int CoverageCount(int level) => Mathf.Clamp(level, 1, 5) switch
    {
        1 => 4, 2 => 6, 3 => 12, 4 => 24, _ => 60
    };

    /// <summary>How many plots a thing takes to every side of its own: a tree stands on 3 x 3, a sprinkler on one.</summary>
    public static int Reach(ItemSO item) => item != null && item.treeDefinition != null ? 1 : 0;

    /// <summary>The plots a thing needs, the middle one first.</summary>
    public static IEnumerable<Vector2Int> Footprint(ItemSO item, int x, int z)
    {
        yield return new Vector2Int(x, z); int reach = Reach(item);
        for (int dz = -reach; dz <= reach; dz++) for (int dx = -reach; dx <= reach; dx++) if (dx != 0 || dz != 0) yield return new Vector2Int(x + dx, z + dz);
    }

    /// <summary>Plots from trunk to trunk: three for the tree, one left open so that the crowns do not touch.</summary>
    public const int TreeSpacing = 4;

    /// <summary>Another planted tree stands too near for a tree in the middle of this plot. The plot between them stays free for crops.</summary>
    public static bool TreeTooNear(FieldArea field, int x, int z)
    {
        foreach (PlacedWorldItem placed in PlacedWorldItem.Active)
            if (placed != null && placed.IsInstalledFarmItem && placed.Item.treeDefinition != null &&
                FieldArea.TryGetAt(placed.transform.position, out FieldArea owner, out int px, out int pz) && owner == field &&
                Mathf.Abs(px - x) < TreeSpacing && Mathf.Abs(pz - z) < TreeSpacing) return true;
        return false;
    }

    /// <summary>The planted tree this plot belongs to; the nearest one if older trees stand closer together.</summary>
    public static bool TryTree(FieldArea field, int x, int z, out WorldTree tree)
    {
        tree = null; int nearest = int.MaxValue; if (field == null) return false;
        foreach (PlacedWorldItem placed in PlacedWorldItem.Active)
        {
            if (placed == null || !placed.IsInstalledFarmItem || placed.Item.treeDefinition == null ||
                !FieldArea.TryGetAt(placed.transform.position, out FieldArea owner, out int px, out int pz) || owner != field ||
                Mathf.Abs(px - x) > 1 || Mathf.Abs(pz - z) > 1) continue;
            int away = Mathf.Abs(px - x) + Mathf.Abs(pz - z); if (away >= nearest || !placed.TryGetComponent(out WorldTree found)) continue; nearest = away; tree = found;
        }
        // A crop sown beside a tree before trees had nine plots keeps its own.
        return tree != null && (nearest == 0 || !field.TryGetSnapshot(x, z, out FieldTileSnapshot plot) || plot.State != TileState.Planted);
    }

    public static bool Occupied(FieldArea field, int x, int z)
    {
        foreach (PlacedWorldItem placed in PlacedWorldItem.Active)
            if (placed != null && placed.IsInstalledFarmItem &&
                FieldArea.TryGetAt(placed.transform.position, out FieldArea owner, out int px, out int pz) &&
                owner == field && Mathf.Abs(px - x) <= Reach(placed.Item) && Mathf.Abs(pz - z) <= Reach(placed.Item)) return true;
        return false;
    }

    public static bool CanPlace(ItemSO item, ref Vector3 point)
    {
        if (!FieldArea.TryGetAt(point, out FieldArea field, out int x, out int z) ||
            !field.CanPlaceFarmItem(x, z)) return false;
        if (Reach(item) > 0 && TreeTooNear(field, x, z)) return false;
        foreach (Vector2Int plot in Footprint(item, x, z)) if (!field.CanPlaceFarmItem(plot.x, plot.y)) return false;
        if (Mathf.Abs(point.y - field.GridToWorld(x, z).y) > field.CellSize * 0.5f) return false;
        point = field.GridToWorld(x, z) + Vector3.up * 0.02f;
        return true;
    }

    public static bool Covered(FieldArea field, int x, int z)
    {
        foreach (PlacedWorldItem placed in PlacedWorldItem.Active)
        {
            if (placed == null || !placed.IsInstalledFarmItem || !placed.Item.IsSprinkler ||
                !FieldArea.TryGetAt(placed.transform.position, out FieldArea owner, out int sx, out int sz) || owner != field) continue;
            foreach (Vector2Int offset in Offsets(placed.Item.sprinklerLevel))
                if (sx + offset.x == x && sz + offset.y == z) return true;
        }
        return false;
    }

    /// <summary>For trees: water on any of their nine plots reaches the roots.</summary>
    public static bool Covered(Vector3 point)
    {
        if (!FieldArea.TryGetAt(point, out FieldArea field, out int x, out int z)) return false;
        for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) if (Covered(field, x + dx, z + dz)) return true;
        return false;
    }

    /// <summary>Dipanggil field sebelum growth dan sesudah reset, tanpa urutan event implisit.</summary>
    public static void WaterField(FieldArea field)
    {
        if (WeatherSystem.Instance != null && WeatherSystem.Instance.IsRainToday && !field.IsWeatherProtected) return;
        foreach (PlacedWorldItem placed in PlacedWorldItem.Active)
        {
            if (placed == null || !placed.IsInstalledFarmItem || !placed.Item.IsSprinkler ||
                !FieldArea.TryGetAt(placed.transform.position, out FieldArea owner, out int x, out int z) || owner != field) continue;
            foreach (Vector2Int offset in Offsets(placed.Item.sprinklerLevel))
                field.WaterBySprinkler(x + offset.x, z + offset.y);
        }
    }
}
