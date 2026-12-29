using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "request-cekmenu" in Temp/WaterPreview: plays the MainMenu scene (without changing the open scene),
// hides the login gate and screenshots menu_1 (main), menu_2 (a few seconds later, video moving),
// menu_3 (settings panel) and settings_2..5 (the other tabs), all drawn at 1920x1080. Log in cekmenu.txt.
[InitializeOnLoad]
internal static class MenuCaptureTest
{
    const string Key = "MenuCaptureTest.Start", SceneKey = "MenuCaptureTest.PrevScene";
    const string MenuScene = "Assets/Nature  Paradaise/Map/Scenes/UI/MainMenu.unity";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static int step;
    static double next;

    static MenuCaptureTest() => EditorApplication.update += Update;

    static void Update()
    {
        if (!EditorApplication.isPlaying)
        {
            string request = Path.Combine(Folder, "request-cekmenu");
            if (File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode && SessionState.GetFloat(Key, -1f) < 0f)
            {
                File.Delete(request);
                File.WriteAllText(Path.Combine(Folder, "cekmenu.txt"), "");
                SessionState.SetString(SceneKey, EditorSceneManager.playModeStartScene != null ? AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) : "");
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene);
                SessionState.SetFloat(Key, 0f);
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
        if (start == 0f) { SessionState.SetFloat(Key, (float)EditorApplication.timeSinceStartup); step = 0; next = 1.5; return; }
        double t = EditorApplication.timeSinceStartup - start;
        if (t < next) return;
        try { Step(); }
        catch (System.Exception e) { Log("ERROR langkah " + step + ": " + e.Message); }
        step++;
        next = t + 1.6;
    }

    static void Step()
    {
        var menu = Object.FindFirstObjectByType<MainMenuController>();
        switch (step)
        {
            case 0:
                var gate = GameObject.Find("Login Screen");
                if (gate != null) Object.Destroy(gate);
                Log(menu != null ? "menu ada" : "MENU TIDAK ADA");
                break;
            case 1: RenderAt1080(menu); break;
            case 2: Shot("menu_1"); break;
            case 3: case 4: break;
            case 5: Shot("menu_2"); break;
            case 6: menu?.ShowSettings(); break;
            case 7: Shot("menu_3"); break;
            case 8: case 10: case 12: case 14: Tab((step - 6) / 2); break;
            case 9: case 11: case 13: case 15: Shot("settings_" + ((step - 5) / 2)); break;
            default:
                menu?.ShowMain();
                Log("DONE");
                SessionState.SetFloat(Key, 1f);
                EditorApplication.ExitPlaymode();
                break;
        }
    }

    static Camera hd;
    static RenderTexture hdTarget;

    // The Game view may be any size (even portrait); draw the menu canvas into a 1920x1080 picture instead.
    static void RenderAt1080(MainMenuController menu)
    {
        Canvas canvas = menu != null ? menu.GetComponentInChildren<Canvas>() : null;
        if (canvas == null) { Log("canvas tidak ada"); return; }
        canvas = canvas.rootCanvas;
        hdTarget = new RenderTexture(1920, 1080, 24);
        hd = new GameObject("Menu Capture Camera").AddComponent<Camera>();
        hd.clearFlags = CameraClearFlags.SolidColor;
        hd.backgroundColor = Color.black;
        hd.cullingMask = 1 << canvas.gameObject.layer;
        hd.targetTexture = hdTarget;
        hd.enabled = false;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = hd;
        canvas.planeDistance = 1f;
        hd.nearClipPlane = .1f;
        Log("render 1920x1080");
    }

    static void Tab(int index)
    {
        var settings = Object.FindFirstObjectByType<MainMenuSettings>();
        if (settings == null) { Log("MainMenuSettings tidak ada"); return; }
        var tabs = new System.Collections.Generic.List<UnityEngine.UI.Button>();
        foreach (Transform child in settings.transform)
            if (child.name.StartsWith("Tab ") && child.TryGetComponent(out UnityEngine.UI.Button b)) tabs.Add(b);
        if (index < tabs.Count) tabs[index].onClick.Invoke();
    }

    static void Shot(string name)
    {
        string path = Path.Combine(Folder, name + ".png");
        if (hd == null) { ScreenCapture.CaptureScreenshot(path); Log(name); return; }
        Canvas.ForceUpdateCanvases();
        hd.Render();
        RenderTexture.active = hdTarget;
        var texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        texture.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.Destroy(texture);
        Log(name);
    }

    static void Log(string line) => File.AppendAllText(Path.Combine(Folder, "cekmenu.txt"), line + "\n");
}
