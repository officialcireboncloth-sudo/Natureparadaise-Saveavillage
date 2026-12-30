using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Night mood for the swamp of the wild island (Pulau C), and only there: the moon light sinks, the picture
/// turns cold and pale, and thin mist creeps over the water and the mud. By day only a trace of mist is left.
/// No scene edits: the swamp comes from <see cref="WetlandDecor.InSwamp"/> plus the water found around the player.
/// The mist (GroundMist.shader) is a low mesh laid over the terrain and the water, faded out before the screen edge, so
/// it never covers the view. <see cref="DayNightCycle"/> reads <see cref="Darkness"/>.
/// </summary>
[DefaultExecutionOrder(500)]
public sealed class SpookyMood : MonoBehaviour
{
    const float FadeSeconds = 3f, SampleEvery = .4f;
    const float NightDensity = .46f, DayDensity = .07f;
    static readonly Color NightMist = new(.36f, .46f, .48f), DayMist = new(.82f, .87f, .86f);

    // Mist mesh: a square of cells around the player, moved in whole cells so its vertices never slide on the ground.
    const int Cells = 32, Rim = 8;
    const float CellSize = 2f;
    const int Side = Cells + 1, Wide = Side + Rim * 2;
    static readonly float[] LayerHeight = { .18f, .6f }, LayerShare = { 1f, .75f };

    static SpookyMood instance;

    /// <summary>0 outside the swamp, 1 well inside (already faded).</summary>
    public static float Zone { get; private set; }
    /// <summary>How much the night should sink here: Zone at night, 0 by day.</summary>
    public static float Darkness { get; private set; }

    Transform player;
    float nextPlayerSearch, nextSample, target, swampTarget, swamp;
    bool placed;
    Volume look;
    VolumeProfile lookProfile;
    Material mist;
    Mesh sheet;
    Vector2Int sheetCell = new(int.MinValue, 0);
    bool sheetEmpty = true;
    /// <summary>Ground or water height of a grid point; NaN = no ground. Filled once per point, terrain does not change.</summary>
    readonly Dictionary<Vector2Int, (float height, bool wet)> samples = new();
    readonly (float height, bool wet)[] window = new (float, bool)[Wide * Wide];
    readonly float[] rows = new float[Wide * Wide], amounts = new float[Side * Side];
    readonly List<Vector3> vertices = new();
    readonly List<Color32> colors = new();
    readonly List<int> triangles = new();
    Texture2D noise;

    static readonly int ColorId = Shader.PropertyToID("_Color"), DensityId = Shader.PropertyToID("_Density"),
        PlayerId = Shader.PropertyToID("_Player"), NoiseId = Shader.PropertyToID("_NoiseTex");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("Spooky Mood");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SpookyMood>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Zone = Darkness = 0f;
        if (look != null) look.weight = 0f;
    }
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) { player = null; placed = false; nextPlayerSearch = 0f; samples.Clear(); sheetCell = new(int.MinValue, 0); }

    void OnDestroy()
    {
        if (mist != null) Destroy(mist);
        if (sheet != null) Destroy(sheet);
        if (noise != null) Destroy(noise);
        if (lookProfile != null) Destroy(lookProfile);
    }

    void LateUpdate()
    {
        if (player == null && Time.unscaledTime >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.unscaledTime + 2f;
            var controller = FindFirstObjectByType<PlayerController>();
            player = controller != null ? controller.transform : null;
        }
        bool outdoors = player != null;
        if (outdoors && Time.unscaledTime >= nextSample)
        {
            nextSample = Time.unscaledTime + SampleEvery;
            outdoors = WeatherSystem.IsPlayerOutdoors();
            target = outdoors ? ZoneAt(player.position) : 0f;
            swampTarget = outdoors && WetlandDecor.InSwamp(player.position) ? 1f : 0f;
            if (!outdoors) Zone = swamp = 0f;
            // Loading inside the swamp starts in the mood instead of fading into it.
            else if (!placed) { Zone = target; swamp = swampTarget; placed = true; }
        }
        if (player == null) target = Zone = swampTarget = swamp = 0f;
        Zone = Mathf.MoveTowards(Zone, target, Time.deltaTime / FadeSeconds);
        swamp = Mathf.MoveTowards(swamp, swampTarget, Time.deltaTime / FadeSeconds);

        var clock = TimeManager.Instance;
        float night = clock != null ? 1f - DayNightCycle.GetDaylightWeight(clock.CurrentTimeHours) : 0f;
        float eased = Mathf.SmoothStep(0f, 1f, Zone);
        Darkness = eased * night;
        ApplyLook(Darkness);
        if (swamp > .002f && player != null) DrawMist(swamp * Mathf.Lerp(DayDensity, NightDensity, night), night);
    }

    // ---- Where ----

    /// <summary>The swamp box also covers dry land, so the mood needs swamp water in view.</summary>
    static float ZoneAt(Vector3 at)
    {
        if (!WetlandDecor.InSwamp(at)) return 0f;
        int wet = 0;
        for (int i = 0; i < 17; i++)
        {
            Vector3 p = i == 0 ? at : at + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * (i <= 8 ? 9f : 20f);
            if (FishingWaterSurface.TrySample(p, out _, out _)) wet++;
        }
        return Mathf.SmoothStep(0f, 1f, wet / 2f);
    }

    // ---- Picture ----

    void ApplyLook(float weight)
    {
        if (look == null)
        {
            if (weight <= .001f) return;
            var go = new GameObject("Spooky Look");
            go.transform.SetParent(transform, false);
            look = go.AddComponent<Volume>();
            look.isGlobal = true;
            look.priority = 10; // above the garden look (5), below the interior look (20)
            lookProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            var grade = lookProfile.Add<ColorAdjustments>();
            grade.postExposure.Override(-.55f);
            grade.contrast.Override(16f);
            grade.saturation.Override(-48f);
            grade.colorFilter.Override(new Color(.8f, 1f, .94f));
            // The dark closes in from the edges; the middle around the player stays readable.
            var edge = lookProfile.Add<Vignette>();
            edge.color.Override(new Color(.01f, .025f, .03f));
            edge.intensity.Override(.42f);
            edge.smoothness.Override(.55f);
            look.sharedProfile = lookProfile;
        }
        look.weight = weight;
    }

    void DrawMist(float density, float night)
    {
        Camera cam = Camera.main;
        if (cam == null || !EnsureMist()) return;
        Vector3 feet = player.position;
        var cell = new Vector2Int(Mathf.RoundToInt(feet.x / CellSize), Mathf.RoundToInt(feet.z / CellSize));
        if (sheetCell.x == int.MinValue || Mathf.Abs(cell.x - sheetCell.x) > 1 || Mathf.Abs(cell.y - sheetCell.y) > 1) LayMist(cell);
        if (sheetEmpty) return;
        Color color = Color.Lerp(DayMist, NightMist, night);
        var weather = WeatherSystem.Instance;
        if (weather != null) color += new Color(.3f, .34f, .38f) * weather.CurrentLightningFlash;
        mist.SetColor(ColorId, color);
        mist.SetFloat(DensityId, density);
        mist.SetVector(PlayerId, feet);
        // Only the game camera: the mini map and world map cameras must not see the mist.
        var draw = new RenderParams(mist) { camera = cam, layer = 0, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(draw, sheet, 0, Matrix4x4.Translate(new Vector3(sheetCell.x * CellSize, 0f, sheetCell.y * CellSize)));
    }

    /// <summary>Lays both layers over ground and water around the cell; thick over swamp water, gone a few metres ashore.</summary>
    void LayMist(Vector2Int center)
    {
        sheetCell = center;
        if (samples.Count > 20000) samples.Clear();
        int half = Cells / 2 + Rim;
        for (int z = 0; z < Wide; z++)
        for (int x = 0; x < Wide; x++) window[z * Wide + x] = Sample(new Vector2Int(center.x + x - half, center.y + z - half));

        // Share of water in the square around each point, summed along rows first and then along columns.
        const int Reach = Rim * 2 + 1;
        for (int z = 0; z < Wide; z++)
        for (int x = 0; x < Side; x++)
        {
            float sum = 0f;
            for (int i = 0; i < Reach; i++) if (window[z * Wide + x + i].wet) sum++;
            rows[z * Wide + x] = sum;
        }
        for (int z = 0; z < Side; z++)
        for (int x = 0; x < Side; x++)
        {
            float sum = 0f;
            for (int i = 0; i < Reach; i++) sum += rows[(z + i) * Wide + x];
            amounts[z * Side + x] = Mathf.SmoothStep(0f, 1f, sum / (Reach * Reach) * 4f);
        }

        vertices.Clear(); colors.Clear(); triangles.Clear();
        for (int layer = 0; layer < LayerHeight.Length; layer++)
        {
            int first = vertices.Count;
            for (int z = 0; z < Side; z++)
            for (int x = 0; x < Side; x++)
            {
                float height = window[(z + Rim) * Wide + x + Rim].height;
                bool solid = !float.IsNaN(height);
                float amount = solid ? amounts[z * Side + x] * LayerShare[layer] : 0f;
                vertices.Add(new Vector3((x - Cells / 2) * CellSize, (solid ? height : 0f) + LayerHeight[layer], (z - Cells / 2) * CellSize));
                colors.Add(new Color32((byte)(layer * 255), 0, 0, (byte)Mathf.RoundToInt(amount * 255f)));
            }
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                int a = first + z * Side + x, b = a + 1, c = a + Side, d = c + 1;
                if (colors[a].a + colors[b].a + colors[c].a + colors[d].a == 0) continue;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        }
        sheetEmpty = triangles.Count == 0;
        sheet.Clear();
        if (sheetEmpty) return;
        sheet.SetVertices(vertices);
        sheet.SetColors(colors);
        sheet.SetTriangles(triangles, 0);
        sheet.RecalculateBounds();
    }

    (float height, bool wet) Sample(Vector2Int cell)
    {
        if (samples.TryGetValue(cell, out var known)) return known;
        var point = new Vector3(cell.x * CellSize, 0f, cell.y * CellSize);
        float height = FishingWaterSurface.GroundHeight(point);
        bool wet = false;
        if (float.IsNegativeInfinity(height)) height = float.NaN;
        else if (FishingWaterSurface.TrySample(point, out float surface, out _))
        {
            height = Mathf.Max(height, surface);
            wet = WetlandDecor.InSwamp(point);
        }
        return samples[cell] = (height, wet);
    }

    bool EnsureMist()
    {
        if (mist != null) return true;
        Shader shader = Resources.Load<Shader>("Shaders/GroundMist");
        if (shader == null) { enabled = false; return false; }
        noise = BuildNoise(128);
        mist = new Material(shader) { name = "Ground Mist", hideFlags = HideFlags.HideAndDontSave };
        mist.SetTexture(NoiseId, noise);
        sheet = new Mesh { name = "Swamp Mist", hideFlags = HideFlags.HideAndDontSave };
        sheet.MarkDynamic();
        return true;
    }

    /// <summary>Soft tiling noise: three octaves of smoothed random values on wrapping grids.</summary>
    static Texture2D BuildNoise(int size)
    {
        var random = new System.Random(4127);
        var values = new float[size * size];
        float min = float.MaxValue, max = float.MinValue, strength = 1f;
        for (int cells = 4; cells <= 16; cells *= 2, strength *= .5f)
        {
            var grid = new float[cells * cells];
            for (int i = 0; i < grid.Length; i++) grid[i] = (float)random.NextDouble();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float gx = (float)x / size * cells, gy = (float)y / size * cells;
                int x0 = (int)gx, y0 = (int)gy, x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                float tx = Mathf.SmoothStep(0f, 1f, gx - x0), ty = Mathf.SmoothStep(0f, 1f, gy - y0);
                values[y * size + x] += strength * Mathf.Lerp(
                    Mathf.Lerp(grid[y0 * cells + x0], grid[y0 * cells + x1], tx),
                    Mathf.Lerp(grid[y1 * cells + x0], grid[y1 * cells + x1], tx), ty);
            }
        }
        foreach (float v in values) { min = Mathf.Min(min, v); max = Mathf.Max(max, v); }
        var pixels = new Color32[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            byte b = (byte)Mathf.RoundToInt(Mathf.InverseLerp(min, max, values[i]) * 255f);
            pixels[i] = new Color32(b, b, b, 255);
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
        { name = "Mist Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }
}
