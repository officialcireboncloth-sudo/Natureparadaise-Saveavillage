using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Mornings on the wild island (Pulau C): leaves drift down and butterflies visit the flowers along the roads
/// (<see cref="WildRoads"/>). From dawn until late morning, not in rain; no leaves in winter, no butterflies either.
/// Everything is one small mesh moved on the CPU: a few hundred vertices, one draw call, no particle systems.
/// Follows the "Efek Hujan" setting: off hides it, light halves it.
/// </summary>
public sealed class MorningLife : MonoBehaviour
{
    const float From = 5.5f, Until = 10.5f, Reach = 17f;
    static readonly int MaxLeaves = Application.isMobilePlatform ? 26 : 44, MaxButterflies = Application.isMobilePlatform ? 7 : 12;

    struct Leaf { public Vector3 position; public float ground, size, phase, spin, rested; public Color32 color; public bool alive; }
    struct Butterfly { public Vector3 position, home, target; public float heading, phase, size, nextTurn, shown; public Color32 color; public bool alive; }

    static readonly Color32[] LeafColors = { new(222, 160, 58, 255), new(204, 112, 44, 255), new(172, 182, 70, 255), new(232, 194, 92, 255), new(116, 158, 62, 255) };
    static readonly Color32[] WingColors = { new(255, 164, 52, 255), new(92, 178, 255, 255), new(255, 236, 112, 255), new(250, 250, 244, 255), new(255, 132, 176, 255) };

    readonly System.Random random = new(5129);
    Leaf[] leaves;
    Butterfly[] butterflies;
    readonly List<Vector3> vertices = new(), uvs = new();
    readonly List<Color32> colors = new();
    readonly List<int> triangles = new();
    Mesh mesh;
    Material material;
    Transform player;
    float nextSearch, leafDebt, nextButterfly;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var go = new GameObject("Morning Life");
        DontDestroyOnLoad(go);
        go.AddComponent<MorningLife>();
    }

    void Awake()
    {
        Shader shader = Resources.Load<Shader>("Shaders/MorningLife");
        if (shader == null) { enabled = false; return; }
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        mesh = new Mesh { name = "Morning Life", hideFlags = HideFlags.HideAndDontSave };
        mesh.MarkDynamic();
        leaves = new Leaf[MaxLeaves];
        butterflies = new Butterfly[MaxButterflies];
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
        if (mesh != null) Destroy(mesh);
    }

    void Update()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 2f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
        }
        float dt = Time.deltaTime;
        Vector3 centre = player.position;
        bool here = WildRoads.OnIsland(centre) && WeatherSystem.IsPlayerOutdoors();
        if (!here) { Clear(); return; }
        float share = Share();
        Spawn(centre, share, dt);

        vertices.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear();
        for (int i = 0; i < leaves.Length; i++) if (leaves[i].alive) Move(ref leaves[i], dt);
        for (int i = 0; i < butterflies.Length; i++) if (butterflies[i].alive) Move(ref butterflies[i], centre, share > 0f, dt);
        if (vertices.Count == 0) return;
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetUVs(0, uvs); mesh.SetColors(colors); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        var draw = new RenderParams(material) { camera = Camera.main, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
        Graphics.RenderMesh(draw, mesh, 0, Matrix4x4.identity);
    }

    void Clear()
    {
        for (int i = 0; i < leaves.Length; i++) leaves[i].alive = false;
        for (int i = 0; i < butterflies.Length; i++) butterflies[i].alive = false;
    }

    /// <summary>How much morning there is right now: 0 outside the hours or in bad weather.</summary>
    float Share()
    {
        var clock = TimeManager.Instance;
        var weather = WeatherSystem.Instance;
        int quality = Mathf.Clamp(GameplayUISettings.Current.rainEffects, 0, 2);
        if (clock == null || weather == null || quality == 0 || weather.CurrentSeason == CropSeason.Winter) return 0f;
        if (weather.CurrentWeather is not (WeatherType.Sunny or WeatherType.PartlyCloudy or WeatherType.Heatwave or WeatherType.Cloudy)) return 0f;
        float hour = clock.CurrentTimeHours;
        return hour < From || hour > Until ? 0f : quality == 1 ? .5f : 1f;
    }

    void Spawn(Vector3 centre, float share, float dt)
    {
        if (share <= 0f) return;
        leafDebt = Mathf.Min(leafDebt + dt * share * MaxLeaves / 9f, 2f);
        for (int i = 0; i < leaves.Length * share && leafDebt >= 1f; i++)
        {
            if (leaves[i].alive) continue;
            leafDebt -= 1f;
            Vector3 at = Around(centre);
            float ground = Surface(at);
            if (float.IsNaN(ground)) continue;
            at.y = ground + Range(3.5f, 6.5f);
            leaves[i] = new Leaf { alive = true, position = at, ground = ground, size = Range(.32f, .48f), phase = Range(0f, 6.28f), spin = Range(-2.2f, 2.2f), color = LeafColors[random.Next(LeafColors.Length)] };
        }
        if (Time.time < nextButterfly) return;
        nextButterfly = Time.time + .5f;
        for (int i = 0; i < butterflies.Length * share; i++)
        {
            if (butterflies[i].alive) continue;
            if (!WildRoads.TryFlower(centre, Reach, random, out Vector3 home) && random.Next(3) > 0) break;
            if (home == centre) home = Around(centre);
            float ground = Surface(home);
            if (float.IsNaN(ground)) break;
            home.y = ground;
            Vector3 at = home + Vector3.up * Range(.7f, 1.3f);
            butterflies[i] = new Butterfly { alive = true, home = home, position = at, target = at, phase = Range(0f, 6.28f), size = Range(.3f, .4f), heading = Range(0f, 360f), color = WingColors[random.Next(WingColors.Length)] };
            break;
        }
    }

    void Move(ref Leaf leaf, float dt)
    {
        float height = leaf.position.y - leaf.ground, scale = leaf.size;
        leaf.phase += dt * 1.9f;
        Quaternion turn;
        if (height > .04f)
        {
            // Swings from side to side, slower at the ends of each swing, with a light breeze.
            leaf.position += new Vector3(Mathf.Cos(leaf.phase) * .75f + .25f, -(.55f + .3f * Mathf.Abs(Mathf.Cos(leaf.phase))), Mathf.Sin(leaf.phase * .7f) * .3f) * dt;
            turn = Quaternion.Euler(Mathf.Cos(leaf.phase) * 40f, leaf.phase * leaf.spin * 22f, Mathf.Sin(leaf.phase) * 45f);
        }
        else
        {
            leaf.rested += dt;
            scale *= Mathf.Clamp01((4f - leaf.rested) / 1.2f);
            if (leaf.rested > 4f) { leaf.alive = false; return; }
            leaf.phase -= dt * 1.9f;
            turn = Quaternion.Euler(0f, leaf.phase * leaf.spin * 22f, 0f);
        }
        Vector3 along = turn * Vector3.right * scale * .5f, across = turn * Vector3.forward * scale * .5f, at = leaf.position + Vector3.up * .03f;
        Quad(at - along - across, at + along - across, at - along + across, at + along + across, 0f, leaf.color);
    }

    void Move(ref Butterfly fly, Vector3 centre, bool morning, float dt)
    {
        Vector3 away = fly.position - centre; away.y = 0f;
        bool leaving = !morning || away.sqrMagnitude > (Reach + 7f) * (Reach + 7f);
        fly.shown = Mathf.MoveTowards(fly.shown, leaving ? 0f : 1f, dt);
        if (leaving && fly.shown <= 0f) { fly.alive = false; return; }
        if (Time.time > fly.nextTurn)
        {
            fly.nextTurn = Time.time + Range(.9f, 2.4f);
            fly.target = fly.home + new Vector3(Range(-2.6f, 2.6f), Range(.5f, 1.7f), Range(-2.6f, 2.6f));
        }
        Vector3 to = fly.target - fly.position;
        if (to.x * to.x + to.z * to.z > .04f) fly.heading = Mathf.MoveTowardsAngle(fly.heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 260f * dt);
        fly.phase += dt * 17f;
        Quaternion facing = Quaternion.Euler(0f, fly.heading, 0f);
        fly.position += (facing * Vector3.forward * Mathf.Min(1.1f, to.magnitude) + Vector3.up * (Mathf.Clamp(to.y, -.6f, .6f) + Mathf.Sin(fly.phase) * .35f)) * dt;

        float flap = Mathf.Lerp(-12f, 74f, .5f + .5f * Mathf.Sin(fly.phase)), scale = fly.size * fly.shown;
        Vector3 length = facing * Vector3.forward * scale;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 wing = facing * Quaternion.Euler(0f, 0f, flap * side) * Vector3.right * side * scale;
            Vector3 back = fly.position - length * .5f;
            Quad(back, back + wing, back + length, back + wing + length, 1f, fly.color);
        }
    }

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float kind, Color32 color)
    {
        int first = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        uvs.Add(new Vector3(0f, 0f, kind)); uvs.Add(new Vector3(1f, 0f, kind)); uvs.Add(new Vector3(0f, 1f, kind)); uvs.Add(new Vector3(1f, 1f, kind));
        for (int i = 0; i < 4; i++) colors.Add(color);
        triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
        triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 3);
    }

    Vector3 Around(Vector3 centre)
    {
        float angle = Range(0f, 6.28f), radius = Mathf.Sqrt(Range(0f, 1f)) * Reach;
        return centre + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
    }

    static float Surface(Vector3 p)
    {
        float ground = FishingWaterSurface.GroundHeight(p);
        if (float.IsNegativeInfinity(ground)) return float.NaN;
        return FishingWaterSurface.TrySample(p, out float water, out _) ? Mathf.Max(ground, water) : ground;
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
}
