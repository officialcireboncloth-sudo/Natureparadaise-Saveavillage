using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

// "request-fototur" in Temp/WaterPreview, one spot per line: "name x z [yaw] [hour] [senter|senter-mati]". Enters Play mode (sunny,
// 10:00 unless an hour is given), puts the player at each spot on the ground, waits for the world around to settle
// and saves the Game view with its HUD as tur_<name>.png. Notes what is there (water, current) in tur.txt.
// Leaves Play mode when done. Short sessions like this do not write the save.
[InitializeOnLoad]
internal static class PlayPhotoTour
{
    const string Key = "PlayPhotoTour.Start";
    const string SpotsKey = "PlayPhotoTour.Spots";
    const float Settle = 6f, WarmUp = 16f;
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));

    static PlayPhotoTour() => EditorApplication.update += Update;

    struct Spot { public string name; public float x, z, yaw, hour; public bool flashlight, off; }

    static List<Spot> Spots()
    {
        var list = new List<Spot>();
        foreach (string raw in SessionState.GetString(SpotsKey, "").Split('\n'))
        {
            string[] p = raw.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 3) continue;
            float F(int i, float fallback) => p.Length > i && float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;
            list.Add(new Spot { name = p[0], x = F(1, 0f), z = F(2, 0f), yaw = F(3, float.NaN), hour = F(4, 10f), flashlight = p.Length > 5 && p[5].StartsWith("senter"), off = p.Length > 5 && p[5] == "senter-mati" });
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
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "tur.txt"), "");
                SessionState.SetFloat(Key, 0f);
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
        var spots = Spots();
        if (t < WarmUp)
        {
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
            EditorApplication.ExitPlaymode();
            return;
        }
        Spot spot = spots[step];
        if (placed < step)
        {
            SessionState.SetInt("PlayPhotoTour.Placed", step);
            Place(spot);
        }
        else if (done < step && inStep >= Settle)
        {
            SessionState.SetInt("PlayPhotoTour.Done", step);
            ScreenCapture.CaptureScreenshot(Path.Combine(Folder, $"tur_{spot.name}.png"));
            var player = Object.FindFirstObjectByType<PlayerController>();
            Vector3 at = player != null ? player.transform.position : Vector3.zero;
            bool water = FishingWaterSurface.TrySample(at, out float surface, out FishingWaterType type);
            bool river = FishingWaterSurface.TrySampleCurrent(at, out Vector3 current, out _);
            File.AppendAllText(Path.Combine(Folder, "tur.txt"),
                $"{spot.name}: player {at} ground {FishingWaterSurface.GroundHeight(at):0.00} water {(water ? $"{type} {surface:0.00}" : "-")} " +
                $"arus {(river ? $"{current.magnitude:0.00} m/s" : "-")} ikan aktif {FishSchools.ActiveFishCount} {FishSchools.Summary} horor zona {SpookyMood.Zone:0.00} gelap {SpookyMood.Darkness:0.00}" +
                (spot.flashlight ? $" senter {(Flashlight.SwitchedOn ? "nyala" : "mati")} item {ItemCatalog.Resolve("item.flashlight_tool")?.itemName}/{ItemCatalog.Resolve("item.flashlight_tool")?.icon}" : "") + "\n");
        }
    }

    static Vector3 OnGround(Spot spot)
    {
        bool ground = Physics.Raycast(new Vector3(spot.x, 200f, spot.z), Vector3.down, out RaycastHit hit, 400f, ~(1 << 4), QueryTriggerInteraction.Ignore);
        return new Vector3(spot.x, ground ? hit.point.y + .05f : 60f, spot.z);
    }

    static void Place(Spot spot)
    {
        var weather = Object.FindFirstObjectByType<WeatherSystem>();
        if (weather != null) weather.SetDebugWeather(WeatherType.Sunny);
        TimeManager.Instance?.SetClockSameDay(Mathf.Clamp(Mathf.RoundToInt(spot.hour), 6, 23), 0);
        if (WorldMapUI.IsOpen) Object.FindFirstObjectByType<WorldMapUI>()?.SetOpen(false);
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = OnGround(spot);
        if (!float.IsNaN(spot.yaw)) player.transform.rotation = Quaternion.Euler(0f, spot.yaw, 0f);
        if (controller != null) controller.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        Object.FindFirstObjectByType<InventoryHotbarUI>()?.SelectSlot(0);
        if (spot.flashlight) player.GetComponent<PlayerToolHotbar>()?.SelectTool(PlayerToolType.Flashlight);
        if (spot.off) player.GetComponent<PlayerToolHotbar>()?.RequestUseTool(); // as the mobile use button does
    }
}
