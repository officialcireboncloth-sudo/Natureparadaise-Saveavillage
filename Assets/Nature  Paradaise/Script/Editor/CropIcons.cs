using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>"request-potret" in Temp/WaterPreview: one line each "file|prefab path|picture side|scale|up 1, soil 1": a picture without background (potret_file.png), from which the icons are painted. Answer potret.txt.</summary>
static class CropIcons
{
    static string Folder => Path.Combine(Directory.GetCurrentDirectory(), "Temp/WaterPreview");
    [InitializeOnLoadMethod]
    static void Watch() => EditorApplication.update += () =>
    {
        string ask = Path.Combine(Folder, "request-potret"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(ask)) return;
        var lines = File.ReadAllLines(ask); File.Delete(ask); string said; try { said = Take(lines); } catch (Exception e) { said = "GAGAL " + e; } File.WriteAllText(Path.Combine(Folder, "potret.txt"), said + "\nDONE\n");
    };

    static string Take(string[] lines)
    {
        string say = ""; var at = new Vector3(0, 900, 0); var eye = new GameObject("Kamera Potret") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>(); eye.clearFlags = CameraClearFlags.SolidColor; eye.backgroundColor = Color.clear; eye.nearClipPlane = .01f; eye.farClipPlane = 60; eye.orthographic = true;
        var sun = new GameObject("Matahari Potret") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.15f; sun.transform.rotation = Quaternion.Euler(44, 28, 0); sun.shadows = LightShadows.Soft; sun.shadowStrength = .6f;
        var others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l != sun && l.type == LightType.Directional && l.enabled).ToArray(); foreach (var l in others) l.enabled = false;
        try
        {
            foreach (string line in lines)
            {
                var p = line.Split('|'); if (p.Length < 4) continue; var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p[1]); if (prefab == null) { say += "TANPA " + p[1] + "\n"; continue; }
                int side = int.Parse(p[2]); var film = new RenderTexture(side, side, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 }; eye.targetTexture = film; var model = Object.Instantiate(prefab, at, Quaternion.identity); model.transform.localScale *= float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture);
                foreach (var t in model.GetComponentsInChildren<Transform>()) t.gameObject.hideFlags = HideFlags.HideAndDontSave; foreach (var g in model.GetComponentsInChildren<LODGroup>()) g.ForceLOD(0);
                var parts = model.GetComponentsInChildren<Renderer>(); var box = parts[0].bounds; foreach (var r in parts) box.Encapsulate(r.bounds); var way = Quaternion.Euler(30, 0, 0) * Vector3.back; eye.transform.position = box.center + way * 20; eye.transform.LookAt(box.center);
                float wide = p.Length > 4 ? float.Parse(p[4], System.Globalization.CultureInfo.InvariantCulture) : box.size.magnitude * 1.02f; eye.orthographicSize = wide * .5f; eye.Render(); var before = RenderTexture.active; RenderTexture.active = film; var shot = new Texture2D(side, side, TextureFormat.RGBA32, false); shot.ReadPixels(new Rect(0, 0, side, side), 0, 0); RenderTexture.active = before; File.WriteAllBytes(Path.Combine(Folder, "potret_" + p[0] + ".png"), shot.EncodeToPNG()); Object.DestroyImmediate(shot); Object.DestroyImmediate(model); eye.targetTexture = null; film.Release(); say += $"{p[0]} {box.size.x:0.00}x{box.size.y:0.00}\n";
            }
        }
        finally { foreach (var l in others) if (l != null) l.enabled = true; Object.DestroyImmediate(eye.gameObject); Object.DestroyImmediate(sun.gameObject); }
        return say;
    }
}
