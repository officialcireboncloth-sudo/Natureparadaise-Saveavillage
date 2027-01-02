using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// How the stone quay looks: the same warm flags, setts and sand-coloured bricks as the square, with a compass in the floor,
// a bed of flowers along the back and globe lamps on the posts. The pier itself and its planks: QuayPlace.
internal static partial class PulauPrototipe
{
    static void QuayLook(Transform island, StringBuilder log)
    {
        var root = new GameObject("Dermaga Batu").transform; root.SetParent(island, false); if (homePaint == null) HomePaint(); if (flags == null) throw new System.Exception("bahan batu belum ada");
        var random = new System.Random(515); float R() => (float)random.NextDouble();
        Vector3 a = InWorld(new Vector2(Quay.xMin, Quay.yMin), QuayHigh), b = InWorld(new Vector2(Quay.xMax, Quay.yMax), QuayHigh); float west = a.x, east = b.x, north = a.z, south = b.z, floor = a.y;
        float gapA = InWorld(new Vector2(Pier.xMin, 0f), 0f).x - .2f, gapB = InWorld(new Vector2(Pier.xMax, 0f), 0f).x + .2f, line = south + .16f;
        var flat = new Shape(); var small = new Shape(); var strip = new Shape(); var dark = new Shape(); var face = new Shape(); var cap = new Shape(); var none = new Shape();
        Vector3 P(float x, float z, float y = 0f) => new(x, floor + y, z);

        // ---- The floor: flags in a frame of setts ----
        void Field(Shape s, float x0, float x1, float z0, float z1, float up, bool plain) => Flat(s, P(x0, z0), P(x1, z0), P(x1, z1), P(x0, z1), up, plain, 0f, x1 - x0, 0f, z1 - z0);
        const float band = .85f, edge = .12f; float X0 = west + band, X1 = east - band, Z0 = south + band, Z1 = north - band;
        Field(small, west, east, south, Z0, .005f, false); Field(small, west, east, Z1, north, .005f, false); Field(small, west, X0, Z0, Z1, .005f, false); Field(small, X1, east, Z0, Z1, .005f, false);
        Field(strip, X0, X1, Z0, Z0 + edge, .012f, true); Field(strip, X0, X1, Z1 - edge, Z1, .012f, true); Field(strip, X0, X0 + edge, Z0, Z1, .012f, true); Field(strip, X1 - edge, X1, Z0, Z1, .012f, true); Field(flat, X0, X1, Z0, Z1, .008f, true);
        // The compass.
        Vector3 rose = P(Mathf.Lerp(west, gapA, .5f), Mathf.Lerp(south, north, .5f)); Vector3 D(float t) => new(Mathf.Cos(t * Mathf.Deg2Rad), 0f, Mathf.Sin(t * Mathf.Deg2Rad));
        void Ring(Shape s, float r0, float r1, float up, bool plain) { const int n = 40; float round = Mathf.Max(1f, Mathf.Round(Mathf.PI * (r0 + r1) / 2.4f)) * 2.4f; for (int k = 0; k < n; k++) { Vector3 u = D(k * 360f / n), v = D((k + 1) * 360f / n); Flat(s, rose + u * r0, rose + u * r1, rose + v * r1, rose + v * r0, up, plain, r0, r1, round * k / n, round * (k + 1) / n); } }
        Ring(strip, 2.35f, 2.47f, .02f, true); Ring(small, 1.75f, 2.35f, .016f, false); Ring(strip, 1.65f, 1.75f, .02f, true);
        for (int k = 0; k < 8; k++) { float t = k * 45f, tip = k % 2 == 0 ? 2.2f : 1.45f; foreach (int s in new[] { -1, 1 }) { Vector3 side = rose + D(t + s * 22.5f) * .5f; Flat(s < 0 ? strip : dark, rose + D(t) * tip, rose, side, side, .026f, true); } }

        // ---- Walls: to the sea, to the beach, and holding the bank behind ----
        List<(Vector3, Vector3)> Along(Vector3 from, Vector3 to, Vector3 n, System.Func<Vector3, float> up = null) { int m = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude / .8f)); return Enumerable.Range(0, m + 1).Select(i => { Vector3 p = Vector3.Lerp(from, to, i / (float)m); if (up != null) p.y += up(p); return (p, n); }).ToList(); }
        BrickWall(face, cap, Along(P(west, line), P(gapA, line), Vector3.back), 2.75f, .42f, .2f); BrickWall(face, cap, Along(P(gapB, line), P(east, line), Vector3.back), 2.75f, .42f, .2f); BrickWall(face, none, Along(P(gapA, line), P(gapB, line), Vector3.back), 2.75f, -.03f, .2f);
        BrickWall(face, cap, Along(P(east - .16f, north), P(east - .16f, line), Vector3.right), 2.2f, .42f, .2f);
        // As high as the ground behind, and a hand more. Its good side is the one towards the quay.
        float Behind(Vector3 p, Vector2 off) { var q = new Vector2((p.x - west) / Metre + Quay.xMin, Quay.yMin - (p.z - north) / Metre); float h = -9f; for (int i = 3; i <= 9; i += 3) h = Mathf.Max(h, High(q + off * i)); return Mathf.Clamp(h - QuayHigh, 0f, 2.6f); }
        BrickWall(face, cap, Along(P(west + .16f, north), P(west + .16f, line), Vector3.right, p => Behind(p, Vector2.left) * Smooth(.1f, 2.6f, p.z - line)), .6f, .4f, .2f); BrickWall(face, none, Along(P(west + .16f, north), P(west + .16f, line), Vector3.left), 2.75f, .2f, .2f);
        // Where the road comes in, the back stays open.
        var open = Enumerable.Range(0, 95).Select(i => Quay.xMin + i).Where(x => roads[new Vector2(x, Quay.yMin - 4f)] < RoadWidth * .5f + 1.5f).ToList(); float inA = open.Count > 0 ? west + (open.Min() - Quay.xMin) * Metre : 999f, inB = open.Count > 0 ? west + (open.Max() - Quay.xMin) * Metre : 999f;
        var backs = open.Count == 0 ? new[] { (west, east) } : new[] { (west, inA), (inB, east) }; int plants = 0; var posts = new List<Vector3>();
        var garden = new Craft(31); var beds = new Craft(32);
        foreach (var (from, to) in backs)
        {
            if (to - from < 1.2f) continue; BrickWall(face, cap, Along(P(from, north - .05f), P(to, north - .05f), Vector3.back, p => Behind(p, Vector2.down)), .5f, .36f, .2f);
            foreach (float x in new[] { from, to }) if (Mathf.Abs(x - west) > .5f && Mathf.Abs(x - east) > .5f) posts.Add(P(x, north - .1f, Behind(P(x, north), Vector2.down)));
            // The bed: a kerb, earth, two rows of flowers, round trees between them.
            float z0 = north - .28f, z1 = north - 1.1f, x0 = from + .35f, x1 = to - .35f; if (x1 - x0 < 1f) continue; Field(strip, x0, x1, z1 - .1f, z1 + .06f, .1f, true); Flat(strip, P(x0, z1 - .1f), P(x1, z1 - .1f), P(x1, z1 - .1f, .1f), P(x0, z1 - .1f, .1f), 0f, true); beds.Face(Vector3.up, Tone.Brown, (P(x0, z1, .06f) - a, .7f), (P(x1, z1, .06f) - a, .7f), (P(x1, z0, .06f) - a, .7f), (P(x0, z0, .06f) - a, .7f));
            int[] tones = { Tone.White, Tone.CoralPink, Tone.Yellow, Tone.White, Tone.CoralLilac }; int k = 0;
            for (float x = x0 + .25f; x < x1 - .15f; x += .42f, k++) { garden.Posy(P(x, z1 + .2f, .06f) - a, tones[k / 4 % tones.Length]); if (k % 7 != 3) garden.Posy(P(x + .2f, z1 + .5f, .06f) - a, tones[(k / 4 + 1) % tones.Length]); plants += 2; }
            for (float x = x0 + 1.5f; x < x1 - .8f; x += 2.94f) { var g = new Craft(70 + (int)x); g.BallTree(.62f); Made(root, "Pohon_Bola", g, P(x, z1 + .5f, .05f), 0f); }
        }
        Made(root, "Bunga_Dermaga", garden, a, 0f); Made(root, "Tanah_Dermaga", beds, a, 0f);
        posts.AddRange(new[] { P(gapA, line), P(gapB, line), P(west + .16f, line), P(east - .16f, line), P(east - .16f, north - .05f) });
        foreach (Vector3 p in posts) { BrickPost(face, cap, p, Vector3.back, p.y > floor + .1f || p.z > south + 1f ? .8f : 2.75f, .66f, .27f); if (Mathf.Abs(p.x - west) < .5f) continue; var g = new Craft(9); g.GlobeLamp(); Made(root, "Lampu_Bola", g, p + Vector3.up * .87f, 0f); cosyLights.Add((p + Vector3.up * 1.19f, .7f, false)); }
        // Urns beside the two benches.
        int tone = 0; foreach (float x in new[] { 903.5f, 919f, 934.5f, 950f }) { var g = new Craft(50 + tone); g.Urn(Vector3.zero, .92f, tone++ % 2 == 0 ? Tone.CoralPink : Tone.White); var go = Made(root, "Guci_Dermaga", g, InWorld(new Vector2(x, 1006.5f), QuayHigh), 0f); var stop = go.AddComponent<CapsuleCollider>(); stop.radius = .28f; stop.height = 1.2f; stop.center = Vector3.up * .4f; }

        Quiet2(flat.Put("Dermaga_Pipih", island, flags, false)); Quiet2(small.Put("Dermaga_Kotak", island, setts, false)); Quiet2(strip.Put("Dermaga_Tepi", island, strips, false)); Quiet2(dark.Put("Dermaga_Bintang", island, caps, false)); face.Put("Dermaga_Bata", island, bricks, true); cap.Put("Dermaga_Tutup", island, caps, true);
        log.AppendLine($"dermaga batu: jalan masuk {(open.Count > 0 ? (inB - inA).ToString("0.0") : "-")} m, {plants} bunga, {posts.Count} tiang");
    }
}
