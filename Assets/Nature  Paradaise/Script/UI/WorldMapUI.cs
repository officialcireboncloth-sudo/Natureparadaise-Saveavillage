using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full map dan mini map berbagi WorldMapService. Tidak memakai kamera/RenderTexture:
/// background adalah satu sprite dan marker hanya diperbarui saat UI terlihat.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class WorldMapUI : MonoBehaviour
{
    static WorldMapUI instance;
    const float MapWidth = 1500f;
    const float MapHeight = 800f;

    [SerializeField] KeyCode toggleKey = KeyCode.M;
    [SerializeField] bool showMobileMapButton = true;

    readonly List<MarkerView> markerViews = new();
    Canvas canvas;
    GameObject safeRoot;
    GameObject fullPanel;
    RectTransform viewport;
    RectTransform mapContent;
    RectTransform playerMarker;
    RectTransform waypointMarker;
    MapFogOfWarGraphic fogGraphic;
    TMP_Text areaText;
    TMP_Text detailText;
    GameObject miniPanel;
    RectTransform miniViewport;
    RectTransform miniRotator;
    RectTransform miniContent;
    RawImage miniArtwork;
    RectTransform miniPlayer;
    RectTransform miniWaypoint;
    RectTransform miniWaypointArrow;
    RectTransform miniNorth;
    RectTransform waypointPointer;
    RectTransform waypointPointerArrow;
    TMP_Text waypointPointerText;
    RectTransform safeRect;
    const float MiniWidth = 250f;
    const float MiniHeight = 150f;
    const float MiniMetresAcross = 110f;
    const float ArrivalDistance = 3f;
    const int OpenSortingOrder = 900;
    const int ClosedSortingOrder = 445;
    RectTransform northArrow;
    GameObject waypointHud;
    RectTransform waypointHudArrow;
    TMP_Text waypointHudText;
    RectTransform waypointHudPill;
    GameObject mapButton;
    TMP_Text areaToast;
    CanvasGroup areaToastGroup;
    PlayerController lockedPlayer;
    float nextMarkerUpdate;
    float toastUntil;
    int builtMarkerRevision = -1;
    QuestService boundQuestService;
    bool showLocations = true;
    bool showNpcs = true;
    bool showQuests = true;
    MapFastTravelPointDefinition selectedFastTravel;
    GameObject fastTravelConfirmation;
    TMP_Text fastTravelConfirmationText;
    MapRegionDefinition focusedArea;

    public static bool IsOpen => instance != null && instance.fullPanel != null && instance.fullPanel.activeSelf;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        GameObject host = new("WorldMapUI_Runtime");
        instance = host.AddComponent<WorldMapUI>();
        DontDestroyOnLoad(host);
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        // Migrasi instance/prefab lama: P sekarang khusus Place Item, peta memakai M.
        if(toggleKey==KeyCode.P) toggleKey=KeyCode.M;
        instance = this;
        DontDestroyOnLoad(gameObject);
        BuildUI();
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void Start()
    {
        BindService();
        SetOpen(false);
        RefreshSceneVisibility();
    }

    void OnDestroy()
    {
        if (WorldMapService.Instance != null)
        {
            WorldMapService.Instance.AreaEntered -= HandleAreaEntered;
            WorldMapService.Instance.MapStateChanged -= HandleMapStateChanged;
            WorldMapService.Instance.FastTravelUnlocked -= HandleFastTravelUnlocked;
            WorldMapService.Instance.FogChanged -= HandleFogChanged;
        }
        if (boundQuestService != null) boundQuestService.QuestChanged -= HandleQuestChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SetModalLock(false);
        if (instance == this) instance = null;
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindService();
        RefreshSceneVisibility();
    }

    void RefreshSceneVisibility()
    {
        bool gameplay = !string.Equals(SceneManager.GetActiveScene().name, "MainMenu", System.StringComparison.OrdinalIgnoreCase);
        if (safeRoot != null) safeRoot.SetActive(gameplay);
        if (!gameplay) SetOpen(false);
    }

    void BindService()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service == null) return;
        service.AreaEntered -= HandleAreaEntered;
        service.MapStateChanged -= HandleMapStateChanged;
        service.FastTravelUnlocked -= HandleFastTravelUnlocked;
        service.FogChanged -= HandleFogChanged;
        service.AreaEntered += HandleAreaEntered;
        service.MapStateChanged += HandleMapStateChanged;
        service.FastTravelUnlocked += HandleFastTravelUnlocked;
        service.FogChanged += HandleFogChanged;
        if (boundQuestService != QuestService.Instance)
        {
            if (boundQuestService != null) boundQuestService.QuestChanged -= HandleQuestChanged;
            boundQuestService = QuestService.Instance;
            if (boundQuestService != null) boundQuestService.QuestChanged += HandleQuestChanged;
        }
        BuildMapLayout();
        RefreshMiniMapVisibility();
    }

    void Update()
    {
        if (safeRoot == null || !safeRoot.activeInHierarchy) return;
        if (GameplayInput.GetKeyDown(toggleKey))
        {
            if (IsOpen) SetOpen(false);
            else if (!WorldInteractionPrompt.IsSuppressed) SetOpen(true);
        }
        else if (IsOpen && GameplayInput.GetKeyDown(KeyCode.Escape)) SetOpen(false);

        if (areaToastGroup != null)
        {
            float remaining = toastUntil - Time.unscaledTime;
            areaToastGroup.alpha = Mathf.Clamp01(remaining > 0.35f ? 1f : remaining / 0.35f);
            areaToastGroup.gameObject.SetActive(remaining > 0f);
        }

        WorldMapService service = WorldMapService.Instance;
        if (service == null || (!IsOpen && !service.MiniMapEnabled) || Time.unscaledTime < nextMarkerUpdate) return;
        nextMarkerUpdate = Time.unscaledTime + Mathf.Max(0.05f, service.Definition.markerUpdateInterval);
        if (builtMarkerRevision != service.MarkerRevision) BuildMarkerViews();
        UpdateMarkers();
    }

    // Every frame: the mini map follows the player and turns with the game camera, and the waypoint is shown
    // in the world (a pin over the spot, or an arrow at the screen edge pointing to it) plus the top HUD strip.
    void LateUpdate()
    {
        WorldMapService service = WorldMapService.Instance;
        if (safeRoot == null || !safeRoot.activeInHierarchy || service == null) return;
        Transform player = service.Player;
        Camera view = Camera.main;
        float cameraYaw = view != null ? view.transform.eulerAngles.y : 0f;
        bool waypoint = service.WaypointIsOnCurrentMap && player != null;
        Vector3 target = waypoint ? WaypointWorld(service) : Vector3.zero;
        Vector3 delta = waypoint ? target - player.position : Vector3.zero;
        delta.y = 0f;

        if (waypoint && delta.magnitude <= ArrivalDistance)
        {
            string label = service.WaypointLabel;
            service.ClearWaypoint();
            ShowToast($"Sampai di tujuan: {label}", 2.6f);
            waypoint = false;
        }

        if (waypointHud != null)
        {
            waypointHud.SetActive(waypoint && !IsOpen);
            bool miniShown = miniPanel != null && miniPanel.activeSelf;
            ((RectTransform)waypointHud.transform).anchoredPosition = new Vector2(-28f, miniShown ? 26f + MiniHeight + 22f : 26f);
            if (waypoint)
            {
                // Bearing relative to the camera, so "up" on the arrow is "up" on the screen.
                float bearing = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                waypointHudArrow.localRotation = Quaternion.Euler(0f, 0f, -(bearing - cameraYaw));
                waypointHudText.text = $"{service.WaypointLabel}  <color=#8E6468>·</color>  {delta.magnitude:0} m";
            }
        }
        UpdateWaypointPointer(waypoint && !IsOpen, view, target, delta.magnitude);
        UpdateMiniMap(service, cameraYaw, waypoint);
    }

    Vector3 WaypointWorld(WorldMapService service)
    {
        Vector3 world = service.NormalizedToWorld(service.WaypointNormalized);
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 p = terrain.GetPosition(), s = terrain.terrainData.size;
            if (world.x < p.x || world.x > p.x + s.x || world.z < p.z || world.z > p.z + s.z) continue;
            world.y = terrain.SampleHeight(world) + p.y;
            return world;
        }
        if (service.Player != null) world.y = service.Player.position.y;
        return world;
    }

    void UpdateWaypointPointer(bool show, Camera view, Vector3 target, float distance)
    {
        if (waypointPointer == null) return;
        if (!show || view == null || safeRect == null) { waypointPointer.gameObject.SetActive(false); return; }
        waypointPointer.gameObject.SetActive(true);
        Vector3 screen = view.WorldToScreenPoint(target + Vector3.up * 2.2f);
        bool behind = screen.z < 0f;
        if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);
        // Keep the edge arrow inside a box clear of the HUD: status bars and clock at the top, mini map on the
        // right, hotbar at the bottom.
        float unit = canvas != null ? canvas.scaleFactor : 1f;
        Rect box = Rect.MinMaxRect(90f * unit, 190f * unit, Screen.width - 110f * unit, Screen.height - 170f * unit);
        bool onScreen = !behind && box.Contains(screen);
        Vector2 centre = box.center;
        Vector2 point = screen;
        if (!onScreen)
        {
            // Slide the point along the line from the box centre to the target until it meets the box edge.
            Vector2 dir = point - centre;
            if (dir.sqrMagnitude < 1f) dir = Vector2.up;
            float sx = box.width * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.x));
            float sy = box.height * 0.5f / Mathf.Max(0.001f, Mathf.Abs(dir.y));
            point = centre + dir * Mathf.Min(sx, sy);
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(safeRect, point, null, out Vector2 local);
        waypointPointer.anchorMin = waypointPointer.anchorMax = new Vector2(0.5f, 0.5f);
        waypointPointer.anchoredPosition = local;
        waypointPointerArrow.gameObject.SetActive(!onScreen);
        if (!onScreen)
        {
            Vector2 dir = point - centre;
            waypointPointerArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        }
        // Gentle bob so the pin catches the eye.
        waypointPointer.localScale = Vector3.one * (1f + Mathf.Sin(Time.unscaledTime * 4f) * 0.06f);
        waypointPointerText.text = $"{distance:0} m";
    }

    void UpdateMiniMap(WorldMapService service, float cameraYaw, bool waypoint)
    {
        if (miniPanel == null || !miniPanel.activeSelf || miniContent == null) return;
        float pixelsPerMetre = MiniWidth / MiniMetresAcross;
        Vector2 size;
        float turn;
        Vector2 playerPoint = service.PlayerNormalized;
        Color sea = service.Definition != null ? service.Definition.captureClearColor : service.CurrentBackgroundColor;
        Vector3 playerWorld = service.Player != null ? service.Player.position : Vector3.zero;
        bool local = service.IsWorldMap && service.UseTopDownCapture && service.Player != null &&
                     MiniMapCaptureCamera.TryGet(playerWorld, sea, out Texture localTexture, out Vector3 captureCentre);
        if (local)
        {
            // Sharp local photo around the player, world-aligned (north up); turned so the camera's forward
            // points up on the mini map.
            MiniMapCaptureCamera.TryGet(playerWorld, sea, out localTexture, out captureCentre);
            miniArtwork.texture = localTexture;
            size = Vector2.one * (MiniMapCaptureCamera.Span * pixelsPerMetre);
            miniContent.sizeDelta = size;
            miniContent.anchoredPosition = -new Vector2(playerWorld.x - captureCentre.x, playerWorld.z - captureCentre.z) * pixelsPerMetre;
            turn = cameraYaw;
        }
        else
        {
            // Interiors and while the first local photo is not ready: the whole-map picture, rotated by the map angle.
            Texture whole = service.UseTopDownCapture ? WorldMapCaptureCamera.Request(service) : null;
            if (miniArtwork.texture != whole) miniArtwork.texture = whole;
            Bounds bounds = service.WorldBounds;
            float radians = service.MapRotationDegrees * Mathf.Deg2Rad;
            float width = bounds.size.x * Mathf.Abs(Mathf.Cos(radians)) + bounds.size.z * Mathf.Abs(Mathf.Sin(radians));
            float height = bounds.size.x * Mathf.Abs(Mathf.Sin(radians)) + bounds.size.z * Mathf.Abs(Mathf.Cos(radians));
            size = new(width * pixelsPerMetre, height * pixelsPerMetre);
            miniContent.sizeDelta = size;
            miniContent.anchoredPosition = -new Vector2((playerPoint.x - 0.5f) * size.x, (playerPoint.y - 0.5f) * size.y);
            turn = cameraYaw - service.MapRotationDegrees;
        }
        miniArtwork.color = miniArtwork.texture != null ? Color.white : service.CurrentBackgroundColor;
        miniRotator.localRotation = Quaternion.Euler(0f, 0f, turn);
        miniPlayer.localRotation = Quaternion.Euler(0f, 0f, -(service.PlayerYaw - cameraYaw));

        // The north badge rides the frame edge on the side where north is.
        Vector2 northDir = new(-Mathf.Sin(cameraYaw * Mathf.Deg2Rad), Mathf.Cos(cameraYaw * Mathf.Deg2Rad));
        Vector2 edge = new(MiniWidth * 0.5f - 17f, MiniHeight * 0.5f - 17f);
        miniNorth.anchoredPosition = northDir * Mathf.Min(edge.x / Mathf.Max(0.001f, Mathf.Abs(northDir.x)), edge.y / Mathf.Max(0.001f, Mathf.Abs(northDir.y)));

        miniWaypoint.gameObject.SetActive(waypoint);
        miniWaypointArrow.gameObject.SetActive(false);
        if (!waypoint) return;
        Vector2 offset;
        if (local)
        {
            Vector3 toWaypoint = WaypointWorld(service) - playerWorld;
            offset = new Vector2(toWaypoint.x, toWaypoint.z) * pixelsPerMetre;
        }
        else offset = (service.WaypointNormalized - playerPoint) * size;
        offset = (Vector2)(Quaternion.Euler(0f, 0f, turn) * offset);
        // The pin's tip marks the spot, so keep a little more room at the top for its head.
        Vector2 half = new(MiniWidth * 0.5f - 14f, MiniHeight * 0.5f - 12f);
        float fit = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(offset.x)),
            (offset.y > 0f ? half.y - 18f : half.y) / Mathf.Max(0.001f, Mathf.Abs(offset.y)));
        if (fit < 1f)
        {
            // Off the mini map: hold the pin on the edge with an arrow pointing out toward it.
            offset *= fit;
            miniWaypointArrow.gameObject.SetActive(true);
            miniWaypointArrow.anchoredPosition = offset + offset.normalized * 4f;
            miniWaypointArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg - 90f);
        }
        miniWaypoint.anchoredPosition = offset;
    }

    // Small dark square badge in a corner of the mini map (north / map key).
    static RectTransform MiniBadge(string name, Transform parent, Vector2 corner, Vector2 offset)
    {
        RectTransform badge = CreateRect(name, parent);
        badge.anchorMin = badge.anchorMax = corner;
        badge.pivot = corner;
        badge.anchoredPosition = offset;
        badge.sizeDelta = new Vector2(26f, 26f);
        MainMenuRoundedImage surface = GameplayHUDStyle.Surface(badge, new Color(.10f, .13f, .11f, .62f), 13f);
        surface.borderColor = Color.clear;
        surface.borderWidth = 0f;
        return badge;
    }

    void ShowToast(string message, float seconds)
    {
        if (areaToast == null) return;
        areaToast.text = message;
        toastUntil = Time.unscaledTime + seconds;
        areaToastGroup.gameObject.SetActive(true);
    }

    float FitScale()
    {
        if (viewport == null) return 1f;
        Rect rect = viewport.rect;
        if (rect.width < 10f || rect.height < 10f) return 1f;
        // Cover: the map fills the whole screen edge to edge (a thin strip of sea may be cut off).
        return Mathf.Max(rect.width / MapWidth, rect.height / MapHeight);
    }

    public void SetOpen(bool open)
    {
        if (fullPanel == null) return;
        if (!open) SelectFastTravel(null);
        fullPanel.SetActive(open);
        // Above the HUD (time, health, hotbar) while open so nothing shows through the map.
        if (canvas != null) canvas.sortingOrder = open ? OpenSortingOrder : ClosedSortingOrder;
        RefreshMiniMapVisibility();
        if (open) SetModalLock(true);
        else if (lockedPlayer != null) StartCoroutine(ReleaseModalLockNextFrame());
        else SetModalLock(false);
        if (open)
        {
            WorldMapCaptureCamera.Invalidate();
            BindService();
            BuildMarkerViews();
            if (WorldMapService.Instance != null && WorldMapService.Instance.IsWorldMap)
                ShowWholeMap();
            else
                CenterOnPlayer();
            UpdateMarkers();
        }
    }

    IEnumerator ReleaseModalLockNextFrame()
    {
        // P juga dipakai Pet/Place. Pertahankan lock sampai seluruh Update pada frame
        // penutupan selesai agar input yang sama tidak bocor ke gameplay.
        yield return null;
        if (!IsOpen) SetModalLock(false);
    }

    void SetModalLock(bool locked)
    {
        if (locked)
        {
            lockedPlayer = FindFirstObjectByType<PlayerController>();
            lockedPlayer?.AcquireMovementLock(this);
            TimeManager.Instance?.AcquirePause(this);
            WorldInteractionPrompt.AcquireSuppression(this);
        }
        else
        {
            lockedPlayer?.ReleaseMovementLock(this);
            lockedPlayer = null;
            TimeManager.Instance?.ReleasePause(this);
            WorldInteractionPrompt.ReleaseSuppression(this);
        }
    }

    void HandleAreaEntered(string area)
    {
        if (areaToast == null) return;
        areaToast.text = $"Entering: {area}";
        toastUntil = Time.unscaledTime + 2.8f;
        areaToastGroup.gameObject.SetActive(true);
        if (IsOpen && WorldMapService.Instance != null && WorldMapService.Instance.IsWorldMap)
            FocusCurrentArea();
    }

    void HandleFastTravelUnlocked(string pointName)
    {
        if (areaToast == null) return;
        areaToast.text = $"Fast Travel Unlocked: {pointName}";
        toastUntil = Time.unscaledTime + 3.2f;
        areaToastGroup.gameObject.SetActive(true);
    }

    void HandleMapStateChanged()
    {
        if (WorldMapService.Instance != null && !WorldMapService.Instance.IsWorldMap) focusedArea = null;
        BuildMapLayout();
        BuildMarkerViews();
        RefreshMiniMapVisibility();
    }

    void HandleQuestChanged(QuestDefinitionSO quest, QuestStatus status) => BuildMarkerViews();

    void HandleFogChanged() => fogGraphic?.RefreshFog();

    void BuildMapLayout()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service == null || mapContent == null) return;
        for (int i = mapContent.childCount - 1; i >= 0; i--)
            Destroy(mapContent.GetChild(i).gameObject);

        RectTransform artworkRect = CreateRect("MapArtwork", mapContent);
        Stretch(artworkRect);
        bool showingWorldCapture = service.UseTopDownCapture && IsOpen;
        if (showingWorldCapture)
        {
            RawImage capture = artworkRect.gameObject.AddComponent<RawImage>();
            capture.color = Color.white;
            capture.texture = WorldMapCaptureCamera.Request(service);
            capture.raycastTarget = false;
            RectTransform detailRect = CreateRect("MapDetail", mapContent);
            detailRect.anchorMin = detailRect.anchorMax = new Vector2(0.5f, 0.5f);
            detailImage = detailRect.gameObject.AddComponent<RawImage>();
            detailImage.raycastTarget = false;
            detailImage.gameObject.SetActive(false);
            detailCapturedFor = Rect.zero;
            AddSeaDecor(service);
        }
        else
        {
            Image background = AddImage(artworkRect, service.CurrentBackgroundColor);
            background.sprite = service.CurrentBackground;
            background.preserveAspect = service.CurrentBackground != null;
            background.raycastTarget = false;
        }

        foreach (MapRegionDefinition region in service.CurrentRegions)
        {
            if (region == null) continue;
            bool discovered = service.IsAreaDiscovered(region.areaId);
            if (showingWorldCapture)
            {
                // On the real map image the area only gets its name, at its (rotated) centre; a tinted box
                // would not line up with the turned map.
                if (!discovered) continue;
                RectTransform nameRect = CreateRect($"AreaName_{region.areaId}", mapContent);
                nameRect.sizeDelta = new Vector2(260f, 36f);
                SetNormalizedPosition(nameRect, RegionCentre(service, region));
                TMP_Text name = AddText(nameRect, region.displayName.ToUpperInvariant(), 20, TextAlignmentOptions.Center);
                name.color = new Color(1f, 0.97f, 0.88f, 0.85f);
                name.characterSpacing = 6f;
                name.fontStyle = FontStyles.Bold;
                name.outlineWidth = 0.22f;
                name.outlineColor = new Color32(10, 25, 18, 220);
                continue;
            }
            RectTransform regionRect = CreateRect($"Area_{region.areaId}", mapContent);
            regionRect.anchorMin = region.normalizedRect.min;
            regionRect.anchorMax = region.normalizedRect.max;
            regionRect.offsetMin = regionRect.offsetMax = Vector2.zero;
            Color discoveredColor = region.color;
            if (showingWorldCapture) discoveredColor.a = 0.16f;
            AddImage(regionRect, discovered ? discoveredColor : Color.clear).raycastTarget = false;
            TMP_Text label = AddText(CreateRect("Label", regionRect), discovered ? region.displayName : string.Empty, 22, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
        }

        RectTransform fogRect = CreateRect("ExplorationFog", mapContent);
        Stretch(fogRect);
        fogRect.gameObject.AddComponent<CanvasRenderer>();
        fogGraphic = fogRect.gameObject.AddComponent<MapFogOfWarGraphic>();
        float fogOpacity = service.Definition != null ? service.Definition.unexploredFogOpacity : 0.92f;
        // Unexplored land lies under a bright cloud haze (like an old explorer map), not a black void.
        fogGraphic.Configure(service, service.FogColumns, service.FogRows, new Color(0.84f, 0.89f, 0.93f, Mathf.Min(fogOpacity, 0.8f)));

        waypointMarker = CreatePin("WaypointMarker", mapContent, WaypointColor, 40f);
        playerMarker = CreatePlayerArrow("PlayerMarker", mapContent, new Color(0.2f, 0.78f, 1f, 1f), 48f);
        BuildMarkerViews();
    }

    void BuildMarkerViews()
    {
        if (mapContent == null || WorldMapService.Instance == null) return;
        foreach (MarkerView marker in markerViews)
            if (marker.root != null) Destroy(marker.root.gameObject);
        markerViews.Clear();

        WorldMapService service = WorldMapService.Instance;
        foreach (MapStaticMarkerDefinition marker in service.CurrentStaticMarkers)
        {
            if (marker == null || !service.IsMarkerUnlocked(marker.markerId) || !CategoryVisible(marker.category)) continue;
            Transform sceneTarget = marker.followSceneObject ? FindSceneObject(marker.sceneObjectName) : null;
            if (marker.followSceneObject && sceneTarget == null && marker.hideIfSceneObjectMissing) continue;
            AddMarkerView(marker.markerId, marker.displayName, marker.category, marker.normalizedPosition,
                null, marker.icon, sceneTarget);
        }
        foreach (WorldMapMarker marker in WorldMapMarker.All)
        {
            if (marker == null || !marker.IsVisible || !service.IsSceneOnCurrentMap(marker.gameObject.scene) ||
                !CategoryVisible(marker.Category)) continue;
            AddMarkerView(marker.Id, marker.DisplayName, marker.Category, Vector2.zero, marker, marker.Icon, null);
        }
        AddShopMarkers(service);
        if (CategoryVisible(MapMarkerCategory.Fishing))
            foreach (var spot in FishingSpot.All)
            {
                if (!service.IsSceneOnCurrentMap(spot.gameObject.scene) || !service.IsMarkerUnlocked(spot.MapMarkerId)) continue;
                AddMarkerView(spot.MapMarkerId, $"Mancing · {spot.LocationName}", MapMarkerCategory.Fishing,
                    Vector2.zero, null, null, spot.transform);
            }
        if (CategoryVisible(MapMarkerCategory.Fishing))
            foreach (var zone in FishingArea.All)
            {
                if (zone == null || !service.IsSceneOnCurrentMap(zone.gameObject.scene)) continue;
                AddMarkerView("fishzone." + zone.ZoneId, $"Zona Ikan · {zone.DisplayName}", MapMarkerCategory.Fishing,
                    Vector2.zero, null, null, zone.transform);
            }
        foreach (MapFastTravelPointDefinition point in service.CurrentFastTravelPoints)
        {
            if (point == null || !service.IsFastTravelUnlocked(point.pointId) || !showLocations) continue;
            Vector2 normalized = point.normalizedPosition;
            if (service.TryResolveFastTravelPosition(point, out Vector3 worldPosition, out _))
                normalized = service.WorldToNormalized(worldPosition);
            AddFastTravelMarker(point, normalized);
        }
        builtMarkerRevision = service.MarkerRevision;
    }

    // Every shop counter, upgrade shop and market stand gets a named pin automatically, so new shops show on
    // the map without extra setup. A shop that already has its own WorldMapMarker nearby is skipped.
    // Every shop gets a named pin automatically, so new shops show on the map without extra setup. Shops that
    // stand close together (a shopping street) share one "Pusat Toko" pin that lists their names. A shop that
    // already has its own WorldMapMarker nearby is skipped.
    void AddShopMarkers(WorldMapService service)
    {
        if (!CategoryVisible(MapMarkerCategory.Shop)) return;
        var taken = new List<Vector3>();
        foreach (WorldMapMarker marker in WorldMapMarker.All)
            if (marker != null && marker.IsVisible) taken.Add(marker.WorldPosition);
        var shops = new List<(Vector3 at, string name, Transform target)>();

        bool Near(Vector3 a, Vector3 b, float metres) =>
            new Vector2(a.x - b.x, a.z - b.z).sqrMagnitude < metres * metres;
        void Add(Component shop, string name)
        {
            if (shop == null || !shop.gameObject.activeInHierarchy || !service.IsSceneOnCurrentMap(shop.gameObject.scene)) return;
            Vector3 at = shop.transform.position;
            foreach (Vector3 other in taken) if (Near(other, at, 6f)) return;
            foreach (var other in shops) if (Near(other.at, at, 3f)) return;
            name = System.Text.RegularExpressions.Regex.Replace(name ?? string.Empty, "<.*?>", string.Empty).Replace('\n', ' ').Trim();
            if (string.IsNullOrEmpty(name)) name = "Toko";
            // Signs are painted in capitals; the map reads better in Title Case ("Toko Bibit & Kebun").
            if (name == name.ToUpperInvariant())
                name = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant());
            shops.Add((at, name, shop.transform));
        }

        // The name painted on a shop's sign is what players know it by, so signs come first.
        foreach (ShopWorldLabel sign in FindObjectsByType<ShopWorldLabel>(FindObjectsSortMode.None))
        {
            TMP_Text text = sign != null ? sign.GetComponentInChildren<TMP_Text>() : null;
            if (text != null && !string.IsNullOrWhiteSpace(text.text)) Add(sign, text.text);
        }
        var linked = new HashSet<ShopFront>();
        foreach (ShopFront shop in FindObjectsByType<ShopFront>(FindObjectsSortMode.None))
            if (shop != null && shop.linkedShop != null) linked.Add(shop.linkedShop);
        foreach (ShopFront shop in FindObjectsByType<ShopFront>(FindObjectsSortMode.None))
            if (!linked.Contains(shop))
                Add(shop, shop.catalog != null && !string.IsNullOrWhiteSpace(shop.catalog.displayName) ? shop.catalog.displayName : "Toko");
        foreach (UpgradeShopFront shop in FindObjectsByType<UpgradeShopFront>(FindObjectsSortMode.None))
            Add(shop, shop.kind == UpgradeShopKind.Blacksmith ? "Pandai Besi" : "Tukang Kayu");
        foreach (MarketStand stand in FindObjectsByType<MarketStand>(FindObjectsSortMode.None))
            Add(stand, "Pasar");

        var used = new bool[shops.Count];
        for (int i = 0; i < shops.Count; i++)
        {
            if (used[i]) continue;
            var group = new List<int> { i };
            used[i] = true;
            for (int j = i + 1; j < shops.Count; j++)
                if (!used[j] && Near(shops[i].at, shops[j].at, 30f)) { used[j] = true; group.Add(j); }
            if (group.Count == 1)
            {
                AddMarkerView($"shop_{i}", shops[i].name, MapMarkerCategory.Shop,
                    service.WorldToNormalized(shops[i].at), null, null, shops[i].target);
                continue;
            }
            Vector3 centre = Vector3.zero;
            var names = new System.Text.StringBuilder("<b>Pusat Toko</b><size=11>");
            foreach (int k in group)
            {
                centre += shops[k].at;
                names.Append('\n').Append(shops[k].name);
            }
            names.Append("</size>");
            centre /= group.Count;
            AddMarkerView($"shops_{i}", names.ToString(), MapMarkerCategory.Shop,
                service.WorldToNormalized(centre), null, null, null, "Pusat Toko");
        }
    }

    void AddFastTravelMarker(MapFastTravelPointDefinition point, Vector2 normalized)
    {
        RectTransform root = CreateRect($"FastTravel_{point.pointId}", mapContent);
        root.sizeDelta = new Vector2(34f, 34f);
        Button button = root.gameObject.AddComponent<Button>();
        DecorateMarker(root, MapMarkerCategory.FastTravel, "\u00bb", point.displayName);
        button.onClick.AddListener(() => SelectFastTravel(point));
        markerViews.Add(new MarkerView { root = root, tag = root.Find("Name") as RectTransform, normalized = normalized, category = MapMarkerCategory.FastTravel });
    }

    void SelectFastTravel(MapFastTravelPointDefinition point)
    {
        selectedFastTravel = point;
        if (fastTravelConfirmation != null) fastTravelConfirmation.SetActive(point != null);
        if (fastTravelConfirmationText != null && point != null)
            fastTravelConfirmationText.text = $"Fast travel ke {point.displayName}?";
        if (detailText != null && point != null)
            detailText.text = $"Tujuan dipilih: {point.displayName}";
    }

    void ConfirmFastTravel()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service == null || selectedFastTravel == null) return;
        if (!service.TryFastTravel(selectedFastTravel, out string reason))
        {
            detailText.text = reason;
            return;
        }
        selectedFastTravel = null;
        if (fastTravelConfirmation != null) fastTravelConfirmation.SetActive(false);
        SetOpen(false);
    }

    void AddMarkerView(string id, string label, MapMarkerCategory category, Vector2 normalized,
        WorldMapMarker source, Sprite icon, Transform sceneTarget, string waypointLabel = null)
    {
        RectTransform root = CreateRect($"Marker_{id}", mapContent);
        root.sizeDelta = new Vector2(34f, 34f);
        Button button = root.gameObject.AddComponent<Button>();
        DecorateMarker(root, category, icon != null ? string.Empty : Glyph(category, waypointLabel ?? label),
            category == MapMarkerCategory.NPC ? string.Empty : label);
        if (icon != null)
        {
            Transform head = root.Find("Head");
            RectTransform iconRect = CreateRect("IconSlot", head != null ? head : root);
            Stretch(iconRect);
            Image iconImage = AddImage(iconRect, Color.white);
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
        }
        string capturedLabel = waypointLabel ?? label;
        button.onClick.AddListener(() =>
        {
            SelectFastTravel(null);
            Vector2 point = source != null
                ? WorldMapService.Instance.WorldToNormalized(source.WorldPosition)
                : sceneTarget != null ? WorldMapService.Instance.WorldToNormalized(sceneTarget.position) : normalized;
            bool active = WorldMapService.Instance.ToggleWaypoint(point, capturedLabel);
            detailText.text = active ? $"Pin tujuan: {capturedLabel}" : "Pin tujuan dihapus";
        });
        markerViews.Add(new MarkerView
        {
            root = root,
            tag = root.Find("Name") as RectTransform,
            normalized = normalized,
            source = source,
            sceneTarget = sceneTarget,
            category = category
        });
    }


    RawImage detailImage;
    Rect detailCapturedFor, detailLastSeen;
    float detailStableSince;

    // Once the view has stopped moving for a moment, ask for a sharp photo of what is on screen (plus a small
    // margin) at the screen's own pixel size. The old detail photo stays in place until the new one is ready.
    void UpdateDetailCapture(WorldMapService service)
    {
        if (detailImage == null || viewport == null || mapContent == null || !service.UseTopDownCapture) return;
        viewport.GetWorldCorners(corners);
        Vector3 low = mapContent.InverseTransformPoint(corners[0]);
        Vector3 high = mapContent.InverseTransformPoint(corners[2]);
        float screenWide = corners[2].x - corners[0].x, screenHigh = corners[2].y - corners[0].y;
        Rect seen = Rect.MinMaxRect(low.x / MapWidth + 0.5f, low.y / MapHeight + 0.5f,
            high.x / MapWidth + 0.5f, high.y / MapHeight + 0.5f);
        bool Same(Rect a, Rect b) => Mathf.Abs(a.xMin - b.xMin) < 0.0005f && Mathf.Abs(a.yMin - b.yMin) < 0.0005f &&
            Mathf.Abs(a.width - b.width) < 0.0005f && Mathf.Abs(a.height - b.height) < 0.0005f;
        if (!Same(seen, detailLastSeen)) { detailLastSeen = seen; detailStableSince = Time.unscaledTime; return; }
        if (Time.unscaledTime - detailStableSince < 0.25f || Same(seen, detailCapturedFor)) return;

        float pixelsPerX = screenWide / Mathf.Max(0.0001f, seen.width);
        float pixelsPerY = screenHigh / Mathf.Max(0.0001f, seen.height);
        float marginX = seen.width * 0.08f, marginY = seen.height * 0.08f;
        Rect want = Rect.MinMaxRect(Mathf.Max(0f, seen.xMin - marginX), Mathf.Max(0f, seen.yMin - marginY),
            Mathf.Min(1f, seen.xMax + marginX), Mathf.Min(1f, seen.yMax + marginY));
        if (want.width <= 0.001f || want.height <= 0.001f) return;
        int wide = Mathf.RoundToInt(want.width * pixelsPerX), tall = Mathf.RoundToInt(want.height * pixelsPerY);
        if (WorldMapCaptureCamera.RequestDetail(service, want, wide, tall, (texture, area) =>
            {
                if (detailImage == null) return;
                RectTransform rect = detailImage.rectTransform;
                rect.anchoredPosition = new Vector2((area.center.x - 0.5f) * MapWidth, (area.center.y - 0.5f) * MapHeight);
                rect.sizeDelta = new Vector2(area.width * MapWidth, area.height * MapHeight);
                detailImage.texture = texture;
                detailImage.gameObject.SetActive(true);
            }))
            detailCapturedFor = seen;
    }
    void UpdateMarkers()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service == null || playerMarker == null) return;
        UpdateDetailCapture(service);
        SetNormalizedPosition(playerMarker, service.PlayerNormalized);
        playerMarker.localRotation = Quaternion.Euler(0f, 0f, -service.PlayerMapYaw);
        float inverseMapScale = 1f / Mathf.Max(0.01f, mapContent.localScale.x);
        playerMarker.localScale = Vector3.one * inverseMapScale;
        waypointMarker.gameObject.SetActive(service.WaypointIsOnCurrentMap);
        if (service.WaypointIsOnCurrentMap)
        {
            SetNormalizedPosition(waypointMarker, service.WaypointNormalized);
            waypointMarker.localScale = Vector3.one * inverseMapScale;
        }
        areaText.text = focusedArea != null ? $"Peta Dunia  \u00b7  {focusedArea.displayName}"
            : service.IsWorldMap ? "Peta Dunia" : service.CurrentMapDisplayName;
        detailText.text = service.WaypointIsOnCurrentMap
            ? $"Pin tujuan: {service.WaypointLabel}  (klik pin lagi untuk menghapus)"
            : selectedFastTravel != null ? detailText.text : "Klik peta atau marker untuk memasang pin tujuan";


        foreach (MarkerView marker in markerViews)
        {
            if (marker.root == null) continue;
            Vector2 point = marker.source != null
                ? service.WorldToNormalized(marker.source.WorldPosition)
                : marker.sceneTarget != null ? service.WorldToNormalized(marker.sceneTarget.position) : marker.normalized;
            SetNormalizedPosition(marker.root, point);
            marker.root.localScale = Vector3.one * inverseMapScale;
        }
        HideOverlappingNames();
        waypointMarker.SetAsLastSibling();
        playerMarker.SetAsLastSibling();
        if (northArrow != null)
        {
            northArrow.localRotation = Quaternion.Euler(0f, 0f, service.MapRotationDegrees);
            Transform letter = northArrow.Find("North");
            if (letter != null) letter.rotation = Quaternion.identity;
        }
    }

    readonly List<Rect> shownNames = new();
    readonly Vector3[] corners = new Vector3[4];

    // Name tags never sit on top of each other: the first marker keeps its name and a later one that would
    // overlap it shows only its pin. Zooming in spreads the pins apart and the hidden names come back.
    void HideOverlappingNames()
    {
        shownNames.Clear();
        foreach (MarkerView marker in markerViews)
        {
            if (marker.root == null || marker.tag == null) continue;
            marker.tag.GetWorldCorners(corners);
            Rect area = Rect.MinMaxRect(corners[0].x - 2f, corners[0].y - 2f, corners[2].x + 2f, corners[2].y + 2f);
            bool clash = false;
            foreach (Rect other in shownNames)
                if (other.Overlaps(area)) { clash = true; break; }
            if (marker.tag.gameObject.activeSelf == clash) marker.tag.gameObject.SetActive(!clash);
            if (!clash) shownNames.Add(area);
        }
    }

    void CenterOnPlayer()
    {
        if (mapContent == null || WorldMapService.Instance == null) return;
        float fit = FitScale();
        float minimum = WorldMapService.Instance.Definition != null ? WorldMapService.Instance.Definition.minimumZoom : 1f;
        float defaultZoom = fit * Mathf.Max(2.2f, minimum);
        mapContent.localScale = Vector3.one * defaultZoom;
        Vector2 normalized = WorldMapService.Instance.PlayerNormalized;
        Vector2 desired = -new Vector2((normalized.x - 0.5f) * MapWidth * defaultZoom,
            (normalized.y - 0.5f) * MapHeight * defaultZoom);
        Vector2 excess = Vector2.Max(Vector2.zero, (mapContent.sizeDelta * defaultZoom - viewport.rect.size) * 0.5f);
        desired.x = Mathf.Clamp(desired.x, -excess.x, excess.x);
        desired.y = Mathf.Clamp(desired.y, -excess.y, excess.y);
        mapContent.anchoredPosition = desired;
    }

    void FocusCurrentArea()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service == null) return;
        foreach (MapRegionDefinition region in service.CurrentRegions)
        {
            if (region != null && service.IsAreaDiscovered(region.areaId) &&
                string.Equals(region.displayName, service.CurrentAreaName, System.StringComparison.OrdinalIgnoreCase))
            {
                FocusArea(region);
                return;
            }
        }
        // No named area here: zoom in around the player instead of showing the whole world.
        CenterOnPlayer();
    }

    void FocusArea(MapRegionDefinition region)
    {
        if (region == null || mapContent == null || viewport == null) return;
        focusedArea = region;
        MapDefinitionSO definition = WorldMapService.Instance?.Definition;
        float fit = FitScale();
        float min = (definition != null ? definition.minimumZoom : 0.8f) * fit;
        float max = (definition != null ? definition.maximumZoom : 3f) * fit;
        float fitX = 0.82f / Mathf.Max(0.05f, region.normalizedRect.width);
        float fitY = 0.82f / Mathf.Max(0.05f, region.normalizedRect.height);
        float scale = Mathf.Clamp(Mathf.Min(fitX, fitY) * fit, min, max);
        mapContent.localScale = new Vector3(scale, scale, 1f);
        Vector2 center = RegionCentre(WorldMapService.Instance, region);
        mapContent.anchoredPosition = -new Vector2((center.x - 0.5f) * MapWidth * scale,
            (center.y - 0.5f) * MapHeight * scale);
        areaText.text = $"Peta Dunia  \u00b7  {region.displayName}";
    }

    // Region rectangles are authored in unrotated world space; the map image is turned by the map angle.
    static Vector2 RegionCentre(WorldMapService service, MapRegionDefinition region)
    {
        if (service == null) return region.normalizedRect.center;
        Bounds b = service.WorldBounds;
        Vector2 c = region.normalizedRect.center;
        return service.WorldToNormalized(new Vector3(Mathf.Lerp(b.min.x, b.max.x, c.x), 0f, Mathf.Lerp(b.min.z, b.max.z, c.y)));
    }

    void ShowWholeMap()
    {
        focusedArea = null;
        if (mapContent == null) return;
        mapContent.localScale = Vector3.one * FitScale();
        mapContent.anchoredPosition = Vector2.zero;
        if (areaText != null && WorldMapService.Instance != null)
            areaText.text = WorldMapService.Instance.IsWorldMap ? "Peta Dunia" : WorldMapService.Instance.CurrentMapDisplayName;
    }

    void ToggleMiniMap()
    {
        WorldMapService service = WorldMapService.Instance;
        if (service != null) service.SetMiniMapEnabled(!service.MiniMapEnabled);
    }

    void ToggleFilter(MapMarkerCategory group)
    {
        if (group == MapMarkerCategory.NPC) showNpcs = !showNpcs;
        else if (group == MapMarkerCategory.QuestTarget) showQuests = !showQuests;
        else showLocations = !showLocations;
        BuildMarkerViews();
    }

    bool CategoryVisible(MapMarkerCategory category)
    {
        if (category == MapMarkerCategory.NPC) return showNpcs;
        if (category == MapMarkerCategory.QuestAvailable || category == MapMarkerCategory.QuestTarget || category == MapMarkerCategory.Story)
            return showQuests;
        return showLocations;
    }

    void RefreshMiniMapVisibility()
    {
        // Hidden while the full map is open (it sits above the full map panel in the canvas).
        if (miniPanel != null) miniPanel.SetActive(WorldMapService.Instance != null && WorldMapService.Instance.MiniMapEnabled && !IsOpen);
        // The mini map has its own map key badge; the big MAP button is only needed without it.
        if (mapButton != null) mapButton.SetActive(!(WorldMapService.Instance != null && WorldMapService.Instance.MiniMapEnabled) && (showMobileMapButton || !Application.isMobilePlatform));
    }

    void BuildUI()
    {
        int uiLayer = LayerMask.NameToLayer("UI");
        gameObject.layer = uiLayer >= 0 ? uiLayer : 5;
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 445;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        safeRoot = CreateRect("SafeArea", transform).gameObject;
        Stretch(safeRoot.GetComponent<RectTransform>());
        safeRoot.AddComponent<SafeAreaFitter>();

        Button open = CreateButton("OpenMapButton", safeRoot.transform, $"MAP [{toggleKey}]", new Vector2(-90f, -155f), new Vector2(142f, 54f));
        RectTransform openRect = open.GetComponent<RectTransform>();
        openRect.anchorMin = openRect.anchorMax = new Vector2(1f, 1f);
        openRect.pivot = new Vector2(1f, 1f);
        open.onClick.AddListener(() => SetOpen(true));
        open.gameObject.SetActive(showMobileMapButton || !Application.isMobilePlatform);
        mapButton = open.gameObject;

        fullPanel = CreateRect("FullMapPanel", safeRoot.transform).gameObject;
        Stretch(fullPanel.GetComponent<RectTransform>());
        AddImage(fullPanel.GetComponent<RectTransform>(), new Color(0.015f, 0.022f, 0.02f, 1f));

        safeRect = safeRoot.GetComponent<RectTransform>();
        // The map fills the whole screen (sea colour behind it); the title card, legend, hint, compass and
        // buttons float on top of it.
        viewport = CreateRect("MapViewport", fullPanel.transform);
        Stretch(viewport);
        AddImage(viewport, new Color(0.16f, 0.45f, 0.66f, 1f));
        Mask mask = viewport.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        mapContent = CreateRect("MapContent", viewport);
        mapContent.anchorMin = mapContent.anchorMax = new Vector2(0.5f, 0.5f);
        mapContent.sizeDelta = new Vector2(MapWidth, MapHeight);
        mapContent.anchoredPosition = Vector2.zero;
        WorldMapViewportInput input = viewport.gameObject.AddComponent<WorldMapViewportInput>();
        input.Configure(mapContent, () => WorldMapService.Instance?.Definition, FitScale);

        // Clean overlay: just the map name and a compass top-left, zoom buttons bottom-right and a quiet
        // caption at the bottom. M / Esc closes the map; clicking a pin again removes it.
        Color cream = Color.white;
        Color32 inkOutline = new(20, 40, 52, 200);
        areaText = AddText(CreateRect("Title", fullPanel.transform), "Peta Dunia", 42, TextAlignmentOptions.Left);
        GameplayHUDStyle.Icon(ConnectStyle.Px("Map Icon", fullPanel.transform, 48, 34, 46, 46), MainMenuIcon.Kind.Globe, GameLook.Orange, Vector2.zero, Vector2.one);
        SetTopLeft(areaText.rectTransform, new Vector2(112f, -28f), new Vector2(700f, 56f));
        if (TitleFont() != null) areaText.font = TitleFont();
        else areaText.fontStyle = FontStyles.Bold;
        areaText.color = cream;
        areaText.outlineWidth = 0.18f;
        areaText.outlineColor = inkOutline;
        areaText.textWrappingMode = TextWrappingModes.NoWrap;

        // Compass rose: four slim needles, the north one red, with the letter U above it. Turns with the map.
        RectTransform compass = CreateRect("Compass", fullPanel.transform);
        SetTopLeft(compass, new Vector2(62f, -96f), new Vector2(64f, 64f));
        northArrow = CreateRect("NorthDirection", compass);
        northArrow.anchorMin = northArrow.anchorMax = new Vector2(0.5f, 0.5f);
        northArrow.sizeDelta = new Vector2(64f, 64f);
        for (int i = 0; i < 4; i++)
        {
            RectTransform needle = CreateArrow($"Needle{i}", northArrow, i == 0 ? new Color(0.9f, 0.32f, 0.28f, 1f) : cream, 14f);
            needle.anchorMin = needle.anchorMax = new Vector2(0.5f, 0.5f);
            needle.pivot = new Vector2(0.5f, 0f);
            needle.sizeDelta = new Vector2(9f, i % 2 == 0 ? 24f : 16f);
            needle.localRotation = Quaternion.Euler(0f, 0f, -90f * i);
        }
        TMP_Text north = AddText(CreateRect("North", northArrow), "U", 15, TextAlignmentOptions.Center);
        north.rectTransform.anchorMin = north.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        north.rectTransform.sizeDelta = new Vector2(20f, 18f);
        north.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        north.fontStyle = FontStyles.Bold;
        north.color = cream;
        north.outlineWidth = 0.2f;
        north.outlineColor = inkOutline;

        detailText = AddText(CreateRect("Caption", fullPanel.transform), "Klik peta untuk memasang pin tujuan", 20, TextAlignmentOptions.Center);
        RectTransform caption = detailText.rectTransform;
        caption.anchorMin = caption.anchorMax = new Vector2(0.5f, 0f);
        caption.pivot = new Vector2(0.5f, 0f);
        caption.anchoredPosition = new Vector2(0f, 24f);
        caption.sizeDelta = new Vector2(900f, 30f);
        detailText.color = new Color(cream.r, cream.g, cream.b, 0.9f);
        detailText.outlineWidth = 0.2f;
        detailText.outlineColor = inkOutline;

        RoundButton(fullPanel.transform, "ZoomIn", "+", new Vector2(-70f, 196f), () => input.Zoom(0.25f));
        RoundButton(fullPanel.transform, "ZoomOut", "\u2212", new Vector2(-70f, 126f), () => input.Zoom(-0.2f));
        if (!Application.isMobilePlatform) MenuStage.Hints(fullPanel.transform, ("Klik", "Pasang pin", null), ("Esc", "Tutup", () => SetOpen(false)));
        if (Application.isMobilePlatform)
        {
            // Touch screens have no M / Esc key, so they get a small close button.
            Button close = RoundButton(fullPanel.transform, "Close", "\u00d7", Vector2.zero, () => SetOpen(false));
            RectTransform closeRect = (RectTransform)close.transform;
            closeRect.anchorMin = closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-58f, -58f);
        }

        fastTravelConfirmation = CreateRect("FastTravelConfirmation", fullPanel.transform).gameObject;
        RectTransform travelRect = fastTravelConfirmation.GetComponent<RectTransform>();
        travelRect.anchorMin = travelRect.anchorMax = new Vector2(0.5f, 0.5f);
        travelRect.sizeDelta = new Vector2(520f, 180f);
        ConnectStyle.Fill(travelRect, GameLook.Solid, 26f).raycastTarget = true;
        fastTravelConfirmationText = AddText(CreateRect("Question", travelRect), "Pergi ke sana?", 24, TextAlignmentOptions.Center);
        SetTopLeft(fastTravelConfirmationText.rectTransform, new Vector2(20f, -22f), new Vector2(480f, 58f));
        Button confirmTravel = CreateButton("ConfirmTravel", travelRect, "Pergi", new Vector2(72f, 24f), new Vector2(170f, 52f), false);
        confirmTravel.onClick.AddListener(ConfirmFastTravel);
        Button cancelTravel = CreateButton("CancelTravel", travelRect, "Batal", new Vector2(-72f, 24f), new Vector2(170f, 52f));
        cancelTravel.onClick.AddListener(() => SelectFastTravel(null));
        fastTravelConfirmation.SetActive(false);

        // Mini map: a small rounded card in the bottom-right corner with the real top-down map, centred on
        // the player and turned with the camera. North badge top-left, map key top-right.
        miniPanel = CreateRect("MiniMapPanel", safeRoot.transform).gameObject;
        RectTransform miniRect = miniPanel.GetComponent<RectTransform>();
        miniRect.anchorMin = miniRect.anchorMax = new Vector2(1f, 0f);
        miniRect.pivot = new Vector2(1f, 0f);
        miniRect.anchoredPosition = new Vector2(-28f, 26f);
        // Clean, borderless: just the map with a soft drop shadow (no frame or outline).
        miniRect.sizeDelta = new Vector2(MiniWidth, MiniHeight);
        MainMenuRoundedImage miniFrame = GameplayHUDStyle.HudCard(miniRect, 16f, Color.clear);
        miniFrame.raycastTarget = false;
        miniViewport = CreateRect("MiniMap", miniRect);
        miniViewport.anchorMin = miniViewport.anchorMax = new Vector2(0.5f, 0.5f);
        miniViewport.sizeDelta = new Vector2(MiniWidth, MiniHeight);
        MainMenuRoundedImage miniMaskImage = GameplayHUDStyle.Surface(miniViewport, new Color(0.1f, 0.2f, 0.22f, 1f), 16f);
        miniMaskImage.raycastTarget = true;
        miniViewport.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        miniRotator = CreateRect("Rotator", miniViewport);
        miniRotator.anchorMin = miniRotator.anchorMax = new Vector2(0.5f, 0.5f);
        miniRotator.sizeDelta = Vector2.zero;
        miniContent = CreateRect("Artwork", miniRotator);
        miniContent.anchorMin = miniContent.anchorMax = new Vector2(0.5f, 0.5f);
        miniArtwork = miniContent.gameObject.AddComponent<RawImage>();
        miniArtwork.raycastTarget = false;
        miniPlayer = CreatePlayerArrow("Player", miniViewport, new Color(0.2f, 0.78f, 1f, 1f), 30f);
        miniWaypoint = CreatePin("Waypoint", miniViewport, WaypointColor, 22f);
        miniWaypointArrow = CreateArrow("WaypointEdge", miniViewport, WaypointColor, 13f);
        RectTransform northBadge = MiniBadge("NorthBadge", miniViewport, new Vector2(0.5f, 0.5f), Vector2.zero);
        northBadge.pivot = new Vector2(0.5f, 0.5f);
        northBadge.GetComponent<MainMenuRoundedImage>().radius = 13f;
        miniNorth = northBadge;
        TMP_Text northLetter = AddText(CreateRect("Letter", northBadge), "U", 14, TextAlignmentOptions.Center);
        Stretch(northLetter.rectTransform);
        northLetter.fontStyle = FontStyles.Bold;
        northLetter.color = new Color(1f, .62f, .56f, 1f);
        RectTransform mapBadge = MiniBadge("MapKey", miniViewport, new Vector2(1f, 1f), new Vector2(-7f, -7f));
        TMP_Text mapLetter = AddText(CreateRect("Letter", mapBadge), toggleKey.ToString(), 14, TextAlignmentOptions.Center);
        Stretch(mapLetter.rectTransform);
        mapLetter.fontStyle = FontStyles.Bold;
        mapLetter.color = GameplayHUDStyle.TextColor;
        Button miniOpen = miniViewport.gameObject.AddComponent<Button>();
        miniOpen.transition = Selectable.Transition.None;
        miniOpen.onClick.AddListener(() => SetOpen(true));

        // Pin over the destination in the world, or an arrow at the screen edge pointing toward it.
        waypointPointer = CreateRect("WaypointPointer", safeRoot.transform);
        waypointPointer.sizeDelta = new Vector2(60f, 80f);
        RectTransform pointerPin = CreatePin("Pin", waypointPointer, WaypointColor, 40f);
        pointerPin.anchorMin = pointerPin.anchorMax = new Vector2(0.5f, 0.5f);
        pointerPin.anchoredPosition = Vector2.zero;
        waypointPointerArrow = CreateArrow("Edge", waypointPointer, WaypointColor, 28f);
        waypointPointerArrow.anchorMin = waypointPointerArrow.anchorMax = new Vector2(0.5f, 0.5f);
        waypointPointerArrow.anchoredPosition = Vector2.zero;
        waypointPointerArrow.pivot = new Vector2(0.5f, -0.9f);
        waypointPointerText = AddText(CreateRect("Distance", waypointPointer), "0 m", 18, TextAlignmentOptions.Center);
        waypointPointerText.rectTransform.anchorMin = waypointPointerText.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        waypointPointerText.rectTransform.sizeDelta = new Vector2(120f, 28f);
        waypointPointerText.rectTransform.anchoredPosition = new Vector2(0f, -18f);
        waypointPointerText.fontStyle = FontStyles.Bold;
        waypointPointerText.outlineWidth = 0.25f;
        waypointPointerText.outlineColor = new Color32(20, 20, 20, 230);
        waypointPointer.gameObject.SetActive(false);

        // Destination pill just above the mini map: direction arrow, name and distance.
        waypointHud = CreateRect("WaypointHUD", safeRoot.transform).gameObject;
        RectTransform waypointHudRect = waypointHud.GetComponent<RectTransform>();
        waypointHudRect.anchorMin = waypointHudRect.anchorMax = new Vector2(1f, 0f);
        waypointHudRect.pivot = new Vector2(1f, 0f);
        waypointHudRect.sizeDelta = new Vector2(MiniWidth + 6f, 40f);
        RectTransform pill = CreateRect("Pill", waypointHudRect);
        pill.anchorMin = pill.anchorMax = new Vector2(1f, 0.5f);
        pill.pivot = new Vector2(1f, 0.5f);
        pill.sizeDelta = new Vector2(MiniWidth - 40f, 38f);
        GameplayHUDStyle.HudCard(pill, 19f);
        waypointHudArrow = CreateArrow("Direction", pill, WaypointColor, 19f);
        waypointHudArrow.anchorMin = waypointHudArrow.anchorMax = new Vector2(0f, 0.5f);
        waypointHudArrow.anchoredPosition = new Vector2(22f, 0f);
        waypointHudText = AddText(CreateRect("Label", pill), "Tujuan", 17, TextAlignmentOptions.Left);
        waypointHudText.rectTransform.anchorMin = new Vector2(0f, 0f);
        waypointHudText.rectTransform.anchorMax = new Vector2(1f, 1f);
        waypointHudText.rectTransform.offsetMin = new Vector2(40f, 2f);
        waypointHudText.rectTransform.offsetMax = new Vector2(-12f, -2f);
        waypointHudText.textWrappingMode = TextWrappingModes.NoWrap;
        waypointHudText.color = GameplayHUDStyle.HudInk;
        waypointHudText.fontStyle = FontStyles.Bold;
        waypointHudText.overflowMode = TextOverflowModes.Ellipsis;
        waypointHudPill = pill;
        waypointHud.SetActive(false);

        RectTransform toast = CreateRect("AreaNameToast", safeRoot.transform);
        toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 0.78f);
        toast.sizeDelta = new Vector2(560f, 64f);
        AddImage(toast, new Color(0.01f, 0.02f, 0.015f, 0.8f));
        areaToast = AddText(CreateRect("Text", toast), string.Empty, 27, TextAlignmentOptions.Center);
        Stretch(areaToast.rectTransform);
        areaToastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toast.gameObject.SetActive(false);
    }

    static RectTransform CreateArrow(string name, Transform parent, Color color, float size)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(size * 0.72f, size * 1.25f);
        RectTransform triangle = CreateRect("DirectionTriangle", root);
        Stretch(triangle);
        triangle.gameObject.AddComponent<CanvasRenderer>();
        MapTriangleGraphic graphic = triangle.gameObject.AddComponent<MapTriangleGraphic>();
        graphic.color = color;
        graphic.raycastTarget = false;
        return root;
    }

    static RectTransform CreateMarkerText(string name, Transform parent, string symbol, Color color, float size)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(size, size);
        TMP_Text text = AddText(CreateRect("Text", root), symbol, Mathf.RoundToInt(size), TextAlignmentOptions.Center);
        text.color = color;
        Stretch(text.rectTransform);
        return root;
    }

    static readonly Color WaypointColor = new(1f, 0.62f, 0.12f, 1f);

    // Map pin: a teardrop with a white rim and drop shadow, over a pulsing ring. The pivot is the tip, so
    // the pin's anchored position is exactly the marked spot.
    static RectTransform CreatePin(string name, Transform parent, Color color, float size)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(size, size * MapIconSprites.PinAspect);
        Sprite sprite = MapIconSprites.Pin(color);
        root.pivot = sprite.pivot / sprite.rect.size;
        RectTransform pulse = CreateRect("Pulse", root);
        pulse.anchorMin = pulse.anchorMax = root.pivot;
        pulse.sizeDelta = new Vector2(size * 1.1f, size * 0.55f);
        Image ring = pulse.gameObject.AddComponent<Image>();
        ring.sprite = MapIconSprites.Ring();
        ring.color = new Color(color.r, color.g, color.b, 0.9f);
        ring.raycastTarget = false;
        pulse.gameObject.AddComponent<MapPulse>();
        RectTransform body = CreateRect("Body", root);
        Stretch(body);
        Image image = body.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return root;
    }

    // Player marker: a navigation arrow (white rim, two-tone body, soft shadow) that points up at rotation 0.
    static RectTransform CreatePlayerArrow(string name, Transform parent, Color color, float size)
    {
        RectTransform root = CreateRect(name, parent);
        root.sizeDelta = new Vector2(size, size);
        Image image = root.gameObject.AddComponent<Image>();
        image.sprite = MapIconSprites.PlayerArrow(color);
        image.raycastTarget = false;
        return root;
    }

    // Marker look: a cream map pin with a rim in the category colour, the icon or letter in its head, and the
    // place name on a small cream tag under the tip. The pin's tip sits exactly on the place.
    static void DecorateMarker(RectTransform root, MapMarkerCategory category, string glyph, string label)
    {
        Color accent = CategoryColor(category);
        Color ink = Color.Lerp(accent, Color.black, 0.45f);
        Sprite sprite = MapIconSprites.Pin(new Color(0.99f, 0.96f, 0.89f, 1f), Color.Lerp(accent, Color.black, 0.12f), false);
        float width = 44f;
        root.sizeDelta = new Vector2(width, width * MapIconSprites.PinAspect);
        root.pivot = sprite.pivot / sprite.rect.size;
        Image body = root.gameObject.AddComponent<Image>();
        body.sprite = sprite;
        RectTransform head = CreateRect("Head", root);
        head.anchorMin = head.anchorMax = new Vector2(0.5f, MapIconSprites.PinHeadCentre);
        head.sizeDelta = Vector2.one * (width * MapIconSprites.PinHeadWidth * 0.78f);
        Sprite picture = string.IsNullOrEmpty(glyph) ? null : PinPicture(category, label);
        if (picture != null)
        {
            RectTransform pictureRect = CreateRect("Picture", head);
            Stretch(pictureRect);
            pictureRect.offsetMin = Vector2.one * 1.5f;
            pictureRect.offsetMax = -Vector2.one * 1.5f;
            Image image = AddImage(pictureRect, Color.white);
            image.sprite = picture;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        else if (!string.IsNullOrEmpty(glyph))
        {
            TMP_Text text = AddText(CreateRect("Glyph", head), glyph, 16, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
            text.fontStyle = FontStyles.Bold;
            text.color = ink;
        }
        if (string.IsNullOrWhiteSpace(label)) return;
        RectTransform tag = CreateRect("Name", root);
        tag.anchorMin = tag.anchorMax = new Vector2(0.5f, 0f);
        tag.pivot = new Vector2(0.5f, 1f);
        tag.anchoredPosition = new Vector2(0f, 1f);
        MainMenuRoundedImage tagSurface = GameplayHUDStyle.Surface(tag, new Color(0.99f, 0.96f, 0.89f, 0.95f), 9f);
        tagSurface.borderColor = Color.Lerp(accent, Color.black, 0.12f);
        tagSurface.borderWidth = 1.5f;
        TMP_Text name = AddText(CreateRect("Text", tag), label, 13, TextAlignmentOptions.Center);
        Stretch(name.rectTransform);
        name.textWrappingMode = TextWrappingModes.NoWrap;
        name.fontStyle = FontStyles.Bold;
        name.color = new Color(0.2f, 0.26f, 0.2f, 1f);

        bool list = label.Contains("\n");
        if (list) { name.lineSpacing = -8f; name.fontStyle = FontStyles.Normal; }
        // A character missing from every font (broken fallback material) makes TMP throw while measuring;
        // fall back to a rough width so one odd name never stops the other pins from appearing.
        Vector2 preferred;
        try { preferred = name.GetPreferredValues(label); }
        catch (System.NullReferenceException) { preferred = new Vector2(label.Length * 7.5f, list ? 16f * label.Split('\n').Length : 16f); }
        tag.sizeDelta = new Vector2(Mathf.Min(220f, preferred.x + 18f), list ? preferred.y + 8f : 20f);
    }

    static readonly Dictionary<string, Sprite> pinPictures = new();

    // Painted pin icons in Resources/UI/MapPins, picked from the marker's kind and name. Null means the pin
    // shows its letter instead (for places that have no icon yet).
    static Sprite PinPicture(MapMarkerCategory category, string label)
    {
        string name = (label ?? string.Empty).ToLowerInvariant();
        bool Has(params string[] words)
        {
            foreach (string word in words) if (name.Contains(word)) return true;
            return false;
        }
        string file = category switch
        {
            MapMarkerCategory.QuestAvailable or MapMarkerCategory.QuestTarget or MapMarkerCategory.Story => "pin_quest",
            MapMarkerCategory.FastTravel => "pin_travel",
            MapMarkerCategory.Fishing => "pin_fish",
            _ when Has("kafe", "cafe", "kopi", "makan", "restoran") => "pin_cafe",
            _ when Has("pandai besi", "blacksmith", "smith") => "pin_blacksmith",
            _ when Has("bibit", "kebun", "seed", "benih") => "pin_seed",
            _ when Has("pasar", "market") => "pin_market",
            _ when Has("hospital", "rumah sakit", "klinik", "clinic") => "pin_hospital",
            _ when Has("library", "perpus", "buku") => "pin_library",
            _ when Has("dermaga", "dock", "pelabuhan", "harbour", "harbor", "pier") => "pin_dock",
            _ when Has("ikan", "fish", "pancing") => "pin_fish",
            _ when Has("bunga", "flower", "taman", "garden") => "pin_flower",
            _ when Has("house", "rumah", "home") => "pin_home",
            _ when category == MapMarkerCategory.Shop || Has("toko", "shop", "store", "minimarket") => "pin_shop",
            _ => null
        };
        if (file == null) return null;
        if (!pinPictures.TryGetValue(file, out Sprite sprite))
        {
            Texture2D texture = Resources.Load<Texture2D>("UI/MapPins/" + file);
            sprite = texture == null ? null : Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f);
            pinPictures[file] = sprite;
        }
        return sprite;
    }

    static TMP_FontAsset titleFont;

    // Bree Serif (SIL Open Font License) for the map title; falls back to the default font when missing.
    static TMP_FontAsset TitleFont()
    {
        return GameLook.Font;
    }

    static string Glyph(MapMarkerCategory category, string label) => category switch
    {

        MapMarkerCategory.QuestAvailable => "!",
        MapMarkerCategory.QuestTarget => "!",
        MapMarkerCategory.Story => "?",
        MapMarkerCategory.FastTravel => "\u00bb",
        _ => string.IsNullOrWhiteSpace(label) ? "\u2022" : label.Trim().Substring(0, 1).ToUpperInvariant()
    };

    static MapCircleGraphic AddCircle(RectTransform rect, Color color)
    {
        if (rect.gameObject.GetComponent<CanvasRenderer>() == null)
            rect.gameObject.AddComponent<CanvasRenderer>();
        MapCircleGraphic circle = rect.gameObject.AddComponent<MapCircleGraphic>();
        circle.color = color;
        return circle;
    }

    static void CreateLegendItem(Transform parent, string label, Color color, Vector2 position, MainMenuIcon.Kind? icon = null)
    {
        RectTransform root = CreateRect($"Legend_{label}", parent);
        SetTopLeft(root, position, new Vector2(110f, 24f));
        RectTransform dot = CreateRect("Color", root);
        dot.anchorMin = dot.anchorMax = new Vector2(0f, 0.5f);
        dot.pivot = new Vector2(0f, 0.5f);
        dot.anchoredPosition = Vector2.zero;
        dot.sizeDelta = new Vector2(12f, 12f);
        AddCircle(dot, color).raycastTarget = false;
        if (icon.HasValue)
            GameplayHUDStyle.Icon(dot, icon.Value, new Color(.045f, .22f, .22f), new(.07f, .07f), new(.93f, .93f));
        TMP_Text text = AddText(CreateRect("Label", root), label, 13, TextAlignmentOptions.Left);
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(18f, 0f);
        text.rectTransform.offsetMax = Vector2.zero;
    }


    // Painted-map dressing over the open sea: small white wave strokes and a few soft clouds that drift
    // slowly. Both stay away from the islands, so nothing covers land, roads or pins.
    void AddSeaDecor(WorldMapService service)
    {
        float seaLevel = float.NegativeInfinity;
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null &&
                r.sharedMaterial.shader.name.Contains("Stylized Ocean"))
                seaLevel = Mathf.Max(seaLevel, r.bounds.max.y);
        if (float.IsNegativeInfinity(seaLevel)) return;

        float metresPerUnit = 1f;
        {
            Vector3 a = service.NormalizedToWorld(new Vector2(0f, 0.5f)), b = service.NormalizedToWorld(new Vector2(1f, 0.5f));
            metresPerUnit = Vector3.Distance(a, b) / MapWidth;
        }
        int mask = ~(1 << 4);
        bool Land(Vector2 normalized)
        {
            Vector3 world = service.NormalizedToWorld(normalized);
            foreach (Terrain terrain in Terrain.activeTerrains)
            {
                if (terrain == null || terrain.terrainData == null) continue;
                Vector3 local = world - terrain.transform.position;
                Vector3 size = terrain.terrainData.size;
                if (local.x < 0f || local.z < 0f || local.x > size.x || local.z > size.z) continue;
                if (terrain.SampleHeight(world) + terrain.transform.position.y > seaLevel - 0.3f) return true;
            }
            return Physics.Raycast(new Vector3(world.x, seaLevel + 400f, world.z), Vector3.down, out RaycastHit hit, 800f,
                mask, QueryTriggerInteraction.Ignore) && hit.point.y > seaLevel - 0.3f;
        }
        bool OpenSea(Vector2 normalized, float clearMetres)
        {
            if (Land(normalized)) return false;
            float step = clearMetres / metresPerUnit;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                Vector2 offset = new(Mathf.Cos(angle) * step / MapWidth, Mathf.Sin(angle) * step / MapHeight);
                if (Land(normalized + offset)) return false;
            }
            return true;
        }

        RectTransform decor = CreateRect("SeaDecor", mapContent);
        Stretch(decor);
        var random = new System.Random(4242);
        float Next() => (float)random.NextDouble();

        int waves = 0;
        for (int attempt = 0; attempt < 400 && waves < 70; attempt++)
        {
            Vector2 at = new(0.02f + Next() * 0.96f, 0.03f + Next() * 0.94f);
            if (!OpenSea(at, 14f)) continue;
            RectTransform wave = CreateRect("Wave", decor);
            SetNormalizedPosition(wave, at);
            float size = 22f + Next() * 14f;
            wave.sizeDelta = new Vector2(size, size / 3f);
            Image image = AddImage(wave, new Color(1f, 1f, 1f, 0.32f + Next() * 0.22f));
            image.sprite = MapIconSprites.Wave();
            image.raycastTarget = false;
            waves++;
        }

        int clouds = 0;
        for (int attempt = 0; attempt < 300 && clouds < 7; attempt++)
        {
            // Clouds gather near the edges of the map, like the frame of a painted chart.
            Vector2 at = new(Next(), Next());
            float edge = Mathf.Min(Mathf.Min(at.x, 1f - at.x), Mathf.Min(at.y, 1f - at.y));
            if (edge > 0.16f || !OpenSea(at, 45f)) continue;
            RectTransform cloud = CreateRect("Cloud", decor);
            SetNormalizedPosition(cloud, at);
            float width = 120f + Next() * 90f;
            cloud.sizeDelta = new Vector2(width, width * 0.5f);
            Image image = AddImage(cloud, new Color(1f, 1f, 1f, 0.9f));
            image.sprite = MapIconSprites.Cloud(clouds);
            image.raycastTarget = false;
            cloud.gameObject.AddComponent<MapCloudDrift>();
            clouds++;
        }
    }
    static void SetNormalizedPosition(RectTransform rect, Vector2 normalized, float width = MapWidth, float height = MapHeight)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2((normalized.x - 0.5f) * width, (normalized.y - 0.5f) * height);
    }

    static Color CategoryColor(MapMarkerCategory category) => category switch
    {
        MapMarkerCategory.Shop => new Color(0.95f, 0.65f, 0.18f, 1f),
        MapMarkerCategory.NPC => new Color(0.35f, 0.75f, 1f, 1f),
        MapMarkerCategory.QuestAvailable => new Color(1f, 0.85f, 0.15f, 1f),
        MapMarkerCategory.QuestTarget => new Color(1f, 0.28f, 0.25f, 1f),
        MapMarkerCategory.Story => new Color(0.9f, 0.35f, 1f, 1f),
        MapMarkerCategory.FastTravel => new Color(0.25f, 1f, 0.48f, 1f),
        MapMarkerCategory.Fishing => FishingSpotCue.MarkerColor,
        _ => new Color(0.56f, 0.4f, 0.74f, 1f)
    };

    static Transform FindSceneObject(string objectName)
    {
        if (string.IsNullOrWhiteSpace(objectName)) return null;
        Transform[] candidates = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Transform fallback = null;
        foreach (Transform candidate in candidates)
        {
            if (candidate == null || candidate.name != objectName || !candidate.gameObject.scene.IsValid() ||
                (WorldMapService.Instance != null && !WorldMapService.Instance.IsSceneOnCurrentMap(candidate.gameObject.scene))) continue;
            if (candidate.gameObject.activeInHierarchy) return candidate;
            fallback ??= candidate;
        }
        return fallback;
    }

    static RectTransform CreateRect(string name, Transform parent)
    {
        GameObject child = new(name, typeof(RectTransform));
        child.transform.SetParent(parent, false);
        return child.GetComponent<RectTransform>();
    }

    static Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static TMP_Text AddText(RectTransform rect, string value, int size, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = GameLook.Font;
        text.text = value;
        text.fontSize = size;
        text.color = Color.white;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableAutoSizing = size > 22;
        text.fontSizeMin = Mathf.Min(size, Mathf.Max(14, size * .85f));
        text.fontSizeMax = size;
        return text;
    }

    static Button RoundButton(Transform parent, string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        RectTransform root = CreateRect(name, parent);
        root.anchorMin = root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = position;
        root.sizeDelta = new Vector2(58f, 58f);
        MapCircleGraphic rim = AddCircle(root, GameLook.Bright);
        RectTransform face = CreateRect("Face", root);
        Stretch(face);
        face.offsetMin = new Vector2(3f, 3f); face.offsetMax = new Vector2(-3f, -3f);
        AddCircle(face, GameLook.Bright).raycastTarget = false;
        TMP_Text text = AddText(CreateRect("Text", root), label, 30, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(0f, 3f);
        text.fontStyle = FontStyles.Bold;
        text.color = GameLook.Brown;
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = rim;
        button.onClick.AddListener(action);
        return button;
    }

    static Button CreateButton(string name, Transform parent, string label, Vector2 position, Vector2 size, bool right = true)
    {
        RectTransform root = CreateRect(name, parent);
        root.anchorMin = root.anchorMax = right ? new Vector2(1f, 0f) : Vector2.zero;
        root.pivot = right ? new Vector2(1f, 0f) : Vector2.zero;
        root.anchoredPosition = position;
        root.sizeDelta = size;
        MainMenuRoundedImage surface = GameplayHUDStyle.Surface(root, new Color(0.07f, 0.16f, 0.12f, 0.86f), Mathf.Min(16f, size.y * 0.5f));
        surface.raycastTarget = true;
        surface.borderColor = new Color(0.99f, 0.95f, 0.84f, 0.35f);
        surface.borderWidth = 1.2f;
        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        TMP_Text text = AddText(CreateRect("Text", root), label, 18, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return button;
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void SetTopLeft(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    static void SetTopRight(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    sealed class MarkerView
    {
        public RectTransform root, tag;
        public Vector2 normalized;
        public WorldMapMarker source;
        public Transform sceneTarget;
        public MapMarkerCategory category;
    }
}

/// <summary>Drag, mouse wheel, dan pinch zoom untuk viewport map tanpa Update tetap.</summary>
public sealed class WorldMapViewportInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler, IPointerClickHandler
{
    RectTransform content;
    System.Func<MapDefinitionSO> definition;
    Vector2 lastPinchCenter;
    float lastPinchDistance;

    System.Func<float> fitScale;

    public void Configure(RectTransform target, System.Func<MapDefinitionSO> definitionProvider, System.Func<float> fit = null)
    {
        content = target;
        definition = definitionProvider;
        fitScale = fit;
    }

    // Zoom limits are relative to the scale at which the whole map just fits the viewport.
    float Fit => fitScale != null ? Mathf.Max(0.05f, fitScale()) : 1f;

    void Update()
    {
        if (content == null || Input.touchCount != 2) { lastPinchDistance = 0f; return; }
        Touch a = Input.GetTouch(0);
        Touch b = Input.GetTouch(1);
        Vector2 center = (a.position + b.position) * 0.5f;
        float distance = Vector2.Distance(a.position, b.position);
        if (lastPinchDistance > 1f)
        {
            Zoom((distance - lastPinchDistance) * 0.008f);
            content.anchoredPosition += center - lastPinchCenter;
            ClampContent();
        }
        lastPinchDistance = distance;
        lastPinchCenter = center;
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (content == null || Input.touchCount > 1) return;
        content.anchoredPosition += eventData.delta;
        ClampContent();
    }

    public void OnScroll(PointerEventData eventData) => Zoom(eventData.scrollDelta.y * 0.12f);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (content == null || WorldMapService.Instance == null || eventData.dragging) return;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, eventData.position,
                eventData.pressEventCamera, out Vector2 local)) return;
        Vector2 normalized = new(local.x / content.rect.width + content.pivot.x,
            local.y / content.rect.height + content.pivot.y);
        if (normalized.x < 0f || normalized.x > 1f || normalized.y < 0f || normalized.y > 1f) return;
        WorldMapService.Instance.ToggleWaypoint(normalized, "Pin Tujuan");
    }

    public void Zoom(float delta)
    {
        if (content == null) return;
        MapDefinitionSO settings = definition?.Invoke();
        float fit = Fit;
        // Never zoom out past "cover": the map photo always fills the screen, no empty edge shows.
        float min = fit;
        float max = (settings != null ? settings.maximumZoom : 3f) * fit;
        // Proportional steps feel the same at every zoom level.
        float scale = Mathf.Clamp(content.localScale.x * (1f + delta), min, max);
        content.localScale = new Vector3(scale, scale, 1f);
        ClampContent();
    }

    void LateUpdate()
    {
        // Keep covering the screen after a resize or when the map opens before layout has settled.
        if (content != null && content.localScale.x < Fit - 0.001f)
        {
            content.localScale = new Vector3(Fit, Fit, 1f);
            ClampContent();
        }
    }

    void ClampContent()
    {
        if (content == null || transform is not RectTransform viewport) return;
        Vector2 excess = Vector2.Max(Vector2.zero, (content.sizeDelta * content.localScale.x - viewport.rect.size) * 0.5f);
        Vector2 position = content.anchoredPosition;
        position.x = Mathf.Clamp(position.x, -excess.x, excess.x);
        position.y = Mathf.Clamp(position.y, -excess.y, excess.y);
        content.anchoredPosition = position;
    }
}
