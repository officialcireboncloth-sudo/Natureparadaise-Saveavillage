using UnityEngine;

/// <summary>
/// Deck shape of the rope bridge mesh in its own local space: the plank top height at evenly spaced points
/// along the bridge, plus the deck's centre line and half width. Baked in the editor (the mesh is not
/// readable in builds) and turned into box colliders at runtime by <see cref="RopeBridgeColliders"/>.
/// </summary>
public class RopeBridgeProfile : ScriptableObject
{
    public int lengthAxis = 2, widthAxis;
    public float start, end, center, halfWidth;
    public float[] deckHeights;

    public const int Segments = 24;

    public static RopeBridgeProfile Compute(Vector3[] vertices, Bounds bounds)
    {
        var p = CreateInstance<RopeBridgeProfile>();
        p.lengthAxis = bounds.size.x > bounds.size.z ? 0 : 2;
        p.widthAxis = p.lengthAxis == 0 ? 2 : 0;
        p.start = bounds.min[p.lengthAxis];
        p.end = bounds.max[p.lengthAxis];
        p.center = bounds.center[p.widthAxis];
        float span = Mathf.Max(1e-4f, p.end - p.start);
        float centralBand = bounds.extents[p.widthAxis] * 0.3f;

        // Plank top per slab = highest vertex near the centre line (the ropes and posts sit at the sides).
        var top = new float[Segments + 1];
        for (int i = 0; i < top.Length; i++) top[i] = float.NegativeInfinity;
        foreach (Vector3 v in vertices)
        {
            if (Mathf.Abs(v[p.widthAxis] - p.center) > centralBand) continue;
            int slab = Mathf.Clamp(Mathf.RoundToInt((v[p.lengthAxis] - p.start) / span * Segments), 0, Segments);
            if (v.y > top[slab]) top[slab] = v.y;
        }
        // Fill gaps from neighbours so a slab without vertices does not leave a hole.
        for (int i = 0; i < top.Length; i++)
            if (float.IsNegativeInfinity(top[i]))
            {
                int l = i - 1, r = i + 1;
                while (l >= 0 && float.IsNegativeInfinity(top[l])) l--;
                while (r < top.Length && float.IsNegativeInfinity(top[r])) r++;
                top[i] = l >= 0 && r < top.Length ? (top[l] + top[r]) * 0.5f : l >= 0 ? top[l] : r < top.Length ? top[r] : bounds.min.y;
            }
        p.deckHeights = top;

        // Deck half width: widest vertex at plank height around the middle of the bridge.
        float mid = (p.start + p.end) * 0.5f, deckY = top[Segments / 2], half = 0f;
        foreach (Vector3 v in vertices)
            if (Mathf.Abs(v[p.lengthAxis] - mid) < span * 0.1f && Mathf.Abs(v.y - deckY) < 0.08f)
                half = Mathf.Max(half, Mathf.Abs(v[p.widthAxis] - p.center));
        p.halfWidth = half > 0.05f ? half : bounds.extents[p.widthAxis] * 0.6f;
        return p;
    }
}
