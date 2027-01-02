using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The Blue Polygon rope bridge is placed in Map straight from its FBX, which has no collider, so the player
/// fell through it. Its mesh is ~2M triangles and not CPU-readable in builds, so instead of a Mesh Collider
/// we build a light walkway at scene load: a chain of thin boxes that follows the sagging deck, plus low
/// invisible rails along both sides. The deck shape comes from <see cref="RopeBridgeProfile"/>, baked in the
/// editor from the mesh. Map.unity itself is not changed.
/// </summary>
public static class RopeBridgeColliders
{
    public const string ProfilePath = "World/RopeBridgeProfile";
    const float DeckThickness = 0.18f, RailHeight = 1.1f, RailThickness = 0.12f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        for (int i = 0; i < SceneManager.sceneCount; i++) Fix(SceneManager.GetSceneAt(i));
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Fix(scene);

    static void Fix(Scene scene)
    {
        if (!scene.isLoaded) return;
        RopeBridgeProfile profile = null;
        int built = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = filter.sharedMesh;
                if (mesh == null || !IsRopeBridge(filter.transform)) continue;
                if (filter.transform.Find("Rope Bridge Walkway") != null) continue;
                if (filter.TryGetComponent(out Collider existing) && existing.enabled) continue;
                profile ??= Resources.Load<RopeBridgeProfile>(ProfilePath);
                if (profile == null || profile.deckHeights == null || profile.deckHeights.Length < 2)
                {
#if UNITY_EDITOR
                    profile = RopeBridgeProfile.Compute(mesh.vertices, mesh.bounds);
#else
                    Debug.LogWarning("[RopeBridge] Profil jembatan belum dibuat; jembatan gantung tidak punya lantai.");
                    return;
#endif
                }
                Build(filter.transform, profile);
                built++;
            }
        if (built > 0) Debug.Log($"[RopeBridge] Lantai dan pagar dipasang pada {built} jembatan gantung.");
    }

    static bool IsRopeBridge(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.StartsWith("rope_bridge")) return true;
        return false;
    }

    static void Build(Transform bridge, RopeBridgeProfile p)
    {
        var walkway = new GameObject("Rope Bridge Walkway");
        walkway.transform.SetParent(bridge, false);
        walkway.layer = bridge.gameObject.layer;
        int n = p.deckHeights.Length;
        Vector3 Local(float along, float across, float height)
        {
            Vector3 v = Vector3.zero;
            v[p.lengthAxis] = along; v[p.widthAxis] = across; v.y = height;
            return v;
        }
        for (int i = 0; i < n - 1; i++)
        {
            float a0 = Mathf.Lerp(p.start, p.end, i / (float)(n - 1));
            float a1 = Mathf.Lerp(p.start, p.end, (i + 1) / (float)(n - 1));
            Vector3 w0 = bridge.TransformPoint(Local(a0, p.center, p.deckHeights[i]));
            Vector3 w1 = bridge.TransformPoint(Local(a1, p.center, p.deckHeights[i + 1]));
            Vector3 side = bridge.TransformPoint(Local(a0, p.center + p.halfWidth, p.deckHeights[i])) - w0;
            float width = side.magnitude * 2f;
            Vector3 forward = w1 - w0;
            float length = forward.magnitude;
            if (length < 0.001f || width < 0.01f) continue;
            Vector3 up = Vector3.Cross(forward, side).normalized;
            if (up.y < 0f) up = -up;
            Quaternion rotation = Quaternion.LookRotation(forward, up);
            Vector3 mid = (w0 + w1) * 0.5f;
            // Overlap the segments a little so there is no seam to catch on.
            Box(walkway.transform, "Deck", mid - up * (DeckThickness * 0.5f), rotation, new Vector3(width, DeckThickness, length * 1.08f));
            Vector3 right = rotation * Vector3.right;
            Box(walkway.transform, "Rail", mid + right * (width * 0.5f + RailThickness * 0.5f) + up * (RailHeight * 0.5f), rotation, new Vector3(RailThickness, RailHeight, length * 1.08f));
            Box(walkway.transform, "Rail", mid - right * (width * 0.5f + RailThickness * 0.5f) + up * (RailHeight * 0.5f), rotation, new Vector3(RailThickness, RailHeight, length * 1.08f));
        }
    }

    static void Box(Transform parent, string name, Vector3 worldCentre, Quaternion worldRotation, Vector3 worldSize)
    {
        // World-space child: the bridge has a non-uniform scale, so the boxes are not parented under its scale.
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        go.transform.SetPositionAndRotation(worldCentre, worldRotation);
        go.transform.SetParent(parent, true);
        Vector3 lossy = go.transform.lossyScale;
        var box = go.AddComponent<BoxCollider>();
        box.size = new Vector3(worldSize.x / Mathf.Max(1e-4f, Mathf.Abs(lossy.x)),
                               worldSize.y / Mathf.Max(1e-4f, Mathf.Abs(lossy.y)),
                               worldSize.z / Mathf.Max(1e-4f, Mathf.Abs(lossy.z)));
    }
}
