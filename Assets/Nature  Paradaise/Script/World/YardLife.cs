using UnityEngine;

/// <summary>
/// An animal or a villager that potters about near its place: rests, eats, walks a little and turns round.
/// It costs nothing while the camera does not see it.
/// </summary>
public sealed class YardLife : MonoBehaviour
{
    public float reach = 3f, speed = .6f;
    public string[] rests = { "Diam" };
    public string walk = "Jalan";
    [Tooltip("Height that stays the same (a stone floor, water). Below -100: follow the ground.")]
    public float level = -999f;

    Animator animator;
    Renderer seen;
    Vector3 home, target;
    float wait;
    bool walking;

    void Start()
    {
        animator = GetComponentInChildren<Animator>();
        seen = GetComponentInChildren<SkinnedMeshRenderer>();
        home = transform.position;
        wait = Random.Range(0f, 5f);
        if (animator != null && rests.Length > 0) animator.Play(rests[Random.Range(0, rests.Length)], 0, Random.value);
    }

    void Update()
    {
        if (seen != null && !seen.isVisible) return;
        if (walking)
        {
            Vector3 way = target - transform.position; way.y = 0f;
            float left = way.magnitude;
            if (left < .12f) { Rest(); return; }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 160f * Time.deltaTime);
            float ahead = Mathf.Clamp01(Vector3.Dot(transform.forward, way / left));
            Vector3 to = transform.position + transform.forward * Mathf.Min(left, speed * ahead * Time.deltaTime);
            if (level > -100f) to.y = level;
            else if (Terrain.activeTerrain != null) to.y = Terrain.activeTerrain.SampleHeight(to) + Terrain.activeTerrain.transform.position.y;
            transform.position = to;
            wait -= Time.deltaTime;
            if (wait < 0f) Rest(); // it cannot get there: never mind
            return;
        }
        wait -= Time.deltaTime;
        if (wait > 0f || reach < .1f) return;
        if (Random.value < .45f) { Rest(); return; }
        Vector2 spot = Random.insideUnitCircle * reach;
        target = home + new Vector3(spot.x, 0f, spot.y);
        walking = true; wait = 12f;
        if (animator != null) animator.CrossFadeInFixedTime(walk, .2f);
    }

    void Rest()
    {
        walking = false; wait = Random.Range(3f, 9f);
        if (animator != null && rests.Length > 0) animator.CrossFadeInFixedTime(rests[Random.Range(0, rests.Length)], .25f);
    }
}
