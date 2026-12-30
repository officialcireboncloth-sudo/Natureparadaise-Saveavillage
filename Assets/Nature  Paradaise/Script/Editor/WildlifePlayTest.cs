using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-cekhewan" in Temp/WaterPreview: enters Play mode, counts the crocodiles around the lake and the swamp
// (hidden in the water and basking on the bank), then rides a horse to the swamp edge and lets a crocodile strike:
// the horse's love must drop and the player's HP must stay. Writes cekhewan.txt and cekhewan_*.png, then leaves Play.
[InitializeOnLoad]
internal static class WildlifePlayTest
{
    const string Key = "WildlifePlayTest.Start";
    const string StepKey = "WildlifePlayTest.Step";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static Vector3 swampBank, swampWater;
    static float hpBefore;
    static int loveBefore;

    static WildlifePlayTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-cekhewan");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekhewan.txt"), "");
                SessionState.SetFloat(Key, 0f);
                SessionState.SetInt(StepKey, 0);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
                SessionState.EraseFloat(Key);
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

    static PersonalAnimal Horse() =>
        PersonalAnimal.Active.FirstOrDefault(a => a != null && a.Species == CompanionSpecies.Horse && a.IsTamed);

    static void Run(int step, float t)
    {
        var status = Object.FindFirstObjectByType<PlayerStatusSystem>();
        var player = Object.FindFirstObjectByType<PlayerController>();
        switch (step)
        {
            case 0 when t > 10f:
                Log($"danau @ {player.transform.position}: {HostileWildlife.DebugCrocodiles()}");
                Shot("1_danau");
                var areas = WetlandDecor.SwampAreas();
                if (areas.Count == 0) { Finish("rawa tidak ditemukan"); return; }
                Bounds swamp = areas[0];
                swamp.Expand(new Vector3(-24f, 0f, -24f));
                if (!FindBank(swamp, out swampBank, out swampWater)) { Finish("tepi rawa tidak ditemukan"); return; }
                Teleport(swampBank, swampWater);
                Next(step);
                break;
            case 1 when t > 15f:
                Log($"rawa @ {swampBank}: {HostileWildlife.DebugCrocodiles()}");
                Shot("2_rawa");
                Next(step);
                break;
            case 2 when t > 15.5f:
            {
                // Walk 40 m along the swamp to show more of it (and other crocodiles).
                Vector3 side = Vector3.Cross(Vector3.up, (swampWater - swampBank).normalized);
                Vector3 p = swampBank + side * 40f;
                Teleport(p, p + (swampWater - swampBank));
                Next(step);
                break;
            }
            case 3 when t > 19f:
                Log($"rawa +40 m: {HostileWildlife.DebugCrocodiles()}");
                Shot("3_rawa_lain");
                PersonalAnimal tame = Horse();
                if (tame == null) { Finish("tidak ada kuda jinak untuk diuji"); return; }
                Teleport(tame.transform.position + tame.transform.right * 1.6f, tame.transform.position);
                Next(step);
                break;
            case 4 when t > 20f:
                Log($"naik kuda {Horse().DisplayName}: {Horse().TryMount(player)}");
                Next(step);
                break;
            case 5 when t > 25f:
            {
                PersonalAnimal horse = Horse();
                if (!horse.IsMounted) { Finish("gagal naik kuda"); return; }
                Vector3 face = swampWater - swampBank; face.y = 0f;
                horse.transform.SetPositionAndRotation(swampBank, Quaternion.LookRotation(face));
                hpBefore = status != null ? status.Health : -1f;
                loveBefore = horse.HeartPoints;
                Next(step);
                break;
            }
            case 6 when t > 26f:
            {
                Vector3 dir = swampWater - swampBank; dir.y = 0f; dir.Normalize();
                Vector3 croc = swampBank + dir * 3.8f;
                Log($"buaya muncul dekat kuda: {HostileWildlife.DebugSpawn(false, croc, Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg)}");
                Next(step);
                break;
            }
            case 7 when t > 26.8f:
                Shot("4_kuda_tanda");
                Next(step);
                break;
            case 8 when t > 27.65f:
                Shot("5_kuda_diterkam");
                Next(step);
                break;
            case 9 when t > 29.5f:
            {
                PersonalAnimal horse = Horse();
                Log($"kasih sayang kuda {loveBefore} -> {horse.HeartPoints}; HP player {hpBefore} -> {(status != null ? status.Health : -1f)}");
                horse.AddHeart(loveBefore - horse.HeartPoints);
                horse.Dismount();
                Next(step);
                break;
            }
            case 10 when t > 33f:
                Finish("selesai");
                break;
        }
    }

    // A dry spot right at the edge of fresh water inside the area, nearest its centre, with deep water next to it.
    internal static bool FindBank(Bounds area, out Vector3 bank, out Vector3 water)
    {
        bank = water = default;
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
                    if (!FishingWaterSurface.TrySample(q, out float s, out FishingWaterType type) || type == FishingWaterType.Ocean) continue;
                    if (s - FishingWaterSurface.GroundHeight(q) < .6f || g - s > .8f) continue;
                    float d = new Vector2(p.x - area.center.x, p.z - area.center.z).sqrMagnitude;
                    if (d < best) { best = d; bank = new Vector3(p.x, g, p.z); water = new Vector3(q.x, s, q.z); }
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

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"cekhewan_{name}.png"));
        Log($"{name} @ {Time.time:0.0}");
    }

    static void Finish(string note)
    {
        Log(note + "\nDONE");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekhewan.txt"), line + "\n");
}
