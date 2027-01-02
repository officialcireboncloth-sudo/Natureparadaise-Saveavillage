using UnityEditor;
using UnityEngine;

// Editor-only test helper: while "Nature Paradise/Debug/Play di Pulau C" is ticked, pressing Play puts the player on the
// meadow of the wild island (Pulau C), next to the road, as soon as the game (and a save, if one is loaded) is ready.
// Takes priority over "Play bangun di rumah", "Play di Danau" and "Play Near Test Bridge". Builds are untouched.
[InitializeOnLoad]
internal static class DevWildSpawn
{
    const string MenuPath = "Nature Paradise/Debug/Play di Pulau C";
    const string EnabledKey = "NatureParadise.DevWildSpawn";
    const double MinDelay = .25, Timeout = 30;
    static readonly Vector2 Meadow = new(230f, 931f);

    static double startedAt = -1, playerSince = -1;

    static DevWildSpawn()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            startedAt = change == PlayModeStateChange.EnteredPlayMode && Wins ? EditorApplication.timeSinceStartup : -1;
            playerSince = -1;
        };
        EditorApplication.update += Tick;
    }

    internal static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledKey, true);
        set => EditorPrefs.SetBool(EnabledKey, value);
    }

    /// <summary>Ticked, and no automatic test wants to start at home.</summary>
    internal static bool Wins => Enabled && !DevHomeSpawn.Testing && !PulauPrototipe.IsOpen;

    [MenuItem(MenuPath)]
    static void Toggle() => Enabled = !Enabled;

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void Tick()
    {
        if (startedAt < 0 || !EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        var player = Object.FindFirstObjectByType<PlayerController>();
        var transition = SceneTransitionManager.Instance;
        // In the main menu there is no player yet: wait as long as that takes.
        if (player == null || transition == null) { playerSince = -1; return; }
        if (playerSince < 0) playerSince = now;
        if (now - playerSince > Timeout) { startedAt = -1; Debug.LogWarning("Play di Pulau C: tanah Pulau C tidak ditemukan."); return; }
        if (now - playerSince < MinDelay || transition.IsTransitioning || SaveManager.Instance != null && SaveManager.Instance.IsLoading) return;
        var spot = new Vector3(Meadow.x, 0f, Meadow.y);
        spot.y = FishingWaterSurface.GroundHeight(spot);
        if (float.IsNegativeInfinity(spot.y)) return;
        if (!transition.FastTravelToWorld(spot + Vector3.up * .1f, Quaternion.identity)) return;
        startedAt = -1;
        Debug.Log($"Play di Pulau C: player dipindah ke {spot}.");
    }
}
