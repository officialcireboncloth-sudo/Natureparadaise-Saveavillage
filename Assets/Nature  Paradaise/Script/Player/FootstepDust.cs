using UnityEngine;

/// <summary>
/// A light puff where each foot lands on bare ground: dirt paths, farm soil, beach sand and snow. Walking raises a few
/// faint motes, running kicks a little grit back. Grass, rock, water (wading has its own splash) and interiors stay clean.
/// Shares the farm effect emitters, so it stays inside the same mobile particle budget.
/// </summary>
[DisallowMultipleComponent]
public sealed class FootstepDust : MonoBehaviour
{
    public enum Ground { None, Dirt, Soil, Sand, Snow }

    public Ground LastGround { get; private set; }
    public int Steps { get; private set; }

    const float WalkStep = .5f, RunStep = .8f;

    PlayerController movement;
    Transform leftFoot, rightFoot;
    bool leftNext;
    float travelled;
    Vector3 lastPos;

    void Awake()
    {
        movement = GetComponent<PlayerController>();
        lastPos = transform.position;
    }

    void LateUpdate()
    {
        Vector3 pos = transform.position;
        Vector3 delta = pos - lastPos; delta.y = 0f;
        lastPos = pos;
        float moved = delta.magnitude;
        bool walking = movement != null && movement.IsGrounded && !movement.IsRiding && moved > .0005f && moved < 1f;
        if (!walking) { travelled = 0f; return; }
        travelled += moved;
        bool running = movement.CurrentMode == PlayerController.MovementMode.Run || movement.CurrentMode == PlayerController.MovementMode.Sprint;
        float step = running ? RunStep : WalkStep;
        if (travelled < step) return;
        travelled %= step;
        Step(delta / moved, running, movement.CurrentMode == PlayerController.MovementMode.Sprint);
    }

    void Step(Vector3 heading, bool running, bool sprint)
    {
        var transition = SceneTransitionManager.Instance;
        if (transition != null && transition.IsInsideInterior) { LastGround = Ground.None; return; }
        ResolveFeet();
        bool left = leftNext;
        leftNext = !leftNext;
        Transform foot = left ? leftFoot : rightFoot;
        Vector3 at = foot != null ? foot.position : transform.position;
        Ground ground = GroundAt(at, out Vector3 point);
        LastGround = ground;
        if (ground == Ground.None) return;
        Color dust, grit;
        switch (ground)
        {
            case Ground.Sand: dust = new Color(.86f, .78f, .62f, .32f); grit = new Color(.82f, .72f, .54f); break;
            case Ground.Snow: dust = new Color(.93f, .96f, 1f, .5f); grit = new Color(.96f, .98f, 1f); break;
            case Ground.Soil: dust = new Color(.5f, .38f, .25f, .26f); grit = new Color(.36f, .24f, .13f); break;
            default: dust = new Color(.6f, .48f, .33f, .26f); grit = new Color(.45f, .33f, .2f); break;
        }
        // Walking is barely there; sprinting is the clearest puff.
        if (!running) dust.a *= .7f;
        else if (sprint) dust.a *= 1.25f;
        FarmActionEffects.Footstep(point, heading, dust, grit, running);
        Steps++;
    }

    void ResolveFeet()
    {
        if (leftFoot != null && rightFoot != null) return;
        Animator animator = movement != null ? movement.CharacterAnimator : GetComponentInChildren<Animator>();
        if (animator == null || !animator.isHuman) return;
        leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
    }

    /// <summary>Bare ground under a foot: farm soil, or terrain painted with dirt/path, sand or snow layers.</summary>
    public static Ground GroundAt(Vector3 position, out Vector3 point)
    {
        point = position;
        if (!Physics.Raycast(position + Vector3.up * .5f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return Ground.None;
        point = hit.point;
        if (FishingWaterSurface.TrySample(hit.point, out float water, out _) && water > hit.point.y + .03f) return Ground.None;
        if (hit.collider.GetComponentInParent<FieldArea>() != null) return Ground.Soil;
        if (!(hit.collider is TerrainCollider)) return Ground.None;
        Terrain terrain = hit.collider.GetComponent<Terrain>();
        if (terrain == null || terrain.terrainData == null) return Ground.None;
        bool winter = SeasonVisualController.CurrentSeason == CropSeason.Winter &&
            SeasonVisualController.CurrentProfile != null && SeasonVisualController.CurrentProfile.snowAmount >= .5f;
        if (winter) return Ground.Snow;
        Weights(terrain, hit.point, out float dirt, out float sand, out float snow);
        if (snow > .45f) return Ground.Snow;
        if (sand > .45f) return Ground.Sand;
        return dirt > .5f ? Ground.Dirt : Ground.None;
    }

    static void Weights(Terrain terrain, Vector3 point, out float dirt, out float sand, out float snow)
    {
        dirt = sand = snow = 0f;
        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null || layers.Length == 0 || data.alphamapLayers == 0) return;
        Vector3 local = point - terrain.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
        for (int i = 0; i < layers.Length && i < weights.GetLength(2); i++)
        {
            if (layers[i] == null) continue;
            string name = layers[i].name.ToLowerInvariant();
            float w = weights[0, 0, i];
            if (name.Contains("snow") || name.Contains("salju")) snow += w;
            else if (name.Contains("sand") || name.Contains("pasir") || name.Contains("beach") || name.Contains("pantai") || name.Contains("shell")) sand += w;
            else if (name.Contains("dirt") || name.Contains("earth") || name.Contains("path") || name.Contains("tanah") || name.Contains("jalan") || name.Contains("pavement")) dirt += w;
        }
    }
}
