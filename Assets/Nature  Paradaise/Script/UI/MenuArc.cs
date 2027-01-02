using UnityEngine;
using UnityEngine.UI;

/// <summary>A clear, smooth line along the right side of a circle, on which the category buttons of the bag lie.</summary>
public sealed class MenuArc : MaskableGraphic
{
    public float degrees = 64f, width = 5f;
    /// <summary>Where buttons lie, and how many degrees on each side of them stay free, so the line never runs through an icon.</summary>
    public float[] stops = { };
    public float free;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        const int Steps = 60;
        Rect r = rectTransform.rect; float far = r.width * .5f, soft = 1.3f / Mathf.Max(.01f, canvas != null ? canvas.scaleFactor : 1f); Vector2 middle = r.center;
        // Four points across: the line itself is full, only about one pixel at each edge fades.
        float[] at = { -width * .5f - soft * .5f, -width * .5f + soft * .5f, width * .5f - soft * .5f, width * .5f + soft * .5f };
        Color32 full = color, none = new Color(color.r, color.g, color.b, 0);
        if (stops.Length < 2) { Piece(-degrees, degrees); return; }
        for (int s = 1; s < stops.Length; s++) Piece(Mathf.Min(stops[s - 1], stops[s]) + free, Mathf.Max(stops[s - 1], stops[s]) - free);

        void Piece(float from, float to)
        {
        int first = vh.currentVertCount;
        for (int i = 0; i <= Steps; i++)
        {
            float turn = Mathf.Lerp(from, to, i / (float)Steps) * Mathf.Deg2Rad;
            var way = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
            for (int k = 0; k < 4; k++) vh.AddVert(middle + way * (far + at[k]), k is 1 or 2 ? full : none, Vector2.zero);
            if (i == 0) continue;
            int v = first + i * 4;
            for (int k = 0; k < 3; k++) { vh.AddTriangle(v - 4 + k, v - 3 + k, v + 1 + k); vh.AddTriangle(v - 4 + k, v + 1 + k, v + k); }
        }
        }
    }
}
