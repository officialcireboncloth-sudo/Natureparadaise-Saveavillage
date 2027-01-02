using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>"request-tanaman" in Temp/WaterPreview (may hold crop names): every stage of every crop and what is harvested, side by side (tanaman_*.png), with size and colour numbers in tanaman.txt.</summary>
static class CropPictures
{
    static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Temp/WaterPreview");
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        string ask = Path.Combine(Folder, "request-tanaman"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(ask)) return;
        string names = File.ReadAllText(ask).Trim(); File.Delete(ask); string said; try { said = Take(names); } catch (Exception e) { said = "GAGAL " + e; } File.WriteAllText(Path.Combine(Folder, "tanaman.txt"), said + "\nDONE\n");
    };

    static string Take(string names)
    {
        const int Side = 220; var say = new List<string>(); var want = names.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        var crops = AssetDatabase.FindAssets("t:CropDataSO").Select(g => AssetDatabase.LoadAssetAtPath<CropDataSO>(AssetDatabase.GUIDToAssetPath(g))).Where(c => want.Length == 0 || want.Any(w => c.name.StartsWith(w))).OrderBy(c => c.name).ToList();
        var at = new Vector3(0, 900, 0); var made = new List<Object>(); var film = new RenderTexture(Side, Side, 24) { antiAliasing = 4 }; var eye = new GameObject("Kamera Tanaman") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>(); eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = new Color(.45f, .62f, .42f); eye.targetTexture = film; eye.nearClipPlane = .01f; eye.farClipPlane = 30; eye.fieldOfView = 24;
        var sun = new GameObject("Matahari Tanaman") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.1f; sun.transform.rotation = Quaternion.Euler(48, -35, 0); sun.shadows = LightShadows.Soft;
        var others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l != sun && l.type == LightType.Directional && l.enabled).ToArray(); foreach (var l in others) l.enabled = false;
        var soil = GameObject.CreatePrimitive(PrimitiveType.Cube); soil.hideFlags = HideFlags.HideAndDontSave; soil.transform.position = at + Vector3.down * .05f; soil.transform.localScale = new Vector3(1, .1f, 1); var brown = new Material(Shader.Find("Universal Render Pipeline/Lit")); brown.SetColor("_BaseColor", new Color(.36f, .23f, .15f)); brown.SetFloat("_Smoothness", 0); soil.GetComponent<MeshRenderer>().sharedMaterial = brown;
        const int Across = 8; int page = 0; try
        {
            for (int from = 0; from < crops.Count; from += 9, page++)
            {
                var some = crops.Skip(from).Take(9).ToList(); var sheet = new Texture2D(Side * Across, Side * some.Count, TextureFormat.RGB24, false); sheet.SetPixels(Enumerable.Repeat(new Color(.2f, .2f, .2f), sheet.width * sheet.height).ToArray());
                for (int r = 0; r < some.Count; r++)
                {
                    var crop = some[r]; var stages = crop.visualStages; var line = crop.name + ": ";
                    for (int c = 0; c < Across; c++)
                    {
                        GameObject model = null; bool item = c >= 6; if (!item && (stages == null || c >= stages.Length)) continue;
                        if (!item) { var s = stages[c]; if (s.modelPrefab == null) { line += "KOSONG "; continue; } model = Object.Instantiate(s.modelPrefab); model.transform.SetPositionAndRotation(at + s.localOffset, Quaternion.Euler(s.localEulerAngles)); model.transform.localScale = Vector3.Scale(s.modelPrefab.transform.localScale, s.scale); }
                        else { var it = c == 6 ? crop.produceItem : crop.seedItem; if (it == null || it.worldPrefab == null) { line += "TANPA MODEL "; continue; } model = Object.Instantiate(it.worldPrefab); model.transform.position = at; }
                        foreach (var t in model.GetComponentsInChildren<Transform>()) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                        foreach (var g in model.GetComponentsInChildren<LODGroup>()) g.ForceLOD(0);
                        var parts = model.GetComponentsInChildren<Renderer>().Where(x => x.enabled).ToArray(); if (parts.Length == 0) { Object.DestroyImmediate(model); continue; } var box = parts[0].bounds; foreach (var p in parts) box.Encapsulate(p.bounds);
                        int tris = model.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh != null && !f.name.Contains("LOD1")).Sum(f => f.sharedMesh.triangles.Length / 3); line += $"[{box.size.x:0.00}x{box.size.y:0.00} {tris}] ";
                        soil.SetActive(!item); float big = item ? Mathf.Max(box.size.x, box.size.y, box.size.z) * 1.35f : 1.45f; var mid = item ? box.center : at + Vector3.up * .3f; if (!item && box.size.y > .8f) { big = box.size.y + .75f; mid = at + Vector3.up * box.size.y * .45f; }
                        var way = Quaternion.Euler(item ? 30 : 42, 12, 0) * Vector3.back; eye.transform.position = mid + way * (big * .5f / Mathf.Tan(12 * Mathf.Deg2Rad)); eye.transform.LookAt(mid); eye.Render();
                        var before = RenderTexture.active; RenderTexture.active = film; var t2 = new Texture2D(Side, Side, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, Side, Side), 0, 0); RenderTexture.active = before; sheet.SetPixels(c * Side, (some.Count - 1 - r) * Side, Side, Side, t2.GetPixels()); Object.DestroyImmediate(t2); Object.DestroyImmediate(model);
                    }
                    say.Add(line);
                }
                sheet.Apply(); File.WriteAllBytes(Path.Combine(Folder, $"tanaman_{page}.png"), sheet.EncodeToPNG()); Object.DestroyImmediate(sheet);
            }
        }
        finally { foreach (var l in others) if (l != null) l.enabled = true; Object.DestroyImmediate(soil); Object.DestroyImmediate(brown); Object.DestroyImmediate(eye.gameObject); Object.DestroyImmediate(sun.gameObject); film.Release(); }
        return string.Join("\n", say);
    }
}
