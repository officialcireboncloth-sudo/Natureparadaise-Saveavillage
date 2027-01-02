using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The waterfall beside the square. It comes over a mossy edge, breaks on a ledge of boulders and leaves it in three streams of
// different width, each of a dark back and white strands in front. Foam that spreads, drops and thin mist where it lands; ferns
// and hanging vines on both sides.
internal static partial class PulauPrototipe
{
    const float LedgeHigh = 2.35f;

    /// <summary>The boulders under and behind the water. Called while the rocks are made.</summary>
    static void CascadeRocks(System.Action<Vector2, float, float, float> stone)
    {
        stone(new(559.5f, 473.6f), 5f, 1f, FallTop - .12f); stone(new(566.5f, 473.2f), 5f, 1f, FallTop - .16f); stone(new(573f, 473.8f), 5f, 1f, FallTop - .1f);
        stone(new(558.6f, 481.6f), 4.8f, -1.2f, LedgeHigh - .1f); stone(new(566f, 482f), 5f, -1.2f, LedgeHigh); stone(new(573.6f, 481.4f), 4.6f, -1.2f, LedgeHigh - .22f);
        stone(new(560.9f, 480.2f), 2f, -1.2f, LedgeHigh + .42f); stone(new(571.6f, 479.6f), 2.2f, -1.2f, LedgeHigh + .5f); // two that stand out of the water on the ledge
        stone(new(562.3f, 487.6f), 2.3f, -1.2f, 1.25f); stone(new(570.6f, 487.2f), 2f, -1.2f, 1f); stone(new(553.4f, 486.6f), 3f, -1.2f, .8f); stone(new(579.4f, 486.4f), 2.7f, -1.2f, .65f);
        stone(new(551f, 474f), 6f, 1f, 5.9f); stone(new(582f, 473f), 6f, 1f, 5.6f); // shoulders on both sides of the edge
    }

    static void Cascade(Transform island)
    {
        var root = new GameObject("Air Terjun Kolam").transform; root.SetParent(island, false); Vector3 lip = InWorld(new Vector2(Pond.x, FallLine), 0f); root.position = lip; var random = new System.Random(404); float R() => (float)random.NextDouble();
        var at = new List<Vector3>(); var uv = new List<Vector2>(); var lift = new List<Vector2>(); var tone = new List<Color>(); var tri = new List<int>();
        // Local: x to the right, y over the sea, f towards the camera.
        void Sheet(float x0, float x1, (float f, float y)[] path, float spread, float white, float alpha, float ragged, float seed)
        {
            int n = Mathf.Max(4, Mathf.CeilToInt((x1 - x0) / .28f)), first = at.Count, rows = path.Length; float down = 0f, mid = (x0 + x1) * .5f, half = (x1 - x0) * .5f;
            for (int i = 0; i < rows; i++)
            {
                if (i > 0) down += new Vector2(path[i].f - path[i - 1].f, path[i].y - path[i - 1].y).magnitude; float t = i / (rows - 1f);
                for (int k = 0; k <= n; k++)
                {
                    float u = k / (float)n, side = u * 2f - 1f, wave = Mathf.PerlinNoise(u * n * .55f + seed, t * 1.6f + seed) - .5f, edge = Mathf.PerlinNoise(t * 5f + seed * 3f, side > 0f ? 3.1f : 7.7f) - .5f;
                    float x = mid + side * half * Mathf.Lerp(1f, spread, t) + (Mathf.Abs(side) > .9f ? edge * .3f * ragged : 0f), bulge = wave * .34f * Smooth(.02f, .4f, t);
                    // Strands: the front layer is there only in places, more so further down.
                    float there = ragged > .9f ? Mathf.Clamp01(Mathf.PerlinNoise(u * n * .8f + seed * 5f, t * .8f) * 2.3f - .75f + .35f * t) : 1f;
                    float rim = (Mathf.PerlinNoise(x * 1.7f + 40f, 2.5f) - .5f) * .42f * (1f - Smooth(0f, .5f, t)); at.Add(new Vector3(x, path[i].y + rim * .35f, -path[i].f - bulge - rim)); uv.Add(new Vector2(x + seed, down)); lift.Add(default); tone.Add(new Color(1f, Mathf.Clamp01(white + .55f * Smooth(.72f, 1f, t) + (i == 0 ? .1f : 0f)), 0f, k == 0 || k == n ? 0f : alpha * there * (i == 0 ? .75f : 1f)));
                }
            }
            for (int i = 0; i + 1 < rows; i++) for (int k = 0; k < n; k++) { int a = first + i * (n + 1) + k; tri.AddRange(new[] { a, a + 1, a + n + 2, a, a + n + 2, a + n + 1 }); }
        }
        // Out over the edge first, then faster and faster down.
        (float, float)[] Drop(float f0, float y0, float f1, float y1, float run = .35f) { var l = new List<(float, float)> { (f0 - run, y0 + .05f), (f0 - run * .4f, y0 + .045f), (f0, y0) }; for (int i = 1; i <= 8; i++) { float t = i / 8f; l.Add((Mathf.Lerp(f0, f1, 1f - (1f - t) * (1f - t)), Mathf.Lerp(y0, y1, Mathf.Pow(t, 1.55f)))); } return l.ToArray(); }
        float L = LedgeHigh + .1f;
        Sheet(-1.85f, 1.8f, Drop(.25f, FallTop + .06f, .95f, L), 1.08f, .02f, .92f, .6f, 1.3f);
        Sheet(-1.7f, 1.65f, Drop(.36f, FallTop + .08f, 1.12f, L + .02f), 1.05f, .5f, .95f, 1f, 4.1f);
        // The brook that feeds it, wider towards the edge.
        { var brook = new List<(float, float)>(); for (int i = 0; i <= 9; i++) { float f = Mathf.Lerp(-6f, .28f, i / 9f); brook.Add((f, Mathf.Max(High(new Vector2(Pond.x, FallLine + f / Metre)), FallTop) + .09f)); } Sheet(-1.15f, 1.15f, brook.ToArray(), 1.62f, -.5f, .95f, .8f, 7.3f); }
        // Over the ledge: flat, white where the upper fall lands.
        Sheet(-2.1f, 2.05f, new[] { (.62f, L + .1f), (.95f, L + .09f), (1.3f, L + .07f), (1.65f, L + .03f), (1.95f, L - .06f) }, 1.02f, .42f, .85f, .5f, 2.2f);
        // Three streams leave it.
        foreach (var (x0, x1, f, seed) in new[] { (-2.2f, -1.2f, 1.9f, 3.3f), (-.72f, .78f, 2.2f, 5.7f), (1.3f, 1.95f, 1.8f, 8.2f) }) { float y = L - .07f - (seed > 8f ? .12f : 0f); Sheet(x0, x1, Drop(f, y, f + .52f, .03f, .3f), 1.12f, .06f, .92f, .7f, seed); Sheet(x0 + .06f, x1 - .06f, Drop(f + .1f, y + .02f, f + .7f, .03f, .3f), 1.1f, .52f, .95f, 1f, seed + 11f); }
        // Two threads that come down the rocks beside it.
        Sheet(-2.95f, -2.62f, Drop(.7f, 3.9f, 1.5f, .9f, .2f), 1.3f, .3f, .8f, .6f, 6.4f); Sheet(2.5f, 2.78f, Drop(.6f, 3.5f, 1.35f, .7f, .2f), 1.3f, .3f, .8f, .6f, 9.6f);
        GameObject Water_(string name, List<int> order, System.Action<Material> look, int queue)
        {
            string path = $"{Home}/{name}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, lift); mesh.SetColors(tone); mesh.SetTriangles(order, 0); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
            string paint = $"{Home}/M_{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(paint); if (m == null) { m = new Material(Shader.Find("Nature Paradise/Fountain Water")); AssetDatabase.CreateAsset(m, paint); } look(m); m.renderQueue = queue; EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root, false); go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = m; Quiet(go); GameObjectUtility.SetStaticEditorFlags(go, 0); return go;
        }
        Water_("Tirai_Kolam", tri, m => { m.SetColor("_Shallow", new Color(.40f, .78f, .86f, .9f)); m.SetColor("_Foam", new Color(.97f, 1f, 1f, 1f)); m.SetFloat("_Speed", 1.9f); m.SetFloat("_Pulse", 0f); }, 2982);

        // Foam: rings and white water that spread from the three places; nothing but the white is seen.
        at = new(); uv = new(); lift = new(); tone = new(); tri = new();
        foreach (var (x, f, wide, deep) in new[] { (-1.6f, 2.75f, 2.3f, 1.7f), (.1f, 2.9f, 2.7f, 2f), (1.6f, 2.7f, 2.1f, 1.6f) })
        {
            int first = at.Count; const int n = 28, rows = 7; for (int r = 0; r <= rows; r++) for (int k = 0; k <= n; k++) { float a = k * Mathf.PI * 2f / n, q = r / (float)rows; Vector2 d = new(Mathf.Cos(a) * q, Mathf.Sin(a) * q); at.Add(new Vector3(x + d.x * wide, .055f + .004f * (x + 2f), -f + d.y * deep)); uv.Add(d * wide + new Vector2(0f, 0f)); lift.Add(default); tone.Add(new Color(0f, Mathf.Clamp01(1.25f - q * 1.7f), 0f, 1f - Smooth(.35f, .92f, q))); }
            for (int r = 0; r < rows; r++) for (int k = 0; k < n; k++) { int a = first + r * (n + 1) + k; tri.AddRange(new[] { a, a + 1, a + n + 2, a, a + n + 2, a + n + 1 }); }
        }
        Water_("Buih_Kolam", tri, m => { m.SetColor("_Deep", new Color(.9f, 1f, 1f, 0f)); m.SetColor("_Shallow", new Color(.9f, 1f, 1f, .12f)); m.SetColor("_Foam", Color.white); m.SetFloat("_Pulse", 0f); }, 2981);

        Mist("Percik_Kolam", new Vector3(0f, .1f, -2.85f), new Vector3(4.2f, .3f, .1f), 46f, 40, .4f, .75f, 1f, 1.9f, .06f, .17f, .55f, 1f); Mist("Percik_Undak", new Vector3(0f, L + .1f, -1.15f), new Vector3(3.4f, .2f, .1f), 24f, 20, .35f, .6f, .6f, 1.2f, .06f, .15f, .5f, .9f); Mist("Kabut_Kolam", new Vector3(0f, .35f, -3f), new Vector3(4.6f, .8f, .2f), 7f, 26, 2.2f, 3.6f, .12f, .32f, .9f, 1.9f, -.01f, .42f);
        void Mist(string name, Vector3 where, Vector3 box, float rate, int most, float life0, float life1, float speed0, float speed1, float size0, float size1, float gravity, float strong)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = where; go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); var ps = go.AddComponent<ParticleSystem>(); ps.Stop(); var main = ps.main; main.duration = 3f; main.loop = true; main.prewarm = true; main.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1); main.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1); main.startSize = new ParticleSystem.MinMaxCurve(size0, size1); main.gravityModifier = gravity; main.maxParticles = most; main.startColor = new Color(1f, 1f, 1f, strong);
            var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(box.x, box.y, box.z); s.randomDirectionAmount = .22f; var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) }); c.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = WaterPaint("M_Percik_Alun", 2f); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; ps.Play();
        }

        // Green: vines on the rocks, ferns at the water, bushes that hide the bare slope to the right.
        if (homePaint == null) HomePaint(); var green = new Craft(77);
        foreach (var (x, y, f, len) in new[] { (-2.25f, 5.55f, .5f, 1.9f), (-2.6f, 5.7f, .55f, 1.3f), (-3.05f, 5.7f, .6f, 2.2f), (-3.5f, 5.5f, .5f, 1.1f), (2.3f, 5.35f, .5f, 1.6f), (2.7f, 5.4f, .6f, 2.3f), (3.15f, 5.4f, .6f, 1.2f), (3.6f, 5.2f, .5f, 1.8f) }) for (int k = 0; k < 3; k++) green.Vine(new Vector3(x + (R() - .5f) * .5f, y - .12f * k, -f - .05f * k), len * (.55f + .6f * R()));
        // Not through Made: Lighter starts its file of pieces anew after this.
        var vines = new GameObject("Sulur_Kolam", typeof(MeshFilter), typeof(MeshRenderer)); vines.transform.SetParent(root, false); vines.GetComponent<MeshFilter>().sharedMesh = Stored("Sulur_Kolam", green); vines.GetComponent<MeshRenderer>().sharedMaterial = homePaint;
        var banks = new List<Vector2>();
        void Plant(string name, Vector2 p, float high, float size) => Stand(root, Meadowy(name), InWorld(p, high), R() * 360f, Vector3.one * size);
        foreach (var (name, x, y, size) in new[] { ("Tanaman Daun A", 552f, 468f, 1.5f), ("Tanaman Daun B", 548f, 472f, 1.4f), ("Bunga Pink", 551f, 465f, 1.4f), ("Tanaman Daun A", 580.5f, 467f, 1.5f), ("Bunga Ungu", 583f, 465f, 1.4f), ("Tanaman Daun B", 586f, 470f, 1.4f), ("Semak Hijau 2", 545f, 464f, .9f), ("Semak Limau 2", 589f, 463f, .9f) }) { var p = new Vector2(x, y); Plant(name, p, High(p) - .04f, size); }
        // The bare banks left and right of the pool's back.
        for (int i = 0; i < 260; i++) { float a = (190f + R() * 160f) * Mathf.Deg2Rad; Vector2 p = Pond + new Vector2(Mathf.Cos(a) * (PondSize.x + 3f + R() * 6f), Mathf.Sin(a) * (PondSize.y + 3f + R() * 6f)); if (Mathf.Abs(p.x - Pond.x) < 17f || DeckAway(p) < 3f || PondOut(p) < 1.5f || High(p) < .15f || Walkway(p, 2f) || banks.Any(o => (o - p).sqrMagnitude < 12f)) continue; banks.Add(p); Plant(new[] { "Tanaman Daun A", "Tanaman Daun B", "Tanaman Daun A", "Bunga Ungu" }[banks.Count % 4], p, High(p) - .04f, 1.1f + .5f * R()); }
        var bushes = new List<Vector2>(); string[] kinds = { "Semak Hijau 2", "Semak Limau 2", "Semak Hijau 2" };
        for (int i = 0; i < 700 && bushes.Count < 12; i++)
        {
            Vector2 p = new(584f + R() * 40f, 450f + R() * 56f); float fall = new Vector2(High(p + Vector2.right * 2f) - High(p - Vector2.right * 2f), High(p + Vector2.up * 2f) - High(p - Vector2.up * 2f)).magnitude / (4f * Metre);
            if (fall < .65f || Walkway(p, 4f) || DeckAway(p) < 6f || PondOut(p) < 5f || (p - Square).magnitude < SquareRadius + 7f || bushes.Any(b => (b - p).sqrMagnitude < 7.5f * 7.5f)) continue; bushes.Add(p); Plant(kinds[bushes.Count % 3], p, High(p) - .3f, .8f + .35f * R()); foreach (int s in new[] { -1, 1 }) { Vector2 q = p + new Vector2(s * 4f, 2f + R() * 2f); if (!Walkway(q, 3f) && DeckAway(q) > 4f) Plant(s < 0 ? "Tanaman Daun A" : "Bunga Kuning", q, High(q) - .05f, 1.2f + .4f * R()); }
        }
    }

    sealed partial class Craft
    {
        /// <summary>A strand that hangs down, with leaves in pairs.</summary>
        public void Vine(Vector3 top, float len) { int n = Mathf.CeilToInt(len / .16f); float lean = (R() - .5f) * .3f, turn = R() * 6f; Vector3 P(float t) => top + V(Mathf.Sin(t * 5f + turn) * .05f + lean * t, -len * t, -.16f * Mathf.Sin(Mathf.Min(1f, t * 2.4f) * Mathf.PI * .5f)); for (int i = 0; i < 4; i++) Beam(P(i / 4f), P((i + 1) / 4f), .03f, .03f, Vector3.back, Tone.Leaf, .7f); for (int i = 0; i < n; i++) { float t = (i + .4f) / n; foreach (int s in new[] { -1, 1 }) { Vector3 p = P(t) + V(s * .06f, 0f, -.02f), side = V(s * (.17f + .09f * R()), -.1f - .1f * R(), -.05f), w = V(.03f, .09f, -.02f); float v = .15f + .4f * R(); Face(Vector3.back + Vector3.up * .3f, (i + s) % 3 == 0 ? Tone.Leaf2 : Tone.Leaf, (p, v + .15f), (p + side * .5f + w, v), (p + side, v), (p + side * .5f - w, v + .1f)); } if (i % 5 == 3) Ball(P(t) + V(.05f, 0f, -.06f), .05f, Tone.White, 5); } }
    }
}
