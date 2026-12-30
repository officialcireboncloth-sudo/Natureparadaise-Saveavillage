using UnityEngine;

/// <summary>
/// The show of a fight: power gathering while the string is drawn, the burst when the shot leaves, sparks in its wake, the
/// red splash of a hit, more of it on the head, and most when an animal goes down. All of it is one mesh of a few quads,
/// drawn in one call. Gold = bow, sand = slingshot, ice blue = spear.
/// </summary>
[DefaultExecutionOrder(1300)]
public sealed class HuntEffects : MonoBehaviour
{
    enum Shape { Dot, Streak, Ring, Star, Drop, Splash }
    struct Bit
    {
        public Vector3 at, speed;
        public float born, life, from, to, drag, fall, turn, stretch;
        public Color colour;
        public Shape shape;
        public bool flat, paint;
    }

    const int Most = 160;
    static HuntEffects instance;
    readonly Bit[] bits = new Bit[Most];
    readonly Vector3[] corners = new Vector3[Most * 4];
    readonly Color[] colours = new Color[Most * 4];
    readonly Vector3[] uvs = new Vector3[Most * 4];
    int next, alive;
    Mesh mesh;
    MeshRenderer show;
    Camera view;
    static readonly Color White = new(1f, .98f, .93f, 1f);
    static readonly Color Blood = new(.8f, .045f, .05f, 1f), DarkBlood = new(.55f, .02f, .035f, 1f);

    public static Color ColourOf(PlayerToolType tool) => tool switch
    {
        PlayerToolType.Bow => new Color(1f, .8f, .32f), PlayerToolType.Spear => new Color(.5f, .86f, 1f), _ => new Color(1f, .9f, .68f)
    };
    /// <summary>Bits on the screen now (for the test).</summary>
    public static int Alive => instance != null ? instance.alive : 0;

    static HuntEffects Get()
    {
        if (instance != null) return instance;
        var go = new GameObject("Efek Berburu");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<HuntEffects>();
        instance.mesh = new Mesh { name = "Efek Berburu" };
        instance.mesh.MarkDynamic();
        var triangles = new int[Most * 6];
        for (int i = 0; i < Most; i++)
        {
            int v = i * 4, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2; triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }
        instance.mesh.vertices = instance.corners;
        instance.mesh.triangles = triangles;
        go.AddComponent<MeshFilter>().sharedMesh = instance.mesh;
        instance.show = go.AddComponent<MeshRenderer>();
        instance.show.sharedMaterial = HuntArt.Material(HuntArt.Sparks, .45f, false);
        instance.show.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        instance.show.receiveShadows = false;
        return instance;
    }

    void Add(Shape shape, Vector3 at, Vector3 speed, float life, float from, float to, Color colour, float drag = 0f, float fall = 0f, float turn = 0f, float stretch = 1f, bool flat = false)
    {
        if (view == null) view = Camera.main;
        float far = view != null ? Mathf.Clamp(Vector3.Distance(view.transform.position, at) / 11f, .55f, 1.8f) : 1f;
        from *= far; to *= far;
        bits[next] = new Bit { shape = shape, at = at, speed = speed, born = Time.time, life = life, from = from, to = to, colour = colour, drag = drag, fall = fall, turn = turn, stretch = stretch, flat = flat, paint = colour == Blood || colour.r == DarkBlood.r };
        next = (next + 1) % Most;
        enabled = show.enabled = true;
    }

    Vector3 Across(float angle)
    {
        if (view == null) view = Camera.main;
        Transform eye = view != null ? view.transform : transform;
        return eye.right * Mathf.Cos(angle) + eye.up * Mathf.Sin(angle);
    }

    static Color Clear(Color c, float alpha) { c.a *= alpha; return c; }

    // ---- Moments ----

    float nextMote;
    /// <summary>Every frame while the string is drawn: light is drawn in to the tip.</summary>
    public static void Gather(Vector3 tip, float draw, PlayerToolType tool)
    {
        HuntEffects e = Get();
        if (draw < .25f || Time.time < e.nextMote) return;
        e.nextMote = Time.time + Mathf.Lerp(.09f, .035f, draw);
        Vector3 out_ = e.Across(Random.value * 6.283f) * Random.Range(.35f, .6f);
        const float Life = .26f;
        e.Add(Shape.Streak, tip + out_, -out_ / Life, Life, .1f, .05f, Clear(Color.Lerp(White, ColourOf(tool), draw), .85f), stretch: 2.6f);
        if (draw >= 1f) e.Add(Shape.Dot, tip, Vector3.zero, .12f, .26f, .16f, Clear(ColourOf(tool), .5f));
    }

    /// <summary>The moment of full power.</summary>
    public static void Full(Vector3 tip, PlayerToolType tool)
    {
        HuntEffects e = Get();
        e.Add(Shape.Star, tip, Vector3.zero, .24f, .25f, .95f, White, turn: .4f);
        e.Add(Shape.Ring, tip, Vector3.zero, .3f, .95f, .22f, ColourOf(tool));
    }

    public static void Leave(Vector3 at, Vector3 way, PlayerToolType tool, bool full)
    {
        HuntEffects e = Get();
        Color colour = ColourOf(tool);
        float strong = full ? 1f : .55f;
        e.Add(Shape.Ring, at, way * 1.5f, .22f, .1f, .8f * strong, Clear(colour, .9f));
        e.Add(Shape.Dot, at, Vector3.zero, .1f, .5f * strong, .2f, Clear(White, .8f));
        for (int i = 0; i < (full ? 6 : 3); i++)
        {
            Vector3 side = e.Across(Random.value * 6.283f);
            e.Add(Shape.Streak, at, way * Random.Range(3f, 7f) + side * Random.Range(.6f, 2f), Random.Range(.14f, .24f), .16f, .04f, i % 2 == 0 ? White : colour, 5f, stretch: 3.4f);
        }
    }

    /// <summary>Now and then along the way of a full shot.</summary>
    public static void Wake(Vector3 at, Vector3 way, PlayerToolType tool)
    {
        HuntEffects e = Get();
        e.Add(Shape.Star, at + Random.insideUnitSphere * .08f, way * .6f + Random.insideUnitSphere * .4f, .3f, .17f, .02f, Clear(ColourOf(tool), .9f), 2f, .6f, Random.value * 3f);
    }

    public static void Thrust(Vector3 from, Vector3 way, float reach)
    {
        HuntEffects e = Get();
        Color colour = ColourOf(PlayerToolType.Spear);
        e.Add(Shape.Streak, from + way * reach * .45f, way * 5f, .15f, .5f, .3f, White, 8f, stretch: 3.4f);
        for (int side = -1; side <= 1; side += 2) e.Add(Shape.Streak, from + way * reach * .35f + Vector3.Cross(way, Vector3.up) * (.13f * side), way * 4f, .19f, .26f, .1f, colour, 7f, stretch: 3.6f);
    }

    /// <summary>Blood, in place of a number: the harder the blow the more of it. way: the way the shot flew.</summary>
    public static void Impact(Vector3 at, Vector3 way, float power, bool head, bool down)
    {
        HuntEffects e = Get();
        if (e.view == null) e.view = Camera.main;
        float floor = FishingWaterSurface.GroundHeight(at);
        Vector3 wound = at;
        // In front of the body, not inside it.
        if (e.view != null) at -= e.view.transform.forward * .5f;
        if (head) power = Mathf.Max(power, .8f);
        float big = Mathf.Lerp(.7f, 1.1f, power) * (head || down ? 1.25f : 1f);
        e.Add(Shape.Splash, at, Vector3.zero, .26f, .35f * big, 1.25f * big, Blood, turn: Random.value * 6.283f);
        e.Add(Shape.Splash, at, Vector3.zero, .18f, .2f * big, .75f * big, DarkBlood, turn: Random.value * 6.283f);
        int count = Mathf.RoundToInt(Mathf.Lerp(8f, 14f, power)) + (head ? 6 : 0) + (down ? 10 : 0);
        for (int i = 0; i < count; i++)
        {
            // Out to all sides, most of it back the way the shot came from, and up a little; then it falls.
            Vector3 out_ = e.Across((i + Random.value) / count * 6.283f) * Random.Range(1.2f, 3.6f) - way * Random.Range(.2f, 1.8f) + Vector3.up * Random.Range(.8f, 2.4f);
            bool long_ = i % 3 == 0;
            e.Add(long_ ? Shape.Streak : Shape.Drop, at, out_ * big, Random.Range(.35f, .6f), Random.Range(.1f, .2f) * big, .05f, i % 2 == 0 ? Blood : DarkBlood, 1.2f, 9f, stretch: long_ ? 1.9f : 1f);
        }
        // And it stays on the ground for a while.
        if (float.IsNegativeInfinity(floor) || wound.y - floor > 4f || FishingWaterSurface.TrySample(wound, out float water, out _) && water > floor) return;
        int spots = down ? 5 : head ? 3 : 2;
        for (int i = 0; i < spots; i++)
        {
            Vector3 spot = wound + new Vector3(Random.Range(-.6f, .6f), 0f, Random.Range(-.6f, .6f)) * big;
            spot.y = FishingWaterSurface.GroundHeight(spot) + .05f;
            float size = Random.Range(.3f, .55f) * big;
            e.Add(Shape.Splash, spot, Vector3.zero, Random.Range(3f, 4.5f), size * .8f, size, Clear(DarkBlood, .85f), turn: Random.value * 6.283f, flat: true);
        }
    }

    /// <summary>A shot that ends in the ground, in wood or on stone.</summary>
    public static void Stop(Vector3 at, Vector3 normal, Color dust)
    {
        HuntEffects e = Get();
        for (int i = 0; i < 5; i++)
        {
            Vector3 side = Vector3.ProjectOnPlane(Random.insideUnitSphere, normal).normalized;
            e.Add(Shape.Dot, at + normal * .05f, side * Random.Range(.5f, 1.3f) + normal * Random.Range(.3f, 1f), Random.Range(.3f, .5f), .12f, .34f, Clear(dust, .5f), 4f);
            if (i < 3) e.Add(Shape.Streak, at, (side + normal) * Random.Range(1.6f, 3f), .2f, .1f, .03f, Clear(White, .8f), 4f, 5f, stretch: 2.6f);
        }
    }

    // ---- The animal turns red for a moment ----

    static readonly System.Collections.Generic.List<(Renderer renderer, float until)> lit = new();
    static MaterialPropertyBlock block;
    static readonly int Base = Shader.PropertyToID("_BaseColor"), Tint = Shader.PropertyToID("_Color");
    public static void Flash(Transform root)
    {
        Get().enabled = true;
        block ??= new MaterialPropertyBlock();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (r is not (MeshRenderer or SkinnedMeshRenderer) || r.sharedMaterial == null || r.HasPropertyBlock() || r.GetComponent<TMPro.TMP_Text>() != null) continue;
            int name = r.sharedMaterial.HasProperty(Base) ? Base : r.sharedMaterial.HasProperty(Tint) ? Tint : 0;
            if (name == 0) continue;
            block.Clear();
            Color c = r.sharedMaterial.GetColor(name) * new Color(1.35f, .6f, .56f) + new Color(.16f, 0f, 0f, 0f);
            c.a = 1f;
            block.SetColor(name, c);
            r.SetPropertyBlock(block);
            lit.Add((r, Time.time + .09f));
        }
    }

    void LateUpdate()
    {
        for (int i = lit.Count - 1; i >= 0; i--)
        {
            if (lit[i].renderer != null && Time.time < lit[i].until) continue;
            if (lit[i].renderer != null) lit[i].renderer.SetPropertyBlock(null);
            lit.RemoveAt(i);
        }
        if (view == null || !view.isActiveAndEnabled) view = Camera.main;
        if (view == null) return;
        float dt = Time.deltaTime, now = Time.time;
        Vector3 right = view.transform.right, up = view.transform.up, to = view.transform.forward, middle = Vector3.zero;
        alive = 0;
        for (int i = 0; i < Most; i++)
        {
            ref Bit b = ref bits[i];
            float k = b.life > 0f ? (now - b.born) / b.life : 1f;
            int v = i * 4;
            if (k >= 1f) { corners[v] = corners[v + 1] = corners[v + 2] = corners[v + 3] = middle; continue; }
            if (alive++ == 0) middle = b.at;
            b.speed = b.speed * Mathf.Exp(-b.drag * dt) + Vector3.down * (b.fall * dt);
            b.at += b.speed * dt;
            float size = Mathf.Lerp(b.from, b.to, 1f - (1f - k) * (1f - k)) * .5f;
            Vector3 x, y;
            if (b.shape == Shape.Streak)
            {
                Vector3 way = Vector3.ProjectOnPlane(b.speed, to);
                x = way.sqrMagnitude > 1e-5f ? way.normalized : right;
                y = Vector3.Cross(to, x) * size;
                x *= size * b.stretch;
            }
            else
            {
                float cos = Mathf.Cos(b.turn) * size, sin = Mathf.Sin(b.turn) * size;
                Vector3 across = b.flat ? Vector3.right : right, along = b.flat ? Vector3.forward : up;
                x = across * cos + along * sin;
                y = along * cos - across * sin;
            }
            corners[v] = b.at - x - y; corners[v + 1] = b.at - x + y; corners[v + 2] = b.at + x + y; corners[v + 3] = b.at + x - y;
            Color c = b.colour;
            // Blood stays solid until the end, light dies away.
            bool paint = b.paint;
            c.a *= paint ? Mathf.Clamp01((1f - k) * 6f) : 1f - k * k;
            colours[v] = colours[v + 1] = colours[v + 2] = colours[v + 3] = c;
            float u = b.shape is Shape.Drop or Shape.Splash ? .5f : b.shape is Shape.Streak or Shape.Star ? .25f : 0f, w = b.shape is Shape.Ring or Shape.Star or Shape.Splash ? .5f : 0f, z = paint ? 1f : 0f;
            uvs[v] = new Vector3(u + .002f, w + .004f, z); uvs[v + 1] = new Vector3(u + .002f, w + .496f, z); uvs[v + 2] = new Vector3(u + .248f, w + .496f, z); uvs[v + 3] = new Vector3(u + .248f, w + .004f, z);
        }
        if (alive == 0) { show.enabled = false; enabled = lit.Count > 0; return; }
        mesh.vertices = corners; mesh.colors = colours; mesh.SetUVs(0, uvs);
        mesh.bounds = new Bounds(middle, Vector3.one * 400f);
    }
}
