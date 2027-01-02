using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

// Measures where the leaves and the wood of every tree are, for TreeVeil (Resources/Effects/TreeShapes.bytes).
internal static partial class PulauPrototipe
{
    static string MeasureTrees()
    {
        var found = new SortedDictionary<string, (Mesh mesh, float[] fill)>(System.StringComparer.Ordinal);
        void Take(GameObject tree)
        {
            var groups = tree.GetComponentsInChildren<LODGroup>(true); var later = new HashSet<Renderer>(groups.SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers)).Except(groups.SelectMany(g => g.GetLODs().Take(1).SelectMany(l => l.renderers))));
            foreach (var r in tree.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer or SkinnedMeshRenderer && !later.Contains(r)))
            {
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; if (mesh == null || mesh.vertexCount < 3 || later.Contains(r)) continue;
                found[TreeShapes.KeyOf(mesh)] = (mesh, r.sharedMaterials.Select(m => m != null && (m.shader.name.Contains("Leaf") || m.shader.name.Contains("Vegetation") || m.IsKeywordEnabled("_ALPHATEST_ON")) ? .55f : 1f).ToArray());
            }
        }
        foreach (string id in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Map/TerrainData/Pulau_Prototipe", Root + "/Resources/Prefabs/Trees" }))
        { var p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id)); if (p != null && (p.GetComponentInChildren<LODGroup>(true) != null || p.GetComponentInChildren<WorldTree>(true) != null)) Take(p); }
        foreach (var group in Object.FindObjectsByType<VeiledTrees>(FindObjectsSortMode.None)) foreach (var t in group.trees) if (t != null) Take(t.gameObject);
        const int n = TreeShapes.Side; using var memory = new MemoryStream(); var write = new BinaryWriter(memory); write.Write(n); write.Write(found.Count);
        foreach (var (key, (mesh, fill)) in found)
        {
            Bounds box = mesh.bounds; box.size = Vector3.Max(box.size, Vector3.one * .01f); var area = new float[n * n * n]; Vector3 low = box.min, size = box.size;
            using (var all = MeshUtility.AcquireReadOnlyMeshData(mesh))
            {
                var data = all[0]; using var points = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp); data.GetVertices(points); float cellWide = (size.x + size.y + size.z) / (3f * n);
                for (int sub = 0; sub < data.subMeshCount; sub++)
                {
                    if (data.GetSubMesh(sub).topology != MeshTopology.Triangles) continue; float part = sub < fill.Length ? fill[sub] : 1f;
                    using var index = new NativeArray<int>(data.GetSubMesh(sub).indexCount, Allocator.Temp); data.GetIndices(index, sub);
                    for (int i = 0; i + 2 < index.Length; i += 3)
                    {
                        Vector3 a = points[index[i]], u = points[index[i + 1]] - a, v = points[index[i + 2]] - a; float whole = Vector3.Cross(u, v).magnitude * .5f; int cuts = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(u.magnitude, v.magnitude, (u - v).magnitude) / cellWide * 1.5f), 1, 24); float each = whole * part / (cuts * cuts);
                        for (int x = 0; x < cuts; x++) for (int y = 0; y < cuts - x; y++) for (int up = 0; up < (x + y < cuts - 1 ? 2 : 1); up++)
                        { Vector3 q = a + u * ((x + (up + 1) / 3f) / cuts) + v * ((y + (up + 1) / 3f) / cuts) - low; area[(TreeShapes.Cell(q.y, size.y) * n + TreeShapes.Cell(q.z, size.z)) * n + TreeShapes.Cell(q.x, size.x)] += each; }
                    }
                }
                // Surface per volume, half of it facing the eye on average.
                float scale = .5f * cellWide / (size.x * size.y * size.z / (n * n * n)) / TreeShapes.Unit;
                write.Write(key); foreach (var three in new[] { box.center, box.size }) { write.Write(three.x); write.Write(three.y); write.Write(three.z); }
                write.Write(area.Select(x => (byte)Mathf.Clamp(Mathf.RoundToInt(x * scale), 0, 255)).ToArray());
            }
        }
        write.Flush(); string path = Root + "/Resources/" + TreeShapes.Path + ".bytes"; byte[] now = memory.ToArray(); if (!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(now)) { File.WriteAllBytes(path, now); AssetDatabase.ImportAsset(path); }
        TreeShapes.Forget(); return $"bentuk pohon diukur {found.Count} mesh, {now.Length / 1024} KB";
    }

    /// <summary>The share of the player's body behind the real triangles of a tree: a second opinion for the test, slow and exact (leaves count as full).</summary>
    static float TrulyHidden(Component tree, Vector3 feet, Vector3 way)
    {
        var groups = tree.GetComponentsInChildren<LODGroup>(); var first = groups.Length > 0 ? groups.SelectMany(g => g.GetLODs()[0].renderers) : tree.GetComponentsInChildren<Renderer>().Where(r => r.enabled); int hit = 0; var open = Enumerable.Range(0, 12).Select(i => feet + Vector3.up * (.15f + .25f * (i / 2)) + Vector3.right * (i % 2 == 0 ? -.13f : .13f)).ToList(); int count = open.Count;
        foreach (var r in first.Where(r => r is MeshRenderer && r.gameObject.activeInHierarchy))
        {
            if (open.Count == 0) break; var mesh = r.GetComponent<MeshFilter>().sharedMesh; if (mesh == null || mesh.vertexCount < 3) continue; using var all = MeshUtility.AcquireReadOnlyMeshData(mesh); using var points = new NativeArray<Vector3>(all[0].vertexCount, Allocator.Temp); all[0].GetVertices(points); var local = open.Select(o => (r.transform.InverseTransformPoint(o), r.transform.InverseTransformVector(way))).ToArray(); var done = new bool[local.Length];
            for (int sub = 0; sub < all[0].subMeshCount; sub++)
            {
                using var index = new NativeArray<int>(all[0].GetSubMesh(sub).indexCount, Allocator.Temp); all[0].GetIndices(index, sub);
                for (int i = 0; i + 2 < index.Length; i += 3)
                {
                    Vector3 a = points[index[i]], u = points[index[i + 1]] - a, v = points[index[i + 2]] - a;
                    for (int k = 0; k < local.Length; k++)
                    {
                        if (done[k]) continue; var (o, d) = local[k]; Vector3 h = Vector3.Cross(d, v); float det = Vector3.Dot(u, h); if (Mathf.Abs(det) < 1e-12f) continue; Vector3 s = o - a; float x = Vector3.Dot(s, h) / det; if (x < 0f || x > 1f) continue; Vector3 q = Vector3.Cross(s, u); float y = Vector3.Dot(d, q) / det; if (y < 0f || x + y > 1f) continue; if (Vector3.Dot(v, q) / det > 0f) done[k] = true;
                    }
                }
            }
            hit += done.Count(x => x); open = open.Where((_, k) => !done[k]).ToList();
        }
        return hit / (float)count;
    }
}
