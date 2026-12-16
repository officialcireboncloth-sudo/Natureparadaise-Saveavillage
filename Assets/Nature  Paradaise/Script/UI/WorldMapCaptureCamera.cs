using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Membuat satu snapshot ortografik terrain/world untuk background map. Camera aktif
/// satu frame saja; RenderTexture dipakai ulang hingga scene atau ukuran world berubah.
/// </summary>
public sealed class WorldMapCaptureCamera : MonoBehaviour
{
    static WorldMapCaptureCamera instance;

    Camera captureCamera;
    RenderTexture texture;
    Bounds capturedBounds;
    int capturedSceneCount = -1;
    string capturedMapId;
    float capturedRotation;
    bool dirty = true;
    bool captureQueued;

    public static Texture Request(WorldMapService service, bool force = false)
    {
        if (service == null || service.Definition == null || !service.UseTopDownCapture)
            return null;
        EnsureExists();
        instance.QueueCapture(service, force);
        return instance.texture;
    }

    public static void Invalidate()
    {
        if (instance != null) instance.dirty = true;
    }

    static void EnsureExists()
    {
        if (instance != null) return;
        GameObject host = new("WorldMapTopDownCamera_Runtime");
        instance = host.AddComponent<WorldMapCaptureCamera>();
        DontDestroyOnLoad(host);
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        captureCamera = gameObject.AddComponent<Camera>();
        captureCamera.enabled = false;
        captureCamera.orthographic = true;
        captureCamera.usePhysicalProperties = false;
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.allowHDR = false;
        captureCamera.allowMSAA = false;
        captureCamera.useOcclusionCulling = false;
        captureCamera.depth = -100f;
        int uiLayer = LayerMask.NameToLayer("UI");
        captureCamera.cullingMask = uiLayer >= 0 ? ~(1 << uiLayer) : ~0;
        SceneManager.sceneLoaded += MarkDirty;
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        RenderPipelineManager.endCameraRendering += AfterRender;
    }

    // Only while this camera renders: the map camera sits 100+ m above the world, so distance fog would wash
    // the whole map out, and terrains would switch to their far-away base map (a flat dark tile on some
    // islands). Both are turned off for the snapshot and restored straight after; the game view is untouched.
    bool savedFog;
    readonly System.Collections.Generic.List<(Terrain terrain, float basemap)> savedTerrains = new();
    readonly System.Collections.Generic.List<Renderer> savedHidden = new();

    void BeforeRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera != captureCamera && (detailCamera == null || camera != detailCamera)) return;
        savedFog = RenderSettings.fog;
        RenderSettings.fog = false;
        MapCaptureDaylight.Push();
        savedTerrains.Clear();
        foreach (Renderer r in savedHidden) if (r != null) r.enabled = true;
        savedHidden.Clear();
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null) continue;
            savedTerrains.Add((terrain, terrain.basemapDistance));
            terrain.basemapDistance = 100000f;
        }
        // The cloud shadow is a dark sheet draped over the ground around the game camera; seen from above it
        // becomes a dark square on the map.
        savedHidden.Clear();
        foreach (RuntimeTerrainCloudShadow shadow in FindObjectsByType<RuntimeTerrainCloudShadow>(FindObjectsSortMode.None))
        {
            Renderer r = shadow.GetComponent<Renderer>();
            if (r != null && r.enabled) { r.enabled = false; savedHidden.Add(r); }
        }
    }

    void AfterRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera != captureCamera && (detailCamera == null || camera != detailCamera)) return;
        RenderSettings.fog = savedFog;
        MapCaptureDaylight.Pop();
        foreach (var (terrain, basemap) in savedTerrains)
            if (terrain != null) terrain.basemapDistance = basemap;
        savedTerrains.Clear();
        foreach (Renderer r in savedHidden) if (r != null) r.enabled = true;
        savedHidden.Clear();
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        RenderPipelineManager.endCameraRendering -= AfterRender;
        SceneManager.sceneLoaded -= MarkDirty;
        ReleaseTexture();
        foreach (RenderTexture detail in detailTextures) if (detail != null) { detail.Release(); Destroy(detail); }
        if (instance == this) instance = null;
    }

    void MarkDirty(Scene scene, LoadSceneMode mode) => dirty = true;

    void QueueCapture(WorldMapService service, bool force)
    {
        Bounds bounds = service.WorldBounds;
        bool boundsChanged = capturedBounds.size != bounds.size || capturedBounds.center != bounds.center;
        bool mapChanged = !string.Equals(capturedMapId, service.CurrentMapId, System.StringComparison.OrdinalIgnoreCase);
        bool rotationChanged = !Mathf.Approximately(capturedRotation, service.MapRotationDegrees);
        if (!force && !dirty && !boundsChanged && !mapChanged && !rotationChanged &&
            capturedSceneCount == SceneManager.sceneCount && texture != null)
            return;
        Configure(service, bounds);
        if (!captureQueued) StartCoroutine(CaptureOneFrame());
    }

    void Configure(WorldMapService service, Bounds bounds)
    {
        MapDefinitionSO definition = service.Definition;
        float rotationRadians = service.MapRotationDegrees * Mathf.Deg2Rad;
        float absCos = Mathf.Abs(Mathf.Cos(rotationRadians));
        float absSin = Mathf.Abs(Mathf.Sin(rotationRadians));
        float width = Mathf.Max(1f, bounds.size.x * absCos + bounds.size.z * absSin);
        float depth = Mathf.Max(1f, bounds.size.x * absSin + bounds.size.z * absCos);
        int baseResolution = Application.isMobilePlatform
            ? definition.mobileCaptureResolution
            : definition.desktopCaptureResolution;
        float largest = Mathf.Max(width, depth);
        int targetWidth = Mathf.Max(256, Mathf.RoundToInt(baseResolution * width / largest));
        int targetHeight = Mathf.Max(256, Mathf.RoundToInt(baseResolution * depth / largest));

        if (texture == null || texture.width != targetWidth || texture.height != targetHeight)
        {
            ReleaseTexture();
            texture = new RenderTexture(targetWidth, targetHeight, 16, RenderTextureFormat.ARGB32)
            {
                name = "WorldMap_TopDownSnapshot",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            texture.Create();
        }

        float cameraHeight = bounds.max.y + Mathf.Max(100f, bounds.size.y + 20f);
        // Strict vertical orthographic capture; yaw follows the editable map layout angle.
        transform.SetPositionAndRotation(new Vector3(bounds.center.x, cameraHeight, bounds.center.z),
            Quaternion.AngleAxis(service.MapRotationDegrees, Vector3.up) *
            Quaternion.LookRotation(Vector3.down, Vector3.forward));
        transform.localScale = Vector3.one;
        captureCamera.orthographic = true;
        captureCamera.orthographicSize = depth * 0.5f;
        captureCamera.aspect = width / depth;
        captureCamera.nearClipPlane = 0.1f;
        captureCamera.farClipPlane = Mathf.Max(500f, cameraHeight - bounds.min.y + 100f);
        captureCamera.backgroundColor = service.IsWorldMap ? definition.captureClearColor : service.CurrentBackgroundColor;
        captureCamera.targetTexture = texture;
        capturedBounds = bounds;
        capturedMapId = service.CurrentMapId;
        capturedRotation = service.MapRotationDegrees;
    }

    IEnumerator CaptureOneFrame()
    {
        captureQueued = true;
        // Camera tambahan dirender oleh URP pada frame berikutnya, lalu langsung dimatikan.
        captureCamera.enabled = true;
        yield return new WaitForEndOfFrame();
        captureCamera.enabled = false;
        captureQueued = false;
        dirty = false;
        capturedSceneCount = SceneManager.sceneCount;
    }

    // ---------- sharp detail of the part of the map on screen ----------
    // The whole-world photo has a fixed size, so it softens when the player zooms in. After the view settles,
    // a second camera photographs just the visible part at screen resolution (like the minimap camera) and
    // the map lays that sharp photo over the same spot.
    Camera detailCamera;
    readonly RenderTexture[] detailTextures = new RenderTexture[2];
    int detailIndex;
    bool detailBusy;

    public static bool RequestDetail(WorldMapService service, Rect normalized, int pixelsWide, int pixelsHigh,
        System.Action<Texture, Rect> done)
    {
        if (service == null || service.Definition == null || !service.UseTopDownCapture) return false;
        EnsureExists();
        if (instance.detailBusy || instance.captureQueued) return false;
        instance.StartCoroutine(instance.CaptureDetail(service, normalized, pixelsWide, pixelsHigh, done));
        return true;
    }

    IEnumerator CaptureDetail(WorldMapService service, Rect normalized, int pixelsWide, int pixelsHigh,
        System.Action<Texture, Rect> done)
    {
        detailBusy = true;
        if (detailCamera == null)
        {
            GameObject host = new("WorldMapDetailCamera");
            host.transform.SetParent(transform, false);
            detailCamera = host.AddComponent<Camera>();
            detailCamera.CopyFrom(captureCamera);
            detailCamera.targetTexture = null;
            detailCamera.enabled = false;
        }
        int w = Mathf.Clamp(pixelsWide, 64, 4096), h = Mathf.Clamp(pixelsHigh, 64, 4096);
        RenderTexture target = detailTextures[detailIndex];
        if (target == null || target.width != w || target.height != h)
        {
            if (target != null) { target.Release(); Destroy(target); }
            target = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32)
            {
                name = "WorldMap_Detail",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            target.Create();
            detailTextures[detailIndex] = target;
        }

        Bounds bounds = service.WorldBounds;
        float mapWide = Vector3.Distance(service.NormalizedToWorld(new Vector2(0f, 0.5f)), service.NormalizedToWorld(new Vector2(1f, 0.5f)));
        float mapHigh = Vector3.Distance(service.NormalizedToWorld(new Vector2(0.5f, 0f)), service.NormalizedToWorld(new Vector2(0.5f, 1f)));
        float wideMetres = Mathf.Max(1f, mapWide * normalized.width);
        float highMetres = Mathf.Max(1f, mapHigh * normalized.height);
        Vector3 centre = service.NormalizedToWorld(normalized.center);
        float cameraHeight = bounds.max.y + Mathf.Max(100f, bounds.size.y + 20f);
        detailCamera.transform.SetPositionAndRotation(new Vector3(centre.x, cameraHeight, centre.z),
            Quaternion.AngleAxis(service.MapRotationDegrees, Vector3.up) * Quaternion.LookRotation(Vector3.down, Vector3.forward));
        detailCamera.targetTexture = target;
        detailCamera.orthographic = true;
        detailCamera.orthographicSize = highMetres * 0.5f;
        detailCamera.aspect = wideMetres / highMetres;
        detailCamera.nearClipPlane = 0.1f;
        detailCamera.farClipPlane = Mathf.Max(500f, cameraHeight - bounds.min.y + 100f);
        detailCamera.backgroundColor = captureCamera.backgroundColor;
        detailCamera.depth = -99f;

        detailCamera.enabled = true;
        yield return new WaitForEndOfFrame();
        detailCamera.enabled = false;
        detailIndex = 1 - detailIndex;
        detailBusy = false;
        done?.Invoke(target, normalized);
    }

    void ReleaseTexture()
    {
        if (captureCamera != null) captureCamera.targetTexture = null;
        if (texture == null) return;
        texture.Release();
        Destroy(texture);
        texture = null;
    }
}

/// <summary>
/// Cahaya siang hari khusus selama kamera peta/minimap memotret, supaya peta selalu terang dan jelas walau di
/// dalam game sedang sore atau malam. Dikembalikan persis setelah foto selesai; tampilan game tidak berubah.
/// </summary>
static class MapCaptureDaylight
{
    static Light sun;
    static Quaternion sunRotation;
    static float sunIntensity, shadowStrength;
    static Color sunColor, ambientSky, ambientEquator, ambientGround, ambientFlat;
    static float ambientIntensity;
    static bool active;

    public static void Push()
    {
        if (active) return;
        active = true;
        PaintSea();
        sun = RenderSettings.sun;
        if (sun == null)
            foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional && light.isActiveAndEnabled) { sun = light; break; }
        if (sun != null)
        {
            sunRotation = sun.transform.rotation;
            sunIntensity = sun.intensity;
            sunColor = sun.color;
            shadowStrength = sun.shadowStrength;
            // High late-morning sun from the south-east: short soft shadows that still show relief.
            sun.transform.rotation = Quaternion.Euler(58f, -35f, 0f);
            sun.intensity = 1.3f;
            sun.color = new Color(1f, 0.97f, 0.9f);
            sun.shadowStrength = 0.55f;
        }
        ambientSky = RenderSettings.ambientSkyColor;
        ambientEquator = RenderSettings.ambientEquatorColor;
        ambientGround = RenderSettings.ambientGroundColor;
        ambientFlat = RenderSettings.ambientLight;
        ambientIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.74f, 0.84f);
        RenderSettings.ambientEquatorColor = new Color(0.56f, 0.6f, 0.6f);
        RenderSettings.ambientGroundColor = new Color(0.38f, 0.36f, 0.32f);
        RenderSettings.ambientLight = new Color(0.6f, 0.64f, 0.68f);
        RenderSettings.ambientIntensity = Mathf.Max(ambientIntensity, 1.1f);
    }

    static readonly System.Collections.Generic.List<Renderer> oceans = new();
    static MaterialPropertyBlock seaBlock;
    static float oceanSearchTime = -100f;

    // The map shows a bright, friendly sea (like a painted map) instead of the deep navy seen in game.
    static void PaintSea()
    {
        if (Time.realtimeSinceStartup - oceanSearchTime > 20f || oceans.Exists(r => r == null))
        {
            oceanSearchTime = Time.realtimeSinceStartup;
            oceans.Clear();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null &&
                    r.sharedMaterial.shader.name.Contains("Stylized Ocean"))
                    oceans.Add(r);
        }
        seaBlock ??= new MaterialPropertyBlock();
        seaBlock.Clear();
        seaBlock.SetColor("_DeepColor", new Color(0.15f, 0.45f, 0.68f));
        seaBlock.SetColor("_ShelfColor", new Color(0.2f, 0.53f, 0.74f));
        seaBlock.SetColor("_ShallowColor", new Color(0.36f, 0.72f, 0.8f));
        seaBlock.SetColor("_SkyColor", new Color(0.34f, 0.62f, 0.84f));
        seaBlock.SetColor("_RippleColor", new Color(0.4f, 0.68f, 0.86f));
        foreach (Renderer r in oceans) if (r != null) r.SetPropertyBlock(seaBlock);
    }

    static void RestoreSea()
    {
        foreach (Renderer r in oceans) if (r != null) r.SetPropertyBlock(null);
    }

    public static void Pop()
    {
        if (!active) return;
        active = false;
        RestoreSea();
        if (sun != null)
        {
            sun.transform.rotation = sunRotation;
            sun.intensity = sunIntensity;
            sun.color = sunColor;
            sun.shadowStrength = shadowStrength;
        }
        RenderSettings.ambientSkyColor = ambientSky;
        RenderSettings.ambientEquatorColor = ambientEquator;
        RenderSettings.ambientGroundColor = ambientGround;
        RenderSettings.ambientLight = ambientFlat;
        RenderSettings.ambientIntensity = ambientIntensity;
    }
}
