using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-cekefek" in Temp/WaterPreview: enters Play mode in the world map, stands the player at a farm field and
// fires the farm action effects (hoe swing, watering splash, planting, harvest, axe swing) next to them, photographing
// each through the game camera a moment later. Writes cekefek.txt and cekefek_*.png, then leaves Play.
[InitializeOnLoad]
internal static class FarmEffectsTest
{
    const string Key = "FarmEffectsTest.Start";
    const string StepKey = "FarmEffectsTest.Step";
    const string SceneKey = "FarmEffectsTest.Scene";
    const string MapScene = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static float fired;

    static FarmEffectsTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekefek");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekefek.txt"), "");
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

    static Transform Player()
    {
        var p = Object.FindFirstObjectByType<PlayerController>();
        return p != null ? p.transform : null;
    }

    static void Run(int step, float t)
    {
        switch (step)
        {
            case 0 when t > 10f:
            {
                var field = Object.FindFirstObjectByType<FieldArea>();
                Vector3 at = field != null ? field.GridToWorld(1, 1) : Player().position;
                var transition = SceneTransitionManager.Instance;
                if (transition != null && transition.IsInsideInterior)
                    Log("keluar rumah: " + transition.FastTravelToWorld(at, Quaternion.identity));
                Log("ladang " + (field != null ? field.name : "-") + " @ " + at);
                Next(step);
                break;
            }
            case 1 when t > 18f:
            {
                var field = Object.FindFirstObjectByType<FieldArea>();
                Transform player = Player();
                if (player == null) { Finish("player tidak ada"); return; }
                if (field != null)
                {
                    Vector3 p = field.GridToWorld(1, 1);
                    var body = player.GetComponent<Rigidbody>();
                    if (body != null) body.position = p; player.position = p;
                }
                Next(step);
                break;
            }
            // Hoe: overhead swing arc plus soil impact in front.
            case 2 when t > 20f: Fire(p => { p.rotation = Quaternion.LookRotation(Vector3.right); Vector3 f = p.forward;
                    FarmActionEffects.SwingArc(p.position + Vector3.up * .75f + f * .2f, f, true);
                    FarmActionEffects.Burst(FarmEffect.Hoe, p.position + f * .9f, radius: .28f, sound: false); }); Next(step); break;
            case 3 when Since(.07f): Shot("1_cangkul_awal"); Next(step); break;
            case 4 when Since(.22f): Shot("2_cangkul_tanah"); Next(step); break;
            // Watering, planting, fertilizer and harvest next to each other.
            case 5 when t > 23f: Fire(p => { Vector3 f = p.forward, r = p.right;
                    FarmActionEffects.Burst(FarmEffect.Water, p.position + f * .9f - r * .8f, radius: .25f, sound: false);
                    FarmActionEffects.Burst(FarmEffect.Plant, p.position + f * .9f, radius: .2f, sound: false);
                    FarmActionEffects.Burst(FarmEffect.Fertilize, p.position + f * .9f + r * .8f, radius: .25f, sound: false);
                    FarmActionEffects.Burst(FarmEffect.Harvest, p.position + f * 1.8f + Vector3.up * .3f, sound: false); }); Next(step); break;
            case 6 when Since(.18f): Shot("3_siram_tanam_pupuk_panen"); Next(step); break;
            // Axe: sideways arc at trunk height.
            case 7 when t > 25f: Fire(p => { Vector3 f = p.forward;
                    FarmActionEffects.SwingArc(p.position + Vector3.up * 1f, f, false, 1.6f);
                    FarmActionEffects.Burst(FarmEffect.Axe, p.position + f * .9f + Vector3.up, -f, .3f, 3, false); }); Next(step); break;
            case 8 when Since(.08f): Shot("4_kapak"); Next(step); break;
            // Running steps on bare ground: a short trail of puffs behind the player.
            case 9 when t > 27f: Fire(p => { Vector3 f = p.forward, r = p.right;
                    Log("tanah di kaki: " + FootstepDust.GroundAt(p.position, out _));
                    for (int i = 0; i < 4; i++)
                        FarmActionEffects.Footstep(p.position - f * (i * .8f) + r * (i % 2 == 0 ? .08f : -.08f), f,
                            new Color(.6f, .48f, .33f, .26f), new Color(.45f, .33f, .2f), true); }); Next(step); break;
            case 10 when Since(.12f): Shot("5_lari_debu"); Next(step); break;
            case 11 when t > 29f: Fire(p => { p.rotation = Quaternion.LookRotation(Vector3.forward); Vector3 f = p.forward;
                    FarmActionEffects.SwingArc(p.position + Vector3.up * .75f + f * .2f, f, true);
                    FarmActionEffects.Burst(FarmEffect.Hoe, p.position + f * .9f, radius: .28f, sound: false); }); Next(step); break;
            case 12 when Since(.1f): Shot("6_cangkul_membelakangi"); Next(step); break;
            case 13 when t > 31f: Finish("selesai"); break;
        }
    }

    // The game camera, brought close: looking north and down like in play, the follow script paused for the test.
    static void PlaceCamera(Transform p)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        if (cam.TryGetComponent(out TopDownCameraFollow follow)) follow.enabled = false;
        Vector3 focus = p.position + Vector3.up * .6f;
        cam.transform.position = focus + new Vector3(0f, 4.6f, -3.9f);
        cam.transform.LookAt(focus);
        cam.fieldOfView = 40f;
    }

    static bool Since(float s) => Time.time - fired >= s;

    static void Fire(System.Action<Transform> emit)
    {
        Transform p = Player();
        if (p == null) { Log("player tidak ada"); return; }
        PlaceCamera(p);
        emit(p);
        fired = Time.time;
    }

    // Renders the game camera into a texture, so the photo matches what the player sees.
    static void Shot(string name)
    {
        Transform p = Player();
        if (p == null) { Log(name + ": player tidak ada"); return; }
        Camera cam = Camera.main;
        if (cam == null) { Log(name + ": kamera tidak ada"); return; }
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, $"cekefek_{name}.png"), tex.EncodeToPNG());
        Object.Destroy(rt);
        Object.Destroy(tex);
        Log($"{name}: partikel {(FarmActionEffects.Active != null ? FarmActionEffects.Active.LiveParticles : 0)}");
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekefek.txt"), line + "\n");

    static void Finish(string line)
    {
        Log(line);
        Log("DONE");
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }
}
