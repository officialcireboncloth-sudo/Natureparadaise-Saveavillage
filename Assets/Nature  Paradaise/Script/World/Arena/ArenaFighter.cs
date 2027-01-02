using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Somebody from the village who fights in the arena with bow and arrow. Between matches they stand at their place beside
/// the ring wall. The walk is their own animation; both arms are laid onto the bow by hand while it is drawn.
/// </summary>
[DefaultExecutionOrder(1200), DisallowMultipleComponent]
public sealed class ArenaFighter : MonoBehaviour
{
    public string who = "Warga";
    public Animator rig;
    const float Pace = 3f, WalkClip = 1.35f, DrawSeconds = .75f;

    ArenaUnit self, foe;
    ArenaMatch match;
    Vector3 home, last, aim;
    Quaternion homeTurn;
    GameObject bow;
    Transform arrow, nock;
    LineRenderer cord;
    Transform tipA, tipB;
    readonly Transform[] arms = new Transform[7];
    float nextShot, drawnSince = -1f, raised, stride, nextLook, strafe = 1f, nextStrafe, looseAt = -10f;
    bool walking, begun;

    void Start() => Settle();

    void Settle()
    {
        if (begun) return;
        begun = true;
        home = last = transform.position;
        homeTurn = transform.rotation;
        if (rig == null) rig = GetComponentInChildren<Animator>();
        if (rig == null || !rig.isHuman) return;
        rig.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        HumanBodyBones[] want = { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.Spine };
        for (int i = 0; i < want.Length; i++) arms[i] = rig.GetBoneTransform(want[i]);
        var entry = Resources.Load<PlayerToolVisualCatalog>(PlayerToolVisualCatalog.ResourcePath)?.Find(PlayerToolType.Bow);
        if (entry == null || entry.prefab == null || arms[2] == null) return;
        bow = Instantiate(entry.prefab, transform);
        foreach (var script in bow.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(script);
        foreach (var part in bow.GetComponentsInChildren<Collider>(true)) Destroy(part);
        bow.transform.localScale = Vector3.one * (entry.scale / Mathf.Max(.01f, transform.lossyScale.y));
        arrow = bow.transform.Find("Load"); nock = bow.transform.Find("Nock");
        var line = bow.transform.Find("String"); if (line != null) cord = line.GetComponent<LineRenderer>();
        tipA = bow.transform.Find("TipA"); tipB = bow.transform.Find("TipB");
        if (cord != null) { cord.useWorldSpace = true; cord.positionCount = 3; }
        if (arrow != null) arrow.gameObject.SetActive(false);
        bow.SetActive(false);
    }

    public Vector3 Home => home;
    public Transform Arrow => arrow;
    public ArenaUnit Foe => foe;

    /// <summary>Takes the place in the ring; null sends them back.</summary>
    public void Join(ArenaUnit unit, ArenaMatch match, Vector3 at, Quaternion turn)
    {
        Settle();
        self = unit; this.match = match; foe = null;
        transform.SetPositionAndRotation(at, turn);
        last = at;
        drawnSince = -1f;
        nextShot = Time.time + Random.Range(.9f, 1.8f);
        if (bow != null) bow.SetActive(true);
    }

    public void Leave()
    {
        self = null; foe = null; drawnSince = -1f;
        if (bow != null) bow.SetActive(false);
    }

    void Update()
    {
        float dt = Time.deltaTime, now = Time.time;
        if (dt <= 0f || !begun) return;
        if (self != null && match != null && match.Fighting && !self.Out) Fight(now, dt);
        else
        {
            drawnSince = -1f;
            // Out or over: walks back to its place.
            bool stay = self != null && !self.Out;
            Vector3 to = home - transform.position; to.y = 0f;
            if (!stay && to.magnitude > .15f) Go(to.normalized, 3f, dt, to.normalized);
            else if (!stay) transform.rotation = Quaternion.Slerp(transform.rotation, homeTurn, 1f - Mathf.Exp(-6f * dt));
        }
        Vector3 moved = transform.position - last; moved.y = 0f;
        last = transform.position;
        stride = Mathf.Lerp(stride, Mathf.Min(6f, moved.magnitude / dt), 1f - Mathf.Exp(-10f * dt));
        if (rig == null) return;
        bool walk = stride > .25f;
        if (walk != walking) { walking = walk; rig.CrossFadeInFixedTime(walk ? "Jalan" : "Diam", .15f); }
        rig.speed = walk ? Mathf.Clamp(stride / WalkClip, .7f, 2.2f) : 1f;
    }

    void Fight(float now, float dt)
    {
        if (now >= nextLook || foe == null || foe.Out) { nextLook = now + .7f; foe = match.Prey(self, foe, null); }
        if (foe == null) return;
        Vector3 to = foe.At - transform.position; to.y = 0f;
        float far = to.magnitude;
        Vector3 way = far > .01f ? to / far : transform.forward;
        if (now >= nextStrafe) { nextStrafe = now + Random.Range(1.2f, 2.6f); strafe = Random.value < .5f ? -1f : 1f; }
        // Keeps bow distance: back when somebody comes close, nearer when the shot is long, else round them.
        Vector3 go = Vector3.Cross(Vector3.up, way) * strafe * .7f;
        if (far < 4.6f) go -= way * 1.5f; else if (far > 8.5f) go += way * 1.2f;
        Vector3 middle = match.Middle - transform.position; middle.y = 0f;
        go += middle * (.16f * Mathf.InverseLerp(match.radius * .6f, match.radius, middle.magnitude));
        go += match.Apart(self);
        bool drawing = drawnSince >= 0f;
        Go(go.normalized, Pace * (drawing ? .45f : 1f), dt, way);
        aim = (foe.Centre - Shoulder).normalized;
        if (!drawing)
        {
            if (now >= nextShot && far < 13f && match.Open(Shoulder, foe.Centre)) { drawnSince = now; HuntSounds.Play(HuntSounds.Kind.Draw, transform.position, .16f); }
            return;
        }
        if (now - drawnSince < DrawSeconds) return;
        drawnSince = -1f; looseAt = now;
        nextShot = now + match.RestOf(self) * Random.Range(.8f, 1.25f);
        match.Loose(self, foe, Shoulder + aim * .5f);
    }

    Vector3 Shoulder => transform.position + Vector3.up * (self != null ? self.height * .74f : 1.1f);

    void Go(Vector3 way, float speed, float dt, Vector3 look)
    {
        way.y = 0f;
        Vector3 next = transform.position + way * (speed * dt);
        transform.position = match != null ? match.Inside(next, .35f) : next;
        if (look.sqrMagnitude > .001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-9f * dt));
    }

    // After the animation: the left hand holds the bow out, the right one draws the string to the cheek.
    void LateUpdate()
    {
        if (bow == null || !bow.activeSelf || arms[5] == null) return;
        bool drawing = drawnSince >= 0f, after = Time.time - looseAt < .35f;
        raised = Mathf.MoveTowards(raised, drawing || after ? 1f : 0f, Time.deltaTime / .2f);
        float draw = drawing ? Mathf.SmoothStep(0f, 1f, (Time.time - drawnSince) / DrawSeconds) : 0f, up = Mathf.SmoothStep(0f, 1f, raised);
        if (up > 0f && aim.sqrMagnitude > .5f)
        {
            if (arms[6] != null) arms[6].rotation = Quaternion.AngleAxis(38f * up, Vector3.up) * arms[6].rotation;
            float arm = (arms[1].position - arms[0].position).magnitude + (arms[2].position - arms[1].position).magnitude;
            Vector3 chest = (arms[0].position + arms[3].position) * .5f, grip = arms[0].position + aim * (arm * .96f);
            Vector3 cheek = chest + Vector3.up * .1f + aim * Mathf.Lerp(arm * .8f, .1f, draw) + transform.right * .06f;
            Reach(arms[0], arms[1], arms[2], grip, Vector3.down, up);
            Reach(arms[3], arms[4], arms[5], cheek, -aim + Vector3.up * .3f + transform.right * .4f, up);
        }
        Vector3 palm = arms[2].position + (arms[2].position - arms[1].position).normalized * .07f;
        Quaternion low = Quaternion.LookRotation(transform.forward + Vector3.down * .8f, transform.forward), high = aim.sqrMagnitude > .5f ? Quaternion.LookRotation(aim, Vector3.up) : low;
        bow.transform.SetPositionAndRotation(palm, Quaternion.Slerp(low, high, up));
        if (arrow != null)
        {
            if (arrow.gameObject.activeSelf != drawing) arrow.gameObject.SetActive(drawing);
        }
        if (cord != null && nock != null && tipA != null && tipB != null)
        {
            cord.SetPosition(0, tipA.position);
            cord.SetPosition(1, Vector3.Lerp(nock.position, arms[5].position, draw));
            cord.SetPosition(2, tipB.position);
        }
    }

    /// <summary>Two bones onto a point; bend says where the elbow goes.</summary>
    static void Reach(Transform a, Transform b, Transform c, Vector3 to, Vector3 bend, float share)
    {
        Quaternion a0 = a.rotation, b0 = b.rotation;
        float ab = (b.position - a.position).magnitude, bc = (c.position - b.position).magnitude;
        Vector3 d = to - a.position; float l = Mathf.Clamp(d.magnitude, Mathf.Abs(ab - bc) + .01f, ab + bc - .005f); d.Normalize();
        Vector3 out_ = Vector3.ProjectOnPlane(bend, d).normalized;
        float along = (ab * ab - bc * bc + l * l) / (2f * l), off = Mathf.Sqrt(Mathf.Max(0f, ab * ab - along * along));
        Vector3 elbow = a.position + d * along + out_ * off, hand = a.position + d * l;
        a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
        b.rotation = Quaternion.FromToRotation(c.position - b.position, hand - b.position) * b.rotation;
        Quaternion a1 = a.rotation, b1 = b.rotation;
        a.rotation = Quaternion.Slerp(a0, a1, share);
        b.rotation = Quaternion.Slerp(b0, b1, share);
    }
}
