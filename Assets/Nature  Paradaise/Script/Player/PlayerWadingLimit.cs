using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class PlayerWadingLimit : MonoBehaviour
{
    internal const int WaterLayerMask = 1 << 4;
    const float SampleSpacing = .20f;
    const float GroundSearchBelowWater = 30f;

    [SerializeField] MeshCollider[] waterSurfaces = Array.Empty<MeshCollider>();
    // How deep the player may wade, as a fraction of the standing height: the neck of the character is at 1.16 of 1.5 m.
    // Not serialized, so an older value stored in the scene cannot win.
    const float NeckHeight = .77f;

    readonly RaycastHit[] groundHits = new RaycastHit[24];
    CharacterController controller;
    float nextWaterCheck;
    float lastRipple;
    Vector3 lastCheckPosition;

    float MaximumDepth => NeckHeight * controller.height * Mathf.Abs(transform.lossyScale.y);

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        // The water surface is a depth reference, never a floor for the player capsule.
        controller.excludeLayers |= WaterLayerMask;
    }

    // Rings and small splashes around the legs while the player stands or walks in water.
    void LateUpdate()
    {
        if (waterSurfaces.Length == 0 || Time.time < nextWaterCheck || InInterior()) return;
        nextWaterCheck = Time.time + .1f;

        Vector3 position = transform.position;
        float elapsed = Time.time - lastRipple;
        float speed = new Vector2(position.x - lastCheckPosition.x, position.z - lastCheckPosition.z).magnitude / .1f;
        lastCheckPosition = position;
        float footY = controller.bounds.min.y;
        if (!TryGetWaterHeight(position, out float waterY)) return;
        float depth = waterY - footY;
        if (depth < .04f || depth > MaximumDepth + .4f) return;

        bool moving = speed > .5f;
        if (elapsed < (moving ? .3f : 1.4f)) return;
        lastRipple = Time.time;
        Vector3 surface = new(position.x, waterY + .01f, position.z);
        WaterRipples.Emit(surface, moving ? Mathf.Clamp01(.6f + speed * .1f) : .45f);
        if (moving) FarmActionEffects.Burst(FarmEffect.Wade, surface, Vector3.zero, Mathf.Clamp(depth * .4f, .12f, .3f), 1, false);
    }

    // ---- River current: pushes downstream and makes wading slower, stronger the deeper you stand and the faster the water ----
    Vector3 currentPush, currentTarget;
    float waterDrag = 1f, dragTarget = 1f, nextCurrentCheck;
    /// <summary>Walking speed factor while wading (1 on land, down to ~0.45 neck-deep in rapids).</summary>
    internal float WaterDrag => waterDrag;
    /// <summary>Current pushing the player right now (m/s on XZ).</summary>
    internal Vector3 CurrentPush => currentPush;

    void UpdateCurrent()
    {
        if (Time.time >= nextCurrentCheck)
        {
            nextCurrentCheck = Time.time + .1f;
            currentTarget = Vector3.zero;
            dragTarget = 1f;
            if (!InInterior() && controller.enabled)
            {
                float footY = controller.bounds.min.y;
                bool river = FishingWaterSurface.TrySampleCurrent(transform.position, out Vector3 flow, out float surfaceY);
                float depth = surfaceY - footY;
                if (depth > .08f && depth < MaximumDepth + .4f)
                {
                    float deep = Mathf.Clamp01(depth / Mathf.Max(.1f, MaximumDepth));
                    float strength = river ? Mathf.Clamp01(flow.magnitude / 4f) : 0f;
                    dragTarget = Mathf.Lerp(1f, .62f, deep) * Mathf.Lerp(1f, .72f, strength * deep);
                    if (river) currentTarget = flow * (.32f * Mathf.Lerp(.25f, 1f, deep));
                }
            }
        }
        float blend = 1f - Mathf.Exp(-4f * Time.deltaTime);
        currentPush = Vector3.Lerp(currentPush, currentTarget, blend);
        waterDrag = Mathf.Lerp(waterDrag, dragTarget, blend);
    }

    internal CollisionFlags MoveCharacter(Vector3 displacement)
    {
        UpdateCurrent();
        displacement += currentPush * Time.deltaTime;
        Vector3 start = transform.position;
        displacement = LimitTravel(start, displacement, controller.stepOffset, transform);
        CollisionFlags result = controller.Move(displacement);

        // A wall can deflect the capsule away from the path that was checked before Move.
        if ((result & CollisionFlags.Sides) != 0)
        {
            Vector3 actual = transform.position - start;
            Vector2 deflection = new(actual.x - displacement.x, actual.z - displacement.z);
            if (deflection.sqrMagnitude > .000001f)
            {
                Vector3 safe = LimitTravel(start, actual, controller.stepOffset, transform);
                if (safe.x != actual.x || safe.z != actual.z) transform.position = start;
            }
        }

        return result;
    }

    /// <param name="deepest">Another limit than the player's own, for a mount; 0 = the player's.</param>
    internal Vector3 LimitTravel(Vector3 start, Vector3 displacement, float stepHeight, Transform mover, float deepest = 0f)
    {
        if (waterSurfaces.Length == 0 || InInterior()) return displacement;
        Vector3 horizontal = new(displacement.x, 0f, displacement.z);
        if (horizontal.sqrMagnitude < .000001f) return displacement;

        float maximumDepth = deepest > 0f ? deepest : MaximumDepth;
        float probeTop = start.y + stepHeight + .06f + Mathf.Max(0f, displacement.y);
        int samples = Mathf.CeilToInt(horizontal.magnitude / SampleSpacing);
        float safe = 0f;
        for (int i = 1; i <= samples; i++)
        {
            float next = (float)i / samples;
            float depth = DepthAt(start + horizontal * next, probeTop, mover);
            if (depth > maximumDepth && i == 1)
            {
                // Older saves can start in deep water. Permit movement out along the seabed.
                float startingDepth = DepthAt(start, probeTop, mover);
                if (!float.IsInfinity(startingDepth)) maximumDepth = Mathf.Max(maximumDepth, startingDepth);
                else if (!float.IsInfinity(depth)) maximumDepth = depth;
            }
            if (depth <= maximumDepth)
            {
                safe = next;
                continue;
            }

            for (int step = 0; step < 5; step++)
            {
                float midpoint = (safe + next) * .5f;
                if (DepthAt(start + horizontal * midpoint, probeTop, mover) <= maximumDepth) safe = midpoint;
                else next = midpoint;
            }
            return horizontal * safe + Vector3.up * displacement.y;
        }

        return displacement;
    }

    internal bool CanStandAt(Vector3 foot, float deepest = 0f) => WaterDepth(foot) <= (deepest > 0f ? deepest : MaximumDepth);

    /// <summary>How far a point is under water; 0 on land and indoors.</summary>
    internal float WaterDepth(Vector3 foot) => !InInterior() && TryGetWaterHeight(foot, out float waterY) ? Mathf.Max(0f, waterY - foot.y) : 0f;

    float DepthAt(Vector3 point, float probeTop, Transform mover)
    {
        if (!TryGetWaterHeight(point, out float waterY)) return 0f;

        point.y = probeTop;
        float distance = Mathf.Max(4f, probeTop - waterY + GroundSearchBelowWater);
        int mask = Physics.DefaultRaycastLayers & ~WaterLayerMask;
        int count = Physics.RaycastNonAlloc(point, Vector3.down, groundHits, distance, mask, QueryTriggerInteraction.Ignore);
        RaycastHit[] hits = groundHits;
        if (count == groundHits.Length)
        {
            hits = Physics.RaycastAll(point, Vector3.down, distance, mask, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        float groundY = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            if (hit.normal.y <= .15f || hit.collider is CharacterController || hit.transform.IsChildOf(mover)) continue;
            groundY = Mathf.Max(groundY, hit.point.y);
        }
        return Mathf.Max(0f, waterY - groundY);
    }

    bool TryGetWaterHeight(Vector3 point, out float waterY)
    {
        waterY = float.NegativeInfinity;
        foreach (MeshCollider surface in waterSurfaces)
        {
            if (surface == null || !surface.enabled || !surface.gameObject.activeInHierarchy) continue;
            Bounds bounds = surface.bounds;
            if (point.x < bounds.min.x || point.x > bounds.max.x || point.z < bounds.min.z || point.z > bounds.max.z)
                continue;

            Vector3 above = new(point.x, bounds.max.y + .1f, point.z);
            float castDistance = bounds.size.y + .2f;
            if (surface.Raycast(new Ray(above, Vector3.down), out RaycastHit hit, castDistance))
                waterY = Mathf.Max(waterY, hit.point.y);
            else
            {
                // Some imported sheets have their triangles wound downward.
                Vector3 below = new(point.x, bounds.min.y - .1f, point.z);
                if (surface.Raycast(new Ray(below, Vector3.up), out hit, castDistance))
                    waterY = Mathf.Max(waterY, hit.point.y);
            }
        }
        // Rivers, lakes, swamp and sea that are not in the list above.
        if (FishingWaterSurface.TrySample(point, out float anyWater, out _)) waterY = Mathf.Max(waterY, anyWater);
        return !float.IsNegativeInfinity(waterY);
    }

    // ---- Rescue: whoever still ends up under water (fell in, old save) comes back to the last dry ground ----
    Vector3 dryGround;
    bool hasDryGround;
    float underSince = -1f, nextDryCheck;

    void Update()
    {
        if (Time.time < nextDryCheck) return;
        nextDryCheck = Time.time + .15f;
        if (!controller.enabled || InInterior()) { underSince = -1f; return; }
        Vector3 at = transform.position;
        float depth = TryGetWaterHeight(at, out float waterY) ? waterY - at.y : 0f;
        if (depth < .12f)
        {
            underSince = -1f;
            if (controller.isGrounded && !Steep(at)) { dryGround = at; hasDryGround = true; }
            return;
        }
        if (depth < MaximumDepth + .2f) { underSince = -1f; return; }
        if (underSince < 0f) { underSince = Time.time; return; }
        if (Time.time - underSince < .5f || !hasDryGround) return;
        // After a journey the last dry ground is somewhere else entirely; then the player just walks out.
        if ((dryGround - at).sqrMagnitude > 900f) return;
        underSince = -1f;
        WaterRipples.Emit(new Vector3(at.x, waterY + .01f, at.z), 1f);
        controller.enabled = false;
        transform.position = dryGround + Vector3.up * .05f;
        controller.enabled = true;
        currentPush = currentTarget = Vector3.zero;
    }

    static bool Steep(Vector3 at) => Physics.Raycast(at + Vector3.up * .4f, Vector3.down, out RaycastHit hit, 1f, ~WaterLayerMask, QueryTriggerInteraction.Ignore) && hit.normal.y < .8f;

    static bool InInterior() => SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior;
}
