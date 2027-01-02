using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fog map dari grid explored cell, digambar sebagai satu mesh. Setiap sudut cell memakai
/// rata-rata empat cell di sekitarnya, jadi tepi area yang sudah dijelajahi memudar halus
/// (bukan kotak-kotak tajam). Cell yang sudah terbuka penuh tidak digambar sama sekali.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class MapFogOfWarGraphic : MaskableGraphic
{
    WorldMapService service;
    int columns;
    int rows;

    public void Configure(WorldMapService mapService, int gridColumns, int gridRows, Color fogColor)
    {
        service = mapService;
        columns = Mathf.Max(1, gridColumns);
        rows = Mathf.Max(1, gridRows);
        color = fogColor;
        raycastTarget = false;
        SetVerticesDirty();
    }

    public void RefreshFog() => SetVerticesDirty();

    protected override void OnPopulateMesh(VertexHelper vertexHelper)
    {
        vertexHelper.Clear();
        if (service == null || !service.FogOfWarEnabled) return;
        Rect rect = GetPixelAdjustedRect();
        float cellWidth = rect.width / columns;
        float cellHeight = rect.height / rows;
        string mapId = service.CurrentMapId;

        // Fog amount at every grid corner: share of the (up to) four touching cells still unexplored.
        var corner = new float[columns + 1, rows + 1];
        for (int y = 0; y <= rows; y++)
        for (int x = 0; x <= columns; x++)
        {
            float fog = 0f;
            int count = 0;
            for (int dy = -1; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                int cx = x + dx, cy = y + dy;
                if (cx < 0 || cy < 0 || cx >= columns || cy >= rows) continue;
                count++;
                if (!service.IsFogCellExplored(mapId, cx, cy)) fog += 1f;
            }
            corner[x, y] = count > 0 ? fog / count : 1f;
        }

        Color baseColor = color;
        for (int y = 0; y < rows; y++)
        for (int x = 0; x < columns; x++)
        {
            float a = corner[x, y], b = corner[x, y + 1], c = corner[x + 1, y + 1], d = corner[x + 1, y];
            if (a + b + c + d <= 0f) continue;
            float xMin = rect.xMin + x * cellWidth;
            float yMin = rect.yMin + y * cellHeight;
            int start = vertexHelper.currentVertCount;
            vertexHelper.AddVert(new Vector3(xMin, yMin), Tint(baseColor, a), Vector2.zero);
            vertexHelper.AddVert(new Vector3(xMin, yMin + cellHeight), Tint(baseColor, b), Vector2.up);
            vertexHelper.AddVert(new Vector3(xMin + cellWidth, yMin + cellHeight), Tint(baseColor, c), Vector2.one);
            vertexHelper.AddVert(new Vector3(xMin + cellWidth, yMin), Tint(baseColor, d), Vector2.right);
            vertexHelper.AddTriangle(start, start + 1, start + 2);
            vertexHelper.AddTriangle(start, start + 2, start + 3);
        }
    }

    // Smoothstep keeps the explored area clear a little longer before the fog thickens.
    static Color32 Tint(Color baseColor, float fog)
    {
        float t = fog * fog * (3f - 2f * fog);
        return new Color(baseColor.r, baseColor.g, baseColor.b, baseColor.a * t);
    }
}
