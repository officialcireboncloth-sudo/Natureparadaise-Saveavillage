using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-cekbuaya" in Temp/WaterPreview: enters Play mode, goes to the swamp, puts a crocodile in the water away from
// the player and photographs its head from the side with the jaw held shut, half open and wide open. Writes
// cekbuaya.txt and cekbuaya_*.png, then leaves Play.
[InitializeOnLoad]
internal static class CrocodileJawTest
{
    const string Key = "CrocodileJawTest.Start";
    const string StepKey = "CrocodileJawTest.Step";
    const string SceneKey = "CrocodileJawTest.Scene";
    const string MapScene = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static Vector3 bank, water;

    static CrocodileJawTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekbuaya");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekbuaya.txt"), "");
                SessionState.SetFloat(Key, 0f);
                SessionState.SetInt(StepKey, 0);
                // Always start in the world map, whatever scene is open in the editor; restored afterwards.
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
                Log("scene " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                var areas = WetlandDecor.SwampAreas();
                if (areas.Count == 0) { Finish("rawa tidak ditemukan"); return; }
                Bounds swamp = areas[0];
                swamp.Expand(new Vector3(-24f, 0f, -24f));
                if (!FindBank(swamp, out bank, out water)) { Finish("tepi rawa tidak ditemukan"); return; }
                var transition = SceneTransitionManager.Instance;
                if (transition != null && transition.IsInsideInterior)
                {
                    Vector3 look = water - bank; look.y = 0f;
                    Log("keluar rumah: " + transition.FastTravelToWorld(bank, Quaternion.LookRotation(look)));
                }
                Next(step);
                break;
            }
            case 1 when t > 18f:
            {
                Teleport(bank, water);
                Vector3 dir = water - bank; dir.y = 0f; dir.Normalize();
                Vector3 at = bank + dir * 9f;
                HostileWildlife.DebugJaw = 0f;
                // Side-on to the player so the jaw line is seen in profile.
                Vector3 side = Vector3.Cross(Vector3.up, dir);
                Log($"buaya dibuat: {HostileWildlife.DebugSpawn(false, at, Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg)}");
                Next(step);
                break;
            }
            case 2 when t > 20f: Shot("1_diam_tertutup", 0f); Next(step); break;
            case 3 when t > 21f: Shot("2_setengah", .45f); Next(step); break;
            case 4 when t > 22f: Shot("3_menggigit", 1f); Next(step); break;
            case 5 when t > 23f:
                HostileWildlife.DebugJaw = -1f;
                Finish("selesai");
                break;
        }
    }

    // Renders the crocodile's head from its side with a temporary camera, after holding the jaw for a moment.
    static void Shot(string name, float jaw)
    {
        HostileWildlife.DebugJaw = jaw;
        Transform head = HostileWildlife.DebugCrocodileHead(water, out Transform root);
        if (head == null) { Log($"{name}: buaya tidak ada"); return; }
        // Lift it out of the water for this one frame so the lower jaw shows.
        Vector3 floating = root.position;
        root.position += Vector3.up * .55f;
        Vector3 forward = root.forward, right = root.right;
        Vector3 target = head.position + forward * .35f;
        var go = new GameObject("Jaw Test Camera");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 32f;
        cam.nearClipPlane = .05f;
        go.transform.position = target + right * 2.6f + Vector3.up * .55f;
        go.transform.LookAt(target);
        var rt = new RenderTexture(960, 640, 24);
        cam.targetTexture = rt;
        cam.Render();
        root.position = floating;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, $"cekbuaya_{name}.png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.Destroy(go);
        Object.Destroy(rt);
        Object.Destroy(tex);
        Log($"{name}: jaw {jaw} @ {head.position}");
    }

    static bool FindBank(Bounds area, out Vector3 bankAt, out Vector3 waterAt)
    {
        bankAt = waterAt = default;
        float best = float.MaxValue;
        for (float x = area.min.x; x <= area.max.x; x += 2f)
            for (float z = area.min.z; z <= area.max.z; z += 2f)
            {
                Vector3 p = new(x, 0f, z);
                if (FishingWaterSurface.TrySample(p, out _, out _)) continue;
                float g = FishingWaterSurface.GroundHeight(p);
                if (float.IsNegativeInfinity(g)) continue;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 q = p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 4f;
                    Vector3 far = p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 10f;
                    if (!FishingWaterSurface.TrySample(q, out float s, out FishingWaterType type) || type == FishingWaterType.Ocean) continue;
                    if (!FishingWaterSurface.TrySample(far, out _, out _)) continue;
                    if (s - FishingWaterSurface.GroundHeight(q) < .6f || g - s > .8f) continue;
                    float d = new Vector2(p.x - area.center.x, p.z - area.center.z).sqrMagnitude;
                    if (d < best) { best = d; bankAt = new Vector3(p.x, g, p.z); waterAt = new Vector3(q.x, s, q.z); }
                }
            }
        return best < float.MaxValue;
    }

    static void Teleport(Vector3 to, Vector3 look)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (Physics.Raycast(to + Vector3.up * 30f, Vector3.down, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore)) to = hit.point + Vector3.up * .05f;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = to;
        if (controller != null) controller.enabled = true;
        player.FaceTowardsInteraction(look);
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
    }

    static void Finish(string note)
    {
        HostileWildlife.DebugJaw = -1f;
        Log(note + "\nDONE");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekbuaya.txt"), line + "\n");
}
