using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Renders the open map's beach, lake and river from a game-like camera into Temp/WaterPreview,
/// so the water look can be compared with reference pictures without entering Play mode.
/// </summary>
internal static class WaterPreviewCapture
{
    const string MenuPath = "Nature Paradise/Map/Foto Air";
    const int Width = 1280, Height = 720;

    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/WaterPreview"));
    static string RequestFile => Path.Combine(Folder, "request");
    static double nextPoll;
    static bool refreshed;

    // Creating Temp/WaterPreview/request asks for a refresh and a new set of pictures, even while
    // the editor is in the background (handy when tuning the water from outside Unity).
    [InitializeOnLoadMethod]
    static void WatchRequests() => EditorApplication.update += Poll;

    // Temp/WaterPreview/request-play containing a weather name (Sunny, Rain, ...) and optionally an hour
    // ("Sunny 12") enters Play mode, sets that weather and time, photographs the water with the game's
    // runtime lighting and leaves Play mode again. Short sessions like this do not write the save.
    static string PlayRequestFile => Path.Combine(Folder, "request-play");
    const string PlayStateKey = "WaterPreviewCapture.Play";
    const string PlayStartKey = "WaterPreviewCapture.PlayStart";

    static void PollPlay()
    {
        string state = SessionState.GetString(PlayStateKey, "");
        if (!EditorApplication.isPlaying)
        {
            if (state == "" && File.Exists(PlayRequestFile) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string request = File.ReadAllText(PlayRequestFile).Trim();
                File.Delete(PlayRequestFile);
                SessionState.SetString(PlayStateKey, request == "" ? "Sunny 12" : request);
                SessionState.SetFloat(PlayStartKey, 0);
                EditorApplication.EnterPlaymode();
            }
            else if (state == "done") SessionState.EraseString(PlayStateKey);
            // Play was stopped before the capture finished (for example by hand): start over cleanly.
            else if (state != "" && SessionState.GetFloat(PlayStartKey, 0) > 0 && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.EraseString(PlayStateKey);
                SessionState.EraseString(PlayStateKey + ".set");
                SessionState.EraseString(PlayStateKey + ".shot");
            }
            return;
        }
        if (state == "" || state == "done") return;

        float started = SessionState.GetFloat(PlayStartKey, 0);
        if (started == 0) { SessionState.SetFloat(PlayStartKey, (float)EditorApplication.timeSinceStartup); return; }
        double elapsed = EditorApplication.timeSinceStartup - started;
        string[] parts = state.Split(' ');
        if (elapsed > 6 && SessionState.GetString(PlayStateKey + ".set", "") != state)
        {
            SessionState.SetString(PlayStateKey + ".set", state);
            var weather = Object.FindFirstObjectByType<WeatherSystem>();
            if (weather != null && System.Enum.TryParse(parts[0], true, out WeatherType type)) weather.SetDebugWeather(type);
            if (parts.Length > 1 && int.TryParse(parts[1], out int hour) && TimeManager.Instance != null)
                TimeManager.Instance.SetClockSameDay(hour, 0);
            MovePlayerToBeach();
        }
        string name = "play_" + parts[0].ToLowerInvariant();
        if (elapsed > 13 && SessionState.GetString(PlayStateKey + ".shot", "") != state)
        {
            // Exactly what the Game view shows: game camera, its stack, post-processing and weather.
            SessionState.SetString(PlayStateKey + ".shot", state);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + "_layar.png"));
            Capture(name + "_");
            Camera game = Camera.main;
            if (game != null)
            {
                var report = new System.Text.StringBuilder();
                Shot(game.transform.position, game.transform.rotation, Path.Combine(Folder, name + "_kameragame.png"), report);
                var data = game.GetUniversalAdditionalCameraData();
                report.AppendLine($"game camera {game.name} pos {game.transform.position} rot {game.transform.eulerAngles} fov {game.fieldOfView} post {data.renderPostProcessing} renderer {data.scriptableRenderer?.GetType().Name} stack {data.cameraStack?.Count} volumeMask {data.volumeLayerMask.value} trigger {data.volumeTrigger}");
                // The game camera itself, rendered into a texture (no UI on top).
                var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
                RenderTexture keep = game.targetTexture;
                game.targetTexture = rt; game.Render(); game.targetTexture = keep;
                RenderTexture.active = rt;
                var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(Folder, name + "_kameragame_asli.png"), tex.EncodeToPNG());
                RenderTexture.active = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
                report.AppendLine($"hdr {game.allowHDR} msaa {game.allowMSAA}");
                report.AppendLine($"fog {RenderSettings.fog} mode {RenderSettings.fogMode} color {RenderSettings.fogColor} density {RenderSettings.fogDensity} start {RenderSettings.fogStartDistance} end {RenderSettings.fogEndDistance}");
                report.AppendLine($"mainLight {Shader.GetGlobalVector("_MainLightColor")} pos {Shader.GetGlobalVector("_MainLightPosition")}");
                Shot(game.transform.position, game.transform.rotation, Path.Combine(Folder, name + "_kameragame_lagi.png"), report);
                report.AppendLine("GAME DATA " + EditorJsonUtility.ToJson(data));
                report.AppendLine("GAME CAMERA " + EditorJsonUtility.ToJson(game));
                foreach (var c in game.GetComponents<Component>()) report.AppendLine("component " + c.GetType().FullName);
                var probe = new GameObject("probe") { hideFlags = HideFlags.HideAndDontSave };
                var probeCam = probe.AddComponent<Camera>(); probeCam.CopyFrom(game);
                var probeData = probeCam.GetUniversalAdditionalCameraData();
                probeData.renderPostProcessing = data.renderPostProcessing; probeData.volumeLayerMask = data.volumeLayerMask; probeData.antialiasing = data.antialiasing;
                report.AppendLine("MY DATA " + EditorJsonUtility.ToJson(probeData));
                report.AppendLine("MY CAMERA " + EditorJsonUtility.ToJson(probeCam));
                Object.DestroyImmediate(probe);
                foreach (var g in Object.FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsSortMode.None))
                {
                    if (!g.isActiveAndEnabled || g.color.a <= 0.01f || g.canvas == null) continue;
                    Rect r = g.rectTransform.rect; Vector2 scale = g.canvas.transform.lossyScale;
                    if (r.width * g.rectTransform.lossyScale.x >= Screen.width * .8f && r.height * g.rectTransform.lossyScale.y >= Screen.height * .8f)
                        report.AppendLine($"fullscreen ui {g.name} ({g.GetType().Name}) color {g.color} canvas {g.canvas.name}");
                }
                foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                    report.AppendLine($"volume {v.name} global {v.isGlobal} weight {v.weight} priority {v.priority} profile {(v.sharedProfile != null ? v.sharedProfile.name : "-")}");
                File.AppendAllText(Path.Combine(Folder, "report.txt"), report.ToString());
            }
        }
        if (elapsed > 15)
        {
            SessionState.SetString(PlayStateKey, "done");
            SessionState.EraseString(PlayStateKey + ".set");
            SessionState.EraseString(PlayStateKey + ".shot");
            EditorApplication.ExitPlaymode();
        }
    }

    static void Poll()
    {
        PollPlay();
        if (EditorApplication.timeSinceStartup < nextPoll || EditorApplication.isPlayingOrWillChangePlaymode) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (!File.Exists(RequestFile)) { refreshed = false; return; }
        if (!refreshed)
        {
            refreshed = true;
            AssetDatabase.Refresh();
            return;
        }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(RequestFile);
        refreshed = false;
        string coasts = Path.Combine(Folder, "request-pantai");
        if (File.Exists(coasts))
        {
            File.Delete(coasts);
            CaptureCoasts();
            return;
        }
        // "request-bake" next to the request file rebakes the ocean shore map before the photos.
        string bake = Path.Combine(Folder, "request-bake");
        if (File.Exists(bake))
        {
            File.Delete(bake);
            EditorApplication.ExecuteMenuItem("Nature Paradise/Map/Bake Ocean Shore Map");
        }
        Capture("");
        var list = new System.Text.StringBuilder();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m != null && m.shader != null && (m.shader.name.Contains("Water") || m.shader.name.Contains("River") || m.shader.name.Contains("Ocean") || m.name.ToLowerInvariant().Contains("foam") || m.name.ToLowerInvariant().Contains("buih")))
                    list.AppendLine($"{GetPath(r.transform)} | {m.name} | {m.shader.name} | {r.bounds.center} {r.bounds.size}");
        File.WriteAllText(Path.Combine(Folder, "water-renderers.txt"), list.ToString());
    }

    // Photographs many stretches of coast across every island, from the game camera's angle, so the shoreline
    // can be checked everywhere: pantai_00.png, pantai_01.png ... plus pantai.txt with their positions.
    static void CaptureCoasts()
    {
        Scene scene = SceneManager.GetActiveScene();
        MeshRenderer ocean = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).FirstOrDefault(r => r.name == "Water");
        if (ocean == null) return;
        float sea = ocean.transform.position.y;
        var found = new System.Collections.Generic.List<Vector3>();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 o = t.GetPosition(); Vector3 size = t.terrainData.size;
            for (float x = 8; x < size.x - 8; x += 6)
            for (float z = 8; z < size.z - 8; z += 6)
            {
                var p = new Vector3(o.x + x, 0, o.z + z);
                if (Mathf.Abs(t.SampleHeight(p) + o.y - sea) > .2f) continue;
                bool open = false;
                foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    open |= t.SampleHeight(p + d * 12) + o.y < sea - 1.5f;
                if (!open || found.Any(f => (f - p).sqrMagnitude < 110f * 110f)) continue;
                found.Add(new Vector3(p.x, sea, p.z));
            }
        }
        Quaternion rotation = Quaternion.Euler(30f, 245.72f, 0f);
        var report = new System.Text.StringBuilder();
        for (int i = 0; i < found.Count && i < 30; i++)
        {
            Vector3 position = found[i] - rotation * Vector3.forward * 30f;
            Shot(position, rotation, Path.Combine(Folder, $"pantai_{i:00}.png"), report);
        }
        File.WriteAllText(Path.Combine(Folder, "pantai.txt"), $"{found.Count} coasts\n" + string.Join("\n", found) + "\n" + report);
    }

    static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent) + "/" + t.name;

    [MenuItem(MenuPath)]
    static void CaptureMenu() => Capture("");

    static void Capture(string prefix)
    {
        string folder = Folder;
        Directory.CreateDirectory(folder);
        var report = new System.Text.StringBuilder();
        Scene scene = SceneManager.GetActiveScene();
        var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).ToArray();
        MeshRenderer ocean = renderers.FirstOrDefault(r => r.name == "Water");
        Terrain[] terrains = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Terrain>(false)).ToArray();

        if (ocean != null && terrains.Length > 0 && TryFindBeach(terrains, ocean.transform.position.y, Vector3.forward, out Vector3 beach))
        {
            Rings(beach + new Vector3(1.5f, 0, 3f));
            Shot(beach + new Vector3(0, 0, 5f), Path.Combine(folder, prefix + "laut.png"), 24f, report);
        }
        else report.AppendLine("no beach found");

        foreach (MeshRenderer water in renderers.Where(r => r != ocean && r.sharedMaterial != null &&
                     (r.sharedMaterial.name.Contains("Danau") || r.sharedMaterial.name.Contains("Sungai")))
                     .GroupBy(r => r.sharedMaterial.name).Select(g => g.First()))
        {
            Bounds b = water.bounds;
            Shot(new Vector3(b.center.x, b.max.y, b.center.z), Path.Combine(folder, prefix + water.sharedMaterial.name + ".png"), 16f, report);
        }
        File.WriteAllText(Path.Combine(folder, "report.txt"), report.ToString());
        Debug.Log("[WaterPreviewCapture] " + folder);
    }

    // Play mode only: puts the player in the shallows of the beach so the game camera looks at the sea.
    static void MovePlayerToBeach()
    {
        Scene scene = SceneManager.GetActiveScene();
        var renderers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(false)).ToArray();
        MeshRenderer ocean = renderers.FirstOrDefault(r => r.name == "Water");
        Terrain[] terrains = Terrain.activeTerrains;
        var player = Object.FindFirstObjectByType<PlayerController>();
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        // Look for a beach whose sea lies ahead of the game camera, like the reference video.
        Vector3 forward = follow != null ? Vector3.ProjectOnPlane(follow.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (ocean == null || player == null || !TryFindBeach(terrains, ocean.transform.position.y, forward, out Vector3 beach))
        {
            File.AppendAllText(Path.Combine(Folder, "report.txt"), $"move failed ocean={ocean != null} player={player != null}\n");
            return;
        }
        Vector3 spot = beach - forward * 1.5f;
        Terrain under = terrains.FirstOrDefault(t => t.terrainData.bounds.Contains(new Vector3(spot.x - t.GetPosition().x, t.terrainData.bounds.center.y, spot.z - t.GetPosition().z)));
        if (under != null) spot.y = under.SampleHeight(spot) + under.GetPosition().y + .05f;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = spot;
        if (controller != null) controller.enabled = true;
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        File.AppendAllText(Path.Combine(Folder, "report.txt"), $"player moved to {spot} (target {(follow != null && follow.Target != null ? follow.Target.name : "-")})\n");
    }

    // A spot at the waterline with land behind it and open water in front (towards -Z, the camera side).
    static bool TryFindBeach(Terrain[] terrains, float sea, Vector3 seaward, out Vector3 beach)
    {
        foreach (Terrain t in terrains)
        {
            Vector3 o = t.GetPosition(); Vector3 size = t.terrainData.size;
            for (float x = 12; x < size.x - 12; x += 4)
            for (float z = 12; z < size.z - 12; z += 4)
            {
                var p = new Vector3(o.x + x, 0, o.z + z);
                float h = t.SampleHeight(p) + o.y;
                Vector3 side = Vector3.Cross(Vector3.up, seaward);
                float front = t.SampleHeight(p + seaward * 9) + o.y;
                float back = t.SampleHeight(p - seaward * 5) + o.y;
                float left = t.SampleHeight(p - side * 6 + seaward) + o.y;
                float right = t.SampleHeight(p + side * 6 + seaward) + o.y;
                // Low land behind, so the game camera behind the player is not blocked by a hill.
                float behind = Mathf.Max(t.SampleHeight(p - seaward * 18), t.SampleHeight(p - seaward * 30)) + o.y;
                if (behind > sea + 3f) continue;
                if (Mathf.Abs(h - sea) < .15f && front < sea - 1.6f && back > sea + .4f &&
                    Mathf.Abs(left - sea) < 1.2f && Mathf.Abs(right - sea) < 1.2f)
                {
                    beach = new Vector3(p.x, sea, p.z);
                    return true;
                }
            }
        }
        beach = default;
        return false;
    }

    static void Rings(Vector3 p)
    {
        float now = Shader.GetGlobalVector("_Time").y;
        var data = new Vector4[8];
        data[0] = new Vector4(p.x, p.z, now - .55f, 1);
        Shader.SetGlobalVectorArray("_NPWaterRipples", data);
    }

    static void Shot(Vector3 target, string file, float distance, System.Text.StringBuilder report)
    {
        Vector3 position = target + Quaternion.Euler(55, 0, 0) * Vector3.back * distance;
        Shot(position, Quaternion.LookRotation(target - position), file, report);
    }

    static void Shot(Vector3 position, Quaternion rotation, string file, System.Text.StringBuilder report)
    {
        var go = new GameObject("WaterPreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        // Same renderer, background and post-processing as the game camera, so colours match Play mode.
        Camera game = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.CompareTag("MainCamera"));
        if (game != null) cam.CopyFrom(game);
        var data = cam.GetUniversalAdditionalCameraData();
        var gameData = game != null ? game.GetUniversalAdditionalCameraData() : null;
        data.renderPostProcessing = gameData == null || gameData.renderPostProcessing;
        if (gameData != null) { data.volumeLayerMask = gameData.volumeLayerMask; data.antialiasing = gameData.antialiasing; }
        if (game == null) cam.fieldOfView = 40;
        cam.nearClipPlane = .3f; cam.farClipPlane = Mathf.Max(cam.farClipPlane, 500);
        cam.targetDisplay = 0;
        // Roughly the gameplay camera: high and looking down at about 55 degrees.
        go.transform.SetPositionAndRotation(position, rotation);
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render(); cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null;
        Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        report.AppendLine($"{Path.GetFileName(file)} camera {position}");
    }
}
