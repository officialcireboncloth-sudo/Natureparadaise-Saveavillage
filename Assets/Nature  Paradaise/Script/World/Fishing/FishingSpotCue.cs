using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Read the water from shore, then outline the exact casting zone when the rod is aimed at it.</summary>
internal sealed class FishingSpotCue
{
    internal static readonly Color MarkerColor = new(.35f, .89f, .79f, 1f);
    static readonly Color Foam = new(.72f, .98f, .90f, 1f);
    static readonly Color ReadyColor = new(.77f, .88f, .64f, .9f);
    static readonly Vector3[] Circle = BuildCircle();
    static Material rippleMaterial;

    readonly Transform root;
    readonly RectTransform badge;
    readonly MainMenuRoundedImage badgeFace;
    readonly LineRenderer outer, inner, target;

    internal FishingSpotCue(Transform spot)
    {
        root = new GameObject("Fishing Spot Cue").transform;
        root.SetParent(spot, false);

        var material = GetMaterial();
        if (material != null)
        {
            outer = MakeRing("Outer Ripple", material, .072f);
            inner = MakeRing("Inner Ripple", material, .064f);
            target = MakeRing("Cast Target Ring", material, .068f);
            target.startColor = target.endColor = ReadyColor;
        }

        badge = GameplayHUDStyle.Rect("Fishing Hook Badge", root, Vector2.zero, Vector2.zero);
        badge.sizeDelta = new Vector2(46f, 46f);
        var canvas = badge.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var tile = GameplayHUDStyle.Rect("Face", badge, Vector2.zero, Vector2.one);
        badgeFace = GameplayHUDStyle.Surface(tile, GameplayHUDStyle.Card, 13f);
        badgeFace.borderWidth = 2f;
        badgeFace.borderColor = GameplayHUDStyle.Muted;
        GameplayHUDStyle.Icon(tile, MainMenuIcon.Kind.FishingHook, new Color(.96f, 1f, .95f), new(.15f, .13f), new(.85f, .87f));
    }

    internal void Refresh(Camera camera, Vector3 center, float radius, bool ready, bool showBadge)
    {
        root.gameObject.SetActive(true);
        root.SetPositionAndRotation(center + Vector3.up * .07f, Quaternion.identity);
        Vector3 parentScale = root.parent.lossyScale;
        root.localScale = new Vector3(Reciprocal(parentScale.x), Reciprocal(parentScale.y), Reciprocal(parentScale.z));

        float phase = Mathf.Repeat(Time.time * .67f + center.x * .071f + center.z * .093f, 1f);
        if (target != null)
        {
            UpdateRipple(outer, radius, phase);
            UpdateRipple(inner, radius, Mathf.Repeat(phase + .5f, 1f));
            target.enabled = ready;
            target.transform.localScale = Vector3.one * radius;
        }

        badge.gameObject.SetActive(showBadge);
        if (!showBadge) return;
        Vector3 badgePosition = center + Vector3.up * (1.03f + .07f * Mathf.Sin(phase * Mathf.PI * 2f));
        badge.SetPositionAndRotation(badgePosition, camera.transform.rotation);
        float viewHeight = camera.orthographic ? 2f * camera.orthographicSize :
            2f * Mathf.Max(.2f, Vector3.Dot(badgePosition - camera.transform.position, camera.transform.forward)) *
            Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        badge.localScale = Vector3.one * viewHeight * .00092f;
        Color border = ready ? ReadyColor : GameplayHUDStyle.Muted;
        if (badgeFace.borderColor != border)
        {
            badgeFace.borderColor = border;
            badgeFace.SetVerticesDirty();
        }
    }

    internal void Hide()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    LineRenderer MakeRing(string name, Material material, float width)
    {
        var ring = new GameObject(name).AddComponent<LineRenderer>();
        ring.transform.SetParent(root, false);
        ring.sharedMaterial = material;
        ring.shadowCastingMode = ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = width;
        ring.positionCount = Circle.Length;
        ring.SetPositions(Circle);
        return ring;
    }

    static void UpdateRipple(LineRenderer ripple, float radius, float phase)
    {
        ripple.transform.localScale = Vector3.one * (radius * Mathf.Lerp(.29f, 1.13f, phase));
        Color tint = Foam;
        tint.a = Mathf.Sin(phase * Mathf.PI) * .73f;
        ripple.startColor = ripple.endColor = tint;
    }

    static Vector3[] BuildCircle()
    {
        var circle = new Vector3[40];
        for (int i = 0; i < circle.Length; i++)
        {
            float angle = i * Mathf.PI * 2f / circle.Length;
            circle[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
        return circle;
    }

    static float Reciprocal(float axis) => 1f / Mathf.Max(.001f, Mathf.Abs(axis));

    static Material GetMaterial()
    {
        if (rippleMaterial != null) return rippleMaterial;
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            rippleMaterial = new Material(shader)
            {
                name = "Fishing Spot Surface",
                hideFlags = HideFlags.HideAndDontSave,
                renderQueue = (int)RenderQueue.Transparent + 10
            };
        }
        return rippleMaterial;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetMaterial()
    {
        if (rippleMaterial != null) Object.Destroy(rippleMaterial);
        rippleMaterial = null;
    }
}
