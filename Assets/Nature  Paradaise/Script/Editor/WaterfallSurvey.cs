using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-petac" in Temp/WaterPreview (edit mode): heights of the wild island as raw floats (petac.bin), and where its
// rivers, roads and bridges run (petac.txt). Reads only; used to choose the place of the tall waterfall.
[InitializeOnLoad]
internal static class WaterfallSurvey
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static WaterfallSurvey() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-petac");
        if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
        File.Delete(request);
        var text = new StringBuilder();
        Terrain t = Terrain.activeTerrains.FirstOrDefault(x => x.name == "Terrain_C");
        if (t == null) { File.WriteAllText(Path.Combine(Folder, "petac.txt"), "no Terrain_C\nDONE\n"); return; }
        TerrainData d = t.terrainData;
        Vector3 o = t.GetPosition();
        const int n = 512;
        using (var w = new BinaryWriter(File.Create(Path.Combine(Folder, "petac.bin"))))
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) w.Write(o.y + d.GetInterpolatedHeight((x + .5f) / n, (z + .5f) / n));
        text.AppendLine($"terrain {o.x} {o.y} {o.z} {d.size.x} {d.size.y} {d.size.z} {n}");
        foreach (MeshFilter f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            var r = f.GetComponent<MeshRenderer>();
            if (r == null || f.sharedMesh == null || !r.sharedMaterials.Any(m => m != null && m.shader != null && m.shader.name.Contains("River"))) continue;
            Vector3[] v = f.sharedMesh.vertices;
            text.AppendLine($"river {f.name} {r.bounds} {v.Length}");
            for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 1500)) { Vector3 p = f.transform.TransformPoint(v[i]); text.AppendLine($"r {p.x:0.0} {p.y:0.0} {p.z:0.0}"); }
        }
        var plan = Resources.Load<WildRoadPlan>(WildRoadPlan.ResourcePath);
        foreach (var s in plan.strokes) if (!s.erase) foreach (Vector2 p in s.points) text.AppendLine($"s {p.x:0.0} {p.y:0.0}");
        foreach (Vector3 p in plan.trail) text.AppendLine($"t {p.x:0.0} {p.y:0.0} {p.z:0.0}");
        foreach (var b in plan.bridges) text.AppendLine($"b {b.position} {b.rotation.eulerAngles} {b.scale}");
        var bridge = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Blue Polygon/Rope Bridge 3D/Prefab/rope_bridge.prefab");
        foreach (MeshFilter f in bridge.GetComponentsInChildren<MeshFilter>()) text.AppendLine($"tali {f.name} tri {f.sharedMesh.triangles.Length / 3} {f.GetComponent<MeshRenderer>().bounds} mats {string.Join(",", f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m.name))}");
        File.WriteAllText(Path.Combine(Folder, "petac.txt"), text + "DONE\n");
    };
}
