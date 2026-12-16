using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Irisan cincin (donut slice) untuk roda pilihan, tanpa texture. Sudut diukur searah jarum jam dari atas.
/// Dengan <see cref="outlineWidth"/> &gt; 0 hanya tepinya yang digambar.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class WheelSectorGraphic : MaskableGraphic
{
    public float innerRadius = 50f;
    public float outerRadius = 120f;
    public float startAngle;
    public float sweep = 120f;
    [Tooltip("Celah antar irisan dalam piksel (dipotong dari kedua sisi).")]
    public float gap = 3f;
    public float outlineWidth;

    public void Set(float inner, float outer, float start, float sweepDegrees, float gapPixels, float outline = 0f)
    {
        innerRadius = inner; outerRadius = outer; startAngle = start; sweep = sweepDegrees; gap = gapPixels; outlineWidth = outline;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (outerRadius <= innerRadius || sweep <= 0f) return;
        if (outlineWidth <= 0f) { Band(vh, innerRadius, outerRadius, 0f); return; }
        float w = outlineWidth;
        Band(vh, outerRadius - w, outerRadius, 0f);
        Band(vh, innerRadius, innerRadius + w, 0f);
        // Straight edges: narrow bands along the two radial sides.
        Edge(vh, true, w);
        Edge(vh, false, w);
    }

    void Band(VertexHelper vh, float r0, float r1, float extraGap)
    {
        Color32 tint = color;
        Vector2 centre = rectTransform.rect.center;
        int steps = Mathf.Max(2, Mathf.CeilToInt(sweep / 4f));
        int start = vh.currentVertCount;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            // A fixed pixel gap: trim a different angle at each radius so the gap edges stay parallel.
            float a0 = startAngle + sweep * t;
            vh.AddVert(centre + Dir(Trim(a0, r0, extraGap)) * r0, tint, Vector2.zero);
            vh.AddVert(centre + Dir(Trim(a0, r1, extraGap)) * r1, tint, Vector2.one);
            if (i > 0)
            {
                int k = start + i * 2;
                vh.AddTriangle(k - 2, k - 1, k + 1);
                vh.AddTriangle(k - 2, k + 1, k);
            }
        }
    }

    void Edge(VertexHelper vh, bool first, float width)
    {
        Color32 tint = color;
        Vector2 centre = rectTransform.rect.center;
        float angle = first ? startAngle : startAngle + sweep;
        float a0 = Trim(angle, innerRadius, 0f), a1 = Trim(angle, outerRadius, 0f);
        Vector2 p0 = centre + Dir(a0) * innerRadius, p1 = centre + Dir(a1) * outerRadius;
        Vector2 along = (p1 - p0).normalized;
        Vector2 side = new Vector2(along.y, -along.x) * (first ? -width : width);
        int s = vh.currentVertCount;
        vh.AddVert(p0, tint, Vector2.zero);
        vh.AddVert(p1, tint, Vector2.zero);
        vh.AddVert(p1 + side, tint, Vector2.zero);
        vh.AddVert(p0 + side, tint, Vector2.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }

    float Trim(float angle, float radius, float extra)
    {
        float half = (gap * 0.5f + extra) / Mathf.Max(1f, radius) * Mathf.Rad2Deg;
        half = Mathf.Min(half, sweep * 0.45f);
        float from = startAngle + half, to = startAngle + sweep - half;
        return Mathf.Clamp(angle, from, to);
    }

    static Vector2 Dir(float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
    }
}
