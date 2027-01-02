using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Real, animated fish (or junk) models for the water: schools, the fish nibbling the bobber, the hooked fish and the
/// catch held over the head. The model is centred on its root, its body runs along +Z and it is exactly
/// <c>length</c> metres long.
/// </summary>
public static class FishVisual
{

    public static GameObject Create(ItemSO item, Transform parent, float length, bool animate, bool fast = false)
    {
        var root = new GameObject(item != null ? $"Fish Visual · {item.itemName}" : "Fish Visual");
        if (parent != null) root.transform.SetParent(parent, false);
        if (item == null) return root;
        GameObject model = HeldItemVisuals.Create(item, root.transform, "Model");

        // Measure the posed geometry (baked), then lay the body (longest axis) along +Z and the fish's height
        // (middle axis) up, so deep-bodied fish such as tangs do not stand on their nose. Then size and centre it.
        Bounds bounds = Measure(model, root.transform);
        // Procedural junk is already built lying along +Z with its top up.
        if (!JunkModels.Has(item)) model.transform.localRotation = AlignBody(bounds.size) * model.transform.localRotation;
        bounds = Measure(model, root.transform);
        float longest = Mathf.Max(0.01f, Mathf.Max(bounds.size.z, Mathf.Max(bounds.size.x, bounds.size.y)));
        model.transform.localScale *= length / longest;
        bounds = Measure(model, root.transform);
        model.transform.localPosition -= bounds.center;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (renderer is SkinnedMeshRenderer skin)
            {
                // Culling box around the whole fish, in the renderer's own units (the copied one can be off and hide the fish).
                skin.updateWhenOffscreen = false;
                // localBounds live in the root bone's space.
                Transform space = skin.rootBone != null ? skin.rootBone : skin.transform;
                float unit = Mathf.Max(0.0001f, space.lossyScale.x / Mathf.Max(0.0001f, root.transform.lossyScale.x));
                skin.localBounds = new Bounds(space.InverseTransformPoint(root.transform.position), Vector3.one * (length * 1.6f / unit));
            }
        }
        if (animate && item.worldPrefab != null && item.worldPrefab.TryGetComponent(out Animator source) && source.runtimeAnimatorController != null)
        {
            Animator animator = model.AddComponent<Animator>();
            animator.avatar = source.avatar;
            animator.runtimeAnimatorController = source.runtimeAnimatorController;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            if (fast)
            {
                int fastSwim = Animator.StringToHash($"{animator.GetLayerName(0)}.fastswim");
                if (animator.HasState(0, fastSwim)) animator.Play(fastSwim, 0, Random.value);
            }
            else animator.Play(0, 0, Random.value);
        }
        return root;
    }

    static Shader submergedShader;
    static readonly System.Collections.Generic.Dictionary<Material, Material> submergedMaterials = new();

    /// <summary>
    /// Shows the fish as seen through the water: see-through, tinted toward the water and flattened. The caller keeps
    /// it right at the surface; the water is drawn first, so the fish is not hidden by the opaque-looking sea.
    /// </summary>
    public static void Submerge(GameObject visual, float squash = 0.45f)
    {
        if (visual == null) return;
        if (submergedShader == null) submergedShader = Resources.Load<Shader>("Shaders/SubmergedFish");
        if (submergedShader == null || !submergedShader.isSupported) return;
        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null) continue;
                if (!submergedMaterials.TryGetValue(source, out Material copy) || copy == null)
                {
                    copy = new Material(submergedShader) { name = source.name + " (Submerged)", hideFlags = HideFlags.DontSave };
                    Texture texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") :
                        source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                    if (texture != null) copy.SetTexture("_BaseMap", texture);
                    if (source.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", source.GetColor("_BaseColor"));
                    submergedMaterials[source] = copy;
                }
                materials[i] = copy;
            }
            renderer.sharedMaterials = materials;
        }
        // Flatten vertically so the back does not poke out of the water.
        Transform model = visual.transform.childCount > 0 ? visual.transform.GetChild(0) : null;
        if (model != null) visual.transform.localScale = new Vector3(1f, squash, 1f);
    }

    /// <summary>Visible length for a fish of this size: real proportions, but never too small to read from the camera.</summary>
    public static float DisplayLength(float sizeCm, float minimum = 0.3f, float maximum = 1.6f) =>
        Mathf.Clamp(sizeCm / 100f, minimum, maximum);

    public static float AverageSizeCm(FishDefinitionSO fish) =>
        fish != null ? (fish.minimumSizeCm + fish.maximumSizeCm) * 0.5f : 30f;

    // The pack models stand upright (Y up): keep that, and turn the longer horizontal axis to Z.
    static Quaternion AlignBody(Vector3 size) => size.x > size.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;

    // Bounds of the rest-pose geometry. Skinned localBounds are relative to the root bone and can be far off, so the
    // mesh itself is measured.
    static Bounds Measure(GameObject model, Transform space)
    {
        bool found = false;
        var bounds = new Bounds();
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled) continue;
            Vector3[] vertices = null;
            Matrix4x4 matrix = space.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;
            // Skinned meshes: the bind-pose mesh sits in the renderer's own space (the rest shape of the fish).
            if (mesh.isReadable) vertices = mesh.vertices;
            else
            {
                Bounds local = mesh.bounds;
                vertices = new Vector3[8];
                for (int i = 0; i < 8; i++)
                    vertices[i] = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            }
            if (vertices == null) continue;
            int step = Mathf.Max(1, vertices.Length / 600);
            for (int i = 0; i < vertices.Length; i += step)
            {
                Vector3 point = matrix.MultiplyPoint3x4(vertices[i]);
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                else bounds.Encapsulate(point);
            }
        }
        return found ? bounds : new Bounds(Vector3.zero, Vector3.one * 0.3f);
    }
}

/// <summary>A fish that lost interest: swims away, sinks out of sight and removes itself.</summary>
public sealed class FishSwimAway : MonoBehaviour
{
    Vector3 direction;
    float elapsed;
    const float Duration = 1.8f;

    public static void Begin(GameObject fish, Vector3 awayFrom)
    {
        if (fish == null) return;
        fish.transform.SetParent(null, true);
        var mover = fish.AddComponent<FishSwimAway>();
        Vector3 away = fish.transform.position - awayFrom;
        away.y = 0f;
        mover.direction = away.sqrMagnitude > 0.01f ? away.normalized : -fish.transform.forward;
    }

    void Update()
    {
        elapsed += Time.deltaTime;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction, Vector3.up), Time.deltaTime * 6f);
        transform.position += transform.forward * (2.4f * Time.deltaTime) + Vector3.down * (elapsed > Duration * 0.5f ? 0.6f * Time.deltaTime : 0f);
        if (elapsed >= Duration) Destroy(gameObject);
    }
}
