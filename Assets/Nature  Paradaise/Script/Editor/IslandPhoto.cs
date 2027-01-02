using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// "request-fotopulau" in Temp/WaterPreview with one line "B": a photo of that island straight from above
// (fotopulau.png, north up) and what stands on it (fotopulau.txt). Edit mode; the scene is only looked at.
[InitializeOnLoad]
internal static class IslandPhoto
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static string Request => Path.Combine(Folder, "request-fotopulau");
    const float Sea = 16.48f;

    static IslandPhoto() => EditorApplication.update += Look;

    static void Look()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
        string island = File.ReadAllText(Request).Trim();
        File.Delete(Request);
        string report;
        try { report = Take(island); }
        catch (System.Exception e) { report = e.ToString(); }
        File.WriteAllText(Path.Combine(Folder, "fotopulau.txt"), report + "\nDONE\n");
    }

    static string Take(string island)
    {
        var text = new StringBuilder();
        float minX = 1e9f, minZ = 1e9f, maxX = -1e9f, maxZ = -1e9f;
        Terrain[] terrains = Terrain.activeTerrains;
        foreach (Terrain t in terrains)
        {
            Vector3 at = t.transform.position, size = t.terrainData.size;
            for (float x = 0; x <= size.x; x += 3f)
                for (float z = 0; z <= size.z; z += 3f)
                {
                    if (FishingArea.IslandAt(new Vector3(at.x + x, 0f, at.z + z)) != island) continue;
                    if (t.terrainData.GetInterpolatedHeight(x / size.x, z / size.z) + at.y <= Sea + .05f) continue;
                    minX = Mathf.Min(minX, at.x + x); maxX = Mathf.Max(maxX, at.x + x);
                    minZ = Mathf.Min(minZ, at.z + z); maxZ = Mathf.Max(maxZ, at.z + z);
                }
            text.AppendLine($"terrain {t.name} {at} {size} pohon {t.terrainData.treeInstanceCount}");
        }
        text.AppendLine($"daratan {minX:0} {maxX:0} {minZ:0} {maxZ:0}");
        const float edge = 14f;
        float width = maxX - minX + edge * 2f, depth = maxZ - minZ + edge * 2f;
        Vector3 centre = new((minX + maxX) * .5f, 260f, (minZ + maxZ) * .5f);
        int w = 3000, h = Mathf.RoundToInt(w * depth / width);
        if (h > 3000) { h = 3000; w = Mathf.RoundToInt(h * width / depth); }
        text.AppendLine($"foto {centre.x - width * .5f:0.00} {centre.z - depth * .5f:0.00} {width:0.00} {depth:0.00} {w} {h}");

        var go = new GameObject("Foto Pulau") { hideFlags = HideFlags.HideAndDontSave };
        var camera = go.AddComponent<Camera>();
        go.transform.SetPositionAndRotation(centre, Quaternion.Euler(90f, 0f, 0f));
        camera.orthographic = true;
        camera.orthographicSize = depth * .5f;
        camera.aspect = width / depth;
        camera.nearClipPlane = 1f; camera.farClipPlane = 400f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.35f, .62f, .72f);
        var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        bool fog = RenderSettings.fog;
        float lod = QualitySettings.lodBias;
        var before = terrains.Select(t => (t, t.treeDistance, t.treeBillboardDistance, t.basemapDistance, t.heightmapPixelError)).ToArray();
        try
        {
            RenderSettings.fog = false;
            QualitySettings.lodBias = 40f;
            foreach (Terrain t in terrains) { t.treeDistance = 2000f; t.treeBillboardDistance = 2000f; t.basemapDistance = 2000f; t.heightmapPixelError = 2f; }
            camera.targetTexture = target;
            camera.Render(); camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Folder, "fotopulau.png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
        }
        finally
        {
            RenderSettings.fog = fog;
            QualitySettings.lodBias = lod;
            foreach (var (t, tree, billboard, basemap, error) in before) { t.treeDistance = tree; t.treeBillboardDistance = billboard; t.basemapDistance = basemap; t.heightmapPixelError = error; }
            camera.targetTexture = null;
            Object.DestroyImmediate(go);
            target.Release();
            Object.DestroyImmediate(target);
        }

        // Everything at least 2.5 m wide, named by the topmost parent that is still one thing.
        var things = new Dictionary<Transform, Bounds>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            Vector3 c = r.bounds.center;
            if (!r.enabled || c.x < minX || c.x > maxX || c.z < minZ || c.z > maxZ || FishingArea.IslandAt(c) != island) continue;
            Transform one = r.transform;
            while (one.parent != null && one.parent.childCount < 40 && Whole(one.parent) is { } b && Mathf.Max(b.size.x, b.size.z) < 34f) one = one.parent;
            if (things.TryGetValue(one, out Bounds had)) { had.Encapsulate(r.bounds); things[one] = had; }
            else things[one] = r.bounds;
        }
        foreach (var (t, b) in things.OrderByDescending(p => p.Value.size.x * p.Value.size.z).Select(p => (p.Key, p.Value)))
            if (Mathf.Max(b.size.x, b.size.z) > 2.5f) text.AppendLine($"benda\t{b.center.x:0.0}\t{b.center.z:0.0}\t{b.size.x:0.0}\t{b.size.y:0.0}\t{b.size.z:0.0}\t{Route(t)}");
        text.AppendLine($"scene berubah: {UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty}");
        return text.ToString();
    }

    static readonly Dictionary<Transform, Bounds?> wholes = new();
    static Bounds? Whole(Transform t)
    {
        if (wholes.TryGetValue(t, out var known)) return known;
        Bounds? all = null;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) { if (all is { } b) { b.Encapsulate(r.bounds); all = b; } else all = r.bounds; }
        return wholes[t] = all;
    }

    static string Route(Transform t) => t.parent == null ? t.name : Route(t.parent) + "/" + t.name;
}
