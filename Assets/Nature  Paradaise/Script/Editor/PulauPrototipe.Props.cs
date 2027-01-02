using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Small things made here because no pack has them: boats, tables under parasols, strings of flags, loungers, washing lines.
// They all share one material, so a phone draws many of them in one go.
internal static partial class PulauPrototipe
{
    static class Hue { public const int Wood = 0, DarkWood = 1, White = 2, Blue = 3, Teal = 4, Red = 5, Yellow = 6, Cream = 7, Rope = 8, Green = 9, Pink = 10, Orange = 11, Grey = 12, Bamboo = 13, Clay = 14, Sky = 15, PaleWood = 16, Iron = 17; }
    static readonly string[] Hues = { "B27A4A", "7A5034", "F6F1E4", "3F7FBF", "3FA39A", "D9584A", "F2C14B", "F3DFB4", "CDB48A", "6FA64A", "EE9AB0", "EE9448", "A9ABA8", "D8BC78", "C9744C", "A6D4E6", "D0A06A", "4A4E55" };

    static Material palette;
    static Material Palette()
    {
        if (palette != null) return palette;
        string path = Home + "/Palet.asset"; var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (picture == null) { picture = new Texture2D(32, 4, TextureFormat.RGBA32, false) { name = "Palet" }; AssetDatabase.CreateAsset(picture, path); }
        picture.filterMode = FilterMode.Point; picture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < 32; x++) { ColorUtility.TryParseHtmlString("#" + Hues[Mathf.Min(x, Hues.Length - 1)], out Color c); for (int y = 0; y < 4; y++) picture.SetPixel(x, y, c); }
        picture.Apply(); EditorUtility.SetDirty(picture); AssetDatabase.SaveAssetIfDirty(picture);
        return palette = Wooden(Paint("M_Palet", picture, Color.white), .9f);
    }

    /// <summary>A mesh in the making, in metres round its own foot. Every face takes one colour of the palette.</summary>
    sealed class Toy
    {
        readonly List<Vector3> at = new(); readonly List<Vector2> uv = new(); readonly List<int> tri = new(); readonly List<Vector4> wood = new(); int piece;
        static bool Woody(int hue) => hue is Hue.Wood or Hue.DarkWood or Hue.PaleWood; float Own() => Mathf.Repeat(Mathf.Sin(++piece * 12.99f) * 43758.55f, 1f);
        public int Dot(Vector3 p, int hue) { at.Add(p); wood.Add(Woody(hue) ? new Vector4(p.x + p.z, p.y * 1.3f, 1f, .5f) : default); uv.Add(new((hue + .5f) / 32f, .5f)); return at.Count - 1; }
        public void Face(int a, int b, int c, Vector3 out_) { if (Vector3.Dot(Vector3.Cross(at[b] - at[a], at[c] - at[a]), out_) < 0f) (b, c) = (c, b); tri.Add(a); tri.Add(b); tri.Add(c); }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int hue, Vector3 out_) { int i = Dot(a, hue), j = Dot(b, hue), k = Dot(c, hue), l = Dot(d, hue); if (Woody(hue)) { Vector3 way = (b - a).sqrMagnitude > (c - b).sqrMagnitude ? b - a : c - b, side = Vector3.Cross(way, out_).normalized; way.Normalize(); float mine = Own(); foreach (int q in new[] { i, j, k, l }) wood[q] = new Vector4(Vector3.Dot(at[q] - a, way) + mine * 5f, Vector3.Dot(at[q] - a, side), 1f, mine); } Face(i, j, k, out_); Face(i, k, l, out_); }
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int hue) { Vector3 n = Vector3.Cross(b - a, c - a); if (n.sqrMagnitude < 1e-9f) n = Vector3.Cross(c - a, d - a); Quad(a, b, c, d, hue, n); Quad(a, b, c, d, hue, -n); }
        public void Box(Vector3 c, Vector3 size, int hue, Quaternion turn)
        {
            Vector3 x = turn * Vector3.right * size.x * .5f, y = turn * Vector3.up * size.y * .5f, z = turn * Vector3.forward * size.z * .5f;
            void Side(Vector3 n, Vector3 r, Vector3 u) => Quad(c + n - r - u, c + n - r + u, c + n + r + u, c + n + r - u, hue, n);
            Side(x, y, z); Side(-x, y, z); Side(y, x, z); Side(-y, x, z); Side(z, x, y); Side(-z, x, y);
        }
        public void Box(Vector3 c, Vector3 size, int hue) => Box(c, size, hue, Quaternion.identity);
        public void Rod(Vector3 a, Vector3 b, float ra, float rb, int hue, int sides = 7)
        {
            Quaternion q = Quaternion.FromToRotation(Vector3.up, (b - a).normalized); int first = at.Count;
            for (int k = 0; k < sides; k++) { float t = k * Mathf.PI * 2f / sides; Vector3 d = q * new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)); int q0 = Dot(a + d * ra, hue); Dot(b + d * rb, hue); if (Woody(hue)) { float own = Mathf.Repeat(first * .377f, 1f), round = t * Mathf.Max(ra, rb); wood[q0] = new Vector4(own * 5f, round, 1f, own); wood[q0 + 1] = new Vector4(own * 5f + (b - a).magnitude, round, 1f, own); } }
            for (int k = 0; k < sides; k++) { int i = first + k * 2, j = first + (k + 1) % sides * 2; Vector3 n = at[i] + at[j] - a * 2f; Face(i, i + 1, j + 1, n); Face(i, j + 1, j, n); }
            if (rb < .02f) return; int tip = Dot(b, hue); int ring = at.Count; for (int k = 0; k < sides; k++) Dot(at[first + k * 2 + 1], hue); for (int k = 0; k < sides; k++) Face(tip, ring + k, ring + (k + 1) % sides, b - a);
        }
        /// <summary>A turned shape: pairs of radius and height from the bottom up.</summary>
        public void Turned(Vector3 foot, int hue, int sides, params float[] line)
        {
            int first = at.Count, rings = line.Length / 2;
            for (int r = 0; r < rings; r++) for (int k = 0; k < sides; k++) { float t = k * Mathf.PI * 2f / sides; Dot(foot + new Vector3(Mathf.Cos(t) * line[r * 2], line[r * 2 + 1], Mathf.Sin(t) * line[r * 2]), hue); }
            for (int r = 0; r + 1 < rings; r++) for (int k = 0; k < sides; k++)
            {
                int q = (k + 1) % sides, a = first + r * sides, b = a + sides; float t = (k + .5f) * Mathf.PI * 2f / sides, dr = line[r * 2 + 2] - line[r * 2], dy = line[r * 2 + 3] - line[r * 2 + 1];
                Vector3 n = new Vector3(Mathf.Cos(t) * dy, -dr, Mathf.Sin(t) * dy); Face(a + k, b + k, b + q, n); Face(a + k, b + q, a + q, n);
            }
        }
        /// <summary>A hull: along = -1 at the stern, 1 at the bow.</summary>
        public void Hull(float length, float wide, float deep, float rise, float blunt, int skin, int band, int inside)
        {
            const int n = 12, m = 5; float half = length * .5f;
            float W(float t) => wide * .5f * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(t), t < 0f ? 2.2f + blunt * 3f : 2.2f)), .62f) + (t < 0f ? blunt * wide * .32f * -t * -t : 0f);
            float Top(float t) => rise * t * t * (t > 0f ? 1f : .6f); float Keel(float t) => -deep + (deep + rise * .55f) * Mathf.Pow(Mathf.Abs(t), 4.5f);
            Vector3 P(float t, float u, float thin) { float a = u * Mathf.PI * .5f, w = Mathf.Max(0f, W(t) - thin), top = Top(t), keel = Mathf.Min(top, Keel(t) + thin * 1.2f); return new(w * Mathf.Sin(a), Mathf.Lerp(top, keel, Mathf.Pow(Mathf.Cos(a), .75f)), t * (half - thin)); }
            for (int skinned = 0; skinned < 2; skinned++)
            {
                float thin = skinned == 0 ? 0f : .055f; int first = at.Count;
                for (int part = 0; part < 3; part++) // left band, belly, right band
                {
                    float u0 = part == 0 ? -1f : part == 1 ? -.74f : .74f, u1 = part == 0 ? -.74f : part == 1 ? .74f : 1f; int cuts = part == 1 ? m * 2 : 1, start = at.Count, hue = skinned == 1 ? inside : part == 1 ? skin : band;
                    for (int i = 0; i <= n; i++) for (int j = 0; j <= cuts; j++) Dot(P(i * 2f / n - 1f, Mathf.Lerp(u0, u1, j / (float)cuts), thin), hue);
                    for (int i = 0; i < n; i++) for (int j = 0; j < cuts; j++)
                    {
                        int a = start + i * (cuts + 1) + j, b = a + cuts + 1; Vector3 mid = (at[a] + at[b + 1]) * .5f, away = mid - new Vector3(0f, Top(0f) + .1f, mid.z * .8f); if (skinned == 1) away = -away; Face(a, a + 1, b + 1, away); Face(a, b + 1, b, away);
                    }
                }
            }
            for (int i = 0; i < n; i++) foreach (int side in new[] { -1, 1 }) // the rail
            {
                float a = i * 2f / n - 1f, b = (i + 1) * 2f / n - 1f; Vector3 p = P(a, side, -.03f), q = P(b, side, -.03f), r = P(b, side, .075f), s = P(a, side, .075f); Vector3 up = Vector3.up * .035f;
                Quad(p + up, q + up, r + up, s + up, Hue.PaleWood, Vector3.up); Quad(p + up, q + up, q - up, p - up, Hue.PaleWood, new Vector3(side, 0f, 0f)); Quad(s + up, r + up, r - up, s - up, Hue.PaleWood, new Vector3(-side, 0f, 0f));
            }
            if (blunt > 0f) { Vector3 l = P(-1f, -1f, 0f), k = P(-1f, 0f, 0f), r = P(-1f, 1f, 0f); int a = Dot(l, band), b = Dot(k, band), c = Dot(r, band); Face(a, b, c, Vector3.back); a = Dot(l, inside); b = Dot(k, inside); c = Dot(r, inside); Face(a, b, c, Vector3.forward); }
        }
        public Mesh Done(string name)
        {
            string path = $"{Home}/{name}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetUVs(1, wood); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); return mesh;
        }
    }

    static GameObject Set(Transform parent, Mesh mesh, Vector3 at, float turn, float size = 1f, bool solid = false)
    {
        var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f)); go.transform.localScale = Vector3.one * size;
        go.GetComponent<MeshFilter>().sharedMesh = mesh; go.GetComponent<MeshRenderer>().sharedMaterial = Palette(); if (solid) go.AddComponent<BoxCollider>(); return go;
    }

    static Mesh Rowboat(string name, int skin, int band)
    {
        var t = new Toy(); t.Hull(3.6f, 1.45f, .5f, .3f, .55f, skin, band, Hue.PaleWood);
        foreach (float z in new[] { -1f, -.05f, .85f }) t.Box(new Vector3(0f, -.08f, z), new Vector3(z > .5f ? .98f : 1.22f, .05f, .26f), Hue.Wood);
        for (int i = -2; i <= 2; i++) t.Box(new Vector3(i * .16f, -.36f, -.1f), new Vector3(.14f, .03f, 2f), Hue.Wood);
        foreach (int s in new[] { -1, 1 }) { t.Rod(new Vector3(s * .3f, .02f, -1.15f), new Vector3(s * .42f, .1f, 1.05f), .025f, .025f, Hue.Cream, 5); t.Box(new Vector3(s * .43f, .11f, 1.2f), new Vector3(.17f, .03f, .5f), Hue.Cream); t.Rod(new Vector3(s * .72f, .02f, .2f), new Vector3(s * .72f, .15f, .2f), .025f, .03f, Hue.Iron, 5); }
        t.Turned(new Vector3(.12f, -.33f, .45f), Hue.Rope, 9, .2f, 0f, .24f, .04f, .2f, .09f, .1f, .1f, .08f, .03f); return t.Done(name);
    }

    /// <summary>The slender sailing canoe of these waters, with a bamboo float on both sides.</summary>
    static Mesh Jukung(string name, int skin, int band, int sail, bool set)
    {
        var t = new Toy(); t.Hull(5.6f, .95f, .55f, .62f, 0f, skin, band, Hue.PaleWood);
        foreach (int s in new[] { -1, 1 })
        {
            t.Rod(new Vector3(s * 1.95f, -.22f, -2.1f), new Vector3(s * 1.95f, -.22f, 2.2f), .085f, .06f, Hue.Bamboo); t.Rod(new Vector3(s * 1.95f, -.22f, 2.2f), new Vector3(s * 1.9f, .02f, 2.65f), .06f, .03f, Hue.Bamboo);
            foreach (float z in new[] { -1.15f, 1.05f }) { t.Rod(new Vector3(0f, .16f, z), new Vector3(s * 1.2f, .3f, z), .05f, .045f, Hue.White); t.Rod(new Vector3(s * 1.2f, .3f, z), new Vector3(s * 1.95f, -.2f, z), .045f, .035f, Hue.White); t.Turned(new Vector3(s * 1.95f, -.32f, z), Hue.Rope, 7, .1f, 0f, .1f, .16f); }
        }
        foreach (float z in new[] { -1.6f, 0f }) t.Box(new Vector3(0f, -.05f, z), new Vector3(.74f, .05f, .28f), Hue.Wood);
        t.Turned(new Vector3(0f, .56f, 2.72f), band, 6, .05f, 0f, .11f, .08f, .06f, .2f, .005f, .3f);
        Vector3 foot = new(0f, -.3f, .95f), top = new(0f, 3.3f, .75f); t.Rod(foot, top, .055f, .04f, Hue.Wood);
        if (!set) { t.Rod(new Vector3(-.12f, .3f, 1.9f), new Vector3(.12f, .75f, -2.3f), .13f, .09f, sail); t.Rod(new Vector3(-.12f, .33f, 2.15f), new Vector3(.12f, .8f, -2.6f), .035f, .03f, Hue.Bamboo); return t.Done(name); }
        // A striped sail between two bamboo spars.
        Vector3 tack = new(.08f, .42f, 1.75f), high = new(.1f, 4.3f, -.7f), low = new(.7f, .95f, -2.35f); const int strips = 7, cuts = 5;
        for (int i = 0; i < strips; i++) for (int j = 0; j < cuts; j++)
        {
            Vector3 P(float u, float v) { Vector3 p = Vector3.Lerp(Vector3.Lerp(tack, high, u), Vector3.Lerp(tack, low, u), v); p.x += .45f * Mathf.Sin(v * Mathf.PI) * u; return p; }
            float a = i / (float)strips, b = (i + 1f) / strips, c = j / (float)cuts, d = (j + 1f) / cuts; t.Sheet(P(a, c), P(b, c), P(b, d), P(a, d), i % 2 == 0 ? sail : Hue.White);
        }
        t.Rod(tack + (tack - high) * .05f, high + (high - tack) * .03f, .035f, .025f, Hue.Bamboo); t.Rod(tack, low + (low - tack) * .04f, .035f, .025f, Hue.Bamboo); return t.Done(name);
    }

    static Mesh Lounger(string name, int hue)
    {
        var t = new Toy(); foreach (int s in new[] { -1, 1 }) { t.Box(new Vector3(s * .33f, .27f, 0f), new Vector3(.06f, .07f, 1.8f), Hue.White); foreach (float z in new[] { -.75f, .75f }) t.Box(new Vector3(s * .33f, .13f, z), new Vector3(.06f, .26f, .06f), Hue.White); }
        Quaternion up = Quaternion.Euler(-32f, 0f, 0f); t.Box(new Vector3(0f, .34f, -.28f), new Vector3(.62f, .09f, 1.24f), hue); t.Box(new Vector3(0f, .53f, .62f), new Vector3(.62f, .09f, .76f), hue, up); t.Box(new Vector3(0f, .7f, .76f), new Vector3(.46f, .1f, .24f), Hue.White, up); return t.Done(name);
    }

    static Mesh Buoy(string name)
    {
        var t = new Toy(); const int around = 16, sides = 7; int first = 0;
        for (int k = 0; k < around; k++) { int hue = k / 2 % 2 == 0 ? Hue.Red : Hue.White; for (int e = 0; e < 2; e++) for (int s = 0; s < sides; s++) { float a = (k + e) * Mathf.PI * 2f / around, b = s * Mathf.PI * 2f / sides; float r = .34f + .085f * Mathf.Cos(b); t.Dot(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, .085f * Mathf.Sin(b)), hue); } for (int s = 0; s < sides; s++) { int q = (s + 1) % sides, i = first + s, j = first + q; float a = (k + .5f) * Mathf.PI * 2f / around, b = (s + .5f) * Mathf.PI * 2f / sides; Vector3 n = new(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b)); t.Face(i, i + sides, j + sides, n); t.Face(i, j + sides, j, n); } first += sides * 2; }
        return t.Done(name);
    }

    /// <summary>Flags on a rope that sags between two points.</summary>
    static void Flags(Toy t, Vector3 a, Vector3 b, int seed, float sag = .55f)
    {
        int n = Mathf.Max(4, Mathf.RoundToInt((b - a).magnitude / .42f)); int[] hues = { Hue.Red, Hue.Cream, Hue.Blue, Hue.Yellow, Hue.Teal, Hue.Pink, Hue.Orange }; Vector3 P(float k) => Vector3.Lerp(a, b, k) + Vector3.down * sag * 4f * k * (1f - k);
        for (int i = 0; i < n; i++)
        {
            Vector3 p = P(i / (float)n), q = P((i + 1f) / n), way = (q - p).normalized; t.Rod(p, q, .012f, .012f, Hue.Rope, 3); Vector3 l = Vector3.Lerp(p, q, .1f), r = Vector3.Lerp(p, q, .9f), m = (l + r) * .5f + Vector3.down * .42f + Vector3.Cross(way, Vector3.up) * .05f * ((i * 7 + seed) % 5 - 2);
            t.Sheet(l, r, m, m, hues[(i + seed) % hues.Length]);
        }
    }

    static Mesh Washing(string name)
    {
        var t = new Toy(); foreach (int s in new[] { -1, 1 }) { t.Rod(new Vector3(s * 1.7f, 0f, 0f), new Vector3(s * 1.7f, 1.95f, 0f), .055f, .045f, Hue.DarkWood); t.Rod(new Vector3(s * 1.7f, 1.8f, -.35f), new Vector3(s * 1.7f, 1.8f, .35f), .035f, .035f, Hue.DarkWood, 5); }
        foreach (float z in new[] { -.3f, .3f }) t.Rod(new Vector3(-1.7f, 1.82f, z), new Vector3(1.7f, 1.82f, z), .01f, .01f, Hue.Rope, 3);
        void Cloth(float x, float z, float w, float h, int hue) { for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { Vector3 P(float u, float v) => new(x + u * w, 1.82f - v * h, z + .07f * v * Mathf.Sin(u * 7f + x * 3f)); t.Sheet(P(i / 3f, j / 3f), P((i + 1) / 3f, j / 3f), P((i + 1) / 3f, (j + 1) / 3f), P(i / 3f, (j + 1) / 3f), hue); } }
        void Shirt(float x, float z, int hue) { Cloth(x, z, .5f, .62f, hue); Cloth(x - .2f, z, .2f, .24f, hue); Cloth(x + .5f, z, .2f, .24f, hue); }
        Cloth(-1.5f, -.3f, 1f, 1.05f, Hue.White); Shirt(-.1f, -.3f, Hue.Sky); Cloth(.85f, -.3f, .6f, .75f, Hue.Pink); Cloth(-1.1f, .3f, .8f, .9f, Hue.Yellow); Shirt(.35f, .3f, Hue.Red); return t.Done(name);
    }

    /// <summary>A board under a small roof, with the island drawn on it and a few notes.</summary>
    static Mesh NoticeBoard(string name)
    {
        var t = new Toy(); foreach (int s in new[] { -1, 1 }) t.Rod(new Vector3(s * 1.05f, 0f, 0f), new Vector3(s * 1.05f, 2.15f, 0f), .08f, .07f, Hue.DarkWood);
        t.Box(new Vector3(0f, 1.35f, 0f), new Vector3(1.95f, 1.15f, .08f), Hue.PaleWood); t.Box(new Vector3(0f, 1.95f, 0f), new Vector3(2.1f, .09f, .14f), Hue.DarkWood); t.Box(new Vector3(0f, .76f, 0f), new Vector3(2.1f, .09f, .14f), Hue.DarkWood);
        foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 3; k++) t.Box(new Vector3(0f, 2.36f - k * .1f, s * (.1f + k * .17f)), new Vector3(2.6f, .05f, .24f), k % 2 == 0 ? Hue.Teal : Hue.Blue, Quaternion.Euler(s * 30f, 0f, 0f));
        t.Box(new Vector3(-.4f, 1.36f, -.05f), new Vector3(1f, .92f, .02f), Hue.Sky); t.Box(new Vector3(-.42f, 1.36f, -.064f), new Vector3(.66f, .5f, .02f), Hue.Green); t.Box(new Vector3(-.3f, 1.2f, -.066f), new Vector3(.4f, .36f, .02f), Hue.Green); t.Box(new Vector3(-.2f, 1.06f, -.07f), new Vector3(.26f, .1f, .02f), Hue.Cream); t.Box(new Vector3(-.42f, 1.38f, -.075f), new Vector3(.1f, .1f, .02f), Hue.Red, Quaternion.Euler(0f, 0f, 45f));
        t.Box(new Vector3(.4f, 1.58f, -.05f), new Vector3(.34f, .42f, .02f), Hue.White, Quaternion.Euler(0f, 0f, 4f)); t.Box(new Vector3(.74f, 1.45f, -.05f), new Vector3(.24f, .3f, .02f), Hue.Yellow, Quaternion.Euler(0f, 0f, -5f)); t.Box(new Vector3(.52f, 1.08f, -.05f), new Vector3(.44f, .3f, .02f), Hue.Pink, Quaternion.Euler(0f, 0f, -2f)); return t.Done(name);
    }
}
