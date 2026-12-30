using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-cekkapak" in Temp/WaterPreview: plays, stands the player at a standing tree and swings the axe once, then
// fells it to a stump and swings at the stump. Films each swing from the side and the front with a temporary camera.
// Writes cekkapak.png (rows: tree side, tree front, stump side, stump front; 12 frames each), cekkapak_game.png
// (game camera at the stump impact) and cekkapak.txt.
[InitializeOnLoad]
internal static class AxeCaptureTest
{
    const string Key = "AxeCaptureTest.Start", HomeKey = "AxeCaptureTest.Home";
    const int Frames = 12, Size = 256, Rows = 4;
    const float FrameStep = .085f;
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int phase, frame, row;
    static double next;
    static Texture2D sheet;
    static Camera cam;
    static RenderTexture rt;
    static WorldTree tree;

    static AxeCaptureTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekkapak");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekkapak.txt"), "");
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
            case 0 when t > 7:
            {
                tree = Object.FindObjectsByType<WorldTree>(FindObjectsSortMode.None)
                    .Where(w => w.isActiveAndEnabled && w.IsAvailable && !w.IsStump && w.GrownEnoughToChop)
                    .OrderBy(w => (w.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (tree == null) { Finish("tidak ada pohon"); return; }
                StandAt(player, tree);
                player.GetComponent<PlayerToolHotbar>().ToggleTool(PlayerToolType.Axe);
                Log($"pohon {tree.name} @ {tree.transform.position}");
                cam = new GameObject("AxeCaptureCam").AddComponent<Camera>();
                cam.fieldOfView = 42f;
                cam.nearClipPlane = .05f;
                rt = new RenderTexture(Size, Size, 24);
                cam.targetTexture = rt;
                cam.enabled = false;
                sheet = new Texture2D(Size * Frames, Size * Rows, TextureFormat.RGB24, false);
                row = 0;
                phase = 1;
                next = t + 1.5;
                break;
            }
            case 1 when t > next:
                Swing(player);
                frame = 0;
                phase = 2;
                next = t + .03;
                break;
            case 2 when t > next:
                Shoot(player);
                if (frame == 6 && row == 2) ScreenCapture.CaptureScreenshot(Path.Combine(Folder, "cekkapak_game.png"));
                if (++frame < Frames) { next = t + FrameStep; break; }
                if (row == 0)
                {
                    // Fell the tree to a stump for the second swing.
                    int hits = 0;
                    while (hits < 40 && !tree.IsStump)
                    {
                        if (tree.IsTransitioning || !tree.Chop(5)) break;
                        hits++;
                    }
                    Log($"tebang sampai tunggul: {hits} pukulan, tunggul {tree.IsStump}, transisi {tree.IsTransitioning}");
                    row = 2;
                    phase = 3;
                    next = t + 1;
                    break;
                }
                sheet.Apply();
                File.WriteAllBytes(Path.Combine(Folder, "cekkapak.png"), sheet.EncodeToPNG());
                Finish("selesai");
                break;
            case 3 when t > next:
                if (tree.IsTransitioning && t < next + 8) break;
                Log($"tunggul siap: {tree.IsStump}");
                StandAt(player, tree);
                phase = 1;
                next = t + 1.2;
                break;
        }
    }

    static void StandAt(PlayerController player, WorldTree target)
    {
        var shape = target.GetComponent<Collider>();
        Vector3 at = target.transform.position;
        Vector3 away = player.transform.position - at; away.y = 0f;
        away = away.sqrMagnitude > .01f ? away.normalized : Vector3.back;
        float radius = shape != null ? Mathf.Max(shape.bounds.extents.x, shape.bounds.extents.z) : .3f;
        Vector3 stand = at + away * (radius + .75f);
        if (Physics.Raycast(stand + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)) stand = hit.point;
        var body = player.GetComponent<CharacterController>();
        if (body != null) body.enabled = false;
        player.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(-away));
        if (body != null) body.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null) follow.SetTarget(player.transform, true);
    }

    static void Swing(PlayerController player)
    {
        typeof(PlayerGatheringTool).GetMethod("AxeReached", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(player.GetComponent<PlayerGatheringTool>(), new object[] { tree });
        Log($"ayun ke {(tree.IsStump ? "tunggul" : "pohon")}");
    }

    static void Shoot(PlayerController player)
    {
        Transform p = player.transform;
        Vector3 chest = p.position + p.forward * .35f + Vector3.up * .75f;
        Grab(chest + p.right * 2.4f + Vector3.up * .3f, chest, row);
        Grab(chest - p.forward * 2.6f + p.right * .9f + Vector3.up * 1.1f, chest, row + 1);
    }

    static void Grab(Vector3 from, Vector3 look, int r)
    {
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        sheet.SetPixels(frame * Size, (Rows - 1 - r) * Size, Size, Size, tex.GetPixels());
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

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekkapak.txt"), line + "\n");
}
