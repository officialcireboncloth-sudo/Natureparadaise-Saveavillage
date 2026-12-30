using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-bahan" in Temp/WaterPreview, one "mesh path|material path|yaw" per line: a sheet with a picture of each model
// from the front (bahan.png, four per row) and its size and triangles (bahan.txt). Touches no scene.
[InitializeOnLoad]
internal static class PartSheet
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static PartSheet() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-bahan");
        if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
        string[] lines = File.ReadAllLines(request).Where(l => l.Contains('|')).ToArray();
        File.Delete(request);
        const int size = 340;
        int rows = (lines.Length + 3) / 4;
        var sheet = new Texture2D(size * 4, size * rows, TextureFormat.RGB24, false);
        var text = new StringBuilder();
        for (int i = 0; i < lines.Length; i++)
        {
            string[] p = lines[i].Trim().Split('|');
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(p[0]);
            var material = AssetDatabase.LoadAssetAtPath<Material>(p[1]);
            if (model == null) { text.AppendLine(p[0] + ": none"); continue; }
            var u = new PreviewRenderUtility();
            GameObject go = Object.Instantiate(model);
            u.AddSingleGO(go);
            go.transform.rotation = Quaternion.Euler(0f, p.Length > 2 ? float.Parse(p[2]) : 0f, 0f) * go.transform.rotation;
            var all = go.GetComponentsInChildren<MeshRenderer>();
            Bounds b = all[0].bounds;
            foreach (MeshRenderer r in all) { b.Encapsulate(r.bounds); if (material != null) r.sharedMaterials = r.sharedMaterials.Select(_ => material).ToArray(); }
            text.AppendLine($"{i} {Path.GetFileNameWithoutExtension(p[0])}: ukuran {b.size} tengah {b.center} segitiga {string.Join("+", go.GetComponentsInChildren<MeshFilter>().Select(f => f.sharedMesh.triangles.Length / 3))} bagian {all.Length}");
            u.camera.orthographic = true;
            u.camera.orthographicSize = b.extents.magnitude * .85f;
            u.camera.nearClipPlane = .1f; u.camera.farClipPlane = 1000f;
            u.camera.transform.rotation = Quaternion.Euler(20f, 0f, 0f);
            u.camera.transform.position = b.center - u.camera.transform.forward * 300f;
            u.camera.clearFlags = CameraClearFlags.SolidColor; u.camera.backgroundColor = new Color(.35f, .45f, .4f);
            u.lights[0].intensity = 1.3f; u.lights[0].transform.rotation = Quaternion.Euler(45f, 40f, 0f); u.ambientColor = Color.gray;
            u.BeginPreview(new Rect(0, 0, size, size), GUIStyle.none);
            u.Render(true);
            var shot = (RenderTexture)u.EndPreview();
            RenderTexture before = RenderTexture.active;
            var small = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(shot, small);
            RenderTexture.active = small;
            sheet.ReadPixels(new Rect(0, 0, size, size), i % 4 * size, (rows - 1 - i / 4) * size);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(small);
            u.Cleanup();
        }
        sheet.Apply();
        File.WriteAllBytes(Path.Combine(Folder, "bahan.png"), sheet.EncodeToPNG());
        Object.DestroyImmediate(sheet);
        File.WriteAllText(Path.Combine(Folder, "bahan.txt"), text + "DONE\n");
    };
}
