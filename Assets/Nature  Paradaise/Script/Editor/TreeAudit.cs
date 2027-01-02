using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// "request-auditpohon" in Temp/WaterPreview: every tree type painted on the terrains plus tree-looking objects
/// placed in the scene, and whether each can be chopped. Writes Temp/WaterPreview/auditpohon.txt. Read-only.
/// </summary>
[InitializeOnLoad]
static class TreeAudit
{
    static readonly string Folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static TreeAudit() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-auditpohon");
        if (!File.Exists(request)) return;
        File.Delete(request);
        var report = new StringBuilder();
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        FieldInfo terrainField = typeof(TerrainTreeManager).GetField("targetTerrain", Any);
        FieldInfo settingsField = typeof(TerrainTreeManager).GetField("prototypeSettings", Any);
        var managers = Object.FindObjectsByType<TerrainTreeManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        report.AppendLine("== POHON TERRAIN (Paint Trees) ==");
        report.AppendLine("status | jumlah | tinggi model m | prefab | path");
        foreach (Terrain terrain in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            TerrainData data = terrain.terrainData;
            if (data == null) continue;
            var manager = managers.FirstOrDefault(m => terrainField?.GetValue(m) as Terrain == terrain);
            var settings = manager != null ? settingsField?.GetValue(manager) as TerrainTreeManager.PrototypeSetting[] : null;
            var counts = new int[data.treePrototypes.Length];
            foreach (TreeInstance t in data.treeInstances)
                if (t.prototypeIndex >= 0 && t.prototypeIndex < counts.Length && (t.widthScale != 0f || t.heightScale != 0f)) counts[t.prototypeIndex]++;
            report.AppendLine($"\n# {terrain.name} ({(manager != null ? "manager " + manager.name : "TANPA manager")}), {data.treeInstances.Length} pohon, {data.treePrototypes.Length} jenis");
            for (int i = 0; i < data.treePrototypes.Length; i++)
            {
                GameObject prefab = data.treePrototypes[i].prefab;
                var setting = settings?.FirstOrDefault(s => s != null && s.terrainPrefab == prefab);
                string status = setting == null ? "BELUM TERDAFTAR"
                    : !setting.choppable ? "dekorasi (sengaja)"
                    : setting.interactivePrefab == null ? "TERDAFTAR TANPA PREFAB"
                    : setting.removeStumpAfterFelling ? "bisa ditebang (tanpa tunggul)" : "bisa ditebang + tunggul";
                report.AppendLine($"{status} | {counts[i]} | {Height(prefab):0.0} | {(prefab != null ? prefab.name : "-")} | {(prefab != null ? AssetDatabase.GetAssetPath(prefab) : "-")}");
            }
        }

        // Trees placed as scene objects (not painted): group by source prefab.
        report.AppendLine("\n== POHON OBJEK DI SCENE (bukan Paint Trees) ==");
        report.AppendLine("status | jumlah | tinggi m | prefab sumber");
        var groups = new Dictionary<string, (int count, int choppable, float height)>();
        var seen = new HashSet<Transform>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.GetComponentInParent<Terrain>() != null) continue;
            // One tree = the nearest prefab-instance root (or the WorldTree / first tree-named object) above the mesh.
            Transform lod = null;
            for (Transform t = r.transform; t != null; t = t.parent)
                if (t.GetComponent<WorldTree>() != null || PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) { lod = t; break; }
            if (lod == null)
                for (Transform t = r.transform; t != null; t = t.parent) if (LooksLikeTree(t.name)) { lod = t; break; }
            if (lod == null) continue;
            GameObject src = PrefabUtility.GetCorrespondingObjectFromSource(lod.gameObject);
            if (!LooksLikeTree(lod.name + " " + (src != null ? src.name + " " + AssetDatabase.GetAssetPath(src) : ""))) continue;
            if (!seen.Add(lod)) continue;
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(lod.gameObject);
            string key = source != null ? AssetDatabase.GetAssetPath(source) + " (" + source.name + ")" : "tanpa prefab: " + System.Text.RegularExpressions.Regex.Replace(lod.name, @"\s*[\(\[]?\d+[\)\]]?$", "");
            if (source == null) source = lod.gameObject;
            bool chop = lod.GetComponentInParent<WorldTree>() != null || lod.GetComponentInChildren<WorldTree>() != null;
            groups.TryGetValue(key, out var g);
            groups[key] = (g.count + 1, g.choppable + (chop ? 1 : 0), Mathf.Max(g.height, Height(source)));
        }
        foreach (var kv in groups.OrderByDescending(k => k.Value.count))
        {
            string status = kv.Value.choppable == kv.Value.count ? "bisa ditebang" : kv.Value.choppable == 0 ? "BELUM BISA" : $"sebagian ({kv.Value.choppable})";
            report.AppendLine($"{status} | {kv.Value.count} | {kv.Value.height:0.0} | {kv.Key}");
        }
        File.WriteAllText(Path.Combine(Folder, "auditpohon.txt"), report.ToString());
    }

    static bool LooksLikeTree(string s)
    {
        s = s.ToLowerInvariant();
        if (s.Contains("stump") || s.Contains("street") || s.Contains("terrain") || s.Contains("manager") || s.Contains("street") || s.Contains("seedling") || s.Contains("grass") || s.Contains("flower")) return false;
        return s.Contains("tree") || s.Contains("pohon") || s.Contains("palm") || s.Contains("pine") || s.Contains("oak")
            || s.Contains("birch") || s.Contains("fir") || s.Contains("spruce") || s.Contains("coconut") || s.Contains("bamboo")
            || s.Contains("willow") || s.Contains("maple") || s.Contains("banyan") || s.Contains("mangrove") || s.Contains("trees/");
    }

    static float Height(GameObject prefab)
    {
        if (prefab == null) return 0f;
        float h = 0f;
        foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh != null) h = Mathf.Max(h, f.sharedMesh.bounds.size.y * f.transform.lossyScale.y);
        return h;
    }
}
