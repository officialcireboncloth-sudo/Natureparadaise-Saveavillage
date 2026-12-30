using System.IO;
using UnityEditor;
using UnityEngine;

// "request-cekjejak" in Temp/WaterPreview: plays, walks the player across beach sand, then switches to winter (test
// season) and walks on snow. Writes jejak_pasir(_dekat).png, jejak_salju(_dekat).png and cekjejak.txt.
[InitializeOnLoad]
internal static class FootprintTest
{
    const string Key = "FootprintTest.Start", HomeKey = "FootprintTest.Home";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int phase;
    static double next;
    static Vector3 dir;

    static FootprintTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekjejak");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekjejak.txt"), "");
                SessionState.SetBool(HomeKey, DevHomeSpawn.Enabled);
                SessionState.SetBool(HomeKey + ".Wild", DevWildSpawn.Enabled);
                DevHomeSpawn.Enabled = false;
                DevWildSpawn.Enabled = false;
                SessionState.SetFloat(Key, 0f);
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
        try { Run(EditorApplication.timeSinceStartup - start); }
        catch (System.Exception e) { Finish("ERROR " + e); }
    }

    static void Run(double t)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var trail = player != null ? player.GetComponent<FootprintTrail>() : null;
        switch (phase)
        {
            case 0 when t > 6:
                if (!FindStrip(player.transform.position, FootprintTrail.Surface.Sand, out Vector3 at, out dir)) { Finish("tidak ada pasir"); return; }
                Log($"pasir di {at}");
                Place(player, at);
                phase = 1; next = t + 1;
                break;
            case 1 when t > next:
                Walk(player);
                if (t > next + 3.2) { Log($"pasir: {trail.LivePrints} jejak, permukaan {trail.LastSurface}"); Shots(player, "pasir"); phase = 2; next = t + .5; }
                break;
            case 2 when t > next:
                SeasonVisualController.Instance.SetTestSeason(CropSeason.Winter);
                phase = 3; next = t + 2.5;
                break;
            case 3 when t > next:
                Log($"musim {SeasonVisualController.CurrentSeason}, salju {SeasonVisualController.CurrentProfile?.snowAmount}");
                if (!FindStrip(player.transform.position, FootprintTrail.Surface.Snow, out Vector3 snowAt, out dir, 15f)) { Finish("tidak ada tanah bersalju"); return; }
                Place(player, snowAt);
                phase = 4; next = t + 1;
                break;
            case 4 when t > next:
                Walk(player);
                if (t > next + 3.2) { Log($"salju: {trail.LivePrints} jejak, permukaan {trail.LastSurface}"); Shots(player, "salju"); phase = 5; next = t + 1; }
                break;
            case 5 when t > next:
                Finish("selesai");
                break;
        }
    }

    // A point with 8 m of the wanted surface ahead of it.
    static bool FindStrip(Vector3 around, FootprintTrail.Surface want, out Vector3 at, out Vector3 heading, float minDistance = 0f)
    {
        at = default; heading = Vector3.forward;
        for (float r = minDistance; r < 600f; r += 6f)
        for (int a = 0; a < 36; a++)
        {
            float ang = a * 10f * Mathf.Deg2Rad;
            Vector3 p = around + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
            if (!Ground(p, out p) || FootprintTrail.SurfaceAt(p, out _) != want) continue;
            for (int d = 0; d < 8; d++)
            {
                Vector3 h = Quaternion.Euler(0f, d * 45f, 0f) * Vector3.forward;
                bool ok = true;
                for (float s = 2f; s <= 8f && ok; s += 2f)
                    ok = Ground(p + h * s, out Vector3 q) && Mathf.Abs(q.y - p.y) < 1f && FootprintTrail.SurfaceAt(q, out _) == want;
                if (ok) { at = p; heading = h; return true; }
            }
        }
        return false;
    }

    static bool Ground(Vector3 p, out Vector3 hitPoint)
    {
        hitPoint = p;
        if (!Physics.Raycast(p + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore)) return false;
        hitPoint = hit.point;
        return hit.collider is TerrainCollider;
    }

    static void Place(PlayerController player, Vector3 at)
    {
        var body = player.GetComponent<CharacterController>();
        if (body != null) body.enabled = false;
        player.transform.SetPositionAndRotation(at + Vector3.up * .05f, Quaternion.LookRotation(dir));
        if (body != null) body.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null) follow.SetTarget(player.transform, true);
    }

    static void Walk(PlayerController player)
    {
        player.transform.rotation = Quaternion.LookRotation(dir);
        player.GetComponent<CharacterController>().Move((dir * 2.2f + Vector3.down * 2f) * Time.deltaTime);
    }

    static void Shots(PlayerController player, string tag)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"jejak_{tag}.png"));
        var cam = new GameObject("FootprintTestCam").AddComponent<Camera>();
        var rt = new RenderTexture(768, 512, 24);
        cam.targetTexture = rt;
        cam.fieldOfView = 45f;
        Vector3 look = player.transform.position - dir * 1.6f;
        Vector3 from = look - dir * 2f + Vector3.Cross(Vector3.up, dir) * 1.2f + Vector3.up * 1.9f;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(768, 512, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 768, 512), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, $"jejak_{tag}_dekat.png"), tex.EncodeToPNG());
        Object.Destroy(tex);
        Object.Destroy(cam.gameObject);
        rt.Release();
    }

    static void Finish(string note)
    {
        Log(note + "\nDONE");
        if (SeasonVisualController.Instance != null) SeasonVisualController.Instance.FollowCalendar();
        SessionState.SetFloat(Key, 1f);
        phase = 99;
        EditorApplication.ExitPlaymode();
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekjejak.txt"), line + "\n");
}
