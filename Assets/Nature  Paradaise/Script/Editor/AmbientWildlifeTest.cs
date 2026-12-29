using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Species = AmbientWildlife.Species;

// "request-ceksatwa" in Temp/WaterPreview: enters Play mode in the world map, goes to the swamp bank, puts one of each
// peaceful wild animal around it (held calm) and photographs each from close by; then lets them react: a deer must
// run from the player and the python must strike. Also logs what spawned by itself. Writes ceksatwa.txt and
// ceksatwa_*.png, then leaves Play.
[InitializeOnLoad]
internal static class AmbientWildlifeTest
{
    const string Key = "AmbientWildlifeTest.Start";
    const string StepKey = "AmbientWildlifeTest.Step";
    const string SceneKey = "AmbientWildlifeTest.Scene";
    const string MapScene = "Assets/Nature  Paradaise/Map/Scenes/World/Map.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static Vector3 bank, water, deerStart;
    static float hpBefore;

    static AmbientWildlifeTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-ceksatwa");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "ceksatwa.txt"), "");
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

    static readonly Species[] Order =
        { Species.Deer, Species.Tapir, Species.MonitorLizard, Species.Python, Species.Heron, Species.Otter, Species.Turtle };

    static void Run(int step, float t)
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var status = Object.FindFirstObjectByType<PlayerStatusSystem>();
        Vector3 dir = water - bank; dir.y = 0f;
        if (dir.sqrMagnitude > .001f) dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        switch (step)
        {
            case 0 when t > 10f:
            {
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
                Log("muncul sendiri di sekitar rawa: " + AmbientWildlife.DebugReport());
                AmbientWildlife.DebugCalm = true;
                float face = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg;
                Spawn(Species.Deer, bank - dir * 9f + side * 4f, face, null);
                Spawn(Species.Tapir, bank - dir * 9f - side * 5f, face, null);
                Spawn(Species.MonitorLizard, bank - dir * 1f - side * 1.5f, face, water - side * 1.5f);
                Spawn(Species.Python, bank - dir * 1.5f + side * 4f, face, water + side * 4f);
                Spawn(Species.Heron, Shallow(bank, dir, side), face, null);
                Spawn(Species.Otter, bank + dir * 9f, face, null);
                Spawn(Species.Turtle, bank - dir * .8f + side * 8f, face, water + side * 8f);
                Next(step);
                break;
            }
            case int s when s >= 2 && s < 2 + Order.Length && t > 20f + (s - 2):
                Shot(Order[s - 2]);
                Next(step);
                break;
            case 9 when t > 28f:
            {
                AmbientWildlife.DebugCalm = false;
                Transform deer = AmbientWildlife.DebugFind(Species.Deer, bank);
                deerStart = deer.position;
                Teleport(deer.position + side * 3f, deer.position);
                Next(step);
                break;
            }
            case 10 when t > 31f:
            {
                Transform deer = AmbientWildlife.DebugFind(Species.Deer, deerStart);
                Log($"rusa lari {Flat(deer.position - deerStart):0.0} m dalam 3 detik");
                Transform python = AmbientWildlife.DebugFind(Species.Python, bank);
                hpBefore = status != null ? status.Health : -1f;
                // Stand right in front of the coiled python.
                Teleport(python.position - dir * 1.6f, python.position);
                Next(step);
                break;
            }
            case 11 when t > 31.9f:
                ShotWide("ular_waspada", AmbientWildlife.DebugFind(Species.Python, bank));
                Next(step);
                break;
            case 12 when t > 34f:
                Log($"HP pemain {hpBefore:0} -> {(status != null ? status.Health : -1f):0} (ular sanca)");
                Log("akhir: " + AmbientWildlife.DebugReport());
                Finish("selesai");
                break;
        }
    }

    static void Spawn(Species species, Vector3 at, float facing, Vector3? waterSide) =>
        Log($"{species} dibuat: {AmbientWildlife.DebugSpawn(species, at, facing, waterSide)}");

    // Shallow water (heron depth) out from the bank, or the water point when there is none.
    static Vector3 Shallow(Vector3 from, Vector3 dir, Vector3 side)
    {
        for (float s = -6f; s <= 6f; s += 2f)
            for (float d = .5f; d < 6f; d += .5f)
            {
                Vector3 p = from + side * s + dir * d;
                if (!FishingWaterSurface.TrySample(p, out float surface, out _)) continue;
                float depth = surface - FishingWaterSurface.GroundHeight(p);
                if (depth > .06f && depth < .45f) return p;
            }
        return from + dir * 1.5f;
    }

    // Renders one animal from its side and a little above with a temporary camera.
    static void Shot(Species species)
    {
        Transform root = AmbientWildlife.DebugFind(species, bank);
        if (root == null) { Log($"{species}: tidak ada"); return; }
        Bounds b = BoundsOf(root);
        Vector3 target = b.center;
        float distance = Mathf.Max(1.2f, b.extents.magnitude * 2.6f);
        Vector3 from = target + (root.right * .85f + root.forward * .35f + Vector3.up * (species == Species.MonitorLizard || species == Species.Turtle ? 1.1f : .4f)).normalized * distance;
        Render($"{species}", from, target);
        Log($"{species}: ok @ {root.position}, ukuran {b.size}");
    }

    static void ShotWide(string name, Transform root)
    {
        if (root == null) { Log(name + ": tidak ada"); return; }
        Vector3 target = root.position + Vector3.up * .6f;
        Render(name, target + (root.right * .9f + Vector3.up * .5f).normalized * 5f, target);
    }

    static Bounds BoundsOf(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        Bounds b = new(root.position, Vector3.one * .3f);
        bool first = true;
        foreach (Renderer r in renderers)
        {
            if (r is MeshRenderer && r.GetComponent<TMPro.TextMeshPro>() != null) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Render(string name, Vector3 from, Vector3 target)
    {
        var go = new GameObject("Wildlife Test Camera");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 35f;
        cam.nearClipPlane = .05f;
        go.transform.position = from;
        go.transform.LookAt(target);
        var rt = new RenderTexture(960, 640, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Folder, $"ceksatwa_{name}.png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        Object.Destroy(go);
        Object.Destroy(rt);
        Object.Destroy(tex);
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
                    Vector3 land = p - Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 10f;
                    if (!FishingWaterSurface.TrySample(q, out float s, out FishingWaterType type) || type == FishingWaterType.Ocean) continue;
                    if (!FishingWaterSurface.TrySample(far, out _, out _) || FishingWaterSurface.TrySample(land, out _, out _)) continue;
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

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    static void Finish(string note)
    {
        AmbientWildlife.DebugCalm = false;
        Log(note + "\nDONE");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "ceksatwa.txt"), line + "\n");
}
