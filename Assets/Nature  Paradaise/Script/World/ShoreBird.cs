using UnityEngine;

/// <summary>
/// A bird or a turtle at the water: stands, pecks, wades a few steps. A bird flies to another of its places when somebody comes near.
/// The parts move by themselves, no animation clips. It costs nothing while the camera does not see it.
/// </summary>
public sealed class ShoreBird : MonoBehaviour
{
    public Transform neck, legLeft, legRight, wingLeft, wingRight;
    public Renderer body;
    [Tooltip("Metres it walks round its place, and how fast.")] public float reach = 2f, speed = .35f;
    [Tooltip("Degrees the neck goes down to peck.")] public float peck = 75f;
    [Tooltip("Degrees the legs or flippers swing.")] public float swing = 24f;
    [Tooltip("Height of the water, and how deep it wades.")] public float water, wade = .26f;
    [Tooltip("Never on dry land above this height over the water.")] public float highest = 1.2f;
    [Tooltip("Places to fly to; none: it stays.")] public Vector3[] perches = { };
    [Tooltip("How near somebody may come.")] public float shy = 3.4f;

    static Transform somebody; static float asked;
    Vector3 home, target, from; float wait, time, flight = -1f, long_; int perch; bool walking, pecking;

    void Start() { home = transform.position; wait = Random.Range(.5f, 5f); time = Random.value * 9f; Wings(false); }

    void Wings(bool open) { if (wingLeft != null) wingLeft.gameObject.SetActive(open); if (wingRight != null) wingRight.gameObject.SetActive(open); }

    float Ground(Vector3 p) { var land = Terrain.activeTerrain; return land == null ? home.y : land.SampleHeight(p) + land.transform.position.y; }
    bool Fits(Vector3 p) { float y = Ground(p); return y > water - wade && y < water + highest; }

    void Update()
    {
        if (flight >= 0f) { Fly(); return; }
        if (body != null && !body.isVisible) return;
        time += Time.deltaTime; wait -= Time.deltaTime;
        if (somebody == null && Time.unscaledTime > asked) { asked = Time.unscaledTime + 1f; var p = FindAnyObjectByType<PlayerController>(); if (p != null) somebody = p.transform; }
        if (perches.Length > 1 && somebody != null && (somebody.position - transform.position).sqrMagnitude < shy * shy) { Away(); return; }
        float bend = 0f;
        if (walking)
        {
            Vector3 way = target - transform.position; way.y = 0f; float left = way.magnitude;
            if (left < .08f || wait < 0f) Rest();
            else
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 90f * Time.deltaTime);
                Vector3 to = transform.position + transform.forward * Mathf.Min(left, speed * Mathf.Clamp01(Vector3.Dot(transform.forward, way / left)) * Time.deltaTime);
                if (!Fits(to)) Rest(); else { to.y = Ground(to); transform.position = to; }
                float step = Mathf.Sin(time * speed * 14f) * swing; if (legLeft != null) legLeft.localRotation = Quaternion.Euler(step, 0f, 0f); if (legRight != null) legRight.localRotation = Quaternion.Euler(-step, 0f, 0f); bend = 5f * Mathf.Sin(time * speed * 14f);
            }
        }
        else
        {
            if (pecking) { float t = Mathf.Repeat(time * .8f, 1f); bend = peck * (t < .12f ? t / .12f : t < .3f ? 1f : Mathf.Clamp01(1f - (t - .3f) / .3f)); } else bend = 3f * Mathf.Sin(time * .9f);
            if (wait < 0f)
            {
                if (reach > .1f && Random.value < .5f) { Vector2 q = Random.insideUnitCircle * reach; target = home + new Vector3(q.x, 0f, q.y); if (Fits(target)) { walking = true; pecking = false; wait = reach / Mathf.Max(.05f, speed) + 3f; } else wait = .5f; }
                else { pecking = !pecking && Random.value < .7f; wait = pecking ? Random.Range(1.2f, 3.8f) : Random.Range(2f, 7f); }
            }
        }
        if (neck != null) neck.localRotation = Quaternion.Slerp(neck.localRotation, Quaternion.Euler(bend, 0f, 0f), 12f * Time.deltaTime);
    }

    void Rest() { walking = false; wait = Random.Range(2f, 6f); if (legLeft != null) legLeft.localRotation = Quaternion.identity; if (legRight != null) legRight.localRotation = Quaternion.identity; }

    void Away()
    {
        int best = -1; float far = 0f; for (int i = 0; i < perches.Length; i++) { float d = (perches[i] - somebody.position).magnitude + Random.value * 6f; if (i != perch && d > shy * 2f && (best < 0 || d < far)) { best = i; far = d; } } // the nearest that is far enough
        if (best < 0) return; perch = best; from = transform.position; target = perches[best]; long_ = Mathf.Max(1.6f, (target - from).magnitude / 5.5f); flight = 0f; walking = pecking = false; Wings(true);
        foreach (var leg in new[] { legLeft, legRight }) if (leg != null) leg.localRotation = Quaternion.Euler(80f, 0f, 0f);
    }

    void Fly()
    {
        flight += Time.deltaTime / long_; float t = Mathf.Clamp01(flight), e = t * t * (3f - 2f * t); Vector3 at = Vector3.Lerp(from, target, e); at.y += Mathf.Sin(t * Mathf.PI) * Mathf.Clamp((target - from).magnitude * .22f, 1.5f, 4.5f); transform.position = at;
        Vector3 way = target - from; way.y = 0f; if (way.sqrMagnitude > .01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 360f * Time.deltaTime);
        float flap = Mathf.Sin(Time.time * 11f) * 38f; if (wingLeft != null) wingLeft.localRotation = Quaternion.Euler(0f, 0f, -flap); if (wingRight != null) wingRight.localRotation = Quaternion.Euler(0f, 0f, flap); if (neck != null) neck.localRotation = Quaternion.Euler(18f, 0f, 0f);
        if (t < 1f) return; flight = -1f; home = target; Wings(false); Rest();
    }
}
