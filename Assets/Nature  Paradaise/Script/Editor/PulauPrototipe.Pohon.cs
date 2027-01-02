using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Our own trees: only the small ones that come up by themselves on the soil of the farm. All big trees are those of the pack. Their shapes come from mesh/World/PohonPulau (made by Sumber~/pohon.js);
// each is brought to the height of the tree it replaces, so that everything that plants trees can go on as before.
internal static partial class PulauPrototipe
{
    const string TreeHome = Root + "/mesh/World/PohonPulau/";
    static readonly Dictionary<string, GameObject> ownTrees = new();
    static readonly Dictionary<string, string> TreeKind = new() { ["P_OakTree_07_Summer"] = "Rindang", ["P_OakTree_02_Summer"] = "Tinggi", ["P_BirchTree_06_Summer"] = "Tinggi", ["P_BirchTree_02_Summer"] = "Ramping", ["P_BirchTree_07_Summer"] = "Muda", ["P_FirTree_01_Summer"] = "Cemara" };
    /// <summary>Metres at size one: what the makers of this map count on.</summary>
    static readonly Dictionary<string, float> TreeTall = new() { ["Rindang"] = 7.6f, ["Tinggi"] = 8.6f, ["Ramping"] = 7.2f, ["Muda"] = 5.6f, ["Cemara"] = 13f };

    /// <summary>The greens of the old trees, measured in the picture of the wood: lime, middle green, deep green, fir.</summary>
    static readonly Dictionary<string, (string deep, string light)> TreeGreen = new() { ["Ramping"] = ("789A2A", "ABCD3E"), ["Muda"] = ("789A2A", "ABCD3E"), ["Tinggi"] = ("5F8C34", "95BE4A"), ["Rindang"] = ("417A46", "6DB066"), ["Cemara"] = ("4C6E32", "84AC4C") };

    static Mesh TreeShape(string name)
    {
        string file = Path.GetFullPath(TreeHome + "Pohon_" + name + ".bytes"); using var r = new BinaryReader(File.OpenRead(file)); int n = r.ReadInt32(), t = r.ReadInt32(); var at = new Vector3[n]; var up = new Vector3[n]; var color = new Color[n];
        for (int i = 0; i < n; i++) { at[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); up[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); Color c = new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 1f); c = c.linear; color[i] = new Color(c.r, c.g, c.b, r.ReadSingle()); }
        var tri = new int[t]; for (int i = 0; i < t; i++) tri[i] = r.ReadInt32();
        var mesh = Kept("Pohon_" + name); mesh.SetVertices(at); mesh.SetNormals(up); mesh.SetColors(color); mesh.SetTriangles(tri, 0); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh); return mesh;
    }

    static Material TreePaint(string name, Color deep, Color light)
    {
        string path = $"{Home}/M_Pohon_{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var shader = Shader.Find("Nature Paradise/World/Island Tree"); if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader; m.enableInstancing = true; m.SetColor("_Deep", deep); m.SetColor("_Light", light); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    /// <summary>A tree of this kind: "Rindang", "Tinggi", "Ramping", "Muda" or "Cemara"; with another name and colours a blossom tree.</summary>
    static GameObject OwnTree(string kind, string name = null, Color deep = default, Color light = default)
    {
        name ??= kind; if (ownTrees.TryGetValue(name, out var made) && made != null) return made;
        var root = new GameObject("Pohon " + name); if (name == kind) { ColorUtility.TryParseHtmlString("#" + TreeGreen[kind].deep, out deep); ColorUtility.TryParseHtmlString("#" + TreeGreen[kind].light, out light); light.a = 0f; } Material paint = TreePaint(name == kind ? "Hijau " + kind : name, deep, light); var near = TreeShape(kind); float size = TreeTall[kind] / near.bounds.max.y; var parts = new List<Renderer>();
        foreach (var (part, mesh) in new[] { ("Dekat", near), ("Jauh", TreeShape(kind + "_Jauh")) }) { var go = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root.transform, false); go.transform.localScale = Vector3.one * size; go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = paint; parts.Add(r); }
        var lod = root.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.16f, new[] { parts[0] }), new LOD(.004f, new[] { parts[1] }) }); lod.RecalculateBounds();
        made = PrefabUtility.SaveAsPrefabAsset(root, $"{Home}/Pohon {name}.prefab"); Object.DestroyImmediate(root); ownTrees[name] = made; return made;
    }

    static GameObject OwnTreeFor(string packName) => TreeKind.TryGetValue(packName, out string kind) ? OwnTree(kind) : null;
    static GameObject BlossomTree() => OwnTree("Muda", "Bunga Merah Muda", new Color(.62f, .2f, .42f, 1f), new Color(1f, .66f, .82f, 1f));

    /// <summary>The fellable tree of the game with our tree as its looks: same axe, same wood, same stump.</summary>
    static GameObject FellableTree(string packName)
    {
        string from = $"{Root}/Resources/Prefabs/Trees/{packName}_Interactive.prefab", to = $"{Home}/Tebang {TreeKind[packName]}.prefab"; var source = AssetDatabase.LoadAssetAtPath<GameObject>(from); if (source == null) return null;
        var copy = Object.Instantiate(source); copy.name = "Tebang " + TreeKind[packName]; copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var tree = copy.GetComponentInChildren<WorldTree>(true); Transform old = null; Set(tree, s => old = (Transform)s.FindProperty("standingVisual").objectReferenceValue);
        float scale = old != null && old != tree.transform ? old.localScale.y : 1f; var look = (GameObject)Object.Instantiate(OwnTreeFor(packName)); look.name = "Rupa"; look.transform.SetParent(tree.transform, false); look.transform.localPosition = Vector3.zero; look.transform.localScale = Vector3.one * Mathf.Max(.1f, scale) * .8f;
        if (old != null && old != tree.transform) Object.DestroyImmediate(old.gameObject);
        Set(tree, s => { s.FindProperty("standingVisual").objectReferenceValue = look.transform; s.FindProperty("highlightRenderers").arraySize = 0; });
        var made = PrefabUtility.SaveAsPrefabAsset(copy, to); Object.DestroyImmediate(copy); return made;
    }

    // ---- The deck along the edge of the lily pond ----

    static List<Vector2> lilyWalk; const float LilyDeckHalf = 4.2f, LilyDeckHigh = .52f;
    /// <summary>The middle of the deck: along the northern and eastern shore, half over the water.</summary>
    static List<Vector2> LilyWalk()
    {
        if (lilyWalk != null) return lilyWalk; Vector2 middle = new(145f, 623f); var shore = Even(Curve(Lily, true), 1.5f).SkipWhile(p => p.x < 124f || p.y > middle.y).TakeWhile(p => p.y < 637f).ToList(); var line = new List<Vector2>();
        for (int i = 0; i < shore.Count; i++) { Vector2 way = (shore[Mathf.Min(i + 3, shore.Count - 1)] - shore[Mathf.Max(i - 3, 0)]).normalized, inward = new(-way.y, way.x); if (Vector2.Dot(inward, middle - shore[i]) < 0f) inward = -inward; line.Add(shore[i] + inward * 2.2f); }
        for (int k = 0; k < 8; k++) for (int i = 1; i + 1 < line.Count; i++) line[i] = (line[i - 1] + line[i] * 2f + line[i + 1]) * .25f; return lilyWalk = Even(line, 1f);
    }
    /// <summary>Pixels to the edge of that deck; below zero on it.</summary>
    static float LilyDeckAway(Vector2 p) { if (p.x < 95f || p.x > 215f || p.y < 560f || p.y > 675f) return 60f; var l = LilyWalk(); float d = 60f; for (int i = 0; i + 1 < l.Count; i += 2) d = Mathf.Min(d, Away(p, l[i], l[Mathf.Min(i + 2, l.Count - 1)])); return d - LilyDeckHalf; }
    /// <summary>The bank behind the deck comes down to it gently enough to walk.</summary>
    static float OnLilyDeck(Vector2 p, float h) { float d = LilyDeckAway(p); return d > 15f ? h : Mathf.Min(h, Mathf.Lerp(LilyDeckHigh - .16f, FarmHigh + .1f, Smooth(-.5f, 15f, d))); }

    static void LilyDeck(Transform root)
    {
        var line = LilyWalk(); var c = new Craft(615); float wide = LilyDeckHalf * Metre, top = LilyDeckHigh; Vector3 At(int i) => InWorld(line[Mathf.Clamp(i, 0, line.Count - 1)], top); Vector3 Way(int i) { Vector3 w = At(i + 2) - At(i - 2); w.y = 0f; return w.normalized; }
        Vector3 pond = InWorld(new Vector2(145f, 623f), top); float InSide(int i) => Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, Way(i)), pond - At(i)));
        c.grain = 6f; // Boards across, each a little different, as broad on the outer side as the curve asks for.
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector3 m = (At(i) + At(i + 1)) * .5f, way = Way(i), side = Vector3.Cross(Vector3.up, way), a = Vector3.Cross(Vector3.up, Way(i - 1) + Way(i)).normalized, b = Vector3.Cross(Vector3.up, Way(i + 1) + Way(i)).normalized; float longer = wide + .05f * (c.R() - .5f), v = .2f + .2f * c.R(), y = .012f * c.R();
            Vector3 p = At(i) + Vector3.up * y, q = At(i + 1) + Vector3.up * y, gap = way * .008f; c.Face(Vector3.up, Tone.Board, (p - a * longer + gap, v), (q - b * longer - gap, v), (q + b * longer - gap, v), (p + a * longer + gap, v));
            foreach (int s in new[] { -1, 1 }) { Vector3 e = p + a * s * longer + gap, f = q + b * s * longer - gap; c.Face(side * s, Tone.Board, (e, v), (f, v), (f + Vector3.down * .07f, v + .35f), (e + Vector3.down * .07f, v + .35f)); }
        }
        c.grain = -1f; // A beam under both edges, short posts on the side of the water with a rope that hangs between them.
        int step = Mathf.Max(6, Mathf.RoundToInt((line.Count - 1) / Mathf.Max(1f, Mathf.Round((line.Count - 1) * Metre / 2.1f)))); Vector3 before = default; bool had = false;
        for (int i = 0; i + 1 < line.Count; i += 4) { int j = Mathf.Min(i + 4, line.Count - 1); foreach (int s in new[] { -1, 1 }) { Vector3 x = Vector3.Cross(Vector3.up, Way(i)) * s * (wide - .1f), z = Vector3.Cross(Vector3.up, Way(j)) * s * (wide - .1f); c.Beam(At(i) + x + Vector3.down * .15f, At(j) + z + Vector3.down * .15f, .14f, .12f, x.normalized, Tone.Timber, .4f); } }
        for (int i = 0; i < line.Count; i += step)
        {
            Vector3 x = Vector3.Cross(Vector3.up, Way(i)) * InSide(i), p = At(i) + x * (wide + .05f), o = At(i) - x * (wide - .12f); c.Round(p + Vector3.down * 1.9f, Tone.Timber, 8, .1f, 0f, .095f, 2.35f, .08f, 2.4f, .001f, 2.43f); c.Round(o + Vector3.down * 1f, Tone.Timber, 7, .09f, 0f, .085f, .9f); Vector3 tie = p + Vector3.up * .38f; c.Round(p + Vector3.up * .33f, Tone.Rope, 8, .1f, 0f, .125f, .02f, .125f, .07f, .1f, .09f);
            if (had) { Vector3 last = before; for (int k = 1; k <= 5; k++) { float t = k / 5f; Vector3 now = Vector3.Lerp(before, tie, t) + Vector3.down * .16f * Mathf.Sin(t * Mathf.PI); c.Beam(last, now, .035f, .035f, Vector3.up, Tone.Rope, .35f); last = now; } } before = tie; had = true;
        }
        Shown(root, "Dek Pinggir Kolam", c.Keep("Dek_Pinggir_Kolam"), homePaint).receiveShadows = true; root.Find("Dek Pinggir Kolam").GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        for (int i = 0; i + 1 < line.Count; i += 5)
        {
            int j = Mathf.Min(i + 5, line.Count - 1); Vector3 a = At(i), b = At(j); if ((b - a).magnitude < .05f) continue; var floor = new GameObject("Lantai Dek (tidak terlihat)"); floor.transform.SetParent(root, false); floor.transform.SetPositionAndRotation((a + b) * .5f + Vector3.down * .1f, Quaternion.LookRotation(b - a)); floor.AddComponent<BoxCollider>().size = new Vector3(wide * 2f + .1f, .2f, (b - a).magnitude + .35f);
        }
    }

    static Material brightLily;
    /// <summary>The leaves of the water plants are painted very dark; on our ponds they get more light.</summary>
    static void Brighten(GameObject plant)
    {
        foreach (var r in plant.GetComponentsInChildren<Renderer>()) r.sharedMaterials = r.sharedMaterials.Select(m =>
        {
            if (m == null || m.name != "Rawa") return m; string path = Home + "/M_Rawa_Cerah.mat"; if (brightLily == null) { brightLily = AssetDatabase.LoadAssetAtPath<Material>(path); if (brightLily == null) { brightLily = new Material(m); AssetDatabase.CreateAsset(brightLily, path); } brightLily.CopyPropertiesFromMaterial(m); brightLily.SetColor("_BaseColor", new Color(1.55f, 1.7f, 1.35f)); brightLily.EnableKeyword("_EMISSION"); brightLily.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; brightLily.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); brightLily.SetColor("_EmissionColor", new Color(.3f, .36f, .24f)); brightLily.SetFloat("_Smoothness", .12f); EditorUtility.SetDirty(brightLily); AssetDatabase.SaveAssetIfDirty(brightLily); } return brightLily;
        }).ToArray();
    }
}
