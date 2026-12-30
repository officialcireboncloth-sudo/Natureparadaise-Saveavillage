using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The third person view of the same camera (outdoors only): behind the player, in perspective, turned with the mouse
/// (hold the right button, or while aiming a weapon) or by dragging on the right half of a phone screen. It swings back
/// behind the player while walking and never goes through the ground, houses or trunks.
/// Which view is used is the "Kamera" setting: 0 = from above, 1 = third person, 2 = third person only while a hunting
/// weapon is in the hand. Z switches between above and third person.
/// </summary>
public sealed partial class TopDownCameraFollow
{
    const KeyCode ViewKey = KeyCode.Z;
    const float ThirdFieldOfView = 55f, AimFieldOfView = 40f, NearPlane = .12f, FarPlane = 260f, ProbeRadius = .2f;
    static readonly float[] ThirdDistances = { 2.7f, 3.7f, 5f };

    float lookYaw, lookPitch = 14f, boom, boomVelocity, aimBlend, sinceLook, sceneNearClipPlane = -1f;
    bool thirdPerson, lockedCursor;
    int lookFinger = -1;
    PlayerController walker;
    readonly RaycastHit[] boomHits = new RaycastHit[12];

    /// <summary>True while the picture is the third person view.</summary>
    public static bool ThirdPersonActive { get; private set; }

    static bool WantsThirdPerson => GameplayUISettings.Current.cameraView switch
    {
        1 => true,
        2 => HuntingWeapons.Equipped,
        _ => false
    };

    /// <summary>Test helper: turns the third person view to a compass angle and pitch.</summary>
    public void DebugLook(float yaw, float pitchAngle) { lookYaw = yaw; lookPitch = pitchAngle; sinceLook = 0f; }

    void SwitchView()
    {
        if (!GameplayInput.GetKeyDown(ViewKey) || IsInterior) return;
        var settings = GameplayUISettings.Current;
        settings.cameraView = settings.cameraView == 1 ? 0 : 1;
        settings.SaveOnly();
        GameplayInfoPanel.Notify(settings.cameraView == 1 ? "Kamera: third person · tahan klik kanan untuk menoleh" : "Kamera: dari atas", 2.5f);
    }

    /// <summary>Follows the setting. True when this frame is drawn by the third person view.</summary>
    bool ThirdPersonFrame()
    {
        bool want = WantsThirdPerson && !IsInterior && target != null;
        if (want != thirdPerson)
        {
            thirdPerson = ThirdPersonActive = want;
            if (want)
            {
                if (sceneNearClipPlane < 0f) sceneNearClipPlane = cachedCamera.nearClipPlane;
                walker = target.GetComponentInParent<PlayerController>();
                lookYaw = target.eulerAngles.y;
                lookPitch = 14f;
                boom = ThirdDistances[Mathf.Clamp(zoomIndex, 0, 2)];
                sinceLook = aimBlend = boomVelocity = 0f;
                focus = FocusPoint();
                ResetFollow();
            }
            else LeaveThirdPerson();
        }
        if (!want) return false;
        ThirdPersonView(Time.deltaTime);
        return true;
    }

    void LeaveThirdPerson()
    {
        thirdPerson = ThirdPersonActive = false;
        ReleaseCursor();
        if (cachedCamera == null) return;
        if (sceneNearClipPlane >= 0f) cachedCamera.nearClipPlane = sceneNearClipPlane;
        cachedCamera.ResetProjectionMatrix();
        hasGroundProbe = false;
        ApplyFixedRotation();
        RefreshProjection(true);
        if (target != null) SnapToTarget();
    }

    void ReleaseCursor()
    {
        if (!lockedCursor) return;
        lockedCursor = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Look(float dt)
    {
        float speed = Mathf.Lerp(.5f, 2f, GameplayUISettings.Current.cameraSensitivity) * Mathf.Lerp(1f, AimFieldOfView / ThirdFieldOfView * .55f, aimBlend);
        Vector2 turn = Vector2.zero;
        bool blocked = GameplayInput.BlocksMovement;
        bool wantsMouse = !blocked && Input.touchCount == 0 && (HuntingWeapons.Aiming || Input.GetMouseButton(1));
        if (wantsMouse != lockedCursor && !Application.isMobilePlatform)
        {
            if (!wantsMouse) ReleaseCursor();
            else if (Application.isFocused)
            {
                lockedCursor = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
        if (wantsMouse) turn = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * (1.3f * speed);

        // One finger on the right half, not started on a button.
        bool found = false;
        for (int i = 0; !blocked && i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began && lookFinger < 0 && touch.position.x > Screen.width * .42f &&
                (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject(touch.fingerId) || HuntingWeapons.FingerOnButton(touch.position)))
                lookFinger = touch.fingerId;
            if (touch.fingerId != lookFinger) continue;
            found = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
            turn = touch.deltaPosition * (170f / Mathf.Max(1, Screen.height) * speed);
        }
        if (!found) lookFinger = -1;

        lookYaw += turn.x;
        lookPitch = Mathf.Clamp(lookPitch - turn.y, -28f, 62f);
        sinceLook = turn.sqrMagnitude > .0001f || wantsMouse ? 0f : sinceLook + dt;

        // Swings back behind the walker a moment after the last look, slower when they come towards the camera.
        if (walker == null || HuntingWeapons.Aiming || sinceLook < 1.1f) return;
        Vector3 going = mount != null ? mount.transform.forward : walker.PlanarVelocity;
        going.y = 0f;
        if (mount == null && going.magnitude < .4f) return;
        float want = Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg, off = Mathf.DeltaAngle(lookYaw, want);
        float ease = Mathf.Abs(off) > 130f ? 0f : 1.6f * Mathf.Clamp01(sinceLook - 1.1f);
        lookYaw += off * (1f - Mathf.Exp(-ease * dt));
        lookPitch = Mathf.Lerp(lookPitch, 14f, 1f - Mathf.Exp(-.5f * ease * dt));
    }

    void ThirdPersonView(float dt)
    {
        Look(dt);
        aimBlend = Mathf.MoveTowards(aimBlend, HuntingWeapons.Aiming ? 1f : 0f, dt / .22f);
        float aim = Mathf.SmoothStep(0f, 1f, aimBlend);
        cachedCamera.orthographic = false;
        cachedCamera.fieldOfView = Mathf.Lerp(ThirdFieldOfView, AimFieldOfView, aim);
        cachedCamera.nearClipPlane = NearPlane;
        cachedCamera.farClipPlane = FarPlane;

        // The walk is followed at once sideways and softly up and down, as in the view from above.
        Vector3 wanted = FocusPoint() + Vector3.up * (mount != null ? .75f : .42f);
        if ((wanted - focus).sqrMagnitude > 100f) { focus = wanted; ResetFollow(); }
        Vector2 flat = Vector2.SmoothDamp(new Vector2(focus.x, focus.z), new Vector2(wanted.x, wanted.z), ref followVelocity, .05f, 200f, dt);
        focus = new Vector3(flat.x, Mathf.SmoothDamp(focus.y, wanted.y, ref heightVelocity, .14f, 200f, dt), flat.y);

        Quaternion turn = Quaternion.Euler(lookPitch, lookYaw, 0f);
        Vector3 pivot = focus + turn * Vector3.right * Mathf.Lerp(.28f, .5f, aim) + Vector3.up * (.12f * aim);
        float length = Mathf.Lerp(ThirdDistances[Mathf.Clamp(zoomIndex, 0, 2)] + (mount != null ? 1.6f : 0f), 1.75f, aim);
        float free = FreeLength(focus, pivot, turn * Vector3.back, length);
        // In at once when something is in the way, out again gently.
        if (free < boom) { boom = free; boomVelocity = 0f; }
        else boom = Mathf.SmoothDamp(boom, free, ref boomVelocity, .22f, 200f, dt);
        Vector3 at = pivot + turn * Vector3.back * boom;
        float ground = FishingWaterSurface.GroundHeight(at);
        if (!float.IsNegativeInfinity(ground)) at.y = Mathf.Max(at.y, ground + .3f);
        if (FishingWaterSurface.TrySample(at, out float surface, out _)) at.y = Mathf.Max(at.y, surface + .25f);
        transform.SetPositionAndRotation(at, turn);
        ApplyImpulseOffset();
    }

    float FreeLength(Vector3 centre, Vector3 pivot, Vector3 back, float length)
    {
        float free = length;
        int hits = Physics.SphereCastNonAlloc(pivot, ProbeRadius, back, boomHits, length, ~(1 << 2), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            RaycastHit hit = boomHits[i];
            // People and animals do not push the camera about.
            if (hit.distance <= 0f || hit.collider is CharacterController || hit.rigidbody != null || hit.transform.IsChildOf(target.root)) continue;
            free = Mathf.Min(free, hit.distance);
        }
        return Mathf.Max(.45f, free);
    }
}
