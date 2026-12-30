using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-batang" in Temp/WaterPreview: lists every tall mesh in the open scene and terrain whose shader bends when touched, with
// how much its lowest two metres would bend. Trunks must read 0. Report: batang.txt. Changes nothing.
[InitializeOnLoad]
internal static class TrunkSwaySurvey
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static TrunkSwaySurvey() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-batang");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        var lines = new SortedSet<string>();
        var prefabs = Terrain.activeTerrains.SelectMany(t => t.terrainData.treePrototypes).Select(p => p.prefab).Where(p => p != null).Distinct();
        foreach (GameObject prefab in prefabs)
            foreach (Renderer r in prefab.GetComponentsInChildren<Renderer>(true)) Check("terrain " + prefab.name, r, lines);
        var plan = AssetDatabase.LoadAssetAtPath<WildRoadPlan>("Assets/Nature  Paradaise/Resources/World/Wild Road Plan.asset");
        if (plan != null)
            foreach (var model in plan.models)
                if (model.prefab != null) foreach (Renderer r in model.prefab.GetComponentsInChildren<Renderer>(true)) Check("jalan " + model.prefab.name, r, lines);
        var seen = new HashSet<(Mesh, Material)>();
        foreach (var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (filter.sharedMesh != null && filter.TryGetComponent(out Renderer r) && seen.Add((filter.sharedMesh, r.sharedMaterial))) Check("scene " + filter.name, r, lines);
        File.WriteAllText(Path.Combine(Folder, "batang.txt"), string.Join("\n", lines) + "\nDONE\n");
    }

    static void Check(string name, Renderer r, SortedSet<string> lines)
    {
        var filter = r.GetComponent<MeshFilter>();
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (mesh == null) return;
        Matrix4x4 m = r.transform.localToWorldMatrix;
        Vector3[] at = null;
        for (int s = 0; s < mesh.subMeshCount && s < r.sharedMaterials.Length; s++)
        {
            Material material = r.sharedMaterials[s];
            if (material == null) continue;
            string shader = material.shader.name;
            bool coloured = shader.Contains("CustomToonVegetation") || shader.Contains("Grass");
            if (!coloured && !shader.Contains("Meadow Vegetation") && !shader.Contains("Plants Shared Atlas")) continue;
            at ??= mesh.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
            float bottom = at.Min(v => v.y), height = at.Max(v => v.y) - bottom;
            if (height < 1.8f) continue;
            Color[] colors = mesh.colors;
            var low = mesh.GetIndices(s).Distinct().Where(i => at[i].y < bottom + 2f).ToArray();
            float bend = low.Length == 0 ? 0f : !coloured ? material.HasFloat("_TouchSway") ? material.GetFloat("_TouchSway") : 1f
                : colors.Length == 0 ? 1f : low.Average(i => Mathf.Clamp01(4f * colors[i].maxColorComponent));
            lines.Add($"{(bend > .02f ? "LENTUR" : "kaku  ")} {bend:0.00} tinggi {height:0.0} {material.name} [{shader}] {name} ({mesh.name})");
        }
    }
}
