using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// "request-fototur" in Temp/WaterPreview, one spot per line: "name x z [yaw] [hour] [senter|senter-mati|kupu]". Enters Play mode (sunny,
// 10:00 unless an hour is given), puts the player at each spot on the ground, waits for the world around to settle
// and saves the Game view with its HUD as tur_<name>.png. Notes what is there (water, current) in tur.txt.
// A line "hp": the whole tour with the settings of a phone. A line "ukur": holds the player still and lists what the triangles
// go to; spot names with "tanpapohon", "tanpabayangan" or "tanpabarang" leave those out.
// Leaves Play mode when done. Short sessions like this do not write the save.
[InitializeOnLoad]
internal static class PlayPhotoTour
{
    const string Key = "PlayPhotoTour.Start";
    const string SpotsKey = "PlayPhotoTour.Spots";
    const float Settle = 6f, WarmUp = 16f;
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static PlayPhotoTour() => EditorApplication.update += Update;

    struct Spot { public string name; public float x, z, yaw, hour; public bool flashlight, off, close; }

    static List<Spot> Spots()
    {
        var list = new List<Spot>();
        foreach (string raw in SessionState.GetString(SpotsKey, "").Split('\n'))
        {
            string[] p = raw.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 3) continue;
            float F(int i, float fallback) => p.Length > i && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
            list.Add(new Spot { name = p[0], x = F(1, 0f), z = F(2, 0f), yaw = F(3, float.NaN), hour = F(4, 10f), flashlight = p.Length > 5 && p[5].StartsWith("senter"), off = p.Length > 5 && p[5] == "senter-mati", close = p.Length > 5 && p[5] == "kupu" });
        }
        return list;
    }

    static void Update()
    {
        string request = Path.Combine(Folder, "request-fototur");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
                SessionState.GetFloat(Key, -1f) < 0f)
            {
                SessionState.SetString(SpotsKey, File.ReadAllText(request));
                string[] words = File.ReadAllLines(request).Select(l => l.Trim()).ToArray();
                SessionState.SetBool(PhoneView.TestKey, words.Contains("hp"));
                SessionState.SetBool("PlayPhotoTour.Load", words.Contains("ukur"));
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "tur.txt"), "");
                SessionState.SetFloat(Key, 0f);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                SessionState.EraseFloat(Key);
                Restore();
            }
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); return; }
        float t = (float)(EditorApplication.timeSinceStartup - start);
        var spots = Spots();
        if (t < WarmUp)
        {
            if (PhoneView.Active && t > 11f && SessionState.GetString(PipelineKey, "") == "") UsePhone();
            // The game starts inside the house: step out to the first spot, or everything outdoors stays switched off.
            var transition = SceneTransitionManager.Instance;
            if (t > 7f && spots.Count > 0 && transition != null && transition.IsInsideInterior && !transition.IsTransitioning)
                transition.FastTravelToWorld(OnGround(spots[0]), Quaternion.identity);
            return;
        }
        int step = Mathf.FloorToInt((t - WarmUp) / (Settle + 1.5f));
        float inStep = (t - WarmUp) - step * (Settle + 1.5f);
        int done = SessionState.GetInt("PlayPhotoTour.Done", -1);
        int placed = SessionState.GetInt("PlayPhotoTour.Placed", -1);
        if (step >= spots.Count)
        {
            File.AppendAllText(Path.Combine(Folder, "tur.txt"), "DONE\n");
            SessionState.SetFloat(Key, 1f);
            SessionState.EraseInt("PlayPhotoTour.Done");
            SessionState.EraseInt("PlayPhotoTour.Placed");
            SessionState.EraseInt("PlayPhotoTour.Close");
            EditorApplication.ExitPlaymode();
            return;
        }
        Spot spot = spots[step];
        if (PhoneView.Active) QualitySettings.lodBias = 1f;
        if (placed == step && inStep > 1.5f && done < step && UnityStats.triangles > peak) peak = UnityStats.triangles;
        bool measure = SessionState.GetBool("PlayPhotoTour.Load", false);
        if (measure && placed == step && Object.FindFirstObjectByType<PlayerController>() is { } still) still.transform.position = held;
        if (placed < step)
        {
            SessionState.SetInt("PlayPhotoTour.Placed", step);
            peak = 0;
            Place(spot);
        }
        else if (done < step && inStep >= Settle)
        {
            SessionState.SetInt("PlayPhotoTour.Done", step);
            if (spot.name.StartsWith("curug")) Waterfall(spot.name);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"tur_{spot.name}.png"));
            if (measure) File.AppendAllText(Path.Combine(Folder, "tur.txt"), Load());
            var player = Object.FindFirstObjectByType<PlayerController>();
            Vector3 at = player != null ? player.transform.position : Vector3.zero;
            bool water = FishingWaterSurface.TrySample(at, out float surface, out FishingWaterType type);
            bool river = FishingWaterSurface.TrySampleCurrent(at, out Vector3 current, out _);
            File.AppendAllText(Path.Combine(Folder, "tur.txt"), $"[gambar {UnityStats.batches} batch, {UnityStats.setPassCalls} setpass, {UnityStats.triangles / 1000}k segitiga, bayangan {UnityStats.shadowCasters}, {1000f * Time.smoothDeltaTime:0.0} ms, puncak {peak / 1000}k, rumput {System.Array.Find(Terrain.activeTerrains, x => x.name == "Terrain_C")?.detailObjectDistance:0} m, padang {WildRoads.MeadowGrown:0%}]\n");
            File.AppendAllText(Path.Combine(Folder, "tur.txt"),
                $"{spot.name}: player {at} ground {FishingWaterSurface.GroundHeight(at):0.00} water {(water ? $"{type} {surface:0.00}" : "-")} " +
                $"arus {(river ? $"{current.magnitude:0.00} m/s" : "-")} ikan aktif {FishSchools.ActiveFishCount} {FishSchools.Summary} {SwampFright.Report} horor zona {SpookyMood.Zone:0.00} gelap {SpookyMood.Darkness:0.00} suara: {WorldAudio.Report} pagi: {MorningLife.Report(out _)}" +
                (spot.flashlight ? $" senter {(Flashlight.SwitchedOn ? "nyala" : "mati")} item {ItemCatalog.Resolve("item.flashlight_tool")?.itemName}/{ItemCatalog.Resolve("item.flashlight_tool")?.icon}" : "") + "\n");
        }
        else if (spot.close && done == step && inStep >= Settle + .3f)
        {
            // A second photo, zoomed in on a butterfly that is sitting.
            MorningLife.Report(out Vector3 sitting);
            var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
            if (sitting == default || Camera.main == null) return;
            if (follow != null) follow.enabled = false;
            Camera.main.transform.LookAt(sitting);
            Camera.main.orthographicSize = 1f;
            if (inStep >= Settle + .9f && SessionState.GetInt("PlayPhotoTour.Close", -1) != step)
            {
                SessionState.SetInt("PlayPhotoTour.Close", step);
                ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"tur_{spot.name}_dekat.png"));
            }
        }
    }

    const string PipelineKey = "PlayPhotoTour.Pipeline", PhonePipeline = "Assets/Nature  Paradaise/Settings/Graphics/Mobile_RPAsset.asset";

    /// <summary>The level "Mobile" is not offered on a computer, so its pipeline and level of detail are put in by hand.</summary>
    static void UsePhone()
    {
        SessionState.SetString(PipelineKey, PhonePipeline);
        QualitySettings.renderPipeline = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(PhonePipeline);
    }

    static void Restore()
    {
        SessionState.SetBool(PhoneView.TestKey, false);
        SessionState.EraseString(PipelineKey); // leaving Play mode puts the quality settings back by itself; touching them here would change the project's
    }

    static int peak;
    static Vector3 held;

    /// <summary>What is drawn right now, by kind, with the triangles of its mesh (once; shadows draw them again).</summary>
    static string Load()
    {
        var kinds = new Dictionary<string, (int count, long triangles, int shadows)>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.isVisible) continue;
            Mesh mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;
            long n = 0;
            int first = r is MeshRenderer batched && r.isPartOfStaticBatch ? batched.subMeshStartIndex : 0;
            for (int i = 0; i < r.sharedMaterials.Length && first + i < mesh.subMeshCount; i++) n += mesh.GetIndexCount(first + i) / 3;
            string kind = r.name + " < " + (r.transform.parent != null ? r.transform.parent.name : "-");
            kinds.TryGetValue(kind, out var had);
            kinds[kind] = (had.count + 1, had.triangles + n, had.shadows + (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? 0 : 1));
        }
        return $"mutu {QualitySettings.renderPipeline?.name} lod {QualitySettings.lodBias}, benda {kinds.Values.Sum(k => k.triangles) / 1000}k\n" +
            string.Concat(kinds.OrderByDescending(k => k.Value.triangles).Take(22).Select(k => $"  {k.Key} x{k.Value.count} = {k.Value.triangles / 1000f:0.0}k, bayangan {k.Value.shadows}\n"));
    }

    static Vector3 OnGround(Spot spot)
    {
        bool ground = Physics.Raycast(new Vector3(spot.x, 200f, spot.z), Vector3.down, out RaycastHit hit, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        return new Vector3(spot.x, ground ? hit.point.y + .05f : 60f, spot.z);
    }

    // The tall waterfall through a camera of its own, whatever the Game view looks like: from the bank and from above.
    static void Waterfall(string name)
    {
        Transform root = HighFalls.Root;
        Camera eye = Camera.main;
        if (root == null || eye == null) return;
        var go = new GameObject("Foto Air Terjun");
        var close = go.AddComponent<Camera>();
        close.CopyFrom(eye);
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        close.targetTexture = target; close.farClipPlane = 600f; close.nearClipPlane = .1f;
        for (int i = 0; i < 9; i++)
        {
            close.orthographic = i == 1 || i == 7; close.fieldOfView = 62f; close.orthographicSize = 20f;
            Vector3 from = root.TransformPoint(new Vector3(6f, .8f, 31f)), look = root.TransformPoint(i == 7 ? new Vector3(32f, 3f, 20f) : new Vector3(1f, i == 1 ? 9f : 14f, 0f));
            if (i == 1 || i == 7) { go.transform.rotation = Quaternion.Euler(30f, root.eulerAngles.y + 180f, 0f); from = look - go.transform.forward * 90f; }
            go.transform.position = from;
            if (i == 2) { go.transform.position = root.TransformPoint(new Vector3(9f, 9f, 27f)); look = root.TransformPoint(new Vector3(0f, -.5f, 8f)); }
            if (i == 3) { go.transform.position = root.TransformPoint(HighFalls.OnBridge(.12f) + Vector3.up * 2.3f); look = root.TransformPoint(HighFalls.OnBridge(.6f) + Vector3.up * .6f); }
            if (i == 4 || i == 5) { float x = i == 4 ? -7.6f : 8.2f; go.transform.position = root.TransformPoint(new Vector3(x * .7f, 2.5f, 13f)); look = root.TransformPoint(new Vector3(x, 1f, 0f)); }
            if (i == 6) { go.transform.position = root.TransformPoint(new Vector3(24f, 25f, 3f)); look = root.TransformPoint(new Vector3(15f, 21f, -10f)); }
            if (i == 8) { go.transform.position = root.TransformPoint(HighFalls.Footpath[94] + new Vector3(-3f, 2.6f, 3f)); look = root.TransformPoint(HighFalls.Footpath[40] + Vector3.up); }
            if (i != 1 && i != 7) go.transform.LookAt(look);
            close.Render();
            RenderTexture.active = target;
            var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, $"{name}_{new[] { "tepi", "atas", "kolam", "jembatan", "kiri", "kanan", "bunga", "bukit", "jalan" }[i]}.png"), image.EncodeToPNG());
            Object.Destroy(image);
        }
        RenderTexture.active = null;
        close.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        Object.Destroy(go);
    }

    static void Place(Spot spot)
    {
        bool Without(string what) => spot.name.Contains("tanpa" + what);
        foreach (Terrain ground in Terrain.activeTerrains)
        {
            if (Without("pohon")) ground.treeDistance = 0f;
            if (Without("terrain")) ground.enabled = false;
            if (Without("rumput") && ground.name == "Terrain_C") ground.detailObjectDistance = 0f;
            if (Without("tanah")) ground.drawHeightmap = false;
        }
        if (Without("bayangan")) foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) light.shadows = LightShadows.None;
        if (Without("barang")) GameObject.Find("Hiasan Jalan Pulau C (saat main)")?.SetActive(false);
        var weather = Object.FindFirstObjectByType<WeatherSystem>();
        if (weather != null) weather.SetDebugWeather(WeatherType.Sunny);
        TimeManager.Instance?.SetClockSameDay(Mathf.Clamp(Mathf.RoundToInt(spot.hour), 6, 23), 0);
        if (WorldMapUI.IsOpen) Object.FindFirstObjectByType<WorldMapUI>()?.SetOpen(false);
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = held = OnGround(spot);
        if (!float.IsNaN(spot.yaw)) player.transform.rotation = Quaternion.Euler(0f, spot.yaw, 0f);
        if (controller != null) controller.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null) follow.enabled = true;
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        Object.FindFirstObjectByType<InventoryHotbarUI>()?.SelectSlot(0);
        if (spot.flashlight) player.GetComponent<PlayerToolHotbar>()?.SelectTool(PlayerToolType.Flashlight);
        if (spot.off) player.GetComponent<PlayerToolHotbar>()?.RequestUseTool(); // as the mobile use button does
    }
}
