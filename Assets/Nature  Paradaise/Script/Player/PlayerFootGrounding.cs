using UnityEngine;

/// <summary>
/// Keeps the player's soles on the ground: after the animation pose each frame, the lowest foot is compared with
/// the ground under the player and the character model is nudged down/up by that gap (capsule skin width, clip
/// root height, slopes). A soft contact shadow under the feet gives the eye the "standing on it" cue that the
/// long sun shadow alone does not. Added to the player at runtime; the capsule and gameplay are not touched.
/// </summary>
[DefaultExecutionOrder(1000)]
public sealed class PlayerFootGrounding : MonoBehaviour
{
    const float MaxDown = .3f, MaxUp = .08f, SoleThickness = .02f;

    PlayerController player;
    CharacterController capsule;
    Animator animator;
    Transform model, leftFoot, rightFoot, leftToes, rightToes;
    SkinnedMeshRenderer body;
    Vector3 modelRest;
    float offset;
    Transform shadow;
    Material shadowMaterial;
    Mesh shadowMesh;
    readonly RaycastHit[] hits = new RaycastHit[8];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Attach()
    {
        foreach (var p in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            if (p.GetComponent<PlayerFootGrounding>() == null) p.gameObject.AddComponent<PlayerFootGrounding>();
    }

    void Start()
    {
        player = GetComponent<PlayerController>();
        capsule = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        // The body mesh (largest skinned renderer) tells where the soles are when the rig has no humanoid avatar.
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
            if (body == null || r.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude) body = r;
        if (animator != null && animator.isHuman)
        {
            leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            rightToes = animator.GetBoneTransform(HumanBodyBones.RightToes);
        }
        Transform source = animator != null && animator.transform != transform ? animator.transform : body != null ? body.transform : null;
        // Move the topmost child that holds the model, never the root (it carries the capsule).
        while (source != null && source.parent != null && source.parent != transform) source = source.parent;
        if (source == null || source == transform) { enabled = false; return; }
        model = source;
        modelRest = model.localPosition;
        BuildShadow();
    }

    void OnDisable()
    {
        if (model != null) model.localPosition = modelRest;
        if (shadow != null) shadow.gameObject.SetActive(false);
    }

    void OnEnable() { if (shadow != null) shadow.gameObject.SetActive(true); }

    void OnDestroy()
    {
        if (shadow != null) Destroy(shadow.gameObject);
        if (shadowMesh != null) Destroy(shadowMesh);
        if (shadowMaterial != null) { Destroy(shadowMaterial.mainTexture); Destroy(shadowMaterial); }
    }

    void LateUpdate()
    {
        // Remove last frame's nudge before measuring, so the measurement is of the raw animated pose.
        bool onGround = capsule != null && capsule.enabled && capsule.isGrounded && !player.IsRiding;
        bool hasGround = TryGround(out Vector3 ground, out Vector3 normal);
        float target = 0f;
        if (onGround && hasGround && (leftFoot != null && rightFoot != null || body != null))
        {
            float sole = leftFoot != null && rightFoot != null
                ? Mathf.Min(Lowest(leftFoot, leftToes), Lowest(rightFoot, rightToes)) - SoleThickness
                : body.bounds.min.y;
            float rawSole = sole - offset;
            target = Mathf.Clamp(ground.y - rawSole, -MaxDown, MaxUp);
        }
        offset = Mathf.MoveTowards(offset, target, Time.deltaTime * (onGround ? .6f : 1.5f));
        model.localPosition = modelRest + ModelUp(offset);
        UpdateShadow(hasGround && onGround, ground, normal);
    }

    Vector3 ModelUp(float worldMetres)
    {
        Transform parent = model.parent;
        float scale = parent != null ? Mathf.Max(.0001f, Mathf.Abs(parent.lossyScale.y)) : 1f;
        Vector3 up = parent != null ? parent.InverseTransformDirection(Vector3.up) : Vector3.up;
        return up * (worldMetres / scale);
    }

    static float Lowest(Transform foot, Transform toes) => toes != null ? Mathf.Min(foot.position.y, toes.position.y) : foot.position.y;

    bool TryGround(out Vector3 point, out Vector3 normal)
    {
        point = transform.position; normal = Vector3.up;
        int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * .6f, Vector3.down, hits, 1.6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform) || hits[i].point.y <= best) continue;
            best = hits[i].point.y; point = hits[i].point; normal = hits[i].normal;
        }
        return best > float.NegativeInfinity;
    }

    void BuildShadow()
    {
        // Same transparent URP Unlit recipe as the terrain cloud shadows (DayNightCycle), which is known to render here.
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        if (shader == null) return;
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "PlayerContactShadow" };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - size * .5f + .5f, y - size * .5f + .5f).magnitude / (size * .5f);
                float a = Mathf.Clamp01(1f - d);
                texture.SetPixel(x, y, new Color(0f, 0f, 0f, .55f * a * a * (3f - 2f * a)));
            }
        texture.Apply();
        shadowMaterial = new Material(shader) { name = "PlayerContactShadow", mainTexture = texture, renderQueue = 2995 };
        shadowMaterial.SetOverrideTag("RenderType", "Transparent");
        if (shadowMaterial.HasProperty("_BaseMap")) shadowMaterial.SetTexture("_BaseMap", texture);
        if (shadowMaterial.HasProperty("_BaseColor")) shadowMaterial.SetColor("_BaseColor", Color.white);
        if (shadowMaterial.HasProperty("_Surface"))
        {
            shadowMaterial.SetFloat("_Surface", 1f);
            shadowMaterial.SetFloat("_Blend", 0f);
            shadowMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            shadowMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            shadowMaterial.SetFloat("_ZWrite", 0f);
            shadowMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        // Own flat mesh with white vertex colours: Sprites/Default multiplies by vertex colour, which Unity's
        // built-in Quad lacks (it then renders fully transparent).
        var quad = new GameObject("Player Contact Shadow", typeof(MeshFilter), typeof(MeshRenderer));
        shadowMesh = new Mesh { name = "PlayerContactShadow" };
        shadowMesh.SetVertices(new[] { new Vector3(-.5f, 0f, -.5f), new Vector3(-.5f, 0f, .5f), new Vector3(.5f, 0f, .5f), new Vector3(.5f, 0f, -.5f) });
        shadowMesh.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
        shadowMesh.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
        shadowMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        shadowMesh.RecalculateNormals(); shadowMesh.RecalculateBounds();
        quad.GetComponent<MeshFilter>().sharedMesh = shadowMesh;
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = shadowMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        shadow = quad.transform;
        shadow.localScale = new Vector3(.85f, 1f, .85f);
    }

    void UpdateShadow(bool visible, Vector3 ground, Vector3 normal)
    {
        if (shadow == null) return;
        if (shadow.gameObject.activeSelf != visible) shadow.gameObject.SetActive(visible);
        if (!visible) return;
        Vector3 feet = leftFoot != null && rightFoot != null ? (leftFoot.position + rightFoot.position) * .5f : transform.position;
        shadow.SetPositionAndRotation(new Vector3(feet.x, ground.y, feet.z) + normal * .015f,
            Quaternion.FromToRotation(Vector3.up, normal));
    }
}
