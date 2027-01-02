using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// "request-cekui" in Temp/WaterPreview: plays and screenshots the main screens through the game view:
// ui_1_hud, ui_2_tas, ui_3_jeda, ui_4_peta, ui_5_peti (shipping bin). Log in cekui.txt.
[InitializeOnLoad]
internal static class UICaptureTest
{
    const string Key = "UICaptureTest.Start", HomeKey = "UICaptureTest.Home";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int step;
    static double next;
    const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    static UICaptureTest() => EditorApplication.update += Update;

    static void Update()
    {
        Directory.CreateDirectory(Folder);
        string request = Path.Combine(Folder, "request-cekui");
        if (!EditorApplication.isPlaying)
        {
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekui.txt"), "");
                SessionState.SetBool(HomeKey, DevHomeSpawn.Enabled);
                DevHomeSpawn.Enabled = false;
                SessionState.SetFloat(Key, 0f);
                EditorApplication.EnterPlaymode();
            }
            else if (SessionState.GetFloat(Key, -1f) > 0f && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                DevHomeSpawn.Enabled = SessionState.GetBool(HomeKey, true);
                SessionState.EraseFloat(Key);
            }
            return;
        }
        float start = SessionState.GetFloat(Key, -1f);
        if (start < 0f) return;
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); step = 0; next = 7; return; }
        double t = EditorApplication.timeSinceStartup - start;
        if (t < next) return;
        try { Step(); }
        catch (System.Exception e) { Log("ERROR langkah " + step + ": " + e.Message); }
        step++;
        next = t + 1.4;
    }

    static void Step()
    {
        var inventory = Object.FindFirstObjectByType<InventoryUI>();
        var pause = Object.FindFirstObjectByType<GameplayPauseMenu>();
        var map = Object.FindFirstObjectByType<WorldMapUI>();
        switch (step)
        {
            case 0: Shot("ui_1_hud"); break;
            case 1: inventory?.ToggleInventory(); break;
            case 2: Shot("ui_2_tas"); break;
            case 3: inventory?.ToggleInventory(); pause?.GetType().GetMethod("Toggle", Any)?.Invoke(pause, null); break;
            case 4: Shot("ui_3_jeda"); break;
            case 5: pause?.GetType().GetMethod("Toggle", Any)?.Invoke(pause, null); map?.SetOpen(true); break;
            case 6: Shot("ui_4_peta"); break;
            case 7:
                map?.SetOpen(false);
                var bin = Object.FindFirstObjectByType<ShippingBin>();
                if (bin != null) StorageChestUI.Show(bin); else Log("tidak ada shipping bin");
                break;
            case 8: Shot("ui_5_peti"); break;
            default:
                Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    static void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(Folder, name + ".png"));
        Log(name);
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekui.txt"), line + "\n");
}
