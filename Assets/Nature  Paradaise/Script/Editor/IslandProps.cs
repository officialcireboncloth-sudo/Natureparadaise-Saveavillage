using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-isipulauc" in Temp/WaterPreview: what stands on Pulau C in the open scene itself (not by script), by model. Reads only.
[InitializeOnLoad]
internal static class IslandProps
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static IslandProps() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-isipulauc");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        Terrain t = Terrain.activeTerrains.First(i => i.name == "Terrain_C");
        Bounds b = new(t.GetPosition() + t.terrainData.size * .5f, t.terrainData.size + Vector3.up * 100f);
        var lines = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(r => b.Contains(r.bounds.center))
            .GroupBy(r => (r.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "-") + " | " + PathOf(r.transform.parent))
            .OrderByDescending(g => g.Count())
            .Select(g => $"{g.Count()} x {g.Key} | {g.First().sharedMaterial?.name} | {g.First().transform.position:0}");
        File.WriteAllLines(Path.Combine(Folder, "isipulauc.txt"), lines.Append("DONE"));
    }

    static string PathOf(Transform t)
    {
        string path = "";
        for (int i = 0; t != null && i < 3; i++, t = t.parent) path = t.name + "/" + path;
        return path;
    }
}
