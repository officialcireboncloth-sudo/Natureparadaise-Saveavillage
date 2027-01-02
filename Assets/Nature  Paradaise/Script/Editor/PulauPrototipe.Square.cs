using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The square in the middle of the village: warm paving in rings, wide and empty for festivals, a fountain of three basins whose
// water really runs, benches at the edge and gardens on the grass outside it.
internal static partial class PulauPrototipe
{
    const float SquareFloor = 4.85f;

    static void VillageSquare(Transform island, StringBuilder log)
    {
        var root = new GameObject("Alun-Alun").transform; root.SetParent(island, false); Vector3 ground = InWorld(Square, 4.8f), centre = InWorld(Square, SquareFloor); float full = SquareRadius * Metre;
        var random = new System.Random(71); float R() => (float)random.NextDouble();
        Vector3 D(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad)); // east 0, north 90

        // ---- The floor ----
        var flat = new Shape(); var small = new Shape(); var strip = new Shape(); var dark = new Shape();
        void Ring(Shape s, float r0, float r1, float up, bool plain, int n = 72) { float round = Mathf.Max(1f, Mathf.Round(Mathf.PI * (r0 + r1) / 2.4f)) * 2.4f; for (int k = 0; k < n; k++) { Vector3 a = D(k * 360f / n), b = D((k + 1) * 360f / n); Flat(s, ground + a * r0, ground + a * r1, ground + b * r1, ground + b * r0, up, plain, r0, r1, round * k / n, round * (k + 1) / n); } }
        Ring(small, 3.2f, 5.6f, .04f, false, 48); Ring(strip, 5.6f, 5.74f, .05f, true); Ring(flat, 5.74f, 9.7f, .045f, true); Ring(strip, 9.7f, 9.82f, .05f, true); Ring(small, 9.82f, 10.7f, .04f, false); Ring(strip, 10.7f, 10.82f, .05f, true);
        Ring(flat, 10.82f, full - 1.2f, .045f, true); Ring(strip, full - 1.2f, full - 1.05f, .05f, true); Ring(small, full - 1.05f, full, .04f, false);
        // A star with eight points round the fountain, each half light and half dark.
        for (int k = 0; k < 8; k++)
        {
            float a = k * 45f, tip = k % 2 == 0 ? 9.3f : 7.9f; Vector3 t = ground + D(a) * tip, m = ground + D(a) * 5.8f;
            foreach (int s in new[] { -1, 1 }) { Vector3 side = ground + D(a + s * 12f) * 5.8f; Flat(s < 0 ? strip : dark, t, m, side, side, .056f, true); }
        }

        // Two more rings and eight lines that lead to the middle: the wide floor stays free for festivals.
        Ring(small, 16.4f, 17.2f, .052f, false); Ring(strip, 16.28f, 16.4f, .055f, true); Ring(strip, 17.2f, 17.32f, .055f, true);
        for (int k = 0; k < 8; k++) { float a = 22.5f + k * 45f; Vector3 d = D(a), x = D(a + 90f) * .16f; foreach (var (r0, r1) in new[] { (10.82f, 16.28f), (17.32f, full - 1.2f) }) Flat(strip, ground + d * r0 - x, ground + d * r1 - x, ground + d * r1 + x, ground + d * r0 + x, .053f, true); }

        // Lights let into the floor on two of the rings: nothing to trip over, and the middle is not dark at night.
        { var c = new Craft(21); foreach (var (r, n, shift) in new[] { (10.26f, 8, 22.5f), (16.8f, 8, 0f) }) for (int k = 0; k < n; k++) { Vector3 p = D(shift + k * 360f / n) * r; c.FloorLight(p); cosyLights.Add((centre + p + Vector3.up * .12f, -.62f, false)); } Made(root, "Lampu_Lantai", c, centre + Vector3.up * .005f, 0f); }

        // ---- The gardens: on the grass outside the paving, wherever no road comes in ----
        var face = new Shape(); var cap = new Shape(); int plants = 0, seats = 0;
        Vector2 Plan(float a, float r) => Square + new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), -Mathf.Sin(a * Mathf.Deg2Rad)) * (r / Metre); Vector3 On(float a, float r) { Vector2 p = Plan(a, r); return InWorld(p, High(p)); }
        // The square itself counts as a place one walks on, so roads and stairs are asked for by themselves.
        bool Free(float a) => new[] { 25.4f, 27.2f, 29f }.All(r => { Vector2 p = Plan(a, r); return Mathf.Abs(High(p) - 4.8f) < 1.3f && roads[p] > RoadWidth * .5f + 5f && stoned[p] > RoadWidth * .5f + 5f && Wet(p) > RiverHalf + 7f && Stairs.All(q => Away(p, q.top, q.foot) > q.width * .5f + 7f); });
        var free = Enumerable.Range(0, 180).Select(k => Free(k * 2f)).ToArray(); int begin = System.Array.FindIndex(free, f => !f); var runs = new List<(float from, float to)>();
        if (begin < 0) runs.Add((0f, 358f)); else for (int k = 1; k <= 180; k++) { if (!free[(begin + k) % 180]) continue; int j = k; while (j < 180 && free[(begin + j) % 180]) j++; if (j - k >= 5) runs.Add(((begin + k) * 2f, (begin + j - 1) * 2f)); k = j; }
        int part = 0; foreach (var (from, to) in runs)
        {
            for (int turn = 0; turn < 2; turn++) { float end = turn == 0 ? from : to; var g = new Craft(part * 3 + turn); g.Urn(Vector3.zero, 1.08f, part % 2 == 0 ? Tone.CoralPink : Tone.White); Made(root, "Guci_Alun", g, On(end + (turn == 0 ? 2.4f : -2.4f), 24.95f), 0f); Vector3 foot = On(end, 25f); BrickPost(face, cap, foot, D(end), .3f, .62f, .24f); g = new Craft(part * 3 + turn + 200); g.GlobeLamp(); Made(root, "Lampu_Bola", g, foot + Vector3.up * .83f, 0f); cosyLights.Add((foot + Vector3.up * 1.15f, .75f, false)); }
            int[] rows = (part % 4) switch { 0 => new[] { Tone.White, Tone.CoralPink }, 1 => new[] { Tone.Yellow, Tone.White }, 2 => new[] { Tone.White, Tone.CoralLilac }, _ => new[] { Tone.CoralOrange, Tone.White } };
            var c = new Craft(40 + part); for (int row = 0; row < 2; row++) for (float a = from + 2f + row * .55f; a < to - 1.5f; a += 1.1f) { c.Posy(On(a, 25.1f + row * .45f) - centre, rows[row]); plants++; } Made(root, "Bunga_Alun", c, centre, 0f);
            string[] low = { "Bunga Pink", "Daisy", "Bunga Ungu", "Bunga Kuning", "Tanaman Daun A", "Daisy", "Bunga Pink", "Tanaman Daun B" }; int n = Mathf.RoundToInt((to - from) * .75f);
            for (int k = 0; k < n; k++) { float a = Mathf.Lerp(from + 1f, to - 1f, Mathf.Repeat(k * .618f, 1f)), r = Mathf.Lerp(26f, 28.4f, Mathf.Repeat(k * .381f + .1f, 1f)); Stand(root, Painted(Meadowy(low[(k / 2 + part) % low.Length])), On(a, r) - Vector3.up * .03f, R() * 360f, Vector3.one * (1.05f + .35f * R())); plants++; }
            // Round clipped trees, tall ones only behind the square as the camera sees it.
            for (float a = from + 5f; a < to - 4f; a += 13f)
            {
                bool north = Mathf.Sin(a * Mathf.Deg2Rad) > .25f; int which = Mathf.RoundToInt(a / 13f) % 3; Vector3 at = On(a, 27.4f) - Vector3.up * .05f;
                if (north && which == 0) { var tree = Stand(root, Painted(part % 2 == 0 ? PinkTree() : LimeTree()), at, a * 7f, Vector3.one * .46f, false); tree.name = "Pohon_Alun"; } else { var g = new Craft(60 + (int)a); g.BallTree(which == 1 ? .72f : north ? 1f : .8f); Made(root, "Pohon_Bola", g, at, 0f); }
                var trunk = new GameObject("Batang"); trunk.transform.SetParent(root, false); trunk.transform.position = at + Vector3.up; var stop = trunk.AddComponent<CapsuleCollider>(); stop.radius = .22f; stop.height = 2.4f;
            }
            // Benches stand at the very edge and look at the middle.
            for (float a = from + 7f; a < to - 5f; a += 15f) { var g = new Craft(80 + (int)a); g.CurvedBench(23.55f, 3.2f); var seat = Made(root, "Bangku_Alun", g, centre + D(a) * 23.55f, 90f - a); var box = seat.AddComponent<BoxCollider>(); box.center = new Vector3(0f, .25f, .05f); box.size = new Vector3(2.6f, .5f, .5f); seats++; }
            part++;
        }

        // ---- The fountain ----
        { var line = new List<(Vector3, Vector3)>(); for (int k = 0; k < 32; k++) line.Add((ground + D(k * 11.25f) * 3.75f, D(k * 11.25f))); BrickWall(face, cap, line, .1f, .42f, .2f, true); }
        foreach (float a in new[] { 45f, 135f, 225f, 315f }) BrickPost(face, cap, ground + D(a) * 3.78f, D(a), .1f, .6f, .34f);
        { var c = new Craft(3); c.Fountain(); var go = Made(root, "Air_Mancur", c, centre, 0f); var stop = go.AddComponent<CapsuleCollider>(); stop.radius = 3.95f; stop.height = 10f; stop.center = Vector3.up; }
        FountainWater(root, centre); cosyLights.Add((centre + new Vector3(0f, 1.1f, -2.3f), 1.5f, true)); cosyLights.Add((centre + new Vector3(0f, 2.6f, -.6f), .9f, false)); foreach (float a in new[] { 20f, 160f, 215f, 325f }) cosyLights.Add((centre + D(a) * 2.7f + Vector3.up * .5f, .8f, false));

        // ---- Lamps at the ends of the walks, where they stood before ----
        foreach (float a in new[] { 12f, 168f, 192f, 348f, 82f, 98f, 264f, 276f }) { Vector2 p = Round2(a, a is 82f or 98f or 264f or 276f ? 113f : 110f); var go = StreetLamp(root, "Lampu_Kembar", InWorld(p, SquareFloor), 0f); var c = go.GetComponent<CapsuleCollider>(); c.radius = .18f; c.height = 3f; c.center = Vector3.up * 1.5f; }

        Quiet2(flat.Put("Alun_Pipih", island, flags, false)); Quiet2(small.Put("Alun_Kotak", island, setts, false)); Quiet2(strip.Put("Alun_Tepi", island, strips, false)); Quiet2(dark.Put("Alun_Bintang", island, caps, false));
        face.Put("Alun_Bata", island, bricks, false); cap.Put("Alun_Tutup", island, caps, false);
        log.AppendLine($"alun-alun: {runs.Count} taman di luar lantai, {plants} tanaman, {seats} bangku, {root.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)} segitiga");
    }

    // ---- Water that moves ----

    static void FountainWater(Transform root, Vector3 centre)
    {
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var lift = new List<Vector2>(); var tone = new List<Color>(); var tri = new List<int>();
        int Dot(Vector3 p, Vector2 u, Color c, float up = 0f, float phase = 0f) { at.Add(p); uv.Add(u); lift.Add(new Vector2(up, phase)); tone.Add(c); return at.Count - 1; }
        void Sew(int a, int b, int c, int d) => tri.AddRange(new[] { a, b, c, a, c, d });
        Vector3 D(float a) => new(Mathf.Cos(a), 0f, Mathf.Sin(a));
        // A pool: rings of points; the foam lies where the water falls in and thinly at the rim.
        void Pool(float wide, float high, float fall, int n)
        {
            int rows = 9, first = at.Count; for (int r = 0; r <= rows; r++) { float q = wide * r / rows, foam = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(q - fall) / .42f) * .95f, r == rows ? .4f : 0f); for (int k = 0; k <= n; k++) { Vector3 p = D(k * Mathf.PI * 2f / n) * q; Dot(p + Vector3.up * high, new Vector2(p.x, p.z), new Color(0f, foam, fall / 4f, 1f)); } }
            for (int r = 0; r < rows; r++) for (int k = 0; k < n; k++) { int a = first + r * (n + 1) + k; Sew(a, a + 1, a + n + 2, a + n + 1); }
        }
        // A sheet along a path (distance from the middle, height), from one angle to another; soft at both sides if it is a narrow stream.
        void Sheet(float from, float to, int n, Vector2[] path, float grow, bool soft, float phase = 0f)
        {
            int first = at.Count; float down = 0f; for (int i = 0; i < path.Length; i++)
            {
                if (i > 0) down += (path[i] - path[i - 1]).magnitude; float t = i / (path.Length - 1f), mid = (from + to) * .5f, half = (to - from) * .5f * Mathf.Lerp(1f, grow, t);
                for (int k = 0; k <= n; k++) { float u = k / (float)n, a = mid + (u * 2f - 1f) * half; Dot(D(a) * path[i].x + Vector3.up * path[i].y, new Vector2(a * path[i].x + phase, down), new Color(1f, Mathf.Max(Mathf.InverseLerp(.72f, 1f, t) * .6f, i == 0 ? .3f : 0f), 0f, soft && k is 0 || soft && k == n ? 0f : .92f)); }
            }
            for (int i = 0; i + 1 < path.Length; i++) for (int k = 0; k < n; k++) { int a = first + i * (n + 1) + k; Sew(a, a + 1, a + n + 2, a + n + 1); }
        }
        // A jet: a thin round body that rises and falls; it grows wider and whiter on its way.
        void Jet(Vector3 from, Vector3 to, float high, float wide, float phase)
        {
            const int n = 12, sides = 5; int first = at.Count; float down = 0f; Vector3 last = from; Vector3 P(float t) => Vector3.Lerp(from, to, t) + Vector3.up * high * 4f * t * (1f - t);
            for (int i = 0; i <= n; i++) { float t = i / (float)n; Vector3 p = P(t), way = (P(t + .02f) - P(t - .02f)).normalized, x = Vector3.Cross(way, Vector3.up).normalized, y = Vector3.Cross(x, way); down += (p - last).magnitude; last = p; float r = wide * Mathf.Lerp(.7f, 1.7f, t); for (int k = 0; k <= sides; k++) { float a = k * Mathf.PI * 2f / sides; Dot(p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r, new Vector2(k * .12f + phase, down), new Color(1f, .15f + .5f * t * t, 0f, t > .97f ? .4f : .85f), Mathf.Max(0f, p.y - Mathf.Lerp(from.y, to.y, t)), phase); } }
            for (int i = 0; i < n; i++) for (int k = 0; k < sides; k++) { int a = first + i * (sides + 1) + k; Sew(a, a + 1, a + sides + 2, a + sides + 1); }
        }
        Pool(3.6f, .36f, 2.2f, 48); Pool(1.58f, 1.66f, 1.08f, 32); Pool(.86f, 2.51f, .5f, 24);
        const float turn = Mathf.PI * 2f;
        Vector2[] Fall(float r0, float h0, float r1, float h1) => new[] { new Vector2(r0 - .12f, h0 + .005f), new Vector2(r0, h0), new Vector2(Mathf.Lerp(r0, r1, .45f), Mathf.Lerp(h0, h1, .12f)), new Vector2(Mathf.Lerp(r0, r1, .75f), Mathf.Lerp(h0, h1, .42f)), new Vector2(Mathf.Lerp(r0, r1, .92f), Mathf.Lerp(h0, h1, .74f)), new Vector2(r1, h1) };
        for (int k = 0; k < 8; k++) { float a = (k + .5f) / 8f * turn; Sheet(a - .17f, a + .17f, 4, Fall(1.7f, 1.7f, 2.2f, .37f), .95f, true, k * 3f); } // from the eight lips of the big basin
        Sheet(0f, turn, 40, Fall(.95f, 2.57f, 1.12f, 1.67f), 1f, false);
        for (int k = 0; k < 8; k++) { float a = k / 8f * turn; Jet(D(a) * 3.3f + Vector3.up * .42f, D(a) * 2.0f + Vector3.up * .37f, 1.05f, .04f, k % 2 * Mathf.PI); }
        for (int k = 0; k < 6; k++) { float a = (k + .25f) / 6f * turn; Jet(D(a) * .05f + Vector3.up * 3.0f, D(a) * .52f + Vector3.up * 2.52f, .62f, .032f, 1.2f); }

        string path = Home + "/Air_Mancur_Alun.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, lift); mesh.SetColors(tone); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
        string paint = Home + "/M_Air_Mancur_Alun.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(paint); var shader = Shader.Find("Nature Paradise/Fountain Water"); if (shader == null) throw new System.Exception("shader air mancur tidak ada"); if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, paint); }
        var go = new GameObject("Air", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false); go.transform.position = centre; go.GetComponent<MeshFilter>().sharedMesh = mesh; var r2 = go.GetComponent<MeshRenderer>(); r2.sharedMaterial = m; r2.shadowCastingMode = ShadowCastingMode.Off; r2.receiveShadows = false; GameObjectUtility.SetStaticEditorFlags(go, 0);

        // Soft light on the waterfall beside the square.
        Vector3 fall = InWorld(new Vector2(Pond.x, FallLine), 0f); cosyLights.Add((fall + new Vector3(0f, 2.2f, -4.2f), -1f, true));
        // A little spray where the streams land.
        var spray = new GameObject("Percik"); spray.transform.SetParent(root, false); spray.transform.SetPositionAndRotation(centre + Vector3.up * .42f, Quaternion.Euler(-90f, 0f, 0f)); var ps = spray.AddComponent<ParticleSystem>(); ps.Stop();
        var main = ps.main; main.duration = 2f; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .8f); main.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .9f); main.startSize = new ParticleSystem.MinMaxCurve(.16f, .42f); main.gravityModifier = .12f; main.maxParticles = 48; main.simulationSpace = ParticleSystemSimulationSpace.Local; main.prewarm = true;
        var rate = ps.emission; rate.rateOverTime = 55f; var form = ps.shape; form.shapeType = ParticleSystemShapeType.Donut; form.radius = 2.2f; form.donutRadius = .15f; var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .25f), new GradientAlphaKey(0f, 1f) }); fade.color = g;
        var pr = spray.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = WaterPaint("M_Percik_Alun", 2f); pr.shadowCastingMode = ShadowCastingMode.Off; pr.receiveShadows = false; ps.Play();
    }

    sealed partial class Craft
    {
        /// <summary>Three basins on a stem, with eight shells at the lip of the largest. The wall of the pool is of bricks and stands apart.</summary>
        public void Fountain()
        {
            Round(V(0f, .02f, 0f), Tone.RoofTeal, 32, 3.62f, .02f, .001f, .02f);
            Round(Vector3.zero, Tone.Cream, 16, 1.05f, 0f, 1.05f, .5f, .92f, .6f, .62f, .66f, .46f, .8f, .4f, 1.02f, .5f, 1.18f, .62f, 1.26f);
            Round(Vector3.zero, Tone.Brass, 16, .63f, .655f, .68f, .7f, .62f, .75f, .5f, .76f);
            Round(Vector3.zero, Tone.Cream, 32, .5f, 1.2f, 1.02f, 1.3f, 1.46f, 1.46f, 1.66f, 1.62f, 1.74f, 1.64f, 1.75f, 1.71f, 1.68f, 1.74f, 1.58f, 1.7f, 1.54f, 1.6f); Round(Vector3.zero, Tone.RoofTeal, 24, 1.56f, 1.6f, .2f, 1.6f);
            Round(Vector3.zero, Tone.Cream, 14, .36f, 1.58f, .34f, 1.76f, .22f, 1.86f, .19f, 2.04f, .26f, 2.16f); Round(Vector3.zero, Tone.Brass, 14, .35f, 1.76f, .37f, 1.8f, .33f, 1.84f);
            Round(Vector3.zero, Tone.Cream, 24, .24f, 2.14f, .56f, 2.22f, .82f, 2.36f, .92f, 2.49f, .97f, 2.51f, .97f, 2.57f, .92f, 2.59f, .85f, 2.55f, .82f, 2.47f); Round(Vector3.zero, Tone.RoofTeal, 18, .84f, 2.47f, .1f, 2.47f);
            Round(Vector3.zero, Tone.Cream, 12, .2f, 2.46f, .16f, 2.66f, .1f, 2.74f, .1f, 2.8f, .22f, 2.88f, .27f, 2.98f, .2f, 3.02f, .001f, 2.98f);
            for (int k = 0; k < 8; k++)
            {
                float a = (k + .5f) * Mathf.PI / 4f; Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a)), x = V(-d.z, 0f, d.x), foot = d * 1.7f + V(0f, 1.44f, 0f); const int ribs = 6; // a scallop under every stream
                for (int i = 0; i < ribs; i++) { float p = Mathf.Lerp(-62f, 62f, i / (float)ribs) * Mathf.Deg2Rad, q = Mathf.Lerp(-62f, 62f, (i + 1f) / ribs) * Mathf.Deg2Rad, m = (p + q) * .5f; Vector3 T(float t, float r, float out_) => foot + x * Mathf.Sin(t) * r + V(0f, Mathf.Cos(t) * r, 0f) + d * (.02f + out_); Face(d, Tone.Brass, (foot + d * .02f, .5f), (T(p, .27f, .06f), .3f), (T(m, .3f, .12f), .12f)); Face(d, Tone.Brass, (foot + d * .02f, .5f), (T(m, .3f, .12f), .12f), (T(q, .27f, .06f), .38f)); }
            }
        }
        /// <summary>A bench that bends round the fountain: the front looks to -z, r metres away.</summary>
        public void CurvedBench(float r, float half)
        {
            Vector3 P(float a, float out_, float up) => V(Mathf.Sin(a * Mathf.Deg2Rad) * (r + out_), up, Mathf.Cos(a * Mathf.Deg2Rad) * (r + out_) - r); const int cuts = 5;
            for (int i = 0; i < cuts; i++) { float a = Mathf.Lerp(-half, half, i / (float)cuts), b = Mathf.Lerp(-half, half, (i + 1f) / cuts); for (int k = 0; k < 4; k++) Beam(P(a, -.18f + k * .115f, .385f), P(b, -.18f + k * .115f, .385f), .1f, .035f, Vector3.up, Tone.Plank); for (int k = 0; k < 3; k++) Beam(P(a, .24f + k * .035f, .53f + k * .12f), P(b, .24f + k * .035f, .53f + k * .12f), .1f, .03f, Vector3.back, Tone.Plank); }
            foreach (float a in new[] { -half * .82f, 0f, half * .82f }) { Beam(P(a, -.17f, 0f), P(a, -.17f, .36f), .06f, .05f, Vector3.back, Tone.Navy); Beam(P(a, .2f, 0f), P(a, .23f, .4f), .06f, .05f, Vector3.back, Tone.Navy); Beam(P(a, .26f, .36f), P(a, .345f, .84f), .06f, .04f, Vector3.back, Tone.Navy); Beam(P(a, -.2f, .345f), P(a, .26f, .345f), .06f, .04f, Vector3.right, Tone.Navy); }
            foreach (float a in new[] { -half, half }) { Beam(P(a, -.2f, .58f), P(a, .27f, .58f), .07f, .04f, Vector3.up, Tone.Plank); Beam(P(a, -.17f, .36f), P(a, -.17f, .57f), .045f, .045f, Vector3.back, Tone.Navy); }
        }
        public void FloorLight(Vector3 p) { Round(p, Tone.Brass, 12, .19f, 0f, .19f, .018f, .14f, .024f); Round(p, Tone.Lit, 12, .14f, .022f, .001f, .03f); }
        public void GlobeLamp() { Round(Vector3.zero, Tone.Navy, 10, .15f, 0f, .15f, .05f, .07f, .09f, .06f, .16f, .12f, .19f); Ball(V(0f, .32f, 0f), .16f, Tone.Lit, 10, 1f); Round(V(0f, .45f, 0f), Tone.Navy, 8, .09f, 0f, .06f, .05f, .001f, .1f); }
        /// <summary>A clipped hedge of round heads.</summary>
        public void RoundHedge(List<Vector3> line) { for (int i = 0; i < line.Count; i++) Blob(line[i] + V(0f, .26f, 0f), V(.36f + .04f * R(), .38f + .05f * R(), .36f), i % 3 == 1 ? Tone.Leaf2 : Tone.Leaf, 7); }
        /// <summary>A tree clipped to two balls.</summary>
        public void BallTree(float s = 1f) { Tube(new[] { Vector3.zero, V(0f, 1.7f, 0f) * s }, new[] { .09f * s, .06f * s }, 7, Tone.Brown, .5f, .3f); Blob(V(0f, 1.05f, 0f) * s, V(.62f, .55f, .62f) * s, Tone.Leaf, 11); Blob(V(0f, 1.88f, 0f) * s, V(.42f, .4f, .42f) * s, Tone.Leaf2, 10); for (int k = 0; k < 9; k++) { float a = k * 2.4f, h = -.4f + .1f * k; Ball(V(0f, 1.05f, 0f) * s + V(Mathf.Cos(a) * Mathf.Cos(h), Mathf.Sin(h) * .9f, Mathf.Sin(a) * Mathf.Cos(h)) * .6f * s, .06f * s, Tone.White, 5); } }
    }
}
