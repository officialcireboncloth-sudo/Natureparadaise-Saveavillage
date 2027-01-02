using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// What gives the village its order: every house has a hedge, a wooden fence or a low wall round its yard, with a gate at the path,
// and the river and the pond have an edge of bare earth before the grass begins.
internal static partial class PulauPrototipe
{
    static readonly List<Vector2> fences = new();
    static readonly (string house, int kind)[] Yards_ = { ("Gaya_Perpustakaan", 0), ("Gaya_Klinik", 2), ("Gaya_TokoAyam", 1), ("Gaya_KedaiKopi", 2), ("Gaya_Kafe", 0), ("Gaya_TempatIbadah", 0), ("Gaya_Rumah1", 2), ("Gaya_Rumah2", 1), ("Rumah_Jerami", 0), ("Rumah_Atap_Hijau", 2), ("Rumah_Joglo", 0), ("RumahEmbun", 1) };

    static void Yardfences(Transform island, StringBuilder log)
    {
        var root = new GameObject("Pagar Rumah").transform; root.SetParent(island, false); Physics.SyncTransforms(); int number = 0; float total = 0f; var land = island.GetComponentInChildren<Terrain>().GetComponent<Collider>();
        for (int h = 0; h < houses.Count; h++)
        {
            var which = Yards_.FirstOrDefault(y => houses[h].name.StartsWith(y.house)); if (which.house == null) continue; Rect foot = built[h]; int kind = which.kind; if (which.house == "RumahEmbun") kind = number % 2 == 0 ? 1 : 0; float door = foot.center.x; if (houses[h].name.StartsWith("Gaya_")) door = houses[h].transform.position.x / Metre - Margin;
            // The yard: room for what stands beside the house, a little in front of the door.
            var yard = Rect.MinMaxRect(Mathf.Min(foot.xMin - 11f, door - 33f), foot.yMin - 9f, Mathf.Max(foot.xMax + 11f, door + 33f), foot.yMax + 15f); var corners = new Vector2[] { new(door, yard.yMax), new(yard.xMin, yard.yMax), new(yard.xMin, yard.yMin), new(yard.xMax, yard.yMin), new(yard.xMax, yard.yMax), new(door, yard.yMax) };
            var line = new List<Vector2>(); for (int i = 0; i + 1 < corners.Length; i++) { int n = Mathf.Max(1, Mathf.RoundToInt((corners[i + 1] - corners[i]).magnitude / 2.5f)); for (int k = 0; k < n; k++) line.Add(Vector2.Lerp(corners[i], corners[i + 1], k / (float)n)); } line.Add(corners[^1]);
            bool Free(Vector2 p)
            {
                if (Walkway(p, 2.5f) || Wet(p) < RiverHalf + 7f || coast[p] < 14f || Wall(p, out _) > .3f || Beds.Any(b => Outside(p, b) < 3f) || built.Where((_, k) => k != h).Any(b => Outside(p, b) < 4f) || Stairs.Any(s => Away(p, s.top, s.foot) < s.width * .5f + 5f) || flights.Any(f => f.Nearest(p, out float at) < 15f && at > f.from - 4f && at < f.to + 4f) || fences.Any(f => (f - p).sqrMagnitude < 16f)) return false;
                return !Physics.OverlapBox(InWorld(p, High(p) + .8f), new Vector3(.4f, .6f, .4f)).Any(c => c != land && !c.isTrigger);
            }
            // The front goes where most of it can stand.
            float best = -1f, front = yard.yMax; foreach (float y in new[] { 15f, 12f, 9.5f, 18f, 21f }) { int n = 0; for (float x = yard.xMin; x <= yard.xMax; x += 2.5f) if (Free(new Vector2(x, foot.yMax + y))) n++; if (n > best + 2f) { best = n; front = foot.yMax + y; } } for (int i = 0; i < line.Count; i++) if (line[i].y >= yard.yMax - .1f) line[i] = new Vector2(line[i].x, front); yard.yMax = front;
            var free = line.Select(Free).ToArray(); var c = new Craft(h * 13 + 5); var mine = new List<Vector2>(); var go = new GameObject("Pagar " + houses[h].name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false);
            for (int a = 0; a < line.Count; a++)
            {
                if (!free[a]) continue; int b = a; while (b + 1 < line.Count && free[b + 1] && Mathf.Abs(High(line[b + 1]) - High(line[b])) < .45f) b++; if (b - a >= 3)
                {
                    var run = line.GetRange(a, b - a + 1); mine.AddRange(run); total += (b - a) * .5f; var at = run.Select(p => InWorld(p, High(p))).ToList(); bool gateA = a > 0 && Walkway(line[a - 1], 2.5f) && Mathf.Abs(line[a].y - yard.yMax) < 1f && Mathf.Abs(line[a].x - door) < 24f, gateB = b + 1 < line.Count && Walkway(line[b + 1], 2.5f) && Mathf.Abs(line[b].y - yard.yMax) < 1f && Mathf.Abs(line[b].x - door) < 24f;
                    if (kind == 0) c.Hedge(at); else if (kind == 1) c.Rails(at); else c.LowWall(at); if (gateA) c.Gate(at[0], at[0] - at[1], kind); if (gateB) c.Gate(at[^1], at[^1] - at[^2], kind);
                    for (int k = 0; k + 1 < at.Count; k += 4) { Vector3 p = at[k], q = at[Mathf.Min(k + 4, at.Count - 1)]; if ((q - p).magnitude < .2f) continue; var stop = new GameObject("Batas"); stop.transform.SetParent(go.transform, false); stop.transform.SetPositionAndRotation((p + q) * .5f + Vector3.up * .6f, Quaternion.LookRotation(new Vector3(q.x - p.x, 0f, q.z - p.z))); var box = stop.AddComponent<BoxCollider>(); box.size = new Vector3(kind == 1 ? .25f : .6f, 1.5f, new Vector2(q.x - p.x, q.z - p.z).magnitude); }
                }
                a = b;
            }
            if (kind == 0) foreach (int side in new[] { -1, 1 }) for (int k = 0; k < 3; k++) { Vector2 p = new(side < 0 ? yard.xMin + 5.5f : yard.xMax - 5.5f, yard.yMax - 6f - k * 8f); if (Outside(p, foot) > 5f && Free(p)) { c.Cypress(InWorld(p, High(p) - .05f), 1.7f + .5f * c.R()); mine.Add(p); } }
            if (c.at.Count == 0) { Object.DestroyImmediate(go); continue; } fences.AddRange(mine); go.GetComponent<MeshFilter>().sharedMesh = c.Keep("Pagar_" + number++); go.GetComponent<MeshRenderer>().sharedMaterial = homePaint;
        }
        log.AppendLine($"pagar {number} rumah, {total:0} m");
    }

    sealed partial class Craft
    {
        public Mesh Keep(string name) { var mesh = Kept(name); mesh.indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, wood); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); return mesh; }
        public Mesh Loose() { var mesh = new Mesh { indexFormat = at.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, wood); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh; }
        static Vector3 Across(List<Vector3> l, int i) { Vector3 a = i > 0 ? l[i] - l[i - 1] : l[1] - l[0], b = i + 1 < l.Count ? l[i + 1] - l[i] : a; a.y = b.y = 0f; Vector3 d = (a.normalized + b.normalized).normalized; return Vector3.Cross(Vector3.up, d) / Mathf.Max(.6f, Vector3.Dot(d, b.normalized)); }
        void Leafs(Vector3 p, Vector3 n, float size, float shade) { Vector3 r = Vector3.Cross(n, Vector3.up + new Vector3(.01f, 0f, .01f)).normalized, u = Vector3.Cross(r, n).normalized; if (u.y < 0f) u = -u; Quaternion q = Quaternion.AngleAxis((R() - .5f) * 130f, n) * Quaternion.AngleAxis((R() - .5f) * 50f, r); r = q * r * size; u = q * u * size; Vector3 o = n * size * .3f; Face(n, R() < .55f ? Tone.Leaf : Tone.Leaf2, (p - u, shade + .2f), (p + r * .62f + o * .5f, shade), (p + u + o, shade - .1f), (p - r * .62f + o * .5f, shade)); }
        /// <summary>A clipped hedge.</summary>
        public void Hedge(List<Vector3> l)
        {
            const float w = .42f, tall = 1.02f; Vector2[] shape = { new(-w, -.15f), new(-w, tall * .8f), new(-w * .72f, tall), new(w * .72f, tall), new(w, tall * .8f), new(w, -.15f) }; float[] v = { .85f, .5f, .3f, .3f, .5f, .85f };
            Vector3[] Ring(int i) { Vector3 x = Across(l, i); return shape.Select(s => l[i] + x * s.x + Vector3.up * s.y).ToArray(); }
            for (int i = 0; i + 1 < l.Count; i++)
            {
                var a = Ring(i); var b = Ring(i + 1); for (int k = 0; k < 5; k++) { Vector3 n = Vector3.Cross(b[k] - a[k], a[k + 1] - a[k]).normalized, mid = (a[k] + b[k + 1]) * .5f - (l[i] + l[i + 1]) * .5f - Vector3.up * .45f; if (Vector3.Dot(n, mid) < 0f) n = -n; Face(n, Tone.Leaf, (a[k], v[k]), (b[k], v[k]), (b[k + 1], v[k + 1]), (a[k + 1], v[k + 1])); int many = k == 2 ? 9 : k is 0 or 4 ? 10 : 4; for (int q = 0; q < many; q++) { float s = R(), t = R(); Vector3 p = Vector3.Lerp(Vector3.Lerp(a[k], b[k], s), Vector3.Lerp(a[k + 1], b[k + 1], s), t); Leafs(p, (n + Vector3.up * .25f).normalized, .1f + .05f * R(), Mathf.Lerp(v[k], v[k + 1], t) - .1f + .14f * R()); } }
            }
            foreach (int e in new[] { 0, l.Count - 1 }) { var r = Ring(e); Vector3 n = (l[e] - l[e == 0 ? 1 : e - 1]).normalized; Face(n, Tone.Leaf, r.Select((p, k) => (p, v[k])).ToArray()); for (int q = 0; q < 14; q++) Leafs(l[e] + Across(l, e) * (R() - .5f) * w * 2f + Vector3.up * R() * tall * .95f, n, .12f, .3f + .2f * R()); }
        }
        public void Rails(List<Vector3> l)
        {
            for (int i = 0; i < l.Count; i += 3) { int j = Mathf.Min(i + 3, l.Count - 1); Vector3 lean = new((R() - .5f) * .07f, 0f, (R() - .5f) * .07f); Beam(l[i] - Vector3.up * .25f, l[i] + Vector3.up * (1f + .1f * R()) + lean, .17f, .17f, Across(l, i), Tone.Timber, .24f + .1f * R()); if (j == i) break; foreach (float y in new[] { .38f, .76f }) Beam(l[i] + Vector3.up * (y + (R() - .5f) * .07f), l[j] + Vector3.up * (y + (R() - .5f) * .07f), .14f, .08f, Across(l, i), Tone.Plank, .22f + .12f * R()); if (j == l.Count - 1) { Beam(l[j] - Vector3.up * .25f, l[j] + Vector3.up * 1.05f, .17f, .17f, Across(l, j), Tone.Timber); break; } }
        }
        /// <summary>A low wall of round field stones.</summary>
        public void LowWall(List<Vector3> l)
        {
            for (int i = 0; i + 1 < l.Count; i++)
            {
                Vector3 a = l[i], b = l[i + 1], flat = new Vector3(b.x - a.x, 0f, b.z - a.z), way = flat.normalized, x = Vector3.Cross(Vector3.up, way); float len = flat.magnitude; Vector3 mid = (a + b) * .5f; const float w = .2f;
                foreach (int k in new[] { -1, 1 }) { var s = new Side(mid + x * k * w, way * k, x * k); Face(x * k, Tone.Stone2, (s.At(-len * .52f, -.2f), .75f), (s.At(len * .52f, -.2f), .75f), (s.At(len * .52f, .74f), .6f), (s.At(-len * .52f, .74f), .6f)); for (int row = 0; row < 2; row++) Stone(s, (row == 0 ? 0f : (i % 2 - .5f) * .16f), .16f + row * .37f, len * (.94f + .1f * R()), .38f, .11f, R() < .65f ? Tone.Wall : Tone.Stone); }
                var top = new Side(mid + Vector3.up * .72f, way, Vector3.up); var lid = new Side(top.o, way, x); Box(mid + Vector3.up * .76f, way * len * .49f, Vector3.up * (.075f + .02f * R()), x * .3f, Tone.Wall, .2f + .08f * R());
                if (R() < .22f) for (int q = 0; q < 6; q++) Ball(mid + way * (R() - .5f) * len * 1.4f + Vector3.up * (.86f - q * .1f) + x * (q < 2 ? 0f : -.32f) * Mathf.Sign(x.z == 0f ? x.x : x.z), .1f + .07f * R(), R() < .6f ? Tone.Leaf2 : Tone.Leaf, 5, .7f);
            }
            foreach (int e in new[] { 0, l.Count - 1 }) { Vector3 n = (l[e] - l[e == 0 ? 1 : e - 1]).normalized; n.y = 0f; Box(l[e] + Vector3.up * .35f, Vector3.Cross(Vector3.up, n) * .33f, Vector3.up * .58f, n.normalized * .28f, Tone.Wall, .3f); Box(l[e] + Vector3.up * .97f, Vector3.Cross(Vector3.up, n) * .38f, Vector3.up * .07f, n.normalized * .33f, Tone.Wall, .2f); }
        }
        /// <summary>A gate post and a leaf that stands open towards the house.</summary>
        public void Gate(Vector3 p, Vector3 way, int kind)
        {
            way.y = 0f; way.Normalize(); p += way * .32f; Beam(p - Vector3.up * .3f, p + Vector3.up * 1.3f, .25f, .25f, Vector3.back, Tone.Timber); Ball(p + Vector3.up * 1.36f, .16f, Tone.Timber, 6, .7f);
            Vector3 d = (Vector3.forward * .95f + way * .3f).normalized, side = Vector3.Cross(Vector3.up, d); Vector3 a = p + d * .16f, b = p + d * 1.15f; foreach (float y in new[] { .28f, .56f, .84f }) Beam(a + Vector3.up * y, b + Vector3.up * y, .12f, .07f, side, Tone.Plank); foreach (Vector3 q in new[] { a, b }) Beam(q + Vector3.up * .2f, q + Vector3.up * .94f, .12f, .09f, side, Tone.Timber); Beam(a + Vector3.up * .28f, b + Vector3.up * .84f, .1f, .06f, side, Tone.Timber);
        }
        public void Cypress(Vector3 foot, float tall)
        {
            Round(foot, Tone.Dark, 6, .09f, -.1f, .08f, .3f); float[] line = { .02f, .14f, .42f, .3f, .46f, .55f, .34f, tall * .6f, .16f, tall * .85f, .01f, tall }; Round(foot, Tone.Leaf, 9, line);
            for (int i = 0; i < 130; i++) { float y = Mathf.Lerp(.2f, tall * .97f, R()), r = 0f; for (int k = 0; k + 3 < line.Length; k += 2) if (y >= line[k + 1] && y <= line[k + 3]) r = Mathf.Lerp(line[k], line[k + 2], (y - line[k + 1]) / (line[k + 3] - line[k + 1])); float a = R() * Mathf.PI * 2f; Vector3 n = new(Mathf.Cos(a), .35f, Mathf.Sin(a)); Leafs(foot + new Vector3(n.x * r, y, n.z * r), n.normalized, .13f, Mathf.Lerp(.55f, .12f, y / tall) + .12f * R()); }
        }
    }

    /// <summary>The grass reaches down to the water; between them a narrow band of wet pebbles, and round stones in groups.</summary>
    static void Banks(Transform island, StringBuilder log)
    {
        var root = new GameObject("Tepi Air").transform; root.SetParent(island, false); const float cell = 2f, level = RiverHalf - .5f; float F(Vector2 p) => Wet(p) + 1.6f * Noise(p, 17f) * Smooth(0f, 20f, PondOut(p)) - level;
        var parts = new Dictionary<Vector2Int, (Craft c, Dictionary<Vector2Int, int> known)>(); int count = 0, stones = 0; int nx = Mathf.CeilToInt(1448f / cell), ny = Mathf.CeilToInt(1086f / cell); var value = new float[nx + 1, ny + 1]; for (int y = 0; y <= ny; y++) for (int x = 0; x <= nx; x++) value[x, y] = F(new Vector2(x, y) * cell);
        for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++)
        {
            float a = value[x, y], b = value[x + 1, y], c = value[x + 1, y + 1], d = value[x, y + 1]; if (a > 0f == b > 0f && b > 0f == c > 0f && c > 0f == d > 0f) continue; Vector2 o = new Vector2(x, y) * cell; var cut = new List<Vector2>();
            void Edge(float p, float q, Vector2 s, Vector2 t) { if (p > 0f != q > 0f) cut.Add(o + Vector2.Lerp(s, t, p / (p - q)) * cell); } Edge(a, b, Vector2.zero, Vector2.right); Edge(b, c, Vector2.right, Vector2.one); Edge(c, d, Vector2.one, Vector2.up); Edge(d, a, Vector2.up, Vector2.zero);
            for (int k = 0; k + 1 < cut.Count; k += 2)
            {
                Vector2 m = (cut[k] + cut[k + 1]) * .5f; if (coast[m] < 14f || sand[m] > -5f || DeckAway(m) < 2f) continue; var key = new Vector2Int((int)(m.x / 300f), (int)(m.y / 300f)); if (!parts.TryGetValue(key, out var part)) parts[key] = part = (new Craft(3), new()); count++;
                // Five points across, from under the water over the lip into the grass.
                int[] Row(Vector2 p)
                {
                    var at = new Vector2Int(Mathf.RoundToInt(p.x * 50f), Mathf.RoundToInt(p.y * 50f)); if (!part.known.TryGetValue(at, out int f))
                    {
                        Vector2 g = new(F(p + Vector2.right) - F(p - Vector2.right), F(p + Vector2.up) - F(p - Vector2.up)); g = g.normalized; float lump = Noise(p, 5f), more = Noise(p + Vector2.one * 60f, 13f); f = part.c.at.Count; float[] off = { -1.9f, -1f + .35f * lump, -.45f + .35f * lump, .05f + .4f * more, .6f + .6f * more }, lift = { -.25f, .0f, .05f + .03f * lump, .05f + .02f * more, -.05f }, shade = { .85f, .7f, .42f, .3f, .3f };
                        for (int i = 0; i < 5; i++) { Vector2 q = p + g * off[i]; float h = High(q); part.c.Dot(InWorld(q, i == 1 ? Mathf.Max(h, -.12f) : i == 2 ? Mathf.Max(h, .02f) + lift[i] : h + lift[i]), Tone.Wall, shade[i] + .1f * lump); } part.known[at] = f;
                    }
                    return Enumerable.Range(f, 5).ToArray();
                }
                // Stones: many where the water has gathered them, hardly any in between.
                float heap = Noise(m + Vector2.one * 410f, 15f); if (heap > .02f && Dice(x, y, 11) < .3f + 1.1f * heap || Dice(x, y, 12) < .05f)
                {
                    Vector2 g = new(F(m + Vector2.right) - F(m - Vector2.right), F(m + Vector2.up) - F(m - Vector2.up)); g = g.normalized; float big = Dice(x, y, 13); big = .1f + .34f * big * big * (heap > .15f ? 1.25f : .7f);
                    for (int q = 0; q < 1 + (int)(Dice(x, y, 14) * 3f); q++) { float size = q == 0 ? big : big * (.35f + .35f * Dice(x, y, 15 + q)); Vector2 p = m + g * Mathf.Lerp(-2.2f, 1.4f, Dice(x, y, 20 + q)) + new Vector2(-g.y, g.x) * (Dice(x, y, 30 + q) - .5f) * 4f; if (DeckAway(p) < 2f || LilyDeckAway(p) < 1f) continue; part.c.Ball(InWorld(p, Mathf.Max(High(p), -.15f) + size * .22f), size, Dice(x, y, 40 + q) < .45f ? Tone.Stone : Dice(x, y, 41 + q) < .6f ? Tone.Stone2 : Tone.Wall, 7, .68f); stones++; }
                }
                var r = Row(cut[k]); var s = Row(cut[k + 1]); for (int i = 0; i < 4; i++) { part.c.Join(r[i], s[i], s[i + 1]); part.c.Join(r[i], s[i + 1], r[i + 1]); }
            }
        }
        foreach (var (key, (c, _)) in parts) Shown(root, "Tepi Air", c.Keep($"Tepi_Air_{key.x}_{key.y}"), homePaint).receiveShadows = true;
        log.AppendLine($"tepi air {count} ruas, {stones} batu");
    }
}
