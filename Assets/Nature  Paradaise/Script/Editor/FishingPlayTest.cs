using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// "request-ujimancing" in Temp/WaterPreview: enters Play mode, stands at Dermaga Pelabuhan (A-S01) and runs one
// fishing round by script (cast, fish approaching, bite, tarik-ulur, catch over the head), saving a screenshot of
// each phase as ujimancing_N_*.png. Leaves Play mode when done.
[InitializeOnLoad]
internal static class FishingPlayTest
{
    const string Key = "FishingPlayTest.Start";
    const string StepKey = "FishingPlayTest.Step";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static Vector3 Stand = new(567f, 17f, 162f);
    static readonly Vector3 Water = new(588f, 16.5f, 162f);

    static FishingPlayTest() => EditorApplication.update += Update;

    static void Update()
    {
        string request = Path.Combine(Folder, "request-ujimancing");
        string lineup = Path.Combine(Folder, "request-barisikan");
        if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(lineup))
        {
            bool junkOnly = File.ReadAllText(lineup).Contains("sampah");
            File.Delete(lineup);
            Lineup(junkOnly);
        }
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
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
        var fishing = Object.FindFirstObjectByType<FishingSystem>();
        if (fishing == null) { if (t > 40f) Finish("tidak ada FishingSystem"); return; }

        switch (step)
        {
            case 0 when t > 6f:
                Setup(fishing);
                Next(step);
                break;
            case 1 when t > 11f:
                Shot("1_kawanan");
                File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), $"titik ikan {FishSchools.SpotCount}, ikan aktif {FishSchools.ActiveFishCount}\n");
                Probe("Fish Schools");
                Next(step);
                break;
            case 2 when t > 12f:
                Cast(fishing);
                Next(step);
                break;
            case 3 when fishing.State == FishingState.WaitingForBite:
                Set(fishing, "stateTimer", 2.6f);
                Mark(t);
                Next(step);
                break;
            case 4 when t > Marked() + 1.7f:
                Shot("2_ikan_mendekat");
                Probe("Fish Shadow");
                Next(step);
                break;
            case 5 when fishing.State == FishingState.Bite:
                Mark(t);
                Next(step);
                break;
            case 6 when t > Marked() + 0.3f:
                Shot("3_sambar");
                Call(fishing, "BeginMinigame");
                Set(fishing, "reelStarted", true);
                Set(fishing, "waitingForHookRelease", false);
                Set(fishing, "reelPracticeRemaining", 0f);
                Set(fishing, "catchProgress", 0.5f);
                Set(fishing, "phaseTimer", 6f);
                Set(fishing, "struggling", true);
                Mark(t);
                Next(step);
                break;
            case 7 when t > Marked() + 1.2f:
                // The fish runs to one side and nobody holds against it. (A screenshot is taken at the end of the
                // frame, so every change after a shot waits for the next step.)
                Set(fishing, "lineStress", 0.62f);
                Set(fishing, "catchProgress", 0.45f);
                Shot("4_ikan_lari");
                Log($"lari: tali {fishing.LineMeters:0.0} m, tenaga {fishing.FishStamina:0.00}, lawan {fishing.Countering}");
                Probe("Fish Shadow");
                Mark(t);
                Next(step);
                break;
            case 8 when t > Marked() + 0.1f:
                Set(fishing, "CounterOverride", true);
                Mark(t);
                Next(step);
                break;
            case 9 when t > Marked() + 1.3f:
                Shot("5_lawan_arah");
                Log($"lawan: tali {fishing.LineMeters:0.0} m, tenaga {fishing.FishStamina:0.00}, lawan {fishing.Countering}");
                Mark(t);
                Next(step);
                break;
            case 10 when t > Marked() + 0.1f:
                // Now a leap.
                Set(fishing, "CounterOverride", false);
                SetEnum(fishing, "fightPhase", 2);
                Set(fishing, "struggling", true);
                Set(fishing, "jumpDuration", 3f);
                Set(fishing, "phaseTimer", 3f);
                Mark(t);
                Next(step);
                break;
            case 11 when t > Marked() + 1.2f:
                Shot("6_ikan_melompat_tarung");
                Probe("Catch");
                Mark(t);
                Next(step);
                break;
            case 12 when t > Marked() + 0.1f:
                Set(fishing, "struggling", false);
                Set(fishing, "lineStress", 0.2f);
                Set(fishing, "catchProgress", 0.9f);
                Set(fishing, "phaseTimer", 6f);
                Mark(t);
                Next(step);
                break;
            case 13 when t > Marked() + 1f:
                Shot("7_ikan_dekat");
                Mark(t);
                Next(step);
                break;
            case 14 when t > Marked() + 0.1f:
                Call(fishing, "CompleteCatch");
                Mark(t);
                Next(step);
                break;
            case 15 when t > Marked() + 1.1f:
                Shot("8_joran_diputar");
                Next(step);
                break;
            case 16 when t > Marked() + 2.2f:
                Shot("9_pamer_hasil");
                Probe("Catch");
                Next(step);
                break;
            case 17 when t > Marked() + 3.2f:
                Finish($"selesai, state {fishing.State}");
                break;
        }
        if (t > 70f) Finish($"waktu habis di langkah {step}, state {fishing.State}");
    }

    static void Setup(FishingSystem fishing)
    {
        var weather = Object.FindFirstObjectByType<WeatherSystem>();
        if (weather != null) weather.SetDebugWeather(WeatherType.Sunny);
        TimeManager.Instance?.SetClockSameDay(17, 0);
        // Stand at the sea end of the pier (highest non-terrain deck along z = 162), facing the A-S01 school.
        var log = new System.Text.StringBuilder();
        for (float x = 556f; x <= 600f; x += 1f)
        {
            if (!Physics.Raycast(new Vector3(x, 40f, 162f), Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore)) continue;
            bool deck = hit.collider is not TerrainCollider && hit.point.y > 17.2f;
            log.Append($"x{x:0}:{hit.point.y:0.0}{(deck ? "D" : "")} ");
            if (deck) Stand = hit.point + Vector3.up * 0.05f;
        }
        Stand -= new Vector3(0.6f, 0f, 0f);
        File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), $"dek: {log}\nberdiri {Stand}\n");
        var player = fishing.GetComponent<PlayerController>();
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = Stand;
        if (controller != null) controller.enabled = true;
        player.FaceTowardsInteraction(Water);
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        fishing.GetComponent<PlayerToolHotbar>()?.SelectTool(PlayerToolType.FishingRod);
    }

    static void Cast(FishingSystem fishing)
    {
        fishing.GetComponent<PlayerController>().FaceTowardsInteraction(Water);
        typeof(FishingSystem).GetProperty("CastPower").GetSetMethod(true).Invoke(fishing, new object[] { 0.7f });
        Call(fishing, "TryCast");
        var mackerel = Resources.Load<FishDefinitionSO>("Fishing/Mackerel");
        Set(fishing, "activeFish", mackerel);
        Set(fishing, "activeJunk", null);
        File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), $"cast -> state {fishing.State}, pemain {fishing.transform.position}, kawanan jarak {FishSchools.DistanceToSchool(fishing.transform.position):0.0}\n");
    }

    // Diagnostics: what the fish visuals really are (position, size, shader, visibility, camera distance).
    static void Probe(string what)
    {
        var log = new System.Text.StringBuilder();
        var cam = Camera.main;
        int n = 0;
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            string path = r.transform.root.name + "/" + r.name;
            bool underVisual = false;
            for (Transform t = r.transform; t != null; t = t.parent) underVisual |= t.name.StartsWith("Fish Visual");
            bool fish = what == "Catch" ? underVisual && r.transform.root.name != "Fish Schools" : r.transform.root.name == what;
            if (!fish || n++ >= 6) continue;
            Material m = r.sharedMaterial;
            log.AppendLine($"  {path} aktif {r.gameObject.activeInHierarchy} vis {r.isVisible} pos {r.bounds.center} ukuran {r.bounds.size} shader {(m != null ? m.shader.name : "-")} q {(m != null ? m.renderQueue : 0)} tex {(m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null)} jarakKam {(cam != null ? Vector3.Distance(cam.transform.position, r.bounds.center) : 0):0.0}");
        }
        if (cam != null) log.AppendLine($"  kamera {cam.transform.position} fov {cam.fieldOfView} ortho {cam.orthographic} size {cam.orthographicSize}");
        File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), $"probe {what} ({n} renderer):\n{log}");
    }

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"ujimancing_{name}.png"));
        File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), $"{name} @ {Time.time:0.0}\n");
    }

    static void Finish(string note)
    {
        File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), note + "\nDONE\n");
        SessionState.SetFloat(Key, 1f);
        SessionState.SetInt(StepKey, 99);
        EditorApplication.ExitPlaymode();
    }

    // Every non-legendary species as FishVisual makes it (school size), in rows on a grey floor with a 1 m ruler,
    // photographed from the side-top: checks size and that bodies lie flat and point along +Z.
    static void Lineup(bool junkOnly = false)
    {
        var root = new GameObject("Fish Lineup") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = new Vector3(0f, -500f, 0f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.transform.SetParent(root.transform, false);
        floor.transform.localScale = new Vector3(4f, 1f, 4f);
        floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.55f, .6f, .62f) };
        var ruler = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ruler.transform.SetParent(root.transform, false);
        ruler.transform.localPosition = new Vector3(-6.6f, 0.05f, 0f);
        ruler.transform.localScale = new Vector3(0.1f, 0.1f, 1f);
        var report = new System.Text.StringBuilder();
        int i = 0;
        if (junkOnly)
            foreach (var junk in Resources.LoadAll<ItemSO>("Items/Fishing/Junk"))
            {
                var visual = FishVisual.Create(junk, root.transform, 0.9f, false);
                visual.transform.localPosition = new Vector3(-4.2f + (i % 4) * 2.8f, 0.5f, 2.2f - (i / 4) * 2.6f);
                visual.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                report.AppendLine($"{i,2} {junk.itemName}: prefab {(junk.worldPrefab != null ? "ada" : "tidak (model prosedural)")}");
                i++;
            }
        foreach (var fish in Resources.LoadAll<FishDefinitionSO>("Fishing"))
        {
            if (junkOnly) break;
            if (fish == null || fish.item == null || fish.item.worldPrefab == null) continue;
            float length = FishVisual.DisplayLength(FishVisual.AverageSizeCm(fish), 0.28f, 0.9f);
            var visual = FishVisual.Create(fish.item, root.transform, length, false);
            visual.transform.localPosition = new Vector3(-5.4f + (i % 10) * 1.2f, 0.4f, 3.5f - (i / 10) * 1.5f);
            var b = new Bounds(visual.transform.position, Vector3.zero);
            foreach (var r in visual.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            report.AppendLine($"{i,2} {fish.item.itemName}: panjang {length:0.00} m, kotak {b.size.x:0.00} x {b.size.y:0.00} x {b.size.z:0.00}");
            i++;
        }
        var camObject = new GameObject("Lineup Camera") { hideFlags = HideFlags.HideAndDontSave };
        var cam = camObject.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(root.transform.position + new Vector3(0f, 7.5f, -6.5f), Quaternion.Euler(50f, 0f, 0f));
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.white;
        cam.fieldOfView = 50f;
        var light = new GameObject("Lineup Light") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
        var rt = new RenderTexture(1600, 1000, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 1000, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 1000), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(Folder, "barisikan.png"), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(light.gameObject);
        Object.DestroyImmediate(root);
        File.WriteAllText(Path.Combine(Folder, "barisikan.txt"), report.ToString());
    }

    static void Next(int step) => SessionState.SetInt(StepKey, step + 1);
    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "ujimancing.txt"), line + "\n");
    static void Mark(float t) => SessionState.SetFloat(StepKey + ".mark", t);
    static float Marked() => SessionState.GetFloat(StepKey + ".mark", 0f);

    const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Set(object target, string field, object value) => target.GetType().GetField(field, Any)?.SetValue(target, value);
    static void SetEnum(object target, string field, int value) { FieldInfo f = target.GetType().GetField(field, Any); f?.SetValue(target, System.Enum.ToObject(f.FieldType, value)); }
    static void Call(object target, string method) => target.GetType().GetMethod(method, Any)?.Invoke(target, null);
}
