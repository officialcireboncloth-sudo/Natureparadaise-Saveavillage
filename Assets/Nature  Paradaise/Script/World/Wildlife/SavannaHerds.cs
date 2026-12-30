using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Wild herds of the savanna (Pulau C): horses, bulls, goats and geese that graze, stroll together and run off when the
/// player comes too close. Made only while the player is around; not farm animals, nothing is saved. What lives where is
/// in <see cref="WildRoadPlan.herds"/>.
/// </summary>
public sealed partial class SavannaHerds : MonoBehaviour
{
    const float ShowDistance = 62f, HideDistance = 78f, Blend = 5f;

    enum Clip { Idle, Eat, Walk, Run }

    sealed class Member
    {
        public Transform body;
        public Vector3 target;
        public float speed, until, size;
        public Clip clip;
        public int id, look;
        // Shown for the owner's game (SavannaHerds.Share.cs).
        public Vector3 told;
        public float heading, toldHeading;
        public PlayableGraph graph;
        public AnimationMixerPlayable mixer;
        public readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[4];
        public readonly float[] weights = { 1f, 0f, 0f, 0f };
    }

    sealed class Group
    {
        public WildRoadPlan.Herd herd;
        public Vector3 centre;
        public float nextMove;
        public readonly List<Member> members = new();
    }

    /// <summary>The herds near the player, for their calls: (kind, animal).</summary>
    public static readonly List<(string kind, Transform body)> Near = new();

    readonly List<Group> groups = new();
    WildRoadPlan plan;
    Transform self, player;
    int world;
    float nextScan;
    static SavannaHerds instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        Near.Clear();
        var go = new GameObject("Savanna Herds");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SavannaHerds>();
    }

    void OnDisable() { foreach (Group g in groups) Clear(g); }

    void Update()
    {
        if (world != WildShare.World) { world = WildShare.World; foreach (Group g in groups) Clear(g); shown.Clear(); }
        if (Time.time >= nextScan)
        {
            nextScan = Time.time + 1f;
            Scan();
        }
        if (self == null) return;
        if (WildShare.Following) { ShowOwners(Time.deltaTime); return; }
        WildShare.Gather(self, SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior);
        foreach (Group g in groups)
        {
            if (g.members.Count == 0) continue;
            if (Time.time > g.nextMove)
            {
                g.nextMove = Time.time + Random.Range(35f, 70f);
                if (Spot(new Vector3(g.herd.home.x, 0f, g.herd.home.y), 20f, out Vector3 next)) g.centre = next;
            }
            foreach (Member m in g.members) { player = WildShare.Nearest(m.body.position, player); Live(g, m, Time.deltaTime); }
        }
    }

    void Scan()
    {
        if (plan == null)
        {
            plan = WildRoads.Plan;
            if (plan == null) return;
            foreach (WildRoadPlan.Herd h in plan.herds) groups.Add(new Group { herd = h });
        }
        if (self == null)
        {
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            self = player = controller.transform;
        }
        if (WildShare.Following) return;
        bool away = WildRoads.Plan == null || WildShare.Gather(self, SceneTransitionManager.Instance != null && SceneTransitionManager.Instance.IsInsideInterior).Count == 0;
        foreach (Group g in groups)
        {
            float d = WildShare.NearestDistance(new Vector3(g.herd.home.x, 0f, g.herd.home.y));
            if (g.members.Count > 0 && (away || d > HideDistance)) Clear(g);
            else if (g.members.Count == 0 && !away && d < ShowDistance) Make(g);
        }
    }

    void Make(Group g)
    {
        var home = new Vector3(g.herd.home.x, 0f, g.herd.home.y);
        if (!Spot(home, 8f, out g.centre)) return;
        g.nextMove = Time.time + Random.Range(25f, 60f);
        for (int i = 0; i < g.herd.count; i++)
        {
            if (!Spot(g.centre, 7f, out Vector3 at)) continue;
            Member m = Join(g, i % g.herd.prefabs.Count, at, Random.value * 360f, g.herd.scale * Random.Range(.93f, 1.07f));
            if (m != null) m.clip = i % 2 == 0 ? Clip.Eat : Clip.Idle;
        }
    }

    Member Join(Group g, int look, Vector3 at, float heading, float size)
    {
        GameObject prefab = g.herd.prefabs[look];
        if (prefab == null) return null;
        {
            GameObject go = Instantiate(prefab, at, Quaternion.Euler(0f, heading, 0f), transform);
            go.name = "Liar " + g.herd.kind;
            var m = new Member { id = Quarry.NextId(), look = look, body = go.transform, target = at, told = at, heading = heading, toldHeading = heading, until = Time.time + Random.Range(2f, 7f), size = size };
            go.transform.localScale = Vector3.one * m.size;
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            // Nobody rides them: no saddles, bridles or nose rings.
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                if (r.name.Contains("Saddle") || r.name.Contains("Bridle") || r.name.Contains("Rein") || r.name.Contains("Ring") || r.name.Contains("Blanket") || r.name.Contains("Stirrup")) r.enabled = false;
            var animator = go.GetComponentInChildren<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = null;
            m.graph = PlayableGraph.Create("Kawanan");
            m.mixer = AnimationMixerPlayable.Create(m.graph, 4);
            AnimationClip[] clips = { g.herd.idle, g.herd.eat != null ? g.herd.eat : g.herd.idle, g.herd.walk, g.herd.run };
            for (int k = 0; k < 4; k++)
            {
                m.clips[k] = AnimationClipPlayable.Create(m.graph, clips[k]);
                m.clips[k].SetTime(Random.value * clips[k].length);
                m.graph.Connect(m.clips[k], 0, m.mixer, k);
            }
            AnimationPlayableOutput.Create(m.graph, "Gerak", animator).SetSourcePlayable(m.mixer);
            m.graph.Play();
            g.members.Add(m);
            Near.Add((g.herd.kind, m.body));
            return m;
        }
    }

    static void Clear(Group g)
    {
        foreach (Member m in g.members) Discard(m);
        g.members.Clear();
    }

    static void Discard(Member m)
    {
        if (m.graph.IsValid()) m.graph.Destroy();
        if (m.body == null) return;
        Near.RemoveAll(n => n.body == m.body);
        Destroy(m.body.gameObject);
    }

    /// <summary>Dry, fairly level savanna ground around a point.</summary>
    bool Spot(Vector3 around, float reach, out Vector3 at)
    {
        for (int i = 0; i < 14; i++)
        {
            Vector2 r = Random.insideUnitCircle * reach;
            at = around + new Vector3(r.x, 0f, r.y);
            if (Fits(ref at)) return true;
        }
        at = around;
        return false;
    }

    bool Fits(ref Vector3 at)
    {
        if (plan.Savanna(new Vector2(at.x, at.z)) < .3f) return false;
        float y = FishingWaterSurface.GroundHeight(at);
        if (float.IsNegativeInfinity(y) || FishingWaterSurface.TrySample(at, out float water, out _) && water > y - .1f) return false;
        at.y = y;
        return !Physics.CheckSphere(at + Vector3.up * 1f, .7f, ~0, QueryTriggerInteraction.Ignore);
    }

    void Live(Group g, Member m, float dt)
    {
        WildRoadPlan.Herd h = g.herd;
        Vector3 at = m.body.position, gap = at - player.position;
        gap.y = 0f;
        float now = Time.time;
        if (gap.magnitude < h.shy && (m.clip != Clip.Run || now > m.until - .5f))
        {
            // Away from the player; the others follow their neighbour's fright a moment later.
            foreach (Member o in g.members)
                if (o == m || (o.body.position - at).sqrMagnitude < 64f && o.clip != Clip.Run) Flee(o, h);
        }
        else if (now > m.until)
        {
            float roll = Random.value;
            if (m.clip == Clip.Walk || m.clip == Clip.Run || roll < .45f) { m.clip = roll < .75f ? Clip.Eat : Clip.Idle; m.until = now + Random.Range(4f, 11f); m.target = at; }
            else if (Spot(g.centre, 8f, out Vector3 to)) { m.clip = Clip.Walk; m.target = to; m.until = now + Mathf.Min(14f, (to - at).magnitude / h.walkSpeed + 1f); }
            else m.until = now + 2f;
        }
        bool moving = m.clip == Clip.Walk || m.clip == Clip.Run;
        float goal = m.clip == Clip.Run ? h.runSpeed : m.clip == Clip.Walk ? h.walkSpeed : 0f;
        m.speed = Mathf.MoveTowards(m.speed, goal, dt * (m.clip == Clip.Run ? 9f : 4f));
        if (moving)
        {
            Vector3 way = m.target - at;
            way.y = 0f;
            if (way.magnitude < .5f) { m.until = 0f; }
            else
            {
                // Keep a body's width from the rest of the herd.
                foreach (Member o in g.members)
                {
                    if (o == m) continue;
                    Vector3 away = at - o.body.position; away.y = 0f;
                    float d = away.magnitude;
                    if (d < h.width && d > .01f) way = way.normalized + away / d * (1f - d / h.width) * 1.5f;
                }
                m.body.rotation = Quaternion.RotateTowards(m.body.rotation, Quaternion.LookRotation(way), dt * (m.clip == Clip.Run ? 260f : 110f));
            }
        }
        if (m.speed > .02f)
        {
            Vector3 next = at + m.body.forward * (m.speed * dt);
            float y = FishingWaterSurface.GroundHeight(next);
            if (float.IsNegativeInfinity(y) || Mathf.Abs(y - at.y) > .6f || FishingWaterSurface.TrySample(next, out float water, out _) && water > y - .05f) { m.speed = 0f; m.until = 0f; }
            else { next.y = Mathf.Lerp(at.y, y, 1f - Mathf.Exp(-12f * dt)); m.body.position = next; }
        }
        Animate(h, m, dt);
    }

    static void Animate(WildRoadPlan.Herd h, Member m, float dt)
    {
        int playing = (int)(m.speed > h.walkSpeed * 1.6f ? Clip.Run : m.speed > .15f ? Clip.Walk : m.clip == Clip.Eat ? Clip.Eat : Clip.Idle);
        for (int k = 0; k < 4; k++)
        {
            m.weights[k] = Mathf.MoveTowards(m.weights[k], k == playing ? 1f : 0f, dt * Blend);
            m.mixer.SetInputWeight(k, m.weights[k]);
            if (m.clips[k].GetTime() > m.clips[k].GetAnimationClip().length) m.clips[k].SetTime(m.clips[k].GetTime() % m.clips[k].GetAnimationClip().length);
        }
        m.clips[(int)Clip.Walk].SetSpeed(Mathf.Clamp(m.speed / h.walkSpeed, .5f, 1.5f) / Mathf.Max(.5f, Mathf.Sqrt(m.size)));
        m.clips[(int)Clip.Run].SetSpeed(Mathf.Clamp(m.speed / h.runSpeed, .6f, 1.2f));
    }

    void Flee(Member m, WildRoadPlan.Herd h)
    {
        Vector3 away = m.body.position - player.position;
        away.y = 0f;
        away = away.sqrMagnitude < .01f ? m.body.forward : away.normalized;
        for (int i = 0; i < 9; i++)
        {
            // Straight away first, then further and further aside.
            Vector3 to = m.body.position + Quaternion.Euler(0f, (i % 2 == 0 ? 1f : -1f) * (i * 17f + Random.Range(0f, 12f)), 0f) * away * Random.Range(10f, 15f);
            if (!Fits(ref to)) continue;
            m.target = to; m.clip = Clip.Run; m.until = Time.time + 14f / h.runSpeed;
            return;
        }
        m.target = m.body.position + away * 5f; m.clip = Clip.Walk; m.until = Time.time + 3f;
    }
}
