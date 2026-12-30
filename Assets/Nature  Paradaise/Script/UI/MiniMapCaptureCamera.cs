using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Foto tegak lurus dari atas untuk minimap, hanya di sekitar pemain dan dengan resolusi tinggi, jadi minimap
/// tajam (peta dunia penuh terlalu kasar bila diperbesar sedekat minimap). Difoto ulang saat pemain menjauh
/// dari pusat foto atau setiap beberapa detik. Dua RenderTexture bergantian, jadi gambar dan pusatnya selalu
/// cocok di layar.
/// </summary>
public sealed class MiniMapCaptureCamera : MonoBehaviour
{
    /// <summary>Lebar dan tinggi area yang difoto, dalam meter.</summary>
    public const float Span = 210f;
    const float RecaptureDistance = 22f;
    // Setiap foto menggambar seluruh area sekali lagi: di HP lebih jarang selama pemain tidak berpindah jauh.
    static float RefreshSeconds => PhoneView.Active ? 12f : 4f;

    static MiniMapCaptureCamera instance;

    Camera captureCamera;
    readonly RenderTexture[] buffers = new RenderTexture[2];
    int front = -1;
    Vector3 frontCentre;
    Vector3 pendingCentre;
    float lastCapture = -100f;
    bool capturing;

    /// <summary>Foto terbaru di sekitar <paramref name="player"/>, atau false bila belum ada.</summary>
    public static bool TryGet(Vector3 player, Color clearColor, out Texture texture, out Vector3 centre)
    {
        if (instance == null)
        {
            GameObject host = new("MiniMapCamera_Runtime");
            instance = host.AddComponent<MiniMapCaptureCamera>();
            DontDestroyOnLoad(host);
        }
        instance.Request(player, clearColor);
        texture = instance.front >= 0 ? instance.buffers[instance.front] : null;
        centre = instance.frontCentre;
        return texture != null;
    }

    public static void Invalidate()
    {
        if (instance != null) instance.lastCapture = -100f;
    }

    void Awake()
    {
        captureCamera = gameObject.AddComponent<Camera>();
        captureCamera.enabled = false;
        if (PhoneView.Active) captureCamera.GetUniversalAdditionalCameraData().renderShadows = false;
        captureCamera.orthographic = true;
        captureCamera.clearFlags = CameraClearFlags.SolidColor;
        captureCamera.allowHDR = false;
        captureCamera.allowMSAA = false;
        captureCamera.useOcclusionCulling = false;
        captureCamera.depth = -101f;
        captureCamera.aspect = 1f;
        captureCamera.orthographicSize = Span * 0.5f;
        int uiLayer = LayerMask.NameToLayer("UI");
        captureCamera.cullingMask = uiLayer >= 0 ? ~(1 << uiLayer) : ~0;
        RenderPipelineManager.beginCameraRendering += BeforeRender;
        RenderPipelineManager.endCameraRendering += AfterRender;
    }

    void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeRender;
        RenderPipelineManager.endCameraRendering -= AfterRender;
        foreach (RenderTexture buffer in buffers)
            if (buffer != null) { buffer.Release(); Destroy(buffer); }
        if (instance == this) instance = null;
    }

    void Request(Vector3 player, Color clearColor)
    {
        if (capturing) return;
        Vector2 moved = new(player.x - frontCentre.x, player.z - frontCentre.z);
        bool stale = front < 0 || moved.magnitude > RecaptureDistance || Time.unscaledTime - lastCapture > RefreshSeconds;
        if (!stale) return;
        int resolution = PhoneView.Active ? 512 : 896;
        int back = front == 0 ? 1 : 0;
        if (buffers[back] == null || buffers[back].width != resolution)
        {
            if (buffers[back] != null) { buffers[back].Release(); Destroy(buffers[back]); }
            buffers[back] = new RenderTexture(resolution, resolution, 16, RenderTextureFormat.ARGB32)
            {
                name = "MiniMap_Local",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = true,
                autoGenerateMips = true,
                anisoLevel = 2
            };
            buffers[back].Create();
        }
        // Snap the centre to whole texels so repeated captures line up and the picture does not shimmer.
        float texel = Span / resolution;
        pendingCentre = new Vector3(Mathf.Round(player.x / texel) * texel, player.y, Mathf.Round(player.z / texel) * texel);
        transform.SetPositionAndRotation(pendingCentre + Vector3.up * 160f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
        captureCamera.nearClipPlane = 0.3f;
        captureCamera.farClipPlane = 400f;
        captureCamera.backgroundColor = clearColor;
        captureCamera.targetTexture = buffers[back];
        StartCoroutine(CaptureOneFrame(back));
    }

    IEnumerator CaptureOneFrame(int back)
    {
        capturing = true;
        captureCamera.enabled = true;
        yield return new WaitForEndOfFrame();
        captureCamera.enabled = false;
        front = back;
        frontCentre = pendingCentre;
        lastCapture = Time.unscaledTime;
        capturing = false;
    }

    // Only while this camera renders: no distance fog, full terrain detail, and none of the things that would
    // look wrong frozen into a map (the player, the cloud-shadow sheet, rain and other particles).
    bool savedFog;
    readonly List<(Terrain terrain, float basemap)> savedTerrains = new();
    readonly List<Renderer> hidden = new();

    void BeforeRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera != captureCamera) return;
        savedFog = RenderSettings.fog;
        RenderSettings.fog = false;
        MapCaptureDaylight.Push();
        savedTerrains.Clear();
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null) continue;
            savedTerrains.Add((terrain, terrain.basemapDistance));
            terrain.basemapDistance = 100000f;
        }
        hidden.Clear();
        PlayerController player = FindFirstObjectByType<PlayerController>();
        if (player != null) Hide(player.GetComponentsInChildren<Renderer>());
        foreach (RuntimeTerrainCloudShadow shadow in FindObjectsByType<RuntimeTerrainCloudShadow>(FindObjectsSortMode.None))
            Hide(shadow.GetComponents<Renderer>());
        Hide(FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None));
    }

    void Hide(IEnumerable<Renderer> renderers)
    {
        foreach (Renderer r in renderers)
            if (r != null && r.enabled) { r.enabled = false; hidden.Add(r); }
    }

    void AfterRender(ScriptableRenderContext context, Camera camera)
    {
        if (camera != captureCamera) return;
        RenderSettings.fog = savedFog;
        MapCaptureDaylight.Pop();
        foreach (var (terrain, basemap) in savedTerrains)
            if (terrain != null) terrain.basemapDistance = basemap;
        savedTerrains.Clear();
        foreach (Renderer r in hidden) if (r != null) r.enabled = true;
        hidden.Clear();
    }
}
