using UnityEngine;

/// <summary>
/// Footprints only on beach sand (sand terrain layers) and on snow (winter, or snow terrain layers). Each step presses a
/// soft print into the ground that slowly fades. All prints share one dynamic mesh (one draw call) with a small budget.
/// </summary>
[DisallowMultipleComponent]
public sealed class FootprintTrail : MonoBehaviour
{
    public enum Surface { None, Sand, Snow }

    public Surface LastSurface { get; private set; }
    public int LivePrints { get { int n = 0; for (int i = 0; i < Max; i++) if (prints[i].life > 0f) n++; return n; } }

    static readonly bool Mobile = Application.isMobilePlatform;
    static readonly int Max = Mobile ? 28 : 48;
    const float WalkStep = .5f, RunStep = .8f, SandLife = 14f, SnowLife = 30f, FadeTime = 5f;
    // Prints are a shadowed hollow: a darker, slightly cooler shade of the ground, never opaque.
    static readonly Color SandPrint = new(.36f, .28f, .19f, .42f), SnowPrint = new(.55f, .64f, .8f, .5f);

    struct Print { public Vector3 a, b, c, d; public float life, maxLife; public Color color; }

    PlayerController movement;
    bool useLinearColorSpace;
    Transform leftFoot, rightFoot;
    readonly Print[] prints = new Print[Max];
    int next;
    bool leftNext;
    float travelled;
    Vector3 lastPos;
    Mesh mesh;
    GameObject printHolder;
    Vector3[] verts;
    Color[] colors;
    static Material printMaterial;
    static Texture2D printTexture;

    void Awake()
    {
        useLinearColorSpace = QualitySettings.activeColorSpace == ColorSpace.Linear;
        movement = GetComponent<PlayerController>();
        lastPos = transform.position;
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (printHolder != null) Destroy(printHolder);
    }

    void LateUpdate()
    {
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        float moved = delta.magnitude;
        bool walking = movement != null && movement.IsGrounded && !movement.IsRiding && moved > .0005f && moved < 1f;
        if (!walking) travelled = 0f;
        else
        {
            travelled += moved;
            bool running = movement.CurrentMode == PlayerController.MovementMode.Run || movement.CurrentMode == PlayerController.MovementMode.Sprint;
            float step = running ? RunStep : WalkStep;
            if (travelled >= step)
            {
                travelled %= step;
                Step(delta / moved);
            }
        }
        Fade();
    }

    void Step(Vector3 heading)
    {
        Surface surface = SurfaceAt(transform.position, out Terrain terrain);
        LastSurface = surface;
        if (surface == Surface.None || terrain == null) return;
        ResolveFeet();
        bool left = leftNext;
        leftNext = !leftNext;
        Transform foot = left ? leftFoot : rightFoot;
        Vector3 side = Vector3.Cross(Vector3.up, heading).normalized;
        Vector3 at = foot != null ? foot.position : transform.position + side * (left ? -.1f : .1f);
        // Keep the print near the body line even when the clip's foot swings wide.
        Vector3 flat = at - transform.position; flat.y = 0f;
        float lateral = Mathf.Clamp(Vector3.Dot(flat, side), -.14f, .14f);
        if (Mathf.Abs(lateral) < .06f) lateral = left ? -.08f : .08f;
        float along = Mathf.Clamp(Vector3.Dot(flat, heading), -.2f, .2f);
        at = transform.position + side * lateral + heading * along;
        // Feet point slightly outward.
        Vector3 forward = Quaternion.AngleAxis(left ? -6f : 6f, Vector3.up) * heading;
        AddPrint(terrain, at, forward, left, surface);
    }

    void AddPrint(Terrain terrain, Vector3 center, Vector3 forward, bool left, Surface surface)
    {
        EnsureMesh();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        const float halfW = .06f, halfL = .14f;
        ref Print p = ref prints[next];
        next = (next + 1) % Max;
        p.a = OnGround(terrain, center - right * halfW - forward * halfL);
        p.b = OnGround(terrain, center + right * halfW - forward * halfL);
        p.c = OnGround(terrain, center + right * halfW + forward * halfL);
        p.d = OnGround(terrain, center - right * halfW + forward * halfL);
        // Mirror the texture for the left foot.
        if (left) { (p.a, p.b) = (p.b, p.a); (p.c, p.d) = (p.d, p.c); }
        p.maxLife = p.life = surface == Surface.Snow ? SnowLife : SandLife;
        p.color = surface == Surface.Snow ? SnowPrint : SandPrint;
        p.color.a *= Random.Range(.85f, 1.1f);
    }

    static Vector3 OnGround(Terrain terrain, Vector3 p)
    {
        p.y = terrain.SampleHeight(p) + terrain.transform.position.y + .01f;
        return p;
    }

    void Fade()
    {
        if (mesh == null) return;
        float dt = Time.deltaTime;
        bool any = false;
        for (int i = 0; i < Max; i++)
        {
            ref Print p = ref prints[i];
            int v = i * 4;
            if (p.life > 0f)
            {
                p.life -= dt;
                any = true;
                Color c = p.color;
                c.a *= Mathf.Clamp01(p.life / FadeTime);
                if (useLinearColorSpace) { float a = c.a; c = c.linear; c.a = a; }
                verts[v] = p.a; verts[v + 1] = p.b; verts[v + 2] = p.c; verts[v + 3] = p.d;
                colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = c;
            }
            else if (colors[v].a != 0f)
            {
                colors[v] = colors[v + 1] = colors[v + 2] = colors[v + 3] = Color.clear;
                verts[v + 1] = verts[v + 2] = verts[v + 3] = verts[v];
                any = true;
            }
        }
        if (!any) return;
        mesh.vertices = verts;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }

    void ResolveFeet()
    {
        if (leftFoot != null && rightFoot != null) return;
        Animator animator = movement != null ? movement.CharacterAnimator : GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return;
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    // ---- Surface ----

    /// <summary>Sand on beach terrain layers, snow in winter or on snow layers; nothing in water or off terrain.</summary>
    public static Surface SurfaceAt(Vector3 position, out Terrain terrain)
    {
        terrain = null;
        if (!Physics.Raycast(position + Vector3.up * .4f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return Surface.None;
        if (!(hit.collider is TerrainCollider)) return Surface.None;
        terrain = hit.collider.GetComponent<Terrain>();
        if (terrain == null || terrain.terrainData == null) return Surface.None;
        if (FishingWaterSurface.TrySample(hit.point, out float water, out _) && water > hit.point.y + .03f) return Surface.None;
        bool winter = SeasonVisualController.CurrentSeason == CropSeason.Winter &&
            SeasonVisualController.CurrentProfile != null && SeasonVisualController.CurrentProfile.snowAmount >= .5f;
        float sand = LayerWeight(terrain, hit.point, out float snowLayer);
        if (winter || snowLayer > .45f) return Surface.Snow;
        return sand > .45f ? Surface.Sand : Surface.None;
    }

    static float LayerWeight(Terrain terrain, Vector3 point, out float snow)
    {
        snow = 0f;
        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null || layers.Length == 0 || data.alphamapLayers == 0) return 0f;
        Vector3 local = point - terrain.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
        float sand = 0f;
        for (int i = 0; i < layers.Length && i < weights.GetLength(2); i++)
        {
            if (layers[i] == null) continue;
            string name = layers[i].name.ToLowerInvariant();
            if (name.Contains("snow") || name.Contains("salju")) snow += weights[0, 0, i];
            else if (name.Contains("sand") || name.Contains("pasir") || name.Contains("beach") || name.Contains("pantai") || name.Contains("shell"))
                sand += weights[0, 0, i];
        }
        return sand;
    }

    // ---- Rendering resources ----

    void EnsureMesh()
    {
        if (mesh != null) return;
        mesh = new Mesh { name = "Footprints" };
        mesh.MarkDynamic();
        verts = new Vector3[Max * 4];
        colors = new Color[Max * 4];
        var uv = new Vector2[Max * 4];
        var tris = new int[Max * 6];
        for (int i = 0; i < Max; i++)
        {
            int v = i * 4, t = i * 6;
            uv[v] = new Vector2(0, 0); uv[v + 1] = new Vector2(1, 0); uv[v + 2] = new Vector2(1, 1); uv[v + 3] = new Vector2(0, 1);
            tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1; tris[t + 3] = v; tris[t + 4] = v + 3; tris[t + 5] = v + 2;
        }
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.colors = colors;
        mesh.triangles = tris;
        printHolder = new GameObject("FootprintTrail_Prints");
        printHolder.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = printHolder.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = PrintMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static Material PrintMaterial()
    {
        if (printMaterial != null) return printMaterial;
        if (printTexture == null) printTexture = MakePrintTexture();
        Shader shader = Resources.Load<Shader>("Effects/footprint") ?? Shader.Find("Nature Paradise/Footprint");
        printMaterial = new Material(shader) { name = "Footprint", mainTexture = printTexture };
        return printMaterial;
    }

    static float Oval(float u, float v, float ru, float rv) => Mathf.Sqrt(u * u / (ru * ru) + v * v / (rv * rv));

    // A bare-sole print with very soft edges: rounded ball, slim outer arch, round heel. Heel and ball press deepest.
    static Texture2D MakePrintTexture()
    {
        const int w = 64, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Footprint" };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = (x + .5f) / w * 2f - 1f, v = (y + .5f) / h;   // u across, v heel (0) -> toe (1)
            float ball = Oval(u + .05f, v - .7f, .8f, .26f);
            float heel = Oval(u, v - .19f, .62f, .16f);
            float arch = Oval(u - .22f, v - .44f, .38f, .2f);
            float d = Mathf.Min(ball, Mathf.Min(heel, arch * 1.05f));
            float shape = 1f - Mathf.SmoothStep(.7f, 1.05f, d);
            // Deeper (darker) at heel and ball centres, shallow at the arch.
            float press = Mathf.Max(1f - Mathf.SmoothStep(0f, 1f, ball), 1f - Mathf.SmoothStep(0f, 1f, heel));
            float depth = Mathf.Lerp(.55f, 1f, press);
            px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * shape * depth));
        }
        tex.SetPixels32(px);
        tex.Apply(true, true);
        return tex;
    }
}
