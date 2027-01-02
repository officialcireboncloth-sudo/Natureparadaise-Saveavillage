using System.Collections.Generic;
using UnityEngine;

// The hens' yard: a square run against the coop, close posts with a board at the foot, wire between them, a gate that closes by itself,
// scratched earth, a trough, water and a perch.
internal static partial class PulauPrototipe
{
    static void HenYard()
    {
        Vector2 door = new(1150f, 572f); Vector3 o = InWorld(door, High(door)); var root = new GameObject("Kandang Ayam (halaman)").transform; root.SetParent(life, false); root.position = o;
        Vector3 On(float x, float z) { Vector2 p = door + new Vector2(x, -z) / Metre; return new Vector3(x, High(p) - High(door), z); }
        const float West = -4.75f, East = 3.05f, South = -6.2f, Half = .72f;
        var c = new Craft(572); var runs = new List<Vector3[]> { new[] { On(West, .55f), On(West, South), On(-Half, South) }, new[] { On(Half, South), On(East, South), On(East, .35f), On(2.6f, .35f) } };
        foreach (var run in runs)
            for (int i = 0; i + 1 < run.Length; i++)
            {
                Vector3 a = run[i], b = run[i + 1]; int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 1.25f)); Vector3 Q(int k) { Vector3 q = Vector3.Lerp(a, b, k / (float)n); return On(q.x, q.z); }
                for (int k = 0; k < n; k++) { c.HenPanel(Q(k), Q(k + 1)); if (k > 0 || i == 0) c.HenPost(Q(k), 1.3f); } if (i + 2 < run.Length) c.HenPost(b, 1.42f, .15f); else c.HenPost(b, 1.3f);
                var stop = new GameObject("Batas Kandang").AddComponent<BoxCollider>(); stop.transform.SetParent(root, false); stop.transform.localPosition = (a + b) * .5f + Vector3.up * .8f; stop.transform.localRotation = Quaternion.LookRotation(Vector3.Scale(b - a, new Vector3(1f, 0f, 1f))); stop.size = new Vector3(.18f, 2f, Vector3.Distance(a, b) + .1f);
            }
        // Taller posts with a beam over the gate.
        foreach (int s in new[] { -1, 1 }) { Vector3 p = On(s * Half, South); c.Beam(p - Vector3.up * .3f, p + Vector3.up * 2.05f, .16f, .16f, Vector3.back, Tone.Timber, .3f); c.Beam(p + new Vector3(0f, 1.55f, 0f), p + new Vector3(-s * .36f, 1.98f, 0f), .08f, .08f, Vector3.back, Tone.Dark); }
        c.Beam(On(-Half - .28f, South) + Vector3.up * 2.08f, On(Half + .28f, South) + Vector3.up * 2.08f, .15f, .2f, Vector3.back, Tone.Timber, .26f); c.Box(On(0f, South) + new Vector3(0f, 1.82f, -.06f), Vector3.right * .34f, Vector3.up * .15f, Vector3.forward * .025f, Tone.Plank, .25f); c.Ball(On(0f, South) + new Vector3(-.02f, 1.81f, -.1f), .085f, Tone.Cream, 9, 1.2f);
        // Inside: a long trough with corn, a water bell, a perch and a plank up to the sill.
        { Vector3 p = On(-3.1f, -1.6f); foreach (int s in new[] { -1, 1 }) { c.Beam(p + new Vector3(-.7f, .2f, s * .13f), p + new Vector3(.7f, .2f, s * .13f), .2f, .04f, Vector3.forward * s, Tone.Plank); c.Box(p + new Vector3(s * .7f, .16f, 0f), Vector3.right * .03f, Vector3.up * .17f, Vector3.forward * .18f, Tone.Dark); } c.Box(p + Vector3.up * .17f, Vector3.right * .67f, Vector3.up * .05f, Vector3.forward * .11f, Tone.Mustard, .28f); for (int k = 0; k < 16; k++) c.Ball(p + new Vector3(-.6f + k * .08f, .23f, .16f * (c.R() - .5f)), .035f, k % 3 == 0 ? Tone.RoofStraw : Tone.Yellow, 5); }
        { Vector3 p = On(1.9f, -3.9f); c.Round(p, Tone.CoralRed, 14, .33f, 0f, .36f, .09f, .32f, .1f, .3f, .05f); c.Round(p, Tone.Blue, 14, .3f, .065f, .001f, .066f); c.Round(p, Tone.Cream, 14, .21f, .05f, .21f, .34f, .17f, .44f, .07f, .5f, .001f, .51f); c.Ball(p + Vector3.up * .54f, .05f, Tone.CoralRed, 7, 1f); }
        { Vector3 p = On(1.2f, -1.5f); foreach (int s in new[] { -1, 1 }) foreach (int q in new[] { -1, 1 }) c.Beam(p + new Vector3(s * .75f, -.05f, q * .32f), p + new Vector3(s * .75f, .82f, -q * .05f), .08f, .06f, Vector3.right * s, Tone.Dark); c.Beam(p + new Vector3(-.98f, .72f, 0f), p + new Vector3(.98f, .72f, 0f), .09f, .09f, Vector3.back, Tone.Timber, .2f); c.Beam(p + new Vector3(-.86f, .4f, -.19f), p + new Vector3(.86f, .4f, -.19f), .07f, .07f, Vector3.back, Tone.Timber, .2f); }
        for (int k = 0; k < 46; k++) { Vector3 p = On(Mathf.Lerp(West + .4f, East - .4f, c.R()), Mathf.Lerp(South + .4f, -.5f, c.R())); float a = c.R() * 180f; Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.right * (.1f + .12f * c.R()); c.Beam(p - d + Vector3.up * .02f, p + d + Vector3.up * .03f, .028f, .015f, Vector3.up, Tone.RoofStraw, .15f); } // straw
        Made(root, "Pagar Ayam", c, o, 0f);
        // The gate.
        var gate = new GameObject("Pintu Kandang").transform; gate.SetParent(root, false); gate.localPosition = On(0f, South); var leaf = new GameObject("Daun Pintu").transform; leaf.SetParent(gate, false); leaf.localPosition = new Vector3(-Half + .09f, 0f, 0f); float wide = Half * 2f - .2f;
        var g = new Craft(573); foreach (float x in new[] { .05f, wide - .05f }) g.Beam(new Vector3(x, .08f, 0f), new Vector3(x, 1.24f, 0f), .1f, .06f, Vector3.back, Tone.Plank); foreach (float y in new[] { .14f, .68f, 1.18f }) g.Beam(new Vector3(0f, y, -.02f), new Vector3(wide, y, -.02f), .1f, .05f, Vector3.back, Tone.Plank); g.Beam(new Vector3(.06f, .16f, -.045f), new Vector3(wide - .06f, 1.16f, -.045f), .09f, .035f, Vector3.back, Tone.Timber);
        g.HenWire(new Vector3(.08f, .16f, .02f), new Vector3(wide - .08f, .16f, .02f), 1f); foreach (float y in new[] { .3f, 1.04f }) g.Box(new Vector3(.1f, y, -.06f), Vector3.right * .13f, Vector3.up * .025f, Vector3.forward * .012f, Tone.Iron); g.Ball(new Vector3(wide - .08f, .74f, -.09f), .045f, Tone.Brass, 7, 1f); Made(leaf, "Pintu Ayam", g, leaf.position, 0f);
        var shut = new GameObject("Batas Pintu").AddComponent<BoxCollider>(); shut.transform.SetParent(gate, false); shut.transform.localPosition = Vector3.up * .8f; shut.size = new Vector3(Half * 2f - .1f, 2f, .16f); var swing = gate.gameObject.AddComponent<YardGate>(); swing.leaf = leaf; swing.stop = shut;
    }

    sealed partial class Craft
    {
        public void HenPost(Vector3 p, float tall, float wide = .12f) { tall += .08f * (R() - .5f); Vector3 lean = new((R() - .5f) * .05f, 0f, (R() - .5f) * .05f); Beam(p - Vector3.up * .3f, p + Vector3.up * tall + lean, wide, wide, Vector3.back, Tone.Timber, .3f); Box(p + Vector3.up * (tall + .02f) + lean, Vector3.right * wide * .62f, Vector3.up * .025f, Vector3.forward * wide * .62f, Tone.Dark, .2f); }
        /// <summary>One bay: a board at the foot, a rail on top and in the middle, wire over both.</summary>
        public void HenPanel(Vector3 a, Vector3 b)
        {
            Vector3 out_ = Vector3.Cross(Vector3.up, b - a).normalized; if (out_.z > .1f) out_ = -out_;
            for (int k = 0; k < 2; k++) Beam(a + Vector3.up * (.1f + k * .17f), b + Vector3.up * (.1f + k * .17f + .015f * (R() - .5f)), .16f, .035f, out_, k == 0 ? Tone.Brown : Tone.Plank, .3f);
            Beam(a + Vector3.up * 1.17f, b + Vector3.up * (1.17f + .03f * (R() - .5f)), .09f, .07f, out_, Tone.Timber, .24f); HenWire(a + Vector3.up * .34f + out_ * .015f, b + Vector3.up * .34f + out_ * .015f, .8f);
        }
        /// <summary>Wire in diamonds, from both sides.</summary>
        public void HenWire(Vector3 a, Vector3 b, float tall)
        {
            Vector3 way = b - a, n = Vector3.Cross(Vector3.up, way).normalized; float len = way.magnitude, step = .17f; way /= len;
            foreach (int s in new[] { -1, 1 })
                for (float x = -tall; x < len; x += step)
                {
                    // A strip from the lower edge up at 45 degrees, cut off at both posts.
                    float x0 = s > 0 ? x : x + tall, x1 = s > 0 ? x + tall : x, y0 = 0f, y1 = tall; void Cut(ref float p, ref float q, float other, float r) { float k = Mathf.Clamp(p, 0f, len); if (k != p) { q = Mathf.Lerp(q, r, (k - p) / (other - p)); p = k; } }
                    float o0 = x0, o1 = x1; if (Mathf.Max(x0, x1) <= 0f || Mathf.Min(x0, x1) >= len) continue; Cut(ref x0, ref y0, o1, tall); Cut(ref x1, ref y1, o0, 0f); if (y1 - y0 < .03f) continue;
                    Vector3 p0 = a + way * x0 + Vector3.up * y0, p1 = a + way * x1 + Vector3.up * y1, w = Vector3.Cross(p1 - p0, n).normalized * .009f; foreach (int f in new[] { -1, 1 }) Face(n * f, Tone.Stone, (p0 - w, .35f), (p0 + w, .35f), (p1 + w, .2f), (p1 - w, .2f));
                }
        }
    }
}
