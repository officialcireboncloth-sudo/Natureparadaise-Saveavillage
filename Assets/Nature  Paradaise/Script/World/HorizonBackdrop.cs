using UnityEngine;

/// <summary>
/// Distant mountain ranges on the horizon all around the islands, painted on HD panorama strips (no scene edits).
/// They are painted into the sky itself: each frame the world's six-sided skybox is shown through a copy that uses the
/// "Nature Paradise/Skybox With Horizon" shader (same faces, tint and exposure, so the day/night and weather changes
/// made to the original carry over), which lays the strips over the sky's sea line. So the mountains rise from the
/// sea beyond the islands at every camera angle, also for the orthographic game camera, and dim with the sky at night.
/// Strips live in Resources/World/Horizon: Horizon_Far (snowy peaks in blue haze) and optionally Horizon_Near
/// (greener hills and cliffs in front). Each is a seamless RGBA panorama with a transparent sky, repeated a few times
/// around the compass; how many degrees it rises follows the picture's own proportions. Without Horizon_Far nothing
/// changes. Interiors (no skybox) are left alone.
/// </summary>
public sealed class HorizonBackdrop : MonoBehaviour
{
    const string Folder = "World/Horizon/";
    // Far: snowy alps, 3 tiles around the compass, foot a little under the sea line so its misty base melts in.
    // Near: hills, 4 tiles, slightly lower and turned so the tiles of the two strips never line up.
    // The skybox paints its sea line at about -16.4 degrees, below the true horizon.
    const float FarRepeats = 3f, FarFoot = -17f, NearRepeats = 4f, NearFoot = -17.4f, NearTurn = .37f;

    static readonly int FarMap = Shader.PropertyToID("_FarMap"), FarPlace = Shader.PropertyToID("_FarPlace");
    static readonly int NearMap = Shader.PropertyToID("_NearMap"), NearPlace = Shader.PropertyToID("_NearPlace");
    static readonly int NearOn = Shader.PropertyToID("_NearOn");
    static readonly int Tint = Shader.PropertyToID("_Tint"), Exposure = Shader.PropertyToID("_Exposure");
    static readonly int Rotation = Shader.PropertyToID("_Rotation");

    /// <summary>Test helper: used for the far strip when Horizon_Far is not imported yet.</summary>
    public static Texture2D DebugFarTexture;

    static HorizonBackdrop instance;
    Shader shader;
    Texture2D far, near;
    bool loaded;
    Material source, painted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Horizon Backdrop");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HorizonBackdrop>();
    }

    /// <summary>Test helper: loads the strips again (after a new texture was given).</summary>
    public static void DebugRebuild()
    {
        if (instance == null) return;
        instance.loaded = false;
        instance.source = null;
    }

    /// <summary>Test helper: whether the sky shown now carries the mountains.</summary>
    public static bool DebugActive => instance != null && instance.painted != null && RenderSettings.skybox == instance.painted;

    void Load()
    {
        loaded = true;
        // The material in Resources keeps the shader in builds.
        var template = Resources.Load<Material>(Folder + "HorizonBackdrop");
        shader = template != null ? template.shader : null;
        far = Resources.Load<Texture2D>(Folder + "Horizon_Far");
        if (far == null) far = DebugFarTexture;
        near = Resources.Load<Texture2D>(Folder + "Horizon_Near");
    }

    void LateUpdate()
    {
        if (!loaded) Load();
        Material sky = RenderSettings.skybox;
        if (shader == null || far == null || sky == null) return;
        if (sky != painted)
        {
            // A new sky was put up (day/night keeps re-applying its own, which is fine): paint over that one.
            if (sky.shader.name != "Skybox/6 Sided") return;
            if (sky != source)
            {
                source = sky;
                if (painted != null) Destroy(painted);
                painted = new Material(sky) { name = sky.name + " + Horizon", shader = shader };
                painted.SetTexture(FarMap, far);
                painted.SetVector(FarPlace, Place(far, FarRepeats, FarFoot, 0f));
                painted.SetFloat(NearOn, near != null ? 1f : 0f);
                if (near != null)
                {
                    painted.SetTexture(NearMap, near);
                    painted.SetVector(NearPlace, Place(near, NearRepeats, NearFoot, NearTurn));
                }
            }
            RenderSettings.skybox = painted;
            // The day/night cycle lit the original this frame: take over its tint, exposure and turn.
            if (source.HasProperty(Tint)) painted.SetColor(Tint, source.GetColor(Tint));
            if (source.HasProperty(Exposure)) painted.SetFloat(Exposure, source.GetFloat(Exposure));
            if (source.HasProperty(Rotation)) painted.SetFloat(Rotation, source.GetFloat(Rotation));
        }
    }

    // x: repeats, y: elevation of the bottom edge, z: degrees spanned (one tile is 360/repeats degrees wide and keeps
    // the picture's proportions), w: compass turn.
    static Vector4 Place(Texture texture, float repeats, float foot, float turn) =>
        new(repeats, foot, 360f / repeats * texture.height / Mathf.Max(1, texture.width), turn);

    void OnDestroy()
    {
        if (painted != null && RenderSettings.skybox == painted && source != null) RenderSettings.skybox = source;
        if (painted != null) Destroy(painted);
    }
}
