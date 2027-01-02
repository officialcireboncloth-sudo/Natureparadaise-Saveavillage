using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// "request-kedip" in Temp/WaterPreview: how much does the player's house flicker? The picture is taken again and again with the camera moved by
// parts of one pixel, and with the sun a little further; what changes more than it should is flicker. Report: kedip.txt, map: kedip_*.png.
internal static partial class PulauPrototipe
{
    [InitializeOnLoadMethod]
    static void WatchFlicker() => EditorApplication.update += () =>
    {
        string request = Path.Combine(Folder, "request-kedip"); if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return; File.Delete(request); var log = new StringBuilder();
        try { Flicker(log); } catch (System.Exception e) { log.AppendLine("GAGAL " + e); } File.WriteAllText(Path.Combine(Folder, "kedip.txt"), log + "DONE\n");
    };

    static void Flicker(StringBuilder log)
    {
        const int W = 1280, H = 720; var eye = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(k => k.CompareTag("MainCamera")); var data = eye.GetUniversalAdditionalCameraData(); var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline; log.AppendLine($"pengaturan: {urp.name}, MSAA {urp.msaaSampleCount}, skala {urp.renderScale}, penghalus kamera {data.antialiasing}, kualitas {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        var house = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).First(r => r.name == "Gaya_Pemain1"); var box = house.bounds; var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(l => l.enabled && l.type == LightType.Directional);
        var c = new GameObject("ukur kedip").AddComponent<Camera>(); c.fieldOfView = eye.fieldOfView; c.nearClipPlane = .3f; c.farClipPlane = 120f; var look = Quaternion.Euler(eye.transform.eulerAngles.x, 0f, 0f); c.transform.SetPositionAndRotation(box.center - look * Vector3.forward * (11f / Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad) * .8f), look); var own = c.GetUniversalAdditionalCameraData(); own.renderPostProcessing = data.renderPostProcessing; own.volumeLayerMask = data.volumeLayerMask; own.antialiasing = data.antialiasing; own.antialiasingQuality = data.antialiasingQuality;
        c.aspect = W / (float)H; Vector3 home = c.transform.position; float pixel = 2f * Vector3.Distance(home, box.center) * Mathf.Tan(c.fieldOfView * .5f * Mathf.Deg2Rad) / H; Vector3 a = Vector3.one * 9f, b = Vector3.one * -9f; for (int i = 0; i < 8; i++) { var q = c.WorldToViewportPoint(new Vector3((i & 1) == 0 ? box.min.x : box.max.x, (i & 2) == 0 ? box.min.y : box.max.y, (i & 4) == 0 ? box.min.z : box.max.z)); a = Vector3.Min(a, q); b = Vector3.Max(b, q); } int x0 = (int)(Mathf.Min(a.x, b.x) * W), x1 = (int)(Mathf.Max(a.x, b.x) * W), y0 = (int)(Mathf.Clamp01(Mathf.Min(a.y, b.y)) * H), y1 = (int)(Mathf.Clamp01(Mathf.Max(a.y, b.y)) * H); var was = sun.transform.rotation; int msaaWas = urp.msaaSampleCount; float scaleWas = urp.renderScale;
        Color[] Take(int msaa, Vector2 shift, float turn, string keep = null)
        {
            c.transform.position = home + (c.transform.right * shift.x + c.transform.up * shift.y) * pixel; sun.transform.rotation = Quaternion.Euler(turn, 0f, 0f) * was; var target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = msaa }; c.targetTexture = target; c.Render(); RenderTexture.active = target; var image = new Texture2D(W, H, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply(); if (keep != null) File.WriteAllBytes(Path.Combine(Folder, keep), image.EncodeToPNG()); var p = image.GetPixels(); RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(image); Object.DestroyImmediate(target); return p;
        }
        void Measure(string name, int msaa)
        {
            urp.msaaSampleCount = msaa;
            foreach (bool light in new[] { false, true })
            {
                var shots = new List<Color[]>(); for (int i = 0; i < 5; i++) shots.Add(light ? Take(msaa, Vector2.zero, i * .1f, i == 0 ? $"kedip_{name}_gambar.png" : null) : Take(msaa, new Vector2(i / 4f, i / 4f), 0f)); double sum = 0; int many = 0, loud = 0; var map = new Texture2D(W, H, TextureFormat.RGB24, false); var heat = new Color[W * H];
                for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int k = y * W + x; float first = shots[0][k].grayscale, last = shots[4][k].grayscale, d = 0f; for (int i = 1; i < 4; i++) d = Mathf.Max(d, Mathf.Abs(shots[i][k].grayscale - Mathf.Lerp(first, last, i / 4f))); sum += d; many++; if (d > .08f) loud++; heat[k] = new Color(d * 3f, d * 1.5f, 0f); }
                map.SetPixels(heat); map.Apply(); File.WriteAllBytes(Path.Combine(Folder, $"kedip_{name}_{(light ? "matahari" : "gerak")}.png"), map.EncodeToPNG()); Object.DestroyImmediate(map); log.AppendLine($"{name}, {(light ? "matahari bergeser" : "kamera bergeser  ")}: rata-rata {sum / many:0.0000}, titik berkedip {100.0 * loud / many:0.00}%");
            }
        }
        try
        {
            Measure("halus1", 1); Measure("halus2", 2); Measure("halus4", 4); urp.renderScale = 1f; Measure("halus1_skala1", 1); Measure("halus4_skala1", 4); urp.renderScale = scaleWas; var shadow = house.receiveShadows; house.receiveShadows = false; Measure("halus4_tanpa_bayangan", 4); house.receiveShadows = shadow;
            if (homePaint == null) homePaint = house.sharedMaterials[0]; var paint = house.sharedMaterials[0]; var picture = (Texture2D)paint.GetTexture("_BaseMap"); var plain = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; plain.SetPixels(picture.GetPixels()); plain.Apply(); log.AppendLine("palet rumah: lapisan kecil " + picture.mipmapCount); paint.SetTexture("_BaseMap", plain); Measure("halus4_palet_polos", 4); float much = paint.GetFloat("_Strength"); paint.SetFloat("_Strength", 0f); Measure("halus4_tanpa_serat", 4); paint.SetFloat("_Strength", much); paint.SetTexture("_BaseMap", picture); Object.DestroyImmediate(plain);
        }
        finally { urp.msaaSampleCount = msaaWas; urp.renderScale = scaleWas; sun.transform.rotation = was; Object.DestroyImmediate(c.gameObject); }
    }
}
