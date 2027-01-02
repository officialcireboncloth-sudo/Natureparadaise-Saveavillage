using System.Linq;
using UnityEditor;
using UnityEngine;

// Editor-only test helper: while "Nature Paradise/Debug/Play di Danau" is ticked, pressing Play puts the player on the
// fishing platform of the mountain lake (Pulau C), facing the water, a few seconds after the game has loaded (after save
// data and spawn have placed the player). Takes priority over "Play Near Test Bridge". Builds and normal play are untouched.
[InitializeOnLoad]
internal static class DevLakeSpawn
{
    private const string MenuPath = "Nature Paradise/Debug/Play di Danau";
    private const string EnabledKey = "NatureParadise.DevLakeSpawn";
    private static readonly string[] StandNames = { "Pijakan_Mancing_Danau", "Dermaga Danau Pegunungan", "Tepi Danau" };
    private const string LakeName = "Danau_Pegunungan";
    private const double Delay = 4.0;
    private static double startedAt = -1;

    static DevLakeSpawn()
    {
        EditorApplication.playModeStateChanged += change =>
        {
            startedAt = change == PlayModeStateChange.EnteredPlayMode && Enabled && !PulauPrototipe.IsOpen ? EditorApplication.timeSinceStartup : -1;
        };
        EditorApplication.update += Tick;
    }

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

    private static void Tick()
    {
        if (DevHomeSpawn.Enabled || DevWildSpawn.Enabled) return; // "Play bangun di rumah" wins over the lake spawn.
        if (startedAt < 0 || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup - startedAt < Delay) return;
        startedAt = -1;
        MoveToLake();
    }

    internal static void MoveToLake()
    {
        Transform[] all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Transform stand = StandNames.Select(n => all.FirstOrDefault(t => t.name == n)).FirstOrDefault(t => t != null);
        Transform lake = all.FirstOrDefault(t => t.name == LakeName);
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (stand == null || player == null) { Debug.LogWarning("Play di Danau: pijakan danau atau player tidak ditemukan."); return; }

        Vector3 spot = BoundsOf(stand).center;
        Vector3 lakeCentre = lake != null ? BoundsOf(lake).center : spot + Vector3.forward;
        var controller = player.GetComponent<CharacterController>();
        // Stand on whatever is under the platform centre (deck, rock or terrain), ignoring the player itself and water triggers.
        var hits = Physics.RaycastAll(spot + Vector3.up * 20f, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => !h.collider.transform.IsChildOf(player.transform)).OrderBy(h => h.distance);
        if (hits.Any()) spot.y = hits.First().point.y + 0.05f;
        else
        {
            Terrain under = Terrain.activeTerrains.FirstOrDefault(t =>
            {
                Vector3 p = t.GetPosition(), s = t.terrainData.size;
                return spot.x >= p.x && spot.x <= p.x + s.x && spot.z >= p.z && spot.z <= p.z + s.z;
            });
            if (under != null) spot.y = under.SampleHeight(spot) + under.GetPosition().y + 0.05f;
        }

        if (controller != null) controller.enabled = false;
        player.transform.position = spot;
        Vector3 look = Vector3.ProjectOnPlane(lakeCentre - spot, Vector3.up);
        if (look.sqrMagnitude > 0.01f) player.transform.rotation = Quaternion.LookRotation(look);
        if (controller != null) controller.enabled = true;
        var follow = Object.FindFirstObjectByType<TopDownCameraFollow>();
        if (follow != null && follow.Target != null) follow.SetTarget(follow.Target, true);
        Debug.Log($"Play di Danau: player dipindah ke {spot} di {stand.name}.");
    }

    private static Bounds BoundsOf(Transform t)
    {
        var renderers = t.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(t.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }
}
