using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-surveiair" in Temp/WaterPreview: lists every water renderer in the open scenes (object path, mesh,
// shader, bounds, UV1 range) and, for river meshes, both ends of the channel (upstream/downstream centre, width,
// surface height and the terrain height there). Written to survei_air.txt. Edit mode only; changes nothing.
[InitializeOnLoad]
internal static class WaterSurvey
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static WaterSurvey() => EditorApplication.update += Update;

    static void Update()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
        string request = Path.Combine(Folder, "request-surveiair");
        if (!File.Exists(request)) return;
        File.Delete(request);
        try { File.WriteAllText(Path.Combine(Folder, "survei_air.txt"), Survey()); }
        catch (System.Exception e) { File.WriteAllText(Path.Combine(Folder, "survei_air.txt"), e.ToString()); }
    }

    static string Path_(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }

    static string Survey()
    {
        var text = new StringBuilder();
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var materials = renderer.sharedMaterials;
            string shaders = string.Join(",", materials.Select(m => m == null ? "null" : m.shader == null ? "noshader" : m.shader.name));
            string names = string.Join(",", materials.Select(m => m == null ? "null" : m.name));
            string n = renderer.name.ToLowerInvariant();
            bool water = shaders.Contains("Ocean") || shaders.Contains("River") || shaders.Contains("Still Water") || shaders.Contains("Water") ||
                         n.Contains("sungai") || n.Contains("river") || n.Contains("danau") || n.Contains("air") || n.Contains("kolam") || n.Contains("rawa") ||
                         names.Contains("Sungai") || names.Contains("Danau");
            if (!water) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            Bounds b = renderer.bounds;
            text.AppendLine($"== {Path_(renderer.transform)}  active={renderer.gameObject.activeInHierarchy} enabled={renderer.enabled}");
            text.AppendLine($"   materials={names}  shaders={shaders}");
            text.AppendLine($"   mesh={(mesh != null ? mesh.name + " (" + AssetDatabase.GetAssetPath(mesh) + ")" : "none")} verts={(mesh != null ? mesh.vertexCount : 0)} readable={(mesh != null && mesh.isReadable)}");
            text.AppendLine($"   bounds min={b.min} max={b.max}  pos={renderer.transform.position} rot={renderer.transform.eulerAngles} scale={renderer.transform.lossyScale}");
            if (mesh == null || !mesh.isReadable) continue;
            var uv1 = new List<Vector2>();
            mesh.GetUVs(1, uv1);
            if (uv1.Count != mesh.vertexCount) { text.AppendLine("   no UV1"); continue; }
            float minV = uv1.Min(u => u.y), maxV = uv1.Max(u => u.y), minU = uv1.Min(u => u.x), maxU = uv1.Max(u => u.x);
            text.AppendLine($"   UV1 u {minU:0.0}..{maxU:0.0}  v {minV:0.0}..{maxV:0.0}");
            Vector3[] vertices = mesh.vertices;
            Matrix4x4 m = renderer.transform.localToWorldMatrix;
            foreach (var (label, target) in new[] { ("hulu", minV), ("hilir", maxV) })
            {
                var end = Enumerable.Range(0, vertices.Length).Where(i => Mathf.Abs(uv1[i].y - target) < 1.5f).ToList();
                if (end.Count == 0) continue;
                Vector3 centre = Vector3.zero;
                foreach (int i in end) centre += m.MultiplyPoint3x4(vertices[i]);
                centre /= end.Count;
                float width = end.Max(i => uv1[i].x) - end.Min(i => uv1[i].x);
                float ground = FishingWaterSurface.GroundHeight(centre);
                text.AppendLine($"   {label}: centre={centre} width={width:0.0} ground={ground:0.00}");
            }
            // Width profile every ~20 m along the channel.
            var profile = new StringBuilder("   lebar: ");
            for (float v = minV; v <= maxV; v += Mathf.Max(10f, (maxV - minV) / 12f))
            {
                var row = Enumerable.Range(0, uv1.Count).Where(i => Mathf.Abs(uv1[i].y - v) < 1f).ToList();
                if (row.Count == 0) continue;
                profile.Append($"{v:0}:{row.Max(i => uv1[i].x) - row.Min(i => uv1[i].x):0.0} ");
            }
            text.AppendLine(profile.ToString());
        }
        foreach (Terrain terrain in Terrain.activeTerrains)
            text.AppendLine($"terrain {terrain.name} pos={terrain.transform.position} size={terrain.terrainData.size} res={terrain.terrainData.heightmapResolution} data={AssetDatabase.GetAssetPath(terrain.terrainData)}");
        return text.ToString();
    }
}
