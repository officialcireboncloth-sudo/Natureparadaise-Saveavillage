using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Roads of loose flat stones with grass in between, for the two main ways off the square.
internal static partial class PulauPrototipe
{
    static void StonePaths(Transform island, StringBuilder log)
    {
        const float size = 4.6f; const int block = 40; var blocks = new Dictionary<(int, int), Shape>(); int count = 0;
        Vector2 Seed(int i, int j) => new((i + .5f + .42f * (Dice(i, j, 1) * 2f - 1f)) * size, (j + .5f + .42f * (Dice(i, j, 2) * 2f - 1f)) * size);
        for (int j = 0; j < Sheet.y / size; j++) for (int i = 0; i < Sheet.x / size; i++)
        {
            Vector2 c = Seed(i, j); float off = stoned[c] - RoadWidth * .5f;
            if (off > 1.5f || (c - Square).magnitude < SquareRadius + 3f || Wet(c) < RiverHalf + 5f) continue;
            // Along the edges stones are missing and small.
            float rim = Smooth(-5.5f, 1.5f, off + 1.5f * Noise(c, 11f)); if (Dice(i, j, 3) < rim * .8f || Dice(i, j, 4) < .05f) continue;
            if (earthen[c] < RoadWidth * .5f - 2f && Dice(i, j, 5) < .7f) continue; // a few stray ones where an earth road joins
            if (flights.Any(f => f.kind == Climb.Stone && f.box.Contains(c) && f.Nearest(c, out float s) < RoadWidth && s > f.from - 2f && s < f.to + 2f)) continue;
            var edge = new List<Vector2> { c + new Vector2(-size, -size), c + new Vector2(size, -size), c + new Vector2(size, size), c + new Vector2(-size, size) };
            for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) if (x != 0 || y != 0) edge = Half(edge, c, Seed(i + x, j + y), .34f + .3f * rim);
            if (edge.Count < 3) continue;
            float small = 1f - .3f * rim * Dice(i, j, 6);
            var round = new List<Vector2>();
            for (int k = 0; k < edge.Count; k++)
            {
                Vector2 a = c + (edge[k] - c) * small, b = c + (edge[(k + 1) % edge.Count] - c) * small; if ((a - b).magnitude < .35f) continue;
                round.Add(Vector2.Lerp(a, b, .24f)); round.Add(Vector2.Lerp(a, b, .76f));
            }
            if (round.Count < 5) continue;
            if (!blocks.TryGetValue(((int)c.x / (block * 4), (int)c.y / (block * 4)), out Shape shape)) blocks[((int)c.x / (block * 4), (int)c.y / (block * 4))] = shape = new Shape();
            Slab(shape, c, round, .045f + .03f * Dice(i, j, 7), .62f + .38f * Dice(i, j, 8)); count++;
        }
        var holder = new GameObject("Jalan_Batu").transform; holder.SetParent(island, false);
        int part = 0; foreach (var s in blocks.Values) Quiet2(s.Put("Batu_Jalan_" + part++, holder, Paving(), false));
        log.AppendLine($"jalan batu: {count} batu, {blocks.Values.Sum(s => s.tri.Count) / 3} segitiga");
    }

    static void Quiet2(GameObject go) => go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

    static float Dice(int i, int j, int k) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + j * 78.233f + k * 37.719f) * 43758.5453f, 1f);

    /// <summary>What is left of the outline on this side of the middle between a and b, less a gap.</summary>
    static List<Vector2> Half(List<Vector2> edge, Vector2 a, Vector2 b, float gap)
    {
        Vector2 way = (b - a).normalized; float limit = (b - a).magnitude * .5f - gap; var left = new List<Vector2>();
        for (int k = 0; k < edge.Count; k++)
        {
            Vector2 p = edge[k], q = edge[(k + 1) % edge.Count]; float dp = Vector2.Dot(p - a, way) - limit, dq = Vector2.Dot(q - a, way) - limit;
            if (dp <= 0f) left.Add(p);
            if (dp < 0f != dq < 0f) left.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
        }
        return left;
    }

    /// <summary>One flat stone with a worn edge, lying on the ground as it slopes there.</summary>
    static void Slab(Shape s, Vector2 c, List<Vector2> edge, float thick, float own)
    {
        int n = edge.Count, k = s.at.Count; Vector3 inside = InWorld(c, High(c) - 1f);
        void Add(Vector2 p, float up, float open, float worn) { s.at.Add(InWorld(p, High(p) + up)); s.uv.Add(p * Metre * .5f); s.tone.Add(new Color(open * own, worn, 0f)); }
        Add(c, thick + .008f, .9f, 0f);
        foreach (Vector2 p in edge) Add(c + (p - c) * .86f, thick, .95f, .15f);
        foreach (Vector2 p in edge) Add(p, thick - .025f, 1f, .7f);
        foreach (Vector2 p in edge) Add(p, -.06f, .35f, 0f);
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n; s.Face(k, k + 1 + i, k + 1 + j, inside);
            for (int ring = 0; ring < 2; ring++) { int a = k + 1 + ring * n + i, b = k + 1 + ring * n + j; s.Face(a, b, b + n, inside); s.Face(a, b + n, a + n, inside); }
        }
    }
}
