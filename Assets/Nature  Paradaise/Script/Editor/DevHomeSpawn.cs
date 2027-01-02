using UnityEditor;
using UnityEngine;

// Editor-only test helper: while "Nature Paradise/Debug/Play bangun di rumah" is ticked, pressing Play takes the player
// into the house (HouseInterior) once the game has loaded, seats them on the edge of the bed as if just woken, then lets
// them stand up next to it. Takes priority over "Play di Danau" and "Play Near Test Bridge". Builds are untouched.
[InitializeOnLoad]
internal static class DevHomeSpawn
{
    private const string MenuPath = "Nature Paradise/Debug/Play bangun di rumah";
    private const string EnabledKey = "NatureParadise.DevHomeSpawn";
    private const double MinDelay = .25, SitSeconds = 1.6;
    static bool sawLoading;
    static double playerSince = -1;
    private const float Timeout = 20f;

    enum Step { Idle, Enter, WaitInside, Sitting }
    static Step step = Step.Idle;
    static double stepSince;
    static readonly object LockOwner = new();
    static PlayerBedSitPose sitPose;

    static DevHomeSpawn()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            step = change == PlayModeStateChange.EnteredPlayMode && Enabled && !DevWildSpawn.Wins && !PulauPrototipe.IsOpen ? Step.Enter : Step.Idle;
            sawLoading = false;
            playerSince = -1;
            stepSince = EditorApplication.timeSinceStartup;
        };
        EditorApplication.update += Tick;
    }

    /// <summary>The automatic check of this spawn is running.</summary>
    internal static bool Testing => SessionState.GetBool(TestKey, false);

    internal static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledKey, true);
        set => EditorPrefs.SetBool(EnabledKey, value);
    }

    [MenuItem(MenuPath)]
    private static void Toggle() => Enabled = !Enabled;

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void Go(Step next) { step = next; stepSince = EditorApplication.timeSinceStartup; }

    private static void Tick()
    {
        PollTest();
        if (step == Step.Idle || !EditorApplication.isPlaying) return;
        double t = EditorApplication.timeSinceStartup - stepSince;
        var player = Object.FindFirstObjectByType<PlayerController>();
        var transition = SceneTransitionManager.Instance;
        switch (step)
        {
            case Step.Enter:
                // Play straight from Map starts the player where Map.unity has them (by the lake); go as soon as the
                // world is up. When a save is being loaded (main menu > Lanjutkan), wait for it to finish first.
                if (t > Timeout) { Fail("player atau SceneTransitionManager tidak ada"); return; }
                bool loading = SaveManager.Instance != null && SaveManager.Instance.IsLoading;
                sawLoading |= loading;
                if (player == null || transition == null) { playerSince = -1; return; }
                if (playerSince < 0) playerSince = EditorApplication.timeSinceStartup;
                if (loading || EditorApplication.timeSinceStartup - playerSince < MinDelay || transition.IsTransitioning) return;
                if (!transition.IsInsideInterior && !transition.EnterInterior(InteriorScene(out string entry), entry))
                { Fail("gagal masuk rumah"); return; }
                Go(Step.WaitInside);
                break;

            case Step.WaitInside:
                if (t > Timeout) { Fail("rumah tidak termuat"); return; }
                if (transition == null || transition.IsTransitioning || !transition.IsInsideInterior || t < .3) return;
                PlayerBed bed = Object.FindFirstObjectByType<PlayerBed>();
                if (bed == null) { Fail("kasur tidak ditemukan di rumah"); return; }
                var body = player.GetComponent<CharacterController>();
                var house = bed.GetComponentInParent<HouseInteriorController>();
                if (!bed.TryFindFreeSide(body, house != null ? house.transform : null, bed.transform.position + bed.transform.right,
                        out Vector3 stand, out Vector3 seat, out Quaternion facing))
                { Fail("sisi kasur terhalang"); return; }
                Place(player, stand, facing);
                player.AcquireMovementLock(LockOwner);
                sitPose = player.GetComponent<PlayerBedSitPose>();
                if (sitPose == null) sitPose = player.gameObject.AddComponent<PlayerBedSitPose>();
                // Already seated on the mattress edge at the first frame: as if the player has just woken up.
                sitPose.Begin(player.CharacterAnimator, seat, .01f);
                Shot("rumah_1_duduk", .4);
                Debug.Log($"Play bangun di rumah: player di kasur ({stand.x:0.00}, {stand.y:0.00}, {stand.z:0.00}), detik ke-{Time.timeSinceLevelLoad:0.0} sejak Play (save {(sawLoading ? "dimuat dulu" : "tidak ada")}).");
                Go(Step.Sitting);
                break;

            case Step.Sitting when t > SitSeconds:
                if (sitPose != null) sitPose.End();
                if (player != null)
                {
                    player.FinishBedWakeAnimation();
                    player.PlayYawnAnimation();
                    player.ReleaseMovementLock(LockOwner);
                }
                SaveLoadFeedback.Instance?.ShowMessage("Selamat pagi!");
                Shot("rumah_2_bangun", 1.2);
                testDone = true;
                Go(Step.Idle);
                break;
        }
    }

    // The house door of the main map: its interior scene and the spawn inside.
    static string InteriorScene(out string entry)
    {
        entry = "house-interior-entry";
        foreach (HouseScenePortal portal in Object.FindObjectsByType<HouseScenePortal>(FindObjectsSortMode.None))
        {
            var so = new SerializedObject(portal);
            if (so.FindProperty("exitsInterior").boolValue) continue;
            string scene = so.FindProperty("interiorSceneName").stringValue;
            if (scene != "HouseInterior") continue;
            entry = so.FindProperty("targetSpawnId").stringValue;
            return scene;
        }
        return "HouseInterior";
    }

    static void Place(PlayerController player, Vector3 position, Quaternion rotation)
    {
        var body = player.GetComponent<CharacterController>();
        bool was = body != null && body.enabled;
        if (body != null) body.enabled = false;
        player.transform.SetPositionAndRotation(position, rotation);
        if (body != null) body.enabled = was;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null) follow.SetTarget(player.transform, true);
    }

    static void Fail(string why)
    {
        Debug.LogWarning("Play bangun di rumah: " + why + ".");
        TestLog("GAGAL: " + why);
        testDone = true;
        Go(Step.Idle);
    }

    // ---- "request-cekrumah" in Temp/WaterPreview: plays, lets this spawn run, saves rumah_1_duduk.png and
    // rumah_2_bangun.png plus cekrumah.txt, then leaves Play mode. ----

    const string TestKey = "DevHomeSpawn.Test";
    static string Folder => System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Temp", "WaterPreview"));
    static double pendingShotAt = -1, exitAt = -1;
    static string pendingShot;
    static bool testDone;

    static void PollTest()
    {
        string request = System.IO.Path.Combine(Folder, "request-cekrumah");
        if (!EditorApplication.isPlaying)
        {
            if (System.IO.File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                System.IO.File.Delete(request);
                System.IO.File.WriteAllText(System.IO.Path.Combine(Folder, "cekrumah.txt"), "");
                SessionState.SetBool(TestKey, true);
                Enabled = true;
                EditorApplication.EnterPlaymode();
            }
            else if (!EditorApplication.isPlayingOrWillChangePlaymode) SessionState.EraseBool(TestKey);
            return;
        }
        if (!SessionState.GetBool(TestKey, false)) return;
        double now = EditorApplication.timeSinceStartup;
        if (pendingShot != null && now >= pendingShotAt)
        {
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Folder, pendingShot + ".png"));
            TestLog(pendingShot);
            pendingShot = null;
        }
        if (exitAt > 0 && now >= exitAt) { exitAt = -1; SessionState.EraseBool(TestKey); TestLog("DONE"); EditorApplication.ExitPlaymode(); }
        if (testDone && pendingShot == null && exitAt < 0) { testDone = false; exitAt = now + 1.5; }
    }

    static void Shot(string name, double after)
    {
        if (!SessionState.GetBool(TestKey, false)) return;
        pendingShot = name;
        pendingShotAt = EditorApplication.timeSinceStartup + after;
    }

    static void TestLog(string line)
    {
        if (SessionState.GetBool(TestKey, false))
            System.IO.File.AppendAllText(System.IO.Path.Combine(Folder, "cekrumah.txt"), line + "\n");
    }
}
