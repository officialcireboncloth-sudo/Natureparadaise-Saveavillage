using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Trees of one kind of paint (pink ones and fruit trees too), and where leaves fall, butterflies fly and fodder grows.
internal static partial class PulauPrototipe
{
    static readonly List<Vector3> crowns = new(), pinks = new();

    /// <summary>A birch of Pulau C with leaves of another colour, in the same shader; with fruit if a hue is given.</summary>
    static GameObject Coloured(string name, GameObject from, Color a, Color b, Color tint, Color tint2, int fruit = -1)
    {
        var copy = Object.Instantiate(from); copy.name = name; Material leaf = null;
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(m =>
        {
            if (!m.shader.name.Contains("Leaf")) return m; string at = $"{Home}/M_Daun {name}.mat"; leaf = AssetDatabase.LoadAssetAtPath<Material>(at); if (leaf == null) { leaf = new Material(m); AssetDatabase.CreateAsset(leaf, at); }
            leaf.shader = m.shader; leaf.CopyPropertiesFromMaterial(m); leaf.SetColor("_BaseAlbedoColor", a); leaf.SetColor("_SecondColor", b); leaf.SetColor("_BaseAlbedoColor2", b); leaf.SetColor("_TintColor", tint); leaf.SetColor("_TintColor2", tint2); EditorUtility.SetDirty(leaf); AssetDatabase.SaveAssetIfDirty(leaf); return leaf;
        }).ToArray();
        if (fruit >= 0)
        {
            // Fruit hangs among the outer leaves of the lower crown.
            var crown = copy.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers.First(r => r.sharedMaterials.Contains(leaf)); var mesh = crown.GetComponent<MeshFilter>().sharedMesh; int part = System.Array.IndexOf(crown.sharedMaterials, leaf);
            using var open = MeshUtility.AcquireReadOnlyMeshData(mesh); using var at = new Unity.Collections.NativeArray<Vector3>(open[0].vertexCount, Unity.Collections.Allocator.TempJob); open[0].GetVertices(at); using var tri = new Unity.Collections.NativeArray<int>(open[0].GetSubMesh(part).indexCount, Unity.Collections.Allocator.TempJob); open[0].GetIndices(tri, part);
            var leaves = tri.ToArray().Distinct().Select(i => copy.transform.InverseTransformPoint(crown.transform.TransformPoint(at[i]))).ToList(); float low = leaves.Min(p => p.y), high = leaves.Max(p => p.y), wide = leaves.Max(p => new Vector2(p.x, p.z).magnitude);
            var random = new System.Random(fruit * 7 + 3); var t = new Toy(); var hung = new List<Vector3>(); float big = wide * .062f;
            for (int i = 0; i < 4000 && hung.Count < 26; i++)
            {
                Vector3 p = leaves[random.Next(leaves.Count)]; float up = (p.y - low) / (high - low); if (up > .75f || new Vector2(p.x, p.z).magnitude < wide * .45f || hung.Any(q => (q - p).sqrMagnitude < wide * wide * .05f)) continue;
                p += new Vector3(p.x, 0f, p.z).normalized * big * .6f; hung.Add(p); t.Turned(p, fruit, 7, .001f, -big, big * .75f, -big * .68f, big, 0f, big * .75f, big * .62f, .001f, big * .8f);
            }
            var go = new GameObject("Buah", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(copy.transform, false); go.GetComponent<MeshFilter>().sharedMesh = t.Done("Buah_" + name.Replace(' ', '_')); var fr = go.GetComponent<MeshRenderer>(); fr.sharedMaterial = Palette(); fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lod = copy.GetComponentInChildren<LODGroup>(); var levels = lod.GetLODs(); for (int i = 0; i < Mathf.Min(2, levels.Length); i++) levels[i].renderers = levels[i].renderers.Append(fr).ToArray(); lod.SetLODs(levels);
        }
        var made = PrefabUtility.SaveAsPrefabAsset(copy, $"{Home}/Pohon {name}.prefab"); Object.DestroyImmediate(copy); return made;
    }

    static GameObject Birch(string name) => AssetDatabase.LoadAssetAtPath<TerrainData>(Root + "/Map/TerrainData/Pulau_C/Terrain_Pulau_C_R10.asset").treePrototypes.Select(t => t.prefab).First(p => p != null && p.name == name);
    static GameObject PinkTree() => Coloured("Merah Muda", Birch("P_BirchTree_07_Summer"), new Color(.88f, .36f, .66f), new Color(.72f, .25f, .55f), new Color(1f, .84f, 1f), new Color(.6f, .46f, .6f));
    static GameObject LimeTree() => Coloured("Limau", Birch("P_BirchTree_06_Summer"), new Color(.34f, .56f, .12f), new Color(.24f, .47f, .14f), new Color(.99f, 1f, .54f), new Color(.54f, .55f, .35f));
    static GameObject FruitTree(string name, int hue) => Coloured(name, Birch("P_BirchTree_07_Summer"), new Color(.24f, .47f, .11f), new Color(.15f, .38f, .13f), new Color(.99f, 1f, .54f), new Color(.54f, .55f, .35f), hue);

    static void GroveLife(Transform island, StringBuilder log)
    {
        var data = island.GetComponentInChildren<Terrain>().terrainData; var g = island.gameObject.AddComponent<Grove>(); g.area = new Rect(Origin.x, Origin.z, data.size.x, data.size.z);
        g.trees.AddRange(crowns); g.blossoms.AddRange(pinks);
        foreach (var l in flowers.Values) foreach (var (prefab, at, _, size) in l) if (prefab.name.StartsWith("Bunga") || prefab.name.StartsWith("Daisy")) { Bounds b = prefab.GetComponentInChildren<MeshFilter>().sharedMesh.bounds; g.flowers.Add(at + Vector3.up * b.max.y * size * .92f); }

        // Fodder: tufts at the edges of the meadow, some close together so that a sweep of the sickle takes several.
        var fodder = new GameObject("Rumput Pakan (muncul saat main)").AddComponent<WildFodder>(); fodder.transform.SetParent(island, false); fodder.grass = AssetDatabase.LoadAssetAtPath<ItemSO>(Root + "/Resources/Items/Materials/Grass.asset");
        fodder.clump = FodderClump(); var random = new System.Random(4099); float R() => (float)random.NextDouble(); var groups = new List<Vector2>(); Physics.SyncTransforms();
        // Nothing in the way of the hand, and nothing in front of it for the camera, which looks from the south.
        bool Seen(Vector2 p) { Vector3 at = InWorld(p, High(p)); return !Physics.OverlapSphere(at + Vector3.up * .9f, .75f).Any(c => c is not TerrainCollider) && !Physics.SphereCast(at + Vector3.up * .5f, .3f, new Vector3(0f, .8f, -.6f), out _, 9f); }
        bool Good(Vector2 p) => coast[p] > 26f && sand[p] < -14f && Wet(p) > RiverHalf + 7f && Closed(p) is > 6f and < 40f && PlacesAway(p) > 8f && Wall(p, out _) < .1f && Spot(p, 5f) && Seen(p) && !crowns.Concat(pinks).Any(c => (InWorld(p, 0f) - new Vector3(c.x, Sea, c.z)).sqrMagnitude < 1.7f) && !stands.Any(b => (b - p).sqrMagnitude < 8f * 8f);
        for (int i = 0; i < 9000 && groups.Count < 30; i++)
        {
            Vector2 m = new(60f + R() * 1330f, 160f + R() * 840f); if (!Good(m) || Closed(m) > 26f || groups.Any(q => (q - m).sqrMagnitude < 85f * 85f)) continue; groups.Add(m); int most = 2 + random.Next(3);
            for (int k = 0; k < most; k++) { float a = k * 2.1f + R(); Vector2 p = m + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k == 0 ? 0f : 5f + R() * 2.5f); if (Good(p)) fodder.places.Add(InWorld(p, High(p) - .03f)); }
        }
        log.AppendLine($"daun dari {g.trees.Count} pohon dan {g.blossoms.Count} pohon merah muda, kupu-kupu di {g.flowers.Count} bunga, rumput pakan {fodder.places.Count} rumpun di {groups.Count} tempat");
    }

    /// <summary>A thick sheaf of long blades, green at the foot and golden at the tips, with ears: told from the lawn at a glance.</summary>
    static GameObject FodderClump()
    {
        var random = new System.Random(8); float R() => (float)random.NextDouble(); var at = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); const float tall = .78f;
        for (int k = 0; k < 74; k++)
        {
            bool ear = k % 7 == 3; float a = k * 2.39996f, near = Mathf.Sqrt((k + .5f) / 74f), high = tall * (ear ? .92f + .08f * R() : Mathf.Lerp(.86f, .5f, near * near) * (.85f + .3f * R())), bend = high * (.12f + .75f * near * near) * (ear ? .6f : 1f), wide = ear ? .008f : .017f + .008f * R(), shade = ear ? .95f : .12f + .7f * R();
            Vector3 outward = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = Quaternion.Euler(0f, R() * 180f, 0f) * Vector3.right, foot = outward * near * .2f;
            Vector3 Along(float t) => foot + outward * bend * t * t + Vector3.up * high * (t - .16f * near * t * t);
            void Add(Vector3 p) { at.Add(p); uv.Add(new Vector2(shade, .5f)); }
            int first = at.Count; float[] rows = { 0f, .4f, .75f }; foreach (float t in rows) { Vector3 m = Along(t); float w = wide * (ear ? 1f : 1f - .45f * t); Add(m - side * w); Add(m + side * w); } Add(Along(1f));
            for (int r = 0; r < 2; r++) { int q = first + r * 2; tri.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 }); } tri.AddRange(new[] { first + 4, first + 6, first + 5 });
            if (!ear) continue;
            foreach (Vector3 across in new[] { side, Vector3.Cross(side, Vector3.up) }) { int q = at.Count; Vector3 low = Along(.74f), mid = Along(.86f), top = Along(1.04f); Add(low); Add(mid - across * .026f); Add(mid + across * .026f); Add(top); tri.AddRange(new[] { q, q + 1, q + 2, q + 1, q + 3, q + 2 }); }
        }
        var mesh = Kept("Rumpun_Pakan"); mesh.SetVertices(at); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
        // Shades from blade to blade, so that the sheaf does not read as one blot.
        string paint = Home + "/Rumpun_Pakan_Warna.asset"; var shades = AssetDatabase.LoadAssetAtPath<Texture2D>(paint); if (shades == null) { shades = new Texture2D(16, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; AssetDatabase.CreateAsset(shades, paint); }
        shades.SetPixels(Enumerable.Range(0, 16).Select(x => Color.Lerp(new Color(.5f, .6f, .42f), Color.white, x / 15f)).ToArray()); shades.Apply(); EditorUtility.SetDirty(shades); AssetDatabase.SaveAssetIfDirty(shades);
        string kept = Home + "/M_Rumpun_Pakan.mat"; var m2 = AssetDatabase.LoadAssetAtPath<Material>(kept); if (m2 == null) { m2 = new Material(Shader.Find("Nature Paradise/World/Meadow Cover")); AssetDatabase.CreateAsset(m2, kept); }
        m2.SetTexture("_MainTex", shades); m2.SetColor("_Root", new Color(.27f, .5f, .13f)); m2.SetColor("_Tip", new Color(.8f, .83f, .3f)); m2.SetColor("_TipB", new Color(.68f, .79f, .27f)); m2.SetFloat("_Gray", .25f); m2.SetFloat("_Height", tall); m2.SetFloat("_Sway", .09f); m2.SetFloat("_Cutoff", .1f); EditorUtility.SetDirty(m2); AssetDatabase.SaveAssetIfDirty(m2);
        var root = new GameObject("Rumpun Pakan", typeof(MeshFilter), typeof(MeshRenderer)); root.GetComponent<MeshFilter>().sharedMesh = mesh; var r2 = root.GetComponent<MeshRenderer>(); r2.sharedMaterial = m2; r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var made = PrefabUtility.SaveAsPrefabAsset(root, Home + "/Rumpun Pakan.prefab"); Object.DestroyImmediate(root); return made;
    }
}
