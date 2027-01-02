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
    const float From = 5.5f, Until = 10.5f, Reach = 17f, Shy = 1.7f;
    /// <summary>Above this the island is bare mountain: no trees to lose leaves, nothing for butterflies.</summary>
    const float MountainFrom = 48f;
    static readonly int MaxLeaves = Application.isMobilePlatform ? 26 : 44, MaxButterflies = Application.isMobilePlatform ? 7 : 12;

    struct Leaf { public Vector3 position; public float ground, size, phase, spin, rested; public Color32 color; public bool alive, petal; }
    struct Butterfly { public Vector3 position, perch, velocity; public float heading, phase, size, until, shown, wander, open; public int kind; public bool alive, sitting, landing; }

    static readonly Color32[] PetalColors = { new(255, 188, 210, 255), new(255, 214, 226, 255), new(244, 156, 188, 255) };
    static readonly Color32[] LeafColors = { new(222, 160, 58, 255), new(204, 112, 44, 255), new(172, 182, 70, 255), new(232, 194, 92, 255), new(116, 158, 62, 255) };
    // Wings and leaf are those of the meadow pack, together in one texture: three kinds of wings and an oak leaf.
    const string Pictures = "World/Kupu Kupu dan Daun";
    static readonly Color32 Light = new(255, 255, 255, 255);

    readonly System.Random random = new(5129);
    Leaf[] leaves;
    Butterfly[] butterflies;
    readonly List<Vector3> vertices = new(), uvs = new();
    readonly List<Color32> colors = new();
    readonly List<int> triangles = new();
    Mesh mesh;
    Material material;
    Transform player;
    Grove grove; // the area we are in, when it is not the wild island
    float nextSearch, leafDebt, nextButterfly, nextTrees;
    readonly List<Vector3> crowns = new();
    int blossomFrom;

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
        material.SetTexture("_Pictures", Resources.Load<Texture2D>(Pictures));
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
        grove = Grove.At(centre);
        bool here = (grove != null || WildRoads.OnIsland(centre)) && WeatherSystem.IsPlayerOutdoors();
        if (!here) { Clear(); return; }
        float share = Share();
        Spawn(centre, share, dt);

        vertices.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear();
        for (int i = 0; i < leaves.Length; i++) if (leaves[i].alive) Move(ref leaves[i], dt);
        for (int i = 0; i < butterflies.Length; i++) if (butterflies[i].alive) Move(ref butterflies[i], i, centre, share > 0f, dt);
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
        return hour < From || hour > (grove != null ? 17.8f : Until) ? 0f : quality == 1 ? .5f : 1f;
    }

    void Spawn(Vector3 centre, float share, float dt)
    {
        if (share <= 0f) return;
        if (Time.time >= nextTrees)
        {
            nextTrees = Time.time + 1.5f;
            crowns.Clear();
            foreach (Vector3 tree in grove != null ? grove.trees : WildRoads.Plan.trees)
                if ((grove != null || tree.y < MountainFrom) && (tree - centre).sqrMagnitude < (Reach + 4f) * (Reach + 4f)) crowns.Add(tree);
            blossomFrom = crowns.Count;
            // Blossom sheds more than leaves do.
            foreach (Vector3 tree in grove != null ? grove.blossoms : WildRoads.Plan.blossoms)
                if ((tree - centre).sqrMagnitude < (Reach + 4f) * (Reach + 4f)) { crowns.Add(tree); crowns.Add(tree); crowns.Add(tree); }
        }
        // Fewer trees, fewer leaves.
        float shed = share * Mathf.Clamp01(crowns.Count / 8f);
        leafDebt = Mathf.Min(leafDebt + dt * shed * MaxLeaves / 9f, 2f);
        for (int i = 0; i < leaves.Length * share && leafDebt >= 1f; i++)
        {
            if (leaves[i].alive) continue;
            leafDebt -= 1f;
            // Out of the crown of a tree, never out of the open sky.
            if (crowns.Count == 0) { leafDebt = 0f; break; }
            int from = random.Next(crowns.Count);
            bool petal = from >= blossomFrom;
            Vector3 at = crowns[from] + Quaternion.Euler(0f, Range(0f, 360f), 0f) * Vector3.forward * Range(.4f, 1.9f);
            float ground = Surface(at);
            if (float.IsNaN(ground)) continue;
            at.y = ground + Range(2.6f, 4.6f);
            leaves[i] = new Leaf { alive = true, petal = petal, position = at, ground = ground, size = petal ? Range(.11f, .16f) : Range(.2f, .3f), phase = Range(0f, 6.28f), spin = Range(-2.2f, 2.2f), color = petal ? PetalColors[random.Next(PetalColors.Length)] : LeafColors[random.Next(LeafColors.Length)] };
        }
        if (Time.time < nextButterfly) return;
        nextButterfly = Time.time + .5f;
        for (int i = 0; i < butterflies.Length * share; i++)
        {
            if (butterflies[i].alive) continue;
            if (!Perch(centre, Reach, -1, out Vector3 perch)) break;
            Vector3 at = perch + new Vector3(Range(-1.5f, 1.5f), Range(.4f, .9f), Range(-1.5f, 1.5f));
            butterflies[i] = new Butterfly { alive = true, perch = perch, position = at, phase = Range(0f, 6.28f), wander = Range(0f, 50f), size = Range(.15f, .2f), heading = Range(0f, 360f), kind = 1 + random.Next(3) };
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
        Quad(at - along - across, at + along - across, at - along + across, at + along + across, leaf.petal ? 0f : 4f, leaf.color);
    }

    /// <summary>A free flower, or now and then the tip of a tuft of grass, down in the meadows.</summary>
    bool Perch(Vector3 near, float reach, int self, out Vector3 perch)
    {
        for (int n = 0; n < 5; n++)
        {
            if (grove != null ? !grove.TryPerch(near, reach, random, out perch) : !WildRoads.TryPerch(near, reach, random, random.Next(4) == 0, out perch) || perch.y > MountainFrom) continue;
            if ((perch - player.position).sqrMagnitude < (Shy + .5f) * (Shy + .5f)) continue;
            bool taken = false;
            for (int i = 0; i < butterflies.Length; i++) if (i != self && butterflies[i].alive && (butterflies[i].perch - perch).sqrMagnitude < .06f) taken = true;
            if (!taken) return true;
        }
        perch = near;
        return false;
    }

    void Move(ref Butterfly fly, int self, Vector3 centre, bool morning, float dt)
    {
        Vector3 away = fly.position - centre; away.y = 0f;
        bool leaving = !morning || away.sqrMagnitude > (Reach + 7f) * (Reach + 7f);
        fly.shown = Mathf.MoveTowards(fly.shown, leaving ? 0f : 1f, dt);
        if (leaving && fly.shown <= 0f) { fly.alive = false; return; }
        float flap;
        if (fly.sitting)
        {
            if (Time.time > fly.until || away.sqrMagnitude < Shy * Shy)
            {
                // Up and off to another flower not far away.
                fly.sitting = fly.landing = false;
                if (Perch(fly.position, 6f, self, out Vector3 next)) fly.perch = next;
                fly.velocity = new Vector3(Range(-.4f, .4f), 1.1f, Range(-.4f, .4f));
            }
            // At rest the wings are folded up and open slowly now and then.
            fly.phase += dt * 1.5f;
            float slow = Mathf.Sin(fly.phase) * Mathf.Sin(fly.phase * .37f + fly.wander);
            fly.open = Mathf.Lerp(fly.open, Mathf.Clamp01(slow * 1.4f), 1f - Mathf.Exp(-5f * dt));
            flap = Mathf.Lerp(80f, 24f, fly.open);
        }
        else
        {
            Vector3 to = fly.perch - fly.position;
            float gap = new Vector2(to.x, to.z).magnitude, t = Time.time + fly.wander;
            fly.landing = gap < .35f;
            // Never straight: the path wavers and bobs, and calms down over the flower.
            float calm = Mathf.Clamp01(gap / 1.6f);
            Vector3 way = new Vector3(to.x, 0f, to.z).normalized * Mathf.Lerp(.22f, 1.15f, calm)
                + new Vector3(Mathf.PerlinNoise(t * 1.3f, 3f) - .5f, 0f, Mathf.PerlinNoise(7f, t * 1.3f) - .5f) * (2.6f * calm);
            float height = fly.perch.y + Mathf.Lerp(0f, .55f, Mathf.Clamp01((gap - .12f) / .9f)) + (Mathf.PerlinNoise(t * 1.9f, 21f) - .5f) * .7f * calm;
            way.y = Mathf.Clamp((height - fly.position.y) * 2.6f, -.75f, 1.1f);
            fly.velocity = Vector3.Lerp(fly.velocity, way, 1f - Mathf.Exp(-4.5f * dt));
            fly.position += fly.velocity * dt;
            if (fly.velocity.x * fly.velocity.x + fly.velocity.z * fly.velocity.z > .02f)
                fly.heading = Mathf.LerpAngle(fly.heading, Mathf.Atan2(fly.velocity.x, fly.velocity.z) * Mathf.Rad2Deg, 1f - Mathf.Exp(-6f * dt));
            // Quick beats in bursts, with a short glide between them.
            bool glide = calm > .6f && Mathf.PerlinNoise(t * 1.7f, 40f) > .62f;
            fly.phase += dt * (glide ? 6f : 46f);
            flap = glide ? 22f + Mathf.Sin(fly.phase) * 6f : Mathf.Lerp(-18f, 76f, .5f + .5f * Mathf.Sin(fly.phase));
            fly.position += Vector3.up * (glide ? 0f : -Mathf.Cos(fly.phase) * .22f * calm * dt);
            if ((fly.perch - fly.position).sqrMagnitude < .004f)
            {
                fly.position = fly.perch;
                fly.velocity = Vector3.zero;
                fly.sitting = true; fly.open = 0f; fly.phase = 0f;
                fly.until = Time.time + Range(5f, 13f);
            }
        }
        float scale = fly.size * fly.shown;
        Quaternion facing = Quaternion.Euler(fly.sitting ? -12f : 0f, fly.heading, 0f);
        Vector3 length = facing * Vector3.forward * scale, foot = fly.position + Vector3.up * (scale * .12f), back = foot - length * .5f;
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 wing = facing * Quaternion.Euler(0f, 0f, flap * side) * Vector3.right * side * scale;
            Quad(back, back + wing, back + length, back + wing + length, fly.kind, Light);
        }
    }

    /// <summary>Where the butterflies are, for tests: sitting ones and flying ones.</summary>
    public static string Report(out Vector3 sitting)
    {
        sitting = default;
        var life = FindFirstObjectByType<MorningLife>();
        if (life == null || life.butterflies == null) return "-";
        int sit = 0, air = 0, leaf = 0;
        foreach (Butterfly b in life.butterflies) if (b.alive) { if (b.sitting) { sit++; sitting = b.position; } else air++; }
        foreach (Leaf l in life.leaves) if (l.alive) leaf++;
        return $"kupu hinggap {sit}, terbang {air}, daun {leaf}";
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

    static float Surface(Vector3 p)
    {
        float ground = FishingWaterSurface.GroundHeight(p);
        if (float.IsNegativeInfinity(ground)) return float.NaN;
        return FishingWaterSurface.TrySample(p, out float water, out _) ? Mathf.Max(ground, water) : ground;
    }

    float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
}
