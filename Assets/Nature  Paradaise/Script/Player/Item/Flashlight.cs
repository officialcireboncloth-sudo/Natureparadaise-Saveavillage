using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The beam of the flashlight item ("Senter"): lit while the flashlight is in the hand, F or the mobile use button
/// switches it. One spot light without shadows, so it stays cheap on phones.
/// It lives outside the world scene on purpose: OutdoorNightLighting switches every lamp of that scene on its own.
/// </summary>
[DefaultExecutionOrder(1200)] // after PlayerHeldTools has posed the model
public sealed class Flashlight : MonoBehaviour
{
    const float Pitch = 24f, SourceHeight = 2.1f, Range = 19f, Cone = 76f, InnerCone = 30f, Brightness = 60f;
    static readonly Color Warm = new(1f, .95f, .86f);

    /// <summary>Switch position; kept while other items are in the hand.</summary>
    public static bool SwitchedOn { get; private set; } = true;

    /// <summary>The lamp is in the hand and on.</summary>
    public static bool Shining { get; private set; }

    Light beam;
    PlayerToolHotbar hotbar;
    PlayerHeldTools hands;
    GameObject model;
    Renderer lens;
    MaterialPropertyBlock lensLook;
    float nextSearch, power;

    static readonly int BeamId = Shader.PropertyToID("_FlashlightBeam"), ForwardId = Shader.PropertyToID("_FlashlightForward"),
        EmissionId = Shader.PropertyToID("_EmissionColor");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SwitchedOn = true;
        var go = new GameObject("Flashlight Beam");
        DontDestroyOnLoad(go);
        go.AddComponent<Flashlight>();
    }

    /// <summary>Forward along the player's facing, tilted down to the ground.</summary>
    public static Vector3 BeamDirection(Transform player) => player.rotation * Quaternion.Euler(Pitch, 0f, 0f) * Vector3.forward;

    void Awake()
    {
        lensLook = new MaterialPropertyBlock();
        beam = gameObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.color = Warm;
        beam.range = Range;
        beam.spotAngle = Cone;
        beam.innerSpotAngle = InnerCone;
        beam.shadows = LightShadows.None;
        beam.renderMode = LightRenderMode.ForcePixel;
        beam.enabled = false;
        Shining = false;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Shader.SetGlobalVector(BeamId, Vector4.zero);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => nextSearch = 0f;

    void Update()
    {
        if (hotbar == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            hotbar = FindFirstObjectByType<PlayerToolHotbar>();
            hands = hotbar != null ? hotbar.GetComponent<PlayerHeldTools>() : null;
            return;
        }
        if (hotbar.SelectedTool == PlayerToolType.Flashlight && hotbar.IsUsePressed(PlayerToolType.Flashlight, hotbar))
            SwitchedOn = !SwitchedOn;
    }

    void LateUpdate()
    {
        // The model is hidden while carrying, riding or fishing; the light goes with it.
        GameObject held = hotbar != null && hands != null && hotbar.isActiveAndEnabled &&
            hotbar.SelectedTool == PlayerToolType.Flashlight ? hands.ActiveVisual : null;
        bool on = held != null && SwitchedOn;
        power = held == null ? 0f : Mathf.MoveTowards(power, on ? 1f : 0f, Time.deltaTime / .12f);
        if (held != model)
        {
            model = held;
            lens = held != null ? held.transform.Find("Lens")?.GetComponent<Renderer>() : null;
        }
        if (lens != null)
        {
            lensLook.SetColor(EmissionId, Warm * (power * 2.2f));
            lens.SetPropertyBlock(lensLook);
        }
        beam.enabled = power > 0f;
        Shining = power > .5f;
        if (!beam.enabled) { Shader.SetGlobalVector(BeamId, Vector4.zero); return; }
        // From above the head rather than from the hand: a low source would only graze the ground.
        Transform player = hotbar.transform;
        Vector3 forward = BeamDirection(player);
        transform.SetPositionAndRotation(player.position + Vector3.up * SourceHeight + player.forward * .25f, Quaternion.LookRotation(forward));
        // The swamp picture is darkened as a whole at night; the beam makes up for it and cuts through.
        beam.intensity = Brightness * power * (1f + 1.1f * SpookyMood.Darkness);
        Vector3 at = transform.position;
        Shader.SetGlobalVector(BeamId, new Vector4(at.x, at.y, at.z, power));
        Shader.SetGlobalVector(ForwardId, new Vector4(forward.x, forward.y, forward.z, Mathf.Cos(Cone * .5f * Mathf.Deg2Rad)));
    }
}
