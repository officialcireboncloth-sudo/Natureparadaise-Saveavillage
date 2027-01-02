using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The mouse as a hand: where the cursor touches the ground beside the player. Tools are aimed there while the mouse is in use,
/// and at what lies before the player as soon as the player walks on.
/// </summary>
public static class ToolPointer
{
    /// <summary>How far from the player a click still means that very spot; farther away it only gives the direction.</summary>
    public const float Reach = 3.4f;
    static readonly RaycastHit[] hits = new RaycastHit[24];
    static Vector3 lastScreen;
    static float usedAt = -10f;
    static int frame = -1;
    static bool found;
    static Vector3 ground;

    /// <summary>For tests: a point on the ground instead of the mouse.</summary>
    public static Vector3? DebugPoint;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { usedAt = -10f; frame = -1; found = false; DebugPoint = null; }

    static bool OverInterface => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    /// <summary>The ground under the cursor, when the mouse has been moved or pressed in the last seconds and is not over a menu.</summary>
    public static bool TryGround(Transform player, out Vector3 point)
    {
        point = default;
        if (DebugPoint.HasValue) { point = DebugPoint.Value; return true; }
        if (Application.isMobilePlatform || Input.touchCount > 0 || !Input.mousePresent || player == null) return false;
        if (frame != Time.frameCount) { frame = Time.frameCount; Look(player); }
        point = ground;
        return found;
    }

    static void Look(Transform player)
    {
        found = false;
        Vector3 screen = Input.mousePosition;
        if ((screen - lastScreen).sqrMagnitude > 4f || Input.GetMouseButton(0)) usedAt = Time.unscaledTime;
        lastScreen = screen;
        if (Time.unscaledTime - usedAt > 4f || Cursor.lockState == CursorLockMode.Locked || OverInterface) return;
        if (screen.x < 0f || screen.y < 0f || screen.x > Screen.width || screen.y > Screen.height) return;
        Camera view = Camera.main;
        if (view == null) return;
        Ray ray = view.ScreenPointToRay(screen);
        // The level the player stands on: bushes, houses and rocks before it must not catch the cursor.
        var level = new Plane(Vector3.up, player.position);
        if (!level.Raycast(ray, out float far)) return;
        ground = ray.GetPoint(far);
        // Sloping ground: take the land itself when it is near that level.
        int count = Physics.RaycastNonAlloc(ray, hits, far + 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (hits[i].collider is TerrainCollider && Mathf.Abs(hits[i].point.y - player.position.y) < 1.5f) { ground = hits[i].point; break; }
        found = true;
    }
}
