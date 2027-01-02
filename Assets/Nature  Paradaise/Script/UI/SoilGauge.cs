using UnityEngine;
using UnityEngine.UI;

/// <summary>A round dial like the one on the soil station: what the soil has now, what it will get, and the four kinds of soil around it.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public sealed class SoilGauge : MaskableGraphic
{
    /// <summary>White on a coloured tile, without the ring of colours around it.</summary>
    public bool plain;
    public float now, later, thick = 30f;
    public Color tone = Color.green, track = new(.25f, .15f, .07f, .10f);
    const float Open = 112f;

    public void Show(float value, float next, Color c)
    {
        if (Mathf.Approximately(value, now) && Mathf.Approximately(next, later) && c == tone) return;
        now = value; later = next; tone = c; SetVerticesDirty();
    }

    static Vector2 Way(float part) { float a = Mathf.Lerp(-Open, Open, part) * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), Mathf.Cos(a)); }

    void Arc(VertexHelper h, float from, float to, float inner, float outer, Color c, bool round)
    {
        if (to - from < .0005f) return; float soft = 1.2f / (canvas != null ? Mathf.Max(.01f, canvas.scaleFactor) : 1f); Color none = c; none.a = 0f; int n = Mathf.Max(2, Mathf.CeilToInt((to - from) * 90f)), first = h.currentVertCount; Vector2 m = rectTransform.rect.center;
        for (int i = 0; i <= n; i++) { Vector2 w = Way(Mathf.Lerp(from, to, i / (float)n)); h.AddVert(m + w * (inner - soft), none, Vector2.zero); h.AddVert(m + w * inner, c, Vector2.zero); h.AddVert(m + w * outer, c, Vector2.zero); h.AddVert(m + w * (outer + soft), none, Vector2.zero); }
        for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { int a = first + i * 4 + k; h.AddTriangle(a, a + 1, a + 5); h.AddTriangle(a, a + 5, a + 4); }
        if (round) { Cap(h, m + Way(from) * (inner + outer) * .5f, (outer - inner) * .5f, c, soft); Cap(h, m + Way(to) * (inner + outer) * .5f, (outer - inner) * .5f, c, soft); }
    }

    static void Cap(VertexHelper h, Vector2 p, float r, Color c, float soft)
    {
        const int n = 20; Color none = c; none.a = 0f; int first = h.currentVertCount; h.AddVert(p, c, Vector2.zero);
        for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; Vector2 w = new(Mathf.Cos(a), Mathf.Sin(a)); h.AddVert(p + w * r, c, Vector2.zero); h.AddVert(p + w * (r + soft), none, Vector2.zero); }
        for (int i = 0; i < n; i++) { int a = first + 1 + i * 2, b = first + 1 + (i + 1) % n * 2; h.AddTriangle(first, a, b); h.AddTriangle(a, a + 1, b + 1); h.AddTriangle(a, b + 1, b); }
    }

    protected override void OnPopulateMesh(VertexHelper h)
    {
        h.Clear(); float r = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f - 2f, inner = r - thick - 14f, outer = r - 14f;
        // Outside, thin: worn out, medium, fertile.
        if (!plain) foreach (var (a, b, c) in new[] { (0f, .368f, SoilScannerUI.Orange), (.382f, .618f, SoilScannerUI.Yellow), (.632f, 1f, SoilScannerUI.Green) }) Arc(h, a, b, r - 6f, r, c, false);
        // Seen through, so without round ends that would lie twice over one another.
        Arc(h, 0f, 1f, inner, outer, track, false);
        if (later > now + .002f) { Color c = SoilScannerUI.Green; c = plain ? new Color(1f, 1f, 1f, .38f) : Color.Lerp(Color.white, c, .42f); Arc(h, Mathf.Max(0f, now - .01f), later, inner, outer, c, !plain); }
        if (now > .004f) Arc(h, 0f, now, inner, outer, tone, true);
    }
}
