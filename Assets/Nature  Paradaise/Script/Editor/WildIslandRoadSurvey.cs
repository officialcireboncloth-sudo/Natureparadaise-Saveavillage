using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// "request-petajalan" in Temp/WaterPreview: read-only survey of the wild island (Terrain_C) in the open Map scene.
// petajalan_foto.png = seen from above, petajalan_lapisan.png = strongest terrain layer per spot with the fresh water in
// blue, petajalan.txt = layers, bridges, docks and lamps that already stand there.
[InitializeOnLoad]
internal static class WildIslandRoadSurvey
{
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static readonly Color[] Palette = { new(.2f, .5f, .2f), new(.9f, .8f, .5f), new(1f, .2f, .2f), new(.5f, .5f, .5f), new(1f, .5f, 0f), new(.6f, .2f, .8f), new(0f, .3f, .1f), new(1f, 1f, 1f), new(.4f, .3f, .1f), new(1f, .4f, .8f) };

    static WildIslandRoadSurvey() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-petajalan");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(request)) return;
        File.Delete(request);
        var log = new StringBuilder();
        try { Survey(log); } catch (System.Exception e) { log.AppendLine(e.ToString()); }
        File.WriteAllText(Path.Combine(Folder, "petajalan.txt"), log + "DONE\n");
    }

    // Heights as text (metres, north on top, one number per 14 m; * = something solid above the ground), and the summits.
    static void Heights(Terrain terrain, StringBuilder log)
    {
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.GetPosition(), size = data.size;
        log.AppendLine($"heightmap {data.heightmapResolution} cell {size.x / (data.heightmapResolution - 1):0.00} x {size.z / (data.heightmapResolution - 1):0.00}");
        log.Append("z\\x ");
        for (float x = origin.x + 7f; x < origin.x + size.x; x += 14f) log.Append($"{x,5:0}");
        log.AppendLine();
        Physics.SyncTransforms();
        for (float z = origin.z + size.z - 7f; z > origin.z; z -= 14f)
        {
            log.Append($"{z,4:0}");
            for (float x = origin.x + 7f; x < origin.x + size.x; x += 14f)
            {
                float g = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
                bool above = Physics.Raycast(new Vector3(x, 300f, z), Vector3.down, out RaycastHit hit, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore) && hit.point.y > g + .6f;
                log.Append($"{g,4:0}{(above ? "*" : " ")}");
            }
            log.AppendLine();
        }
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.bounds.size.magnitude > 18f && r.bounds.center.x > origin.x && r.bounds.center.x < origin.x + size.x && r.bounds.center.z > origin.z && r.bounds.center.z < origin.z + size.z))
            log.AppendLine($"besar {r.name} pusat {r.bounds.center} ukuran {r.bounds.size} collider {r.GetComponent<Collider>() != null} bahan {(r.sharedMaterial != null ? r.sharedMaterial.name : "-")}");
    }

    static void Survey(StringBuilder log)
    {
        Terrain terrain = Terrain.activeTerrains.First(t => t.name == "Terrain_C");
        TerrainData data = terrain.terrainData;
        Vector3 origin = terrain.GetPosition(), size = data.size;
        log.AppendLine($"origin {origin} size {size} alphamap {data.alphamapWidth}");
        float[,,] splat = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        int layers = splat.GetLength(2);
        for (int i = 0; i < layers; i++) log.AppendLine($"layer {i} {data.terrainLayers[i].name} colour {Palette[i % Palette.Length]}");
        const int N = 1024;
        var map = new Texture2D(N, N, TextureFormat.RGB24, false);
        for (int y = 0; y < N; y++)
        for (int x = 0; x < N; x++)
        {
            int ax = x * data.alphamapWidth / N, ay = y * data.alphamapHeight / N, best = 0;
            for (int i = 1; i < layers; i++) if (splat[ay, ax, i] > splat[ay, ax, best]) best = i;
            Color c = Palette[best % Palette.Length];
            var p = new Vector3(origin.x + (x + .5f) / N * size.x, 0f, origin.z + (y + .5f) / N * size.z);
            if (FishingWaterSurface.TrySample(p, out _, out FishingWaterType type)) c = type == FishingWaterType.Ocean ? new Color(0, 0, .3f) : new Color(.1f, .4f, 1f);
            map.SetPixel(x, y, c);
        }
        File.WriteAllBytes(Path.Combine(Folder, "petajalan_lapisan.png"), map.EncodeToPNG());
        Object.DestroyImmediate(map);

        Heights(terrain, log);
        var go = new GameObject("Survey Camera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = size.z * .5f; cam.aspect = size.x / size.z;
        cam.nearClipPlane = 1f; cam.farClipPlane = 600f; cam.enabled = false;
        go.transform.SetPositionAndRotation(origin + new Vector3(size.x * .5f, 350f, size.z * .5f), Quaternion.Euler(90f, 0f, 0f));
        var rt = new RenderTexture(1600, Mathf.RoundToInt(1600 * size.z / size.x), 24);
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt;
        var photo = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        photo.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); photo.Apply();
        File.WriteAllBytes(Path.Combine(Folder, "petajalan_foto.png"), photo.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(photo); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);

        bool On(Vector3 p) => p.x > origin.x - 20 && p.x < origin.x + size.x + 20 && p.z > origin.z - 20 && p.z < origin.z + size.z + 20;
        string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        string[] words = { "jembatan", "dermaga", "lampu", "lamp", "lentera", "bridge", "jalan", "ramp" };
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(t => On(t.position) && words.Any(w => t.name.ToLowerInvariant().Contains(w))).OrderBy(PathOf).Take(150))
            log.AppendLine($"{PathOf(t)} {t.position} yaw {t.eulerAngles.y:0} aktif {t.gameObject.activeInHierarchy}");
        foreach (var group in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.type != LightType.Directional && On(l.transform.position)))
            log.AppendLine($"light {PathOf(group.transform)} {group.transform.position}");
        log.AppendLine("roots di sini: " + string.Join(", ", terrain.gameObject.scene.GetRootGameObjects().Select(r => r.name)));
    }
}
