using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-cekhulu" in Temp/WaterPreview: for each river mesh, lists where the vertices with the lowest downstream
// metres (UV1.y) are, grouped by place, to spot meshes made of several strips. Report: cekhulu.txt.
[InitializeOnLoad]
internal static class RiverHeadCheck
{
    static RiverHeadCheck() => EditorApplication.update += () =>
    {
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
        string request = Path.Combine(folder, "request-cekhulu");
        if (EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        var report = new StringBuilder();
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable || renderer.sharedMaterial == null || !renderer.sharedMaterial.shader.name.Contains("River")) continue;
            var uv1 = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(1, uv1);
            if (uv1.Count == 0) continue;
            var verts = mesh.vertices.Select(v => renderer.transform.TransformPoint(v)).ToArray();
            report.AppendLine($"== {renderer.name}");
            // Grouped in 20 m cells, the lowest v found in each.
            foreach (var g in Enumerable.Range(0, verts.Length).GroupBy(i => (Mathf.FloorToInt(verts[i].x / 20f), Mathf.FloorToInt(verts[i].z / 20f)))
                         .Select(g => (cell: g.Key, minV: g.Min(i => uv1[i].y), maxV: g.Max(i => uv1[i].y), y: g.Average(i => verts[i].y), n: g.Count()))
                         .OrderBy(g => g.minV).Take(12))
                report.AppendLine($"  sel x{g.cell.Item1 * 20} z{g.cell.Item2 * 20}: v {g.minV:0}..{g.maxV:0}  y {g.y:0.0}  titik {g.n}");
        }
        File.WriteAllText(Path.Combine(folder, "cekhulu.txt"), report.ToString());
    };
}
