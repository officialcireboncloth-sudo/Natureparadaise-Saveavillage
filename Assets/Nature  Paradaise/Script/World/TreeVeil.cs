using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A tree standing between the camera and the player turns to glass as a whole, softly, and comes back when the player walks
/// on. Real blending instead of dots: only the one or two trees in the way get see-through copies of their materials
/// (_NP_Veil, _NPSrc, _NPDst in the plant shaders), all others keep drawing as cheaply as before. Shadows stay.
/// </summary>
[DefaultExecutionOrder(410)]
public sealed class TreeVeil : MonoBehaviour
{
    // Leaves lie in many layers over each other, so each one must be much clearer than a trunk or a palm.
    const float Clear = .26f, ClearLeaves = .1f, FadeSeconds = .28f, LeastHeight = 1.7f;
    // Share of the player that must be hidden before a tree fades, and below which it comes back.
    const float Start = .4f, Stay = .2f;
    static readonly int VeilId = Shader.PropertyToID("_NP_Veil"), BaseId = Shader.PropertyToID("_BaseColor");

    sealed class Veiled
    {
        public Component tree;
        public readonly List<Renderer> renderers = new();
        public readonly List<Material[]> before = new();
        public readonly List<Material> glass = new();
        public readonly List<float> clear = new();
        public float shown = 1f;
        public bool covers;
    }

    readonly List<Veiled> veiled = new();
    readonly List<Renderer> parts = new();
    Transform player;
    Camera eye;
    float nextSearch;

    // Trees that are only scenery (blossom trees by the roads, mangroves): pooled, each registered once when it is made.
    static readonly List<Transform> scenery = new();
    int next;

    /// <summary>A tall piece of scenery that may hide the player.</summary>
    public static void Add(Transform tree) => scenery.Add(tree);

    /// <summary>Trees see-through right now (for tests).</summary>
    public static int Count { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { scenery.Clear(); counting.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var go = new GameObject("Tree Veil");
        DontDestroyOnLoad(go);
        go.AddComponent<TreeVeil>();
    }

    void OnDisable()
    {
        for (int i = veiled.Count - 1; i >= 0; i--) Restore(i);
        Count = 0;
    }

    void LateUpdate()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
        }
        if (eye == null || !eye.isActiveAndEnabled) eye = Camera.main;
        if (eye == null) return;

        foreach (Veiled v in veiled) v.covers = Standing(v.tree) && Hidden(v.tree) > Stay;
        // The trees around the player are few; looking at a third of them each frame is soon enough.
        IReadOnlyList<WorldTree> trees = WorldTree.Active;
        for (int i = Time.frameCount % 3; i < trees.Count; i += 3)
        {
            WorldTree tree = trees[i];
            if (tree != null && !tree.IsTransitioning) Look(tree);
        }
        for (int i = Mathf.Min(scenery.Count, scenery.Count / 6 + 1); i > 0; i--)
        {
            next = (next + 1) % scenery.Count;
            if (scenery[next] == null) { scenery.RemoveAt(next); if (scenery.Count == 0) break; continue; }
            Look(scenery[next]);
        }
        float step = Time.unscaledDeltaTime / FadeSeconds;
        for (int i = veiled.Count - 1; i >= 0; i--)
        {
            Veiled v = veiled[i];
            v.shown = Mathf.MoveTowards(v.shown, v.covers ? 0f : 1f, step);
            // Put back into the pool, felled or grown back in full: the real materials again.
            if (v.tree == null || !v.tree.gameObject.activeInHierarchy || !v.covers && v.shown >= 1f) { Restore(i); continue; }
            float seen = Mathf.SmoothStep(0f, 1f, v.shown);
            for (int k = 0; k < v.glass.Count; k++)
            {
                float alpha = Mathf.Lerp(v.clear[k], 1f, seen);
                if (v.glass[k].HasProperty(VeilId)) v.glass[k].SetFloat(VeilId, alpha);
                else { Color colour = v.glass[k].GetColor(BaseId); colour.a = alpha; v.glass[k].SetColor(BaseId, colour); }
            }
        }
        Count = veiled.Count;
    }

    void Look(Component tree)
    {
        if ((tree.transform.position - player.position).sqrMagnitude < 400f && Standing(tree) && !Known(tree) && Hidden(tree) > Start) Begin(tree);
    }

    static bool Standing(Component tree) => tree != null && tree.gameObject.activeInHierarchy && (tree is not WorldTree wild || wild.GrowthState == TreeGrowthState.Standing);

    // The bark of the blossom trees.
    static bool Lit(Material m) => m.shader.name == "Universal Render Pipeline/Lit";

    bool Known(Component tree)
    {
        foreach (Veiled v in veiled) if (v.tree == tree) return true;
        return false;
    }

    /// <summary>Is this tree see-through now (for tests)?</summary>
    public bool Shows(Component tree) => Known(tree);

    /// <summary>
    /// The share of the player that this tree really hides from the camera, 0 to 1. Goes by where its leaves and wood are, so
    /// standing beside the trunk or under a high crown in plain view leaves the tree whole.
    /// </summary>
    public float Hidden(Component tree)
    {
        if (!BoundsOf(tree, out Bounds b) || b.size.y < LeastHeight) return 0f;
        bool flat = eye.orthographic, measured = false;
        float sum = 0f;
        // Is the tree anywhere near the way to the camera at all?
        Vector3 middle = player.position + Vector3.up * .8f, toEye = flat ? -eye.transform.forward : (eye.transform.position - middle).normalized;
        Bounds wide = b; wide.Expand(1.6f);
        if (!wide.IntersectRay(new Ray(middle, toEye))) return 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 from = player.position + Vector3.up * (.2f + .4f * i), to = eye.transform.position - from;
            float far = flat ? 60f : to.magnitude, depth = 0f;
            Vector3 way = flat ? -eye.transform.forward : to / Mathf.Max(.01f, far);
            foreach (Renderer r in parts)
            {
                if (!Counts(r)) continue;
                TreeShapes.Shape shape = MeshOf(r) is { } mesh ? TreeShapes.Of(mesh) : null;
                if (shape == null) continue;
                measured = true;
                depth += TreeShapes.Along(shape, r.transform, from, way, far);
            }
            sum += 1f - Mathf.Exp(-depth);
        }
        // Not measured (a tree of another island): a well filled egg, as before.
        return measured ? sum / 4f : Egg(b);
    }

    static Mesh MeshOf(Renderer r) => r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;

    // Of a tree with simpler copies of itself for far away, only the finest counts.
    static readonly Dictionary<Renderer, bool> counting = new();
    static bool Counts(Renderer r)
    {
        if (r is not (MeshRenderer or SkinnedMeshRenderer) || !r.enabled) return false;
        if (counting.TryGetValue(r, out bool yes)) return yes;
        yes = true;
        var group = r.GetComponentInParent<LODGroup>();
        if (group != null)
        {
            LOD[] steps = group.GetLODs();
            bool first = steps.Length == 0 || System.Array.IndexOf(steps[0].renderers, r) >= 0, later = false;
            for (int i = 1; i < steps.Length; i++) later |= System.Array.IndexOf(steps[i].renderers, r) >= 0;
            yes = first || !later;
        }
        if (counting.Count > 4000) counting.Clear();
        return counting[r] = yes;
    }

    float Egg(Bounds b)
    {
        int hidden = 0;
        Vector3 half = new Vector3(b.extents.x, b.extents.y * .84f, b.extents.z) * .94f;
        Vector3 centre = b.center + Vector3.up * (b.extents.y * .16f);
        for (int i = 0; i < 3; i++)
        {
            Vector3 from = player.position + Vector3.up * (.3f + .6f * i), to = eye.transform.position - from;
            float far = eye.orthographic ? 60f : to.magnitude;
            Vector3 way = eye.orthographic ? -eye.transform.forward : to / Mathf.Max(.01f, far);
            Vector3 p = Divide(from - centre, half), d = Divide(way, half);
            float along = Mathf.Clamp(-Vector3.Dot(p, d) / d.sqrMagnitude, 0f, far);
            // Fuller than a ball: crowns reach into the corners of their box.
            Vector3 q = p + d * along, s = Vector3.Scale(q, q);
            if (along > 0f && Mathf.Pow(s.x, 1.5f) + Mathf.Pow(s.y, 1.5f) + Mathf.Pow(s.z, 1.5f) < 1f) hidden++;
        }
        return hidden / 3f;
    }

    static Vector3 Divide(Vector3 a, Vector3 b) => new(a.x / Mathf.Max(.05f, b.x), a.y / Mathf.Max(.05f, b.y), a.z / Mathf.Max(.05f, b.z));

    bool BoundsOf(Component tree, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        tree.GetComponentsInChildren(false, parts);
        foreach (Renderer r in parts)
        {
            if (r is not (MeshRenderer or SkinnedMeshRenderer) || !r.enabled) continue;
            if (any) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; any = true; }
        }
        return any;
    }

    void Begin(Component tree)
    {
        var v = new Veiled { tree = tree, covers = true };
        tree.GetComponentsInChildren(true, parts);
        foreach (Renderer r in parts)
        {
            if (r is not (MeshRenderer or SkinnedMeshRenderer)) continue;
            Material[] own = r.sharedMaterials;
            Material[] glass = null;
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] == null || !own[i].HasProperty(VeilId) && !Lit(own[i])) continue;
                int same = -1;
                for (int k = 0; k < v.glass.Count && same < 0; k++) if (v.glass[k].name == own[i].name && v.glass[k].shader == own[i].shader) same = k;
                if (same < 0)
                {
                    var copy = new Material(own[i]) { name = own[i].name, hideFlags = HideFlags.DontSave };
                    bool lit = Lit(own[i]);
                    copy.SetFloat(lit ? "_SrcBlend" : "_NPSrc", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    copy.SetFloat(lit ? "_DstBlend" : "_NPDst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    if (lit) { copy.SetFloat("_Surface", 1f); copy.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); }
                    v.clear.Add(own[i].shader.name.Contains("Leaf") || own[i].shader.name.Contains("Vegetation") ? ClearLeaves : Clear);
                    // After the water, which must stay visible through the leaves.
                    copy.renderQueue = 3150;
                    same = v.glass.Count;
                    v.glass.Add(copy);
                }
                glass ??= (Material[])own.Clone();
                glass[i] = v.glass[same];
            }
            if (glass == null) continue;
            v.renderers.Add(r);
            v.before.Add(own);
            r.sharedMaterials = glass;
        }
        veiled.Add(v);
    }

    void Restore(int index)
    {
        Veiled v = veiled[index];
        veiled.RemoveAt(index);
        for (int i = 0; i < v.renderers.Count; i++) if (v.renderers[i] != null) v.renderers[i].sharedMaterials = v.before[i];
        foreach (Material m in v.glass) Destroy(m);
    }
}
