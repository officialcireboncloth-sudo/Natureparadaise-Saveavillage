#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>"request-calon" in Temp/WaterPreview (one prefab path per line): takes a small picture of each, calon_*.png, with its size in calon.txt.</summary>
[InitializeOnLoad]
static class HeldModelPhotos
{
    const string Folder = "Temp/WaterPreview";
    static HeldModelPhotos() => EditorApplication.update += () =>
    {
        string request = Folder + "/request-calon";
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        var paths = File.ReadAllLines(request).Where(l => l.Trim().Length > 0).ToArray(); File.Delete(request); var said = new List<string>();
        try { Take(paths, said); } catch (Exception e) { said.Add("GAGAL " + e); }
        File.WriteAllLines(Folder + "/calon.txt", said.Append("DONE"));
    };

    static void Take(string[] paths, List<string> said)
    {
        const int Side = 200, Across = 8; int down = Mathf.CeilToInt(paths.Length / (float)Across);
        var sheet = new Texture2D(Side * Across, Side * down, TextureFormat.RGB24, false);
        var view = new PreviewRenderUtility(); view.camera.fieldOfView = 24; view.camera.nearClipPlane = .01f; view.camera.farClipPlane = 200; view.camera.clearFlags = CameraClearFlags.SolidColor; view.camera.backgroundColor = new Color(.47f, .62f, .4f);
        view.lights[0].intensity = 1.3f; view.lights[0].transform.rotation = Quaternion.Euler(45, -30, 0); view.lights[1].intensity = .7f; view.ambientColor = new Color(.5f, .5f, .5f);
        for (int i = 0; i < paths.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Nature  Paradaise/" + paths[i]); if (prefab == null) { said.Add($"{i + 1} TIDAK ADA {paths[i]}"); continue; }
            var made = view.InstantiatePrefabInScene(prefab); var all = made.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (all.Length == 0) { said.Add($"{i + 1} kosong {paths[i]}"); UnityEngine.Object.DestroyImmediate(made); continue; }
            var box = all[0].bounds; foreach (var r in all) box.Encapsulate(r.bounds);
            view.camera.transform.rotation = Quaternion.Euler(28, -35, 0); view.camera.transform.position = box.center - view.camera.transform.forward * Mathf.Max(.05f, box.extents.magnitude) * 5.1f;
            view.BeginStaticPreview(new Rect(0, 0, Side, Side)); view.Render(true); var picture = view.EndStaticPreview();
            sheet.SetPixels(i % Across * Side, (down - 1 - i / Across) * Side, Side, Side, picture.GetPixels(0, 0, Side, Side));
            said.Add($"{i + 1} {Path.GetFileNameWithoutExtension(paths[i])} {box.size.x:0.00}x{box.size.y:0.00}x{box.size.z:0.00}"); UnityEngine.Object.DestroyImmediate(made);
        }
        view.Cleanup(); sheet.Apply(); File.WriteAllBytes(Folder + "/calon.png", sheet.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(sheet);
    }
}
#endif
