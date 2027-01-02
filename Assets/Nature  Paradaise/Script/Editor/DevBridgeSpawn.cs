using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only test helper: while "Nature Paradise/Debug/Play Near Test Bridge" is ticked, pressing Play puts the
// player on the bank at one end of the trial bridge (Jembatan_03_Akses_Sapi), facing it, a few seconds after the
// game has loaded (after save data and spawn have placed the player). Builds and normal play are untouched.
[InitializeOnLoad]
internal static class DevBridgeSpawn
{
    private const string MenuPath = "Nature Paradise/Debug/Play Near Test Bridge";
    private const string EnabledKey = "NatureParadise.DevBridgeSpawn";
    private const string BridgeName = "Jembatan_03_Akses_Sapi";
    private const double Delay = 4.0;
    private static double startedAt = -1;

    static DevBridgeSpawn()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            startedAt = change == PlayModeStateChange.EnteredPlayMode && Enabled && !PulauPrototipe.IsOpen ? EditorApplication.timeSinceStartup : -1;
        };
        EditorApplication.update += Tick;
    }

    private static bool Enabled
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

    private static void Tick()
    {
        if (startedAt < 0 || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup - startedAt < Delay) return;
        startedAt = -1;
        if (DevLakeSpawn.Enabled || DevWildSpawn.Enabled) return; // "Play di Danau" wins over the bridge spawn.
        MoveNear(BridgeName);
    }

    // Puts the player on the bank 3 m past one end of the named bridge, facing it.
    internal static void MoveNear(string bridgeName)
    {
        Transform bridge = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == bridgeName);
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (bridge == null || player == null) { Debug.LogWarning("Play Near Test Bridge: bridge or player not found."); return; }

        var deck = bridge.GetComponents<BoxCollider>().OrderByDescending(b => b.size.x * b.size.z).First();
        Vector3 scale = bridge.lossyScale;
        Vector3 centre = bridge.TransformPoint(deck.center);
        Vector3 spot = bridge.TransformPoint(deck.center + Vector3.forward * (deck.size.z * 0.5f + 3f / scale.z));
        Terrain under = Terrain.activeTerrains.FirstOrDefault(t =>
        {
            Vector3 p = t.GetPosition(), s = t.terrainData.size;
            return spot.x >= p.x && spot.x <= p.x + s.x && spot.z >= p.z && spot.z <= p.z + s.z;
        });
        if (under != null) spot.y = under.SampleHeight(spot) + under.GetPosition().y + 0.05f;

        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;
        player.transform.position = spot;
        Vector3 look = Vector3.ProjectOnPlane(centre - spot, Vector3.up);
        if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);
        if (controller != null) controller.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        Debug.Log($"Play Near Test Bridge: player moved to {spot} by {bridgeName}.");
    }
}
