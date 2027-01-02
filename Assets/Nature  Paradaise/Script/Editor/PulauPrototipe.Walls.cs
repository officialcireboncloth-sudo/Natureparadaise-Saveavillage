using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Walls of stacked stone that hold the ground north of a road or a yard. South of one the land stays level with it,
// so nothing stands between the camera and whoever walks there, and no slope of bare grass is left.
internal static partial class PulauPrototipe
{
    /// <summary>Off: they kept the player on the roads. The lawns run on level from the road, and one may walk everywhere.</summary>
    static readonly bool LowWalls = false;
    const float WallAt = 5.4f; // pixels from the road to the face of the wall
    static float[] deepAt;     // the farthest one can get from every road close to here: narrow strips get no wall
    static Field2 walled;      // how far the nearest wall is, once they are known
    static float[] northAt;    // 1 where the nearest place to walk lies south of here, 0 where it lies north

    static void MeasureNorth()
    {
        var raw = new float[ClosedWide * ClosedDeep];
        System.Threading.Tasks.Parallel.For(0, ClosedDeep, y =>
        {
            for (int x = 0; x < ClosedWide; x++)
            {
                Vector2 p = new(x * 2f - Margin, y * 2f - Margin);
                float dx = Closed(p + Vector2.right * 2f) - Closed(p - Vector2.right * 2f), dy = Closed(p + Vector2.up * 2f) - Closed(p - Vector2.up * 2f);
                raw[y * ClosedWide + x] = 1f - Smooth(-.35f, .3f, dy / Mathf.Max(.01f, Mathf.Sqrt(dx * dx + dy * dy)));
            }
        });
        for (int turn = 0; turn < 6; turn++) // soften the jump halfway between two roads
        {
            int sx = turn % 2 == 0 ? 1 : 0, sy = 1 - sx; var next = new float[raw.Length]; float[] from = raw;
            System.Threading.Tasks.Parallel.For(0, ClosedDeep, y =>
            {
                for (int x = 0; x < ClosedWide; x++)
                {
                    float sum = 0f; for (int k = -4; k <= 4; k++) sum += from[Mathf.Clamp(y + k * sy, 0, ClosedDeep - 1) * ClosedWide + Mathf.Clamp(x + k * sx, 0, ClosedWide - 1)];
                    next[y * ClosedWide + x] = sum / 9f;
                }
            });
            raw = next;
        }
        northAt = raw;
        float[] deep = closedAt;
        for (int turn = 0; turn < 2; turn++)
        {
            int sx = 1 - turn, sy = turn; var next = new float[raw.Length]; float[] from = deep;
            System.Threading.Tasks.Parallel.For(0, ClosedDeep, y =>
            {
                for (int x = 0; x < ClosedWide; x++)
                {
                    float most = -99f; for (int k = -7; k <= 7; k++) most = Mathf.Max(most, from[Mathf.Clamp(y + k * sy, 0, ClosedDeep - 1) * ClosedWide + Mathf.Clamp(x + k * sx, 0, ClosedWide - 1)]);
                    next[y * ClosedWide + x] = most;
                }
            });
            deep = next;
        }
        deepAt = deep;
    }

    static float North(Vector2 p) => Between(northAt, p);
    static float Between(float[] of, Vector2 p)
    {
        float x = Mathf.Clamp((p.x + Margin) * .5f, 0f, ClosedWide - 1.001f), y = Mathf.Clamp((p.y + Margin) * .5f, 0f, ClosedDeep - 1.001f); int i = (int)x, j = (int)y, k = j * ClosedWide + i; x -= i; y -= j;
        return Mathf.Lerp(Mathf.Lerp(of[k], of[k + 1], x), Mathf.Lerp(of[k + ClosedWide], of[k + ClosedWide + 1], x), y);
    }

    /// <summary>How far the ground beside a road stands above it.</summary>
    static float Bank(Vector2 p, float closed)
    {
        if (closed < 4f) return 0f;
        float up = Smooth(.38f, .6f, North(p)) * Smooth(.3f, .55f, Masoned(p)) * (1.35f + .25f * Noise(p, 90f));
        if (walled != null) { float deep = Smooth(8f, 24f, closed); up *= 1f - Smooth(Mathf.Lerp(1f, 12f, deep), Mathf.Lerp(9f, 50f, deep), walled[p]); }
        return up * Smooth(WallAt - .6f, WallAt + 1.6f, closed) + .3f * Smooth(16f, 50f, closed) + .12f * Noise(p, 40f) * Smooth(8f, 20f, closed);
    }

    /// <summary>How much of a wall there is here: none at the water, the cliff, the stairs, and in stretches where boulders and bushes stand on level ground.</summary>
    static float Masoned(Vector2 p)
    {
        if (!LowWalls) return 0f;
        float m = (1f - Smooth(.2f, .32f, Noise(p, 62f))) * Smooth(12f, 20f, Wet(p) - RiverHalf) * Smooth(16f, 28f, coast[p]) * Smooth(8f, 16f, -sand[p]) * Smooth(8f, 16f, Outside(p, Quay)) * Smooth(7f, 13f, PlacesAway(p)) * Smooth(9f, 13f, Between(deepAt, p));
        if (m <= 0f) return 0f;
        if (wallLine != null) m *= 1f - Smooth(.02f, .15f, Wall(p, out _));
        for (int i = 0; i < Stairs.Length; i++) m *= Smooth(2f, 9f, Away(p, Stairs[i].top, Stairs[i].foot) - Stairs[i].width * .5f - 5f);
        foreach (Flight f in flights)
        {
            if (f.kind != Climb.Stone || !f.box.Contains(p)) continue;
            float away = f.Nearest(p, out float s); if (away < 28f) m *= Mathf.Max(Smooth(20f, 28f, away), Mathf.Max(Smooth(4f, 10f, f.from - s), Smooth(4f, 10f, s - f.to)));
        }
        return m;
    }

    static List<List<Vector2>> Contour(float level)
    {
        const float step = 3f; int w = Mathf.CeilToInt(Sheet.x / step), h = Mathf.CeilToInt(Sheet.y / step);
        Vector2 At(int x, int y) => new(x * step - Margin, y * step - Margin);
        var value = new float[(w + 1) * (h + 1)];
        System.Threading.Tasks.Parallel.For(0, h + 1, y => { for (int x = 0; x <= w; x++) value[y * (w + 1) + x] = Closed(At(x, y)) - level; });
        // Every cut is on an edge of the grid; two cuts share a cell.
        var next = new Dictionary<int, List<int>>(); var where = new Dictionary<int, Vector2>();
        void Join(int a, int b) { if (!next.TryGetValue(a, out var l)) next[a] = l = new(); l.Add(b); }
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var corner = new[] { (x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1) }; var cut = new List<int>();
            for (int e = 0; e < 4; e++)
            {
                var (ax, ay) = corner[e]; var (bx, by) = corner[(e + 1) % 4]; float a = value[ay * (w + 1) + ax], b = value[by * (w + 1) + bx];
                if (a > 0f == b > 0f) continue;
                int id = (Mathf.Min(ay, by) * (w + 1) + Mathf.Min(ax, bx)) * 2 + (ax == bx ? 1 : 0);
                where[id] = Vector2.Lerp(At(ax, ay), At(bx, by), a / (a - b)); cut.Add(id);
            }
            for (int c = 0; c + 1 < cut.Count; c += 2) { Join(cut[c], cut[c + 1]); Join(cut[c + 1], cut[c]); }
        }
        var lines = new List<List<Vector2>>(); var used = new HashSet<int>();
        foreach (int start in next.Keys)
        {
            if (!used.Add(start)) continue;
            var line = new LinkedList<Vector2>(); line.AddLast(where[start]);
            foreach (bool ahead in new[] { true, false })
                for (int at = start; ;)
                {
                    int to = next[at].FirstOrDefault(n => !used.Contains(n)); if (to == 0) break;
                    used.Add(to); if (ahead) line.AddLast(where[to]); else line.AddFirst(where[to]); at = to;
                }
            if (line.Count > 4) lines.Add(line.ToList());
        }
        return lines;
    }

    sealed class Wall2 { public List<Vector2> line; public Vector2[] out_; public float[] top, foot; public List<(int from, int to)> stands = new(); }

    /// <summary>Where the land beside the roads is high enough for a wall, in stretches long enough to look built.</summary>
    static List<Wall2> Stretches()
    {
        var all = new List<Wall2>();
        foreach (var raw in Contour(WallAt))
        {
            List<Vector2> line = Even(raw, 1.5f);
            for (int turn = 0; turn < 3; turn++) for (int i = 1; i + 1 < line.Count; i++) line[i] = (line[i - 1] + line[i] * 2f + line[i + 1]) * .25f;
            int n = line.Count; var top = new float[n]; var foot = new float[n]; var out_ = new Vector2[n]; var stands = new bool[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 way = (line[Mathf.Min(n - 1, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized, side = new(-way.y, way.x);
                if (Closed(line[i] + side * 1.4f) > Closed(line[i] - side * 1.4f)) side = -side; // towards the road
                out_[i] = side; top[i] = High(line[i] - side * 3.4f); foot[i] = High(line[i] + side * 2.6f);
                stands[i] = top[i] - foot[i] > .4f && Masoned(line[i]) > .3f;
            }
            var wall = new Wall2 { line = line, out_ = out_, top = Soften(top, 3), foot = Soften(foot, 2) };
            for (int i = 0; i < n;)
            {
                if (!stands[i]) { i++; continue; }
                int end = i; while (end + 1 < n && stands[end + 1]) end++;
                if (end - i >= 24) wall.stands.Add((i, end));
                i = end + 1;
            }
            if (wall.stands.Count > 0) all.Add(wall);
        }
        return all;
    }

    /// <summary>Before the ground is made: where no wall will stand, the bank goes too, or it would be a bare grass step.</summary>
    static void MarkWalls()
    {
        walled = null; var near = new Field2(60f);
        foreach (var w in Stretches()) foreach (var (from, to) in w.stands) near.Line(w.line.GetRange(from, to - from + 1), 60f);
        walled = near;
    }

    static void StoneWalls(Transform island, StringBuilder log)
    {
        var s = new Shape(); float total = 0f; int seed = 0;
        foreach (var w in Stretches())
            foreach (var (i, end) in w.stands)
            {
                Mason(s, w.line, w.out_, w.top, w.foot, i, end, ref seed); total += (end - i) * 1.5f * Metre;
                foreach (int k in new[] { i, end })
                {
                    Vector2 at = w.line[k] + (k == i ? w.line[i] - w.line[i + 1] : w.line[k] - w.line[k - 1]) * 1.2f - w.out_[k] * 1.2f; float tall = w.top[k] - w.foot[k];
                    var m = wildRocks.models[(seed + (int)at.x) % 2 == 0 ? 0 : 5]; Rock(m, InWorld(at, High(at) - .25f), at.x * 37f, Vector3.one * Mathf.Clamp((tall + .5f) / m.box.size.y, 1f, 1.8f));
                }
            }
        if (s.at.Count > 0) s.Put("Dinding_Batu", island, Granite(true), false);
        log.AppendLine($"dinding batu {total:0} m, {s.tri.Count / 3} segitiga");
    }

    /// <summary>Courses of rough stones of unequal length, and a row of flat cap stones.</summary>
    static void Mason(Shape s, List<Vector2> line, Vector2[] out_, float[] top, float[] foot, int from, int to, ref int seed)
    {
        const float course = .46f; int first = seed++;
        float Random(int i) => Mathf.Repeat(Mathf.Sin((first * 131 + i) * 12.9898f) * 43758.5453f, 1f);
        Vector3 At(float i, float high, float forward)
        {
            int k = Mathf.Clamp((int)i, 0, line.Count - 2); float t = i - k; Vector2 o = Vector2.Lerp(out_[k], out_[k + 1], t).normalized;
            return InWorld(Vector2.Lerp(line[k], line[k + 1], t) + o * forward / Metre, high);
        }
        float Top(float i) { int k = Mathf.Clamp((int)i, 0, line.Count - 2); return Mathf.Lerp(top[k], top[k + 1], i - k); }
        float Foot(float i) { int k = Mathf.Clamp((int)i, 0, line.Count - 2); return Mathf.Lerp(foot[k], foot[k + 1], i - k); }
        int rows = Mathf.CeilToInt((Enumerable.Range(from, to - from + 1).Max(i => top[i] - foot[i]) + .4f) / course);
        for (int row = -1; row < rows; row++)
        {
            bool cap = row < 0; int number = 0;
            for (float a = from - (cap ? 0f : Random(row * 97 + 5) * 3f); a < to; number++)
            {
                float b = a + (cap ? 3.4f + 1.6f * Random(row * 97 + number * 3) : 2.2f + 2.6f * Random(row * 97 + number * 3)); // steps of .3 m
                float l = Mathf.Max(a, from), r = Mathf.Min(b, to); a = b; if (r - l < .8f) continue;
                float mid = (l + r) * .5f, up0 = cap ? .14f : -course * row, low0 = cap ? -.03f : up0 - course;
                if (!cap && Top(mid) + up0 < Foot(mid) - .3f) continue;
                float deep = cap ? .2f : .07f + .1f * Random(row * 97 + number * 3 + 1) + .05f * row, own = .74f + .26f * Random(row * 97 + number * 3 + 2), gap = .06f;
                Vector3 inside = At(mid, Top(mid) + (up0 + low0) * .5f, -.6f);
                Vector3 P(float i, float y, float forward) => At(i, Top(i) + y, forward);
                void Side(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float dark, float open, float worn)
                {
                    int k = s.at.Count; s.at.AddRange(new[] { p0, p1, p2, p3 }); s.uv.AddRange(new Vector2[4]);
                    s.tone.AddRange(new[] { new Color(dark, 0f, 0f), new Color(open * own, worn, 0f), new Color(open * own, worn, 0f), new Color(dark, 0f, 0f) });
                    s.Face(k, k + 1, k + 2, inside); s.Face(k, k + 2, k + 3, inside);
                }
                float l1 = l + gap / .3f, r1 = r - gap / .3f, u1 = up0 - gap, d1 = low0 + gap, back = deep - .09f;
                if (cap)
                {
                    Side(P(r, up0, -.34f), P(r - .1f, up0, deep), P(l + .1f, up0, deep), P(l, up0, -.34f), .8f * own, 1f, .7f);
                    Side(P(l + .1f, low0, deep), P(l + .1f, up0, deep), P(r - .1f, up0, deep), P(r - .1f, low0, deep), .35f, .85f, .5f);
                    Side(P(l, low0, -.34f), P(l, up0, -.34f), P(r, up0, -.34f), P(r, low0, -.34f), .4f, .7f, .2f);
                    continue;
                }
                Side(P(r1, d1, deep), P(r1, u1, deep), P(l1, u1, deep), P(l1, d1, deep), .72f * own, .95f, .25f);
                Side(P(l, up0, back), P(l1, u1, deep), P(r1, u1, deep), P(r, up0, back), .2f, .95f, .8f);
                Side(P(l, low0, back), P(l1, d1, deep), P(r1, d1, deep), P(r, low0, back), .1f, .5f, 0f);
                Side(P(l, low0, back), P(l1, d1, deep), P(l1, u1, deep), P(l, up0, back), .15f, .75f, .3f);
                Side(P(r, low0, back), P(r1, d1, deep), P(r1, u1, deep), P(r, up0, back), .15f, .75f, .3f);
            }
        }
    }

    // ---- Stairs of a road: solid steps between two low walls ----

    static void StoneSteps(Transform island)
    {
        Shape treads = new(), sides = new(), ramp = new(); int number = 0;
        void Run(System.Func<float, (Vector2 at, Vector2 down, float high)> place, float drop, float length, float half)
        {
            int count = Mathf.Max(3, Mathf.RoundToInt(drop / .27f)); float depth = length * Metre / count;
            for (int k = 0; k < count; k++)
            {
                var (at, down, high) = place((k + .5f) / count); Vector3 way = new Vector3(down.x, 0f, -down.y).normalized, up = Vector3.up * (drop / count * .5f);
                Vector3 across = Vector3.Cross(Vector3.up, way) * (half * Metre); Vector3 c = InWorld(at, high + .04f);
                treads.Step(c, across, up, way * (depth * .54f), k + number * 5);
                int before = treads.at.Count; treads.Box(c - up - Vector3.up * .3f, across, Vector3.up * .3f, way * (depth * .53f), 1f); for (int i = before; i < treads.at.Count; i++) treads.tone.Add(new Color(.3f, 0f, 0f));
            }
            number++;
            // One smooth slope to walk on, from just above the first step to just below the last.
            Vector3 Edge(float t, float side, float lift) { var (at, down, high) = place(Mathf.Clamp01(t)); Vector2 d = down.normalized; return InWorld(at + d * (t - Mathf.Clamp01(t)) * length + new Vector2(-d.y, d.x) * side, high + lift); }
            for (int k = -1; k <= 12; k++)
            {
                float a = k / 12f, b = (k + 1) / 12f, la = k == -1 ? -.1f : .1f, lb = k == 12 ? -.1f : .1f; int i = ramp.at.Count;
                ramp.at.AddRange(new[] { Edge(a, -half, la), Edge(a, half, la), Edge(b, half, lb), Edge(b, -half, lb) }); ramp.uv.AddRange(new Vector2[4]);
                Vector3 under = ramp.at[i] - Vector3.up * 5f; ramp.Face(i, i + 1, i + 2, under); ramp.Face(i, i + 2, i + 3, under);
            }
            foreach (int side in new[] { -1, 1 })
            {
                Ribbon(sides, t => Edge(t, side * (half + 1.3f), 0f), 10, .19f, -.7f, .46f); Ribbon(sides, t => Edge(t, side * (half + 1.3f), 0f), 10, .26f, .46f, .57f);
                foreach (float t in new[] { 0f, 1f })
                {
                    var (_, down, _) = place(t); Vector3 way = new Vector3(down.x, 0f, -down.y).normalized, x = Vector3.Cross(Vector3.up, way), end = Edge(t, side * (half + 1.3f), 0f);
                    sides.Box(end + Vector3.up * .2f, x * .33f, Vector3.up * .6f, way * .33f, 1f); sides.Box(end + Vector3.up * .87f, x * .42f, Vector3.up * .08f, way * .42f, 1f);
                }
            }
        }
        foreach (Flight f in flights.Where(f => f.kind == Climb.Stone))
            Run(t => { float along = Mathf.Lerp(f.to, f.from, t); Vector2 p = f.Point(along, out Vector2 way); return (p, -way, f.At(along)); }, f.At(f.to) - f.At(f.from), f.to - f.from, RoadWidth * .5f);
        for (int i = StoneStairs; i < Stairs.Length; i++)
        {
            var stair = Stairs[i]; if (stair.foot != CrossEast) continue;
            Vector2 way = stair.foot - stair.top; float top = stairHighs[i], foot = stairLows[i];
            Run(t => (stair.top + way * t, way, Mathf.Lerp(top, foot, t)), top - foot, way.magnitude, stair.width * .5f);
        }
        treads.Put("Tangga_Batu_Jalan", island, Paving(), false); sides.Put("Tembok_Tangga_Jalan", island, Paving(), false);
        var slope = ramp.Put("Lereng_Tangga (tidak terlihat)", island, Granite(true), true); Object.DestroyImmediate(slope.GetComponent<MeshRenderer>());
    }

    /// <summary>A long low wall that follows a line.</summary>
    static void Ribbon(Shape s, System.Func<float, Vector3> line, int parts, float half, float low, float high)
    {
        for (int k = 0; k < parts; k++)
        {
            Vector3 a = line(k / (float)parts), b = line((k + 1f) / parts), c = line((k + 2f) / parts), o = line((k - 1f) / parts);
            Vector3 X(Vector3 d) { d.y = 0f; return Vector3.Cross(Vector3.up, d.normalized) * half; }
            Vector3 xa = k == 0 ? X(b - a) : X(b - o), xb = k == parts - 1 ? X(b - a) : X(c - a), l = Vector3.up * low, h = Vector3.up * high;
            s.Quad(a - xa + h, b - xb + h, b + xb + h, a + xa + h, default, default, default, default);
            s.Quad(a - xa + l, b - xb + l, b - xb + h, a - xa + h, default, default, default, default);
            s.Quad(b + xb + l, a + xa + l, a + xa + h, b + xb + h, default, default, default, default);
        }
    }
}
