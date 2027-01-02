using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// What the main camera draws and what it costs, by group and by model. Used by the walk test ("foto").
internal static partial class PulauPrototipe
{
    static string Weigh(Camera camera, bool details)
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(camera); Vector3 eye = camera.transform.position;
        var groups = new Dictionary<string, (long tri, int n, long shade)>(); var models = new Dictionary<string, (long tri, int n)>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.isVisible) continue;
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null; if (mesh == null) continue;
            long tri = 0; for (int i = 0; i < mesh.subMeshCount; i++) tri += mesh.GetIndexCount(i) / 3;
            bool seen = GeometryUtility.TestPlanesAABB(planes, r.bounds), shade = r.shadowCastingMode != ShadowCastingMode.Off;
            Transform t = r.transform; while (t.parent != null && t.parent.name != "Pulau Utama") t = t.parent;
            groups.TryGetValue(t.name, out var g); groups[t.name] = (g.tri + (seen ? tri : 0), g.n + (seen ? r.sharedMaterials.Length : 0), g.shade + (shade ? tri : 0));
            if (seen) { models.TryGetValue(mesh.name, out var m); models[mesh.name] = (m.tri + tri, m.n + 1); }
        }
        var log = new StringBuilder("   " + string.Join(", ", groups.OrderByDescending(g => g.Value.tri + g.Value.shade).Take(7).Select(g => $"{g.Key} {g.Value.tri / 1000}rb/{g.Value.n}/bayangan {g.Value.shade / 1000}rb")));
        if (details) log.Append("\n   model: " + string.Join(", ", models.OrderByDescending(g => g.Value.tri).Take(16).Select(g => $"{g.Key} {g.Value.tri / 1000}rb x{g.Value.n}")));
        return log.ToString();
    }

    [MenuItem("Tools/Pulau Prototipe/Data Benda")]
    static void Census() { if (GameObject.Find("Pulau Utama") is GameObject g) File.WriteAllText(Path.Combine(Folder, "sensus.txt"), Census(g.transform)); }

    static string Census(Transform island)
    {
        var log = new StringBuilder(); var all = island.GetComponentsInChildren<MeshRenderer>().Where(r => r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null).ToList();
        foreach (var g in all.GroupBy(r => { Transform t = r.transform; while (t.parent != island && t.parent != null) t = t.parent; return t.name + " | " + (r.sharedMaterial == null ? "-" : r.sharedMaterial.shader.name + " | " + r.sharedMaterial.name); }).OrderByDescending(g => g.Count()))
            log.AppendLine($"{g.Count()}\t{g.Sum(r => { long n = 0; var m = r.GetComponent<MeshFilter>().sharedMesh; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n; }) / 1000}rb\t{g.Key}\tlod {g.Count(r => r.GetComponentInParent<LODGroup>() != null)}\t{string.Join(",", g.Select(r => r.GetComponent<MeshFilter>().sharedMesh.name).Distinct().Take(3))}");
        var own = all.Select(r => r.GetComponent<MeshFilter>().sharedMesh).Distinct().Where(m => AssetDatabase.GetAssetPath(m).StartsWith(Home)).ToList();
        log.AppendLine($"mesh buatan {own.Count}, {own.Sum(m => { long n = 0; for (int i = 0; i < m.vertexBufferCount; i++) n += (long)m.GetVertexBufferStride(i) * m.vertexCount; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) * (m.indexFormat == IndexFormat.UInt16 ? 2 : 4); return n; }) / 1048576f:0} MB, terbaca {own.Count(m => m.isReadable)}");
        return log.ToString();
    }
}
