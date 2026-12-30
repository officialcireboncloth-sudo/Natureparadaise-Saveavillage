using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Gives every river a real beginning: at the upstream end of each river mesh (lowest UV1.y, the "downstream metres"
/// coordinate) it builds a mossy rock outcrop with water falling out of it into the pool where the river starts,
/// with churning foam, a little mist, rings on the water and a soft roar. The highest source becomes the big
/// waterfall; the others are small cascades. Built once per loaded scene from the meshes themselves, so it follows
/// the rivers if they are reshaped. Rivers that flow out of a lake are left alone.
/// </summary>
public sealed class RiverSources : MonoBehaviour
{
    sealed class Fall
    {
        public Transform root;
        public Vector3 pool, lip;
        public bool grand;
        public readonly List<Transform> puffs = new();
        public readonly List<float> puffAge = new();
        public float nextRipple;
        public AudioSource sound;
    }

    static RiverSources instance;
    static AudioClip roar;
    readonly List<Fall> falls = new();
    Material rockMaterial, mossMaterial, curtainMaterial, foamMaterial, mistMaterial;
    Mesh puffMesh;
    int builtForScene = -1;
    float buildAt = -1f;
    Camera viewer;

    /// <summary>Upstream pools with a waterfall (for tests and the map).</summary>
    public static IEnumerable<Vector3> Pools => instance != null ? instance.falls.Select(f => f.pool) : Enumerable.Empty<Vector3>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (instance != null) return;
        var go = new GameObject("River Sources");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RiverSources>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => buildAt = Time.time + .5f;

    void Start() => buildAt = Time.time + .5f;

    void Update()
    {
        if (buildAt >= 0f && Time.time >= buildAt)
        {
            buildAt = -1f;
            Rebuild();
        }
        if (falls.Count == 0) return;
        bool inside = SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
        if (viewer == null) viewer = Camera.main;
        float now = Time.time, dt = Time.deltaTime;
        Vector3 eye = viewer != null ? viewer.transform.position : Vector3.zero;
        foreach (Fall fall in falls)
        {
            if (fall.root == null) continue;
            bool near = !inside && viewer != null && (fall.pool - eye).sqrMagnitude < 70f * 70f;
            bool show = !inside && (viewer == null || (fall.pool - eye).sqrMagnitude < 260f * 260f);
            if (fall.root.gameObject.activeSelf != show) fall.root.gameObject.SetActive(show);
            if (!near) continue;
            if (now >= fall.nextRipple)
            {
                fall.nextRipple = now + (fall.grand ? .35f : .7f);
                Vector2 jitter = Random.insideUnitCircle * (fall.grand ? 1.2f : .6f);
                WaterRipples.Emit(fall.pool + new Vector3(jitter.x, .02f, jitter.y), fall.grand ? .9f : .55f);
            }
            for (int i = 0; i < fall.puffs.Count; i++)
            {
                float age = fall.puffAge[i] + dt;
                float life = fall.grand ? 3.2f : 2.4f;
                if (age > life)
                {
                    age = 0f;
                    Vector2 spread = Random.insideUnitCircle * (fall.grand ? 1.4f : .7f);
                    fall.puffs[i].position = fall.pool + new Vector3(spread.x, .2f, spread.y);
                }
                fall.puffAge[i] = age;
                float k = age / life;
                Transform puff = fall.puffs[i];
                puff.position += Vector3.up * (dt * (fall.grand ? .55f : .35f));
                puff.localScale = Vector3.one * Mathf.Lerp(.8f, fall.grand ? 3.4f : 1.8f, k) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 1.1f));
                if (viewer != null) puff.rotation = Quaternion.LookRotation(puff.position - eye, Vector3.up);
            }
        }
    }

    void Rebuild()
    {
        // Entering a house loads its scene on top of the world: keep the falls, they are only hidden meanwhile.
        if (SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior) return;
        foreach (Fall fall in falls) if (fall.root != null) Destroy(fall.root.gameObject);
        falls.Clear();
        EnsureMaterials();
        var sources = new List<(Vector3 centre, Vector3 downstream, float width)>();
        foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!renderer.enabled) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null || !mesh.isReadable) continue;
            Material[] materials = renderer.sharedMaterials;
            for (int sub = 0; sub < materials.Length && sub < mesh.subMeshCount; sub++)
            {
                if (materials[sub] == null || materials[sub].shader == null || !materials[sub].shader.name.Contains("River")) continue;
                sources.AddRange(FindSources(renderer, mesh, sub));
            }
        }
        if (sources.Count == 0) return;
        float highest = sources.Max(s => s.centre.y);
        foreach (var (centre, downstream, width) in sources)
            if (!HighFalls.Feeds(centre)) falls.Add(Build(centre, downstream, width, Mathf.Approximately(centre.y, highest)));
        if (Application.isEditor)
            Debug.Log("[RiverSources] " + string.Join(" | ", sources.Select(s => $"{s.centre:F1} hilir {s.downstream:F2} lebar {s.width:0.0}")));
    }

    /// <summary>
    /// The beginnings of every strand in one river mesh. A mesh can hold several strands (a side branch, a stream
    /// out of a lake), each counting its own downstream metres, so the river is cut into one metre slices, each
    /// slice split into pieces by place, and a piece with nothing just upstream of it is a beginning.
    /// </summary>
    static IEnumerable<(Vector3 centre, Vector3 downstream, float width)> FindSources(MeshRenderer renderer, Mesh mesh, int sub)
    {
        var uv1 = new List<Vector2>();
        mesh.GetUVs(1, uv1);
        Vector3[] vertices = mesh.vertices;
        if (uv1.Count != vertices.Length) yield break;
        var river = new HashSet<int>(mesh.GetTriangles(sub));
        if (river.Count == 0) yield break;
        Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
        var world = new Dictionary<int, Vector3>(river.Count);
        foreach (int i in river) world[i] = toWorld.MultiplyPoint3x4(vertices[i]);
        float minV = river.Min(i => uv1[i].y);
        int count = Mathf.CeilToInt(river.Max(i => uv1[i].y) - minV) + 1;
        var slices = new List<int>[count];
        for (int b = 0; b < count; b++) slices[b] = new List<int>();
        foreach (int i in river) slices[Mathf.Clamp(Mathf.FloorToInt(uv1[i].y - minV), 0, count - 1)].Add(i);
        var pieces = new List<(Vector3 mean, float width)>[count];
        for (int b = 0; b < count; b++)
        {
            pieces[b] = new List<(Vector3, float)>();
            var left = new List<int>(slices[b]);
            while (left.Count > 0)
            {
                var piece = new List<int> { left[^1] };
                left.RemoveAt(left.Count - 1);
                for (int k = 0; k < piece.Count; k++)
                    for (int j = left.Count - 1; j >= 0; j--)
                    {
                        Vector3 d = world[left[j]] - world[piece[k]];
                        if (d.x * d.x + d.z * d.z < 36f) { piece.Add(left[j]); left.RemoveAt(j); }
                    }
                Vector3 mean = Vector3.zero;
                foreach (int i in piece) mean += world[i];
                pieces[b].Add((mean / piece.Count, piece.Max(i => uv1[i].x) - piece.Min(i => uv1[i].x)));
            }
        }
        static bool Near(Vector3 a, Vector3 b, float r) => (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < r * r;
        for (int b = 0; b + 8 < count; b++)
            foreach (var (mean, width) in pieces[b])
            {
                if (b > 0 && pieces[b - 1].Any(p => Near(p.mean, mean, 12f))) continue;
                // Follow the strand a few metres down to see which way it flows.
                Vector3 at = mean;
                for (int k = 1; k <= 7; k++)
                {
                    var next = pieces[b + k].Where(p => Near(p.mean, at, 12f)).OrderBy(p => (p.mean - at).sqrMagnitude).ToList();
                    if (next.Count == 0) break;
                    at = next[0].mean;
                }
                Vector3 flow = at - mean;
                flow.y = 0f;
                if (flow.sqrMagnitude < 4f) continue;
                Vector3 downstream = flow.normalized;
                float w = Mathf.Max(1.5f, width);
                // Fed by a lake or a pond just upstream, or already the sea: no waterfall needed.
                if (FedByStillWater(mean, downstream, w)) continue;
                yield return (mean, downstream, w);
            }
    }

    /// <summary>A lake, pond or the sea right behind or beside the start of a strand.</summary>
    static bool FedByStillWater(Vector3 head, Vector3 downstream, float width)
    {
        Vector3 right = Vector3.Cross(Vector3.up, downstream);
        for (int ring = 1; ring <= 3; ring++)
        {
            float r = width * .5f + ring * 3.5f;
            for (int k = -3; k <= 3; k++)
            {
                // A fan from straight upstream round to either side.
                float angle = k * 35f * Mathf.Deg2Rad;
                Vector3 dir = -downstream * Mathf.Cos(angle) + right * Mathf.Sin(angle);
                if (FishingWaterSurface.TrySample(head + dir * r, out _, out FishingWaterType type) && type != FishingWaterType.River) return true;
            }
        }
        return false;
    }

    Fall Build(Vector3 centre, Vector3 forward, float width, bool grand)
    {
        float height = grand ? 8.5f : 3.6f;
        float curtain = Mathf.Clamp(width * .55f, 1.2f, grand ? 4.2f : 2.2f);
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float surface = centre.y;
        // The back of the pool: where the water comes down.
        Vector3 back = centre - forward * Mathf.Max(.6f, width * .32f);
        var root = new GameObject(grand ? "Air Terjun" : "Mata Air").transform;
        root.SetParent(transform, false);
        root.SetPositionAndRotation(new Vector3(back.x, surface, back.z), Quaternion.LookRotation(forward, Vector3.up));

        // ---- Rock outcrop (local space: +z downstream, y up from the water surface) ----
        var b = new LowPolyMeshBuilder(2) { topSubmesh = 1 };
        var random = new System.Random(Mathf.RoundToInt(back.x * 13f + back.z * 7f));
        float R() => (float)random.NextDouble();
        float s = grand ? 1.7f : 1f;
        // Central column behind the lip, stacked up to the fall height.
        int stack = grand ? 4 : 2;
        for (int i = 0; i < stack; i++)
        {
            float y = -0.8f + (height + .6f) * (i + .5f) / stack;
            float r = (curtain * .6f + 1.2f) * (1.15f - i * .08f);
            b.Ellipsoid(new Vector3((R() - .5f) * .5f, y, -r * .75f), new Vector3(r * 1.15f, (height + 1.4f) / stack * .75f, r), Quaternion.Euler(0f, R() * 40f - 20f, 0f), 8, 5, 0, .16f, random.Next());
        }
        // Wings curving round the pool, lower towards the front.
        int wing = grand ? 6 : 4;
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < wing; i++)
            {
                float k = (i + 1f) / wing;
                float angle = Mathf.Lerp(18f, 112f, k) * side * Mathf.Deg2Rad;
                float ring = width * .5f + 1.4f * s;
                Vector3 at = new(Mathf.Sin(angle) * ring, 0f, -Mathf.Cos(angle) * ring * .8f - .4f);
                float tall = Mathf.Lerp(height * .85f, .6f, k) * (.8f + R() * .4f);
                float r = (1.1f + R() * .9f) * s * Mathf.Lerp(1f, .7f, k);
                at.y = tall * .45f - .5f;
                b.Ellipsoid(at, new Vector3(r, tall * .6f + .3f, r * (.9f + R() * .3f)), Quaternion.Euler(R() * 10f, R() * 360f, R() * 10f), 7, 4, 0, .2f, random.Next());
            }
        // A few boulders in and beside the pool.
        for (int i = 0; i < (grand ? 7 : 4); i++)
        {
            float angle = (R() * 140f - 70f) * Mathf.Deg2Rad;
            float ring = width * (.35f + R() * .3f) + curtain * .4f;
            float r = (.35f + R() * .5f) * s * .8f;
            b.Ellipsoid(new Vector3(Mathf.Sin(angle) * ring, -.15f, .8f + Mathf.Cos(angle) * ring * .6f), new Vector3(r * 1.3f, r * .7f, r), Quaternion.Euler(0f, R() * 360f, 0f), 6, 4, 0, .22f, random.Next());
        }
        var rocks = new GameObject("Batu");
        rocks.transform.SetParent(root, false);
        var rockMesh = b.Build("Batu air terjun");
        rocks.AddComponent<MeshFilter>().sharedMesh = rockMesh;
        var rockRenderer = rocks.AddComponent<MeshRenderer>();
        rockRenderer.sharedMaterials = new[] { rockMaterial, mossMaterial };
        rockRenderer.shadowCastingMode = ShadowCastingMode.On;
        rocks.AddComponent<MeshCollider>().sharedMesh = rockMesh;

        // ---- Falling water: out over the lip, then straight down into the pool ----
        Vector3 lip = new(0f, height, -.15f);
        float reach = grand ? 1.3f : .7f;
        var curtainMesh = CurtainMesh(lip, reach, curtain, grand ? 20 : 12);
        AddPart(root, "Tirai Air", curtainMesh, curtainMaterial, height + 1f);
        // Foam where it lands.
        AddPart(root, "Busa", DiscMesh(curtain * .75f + (grand ? 1.6f : .7f)), foamMaterial, 1f, new Vector3(0f, .035f, reach + .1f));

        var fall = new Fall { root = root, grand = grand, lip = root.TransformPoint(lip), pool = root.TransformPoint(new Vector3(0f, 0f, reach + .1f)) };
        // Mist puffs.
        for (int i = 0; i < (grand ? 10 : 4); i++)
        {
            var puff = new GameObject("Kabut");
            puff.transform.SetParent(root, true);
            puff.AddComponent<MeshFilter>().sharedMesh = puffMesh;
            var r = puff.AddComponent<MeshRenderer>();
            r.sharedMaterial = mistMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            fall.puffs.Add(puff.transform);
            fall.puffAge.Add(Random.Range(0f, 3f));
            puff.transform.position = fall.pool;
        }
        // Roar.
        var sound = root.gameObject.AddComponent<AudioSource>();
        sound.clip = Roar();
        sound.loop = true;
        sound.spatialBlend = 1f;
        sound.rolloffMode = AudioRolloffMode.Linear;
        sound.minDistance = grand ? 4f : 2f;
        sound.maxDistance = grand ? 45f : 22f;
        sound.volume = grand ? .55f : .3f;
        sound.dopplerLevel = 0f;
        sound.transform.position = fall.pool;
        sound.Play();
        fall.sound = sound;
        return fall;
    }

    static void AddPart(Transform root, string name, Mesh mesh, Material material, float lift, Vector3 offset = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = offset;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
    }

    /// <summary>A curved ribbon: leaves the lip moving forward, bends down and hits the pool. uv.y 0 at the lip.</summary>
    static Mesh CurtainMesh(Vector3 lip, float reach, float width, int rows)
    {
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var colors = new List<Color>();
        var triangles = new List<int>();
        const int columns = 6;
        float length = 0f;
        Vector3 previous = lip;
        for (int r = 0; r <= rows; r++)
        {
            float t = r / (float)rows;
            // Thrown out over the edge, then falling: forward grows like the square root of the drop.
            Vector3 centre = new(0f, Mathf.Lerp(lip.y, -.05f, t * t * .35f + t * .65f), lip.z + reach * Mathf.Sqrt(t));
            if (r > 0) length += Vector3.Distance(previous, centre);
            previous = centre;
            float spread = Mathf.Lerp(.85f, 1.15f, t);
            for (int c = 0; c <= columns; c++)
            {
                float u = c / (float)columns;
                float bulge = Mathf.Sin(u * Mathf.PI) * .12f;
                vertices.Add(centre + new Vector3((u - .5f) * width * spread, 0f, bulge));
                uvs.Add(new Vector2(u, t));
                colors.Add(new Color(1f, 1f, 1f, r == 0 ? .6f : 1f));
            }
        }
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                int a = r * (columns + 1) + c, b = a + 1, d = a + columns + 1, e = d + 1;
                triangles.Add(a); triangles.Add(d); triangles.Add(b);
                triangles.Add(b); triangles.Add(d); triangles.Add(e);
            }
        var mesh = new Mesh { name = "Tirai air terjun" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static Mesh DiscMesh(float radius)
    {
        const int segments = 20;
        var vertices = new List<Vector3> { Vector3.zero };
        var uvs = new List<Vector2> { new(.5f, .5f) };
        var triangles = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            vertices.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius);
            uvs.Add(new Vector2(.5f + Mathf.Cos(a) * .5f, .5f + Mathf.Sin(a) * .5f));
            if (i > 0) { triangles.Add(0); triangles.Add(i + 1); triangles.Add(i); }
        }
        var mesh = new Mesh { name = "Busa kolam" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(Enumerable.Repeat(Color.white, vertices.Count).ToList());
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void EnsureMaterials()
    {
        if (rockMaterial != null) return;
        rockMaterial = LowPolyMeshBuilder.MakeMaterial("Batu Tebing", new Color(.47f, .45f, .42f), .15f);
        mossMaterial = LowPolyMeshBuilder.MakeMaterial("Lumut", new Color(.36f, .52f, .24f), .1f);
        Shader shader = Shader.Find("Nature Paradise/Waterfall");
        curtainMaterial = new Material(shader) { name = "Tirai Air", enableInstancing = true };
        curtainMaterial.SetFloat("_Mode", 0f);
        foamMaterial = new Material(shader) { name = "Busa Air Terjun", enableInstancing = true };
        foamMaterial.SetFloat("_Mode", 1f);
        mistMaterial = new Material(shader) { name = "Kabut Air Terjun", enableInstancing = true };
        mistMaterial.SetFloat("_Mode", 2f);
        mistMaterial.renderQueue = 3000 - 20;
        puffMesh = new Mesh { name = "Kabut" };
        puffMesh.SetVertices(new List<Vector3> { new(-.5f, -.5f, 0f), new(.5f, -.5f, 0f), new(.5f, .5f, 0f), new(-.5f, .5f, 0f) });
        puffMesh.SetUVs(0, new List<Vector2> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) });
        puffMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
        puffMesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
        puffMesh.RecalculateBounds();
    }

    /// <summary>Two seconds of soft brown noise, looped: the low roar of falling water.</summary>
    internal static AudioClip Roar()
    {
        if (roar != null) return roar;
        const int rate = 22050;
        int length = rate * 2;
        var data = new float[length];
        var random = new System.Random(7);
        float brown = 0f, smooth = 0f;
        for (int i = 0; i < length; i++)
        {
            float white = (float)random.NextDouble() * 2f - 1f;
            brown = Mathf.Clamp(brown + white * .02f, -1f, 1f) * .998f;
            smooth += (white - smooth) * .35f;
            data[i] = brown * 3.2f + smooth * .12f;
        }
        // Cross-fade the ends so the loop has no click.
        const int fade = 2205;
        for (int i = 0; i < fade; i++)
        {
            float k = i / (float)fade;
            data[i] = data[i] * k + data[length - fade + i] * (1f - k);
        }
        roar = AudioClip.Create("Gemuruh air", length - fade, 1, rate, false);
        roar.SetData(data.Take(length - fade).ToArray(), 0);
        return roar;
    }
}
