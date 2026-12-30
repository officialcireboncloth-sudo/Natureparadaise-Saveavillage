using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// What waits in the swamp of the wild island at night: pairs of eyes that watch from the dark, blink, and are gone when
/// the player comes near or turns the flashlight on them; and pale wisps over the water that keep their distance.
/// Harmless, only a mood. Follows <see cref="SpookyMood.Darkness"/>. One small mesh, one draw call, no lights.
/// </summary>
public sealed class SwampFright : MonoBehaviour
{
    const int MaxEyes = 4, MaxWisps = 5;
    const float Near = 5.2f, WispSpace = 5.5f;

    struct Eyes { public Vector3 position; public float size, open, blinkAt, until, glance; public Color32 color; public bool alive, leaving; }
    struct Wisp { public Vector3 position, home; public float phase, shown, until; public bool alive; }

    static readonly Color32[] EyeColors = { new(255, 196, 70, 255), new(255, 196, 70, 255), new(190, 240, 110, 255), new(255, 74, 48, 255) };
    static readonly Color32 WispColor = new(96, 214, 190, 255);

    readonly Eyes[] eyes = new Eyes[MaxEyes];
    readonly Wisp[] wisps = new Wisp[MaxWisps];
    readonly List<Vector3> vertices = new();
    readonly List<Vector4> uvs = new();
    readonly List<Color32> colors = new();
    readonly List<int> triangles = new();
    static SwampFright instance;
    Mesh mesh;
    Material material;
    Transform player;
    float nextSearch, nextEyes, nextWisp;

    /// <summary>For tests.</summary>
    public static string Report
    {
        get
        {
            int e = 0, w = 0;
            if (instance != null) { foreach (Eyes x in instance.eyes) if (x.alive) e++; foreach (Wisp x in instance.wisps) if (x.alive) w++; }
            return $"mata {e}, cahaya rawa {w}";
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Swamp Fright");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SwampFright>();
    }

    void Awake()
    {
        Shader shader = Resources.Load<Shader>("Shaders/SwampGlow");
        if (shader == null) { enabled = false; return; }
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mesh = new Mesh { name = "Swamp Fright", hideFlags = HideFlags.HideAndDontSave };
        mesh.MarkDynamic();
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
    }

    void LateUpdate()
    {
        float dark = SpookyMood.Darkness;
        Camera cam = Camera.main;
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 2f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
        }
        if (dark <= .02f || cam == null || !WeatherSystem.IsPlayerOutdoors())
        {
            for (int i = 0; i < MaxEyes; i++) eyes[i].alive = false;
            for (int i = 0; i < MaxWisps; i++) wisps[i].alive = false;
            nextEyes = Time.time + 2.5f;
            return;
        }
        Vector3 centre = player.position;
        if (dark > .45f) Spawn(centre);
        vertices.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear();
        float dt = Time.deltaTime;
        Vector3 right = cam.transform.right, up = cam.transform.up;
        for (int i = 0; i < MaxWisps; i++) if (wisps[i].alive) Move(ref wisps[i], centre, dark, right, up, dt);
        for (int i = 0; i < MaxEyes; i++) if (eyes[i].alive) Move(ref eyes[i], centre, dark, right, up, dt);
        if (vertices.Count == 0) return;
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var draw = new RenderParams(material) { camera = cam, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(draw, mesh, 0, Matrix4x4.identity);
    }

    void Spawn(Vector3 centre)
    {
        if (Time.time >= nextEyes)
        {
            nextEyes = Time.time + Random.Range(2f, 5f);
            for (int i = 0; i < MaxEyes; i++)
            {
                if (eyes[i].alive) continue;
                if (!Spot(centre, 6.5f, 11f, false, out Vector3 at) || Lit(at)) break;
                float low = Random.value;
                eyes[i] = new Eyes
                {
                    alive = true, position = at + Vector3.up * Mathf.Lerp(.35f, 1.25f, low * low), size = Random.Range(.2f, .29f),
                    blinkAt = Time.time + Random.Range(1.2f, 3f), until = Time.time + Random.Range(5f, 13f), color = EyeColors[Random.Range(0, EyeColors.Length)]
                };
                if (Random.value < .45f) WorldAudio.Twig(at);
                break;
            }
        }
        if (Time.time < nextWisp) return;
        nextWisp = Time.time + 1.2f;
        for (int i = 0; i < MaxWisps; i++)
        {
            if (wisps[i].alive) continue;
            if (Spot(centre, 5.5f, 13f, true, out Vector3 at))
                wisps[i] = new Wisp { alive = true, position = at + Vector3.up * .8f, home = at + Vector3.up * .8f, phase = Random.Range(0f, 50f), until = Time.time + Random.Range(12f, 26f) };
            break;
        }
    }

    /// <summary>A place around the player, on dry ground or over swamp water.</summary>
    static bool Spot(Vector3 centre, float from, float to, bool overWater, out Vector3 at)
    {
        for (int n = 0; n < 8; n++)
        {
            at = centre + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(from, to);
            if (!WetlandDecor.InSwamp(at)) continue;
            float ground = FishingWaterSurface.GroundHeight(at);
            if (float.IsNegativeInfinity(ground)) continue;
            bool wet = FishingWaterSurface.TrySample(at, out float water, out _) && water > ground;
            if (wet != overWater) continue;
            at.y = wet ? water : ground;
            if (Mathf.Abs(at.y - centre.y) < 5f) return true;
        }
        at = centre;
        return false;
    }

    bool Lit(Vector3 at)
    {
        if (!Flashlight.Shining) return false;
        Vector3 to = at - player.position; to.y = 0f;
        Vector3 ahead = player.forward; ahead.y = 0f;
        return Vector3.Angle(to, ahead) < 24f;
    }

    void Move(ref Eyes e, Vector3 centre, float dark, Vector3 right, Vector3 up, float dt)
    {
        Vector3 away = e.position - centre; away.y = 0f;
        if (!e.leaving && (Time.time > e.until || away.sqrMagnitude < Near * Near || away.sqrMagnitude > 17f * 17f || Lit(e.position))) e.leaving = true;
        float want = e.leaving ? 0f : 1f;
        if (!e.leaving && Time.time > e.blinkAt)
        {
            want = 0f;
            if (Time.time > e.blinkAt + .14f) { e.blinkAt = Time.time + (Random.value < .3f ? .25f : Random.Range(1.4f, 4.5f)); e.glance = Random.Range(-1f, 1f); }
        }
        e.open = Mathf.MoveTowards(e.open, want, dt * (want > 0f && !e.leaving ? 5f : 11f));
        if (e.leaving && e.open <= 0f) { e.alive = false; return; }
        Color32 color = e.color;
        color.a = (byte)(255f * Mathf.Clamp01(dark * 1.4f));
        Vector3 at = e.position + right * (Mathf.Sin(Time.time * .7f + e.size * 90f) * .03f + e.glance * .03f);
        for (int side = -1; side <= 1; side += 2) Quad(at + right * (side * e.size * .72f), right * e.size * .8f, up * e.size * .8f, 1f, e.open, color);
    }

    void Move(ref Wisp w, Vector3 centre, float dark, Vector3 right, Vector3 up, float dt)
    {
        Vector3 away = w.position - centre; away.y = 0f;
        bool leaving = Time.time > w.until || away.sqrMagnitude > 18f * 18f;
        w.shown = Mathf.MoveTowards(w.shown, leaving ? 0f : 1f, dt / 1.8f);
        if (leaving && w.shown <= 0f) { w.alive = false; return; }
        float t = Time.time * .35f + w.phase;
        Vector3 to = w.home + new Vector3(Mathf.PerlinNoise(t, 3f) - .5f, (Mathf.PerlinNoise(t * 1.6f, 9f) - .5f) * .35f, Mathf.PerlinNoise(5f, t) - .5f) * 3.4f;
        // Draws back from the player, never lets itself be reached.
        if (away.magnitude < WispSpace) to += away.normalized * (WispSpace - away.magnitude) * 1.6f;
        w.position = Vector3.Lerp(w.position, to, 1f - Mathf.Exp(-1.3f * dt));
        float flicker = .72f + .28f * Mathf.PerlinNoise(Time.time * 2.6f, w.phase);
        Color32 color = WispColor;
        color.a = (byte)(150f * w.shown * dark * Mathf.Clamp01(flicker));
        float size = .95f + .12f * Mathf.Sin(Time.time * 1.7f + w.phase);
        Quad(w.position, right * size, up * size, 0f, 1f, color);
    }

    void Quad(Vector3 at, Vector3 right, Vector3 up, float kind, float open, Color32 color)
    {
        int first = vertices.Count;
        vertices.Add(at - right - up); vertices.Add(at + right - up); vertices.Add(at - right + up); vertices.Add(at + right + up);
        uvs.Add(new Vector4(0f, 0f, kind, open)); uvs.Add(new Vector4(1f, 0f, kind, open)); uvs.Add(new Vector4(0f, 1f, kind, open)); uvs.Add(new Vector4(1f, 1f, kind, open));
        for (int i = 0; i < 4; i++) colors.Add(color);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
        triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 3);
    }
}
