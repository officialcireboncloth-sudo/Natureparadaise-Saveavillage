using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-katalog" in Temp/WaterPreview: first line "name columns cell", then one prefab or mesh path per line
// (from Assets/Nature  Paradaise). Gives <name>.png, every one from the player's angle, and <name>.txt with sizes.
[InitializeOnLoad]
internal static class KatalogFoto
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static KatalogFoto() => EditorApplication.update += Look;

    static void Look()
    {
        string request = Path.Combine(Folder, "request-katalog");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        string[] lines = File.ReadAllLines(request).Where(l => l.Trim().Length > 0).ToArray();
        File.Delete(request);
        string name = lines[0].Split(' ')[0], report;
        try { report = Take(name, int.Parse(lines[0].Split(' ')[1]), int.Parse(lines[0].Split(' ')[2]), lines.Skip(1).ToArray()); }
        catch (System.Exception e) { report = e.ToString(); }
        File.WriteAllText(Path.Combine(Folder, name + ".txt"), report + "\nDONE\n");
    }

    static string Take(string name, int columns, int cell, string[] paths)
    {
        var text = new StringBuilder();
        var scene = EditorSceneManager.NewPreviewScene();
        int rows = (paths.Length + columns - 1) / columns;
        var sheet = new Texture2D(columns * cell, rows * cell, TextureFormat.RGB24, false);
        var target = new RenderTexture(cell, cell, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        try
        {
            var sun = new GameObject("Sun").AddComponent<Light>(); EditorSceneManager.MoveGameObjectToScene(sun.gameObject, scene);
            sun.type = LightType.Directional; sun.intensity = 1f; sun.transform.rotation = Quaternion.Euler(52f, -34f, 0f);
            var camera = new GameObject("Camera").AddComponent<Camera>(); EditorSceneManager.MoveGameObjectToScene(camera.gameObject, scene);
            camera.scene = scene; camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.47f, .6f, .36f);
            camera.targetTexture = target; camera.farClipPlane = 500f; camera.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i].Split('|')[0]; float turn = paths[i].Contains('|') ? float.Parse(paths[i].Split('|')[1]) : 0f;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>((path.StartsWith("Assets/") ? "" : "Assets/Nature  Paradaise/") + path);
                if (prefab == null) { text.AppendLine($"{i} TIDAK ADA {path}"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.Euler(0f, turn, 0f) * go.transform.rotation;
                var seen = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r is not ParticleSystemRenderer).ToArray();
                if (seen.Length == 0) { text.AppendLine($"{i} KOSONG {path}"); Object.DestroyImmediate(go); continue; }
                Bounds b = seen[0].bounds; foreach (Renderer r in seen) b.Encapsulate(r.bounds);
                var lod = go.GetComponentInChildren<LODGroup>(); var first = lod != null ? new HashSet<Renderer>(lod.GetLODs()[0].renderers) : null; var all = lod != null ? new HashSet<Renderer>(go.GetComponentsInChildren<LODGroup>().SelectMany(g => g.GetLODs()).SelectMany(l => l.renderers)) : null;
                long tris = 0; var materials = new HashSet<Material>();
                foreach (Renderer r in seen)
                {
                    foreach (var m in r.sharedMaterials) materials.Add(m);
                    if (all != null && all.Contains(r) && !first.Contains(r)) continue;
                    Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh != null) for (int k = 0; k < mesh.subMeshCount; k++) tris += mesh.GetIndexCount(k) / 3;
                }
                Vector3 pivot = b.center - go.transform.position;
                text.AppendLine($"{i} {Path.GetFileNameWithoutExtension(path)} | {b.size.x:0.0} x {b.size.y:0.0} x {b.size.z:0.0} m | pusat {pivot.x:0.0},{pivot.z:0.0} dasar {b.min.y:0.00} | {tris} segitiga {seen.Length} bagian | {string.Join(", ", materials.Where(m => m != null).Select(m => m.name + ":" + m.shader.name.Split('/').Last()).Take(5))} | collider {go.GetComponentsInChildren<Collider>().Length} skrip {string.Join(",", go.GetComponentsInChildren<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name).Distinct().Take(4))}");
                float high = b.size.y * .866f + b.size.z * .5f;
                camera.orthographicSize = Mathf.Max(high, b.size.x) * .54f;
                camera.transform.position = b.center - camera.transform.forward * 200f;
                camera.Render(); camera.Render();
                RenderTexture.active = target; sheet.ReadPixels(new Rect(0, 0, cell, cell), i % columns * cell, (rows - 1 - i / columns) * cell); RenderTexture.active = null;
                Object.DestroyImmediate(go);
            }
            camera.targetTexture = null; sheet.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), sheet.EncodeToPNG());
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); Object.DestroyImmediate(sheet); target.Release(); Object.DestroyImmediate(target); }
        return text.ToString();
    }
}
