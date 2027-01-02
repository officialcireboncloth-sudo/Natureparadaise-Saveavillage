using System.Linq;
using UnityEngine;

// The veranda of the fishing shop: a house by the sea, not a second pier. Sawn boards as brown as the timbers of the shop, half a metre above
// the pier, wide steps, and a dark railing: all of it one family of old brown and flower boxes, thick piles with braces, strings of lights and a table in the shade.
internal static partial class PulauPrototipe
{
    /// <summary>Its corner beside the steps (plan), its floor over the pier, its size: along the shop, before it and under it.</summary>
    static readonly Vector2 VerandaAt = new(1013, 1046); const float VerandaUp = .45f, VerandaLong = 10.6f, VerandaFront = 3.6f, VerandaBack = 6.3f;

    static void FishVeranda(Transform island)
    {
        if (homePaint == null) HomePaint(); Vector3 o = InWorld(VerandaAt, QuayHigh); var root = new GameObject("Beranda Toko Ikan").transform; root.SetParent(island, false); root.position = o; const float H = VerandaUp, L = VerandaLong, F = VerandaFront, W = .5f;
        void Solid(Vector3 centre, Vector3 size, string name) { var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.localPosition = centre; go.AddComponent<BoxCollider>().size = size; }
        var c = new Craft(808); c.Veranda(L, F, VerandaBack, W, H); Made(root, "Beranda_Toko_Ikan", c, o, 0f);
        Solid(new Vector3((L - W) * .5f, H - .25f, (VerandaBack - F) * .5f), new Vector3(L + W, .5f, VerandaBack + F), "Lantai (tidak terlihat)");
        for (int k = 0; k < 2; k++) Solid(new Vector3(-W - .85f + k * .3f + .3f, .15f * (k + 1) - .25f, -1.8f), new Vector3(.9f, .5f, 2.7f), "Tangga (tidak terlihat)");
        Solid(new Vector3(L * .5f, H + .55f, -F + .06f), new Vector3(L + W, 1.1f, .14f), "Pagar"); Solid(new Vector3(L - .06f, H + .55f, -F * .5f), new Vector3(.14f, 1.1f, F), "Pagar"); Solid(new Vector3(-W, H + .55f, -.2f), new Vector3(.14f, 1.1f, .5f), "Pagar");

        Mesh table = ParasolTable("Meja_Payung_Kuning", Hue.Yellow); SetParasol(root, table, o + new Vector3(8.75f, H, -1.95f), 20f, true);
        var load = Stand(root, AssetDatabase_Load("Muatan_Dermaga"), o + new Vector3(3.05f, H, -.55f), 170f, Vector3.one * .72f, true); load.name = "Muatan_Dermaga";
        foreach (float z in new[] { -.42f, -3.2f }) cosyLights.Add((o + new Vector3(-W, H + 1.32f, z), .6f, false)); foreach (float x in new[] { -W + .06f, L - .06f }) cosyLights.Add((o + new Vector3(x, H + 2.95f, -F + .06f), .6f, false)); cosyLights.Add((o + new Vector3(5.4f, H + 2.1f, -1.6f), -1f, true));
    }
    static GameObject AssetDatabase_Load(string name) => At(Made(name));

    sealed partial class Craft
    {
        public void Veranda(float L, float F, float B, float W, float H)
        {
            // ---- Floor: long boards with staggered joints ----
            grain = .85f; int row = 0; for (float z = -F + .1f; z < B; z += .185f, row++)
                for (float x = -W; x < L - .05f;) { float len = x == -W && row % 2 == 1 ? 1.3f + R() : 2.3f + 1.2f * R(); if (L - x - len < .7f) len = L - x; Box(V(x + len * .5f, H - .03f + .004f * R(), z), V(len * .5f - .008f, 0f, 0f), V(0f, .03f, 0f), V(0f, 0f, .083f), Tone.Timber, .42f + .2f * R()); x += len; }
            Face(Vector3.up, Tone.Dark, (V(-W, H - .035f, -F), .8f), (V(L, H - .035f, -F), .8f), (V(L, H - .035f, B), .8f), (V(-W, H - .035f, B), .8f)); // no water to be seen through the joints
            // Its frame, and a darker beam under it.
            void Edge(Vector3 a, Vector3 b, Vector3 n) { Beam(a + V(0f, -.1f, 0f), b + V(0f, -.1f, 0f), .24f, .09f, n, Tone.Dark, .3f); Beam(a + V(0f, -.3f, 0f) - n * .06f, b + V(0f, -.3f, 0f) - n * .06f, .18f, .12f, n, Tone.Dark, .4f); }
            Edge(V(-W, H, -F), V(L, H, -F), Vector3.back); Edge(V(L, H, -F), V(L, H, B), Vector3.right); Edge(V(-W, H, -F), V(-W, H, B), Vector3.left);

            // ---- Piles and braces ----
            int bays = 4; float X(int i) => Mathf.Lerp(-W + .2f, L - .2f, i / (float)bays);
            for (int i = 0; i <= bays; i++) foreach (float z in new[] { -F + .22f, -.2f, B - .3f }) { Round(V(X(i), 0f, z), Tone.Dark, 10, .17f, -4.2f, .16f, -.6f, .15f, H - .2f); if (z < -1f) for (int k = 0; k < 4; k++) Round(V(X(i), -.35f + k * .055f, z), Tone.Rope, 10, .15f, 0f, .19f, .014f, .19f, .04f, .15f, .054f); }
            for (int i = 0; i < bays; i++) foreach (int s in new[] { 0, 1 }) Beam(V(X(i + s), H - .42f, -F + .2f - .05f * s), V(X(i + 1 - s), -1.35f, -F + .2f - .05f * s), .11f, .07f, Vector3.back, Tone.Timber, .4f);

            // ---- Steps up from the pier ----
            for (int k = 0; k < 2; k++) { float x = -W - .6f + k * .3f, y = .15f * (k + 1); foreach (float d in new[] { .075f, .225f }) Box(V(x + d, y - .03f, -1.8f), V(.07f, 0f, 0f), V(0f, .03f, 0f), V(0f, 0f, 1.32f), Tone.Timber, .4f + .15f * R()); Box(V(x + .02f, y - .1f, -1.8f), V(.015f, 0f, 0f), V(0f, .05f, 0f), V(0f, 0f, 1.3f), Tone.Dark, .4f); }
            foreach (float z in new[] { -.46f, -3.14f }) Beam(V(-W - .68f, -.02f, z), V(-W, H - .06f, z), .2f, .07f, z < -1f ? Vector3.back : Vector3.forward, Tone.Timber, .3f);

            // ---- The railing ----
            void Post(Vector3 p, float tall, bool lamp) { Box(p + V(0f, tall * .5f, 0f), V(.065f, 0f, 0f), V(0f, tall * .5f, 0f), V(0f, 0f, .065f), Tone.Dark, .3f); Box(p + V(0f, tall + .02f, 0f), V(.095f, 0f, 0f), V(0f, .022f, 0f), V(0f, 0f, .095f), Tone.Dark, .3f); if (lamp) { grain = -1f; Round(p + V(0f, tall + .04f, 0f), Tone.Brass, 10, .08f, 0f, .085f, .03f, .05f, .05f); Ball(p + V(0f, tall + .19f, 0f), .12f, Tone.Lit, 10, 1f); Round(p + V(0f, tall + .29f, 0f), Tone.Brass, 10, .06f, 0f, .03f, .04f, .001f, .07f); grain = .85f; } else Ball(p + V(0f, tall + .085f, 0f), .06f, Tone.Dark, 8, 1f); }
            void Rail(Vector3 a, Vector3 b, int n, Vector3 out_, bool boxes)
            {
                Vector3 up = Vector3.up, way = (b - a).normalized; for (int i = 0; i <= n; i++) Post(Vector3.Lerp(a, b, i / (float)n), .98f, false); Beam(a + up * .92f, b + up * .92f, .13f, .055f, up, Tone.Dark, .25f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, i / (float)n) + way * .07f, q = Vector3.Lerp(a, b, (i + 1f) / n) - way * .07f; Beam(p + up * .13f, q + up * .13f, .06f, .05f, out_, Tone.Timber, .35f); Beam(p + up * .8f, q + up * .8f, .05f, .05f, out_, Tone.Timber, .35f); Beam(p + up * .15f, q + up * .79f, .05f, .035f, out_, Tone.Timber, .3f); Beam(p + up * .79f - out_ * .02f, q + up * .15f - out_ * .02f, .05f, .035f, out_, Tone.Timber, .4f);
                    if (!boxes || i % 2 == 0) continue; Vector3 m = (p + q) * .5f + up * .66f + out_ * .2f; float half = (q - p).magnitude * .36f; Box(m, way * half, up * .1f, out_ * .11f, Tone.Timber, .3f); grain = -1f; for (float t = -half + .12f; t < half - .05f; t += .2f) { Posy(m + way * t + up * .06f, (i / 2 % 3) switch { 0 => Tone.CoralPink, 1 => Tone.White, _ => Tone.Yellow }); Blob(m + way * (t + .06f) + out_ * .13f - up * .04f, V(.09f, .12f, .06f), Tone.Leaf2, 6); } grain = .85f;
                }
            }
            Rail(V(-W, H, -F + .06f), V(L - .06f, H, -F + .06f), 8, Vector3.back, true); Rail(V(L - .06f, H, -F + .06f), V(L - .06f, H, -.1f), 3, Vector3.right, false); Post(V(-W, H, -.42f), 1.1f, true); Post(V(-W, H, -3.2f), 1.1f, true);

            // ---- Strings of lights from two masts to the gable ----
            foreach (float x in new[] { -W + .06f, L - .06f }) { Beam(V(x, H + .9f, -F + .06f), V(x, H + 2.9f, -F + .06f), .09f, .09f, Vector3.back, Tone.Timber, .35f); Ball(V(x, H + 2.96f, -F + .06f), .075f, Tone.Brass, 8, 1f); }
            grain = -1f; void String_(Vector3 a, Vector3 b, float sag, int n) { Vector3 P(float t) => Vector3.Lerp(a, b, t) - Vector3.up * sag * 4f * t * (1f - t); Tube(Enumerable.Range(0, 13).Select(i => P(i / 12f)).ToArray(), Enumerable.Repeat(.011f, 13).ToArray(), 4, Tone.Iron, .5f, .4f); for (int i = 1; i < n; i++) { Vector3 p = P(i / (float)n); Ball(p - Vector3.up * .08f, .055f, i % 3 == 1 ? Tone.Yellow : Tone.Lit, 7, 1f); } }
            String_(V(-W + .06f, H + 2.88f, -F + .06f), V(3.3f, H + 2.75f, -.35f), .42f, 9); String_(V(L - .06f, H + 2.88f, -F + .06f), V(7.6f, H + 2.75f, -.35f), .4f, 8);

            // ---- Rods in a barrel, and a coil of rope ----
            Vector3 k0 = V(6.75f, H, -.42f); Round(k0, Tone.Plank, 12, .2f, 0f, .25f, .22f, .25f, .34f, .2f, .56f, .17f, .56f, .16f, .5f, .001f, .5f); foreach (float y in new[] { .1f, .42f }) Round(k0 + V(0f, y, 0f), Tone.Iron, 12, .232f, 0f, .245f, .02f, .232f, .05f); for (int i = 0; i < 4; i++) { Vector3 tip = k0 + V(-.3f + i * .22f, 1.75f + .2f * R(), .12f); Tube(new[] { k0 + V(-.06f + i * .04f, .3f, 0f), tip }, new[] { .02f, .008f }, 5, i % 2 == 0 ? Tone.Brown : Tone.RoofTeal, .3f, .3f); }
        }
    }
}
