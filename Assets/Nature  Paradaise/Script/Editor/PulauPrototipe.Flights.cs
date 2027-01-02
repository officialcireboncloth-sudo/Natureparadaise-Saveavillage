using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Stone stairs where a road climbs steeply, and the unseen fence that keeps the player on roads and yards.
internal static partial class PulauPrototipe
{
    /// <summary>What a climb is made of: short ones stay a plain slope, the main roads have stone steps, a few small paths have logs.</summary>
    enum Climb { Plain, Stone, Wood }

    /// <summary>A climb: the road is nearly level before and after the steps in its middle.</summary>
    sealed class Flight
    {
        public List<Vector2> line; public float[] run; // pixels along the climb
        public float from, to, low, high;              // where the steps begin and end, height at both ends of the climb
        public Rect box; public Climb kind;
        public float Length => run[^1];
        public float At(float s)
        {
            float lead = (high - low) * .08f;
            if (s <= from) return low + lead * (from < .1f ? 0f : s / from);
            if (s >= to) return high - lead * (Length - to < .1f ? 0f : (Length - s) / (Length - to));
            return Mathf.Lerp(low + lead, high - lead, (s - from) / (to - from));
        }
        public Vector2 Point(float s, out Vector2 way)
        {
            int i = 1; while (i < run.Length - 1 && run[i] < s) i++;
            way = (line[i] - line[i - 1]).normalized;
            return Vector2.Lerp(line[i - 1], line[i], (s - run[i - 1]) / Mathf.Max(.001f, run[i] - run[i - 1]));
        }
        public float Nearest(Vector2 p, out float along)
        {
            float best = 999f; along = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                Vector2 d = line[i] - line[i - 1];
                float t = Mathf.Clamp01(Vector2.Dot(p - line[i - 1], d) / Mathf.Max(.001f, d.sqrMagnitude)), away = (p - line[i - 1] - d * t).magnitude;
                if (away < best) { best = away; along = Mathf.Lerp(run[i - 1], run[i], t); }
            }
            return best;
        }
    }

    static readonly List<Flight> flights = new();

    static void FindFlights(StringBuilder log)
    {
        flights.Clear();
        var found = new List<Flight>();
        List<List<Vector2>> all = Roads.Select(r => Even(Curve(r, false), 3f)).ToList(), stubs = Doorways.Select(r => Even(Curve(r, false), 3f)).ToList();
        for (int r = 0; r < all.Count; r++)
        {
            List<Vector2> line = all[r];
            float[] h = line.Select(High).ToArray();
            bool Free(Vector2 p) => Wet(p) > 46f && (p - Square).magnitude > SquareRadius + 14f && Stairs.All(s => Away(p, s.top, s.foot) > s.width * .5f + 34f)
                && all.Where((_, i) => i != r).All(o => o.All(q => (q - p).sqrMagnitude > 24f * 24f)) && stubs.All(o => o.All(q => (q - p).sqrMagnitude > 17f * 17f));
            bool[] free = line.Select(Free).ToArray();
            for (int i = 0; i + 1 < line.Count; i++)
            {
                float sign = Mathf.Sign(h[i + 1] - h[i]);
                int j = i;
                while (j + 1 < line.Count && free[j] && free[j + 1] && (h[j + 1] - h[j]) * sign / (3f * Metre) > Mathf.Tan(6.5f * Mathf.Deg2Rad)) j++;
                if (j - i < 3) continue;
                float rise = Mathf.Abs(h[j] - h[i]), length = (j - i) * 3f;
                if (rise >= 1f)
                {
                    List<Vector2> part = line.GetRange(i, j - i + 1);
                    if (sign < 0f) part.Reverse();
                    float steps = Mathf.Min(length * .92f, rise * .84f / Mathf.Tan(26f * Mathf.Deg2Rad) / Metre);
                    var f = new Flight { line = part, run = Enumerable.Range(0, part.Count).Select(k => k * 3f).ToArray(), low = Mathf.Min(h[i], h[j]), high = Mathf.Max(h[i], h[j]), from = (length - steps) * .5f, to = (length + steps) * .5f };
                    f.kind = rise < 1.9f ? Climb.Plain : Climb.Stone;
                    f.box = Rect.MinMaxRect(part.Min(p => p.x) - 32f, part.Min(p => p.y) - 32f, part.Max(p => p.x) + 32f, part.Max(p => p.y) + 32f);
                    found.Add(f);
                    log.AppendLine($"tangga jalan {r}: di {part[part.Count / 2].x:0},{part[part.Count / 2].y:0}, naik {rise:0.0} m, panjang {steps * Metre:0.0} m, miring {Mathf.Atan(rise * .84f / (steps * Metre)) * Mathf.Rad2Deg:0} derajat, {f.kind}");
                }
                i = j - 1;
            }
        }
        flights.AddRange(found);
    }

    static List<Vector2> Even(List<Vector2> line, float step)
    {
        var even = new List<Vector2> { line[0] };
        float need = step;
        for (int i = 1; i < line.Count; i++)
        {
            Vector2 a = line[i - 1], b = line[i];
            float d = (b - a).magnitude;
            while (d >= need) { a = Vector2.MoveTowards(a, b, need); even.Add(a); d -= need; need = step; }
            need -= d;
        }
        return even;
    }

    /// <summary>The road as the steps shape it; logs lie on it.</summary>
    static float OnFlights(Vector2 p, float h)
    {
        foreach (Flight f in flights)
        {
            if (!f.box.Contains(p)) continue;
            float away = f.Nearest(p, out float s);
            if (away >= 22f) continue;
            float ends = Smooth(0f, Mathf.Clamp(f.from * .9f, 1f, 14f), Mathf.Min(s, f.Length - s)); // past the ends the point is not beside the climb any more
            float under = f.kind == Climb.Stone ? .3f * Smooth(f.from - 1f, f.from + 2f, s) * (1f - Smooth(f.to - 2f, f.to + 1f, s)) * (1f - Smooth(RoadWidth * .5f, RoadWidth * .5f + 2.5f, away)) : 0f; // the steps lie on it
            h = Mathf.Lerp(h, f.At(s) - under, (1f - Smooth(RoadWidth * .5f + 2f, 22f, away)) * ends);
        }
        return h;
    }

    // ---- The unseen fence ----

    /// <summary>Above zero where nobody may walk: the sea, the river, the pond with its fall, the old tree's pool and the cliffs. Everything else is open.</summary>
    static float Danger(Vector2 p)
    {
        float d = Mathf.Max(9f - coast[p], RiverHalf + 3f - Wet(p));
        d = Mathf.Max(d, Mathf.Max(5f - PondOut(p), 38f - (p - new Vector2(Pond.x, 458f)).magnitude));
        d = Mathf.Max(d, 5f - Round(p, Pool, PoolSize));
        d = Mathf.Max(d, -RidgeAway(p) - 1f);
        return Mathf.Max(d, Wall(p, out _) * 400f - 8f);
    }

    /// <summary>Walks over the whole island from the square, as far as somebody of the player's size gets: how much of the open land is that? The picture shows what is left out in red.</summary>
    static void Roam(StringBuilder log)
    {
        Physics.SyncTransforms(); const float cell = 3f; int w = (int)(Sheet.x / cell), h = (int)(Sheet.y / cell); var high = new float[w * h]; var seen = new bool[w * h]; var next = new Queue<int>();
        Vector2 P(int i) => new((i % w) * cell, (i / w) * cell); int mask = ~(1 << 4 | 1 << 2);
        bool Step(Vector2 p, float from, out float at) { at = 0f; Vector3 o = InWorld(p, from); if (!Physics.Raycast(o + Vector3.up * .75f, Vector3.down, out var hit, 1.7f, mask, QueryTriggerInteraction.Ignore) || hit.normal.y < .7f) return false; at = hit.point.y - Sea; return !Physics.CheckCapsule(hit.point + Vector3.up * .62f, hit.point + Vector3.up * 1.2f, .22f, mask, QueryTriggerInteraction.Ignore); }
        int start = (int)(500f / cell) * w + (int)(724f / cell); high[start] = High(P(start)); seen[start] = true; next.Enqueue(start);
        while (next.Count > 0) { int i = next.Dequeue(); foreach (int n in new[] { i - 1, i + 1, i - w, i + w }) { if (n < 0 || n >= w * h || seen[n] || Mathf.Abs(n % w - i % w) > 1 || !Step(P(n), high[i], out float at) || at - high[i] > .5f) continue; Vector3 a = InWorld(P(i), high[i] + .75f), b = InWorld(P(n), at + .75f); if (Physics.Linecast(a, b, mask, QueryTriggerInteraction.Ignore) || Physics.Linecast(b, a, mask, QueryTriggerInteraction.Ignore)) continue; seen[n] = true; high[n] = at; next.Enqueue(n); } }
        int open = 0, got = 0; var picture = new Texture2D(w, h, TextureFormat.RGB24, false); var worst = new Dictionary<(int, int), int>();
        for (int i = 0; i < w * h; i++) { Vector2 p = P(i); bool land = Danger(p) < -4f; if (land) { open++; if (seen[i]) got++; else { var k = ((int)(p.x / 60f), (int)(p.y / 60f)); worst[k] = worst.TryGetValue(k, out int c) ? c + 1 : 1; } } picture.SetPixel(i % w, h - 1 - i / w, seen[i] ? land ? new Color(.45f, .8f, .4f) : new Color(.3f, .6f, .9f) : land ? new Color(.9f, .25f, .2f) : Color.black); }
        picture.Apply(); System.IO.File.WriteAllBytes(System.IO.Path.Combine(Folder, "jangkauan.png"), picture.EncodeToPNG()); Object.DestroyImmediate(picture);
        log.AppendLine($"bisa dimasuki {100f * got / open:0.0}% dari tanah terbuka; paling banyak tertutup: " + string.Join(", ", worst.OrderByDescending(k => k.Value).Take(8).Select(k => $"{k.Key.Item1 * 60 + 30},{k.Key.Item2 * 60 + 30} ({k.Value * cell * cell * Metre * Metre:0} m2)")));
    }

    static void Fence(Transform island, StringBuilder log)
    {
        const float step = 4f, limit = 3f;
        int w = Mathf.CeilToInt(Sheet.x / step), h = Mathf.CeilToInt(Sheet.y / step);
        Vector2 At(int x, int y) => new(x * step - Margin, y * step - Margin);
        var value = new float[(w + 1) * (h + 1)];
        System.Threading.Tasks.Parallel.For(0, h + 1, y => { for (int x = 0; x <= w; x++) value[y * (w + 1) + x] = Mathf.Min(Closed(At(x, y)) - limit, Danger(At(x, y))); });
        var at = new List<Vector3>(); var tri = new List<int>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var corner = new[] { (x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1) };
                var cut = new List<Vector2>();
                for (int e = 0; e < 4; e++)
                {
                    var (ax, ay) = corner[e]; var (bx, by) = corner[(e + 1) % 4];
                    float a = value[ay * (w + 1) + ax], b = value[by * (w + 1) + bx];
                    if (a > 0f != b > 0f) cut.Add(Vector2.Lerp(At(ax, ay), At(bx, by), a / (a - b)));
                }
                for (int c = 0; c + 1 < cut.Count; c += 2)
                {
                    float ground = Mathf.Max(High(cut[c]), High(cut[c + 1]));
                    int k = at.Count;
                    at.AddRange(new[] { InWorld(cut[c], ground - 2f), InWorld(cut[c], ground + 5f), InWorld(cut[c + 1], ground + 5f), InWorld(cut[c + 1], ground - 2f) });
                    tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3, k, k + 2, k + 1, k, k + 3, k + 2 });
                }
            }
        string path = Home + "/Batas_Jalan.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear(); mesh.indexFormat = IndexFormat.UInt32; mesh.SetVertices(at); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
        var go = new GameObject("Batas Jalan (tidak terlihat)");
        go.transform.SetParent(island, false);
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        log.AppendLine($"batas {at.Count / 4} ruas");
    }
}
