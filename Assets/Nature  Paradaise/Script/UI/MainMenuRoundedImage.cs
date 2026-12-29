using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders authored sprites with Unity slicing, or a rounded surface when no sprite is assigned.
/// The drawn surface is anti-aliased: corners get enough segments for their size and the outline carries a
/// one-screen-pixel feather that fades to transparent, so circles and pills stay smooth without MSAA.
/// </summary>
public sealed class MainMenuRoundedImage : Image
{
    public float radius = 18f;
    public float borderWidth = 1.5f;
    public Color borderColor = new Color(1f, 1f, 1f, 0.5f);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        if (overrideSprite != null)
        {
            base.OnPopulateMesh(vh);
            return;
        }

        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * 0.5f);
        float scale = canvas != null ? Mathf.Max(0.01f, canvas.scaleFactor) : 1f;
        float feather = 1.25f / scale; // about one screen pixel, in canvas units
        float half = feather * 0.5f;
        int steps = Mathf.Clamp(Mathf.CeilToInt(r * scale * 0.5f), 4, 32);
        int count = (steps + 1) * 4;

        Color clear = color; clear.a = 0f;
        Vector2 center = rect.center;
        vh.AddVert(center, color, Vector2.zero);
        // Ring of solid vertices just inside the edge, then transparent ones just outside it.
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 c = CornerCenter(rect, r, corner);
            for (int step = 0; step <= steps; step++)
            {
                Vector2 direction = Direction(corner, step, steps);
                vh.AddVert(c + direction * Mathf.Max(0f, r - half) + Inset(corner, half, r), color, Vector2.zero);
            }
        }
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 c = CornerCenter(rect, r, corner);
            for (int step = 0; step <= steps; step++)
            {
                Vector2 direction = Direction(corner, step, steps);
                vh.AddVert(c + direction * (r + half) + Outset(corner, half, r), clear, Vector2.zero);
            }
        }
        for (int i = 0; i < count; i++)
        {
            int a = 1 + i, b = 1 + (i + 1) % count;
            vh.AddTriangle(0, a, b);
            vh.AddTriangle(a, a + count, b + count);
            vh.AddTriangle(a, b + count, b);
        }

        if (borderWidth <= 0f) return;
        int start = vh.currentVertCount;
        Color rim = borderColor;
        rim.a *= color.a;
        for (int corner = 0; corner < 4; corner++)
        {
            Vector2 c = CornerCenter(rect, r, corner);
            for (int step = 0; step <= steps; step++)
            {
                Vector2 direction = Direction(corner, step, steps);
                vh.AddVert(c + direction * Mathf.Max(0f, r - half), rim, Vector2.zero);
                vh.AddVert(c + direction * Mathf.Max(0f, r - borderWidth), rim, Vector2.zero);
            }
        }
        for (int i = 0; i < count; i++)
        {
            int a = start + i * 2, b = start + ((i + 1) % count) * 2;
            vh.AddTriangle(a, b, a + 1);
            vh.AddTriangle(a + 1, b, b + 1);
        }
    }

    static Vector2 CornerCenter(Rect rect, float r, int corner) =>
        new Vector2(corner == 0 || corner == 3 ? rect.xMax - r : rect.xMin + r, corner < 2 ? rect.yMax - r : rect.yMin + r);

    static Vector2 Direction(int corner, int step, int steps)
    {
        float angle = (corner * 90f + step * 90f / steps) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    // With a zero radius the corner centre sits on the rectangle's corner, so the feather has to be pushed
    // diagonally (in for the solid ring, out for the transparent one) to keep square corners crisp too.
    static Vector2 Inset(int corner, float half, float r) => r >= half ? Vector2.zero : -Diagonal(corner) * (half - r);
    static Vector2 Outset(int corner, float half, float r) => r >= half ? Vector2.zero : Diagonal(corner) * (half - r);
    static Vector2 Diagonal(int corner) =>
        new Vector2(corner == 0 || corner == 3 ? 1f : -1f, corner < 2 ? 1f : -1f) * 0.7071f;
}
