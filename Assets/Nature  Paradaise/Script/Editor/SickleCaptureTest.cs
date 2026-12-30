using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-ceksabit" in Temp/WaterPreview: plays, stands the player next to sickle-able grass, swings the sickle and
// films the swing from the side and from the front with a temporary camera. Writes ceksabit.png (two rows of 12
// frames: side view, front view), ceksabit_game.png (the normal game camera mid-swing) and ceksabit.txt.
[InitializeOnLoad]
internal static class SickleCaptureTest
{
    const string Key = "SickleCaptureTest.Start", HomeKey = "SickleCaptureTest.Home";
    const int Frames = 12, Size = 256;
    const float FrameStep = .11f;
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int phase, frame;
    static double next;
    static Texture2D sheet;
    static Camera cam;
    static WorldGatherable grass;
    static RenderTexture rt;

    static SickleCaptureTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-ceksabit");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "ceksabit.txt"), "");
                // The home spawn would carry the player indoors; switch it off for this run only.
                SessionState.SetBool(HomeKey, DevHomeSpawn.Enabled);
                SessionState.SetBool(HomeKey + ".Wild", DevWildSpawn.Enabled);
                DevHomeSpawn.Enabled = false;
                DevWildSpawn.Enabled = false;
                SessionState.SetFloat(Key, 0f);
                phase = 0;
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DevHomeSpawn.Enabled = SessionState.GetBool(HomeKey, true);
                DevWildSpawn.Enabled = SessionState.GetBool(HomeKey + ".Wild", true);
                SessionState.EraseFloat(Key);
            }
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); phase = 0; return; }
        double t = EditorApplication.timeSinceStartup - start;
        try { Run(t); }
        catch (System.Exception e) { Finish("ERROR " + e); }
    }

    static void Run(double t)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        switch (phase)
        {
            case 0 when t > 6:
            {
                grass = WorldGatherable.Active.Where(g => g != null && g.isActiveAndEnabled && g.CanSickle)
                    .OrderBy(g => (g.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (grass == null) { Finish("tidak ada rumput yang bisa disabit"); return; }
                Vector3 at = grass.transform.position;
                Vector3 away = player.transform.position - at; away.y = 0f;
                away = away.sqrMagnitude > .01f ? away.normalized : Vector3.back;
                Vector3 stand = at + away * .55f;
                if (Physics.Raycast(stand + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)) stand = hit.point;
                var body = player.GetComponent<CharacterController>();
                if (body != null) body.enabled = false;
                player.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(-away));
                if (body != null) body.enabled = true;
                var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
                if (follow != null) follow.SetTarget(player.transform, true);
                player.GetComponent<PlayerToolHotbar>().ToggleTool(PlayerToolType.Sickle);
                Log($"rumput {grass.name} @ {at}, player @ {stand}");
                phase = 1;
                next = t + 1.5;
                break;
            }
            case 1 when t > next:
            {
                cam = new GameObject("SickleCaptureCam").AddComponent<Camera>();
                cam.fieldOfView = 38f;
                cam.nearClipPlane = .05f;
                rt = new RenderTexture(Size, Size, 24);
                cam.targetTexture = rt;
                cam.enabled = false;
                sheet = new Texture2D(Size * Frames, Size * 2, TextureFormat.RGB24, false);
                player.FaceTowardsInteraction(grass.transform.position);
                typeof(PlayerGatheringTool).GetMethod("StartSickleSweep", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                    .Invoke(player.GetComponent<PlayerGatheringTool>(), new object[] { new SickleCutTarget(grass, grass.transform.position, 0f) });
                frame = 0;
                next = t + 4;
                phase = 2;
                break;
            }
            case 2:
            {
                // Wait for the walk-up to finish and the swing to begin.
                var sweep = player.GetComponent<SickleSweepAction>();
                if (sweep != null && sweep.IsActive) { phase = 3; next = t; Log($"ayunan mulai t={t:0.00}"); }
                else if (t > next) Finish("ayunan sabit tidak mulai");
                break;
            }
            case 3 when t > next:
            {
                var sweep = player.GetComponent<SickleSweepAction>();
                Transform p = player.transform;
                Vector3 chest = p.position + Vector3.up * .8f;
                Shoot(chest + p.right * 2.1f + p.forward * .5f + Vector3.up * .35f, chest, 0);
                Shoot(chest + p.forward * 2.3f - p.right * .3f + Vector3.up * .55f, chest, 1);
                Log($"frame {frame} t={t:0.00} sweep {(sweep != null && sweep.IsActive ? sweep.Elapsed.ToString("0.00") : "-")}");
                if (frame == 5) ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "ceksabit_game.png"));
                frame++;
                next = t + FrameStep;
                if (frame >= Frames)
                {
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(Folder, "ceksabit.png"), sheet.EncodeToPNG());
                    Finish("selesai");
                }
                break;
            }
        }
    }

    static void Shoot(Vector3 from, Vector3 look, int row)
    {
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        sheet.SetPixels(frame * Size, (1 - row) * Size, Size, Size, tex.GetPixels());
        Object.Destroy(tex);
    }

    static void Finish(string note)
    {
        Log(note + "\nDONE");
        if (cam != null) Object.Destroy(cam.gameObject);
        if (rt != null) rt.Release();
        SessionState.SetFloat(Key, 1f);
        phase = 99;
        EditorApplication.ExitPlaymode();
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "ceksabit.txt"), line + "\n");
}
