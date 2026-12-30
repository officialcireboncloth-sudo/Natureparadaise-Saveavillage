using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-batupulauc" in Temp/WaterPreview. With the word "daftar" it only lists the rocks of the open map; with "foto"
// it draws the candidate models side by side; with "sebar" it finds the places and writes Resources/World/Wild Rocks.
// Reads the scene only. Deterministic; run it again after the roads or trees of the island have changed.
[InitializeOnLoad]
internal static partial class WildRockPlanner
{
    const string Root = "Assets/Nature  Paradaise";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static StringBuilder log;

    static WildRockPlanner() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-batupulauc");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        string what = File.ReadAllText(request);
        File.Delete(request);
        log = new StringBuilder();
        try
        {
            if (what.Contains("daftar")) List();
            if (what.Contains("foto")) Sheet();
            if (what.Contains("sebar")) Spread();
        }
        catch (System.Exception e) { log.AppendLine(e.ToString()); }
        File.WriteAllText(Path.Combine(Folder, "batupulauc.txt"), log + "DONE\n");
    }

    static void List()
    {
        foreach (Terrain t in Terrain.activeTerrains) log.AppendLine($"{t.name} {t.GetPosition()} {t.terrainData.size}");
        var rows = new Dictionary<string, List<WorldGatherable>>();
        foreach (var g in Object.FindObjectsByType<WorldGatherable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (g.Kind != GatherableKind.Rock) continue;
            var so = new SerializedObject(g);
            Terrain on = Terrain.activeTerrains.FirstOrDefault(t => { Vector3 p = g.transform.position - t.GetPosition(), s = t.terrainData.size; return p.x >= 0 && p.z >= 0 && p.x <= s.x && p.z <= s.z; });
            Transform top = g.transform.parent;
            string key = $"{(on != null ? on.name : "-")} {g.RockSize} lv{g.MinimumHammerLevel} kuat{so.FindProperty("maximumDurability").intValue} palu{so.FindProperty("canBreakWithHammer").boolValue} aktif{g.gameObject.activeInHierarchy} induk {(top != null ? top.name : "-")}";
            if (!rows.TryGetValue(key, out var list)) rows[key] = list = new List<WorldGatherable>();
            list.Add(g);
        }
        foreach (var row in rows.OrderBy(r => r.Key)) log.AppendLine($"{row.Value.Count,4} {row.Key} | {string.Join(", ", row.Value.Select(g => g.name.Split('(')[0].Trim()).Distinct().Take(6))} | contoh {row.Value[0].transform.position:F0} besar {(row.Value[0].GetComponentInChildren<Renderer>(true) is { } r ? r.bounds.size.ToString("F1") : "-")}");
    }

    static void Sheet()
    {
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Pack/Angry Mesh/Stylized Pack - Meadow Environment/Prefabs/Rocks", Root + "/Pack/Toon Series/Toon Farm Pack/Prefabs/Vegetation/Rocks" })
            .Concat(AssetDatabase.FindAssets("t:Model", new[] { Root + "/Pack/SoStylized/Environment/Rocks/Spire/Meshes" })).Select(AssetDatabase.GUIDToAssetPath).ToList();
        paths.Add(Root + "/mesh/World/DekorRawa/BatuLumut.prefab"); paths.Add(Root + "/mesh/World/DekorRawa/BatuSusun.prefab");
        var stage = new Vector3(0f, 3000f, 0f);
        var made = new List<GameObject>();
        for (int i = 0; i < paths.Count; i++)
        {
            var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]));
            made.Add(go);
            foreach (Transform t in go.GetComponentsInChildren<Transform>()) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            Bounds b = Box(go);
            int tris = go.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null).Take(1).Sum(f => (int)f.sharedMesh.GetIndexCount(0) / 3);
            log.AppendLine($"{i}: {Path.GetFileName(paths[i])} ukuran {b.size:F2} tris {tris} bahan {go.GetComponentInChildren<MeshRenderer>()?.sharedMaterial?.name} lod {go.GetComponentInChildren<LODGroup>() != null} col {string.Join("/", go.GetComponentsInChildren<Collider>().Select(c => c.GetType().Name))}");
            go.transform.localScale *= 1.8f / Mathf.Max(b.size.x, b.size.z, b.size.y);
            b = Box(go);
            go.transform.position += stage + new Vector3(i % 6 * 2.3f, 0f, -(i / 6) * 2.4f) - new Vector3(b.center.x, b.min.y, b.center.z);
        }
        int lines = (paths.Count - 1) / 6;
        Shoot("batu_model", stage + new Vector3(5.75f, .4f, -lines * 1.2f), 5.2f, made);
    }

    static Bounds Box(GameObject go)
    {
        var all = go.GetComponentsInChildren<MeshRenderer>();
        Bounds b = all[0].bounds;
        foreach (var r in all) b.Encapsulate(r.bounds);
        return b;
    }

    static void Shoot(string name, Vector3 at, float half, List<GameObject> made)
    {
        var eye = new GameObject("Batu Kamera") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
        eye.orthographic = true; eye.orthographicSize = half; eye.farClipPlane = 60f;
        eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.52f, .7f, .35f);
        eye.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
        eye.transform.position = at - eye.transform.forward * 25f;
        var target = new RenderTexture(1500, 1000, 24);
        eye.targetTexture = target;
        eye.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1500, 1000, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1500, 1000), 0, 0);
        File.WriteAllBytes(Path.Combine(Folder, name + ".png"), image.EncodeToPNG());
        RenderTexture.active = null; eye.targetTexture = null;
        Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(eye.gameObject);
        foreach (GameObject go in made) Object.DestroyImmediate(go);
    }
}
