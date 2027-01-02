using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// The arena in the settlement: a ring of earth with a low wall, stands on the north side, a place for each team and a gate
// to the road in the south, where the camera looks from. The fights themselves: ArenaMatch.
internal static partial class PulauPrototipe
{
    static readonly Vector2 ArenaAt = new(858, 852);
    /// <summary>Pixels of the plan: to the inside of the wall, and to the end of everything that belongs to it.</summary>
    const float ArenaRing = 52f, ArenaOut = 67f;
    /// <summary>The user only asked for the place. The matches (ArenaMatch) wait until they have said how those should go; until then the gate stands open.</summary>
    static readonly bool ArenaMatches = false;
    static readonly bool ArenaStands = true;
    static float ArenaAway(Vector2 p) => ArenaStands ? (p - ArenaAt).magnitude : 999f;

    /// <summary>The wood of the village, but cloth (second z below zero) flutters.</summary>
    static Material Fluttering()
    {
        string path = Home + "/M_Panji.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(homePaint); AssetDatabase.CreateAsset(m, path); }
        m.shader = homePaint.shader; m.CopyPropertiesFromMaterial(homePaint); m.SetFloat("_Flutter", .17f); m.enableInstancing = true; EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    static void Arena(Transform island, StringBuilder log)
    {
        if (!ArenaStands) return;
        var root = new GameObject("Arena").transform; root.SetParent(island, false);
        Vector3 middle = InWorld(ArenaAt, High(ArenaAt)); root.position = middle; float ring = ArenaRing * Metre;
        float low = 99f, high = -99f; for (int i = 0; i < 300; i++) { float a = i * 2.4f, r = ArenaOut * Mathf.Sqrt(i / 300f); float h = High(ArenaAt + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); low = Mathf.Min(low, h); high = Mathf.Max(high, h); }
        Vector3 D(float degrees) => new(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad)); // east 0, north 90, south 270
        GameObject Put(string name, Craft c, Vector3 at, float turn) => Made(root, name, c, middle + at, turn);
        void Solid(GameObject go, Vector3 centre, Vector3 size) { var b = go.AddComponent<BoxCollider>(); b.center = centre; b.size = size; }
        void Glow(GameObject go, Vector3 local, float size, bool real) => cosyLights.Add((go.transform.TransformPoint(local), size, real));

        // The marks on the ground.
        { var c = new Craft(1); c.ArenaMarks(ring); Put("Garis_Arena", c, Vector3.zero, 0f); }

        // The wall, open in the south.
        const float Gap = 9.5f; var face = new Shape(); var cap = new Shape(); var line = new List<(Vector3, Vector3)>(); const int cuts = 48;
        for (int i = 0; i <= cuts; i++) { Vector3 d = D(270f + Gap + (360f - 2f * Gap) * i / cuts); line.Add((middle + d * (ring + .2f), d)); }
        BrickWall(face, cap, line, .35f, .62f, .17f);
        for (int i = 0; i <= cuts; i += 6) BrickPost(face, cap, line[i].Item1, line[i].Item2, .35f, i is 0 or cuts ? 1.05f : .82f, i is 0 or cuts ? .3f : .25f);
        face.Put("Tembok_Arena", island, bricks, false); cap.Put("Tutup_Arena", island, caps, false);
        for (int i = 0; i < cuts; i++) { var g = new GameObject("Batas Arena"); g.transform.SetParent(root, false); Vector3 a = line[i].Item1, b = line[i + 1].Item1; g.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * 1.1f, Quaternion.LookRotation(b - a)); g.AddComponent<BoxCollider>().size = new Vector3(.36f, 2.6f, (b - a).magnitude + .06f); }

        // Flags: the west in the colour of the player's side, the east in that of the others.
        for (int i = 6; i < cuts; i += 6) { Vector3 d = line[i].Item2; int tone = Mathf.Abs(d.x) < .2f ? Tone.Yellow : d.x < 0f ? Tone.RoofTeal : Tone.CoralRed; var c = new Craft(i); c.ArenaFlag(tone); var flag = Put("Panji_Arena", c, d * (ring + .2f) + Vector3.up * .8f, 0f); flag.GetComponent<MeshRenderer>().sharedMaterial = Fluttering(); var mesh = flag.GetComponent<MeshFilter>().sharedMesh; var wide = mesh.bounds; wide.Expand(.7f); mesh.bounds = wide; EditorUtility.SetDirty(mesh); GameObjectUtility.SetStaticEditorFlags(flag, 0); }

        // The stands.
        for (float a = 28f; a < 154f; a += 14f) { Vector3 d = D(a + 7f); var c = new Craft((int)a); c.ArenaStand(ring + 1.45f, 7f); var go = Put("Tribun", c, d * (ring + 1.45f), 90f - (a + 7f)); Solid(go, new Vector3(0f, .19f, 0f), new Vector3(2.75f, .38f, .5f)); Solid(go, new Vector3(0f, .45f, .95f), new Vector3(3f, .9f, .6f)); }

        // A bench under a cloth for each team.
        foreach (int s in new[] { -1, 1 })
        {
            var c = new Craft(5); c.TeamTent(s < 0 ? Tone.RoofTeal : Tone.CoralRed); var go = Put("Bangku_Tim", c, new Vector3(s * (ring + 1.5f), 0f, 0f), s * 90f);
            Solid(go, new Vector3(0f, .2f, .1f), new Vector3(1.5f, .4f, .45f)); foreach (int x in new[] { -1, 1 }) Solid(go, new Vector3(x * 1.35f, 1f, .75f), new Vector3(.16f, 2f, .16f)); Glow(go, new Vector3(0f, 1.75f, .1f), .5f, true);
        }

        // The gate.
        GameObject gate; { var c = new Craft(7); c.ArenaGate(); gate = Put("Gerbang_Arena", c, new Vector3(0f, 0f, -ring - .35f), 0f); foreach (int x in new[] { -1, 1 }) { Solid(gate, new Vector3(x * 2.05f, 1.4f, 0f), new Vector3(.36f, 2.8f, .36f)); Glow(gate, new Vector3(x * 1.45f, 2.12f, -.05f), .6f, true); } }
        GameObject bars; { var c = new Craft(8); c.ArenaBars(); bars = Put("Pintu_Arena", c, new Vector3(0f, 0f, -ring - .2f), 0f); Solid(bars, new Vector3(0f, 1.2f, 0f), new Vector3(3.6f, 2.6f, .3f)); }
        var ask = new GameObject("Daftar Tanding").transform; ask.SetParent(root, false); ask.position = middle + new Vector3(0f, 0f, -ring - 1.3f);

        // Cover inside: logs and barrels.
        Vector3[] covers = { new(-2.7f, 3.7f, .85f), new(2.7f, -3.7f, .85f), new(2.7f, 3.7f, .7f), new(-2.7f, -3.7f, .7f) };
        foreach (Vector3 q in covers) { var c = new Craft((int)(q.x * 3f + q.y)); bool logs = q.z > .8f; if (logs) c.LogPile(); else c.Barrels(); var go = Put(logs ? "Tumpukan_Kayu" : "Tong_Arena", c, new Vector3(q.x, 0f, q.y), logs ? 24f : 0f); var b = go.AddComponent<CapsuleCollider>(); b.radius = q.z - .1f; b.height = 2.2f; b.center = Vector3.up * .3f; }

        // Flowers along the outside of the wall, towards the camera.
        { var c = new Craft(9); for (float a = 194f; a < 346f; a += 3.4f) { if (Mathf.Abs(a - 270f) < 14f) continue; int k = (int)((a - 194f) / 3.4f); c.Posy(D(a) * (ring + .62f + (k % 2) * .22f), (k / 3 % 3) switch { 0 => Tone.White, 1 => Tone.CoralPink, _ => Tone.Yellow }); } Put("Bunga_Arena", c, Vector3.zero, 0f); }
        foreach (int s in new[] { -1, 1 }) StreetLamp(root, "Lampu_Desa", middle + new Vector3(s * 3.4f, 0f, -ring - 1.5f), s < 0 ? 0f : 180f);

        if (!ArenaMatches) { Object.DestroyImmediate(bars); Object.DestroyImmediate(ask.gameObject); log.AppendLine($"arena: garis tengah {ring * 2f:0.0} m, tempat saja, gerbang terbuka"); return; }

        // Those who fight there.
        var moves = AssetDatabase.LoadAssetAtPath<AnimatorController>(Home + "/Gerak_Orang.controller"); var people = new List<ArenaFighter>();
        foreach (var (who, model, x, z) in new[] { ("Sari", "Female_Gardener_01A", -ring + 1f, 1.1f), ("Bayu", "Male_Cowboy_01A", ring - 1f, 1.1f), ("Joko", "Male_Worker_02B", ring - 1f, -1.1f) })
        {
            var go = Stand(root, Painted(At(Farmpack + "Characters/TFP_" + model + ".prefab")), middle + new Vector3(x, 0f, z), x < 0f ? 90f : -90f, Vector3.one * Grown, false); go.name = "Petarung_" + who;
            foreach (var b in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(b); var rig = go.GetComponentInChildren<Animator>(); if (rig == null) { log.AppendLine($"GAGAL arena: {model} tanpa Animator"); continue; }
            rig.runtimeAnimatorController = moves; rig.applyRootMotion = false; var f = go.AddComponent<ArenaFighter>(); f.who = who; f.rig = rig; people.Add(f); foreach (var r in go.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
        }
        var match = root.gameObject.AddComponent<ArenaMatch>(); match.radius = ring - .25f; match.gate = ask; match.barrier = bars; match.fighters = people.ToArray(); match.covers = covers;
        log.AppendLine($"arena: garis tengah {ring * 2f:0.0} m, beda tinggi tanah {high - low:0.00} m, {people.Count} petarung, {root.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)} segitiga");
    }

    sealed partial class Craft
    {
        void Disc(Vector3 c, float rx, float rz, float turn, int tone, int sides = 14) { Quaternion q = Quaternion.Euler(0f, turn, 0f); Face(Vector3.up, tone, Enumerable.Range(0, sides).Select(i => { float a = i * Mathf.PI * 2f / sides; return (c + q * new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz), .3f); }).ToArray()); }
        void Stripe(float r0, float r1, float from, float to, float up, int tone) { int n = Mathf.Max(2, Mathf.CeilToInt((to - from) / 6f)); Vector3 P(float r, int i) => Dir(Mathf.Lerp(from, to, i / (float)n)) * r + Vector3.up * up; for (int i = 0; i < n; i++) Face(Vector3.up, tone, (P(r0, i), .3f), (P(r1, i), .3f), (P(r1, i + 1), .3f), (P(r0, i + 1), .3f)); }
        /// <summary>A paw, flat on the ground: r = its half height.</summary>
        void Paw(Vector3 c, float r, int tone) { Disc(c - V(0f, 0f, r * .28f), r * .56f, r * .46f, 0f, tone); for (int i = 0; i < 4; i++) { float a = (i - 1.5f) * 34f; Disc(c + Quaternion.Euler(0f, a, 0f) * V(0f, 0f, r * (i is 1 or 2 ? .68f : .56f)) - V(0f, 0f, r * .12f), r * .19f, r * .26f, a, tone, 10); } }
        public void ArenaMarks(float ring)
        {
            const float up = .045f; Stripe(ring - .55f, ring - .43f, 0f, 360f, up, Tone.Cream); Stripe(2f, 2.14f, 0f, 360f, up, Tone.Cream); Paw(V(0f, up, 0f), 1.35f, Tone.Cream);
            foreach (int s in new[] { -1, 1 }) { for (float z = 2.7f; z < ring - 1.2f; z += 1.1f) Face(Vector3.up, Tone.Cream, (V(-.06f, up, s * z), .3f), (V(.06f, up, s * z), .3f), (V(.06f, up, s * (z + .6f)), .3f), (V(-.06f, up, s * (z + .6f)), .3f)); }
        }
        public void ArenaFlag(int tone)
        {
            Beam(V(0f, 0f, 0f), V(0f, 2.3f, 0f), .09f, .09f, Vector3.back, Tone.Timber); Ball(V(0f, 2.36f, 0f), .085f, Tone.Brass, 7, 1f); Beam(V(-.08f, 2.12f, -.03f), V(.62f, 2.12f, -.03f), .055f, .05f, Vector3.back, Tone.Dark);
            // The cloth hangs in soft folds and ends in two points.
            Vector3 P(float x, float y) => V(.06f + x * .52f, 2.08f - y, -.04f - .045f * Mathf.Sin(x * 7f + y * 2f) * (.4f + y)); const int n = 8, parts = 9; int cloth = at.Count; float End(float x) => 1.02f - .2f * (1f - Mathf.Abs(x * 2f - 1f));
            for (int i = 0; i < n; i++) for (int k = 0; k < parts; k++) { float a = i / (float)n, b = (i + 1f) / n; Vector3 A = P(a, End(a) * k / parts), B = P(b, End(b) * k / parts), C = P(b, End(b) * (k + 1) / parts), D = P(a, End(a) * (k + 1) / parts); int t = k / 3 == 1 ? Tone.Cream : tone; float v = .24f + .02f * k; Face(Vector3.back, t, (A, v), (B, v), (C, v + .05f), (D, v + .05f)); Face(Vector3.forward, t, (A, v + .2f), (B, v + .2f), (C, v + .25f), (D, v + .25f)); }
            for (int i = cloth; i < at.Count; i++) { float down = Mathf.Clamp01((2.08f - at[i].y) / 1.02f); wood[i] = new Vector4((at[i].x - .06f) / .52f, down, -Mathf.Max(.002f, Mathf.Pow(down, 1.3f)), 0f); }
        }
        /// <summary>Two rows to sit on; the front looks at the ring. r = how far the first row is from the middle.</summary>
        public void ArenaStand(float r, float half)
        {
            float W(float z) => Mathf.Tan(half * Mathf.Deg2Rad) * (r + z) - .02f;
            for (int row = 0; row < 2; row++)
            {
                float z = row * .95f, h = .36f + row * .4f; for (int i = 0; i < 3; i++) Box(V(0f, h, z - .17f + i * .17f), V(W(z - .17f + i * .17f), 0f, 0f), V(0f, .035f, 0f), V(0f, 0f, .075f), Tone.Plank, .24f + .05f * R());
                foreach (int s in new[] { -1, 0, 1 }) Box(V(s * (W(z) - .22f), h * .5f - .02f, z), V(.07f, 0f, 0f), V(0f, h * .5f, 0f), V(0f, 0f, .19f), Tone.Dark);
                if (row == 1) for (int i = 0; i < 2; i++) Box(V(0f, .4f, .5f + i * .17f), V(W(.55f), 0f, 0f), V(0f, .03f, 0f), V(0f, 0f, .075f), Tone.Deck, .3f);
            }
        }
        public void TeamTent(int tone)
        {
            Bench(V(0f, 0f, .1f)); foreach (int s in new[] { -1, 1 }) { Beam(V(s * 1.35f, 0f, .75f), V(s * 1.35f, 2.1f, .75f), .11f, .11f, Vector3.back, Tone.Timber); Beam(V(s * 1.35f, 2.05f, .78f), V(s * 1.35f, 1.78f, -.75f), .08f, .08f, Vector3.right, Tone.Timber); }
            Beam(V(-1.45f, 2.08f, .75f), V(1.45f, 2.08f, .75f), .09f, .09f, Vector3.back, Tone.Timber); const int n = 9;
            for (int i = 0; i < n; i++) { float a = -1.45f + 2.9f * i / n, b = -1.45f + 2.9f * (i + 1) / n; int t = i % 2 == 0 ? tone : Tone.Cream; Vector3 A = V(a, 2.14f, .85f), B = V(b, 2.14f, .85f), C = V(b, 1.84f, -.8f), D = V(a, 1.84f, -.8f), d = V(0f, -.2f, -.02f); Face(Vector3.up, t, (A, .2f), (B, .2f), (C, .28f), (D, .28f)); Face(Vector3.down, t, (A, .75f), (B, .75f), (C, .7f), (D, .7f)); Vector3 m = (C + D) * .5f + d * 1.35f; Face(Vector3.back, t, (D, .3f), (C, .3f), (C + d, .36f), (m, .4f), (D + d, .36f)); }
            Ball(V(0f, 1.75f, .1f), .09f, Tone.Lit, 8, 1f); Beam(V(0f, 1.82f, .1f), V(0f, 1.98f, .1f), .02f, .02f, Vector3.back, Tone.Dark);
        }
        public void ArenaGate()
        {
            foreach (int s in new[] { -1, 1 })
            {
                Beam(V(s * 2.05f, 0f, 0f), V(s * 2.05f, 2.75f, 0f), .24f, .24f, Vector3.back, Tone.Timber); Box(V(s * 2.05f, .12f, 0f), V(.2f, 0f, 0f), V(0f, .14f, 0f), V(0f, 0f, .2f), Tone.Stone, .25f); Beam(V(s * 2.05f, 2.05f, 0f), V(s * 1.45f, 2.62f, 0f), .12f, .12f, Vector3.back, Tone.Dark);
                Beam(V(s * 1.45f, 2.3f, -.05f), V(s * 1.45f, 2.6f, -.05f), .02f, .02f, Vector3.back, Tone.Dark); Ball(V(s * 1.45f, 2.12f, -.05f), .13f, Tone.Lit, 8, 1.1f); Box(V(s * 1.45f, 2.29f, -.05f), V(.12f, 0f, 0f), V(0f, .025f, 0f), V(0f, 0f, .12f), Tone.Dark);
                for (int k = 0; k < 3; k++) Posy(V(s * (2.05f + .3f * (k - 1)), .0f, -.38f), k == 1 ? Tone.CoralPink : Tone.White);
            }
            Beam(V(-2.45f, 2.72f, 0f), V(2.45f, 2.72f, 0f), .2f, .22f, Vector3.back, Tone.Timber); Beam(V(-2.2f, 3.02f, 0f), V(2.2f, 3.02f, 0f), .1f, .12f, Vector3.back, Tone.Dark);
            // The sign: a shield with a paw.
            (float x, float y)[] rim = { (-.62f, .5f), (0f, .6f), (.62f, .5f), (.62f, -.1f), (.36f, -.5f), (0f, -.7f), (-.36f, -.5f), (-.62f, -.1f) }; foreach (int f in new[] { -1, 1 }) { Vector3 n = V(0f, 0f, f); Face(n, Tone.Dark, rim.Select(p => (V(p.x * 1.12f, 2.95f + p.y * 1.12f, f * .14f), .25f)).ToArray()); Face(n, Tone.Cream, rim.Select(p => (V(p.x, 2.95f + p.y, f * .155f), .2f)).ToArray()); void Spot(float x, float y, float rx, float ry) => Face(n, Tone.CoralRed, Enumerable.Range(0, 12).Select(i => (V(x + Mathf.Cos(i * Mathf.PI / 6f) * rx, 2.95f + y + Mathf.Sin(i * Mathf.PI / 6f) * ry, f * .165f), .3f)).ToArray()); Spot(0f, -.18f, .24f, .19f); Spot(-.3f, .07f, .08f, .11f); Spot(-.11f, .22f, .085f, .12f); Spot(.11f, .22f, .085f, .12f); Spot(.3f, .07f, .08f, .11f); }
            for (int i = 0; i < rim.Length; i++) { var a = rim[i]; var b = rim[(i + 1) % rim.Length]; Vector3 A = V(a.x * 1.12f, 2.95f + a.y * 1.12f, -.14f), B = V(b.x * 1.12f, 2.95f + b.y * 1.12f, -.14f), d = V(0f, 0f, .28f); Face((A + B) * .5f - V(0f, 2.95f, -.14f), Tone.Dark, (A, .4f), (B, .4f), (B + d, .5f), (A + d, .5f)); }
        }
        public void ArenaBars()
        {
            foreach (int s in new[] { -1, 1 }) { for (int i = 0; i < 6; i++) { float x = s * (.12f + i * .29f), top = 1f + .12f * Mathf.Sin(i / 5f * Mathf.PI); Beam(V(x, .06f, 0f), V(x, top, 0f), .17f, .06f, Vector3.back, Tone.Plank); } Beam(V(s * .05f, .32f, -.06f), V(s * 1.68f, .32f, -.06f), .11f, .05f, Vector3.back, Tone.Dark); Beam(V(s * .05f, .78f, -.06f), V(s * 1.68f, .78f, -.06f), .11f, .05f, Vector3.back, Tone.Dark); }
        }
        public void LogPile()
        {
            void Log(float x, float y, float r) { Vector3 a = V(x, y, -.62f), b = V(x, y, .62f); Tube(new[] { a, b }, new[] { r, r }, 9, Tone.Brown, .62f, .2f, false); foreach (Vector3 e in new[] { a, b }) { Vector3 n = V(0f, 0f, e.z); Face(n, Tone.Plank, Enumerable.Range(0, 9).Select(i => (e + V(Mathf.Cos(i * .698f) * r, Mathf.Sin(i * .698f) * r, 0f), .25f)).ToArray()); Face(n, Tone.Timber, Enumerable.Range(0, 9).Select(i => (e + n.normalized * .006f + V(Mathf.Cos(i * .698f) * r * .5f, Mathf.Sin(i * .698f) * r * .5f, 0f), .3f)).ToArray()); } }
            for (int i = 0; i < 3; i++) Log((i - 1) * .43f, .21f, .21f); for (int i = 0; i < 2; i++) Log((i - .5f) * .43f, .575f, .205f); Log(0f, .93f, .19f);
        }
        public void Barrels()
        {
            void One(Vector3 p, float s) { Round(p, Tone.Timber, 12, .27f * s, 0f, .33f * s, .22f * s, .345f * s, .42f * s, .33f * s, .62f * s, .27f * s, .84f * s, .24f * s, .84f * s, .23f * s, .79f * s, .001f, .79f * s); foreach (float h in new[] { .16f, .66f }) Round(p, Tone.Iron, 12, .322f * s, h * s, .338f * s, h * s, .342f * s, (h + .07f) * s, .326f * s, (h + .07f) * s); }
            One(V(-.3f, 0f, .12f), 1.12f); One(V(.36f, 0f, .2f), 1f); One(V(.06f, 0f, -.36f), .86f);
        }
    }
}
