using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Parasols of cloth: twelve lengths of canvas that hang a little between the ribs, seams, a trimmed edge and a fringe, on a
// pole of wood. The cloth itself (weave, wear, light that shines through) is painted by the shader where z of the second
// coordinates is 2; w = how open it lies.
internal static partial class PulauPrototipe
{
    static Mesh Stored(string name, Craft c)
    {
        string path = $"{Home}/{name}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
        mesh.Clear(); mesh.SetVertices(c.at); mesh.SetUVs(0, c.uv); mesh.SetUVs(1, c.wood); mesh.SetTriangles(c.tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); return mesh;
    }
    static (int main, int second) Canvas(int hue) => hue switch { Hue.Teal => (Tone.RoofTeal, Tone.Cream), Hue.Yellow => (Tone.Mustard, Tone.Cream), Hue.Blue => (Tone.Navy, Tone.Cream), _ => (Tone.RoofRed, Tone.Cream) };
    static Mesh ParasolTable(string name, int hue) { var c = new Craft(hue + 5); var (a, b) = Canvas(hue); c.CafeTable(a); c.Parasol(new Vector3(0f, .62f, 0f), 1.95f, 1.5f, a, b); return Stored(name, c); }
    static Mesh BeachShade(string name, int hue) { var c = new Craft(hue + 9); var (a, b) = Canvas(hue); c.Parasol(Vector3.zero, 2.35f, 1.6f, a, b); c.Round(new Vector3(0f, -.05f, 0f), Tone.Rope, 9, .32f, 0f, .2f, .12f, .001f, .17f); return Stored(name, c); }

    /// <summary>A table under a parasol with four places to sit.</summary>
    static GameObject SetParasol(Transform parent, Mesh mesh, Vector3 at, float turn, bool table)
    {
        if (homePaint == null) HomePaint(); var go = Set(parent, mesh, at, turn); go.GetComponent<MeshRenderer>().sharedMaterial = homePaint; var c = go.AddComponent<CapsuleCollider>(); c.radius = table ? .55f : .12f; c.height = 2.4f; c.center = Vector3.up * (table ? .7f : 1.1f); return go;
    }

    sealed partial class Craft
    {
        int Cloth(Vector3 p, int tone, float v, float open) { int i = Dot(p, tone, v); wood[i] = new Vector4(p.x * .8f + p.z * .35f, p.z * .8f - p.x * .35f + p.y, 2f, Mathf.Clamp01(open)); return i; }
        void Turn(int a, int b, int c, Vector3 n) { if (Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), n) < 0f) (b, c) = (c, b); tri.Add(a); tri.Add(b); tri.Add(c); }
        public void Parasol(Vector3 foot, float tall, float wide, int main, int second)
        {
            const int parts = 12, down = 5, across = 4; Vector3 top = foot + V(0f, tall, 0f);
            Tube(new[] { foot, top }, new[] { .042f, .034f }, 7, Tone.Timber, .4f, .3f); Round(top, Tone.Brass, 8, .05f, .0f, .06f, .05f, .025f, .1f, .045f, .15f, .001f, .2f); Round(foot + V(0f, tall * .52f, 0f), Tone.Brass, 7, .05f, 0f, .058f, .03f, .05f, .06f);
            // The line of the cloth from the top to the edge, and how far it hangs between two ribs.
            Vector3 P(float a, float t, float sag) { float r = wide * Mathf.Sin(t * 1.36f) / Mathf.Sin(1.36f), y = -.62f * wide * .62f * (1f - Mathf.Cos(t * 1.36f)) / (1f - Mathf.Cos(1.36f)); return top + V(Mathf.Cos(a) * r * (1f - .035f * sag * t), y - .055f * sag * Mathf.Sin(t * Mathf.PI * .85f) * wide * .5f, Mathf.Sin(a) * r * (1f - .035f * sag * t)); }
            float step = Mathf.PI * 2f / parts;
            for (int k = 0; k < parts; k++)
            {
                int tone = k % 2 == 0 ? main : second; float a0 = k * step, worn = R() * .12f;
                foreach (int side in new[] { 1, -1 })
                {
                    int first = at.Count; for (int i = 0; i <= down; i++) for (int j = 0; j <= across; j++) { float u = j / (float)across, t = Mathf.Lerp(.02f, 1f, i / (float)down), hang = 1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 2f); Vector3 p = P(a0 + u * step, t, hang) - (side < 0 ? V(0f, .012f, 0f) : Vector3.zero); Cloth(p, tone, side > 0 ? .3f + worn : .62f, side > 0 ? .3f + .5f * hang * Mathf.Min(1f, t * 1.6f) - .18f * Smooth(.8f, 1f, t) : .1f + .25f * t); }
                    for (int i = 0; i < down; i++) for (int j = 0; j < across; j++) { int a = first + i * (across + 1) + j, b = a + across + 1; Vector3 n = V(at[a].x - top.x, .9f, at[a].z - top.z) * side; Turn(a, a + 1, b + 1, n); Turn(a, b + 1, b, n); }
                }
                // The edge that hangs down: a scallop, a trim, and threads under it.
                Vector3 E(float u, float d) { float hang = 1f - Mathf.Pow(Mathf.Abs(u * 2f - 1f), 2f); Vector3 p = P(a0 + u * step, 1f, hang); return p + V(0f, -d, 0f) + V(Mathf.Cos(a0 + u * step), 0f, Mathf.Sin(a0 + u * step)) * (.012f + .02f * d / .2f); } float Low(float u) => .1f + .055f * Mathf.Sin(u * Mathf.PI);
                foreach (int side in new[] { 1, -1 }) for (int j = 0; j < across; j++)
                {
                    float u = j / (float)across, w = (j + 1f) / across; Vector3 n = V(Mathf.Cos(a0 + (u + w) * .5f * step), 0f, Mathf.Sin(a0 + (u + w) * .5f * step)) * side; int shown = side > 0 ? tone : tone; float v = side > 0 ? .4f : .7f;
                    int a = Cloth(E(u, 0f), shown, v, .3f), b = Cloth(E(w, 0f), shown, v, .3f), c = Cloth(E(w, Low(w)), shown, v, .55f), d = Cloth(E(u, Low(u)), shown, v, .55f); Turn(a, b, c, n); Turn(a, c, d, n);
                    int other = tone == main ? second : main; a = Cloth(E(u, Low(u)), other, v, .5f); b = Cloth(E(w, Low(w)), other, v, .5f); c = Cloth(E(w, Low(w) + .028f), other, v, .4f); d = Cloth(E(u, Low(u) + .028f), other, v, .4f); Turn(a, b, c, n); Turn(a, c, d, n);
                    for (int f = 0; f < 2; f++) { float x = Mathf.Lerp(u, w, (f + .12f) / 2f), y = Mathf.Lerp(u, w, (f + .88f) / 2f), m = (x + y) * .5f; a = Cloth(E(x, Low(x) + .024f), Tone.Mustard, v, .4f); b = Cloth(E(y, Low(y) + .024f), Tone.Mustard, v, .4f); c = Cloth(E(m, Low(m) + .1f), Tone.Mustard, v, .7f); Turn(a, b, c, n); }
                }
                // A rib of wood under every seam.
                if (k % 2 == 0) { for (int i = 0; i < 3; i++) Beam(P(a0, .1f + i * .29f, 0f) - V(0f, .035f, 0f), P(a0, .1f + (i + 1) * .29f, 0f) - V(0f, .035f, 0f), .022f, .02f, V(-Mathf.Sin(a0), 0f, Mathf.Cos(a0)), Tone.Dark, .6f); Beam(foot + V(0f, tall * .56f, 0f), P(a0, .52f, 0f) - V(0f, .05f, 0f), .02f, .02f, V(-Mathf.Sin(a0), 0f, Mathf.Cos(a0)), Tone.Dark, .6f); }
            }
        }
        /// <summary>A round table of boards and four stools with a cushion, for people of 1.5 m.</summary>
        public void CafeTable(int cloth)
        {
            Round(Vector3.zero, Tone.Stone, 12, .3f, 0f, .3f, .05f, .24f, .09f, .1f, .11f); Tube(new[] { V(0f, .1f, 0f), V(0f, .6f, 0f) }, new[] { .07f, .055f }, 8, Tone.Dark, .5f, .4f, false); const float r = .56f; Round(Vector3.zero, Tone.Timber, 20, r - .04f, .575f, r, .585f, r, .625f, r - .02f, .635f);
            for (int i = 0; i < 7; i++) { float x = Mathf.Lerp(-r, r, (i + .5f) / 7f), half = r / 7f - .006f, z0 = Mathf.Sqrt(Mathf.Max(0f, (r - .01f) * (r - .01f) - (x - half) * (x - half))), z1 = Mathf.Sqrt(Mathf.Max(0f, (r - .01f) * (r - .01f) - (x + half) * (x + half))); Face(Vector3.up, i % 2 == 0 ? Tone.Plank : Tone.Deck, (V(x - half, .637f, -z0), .24f), (V(x - half, .637f, z0), .24f), (V(x + half, .637f, z1), .28f), (V(x + half, .637f, -z1), .28f)); }
            // A pot of flowers, a plate and two cups.
            Round(V(.02f, .637f, .2f), Tone.Clay, 9, .055f, 0f, .08f, .09f, .09f, .095f, .07f, .1f); for (int k = 0; k < 5; k++) { float a = k * 1.3f; Ball(V(.02f + Mathf.Cos(a) * .05f, .77f + .02f * (k % 2), .2f + Mathf.Sin(a) * .05f), .045f, k % 2 == 0 ? Tone.CoralPink : Tone.Leaf, 5); }
            Round(V(-.2f, .637f, -.18f), Tone.White, 12, .06f, 0f, .11f, .012f, .1f, .016f, .001f, .012f); Ball(V(-.21f, .668f, -.18f), .035f, Tone.CoralOrange, 6); Ball(V(-.17f, .665f, -.2f), .03f, Tone.CoralRed, 6); foreach (float x in new[] { -.02f, .27f }) Round(V(x, .637f, -.27f + x * .8f), Tone.White, 9, .03f, 0f, .04f, .07f, .034f, .07f, .03f, .055f, .001f, .055f);
            for (int k = 0; k < 4; k++)
            {
                float a = (k + .5f) * Mathf.PI * .5f; Vector3 p = V(Mathf.Cos(a) * .92f, 0f, Mathf.Sin(a) * .92f); for (int l = 0; l < 4; l++) { float b = a + (l + .5f) * Mathf.PI * .5f; Vector3 d = V(Mathf.Cos(b), 0f, Mathf.Sin(b)); Beam(p + d * .17f, p + d * .13f + V(0f, .34f, 0f), .045f, .045f, d, Tone.Timber); }
                Round(p, Tone.Plank, 12, .17f, .32f, .2f, .33f, .2f, .355f, .001f, .356f); int first = at.Count; Round(p, cloth, 12, .185f, .356f, .195f, .375f, .17f, .4f, .09f, .41f, .001f, .408f); for (int i = first; i < at.Count; i++) wood[i] = new Vector4(at[i].x, at[i].z + at[i].y, 2f, Mathf.InverseLerp(.35f, .4f, at[i].y) * .5f + .15f);
            }
        }
    }
}
