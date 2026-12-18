using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Editor-side setup for fishing (zones, fish data, portraits). Driven by trigger files in Temp/WaterPreview,
// dispatched from WaterPreviewCapture.
internal static class FishingSetupTools
{
    internal static bool TryRun(string folder)
    {
        if (FishingDataBuilder.TryRun(folder)) return true;
        string landmark = Path.Combine(folder, "request-landmark");
        if (File.Exists(landmark))
        {
            string[] words = File.ReadAllLines(landmark).Select(l => l.Trim().ToLowerInvariant()).Where(l => l.Length > 0).ToArray();
            File.Delete(landmark);
            File.WriteAllText(Path.Combine(folder, "landmark.txt"), Landmarks(words));
            return true;
        }
        string topMap = Path.Combine(folder, "request-petaikan");
        if (File.Exists(topMap))
        {
            string[] a = File.ReadAllText(topMap).Trim().Split(' ');
            File.Delete(topMap);
            // "minX minZ maxX maxZ" (default: all islands); grid line every 50 m, thick every 100 m.
            Rect area = a.Length == 4 ? Rect.MinMaxRect(float.Parse(a[0]), float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3]))
                : Rect.MinMaxRect(-220f, 40f, 660f, 1360f);
            TopDown(area, Path.Combine(folder, "petaikan.png"));
            return true;
        }
        return false;
    }

    static void TopDown(Rect area, string file)
    {
        const float metresPerPixel = 0.5f;
        int w = Mathf.RoundToInt(area.width / metresPerPixel), h = Mathf.RoundToInt(area.height / metresPerPixel);
        var go = new GameObject("TopDownCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = area.height * 0.5f;
        cam.aspect = area.width / area.height;
        cam.transform.position = new Vector3(area.center.x, 400f, area.center.y);
        cam.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        cam.nearClipPlane = 1f; cam.farClipPlane = 800f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        for (float x = Mathf.Ceil(area.xMin / 50f) * 50f; x < area.xMax; x += 50f)
        {
            int px = Mathf.RoundToInt((x - area.xMin) / metresPerPixel);
            Color c = Mathf.Approximately(x % 100f, 0f) ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            for (int y = 0; y < h; y++) tex.SetPixel(px, y, Color.Lerp(tex.GetPixel(px, y), c, c.a));
        }
        for (float z = Mathf.Ceil(area.yMin / 50f) * 50f; z < area.yMax; z += 50f)
        {
            int py = Mathf.RoundToInt((z - area.yMin) / metresPerPixel);
            Color c = Mathf.Approximately(z % 100f, 0f) ? Color.white : new Color(1f, 1f, 1f, 0.5f);
            for (int x = 0; x < w; x++) tex.SetPixel(x, py, Color.Lerp(tex.GetPixel(x, py), c, c.a));
        }
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }

    // Objects whose name contains one of the words; only the top-most match of each branch is listed.
    static string Landmarks(string[] words)
    {
        var report = new StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string name = t.name.ToLowerInvariant();
                if (!words.Any(name.Contains)) continue;
                bool parentMatched = false;
                for (Transform p = t.parent; p != null; p = p.parent)
                    if (words.Any(p.name.ToLowerInvariant().Contains)) { parentMatched = true; break; }
                if (parentMatched) continue;
                Vector3 c = t.position;
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds;
                    foreach (Renderer r in rs) b.Encapsulate(r.bounds);
                    c = b.center;
                    report.AppendLine($"{ObjPath(t)} | center ({c.x:0},{c.y:0},{c.z:0}) size ({b.size.x:0},{b.size.z:0})");
                }
                else report.AppendLine($"{ObjPath(t)} | pos ({c.x:0},{c.y:0},{c.z:0})");
            }
        return report.ToString();
    }

    internal static string ObjPath(Transform t) => t.parent == null ? t.name : ObjPath(t.parent) + "/" + t.name;
}
