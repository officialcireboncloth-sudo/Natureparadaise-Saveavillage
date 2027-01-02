using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// The rock wall along the north of the island. The camera always looks north, so a wall there hides the open sea
// behind it. Its height follows from the camera: just enough to fill the picture above whoever stands south of it.
internal static partial class PulauPrototipe
{
    const float SeeUp = 8.8f;            // half the height of the picture at the widest zoom, with a little to spare
    const float SeeWide = 80f;           // half its width, in pixels of the plan
    const float WallDeep = 34f;          // from the last place one may walk to the top of the wall
    const int WallFrom = 60, WallTo = 1420, WallCell = 4;
    static float[] wallLine, wallTop;    // per column: where the last walkable place ends, and how high the wall must be
    static float wallWest, wallEast;

    static void MeasureCliffs(StringBuilder log)
    {
        wallLine = null;
        int n = (WallTo - WallFrom) / WallCell + 1;
        var first = new float[n];
        System.Threading.Tasks.Parallel.For(0, n, i =>
        {
            first[i] = float.NaN;
            for (float y = 40f; y < 700f; y += 3f) if (Closed(new Vector2(WallFrom + i * WallCell, y)) < 0f) { first[i] = y; break; }
        });
        int west = System.Array.FindIndex(first, y => !float.IsNaN(y)), east = System.Array.FindLastIndex(first, y => !float.IsNaN(y));
        wallWest = WallFrom + west * WallCell; wallEast = WallFrom + east * WallCell;
        var line = Enumerable.Range(0, n).Select(i => Enumerable.Range(i - 3, 7).Select(k => first[Mathf.Clamp(k, west, east)]).Where(y => !float.IsNaN(y)).DefaultIfEmpty(700f).Min()).ToArray();
        // Round the north-west corner the road runs close to the shore: the wall follows it south for a while.
        for (int i = 0; WallFrom + i * WallCell < wallWest - 14f; i++) line[i] = Mathf.Max(line[i], 425f);
        line = Soften(line, 2);
        var top = new float[n];
        System.Threading.Tasks.Parallel.For(0, n, i =>
        {
            float x = WallFrom + i * WallCell, ridge = line[i] - WallDeep;
            top[i] = 5f;
            for (float dx = -SeeWide; dx <= SeeWide; dx += 8f)
                for (float y = ridge + 6f; y < ridge + 100f; y += 6f)
                {
                    var q = new Vector2(x + dx, y);
                    if (Closed(q) < 1f) top[i] = Mathf.Max(top[i], High(q) + (SeeUp - (y - ridge) * Metre * .5f) / .866f);
                }
        });
        for (int i = 0; i < n; i++) first[i] = Enumerable.Range(i - 4, 9).Max(k => top[Mathf.Clamp(k, 0, n - 1)]);
        wallTop = Soften(first, 4); wallLine = line;
        log.AppendLine($"tebing utara tinggi {wallTop.Min():0.0} sampai {wallTop.Max():0.0} m di atas laut");
    }

    static float[] Soften(float[] v, int reach) => v.Select((_, i) => Enumerable.Range(i - reach, reach * 2 + 1).Average(k => v[Mathf.Clamp(k, 0, v.Length - 1)])).ToArray();

    /// <summary>How much of the wall stands here (0 to 1), and the height of its top.</summary>
    static float Wall(Vector2 p, out float top)
    {
        top = 0f;
        if (wallLine == null) return 0f;
        float c = Mathf.Clamp((p.x - WallFrom) / WallCell, 0f, wallLine.Length - 1.001f); int i = (int)c; c -= i;
        top = Mathf.Lerp(wallTop[i], wallTop[i + 1], c) + .5f * (Noise(p, 70f) + 1f);
        return Smooth(0f, 14f, Mathf.Lerp(wallLine[i], wallLine[i + 1], c) - p.y) * (1f - Smooth(20f, 75f, Mathf.Max(wallWest - 25f - p.x, p.x - wallEast)));
    }

    /// <summary>The ground behind the blocks of the wall: one steep rise that they cover.</summary>
    static float OnCliffs(Vector2 p, float h, float closed)
    {
        // Behind the old tree it comes forward to the edge of the pool.
        float pool = (1f - Smooth(52f, 78f, Mathf.Abs(p.x - Pool.x))) * (1f - Smooth(142f, 150f, p.y));
        closed += 30f * pool;
        if (closed < 6f) return h;
        float there = Wall(p, out float top);
        if (there <= 0f) return h;
        if (pool > .5f) there = 1f;
        // Two faces with a green ledge between them; buttresses and gullies in both.
        closed += 2f * Noise(p, 31f) + 1.6f * Noise(p, 15f) * (1f - pool);
        float second = 18f + 11f * Smooth(-.35f, .45f, Noise(p + Vector2.one * 210f, 42f)); // in places the ledge is gone
        float ledge = Mathf.Clamp01(.55f + .3f * Noise(p + Vector2.one * 90f, 60f)) , part = Mathf.Lerp(ledge * Smooth(15f, 20f, closed) + (1f - ledge) * Smooth(second, second + 5.5f, closed), Smooth(16f, 20.5f, closed), pool);
        return Mathf.Lerp(h, Mathf.Max(h, top), part * there);
    }


    /// <summary>The part of an outline nearer to a than to b.</summary>
    static List<Vector2> Cut(List<Vector2> edge, Vector2 a, Vector2 b, float gap)
    {
        Vector2 way = (b - a).normalized; float limit = Vector2.Dot((a + b) * .5f, way) - gap;
        var kept = new List<Vector2>();
        for (int i = 0; i < edge.Count; i++)
        {
            Vector2 p = edge[i], q = edge[(i + 1) % edge.Count];
            float dp = Vector2.Dot(p, way) - limit, dq = Vector2.Dot(q, way) - limit;
            if (dp <= 0f) kept.Add(p);
            if (dp < 0f != dq < 0f && dp != dq) kept.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
        }
        return kept;
    }

    /// <summary>How much open sea the player camera shows from here at the widest zoom: 0 is none, 1 is the whole upper half.</summary>
    static float SeaInView(Vector3 player)
    {
        Quaternion look = Quaternion.Euler(30f, 0f, 0f);
        int wet = 0, all = 0;
        for (int i = -6; i <= 6; i++)
            for (int j = 0; j <= 8; j++)
            {
                Vector3 from = player + Vector3.up * .6f + look * new Vector3(i * 14.2f / 6f, j, -60f);
                all++;
                if (!Physics.Raycast(from, look * Vector3.forward, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.gameObject.layer == 4) wet++;
            }
        return wet / (float)all;
    }
}
