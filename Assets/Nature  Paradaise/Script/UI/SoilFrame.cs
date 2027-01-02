using UnityEngine;
using UnityEngine.UI;

/// <summary>A line with round corners around a field, smooth on both sides and open within.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SoilFrame : MaskableGraphic
{
    public float radius = 20f, thick = 3f;
    public void Show(Color c, float wide) { if (c != color) color = c; if (Mathf.Abs(wide - thick) > .01f) { thick = wide; SetVerticesDirty(); } }
    protected override void OnPopulateMesh(VertexHelper h)
    {
        h.Clear(); var r = rectTransform.rect; float soft = 1.2f / (canvas != null ? Mathf.Max(.01f, canvas.scaleFactor) : 1f); Color none = color; none.a = 0f; const int part = 10;
        for (int k = 0; k < 4; k++)
        {
            Vector2 m = new(k is 0 or 3 ? r.xMax - radius : r.xMin + radius, k < 2 ? r.yMax - radius : r.yMin + radius);
            for (int i = 0; i <= part; i++) { float a = (k * 90f + i * 90f / part) * Mathf.Deg2Rad; Vector2 w = new(Mathf.Cos(a), Mathf.Sin(a)); float inner = radius - thick; h.AddVert(m + w * (inner - soft), none, Vector2.zero); h.AddVert(m + w * inner, color, Vector2.zero); h.AddVert(m + w * radius, color, Vector2.zero); h.AddVert(m + w * (radius + soft), none, Vector2.zero); }
        }
        int n = 4 * (part + 1); for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int a = i * 4 + k, b = (i + 1) % n * 4 + k; h.AddTriangle(a, a + 1, b + 1); h.AddTriangle(a, b + 1, b); }
    }
}
