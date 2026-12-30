using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-surveirumput" in Temp/WaterPreview: lists the grass, flowers and trees of Terrain_C in the open scene. Reads only.
[InitializeOnLoad]
internal static class MeadowSurvey
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static MeadowSurvey() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-surveirumput");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        var text = new StringBuilder();
        foreach (Terrain t in Terrain.activeTerrains.OrderBy(t => t.name))
        {
            TerrainData d = t.terrainData;
            text.AppendLine($"== {t.name} {AssetDatabase.GetAssetPath(d)} ukuran {d.size} detail {d.detailResolution}/{d.detailResolutionPerPatch} {d.detailScatterMode} jarak {t.detailObjectDistance} padat {t.detailObjectDensity} pohon {d.treeInstanceCount}");
            var vegetation = t.GetComponent<TerrainLayerVegetation>();
            if (vegetation != null) text.AppendLine($"   profil {AssetDatabase.GetAssetPath(vegetation.profile)} aktif {vegetation.enabled}, slot milik profil: {string.Join(",", vegetation.Bindings.Select(b => $"{b.prototype}(aturan {b.rule})"))}");
            if (t.name != "Terrain_C") continue;
            foreach (TerrainLayer layer in d.terrainLayers) text.AppendLine($"   cat {layer.name} {AssetDatabase.GetAssetPath(layer.diffuseTexture)} tile {layer.tileSize}");
            var grass = t.GetComponent<TerrainDetailGrassManager>();
            if (grass != null)
            {
                var list = new SerializedObject(grass).FindProperty("prototypeSettings");
                for (int i = 0; i < list.arraySize; i++)
                {
                    var p = list.GetArrayElementAtIndex(i);
                    text.AppendLine($"   sabit {p.FindPropertyRelative("prototypeIndex").intValue} {p.FindPropertyRelative("prototypeName").stringValue} bisa disabit {p.FindPropertyRelative("harvestable").boolValue} rumpun {p.FindPropertyRelative("patchCenters").arraySize}");
                }
            }
            for (int i = 0; i < d.detailPrototypes.Length; i++)
            {
                DetailPrototype p = d.detailPrototypes[i];
                long sum = 0; int cells = 0;
                foreach (int v in d.GetDetailLayer(0, 0, d.detailWidth, d.detailHeight, i)) { sum += v; if (v > 0) cells++; }
                var mesh = p.prototype != null ? p.prototype.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
                text.AppendLine($"   detail {i}: {(p.prototype != null ? AssetDatabase.GetAssetPath(p.prototype) : AssetDatabase.GetAssetPath(p.prototypeTexture))} jumlah {sum} sel {cells} lebar {p.minWidth:0.00}-{p.maxWidth:0.00} tinggi {p.minHeight:0.00}-{p.maxHeight:0.00} padat {p.density:0.00} instancing {p.useInstancing} bidang {(mesh != null ? mesh.bounds.size.ToString("0.00") + " segitiga " + mesh.triangles.Length / 3 : "-")}");
            }
            foreach (var group in d.treeInstances.GroupBy(i => i.prototypeIndex))
                text.AppendLine($"   pohon {d.treePrototypes[group.Key].prefab?.name}: {group.Count()} buah skala {group.Min(i => i.heightScale):0.00}-{group.Max(i => i.heightScale):0.00} rata {group.Average(i => i.heightScale):0.00} tinggi asli {Height(d.treePrototypes[group.Key].prefab):0.0} m");
        }
        File.WriteAllText(Path.Combine(Folder, "surveirumput.txt"), text + "DONE\n");
    }

    static float Height(GameObject prefab)
    {
        if (prefab == null) return 0f;
        float top = 0f;
        foreach (var f in prefab.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) top = Mathf.Max(top, f.sharedMesh.bounds.max.y * f.transform.lossyScale.y);
        return top;
    }
}
