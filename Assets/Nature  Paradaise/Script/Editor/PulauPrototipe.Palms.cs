using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Coconut palms of our own: a slender trunk in rings that leans a little, and a few broad leaves with torn edges and a pale rib.
internal static partial class PulauPrototipe
{
    /// <summary>Everything that may hide the player; the trees of the farm are WorldTrees and are known already.</summary>
    static readonly List<Transform> tall = new();
    static void TallTrees(StringBuilder log)
    {
        var all = tall.Where(t => t != null).ToArray(); if (all.Length == 0) return; var go = new GameObject("Pohon Tembus Pandang"); go.transform.SetParent(all[0].root, false); go.AddComponent<VeiledTrees>().trees = all; log.AppendLine($"pohon tembus pandang {all.Length}"); log.AppendLine(MeasureTrees());
    }

    static void Palms(StringBuilder log)
    {
        string path = Home + "/M_Kelapa.mat"; var look = AssetDatabase.LoadAssetAtPath<Material>(path); if (look == null) { look = new Material(homePaint); AssetDatabase.CreateAsset(look, path); }
        look.shader = homePaint.shader; look.CopyPropertiesFromMaterial(homePaint); look.SetFloat("_Sway", .11f); look.enableInstancing = true; EditorUtility.SetDirty(look); AssetDatabase.SaveAssetIfDirty(look);
        var made = new Mesh[6]; int n = 0, triangles = 0;
        foreach (var (at, fruit) in palms)
        {
            if (at == null) continue; int kind = n++ % 3 + (fruit ? 3 : 0); if (made[kind] == null) { var c = new Craft(40 + kind); c.CoconutPalm(kind % 3, fruit); made[kind] = Keep(c.Loose()); made[kind].name = "Kelapa_" + kind; var b = made[kind].bounds; b.Expand(.4f); made[kind].bounds = b; }
            at.AddComponent<MeshFilter>().sharedMesh = made[kind]; at.AddComponent<MeshRenderer>().sharedMaterial = look; tall.Add(at.transform); triangles += made[kind].triangles.Length / 3;
        }
        TallTrees(log); log.AppendLine($"kelapa {n}, {triangles / Mathf.Max(1, n)} segitiga per pohon");
    }

    sealed partial class Craft
    {
        public void CoconutPalm(int kind, bool fruit)
        {
            float tall = kind == 0 ? 4.5f : kind == 1 ? 3.9f : 5.0f, lean = kind == 0 ? .75f : kind == 1 ? 1.15f : .45f; int rings = Mathf.RoundToInt(tall / .2f);
            Vector3 Line(float t) => V(lean * (t * t * 1.5f - .5f * t * t * t), tall * t, .12f * Mathf.Sin(t * 3f)); float Wide(float t) => Mathf.Lerp(.15f, .095f, t) + .1f * Mathf.Pow(1f - t, 9f);
            for (int k = 0; k < rings; k++) { float t0 = k / (float)rings, t1 = (k + 1f) / rings, w = Wide(t0) * (.97f + .06f * R()); Vector3 a = Line(t0) - (k == 0 ? Vector3.up * .3f : Vector3.zero), b = Line(t1), c = Vector3.Lerp(a, b, .8f), d = Vector3.Lerp(a, b, 1.02f); float v = .16f + .2f * R(), low = .24f * (1f - t0) * (1f - t0); grain = 1f; own = R(); Tube(new[] { a, c }, new[] { w * .97f, w * 1.03f }, 10, Tone.PalmBark, v + .3f + low, v + low, false); Tube(new[] { c, d }, new[] { w * 1.1f, w * 1.0f }, 10, Tone.PalmRing, .5f + low, .28f + low, false); grain = own = -1f; }
            for (int k = 0; k < 7; k++) { Vector3 o = Dir(k * 51f + 20f * R()); Tube(new[] { Line(.05f) + o * .1f, o * .24f + Vector3.up * .05f, o * .36f - Vector3.up * .12f }, new[] { .07f, .05f, .02f }, 5, Tone.PalmBark, .5f, .7f, false); }
            Vector3 top = Line(1f) + Vector3.up * .05f; Ball(top, .2f, Tone.PalmRing, 8, 1.2f); for (int k = 0; k < 5; k++) Tube(new[] { top - Vector3.up * .12f + Dir(k * 72f) * .1f, top + Dir(k * 72f) * .27f + Vector3.up * .12f }, new[] { .07f, .03f }, 5, Tone.PalmRing, .5f, .3f, false);
            float turn = R() * 360f; for (int k = 0; k < 7; k++) Frond(top, turn + k * 360f / 7f + 12f * (R() - .5f), 2.2f + .35f * R(), .5f + .25f * R(), 1.7f + .45f * R(), .1f); for (int k = 0; k < 5; k++) Frond(top + Vector3.up * .1f, turn + 25f + k * 72f + 14f * (R() - .5f), 1.8f + .3f * R(), 1.15f + .35f * R(), 1.45f + .3f * R(), 0f);
            Tube(new[] { top, top + V(.06f, .5f, .03f), top + V(.2f, .95f, .08f) }, new[] { .05f, .04f, .008f }, 5, Tone.PalmRib, .4f, .15f);
            int nuts = fruit ? 6 : 3; for (int k = 0; k < nuts; k++) { Vector3 p = top + Dir(turn + k * 360f / nuts + 20f) * .25f - Vector3.up * (.2f + .07f * (k % 2)); Blob(p, V(.14f, .165f, .14f), k % 3 == 2 ? Tone.PalmBark : Tone.Leaf2, 9); }
        }
        /// <summary>A broad leaf that rises and hangs over: rise and drop in metres, over its length. Both sides are drawn.</summary>
        void Frond(Vector3 foot, float turn, float len, float rise, float drop, float shade)
        {
            const int teeth = 11, n = teeth * 2; Vector3 d = Dir(turn), x = Vector3.Cross(Vector3.up, d); float own_ = R(), bend = (R() - .5f) * .5f; Vector3 Rib(float t) => foot + d * len * (t - .1f * t * t * t) + x * bend * t * t + Vector3.up * (rise * t * (1.6f - .6f * t) - drop * t * t * Mathf.Lerp(.75f, 1f, t)) * (len / 2.2f);
            float Half(float t) => len * .215f * Mathf.Pow(Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01((t - .07f) / .93f), .72f))), .62f); int from = at.Count;
            foreach (int s in new[] { -1, 1 })
            {
                var rib = new Vector3[n + 1]; var mid = new Vector3[n + 1]; var edge = new Vector3[n + 1]; int torn = 1 + (int)(R() * 3f), torn2 = 5 + (int)(R() * 3f);
                for (int i = 0; i <= n; i++)
                {
                    float t = Mathf.Lerp(.07f, 1f, i / (float)n), w = Half(t); bool gap = i % 2 == 1; float cut = gap ? (i / 2 == torn || i / 2 == torn2 ? .5f : .8f + .08f * R()) : 1f + .05f * R(), sweep = gap ? -.03f : .055f; Vector3 along = (Rib(Mathf.Min(1f, t + .02f)) - Rib(t - .02f)).normalized, up = Vector3.Cross(along, x).normalized; if (up.y < 0f) up = -up;
                    rib[i] = Rib(t); mid[i] = rib[i] + x * (s * w * Mathf.Min(.55f, cut * .9f)) + up * w * .02f; edge[i] = rib[i] + x * (s * w * cut * .97f) - up * w * .5f * cut + along * len * sweep;
                }
                Vector3 Up(int i) { Vector3 q = Vector3.Cross(rib[i + 1] - rib[i], x); return q.y < 0f ? -q : q; }
                Band(rib, mid, Tone.PalmLeaf, .34f + shade, .24f + shade, i => Up(i)); Band(mid, edge, Tone.PalmLeaf, .24f + shade, .08f + shade, i => Up(i)); Vector3 off = Vector3.down * .012f; Band(rib.Select(p => p + off).ToArray(), mid.Select(p => p + off).ToArray(), Tone.PalmLeaf, .78f, .7f, i => -Up(i)); Band(mid.Select(p => p + off).ToArray(), edge.Select(p => p + off).ToArray(), Tone.PalmLeaf, .7f, .6f, i => -Up(i));
            }
            int ribs = at.Count; const int m = 8; Vector3 P(int i) => Rib(i / (float)m * .98f) + Vector3.up * .014f; Tube(Enumerable.Range(0, m + 1).Select(P).ToArray(), Enumerable.Range(0, m + 1).Select(i => Mathf.Lerp(.034f, .007f, i / (float)m)).ToArray(), 4, Tone.PalmRib, .3f, .12f, false);
            for (int i = from; i < at.Count; i++) { Vector3 q = at[i] - foot; q.y = 0f; float far = q.magnitude / len, best = 9f, mid_ = 0f; for (int k = 0; k <= 24; k++) { float s_ = (at[i] - Rib(k / 24f)).sqrMagnitude; if (s_ < best) { best = s_; mid_ = k / 24f; } } float half_ = Mathf.Max(.05f, Half(mid_)); wood[i] = new Vector4(mid_, i >= ribs ? 0f : Mathf.Clamp01(Mathf.Sqrt(best) / half_), -Mathf.Max(.002f, far * far), own_); }
        }
    }
}
