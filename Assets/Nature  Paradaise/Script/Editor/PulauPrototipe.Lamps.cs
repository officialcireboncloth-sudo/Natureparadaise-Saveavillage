using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The street lamps of the island, one kind for each part of it: wrought iron like a young fern with bell flowers of glass in
// the village, a large one with three lights on the square, and a white and navy post with a brass lantern by the sea.
internal static partial class PulauPrototipe
{
    static readonly Dictionary<string, Mesh> lampMeshes = new(); static readonly List<Vector2> villageLamps = new();

    /// <summary>Where the glass is, for the light at night.</summary>
    static Vector3[] LampGlass(string kind) => kind == "Lampu_Kembar" ? new[] { new Vector3(-.78f, 2.52f, 0f), new Vector3(.78f, 2.52f, 0f), new Vector3(0f, 3.5f, 0f) } : kind == "Lampu_Laut" ? new[] { new Vector3(.62f, 2.22f, 0f) } : new[] { new Vector3(.72f, 2.24f, 0f) };

    static GameObject StreetLamp(Transform parent, string kind, Vector3 at, float turn)
    {
        if (homePaint == null) HomePaint();
        if (!lampMeshes.TryGetValue(kind, out var mesh) || mesh == null) { var c = new Craft(kind.Length); if (kind == "Lampu_Kembar") c.SquareLamp(); else if (kind == "Lampu_Laut") c.SeaLamp(); else c.FernLamp(kind.EndsWith("Bunga")); lampMeshes[kind] = mesh = c.Keep(kind); }
        var go = new GameObject(kind, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f)); go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = homePaint;
        var b = go.AddComponent<CapsuleCollider>(); b.radius = kind == "Lampu_Kembar" ? .34f : .2f; b.height = 3f; b.center = Vector3.up * 1.5f; return go;
    }

    sealed partial class Craft
    {
        static Vector3[] Smooth3(params Vector3[] p) { var made = new List<Vector3>(); for (int i = 0; i + 1 < p.Length; i++) for (int k = 0; k < 4; k++) { Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)]; float t = k / 4f; made.Add(.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t)); } made.Add(p[^1]); return made.ToArray(); }
        void Iron(Vector3[] line, float from, float to, int tone) { int n = line.Length; Tube(line, Enumerable.Range(0, n).Select(i => Mathf.Lerp(from, to, i / (n - 1f))).ToArray(), 7, tone, .5f, .14f); }
        /// <summary>The curled tip of a young fern: s = to which side it rolls.</summary>
        void Curl(Vector3 start, float s, float size, float thick, int tone) { var l = new List<Vector3>(); for (int k = 0; k <= 16; k++) { float t = k / 16f, a = Mathf.Lerp(0f, 3.3f * Mathf.PI, t), r = size * Mathf.Lerp(1f, .16f, t); l.Add(start + new Vector3(s * (size - Mathf.Cos(a) * r), Mathf.Sin(a) * r, 0f)); } Iron(l.ToArray(), thick, thick * .5f, tone); Ball(l[^1], thick * 1.15f, tone, 7, 1f); }
        /// <summary>A leaf of beaten iron that bends outwards.</summary>
        void IronLeaf(Vector3 foot, Vector3 out_, float size, int tone) { Vector3 x = Vector3.Cross(Vector3.up, out_).normalized; float[] w = { .05f, .2f, .17f, .001f }; Vector3[] mid = { foot, foot + out_ * .3f * size + Vector3.up * .42f * size, foot + out_ * .72f * size + Vector3.up * .74f * size, foot + out_ * 1.15f * size + Vector3.up * .72f * size }; for (int s = -1; s <= 1; s += 2) { Vector3[] rim = mid.Select((p, i) => p + x * (s * w[i] * size) - out_ * (.05f * size) + Vector3.up * .03f * size).ToArray(); Band(mid, rim, tone, .34f, .1f, _ => out_ + Vector3.up * .4f - x * s * .2f); Band(mid, rim, tone, .7f, .5f, _ => -out_ - Vector3.up * .4f); } }
        /// <summary>A flower of glass that hangs from p: brass calyx, bell with a waved rim, the bulb inside.</summary>
        void Bell(Vector3 p, float s)
        {
            Tube(new[] { p + Vector3.up * .02f, p - Vector3.up * .1f * s }, new[] { .02f * s, .02f * s }, 6, Tone.Brass, .4f, .2f); Round(p - Vector3.up * .2f * s, Tone.Brass, 12, .15f * s, 0f, .13f * s, .05f * s, .06f * s, .1f * s, .02f * s, .13f * s);
            float[] r = { .1f, .165f, .2f, .22f, .3f }, y = { -.17f, -.25f, -.38f, -.5f, -.62f }, v = { .3f, .12f, .05f, .05f, .2f }; const int n = 20; Vector3[] Ring(int k, float in_) => Enumerable.Range(0, n + 1).Select(i => { float a = i * Mathf.PI * 2f / n, wave = k == 4 ? 1f + .1f * Mathf.Cos(a * 5f) : k == 3 ? 1f + .03f * Mathf.Cos(a * 5f) : 1f; return p + new Vector3(Mathf.Cos(a) * (r[k] - in_) * wave * s, (y[k] + (k == 4 ? -.035f * Mathf.Cos(a * 5f) : 0f)) * s, Mathf.Sin(a) * (r[k] - in_) * wave * s); }).ToArray();
            for (int k = 0; k < 4; k++) { var a = Ring(k, 0f); var b = Ring(k + 1, 0f); Band(a, b, Tone.Lit, v[k], v[k + 1], i => (a[i] + b[i]) * .5f - (p + Vector3.up * (y[k] + .1f) * s)); var c = Ring(k, .012f); var d = Ring(k + 1, .012f); Band(c, d, Tone.Lit, .35f, .5f, i => p + Vector3.up * (y[k] - .1f) * s - (c[i] + d[i]) * .5f); }
            for (int i = 0; i < 5; i++) { float a = (i + .5f) * Mathf.PI * .4f; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Face(d + Vector3.up * .3f, Tone.Brass, (p + (d * .1f - Vector3.up * .15f) * s, .2f), (p + (Quaternion.Euler(0f, 24f, 0f) * d * .175f - Vector3.up * .24f) * s, .3f), (p + (d * .215f - Vector3.up * .36f) * s, .1f), (p + (Quaternion.Euler(0f, -24f, 0f) * d * .175f - Vector3.up * .24f) * s, .3f)); }
            Ball(p - Vector3.up * .5f * s, .085f * s, Tone.Yellow, 8, 1f);
        }
        void Post(float foot, float tall, float wide, int iron, int light)
        {
            Round(Vector3.zero, Tone.Stone, 8, foot * 1.25f, -.15f, foot * 1.2f, .1f, foot * 1.1f, .15f, foot * .95f, .16f); Round(Vector3.up * .15f, iron, 12, foot * .86f, 0f, foot * .88f, .07f, foot * .6f, .13f, foot * .52f, .3f, foot * .6f, .36f, foot * .42f, .42f, wide * 1.25f, .72f, wide, .9f, wide * .8f, tall - .15f);
            foreach (float y in new[] { .98f, tall * .8f }) Round(Vector3.up * y, Tone.Brass, 12, wide * .95f, 0f, wide * 1.6f, .03f, wide * 1.75f, .06f, wide * 1.6f, .09f, wide * .9f, .12f); for (int k = 0; k < 4; k++) IronLeaf(Vector3.up * (.4f + .02f * k), Quaternion.Euler(0f, 45f + k * 90f, 0f) * Vector3.forward * .75f, .34f, light);
        }
        public void FernLamp(bool basket)
        {
            Post(.21f, 2.4f, .062f, Tone.Fern, Tone.FernLight); Iron(Smooth3(new(0f, 2.3f, 0f), new(.0f, 2.68f, 0f), new(.14f, 3.02f, 0f), new(.42f, 3.15f, 0f), new(.66f, 3.03f, 0f), new(.72f, 2.8f, 0f)), .055f, .03f, Tone.Fern); Bell(new Vector3(.72f, 2.79f, 0f), .92f);
            Curl(new Vector3(.03f, 2.72f, 0f), 1f, .15f, .034f, Tone.FernLight); Iron(Smooth3(new(0f, 2.35f, 0f), new(-.06f, 2.6f, 0f), new(-.09f, 2.72f, 0f)), .04f, .034f, Tone.Fern); Curl(new Vector3(-.09f, 2.72f, 0f), -1f, .13f, .034f, Tone.Fern);
            foreach (var (y, s) in new[] { (2.02f, 1f), (2.1f, -1f) }) IronLeaf(new Vector3(0f, y, 0f), new Vector3(s, 0f, 0f) * .8f, .36f, Tone.FernLight);
            if (!basket) return; Iron(Smooth3(new(0f, 1.72f, 0f), new(-.22f, 1.86f, 0f), new(-.44f, 1.8f, 0f), new(-.5f, 1.68f, 0f)), .034f, .024f, Tone.Fern); Vector3 b = new(-.5f, 1.2f, 0f); for (int k = 0; k < 3; k++) { float a = k * 2.094f + .5f; Tube(new[] { new Vector3(-.5f, 1.68f, 0f), b + new Vector3(Mathf.Cos(a) * .2f, .1f, Mathf.Sin(a) * .2f) }, new[] { .01f, .01f }, 4, Tone.Brass, .3f, .3f, false); }
            Round(b - Vector3.up * .16f, Tone.Fern, 12, .02f, 0f, .14f, .03f, .2f, .13f, .22f, .24f, .18f, .24f); Blooms(b + Vector3.up * .06f, new Vector3(.27f, .2f, .27f), 20, Tone.CoralPink); for (int k = 0; k < 9; k++) { float a = k * .7f; Vector3 q = b + new Vector3(Mathf.Cos(a) * .22f, .02f, Mathf.Sin(a) * .22f); for (int i = 0; i < 3; i++) Ball(q - Vector3.up * .09f * i, .055f, i == 2 && k % 2 == 0 ? Tone.CoralPink : Tone.Leaf2, 5, .85f); }
        }
        public void SquareLamp()
        {
            Post(.32f, 3.0f, .078f, Tone.Fern, Tone.FernLight); foreach (int s in new[] { -1, 1 }) { Iron(Smooth3(new(0f, 2.45f, 0f), new(s * .1f, 2.86f, 0f), new(s * .34f, 3.2f, 0f), new(s * .62f, 3.26f, 0f), new(s * .78f, 3.12f, 0f)), .055f, .032f, Tone.Fern); Bell(new Vector3(s * .78f, 3.12f, 0f), 1f); Curl(new Vector3(s * .09f, 2.8f, 0f), s, .16f, .034f, Tone.FernLight); IronLeaf(new Vector3(0f, 2.12f, 0f), new Vector3(s, 0f, 0f) * .8f, .44f, Tone.FernLight); }
            // The bud on top, held by three leaves.
            Round(Vector3.up * 3f, Tone.Brass, 12, .06f, -.1f, .09f, .05f, .16f, .14f, .17f, .2f, .1f, .21f); Round(Vector3.up * 3.2f, Tone.Lit, 14, .13f, 0f, .2f, .1f, .22f, .24f, .18f, .4f, .09f, .52f, .01f, .58f); for (int k = 0; k < 4; k++) IronLeaf(Vector3.up * 3.12f, Quaternion.Euler(0f, 45f + 90f * k, 0f) * Vector3.forward * .72f, .3f, Tone.FernLight); Ball(Vector3.up * 3.8f, .035f, Tone.Brass, 6, 1f);
            // A ring of flowers round its foot.
            for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f, b = a + Mathf.PI / 6f; Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .72f, q = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * .72f; Box((p + q) * .5f + Vector3.up * .1f, (q - p) * .48f, Vector3.up * .12f, (p + q).normalized * .07f, k % 2 == 0 ? Tone.Stone : Tone.Stone2, .24f); Posy((p + q).normalized * .53f + Vector3.up * .08f, k % 3 == 0 ? Tone.White : k % 3 == 1 ? Tone.CoralPink : Tone.CoralLilac); }
        }
        public void SeaLamp()
        {
            Round(Vector3.zero, Tone.Stone, 8, .3f, -.15f, .29f, .1f, .26f, .15f, .2f, .16f); Round(Vector3.up * .15f, Tone.Fern, 12, .19f, 0f, .195f, .08f, .13f, .16f, .115f, .5f, .13f, .54f, .13f, .6f, .1f, .62f); Round(Vector3.up * .75f, Tone.Timber, 12, .085f, 0f, .07f, 1.75f); Round(Vector3.up * 2.35f, Tone.Fern, 12, .072f, -.35f, .078f, -.33f, .072f, .12f); Round(Vector3.up * 2.46f, Tone.Brass, 12, .08f, 0f, .12f, .03f, .12f, .08f, .05f, .12f, .02f, .16f);
            // Rope wound round it.
            foreach (var (y, n) in new[] { (.86f, 5), (1.78f, 4) }) for (int k = 0; k < n; k++) Round(Vector3.up * (y + k * .052f), Tone.Rope, 12, .078f, 0f, .108f, .012f, .112f, .026f, .108f, .042f, .078f, .052f);
            // The arm: a wave that breaks, the lantern hangs under its crest.
            Iron(Smooth3(new(0f, 2.05f, 0f), new(.1f, 2.36f, 0f), new(.3f, 2.64f, 0f), new(.56f, 2.72f, 0f), new(.7f, 2.62f, 0f)), .05f, .034f, Tone.Fern); Curl(new Vector3(.7f, 2.62f, 0f), -1f, .07f, .03f, Tone.Fern); Iron(Smooth3(new(0f, 1.98f, 0f), new(.2f, 2.16f, 0f), new(.3f, 2.4f, 0f)), .034f, .02f, Tone.Fern); foreach (float x in new[] { .1f, .22f }) Ball(new Vector3(x, 2.42f + x * .3f, 0f), .035f, Tone.Brass, 7, 1f);
            Vector3 l = new(.62f, 2.0f, 0f); Tube(new[] { l + Vector3.up * .62f, l + Vector3.up * .5f }, new[] { .014f, .014f }, 5, Tone.Brass, .3f, .3f); Round(l, Tone.Brass, 14, .02f, -.03f, .16f, -.02f, .19f, .02f, .17f, .06f, .14f, .07f); Round(l, Tone.Lit, 14, .135f, .06f, .165f, .16f, .16f, .28f, .125f, .36f); Round(l, Tone.Brass, 14, .13f, .34f, .2f, .35f, .17f, .41f, .08f, .49f, .03f, .53f); for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f; Vector3 d = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Tube(new[] { l + d * .15f + Vector3.up * .05f, l + d * .185f + Vector3.up * .2f, l + d * .15f + Vector3.up * .36f }, new[] { .012f, .012f, .012f }, 4, Tone.Brass, .3f, .2f, false); } Tube(Enumerable.Range(0, 13).Select(i => l + new Vector3(Mathf.Cos(i * Mathf.PI / 6f) * .184f, .21f, Mathf.Sin(i * Mathf.PI / 6f) * .184f)).ToArray(), Enumerable.Repeat(.011f, 13).ToArray(), 4, Tone.Brass, .3f, .2f, false);
            // A fish shows the wind.
            Tube(new[] { Vector3.up * 2.58f, Vector3.up * 2.92f }, new[] { .014f, .012f }, 5, Tone.Brass, .3f, .3f); Blob(new Vector3(0f, 3.02f, 0f), new Vector3(.2f, .085f, .035f), Tone.Brass, 10); foreach (int z in new[] { -1, 1 }) { Vector3 o = Vector3.forward * (.012f * z); Face(Vector3.forward * z, Tone.Brass, (new Vector3(-.16f, 3.02f, 0f) + o, .3f), (new Vector3(-.33f, 3.13f, 0f) + o, .1f), (new Vector3(-.27f, 3.02f, 0f) + o, .3f), (new Vector3(-.33f, 2.91f, 0f) + o, .4f)); Face(Vector3.forward * z, Tone.Brass, (new Vector3(.08f, 3.08f, 0f) + o, .3f), (new Vector3(-.06f, 3.17f, 0f) + o, .1f), (new Vector3(-.1f, 3.07f, 0f) + o, .3f)); Ball(new Vector3(.12f, 3.035f, z * .026f), .014f, Tone.Fern, 5, 1f); }
        }
    }
}
