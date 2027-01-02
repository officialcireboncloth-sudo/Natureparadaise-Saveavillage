using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
/// <summary>
/// Kamera top-down yang mengikuti player secara halus, menyesuaikan framing untuk aspect ratio
/// layar kecil, dan menyediakan impulse ringan untuk feedback tool.
/// </summary>
public sealed partial class TopDownCameraFollow : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] Transform target;
    [SerializeField] Vector3 focusOffset = new Vector3(0f, .75f, 0f);

    [Header("Top Down Framing")]
    [Tooltip("Sudut dasar scene / interior. Di luar memakai Outdoor Pitch; marker Barn/Coop tetap dapat mengganti sudut interior.")]
    [SerializeField, Range(35f, 75f)] float pitch = 55f;
    [SerializeField, Range(-180f, 180f)] float yaw;
    [SerializeField, Min(1f)] float distance = 15f;
    [Tooltip("Ruang aman di atas terrain untuk bidang depan kamera saat zoom. Tidak mengubah ukuran atau sudut pandang.")]
    [SerializeField, Min(.25f)] float terrainClipClearance = 2f;

    [Header("Outdoor Framing")]
    [Tooltip("Sudut kamera di luar saja. Nilai lebih kecil memperlihatkan tanaman dari samping dengan lebih jelas.")]
    [SerializeField, Range(25f, 75f)] float outdoorPitch = 30f;
    [Tooltip("Putaran horizontal tambahan untuk menyelaraskan kamera dengan layout outdoor.")]
    [SerializeField, Range(-180f, 180f)] float outdoorYawOffset;
    [Tooltip("Batas zoom terdekat di luar. Level zoom dan framing interior tetap memakai nilai scene semula.")]
    [SerializeField, Min(1f)] float outdoorMinimumZoomSize = 4.25f;

    [Header("Player Zoom")]
    [SerializeField] bool allowPlayerZoom = true;
    [Tooltip("Pilihan Camera Size. Mouse wheel atau pinch dua jari berpindah satu level.")]
    [SerializeField] float[] zoomLevels = { 5f, 6.5f, 8f };
    [SerializeField, Min(10f)] float mobilePinchStepPixels = 65f;

    [Header("Screen Adaptation")]
    [Tooltip("Jika aktif, level zoom diperluas pada layar sempit agar area horizontal tetap nyaman.")]
    [SerializeField] bool adaptSizeToNarrowScreens;
    [Tooltip("Aspect ratio acuan sebelum pandangan mulai diperluas pada layar yang lebih sempit.")]
    [SerializeField, Min(0.1f)] float referenceAspect = 16f / 9f;
    [Tooltip("Batas maksimum Size ketika adaptasi layar sempit diaktifkan.")]
    [SerializeField, Min(1f)] float maximumOrthographicSize = 9f;

    [Header("Follow")]
    [SerializeField, Min(0f)] float smoothTime = 0.15f;
    [SerializeField, Min(0.1f)] float maximumFollowSpeed = 60f;
    [Tooltip("Kehalusan naik turun kamera. Lebih besar = tonjolan tanah dan langkah kuda makin tidak terasa.")]
    [SerializeField, Min(0f)] float verticalSmoothTime = 0.6f;
    [SerializeField] bool snapToTargetOnEnable = true;

    Camera cachedCamera;
    Vector3 focus;
    float heightVelocity, viewDistance, distanceVelocity;
    Vector2 followVelocity;
    Transform mountParent;
    PersonalAnimal mount;
    int cachedScreenWidth = -1;
    int cachedScreenHeight = -1;
    float baseOrthographicSize;
    float sceneOrthographicSize;
    float sceneFarClipPlane;
    bool projectionInInterior;
    float nextGroundProbeTime, sampledSize, sampledAspect;
    Vector3 sampledFocus;
    float highestGround, lowestGround;
    bool hasGroundProbe;
    int sampledTerrainScene=int.MinValue;
    float pinchAccumulator;
    int zoomIndex;
    float impulseRemaining;
    float impulseDuration;
    float impulseStrength;

    /// <summary>The smoothed point the picture is centred on.</summary>
    public Vector3 Focus => focus;
    public Transform Target => target;
    public int ZoomIndex => zoomIndex;
    public float CurrentZoomSize => baseOrthographicSize;
    public float Pitch => pitch;
    public float Yaw => yaw;
    public float FollowDistance => distance;
    public float CurrentPitch => IsInterior ? pitch : outdoorPitch;

    bool IsInterior => SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
    float ZoomSize(int index, bool interior) => index == 0 && !interior
        ? Mathf.Min(zoomLevels[index], Mathf.Max(1f, outdoorMinimumZoomSize))
        : zoomLevels[index];

    const string ZoomPreferenceKey = "NatureParadise.CameraZoomLevel";

    void Awake()
    {
        cachedCamera = GetComponent<Camera>();
        sceneOrthographicSize = Mathf.Max(0.01f, cachedCamera.orthographicSize);
        sceneFarClipPlane = cachedCamera.farClipPlane;
        EnsureZoomLevels();
        zoomIndex = PlayerPrefs.HasKey(ZoomPreferenceKey)
            ? Mathf.Clamp(PlayerPrefs.GetInt(ZoomPreferenceKey), 0, zoomLevels.Length - 1)
            : FindClosestZoomLevel(sceneOrthographicSize);
        baseOrthographicSize = ZoomSize(zoomIndex, IsInterior);
        ApplyFixedRotation();
        RefreshProjection(true);
    }

    void OnDisable()
    {
        if (thirdPerson) LeaveThirdPerson();
        // Mengembalikan nilai scene agar Enter Play Mode tanpa domain reload tidak meninggalkan
        // ukuran hasil adaptasi di Inspector setelah Play dihentikan.
        if (cachedCamera != null && sceneOrthographicSize > 0f)
        {
            cachedCamera.orthographicSize = sceneOrthographicSize;
            if(sceneFarClipPlane>0f)cachedCamera.farClipPlane=sceneFarClipPlane;
        }
    }

    void OnEnable()
    {
        ResetFollow();
        // Interior cameras replace this transform and projection while follow is disabled.
        ApplyFixedRotation();
        RefreshProjection(true);

        if (snapToTargetOnEnable && target != null)
            SnapToTarget();
    }

    void Update()
    {
        if (GameplayPauseMenu.BlocksGameplayInput) return;
        SwitchView();
        if (!allowPlayerZoom || zoomLevels == null || zoomLevels.Length == 0)
            return;

        if (Input.touchCount >= 2)
        {
            Touch first = Input.GetTouch(0);
            Touch second = Input.GetTouch(1);
            Vector2 firstPrevious = first.position - first.deltaPosition;
            Vector2 secondPrevious = second.position - second.deltaPosition;
            pinchAccumulator += Vector2.Distance(first.position, second.position) -
                                Vector2.Distance(firstPrevious, secondPrevious);

            while (Mathf.Abs(pinchAccumulator) >= mobilePinchStepPixels)
            {
                if (pinchAccumulator > 0f)
                {
                    ZoomIn();
                    pinchAccumulator -= mobilePinchStepPixels;
                }
                else
                {
                    ZoomOut();
                    pinchAccumulator += mobilePinchStepPixels;
                }
            }
            return;
        }

        pinchAccumulator = 0f;
        float wheel = Input.mouseScrollDelta.y * Mathf.Lerp(.2f, 2f, GameplayUISettings.Current.cameraSensitivity);
        wheelAccumulator += wheel;
        while (wheelAccumulator >= 1f) { ZoomIn(); wheelAccumulator -= 1f; }
        while (wheelAccumulator <= -1f) { ZoomOut(); wheelAccumulator += 1f; }
    }
    float wheelAccumulator;

    /// <summary>A place with a view asks for a wider picture: x adds to the zoom size, y lifts the picture (metres).</summary>
    public static Vector2 Vista;
    /// <summary>A short scene comes nearer: taken off the zoom size (metres); 0 when nothing is shown.</summary>
    public static float Near;
    float near, nearVelocity;
    Vector2 vista, vistaVelocity;
    float plainSize;

    void LateUpdate()
    {
        if (GameplayPauseMenu.IsOpen) { ReleaseCursor(); return; }
        if (ThirdPersonFrame()) return;
        RefreshProjection(false);

        if (target == null)
            return;

        if (Time.deltaTime > 0f) vista = Vector2.SmoothDamp(vista, IsInterior ? Vector2.zero : Vista, ref vistaVelocity, .9f);
        // While time stands still a smoothing step would divide by nothing.
        if (Time.deltaTime > 0f) near = Mathf.SmoothDamp(near, IsInterior ? 0f : Near, ref nearVelocity, .35f);
        if (!IsInterior && plainSize > 0f) cachedCamera.orthographicSize = Mathf.Max(2f, plainSize + vista.x - near);
        Vector3 wanted = FocusPoint();
        if (smoothTime <= 0f)
        {
            SnapToTarget();
            ApplyImpulseOffset();
            return;
        }

        float dt = Time.deltaTime;
        Vector2 flat = FollowEvenly(new Vector2(focus.x, focus.z), new Vector2(wanted.x, wanted.z), dt);
        // Height is followed more softly than the way ahead: bumps and hoof beats must not shake the picture. Real climbs
        // and falls are caught up with sooner, so the player never leaves the middle of the screen.
        float gap = Mathf.Abs(wanted.y - focus.y);
        float ease = Mathf.Lerp(verticalSmoothTime, Mathf.Min(smoothTime, verticalSmoothTime), Mathf.InverseLerp(1.3f, 4f, gap));
        focus = new Vector3(flat.x, Mathf.SmoothDamp(focus.y, wanted.y, ref heightVelocity, ease, maximumFollowSpeed, dt), flat.y);

        // Retreat along the view ray immediately when zoom widens, come back gently. Orthographic screen framing
        // is unchanged, and smoothing cannot expose the sea underneath clipped foreground terrain.
        float safe = SafeFollowDistance(focus);
        // A little too far does no harm; going to and fro with every hump of the ground makes the shadows swim.
        if (safe > viewDistance) { viewDistance = safe + .75f; distanceVelocity = 0f; }
        else if (safe < viewDistance - 4f || distanceVelocity < -.05f) viewDistance = Mathf.SmoothDamp(viewDistance, safe + .75f, ref distanceVelocity, .9f, maximumFollowSpeed, dt);
        transform.position = focus - transform.forward * viewDistance + transform.up * vista.y;
        ApplyImpulseOffset();
    }

    Vector2 lastWanted;
    bool hasLastWanted;

    /// <summary>A soft spring that is worked out exactly for the time a frame took, with the target moving on meanwhile. At an even
    /// running speed the player keeps the same place on the screen, also when one frame takes longer than the next.</summary>
    Vector2 FollowEvenly(Vector2 at, Vector2 wanted, float dt)
    {
        Vector2 before = hasLastWanted ? lastWanted : wanted; lastWanted = wanted; hasLastWanted = true;
        if (dt < .0001f) return at;
        // Teleports are not run after.
        if ((wanted - before).sqrMagnitude > 9f) before = wanted;
        float w = 2f / Mathf.Max(.01f, smoothTime); Vector2 going = (wanted - before) / dt, lag = going * (2f / w);
        Vector2 rest = at - before + lag, drive = followVelocity - going + w * rest; float fade = Mathf.Exp(-w * dt);
        Vector2 left = (rest + drive * dt) * fade;
        followVelocity = going + (drive - w * (rest + drive * dt)) * fade;
        return wanted - lag + left;
    }

    void ResetFollow()
    {
        hasLastWanted = false;
        followVelocity = Vector2.zero;
        heightVelocity = distanceVelocity = 0f;
    }

    void SnapToTarget()
    {
        if (thirdPerson) { focus = FocusPoint(); lookYaw = target.eulerAngles.y; return; }
        focus = FocusPoint();
        viewDistance = SafeFollowDistance(focus);
        transform.position = focus - transform.forward * viewDistance;
    }

    /// <summary>What the camera looks at. A rider hangs on the spine bone of the horse, which bounces with every stride:
    /// then the horse itself is followed, not the saddle.</summary>
    Vector3 FocusPoint()
    {
        Transform parent = target.parent;
        if (parent != mountParent)
        {
            mountParent = parent;
            mount = parent != null ? target.GetComponentInParent<PersonalAnimal>() : null;
        }
        return (mount != null ? mount.transform.position + Vector3.up * .4f : target.position) + focusOffset;
    }

    /// <summary>Mengganti target kamera dan opsional langsung memindahkan framing tanpa smoothing.</summary>
    public void SetTarget(Transform newTarget, bool snapImmediately = true)
    {
        target = newTarget;
        RefreshProjection(true);
        hasGroundProbe = false;
        ResetFollow();

        if (snapImmediately && target != null)
            SnapToTarget();
    }

    /// <summary>Mengganti framing per scene tanpa menulis nilai prefab kamera dunia.</summary>
    public void SetFraming(float nextPitch,float nextYaw,float nextDistance,bool snapImmediately=true)
    {
        pitch=Mathf.Clamp(nextPitch,35f,75f);
        yaw=Mathf.Repeat(nextYaw+180f,360f)-180f;
        distance=Mathf.Max(1f,nextDistance);
        hasGroundProbe=false;
        RefreshProjection(true);
        ResetFollow();
        if(snapImmediately && target!=null) SnapToTarget();
    }

    /// <summary>Zoom mendekat satu tingkat. Bisa dipanggil tombol UI mobile.</summary>
    public void ZoomIn() => SetZoomIndex(zoomIndex - 1);

    /// <summary>Zoom menjauh satu tingkat. Bisa dipanggil tombol UI mobile.</summary>
    public void ZoomOut() => SetZoomIndex(zoomIndex + 1);

    /// <summary>Another zoom for a while (the arena); the choice of the player is not touched.</summary>
    public void LookFrom(int index)
    {
        EnsureZoomLevels();
        zoomIndex = Mathf.Clamp(index, 0, zoomLevels.Length - 1);
        baseOrthographicSize = ZoomSize(zoomIndex, IsInterior);
        RefreshProjection(true);
    }

    /// <summary>Memilih tingkat zoom dan menyimpan pilihan player.</summary>
    public void SetZoomIndex(int index)
    {
        EnsureZoomLevels();
        int next = Mathf.Clamp(index, 0, zoomLevels.Length - 1);
        float size = ZoomSize(next, IsInterior);
        if (next == zoomIndex && Mathf.Approximately(baseOrthographicSize, size))
            return;

        zoomIndex = next;
        baseOrthographicSize = size;
        PlayerPrefs.SetInt(ZoomPreferenceKey, zoomIndex);
        RefreshProjection(true);
    }

    /// <summary>Menambahkan camera impulse ringan untuk feedback tool atau impact.</summary>
    public void AddImpulse(float strength = 0.08f, float duration = 0.12f)
    {
        if (GameplayPauseMenu.IsOpen || GameplayUISettings.Current.reduceCameraMotion) return;
        impulseStrength = Mathf.Max(impulseStrength, Mathf.Max(0f, strength));
        impulseDuration = Mathf.Max(0.01f, duration);
        impulseRemaining = impulseDuration;
    }

    void ApplyImpulseOffset()
    {
        if (impulseRemaining <= 0f || impulseStrength <= 0f)
            return;

        impulseRemaining = Mathf.Max(0f, impulseRemaining - Time.unscaledDeltaTime);
        float fade = impulseRemaining / impulseDuration;
        Vector2 random = Random.insideUnitCircle * impulseStrength * fade;
        transform.position += transform.right * random.x + transform.up * random.y;
    }

    float SafeFollowDistance(Vector3 focus)
    {
        float size=cachedCamera.orthographicSize,aspect=cachedCamera.aspect;
        float sine=Mathf.Max(.1f,Mathf.Sin(CurrentPitch*Mathf.Deg2Rad));
        float cosine=Mathf.Cos(CurrentPitch*Mathf.Deg2Rad);
        var transition=SceneTransitionManager.Instance;
        bool interiorTerrain=transition!=null&&transition.IsInsideInterior;
        int terrainScene=interiorTerrain
            ? SceneManager.GetSceneByName(transition.CurrentInteriorSceneName).handle : -1;
        if(!hasGroundProbe||Time.unscaledTime>=nextGroundProbeTime||
            terrainScene!=sampledTerrainScene||(focus-sampledFocus).sqrMagnitude>=1f||!Mathf.Approximately(size,sampledSize)||!Mathf.Approximately(aspect,sampledAspect))
        {
            // Cache nine terrain samples between zoom/movement changes and the .15-second refresh.
            var terrains=Terrain.activeTerrains;highestGround=lowestGround=focus.y;
            Vector3 forward=Vector3.ProjectOnPlane(transform.forward,Vector3.up).normalized;
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
            {
                Vector3 point=focus+transform.right*(x*size*aspect)+forward*(z*size/sine);
                foreach(var terrain in terrains)
                {
                    // Additive rooms may be below the world. Outdoor terrain must not push their camera above the room.
                    if(interiorTerrain&&terrain.gameObject.scene.handle!=terrainScene)continue;
                    if(terrain.terrainData==null)continue;
                    Vector3 local=point-terrain.transform.position,extent=terrain.terrainData.size;
                    if(local.x<0||local.z<0||local.x>extent.x||local.z>extent.z)continue;
                    float height=terrain.SampleHeight(point)+terrain.transform.position.y;
                    highestGround=Mathf.Max(highestGround,height);lowestGround=Mathf.Min(lowestGround,height);
                }
            }
            sampledFocus=focus;sampledSize=size;sampledAspect=aspect;nextGroundProbeTime=Time.unscaledTime+.15f;hasGroundProbe=true;
            sampledTerrainScene=terrainScene;
        }
        float safeDistance=Mathf.Max(distance,cachedCamera.nearClipPlane+
            (highestGround-focus.y+size*cosine+terrainClipClearance)/sine);
        if(!interiorTerrain)safeDistance=Mathf.Max(safeDistance,HighFalls.Clearance(focus,transform.forward));
        float farthestGround=safeDistance+(size*cosine+Mathf.Max(0,focus.y-lowestGround))/sine+5f;
        cachedCamera.farClipPlane=Mathf.Max(sceneFarClipPlane>0?sceneFarClipPlane:cachedCamera.farClipPlane,farthestGround);
        return safeDistance;
    }

    void ApplyFixedRotation()
    {
        if (thirdPerson) return;
        bool interior = IsInterior;
        transform.rotation = Quaternion.Euler(
            interior ? pitch : outdoorPitch,
            interior ? yaw : yaw + outdoorYawOffset,
            0f);
    }

    void RefreshProjection(bool force)
    {
        if (thirdPerson) return;
        int screenWidth = Screen.width;
        int screenHeight = Screen.height;
        bool interior = IsInterior;

        if (!force &&
            screenWidth == cachedScreenWidth &&
            screenHeight == cachedScreenHeight &&
            interior == projectionInInterior)
        {
            return;
        }

        cachedScreenWidth = screenWidth;
        cachedScreenHeight = screenHeight;
        projectionInInterior = interior;
        baseOrthographicSize = ZoomSize(zoomIndex, interior);
        ApplyFixedRotation();

        if (cachedCamera == null)
            cachedCamera = GetComponent<Camera>();

        cachedCamera.orthographic = true;

        float adjustedSize = baseOrthographicSize;
        if (adaptSizeToNarrowScreens && screenHeight > 0)
        {
            float currentAspect = (float)screenWidth / screenHeight;
            if (currentAspect > 0f && currentAspect < referenceAspect)
                adjustedSize *= referenceAspect / currentAspect;
        }

        cachedCamera.orthographicSize = adaptSizeToNarrowScreens
            ? Mathf.Min(adjustedSize, Mathf.Max(baseOrthographicSize, maximumOrthographicSize))
            : adjustedSize;
        plainSize = cachedCamera.orthographicSize;
        hasGroundProbe=false;
    }

    void EnsureZoomLevels()
    {
        if (zoomLevels == null || zoomLevels.Length == 0)
            zoomLevels = new[] { 5f, 6.5f, 8f };
        for (int i = 0; i < zoomLevels.Length; i++)
            zoomLevels[i] = Mathf.Max(1f, zoomLevels[i]);
    }

    int FindClosestZoomLevel(float size)
    {
        int closest = 0;
        float difference = Mathf.Abs(ZoomSize(0, IsInterior) - size);
        for (int i = 1; i < zoomLevels.Length; i++)
        {
            float candidate = Mathf.Abs(ZoomSize(i, IsInterior) - size);
            if (candidate >= difference) continue;
            closest = i;
            difference = candidate;
        }
        return closest;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        EnsureZoomLevels();
        mobilePinchStepPixels = Mathf.Max(10f, mobilePinchStepPixels);
        maximumOrthographicSize = Mathf.Max(1f, maximumOrthographicSize);
        outdoorPitch = Mathf.Clamp(outdoorPitch, 25f, 75f);
        outdoorMinimumZoomSize = Mathf.Max(1f, outdoorMinimumZoomSize);

        if (!isActiveAndEnabled)
            return;

        cachedCamera = GetComponent<Camera>();
        cachedCamera.orthographic = true;
        hasGroundProbe=false;
        ApplyFixedRotation();

        if (!Application.isPlaying && target != null)
            SnapToTarget();
    }
#endif
}
