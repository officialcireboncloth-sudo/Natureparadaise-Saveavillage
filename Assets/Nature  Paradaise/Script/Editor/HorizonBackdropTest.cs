using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-cekcakrawala" in Temp/WaterPreview: enters Play mode in the world map, stands the player on the highest
// ground of the islands and shoots the game view towards the sea, with the distant mountain panorama. When the HD
// strip is not imported yet a simple painted placeholder ridge is used. Writes cekcakrawala.txt and
// cekcakrawala_*.png, then leaves Play.
[InitializeOnLoad]
internal static class HorizonBackdropTest
{
    const string Key = "HorizonBackdropTest.Start";
    const string StepKey = "HorizonBackdropTest.Step";
    const string SceneKey = "HorizonBackdropTest.Scene";
    const string MapScene = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static Vector3 peak, beach;

    static HorizonBackdropTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekcakrawala");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) <= 0f) // 0: asked before but Play never started (compile errors)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekcakrawala.txt"), "");
                SessionState.SetFloat(Key, 0f);
                SessionState.SetInt(StepKey, 0);
                SessionState.SetString(SceneKey, EditorSceneManager.playModeStartScene != null ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MapScene);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                string previous = SessionState.GetString(SceneKey, "");
                EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(previous) ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
                SessionState.EraseFloat(Key);
            }
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); return; }
        float t = (float)(EditorApplication.timeSinceStartup - start);
        int step = SessionState.GetInt(StepKey, 0);
        if (step >= 99) return;
        try { Run(step, t); }
        catch (System.Exception e) { Finish("ERROR " + e); }
    }

    static void Run(int step, float t)
    {
        switch (step)
        {
            case 0 when t > 10f:
            {
                FindSpots();
                if (Resources.Load<Texture2D>("World/Horizon/Horizon_Far") == null)
                {
                    HorizonBackdrop.DebugFarTexture = Placeholder();
                    HorizonBackdrop.DebugRebuild();
                    Log("Horizon_Far belum ada: pakai gambar sementara");
                }
                var transition = SceneTransitionManager.Instance;
                if (transition != null && transition.IsInsideInterior)
                    Log("keluar rumah: " + transition.FastTravelToWorld(peak, Quaternion.identity));
                Next(step);
                break;
            }
            case 1 when t > 17f:
                Teleport(peak);
                Next(step);
                break;
            case 2 when t > 19.5f:
                Shot("1_puncak");
                Next(step);
                break;
            case 3 when t > 20f:
                Teleport(beach);
                Next(step);
                break;
            case 4 when t > 22.5f:
                Shot("2_pantai");
                Next(step);
                break;
            case 5 when t > 23f:
                Finish("selesai");
                break;
        }
    }

    // The highest ground on any terrain, and the lowest dry ground next to the sea.
    static void FindSpots()
    {
        float best = float.MinValue, beachBest = float.MaxValue;
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 o = terrain.GetPosition(), s = terrain.terrainData.size;
            for (float x = 10f; x < s.x - 10f; x += 8f)
                for (float z = 10f; z < s.z - 10f; z += 8f)
                {
                    Vector3 p = new(o.x + x, 0f, o.z + z);
                    float h = terrain.SampleHeight(p) + o.y;
                    if (h > best) { best = h; peak = new Vector3(p.x, h, p.z); }
                }
        }
        // A beach: dry land with open sea 10 m away, as far from the island centres as possible.
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 o = terrain.GetPosition(), s = terrain.terrainData.size;
            for (float x = 10f; x < s.x - 10f; x += 12f)
                for (float z = 10f; z < s.z - 10f; z += 12f)
                {
                    Vector3 p = new(o.x + x, 0f, o.z + z);
                    if (FishingWaterSurface.TrySample(p, out _, out _)) continue;
                    float h = FishingWaterSurface.GroundHeight(p);
                    if (float.IsNegativeInfinity(h)) continue;
                    bool sea = false;
                    for (int i = 0; i < 8 && !sea; i++)
                        sea = FishingWaterSurface.TrySample(p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 10f, out _, out FishingWaterType type) && type == FishingWaterType.Ocean;
                    if (sea && h < beachBest) { beachBest = h; beach = new Vector3(p.x, h, p.z); }
                }
        }
        Log($"puncak {peak}, pantai {beach}");
    }

    // A painted-looking ridge: snowy peaks over blue haze, transparent sky, seamless left to right.
    static Texture2D Placeholder()
    {
        const int w = 2048, h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            float u = x / (float)w * Mathf.PI * 2f;
            float ridge = .28f + .14f * Mathf.Sin(u * 3f + .5f) + .08f * Mathf.Sin(u * 7f + 1.3f) + .05f * Mathf.Sin(u * 17f) + .02f * Mathf.Sin(u * 41f);
            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                if (v > ridge) { pixels[y * w + x] = new Color32(0, 0, 0, 0); continue; }
                float k = v / ridge;
                Color rock = Color.Lerp(new Color(.47f, .58f, .7f), new Color(.6f, .69f, .78f), k);
                if (k > .82f && ridge > .33f) rock = new Color(.93f, .95f, .98f);
                pixels[y * w + x] = rock;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    static void Teleport(Vector3 to)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (Physics.Raycast(to + Vector3.up * 40f, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore)) to = hit.point + Vector3.up * .05f;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = to;
        if (controller != null) controller.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
    }

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"cekcakrawala_{name}.png"));
        Camera cam = Camera.main;
        Log($"{name}: kamera {cam?.transform.position} far {cam?.farClipPlane} pitch {cam?.transform.eulerAngles.x} fov {cam?.fieldOfView} ortho {cam?.orthographic}");
        Log($"  fog {RenderSettings.fog} mode {RenderSettings.fogMode} density {RenderSettings.fogDensity} end {RenderSettings.fogEndDistance} warna {RenderSettings.fogColor} mask {cam?.cullingMask} clear {cam?.clearFlags} skybox {RenderSettings.skybox?.name}");
        if (cam != null)
        {
            var urp = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            Log($"  urp renderType {urp?.renderType} stack {urp?.cameraStack?.Count} renderer {urp?.scriptableRenderer?.GetType().Name}");
        }
        Log($"  pegunungan di langit: {HorizonBackdrop.DebugActive}, skybox {RenderSettings.skybox?.name} shader {RenderSettings.skybox?.shader.name}");
    }

    static void Finish(string note)
    {
        Log(note + "\nDONE");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekcakrawala.txt"), line + "\n");
}
