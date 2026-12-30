using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public enum WildKind { None, Wolf, Boar, Crocodile, Deer, Lizard }

/// <summary>
/// The body of a wild animal that was nursed instead of killed: the same model as in the wild, moved by
/// <see cref="PersonalAnimal"/> (PersonalAnimal.Wild.cs). Its steps follow the ground it really covers.
/// </summary>
[DisallowMultipleComponent]
public sealed class WildPet : MonoBehaviour
{
    /// <summary>What each kind is like as a companion.</summary>
    public sealed class Trait
    {
        public string name, word, sound;
        public float pitch = 1f, bite, pause, run, reach;
        public bool meat, plants;
    }

    static readonly Trait[] Traits =
    {
        new(),
        new() { name = "Serigala", word = "Grrr!", bite = 6f, pause = 1.15f, run = 6.2f, reach = .1f, meat = true },
        new() { name = "Babi Hutan", word = "Ngorok!", sound = "Hewan/Babi 1", pitch = .8f, bite = 7.5f, pause = 1.6f, run = 5.8f, reach = .2f, meat = true, plants = true },
        new() { name = "Buaya", word = "Hrrr!", pitch = .62f, bite = 10f, pause = 1.9f, run = 5f, reach = .9f, meat = true },
        new() { name = "Rusa", word = "", bite = 4f, pause = 1.4f, run = 6.6f, reach = .3f, plants = true },
        new() { name = "Biawak", word = "Sss!", pitch = 1.5f, bite = 4.5f, pause = 1.2f, run = 5f, reach = .3f, meat = true },
    };
    public static Trait Of(WildKind kind) => Traits[(int)kind];

    /// <summary>One thing they eat and how much of their HP it gives back.</summary>
    readonly struct Food
    {
        public readonly string path; public readonly bool meat, plants; public readonly float share;
        public Food(string path, bool meat, bool plants, float share) { this.path = path; this.meat = meat; this.plants = plants; this.share = share; }
    }
    static readonly Food[] Foods =
    {
        new("Food/Wild Meat", true, false, .35f), new("Materials/Grass", false, true, .15f), new("Materials/Animal Feed", false, true, .35f),
        new("Animal/Cabbage", false, true, .35f), new("Materials/Corn", false, true, .3f), new("Materials/Wheat", false, true, .25f),
        new("Animal/Animal Treat", true, true, .5f),
    };

    /// <summary>The first food in the bag this kind eats, with at least that many of it; null when there is none.</summary>
    public static ItemSO FoodIn(Inventory bag, WildKind kind, int count, out float share)
    {
        share = 0f;
        if (bag == null) return null;
        Trait trait = Of(kind);
        foreach (Food food in Foods)
        {
            if (!(food.meat && trait.meat || food.plants && trait.plants)) continue;
            ItemSO item = Resources.Load<ItemSO>("Items/" + food.path);
            if (item == null || bag.GetCount(item) < count) continue;
            share = food.share;
            return item;
        }
        return null;
    }
    public static string Diet(WildKind kind) => Of(kind).plants ? Of(kind).meat ? "Daging Buruan atau Kubis" : "Kubis, rumput, atau Pakan Hewan" : "Daging Buruan";

    enum Mode { Free, Fallen, Leaving }

    public WildKind Kind { get; private set; }
    public int Level { get; private set; }
    public float Size { get; private set; }
    public Trait Nature => Of(Kind);
    /// <summary>Moved by the lunge of a bite, like the model of the dog.</summary>
    public Transform Body { get; private set; }
    /// <summary>Set by the companion each frame.</summary>
    public bool Alert, Paddling;

    ProceduralRig rig;
    PlayableGraph graph;
    AnimationMixerPlayable mixer;
    AnimationClipPlayable[] clips;
    readonly double[] time = new double[5];
    readonly float[] pace = new float[5];
    Mode mode;
    Vector3 last, way;
    float speed, gait, seed, slope, biteAt = -10f, since;
    Camera view;

    static GameObject Model(WildKind kind)
    {
        HuntingItems items = HuntingItems.Load();
        WetlandCatalog catalog = WetlandCatalog.Load();
        return kind switch
        {
            WildKind.Wolf => items != null ? items.wolf : null,
            WildKind.Boar => catalog != null ? catalog.boar : null,
            WildKind.Crocodile => catalog != null ? catalog.crocodile : null,
            WildKind.Deer => catalog != null ? catalog.deer : null,
            WildKind.Lizard => catalog != null ? catalog.monitorLizard : null,
            _ => null,
        };
    }

    public bool Build(WildKind kind, int level, float size)
    {
        GameObject prefab = Model(kind);
        if (prefab == null) return false;
        Kind = kind; Level = level; Size = Mathf.Clamp(size, .4f, 2f);
        seed = Random.value * 10f;
        transform.localScale = Vector3.one * Size;
        Body = new GameObject("Badan").transform;
        Body.SetParent(transform, false);
        GameObject model = Instantiate(prefab, Body);
        model.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var part in model.GetComponentsInChildren<Collider>(true)) part.enabled = false;
        if (kind == WildKind.Wolf) Wolf(model);
        else
        {
            rig = ProceduralRig.Build(model, kind == WildKind.Crocodile ? ProceduralRig.Kind.Crocodile : kind == WildKind.Lizard ? ProceduralRig.Kind.Lizard : ProceduralRig.Kind.Boar);
            if (rig != null) model.transform.localRotation = Quaternion.Euler(0f, rig.HeadSign > 0f ? -90f : 90f, 0f);
        }
        last = transform.position;
        return true;
    }

    void Wolf(GameObject model)
    {
        HuntingItems items = HuntingItems.Load();
        foreach (var part in model.GetComponentsInChildren<Renderer>(true)) if (items.wolfMaterial != null) part.sharedMaterial = items.wolfMaterial;
        var animator = model.GetComponentInChildren<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = null;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        AnimationClip[] from = { items.wolfIdle, items.wolfWalk, items.wolfTrot, items.wolfRun, items.wolfBark };
        graph = PlayableGraph.Create("Serigala Jinak");
        mixer = AnimationMixerPlayable.Create(graph, from.Length);
        clips = new AnimationClipPlayable[from.Length];
        for (int i = 0; i < from.Length; i++)
        {
            clips[i] = AnimationClipPlayable.Create(graph, from[i] != null ? from[i] : items.wolfIdle);
            // The clock is kept here: Unity does not advance a clip whose time is set every frame.
            clips[i].SetSpeed(0);
            graph.Connect(clips[i], 0, mixer, i);
        }
        pace[0] = 1f;
        mixer.SetInputWeight(0, 1f);
        AnimationPlayableOutput.Create(graph, "Gerak", animator).SetSourcePlayable(mixer);
        graph.Play();
    }

    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

    public void Bite() => biteAt = Time.time;

    /// <summary>It is over: falls on its side, lies there for a while and is gone for good.</summary>
    public void Fall() { mode = Mode.Fallen; since = Time.time; }

    /// <summary>Set free: runs off and is gone.</summary>
    public void Leave(Vector3 away)
    {
        mode = Mode.Leaving; since = Time.time;
        away.y = 0f;
        way = away.sqrMagnitude > .01f ? away.normalized : transform.forward;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime, now = Time.time, t = now - since;
        if (dt <= 0f || Body == null) return;
        if (mode == Mode.Leaving)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-6f * dt));
            Vector3 next = transform.position + transform.forward * (Mathf.Min(1f, t) * 5.5f * dt);
            float ground = FishingWaterSurface.GroundHeight(next);
            if (!float.IsNegativeInfinity(ground)) transform.position = new Vector3(next.x, ground, next.z);
            if (t > 4.5f) transform.localScale *= Mathf.Clamp01(1f - dt * 8f);
            if (t > 5.2f) { Destroy(gameObject); return; }
        }
        Vector3 moved = transform.position - last;
        last = transform.position;
        moved.y = 0f;
        speed = Mathf.Lerp(speed, moved.sqrMagnitude > 4f ? 0f : Mathf.Min(9f, moved.magnitude / dt), 1f - Mathf.Exp(-9f * dt));
        if (mode == Mode.Fallen)
        {
            float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .5f));
            Body.localRotation = Quaternion.Euler(0f, 0f, 86f * fall);
            Body.localPosition = Vector3.up * ((rig != null ? rig.Height : .72f) * .16f * fall);
            speed = 0f;
            if (t > 7f) transform.localScale *= Mathf.Clamp01(1f - dt * 8f);
            if (t > 7.7f) { Destroy(gameObject); return; }
        }
        if (view == null) view = Camera.main;
        if (view != null && (view.transform.position - transform.position).sqrMagnitude > 90f * 90f) return;
        if (mode != Mode.Fallen) Slope(dt);
        if (rig != null) Pose(now, dt); else if (graph.IsValid()) Animate(dt);
    }

    // Follows the hillside a little; not on floors and bridges, where the ground is far below.
    void Slope(float dt)
    {
        Vector3 at = transform.position, f = transform.forward * .6f;
        float front = FishingWaterSurface.GroundHeight(at + f), back = FishingWaterSurface.GroundHeight(at - f), want = 0f;
        if (!float.IsNegativeInfinity(front + back) && Mathf.Abs((front + back) * .5f - at.y) < .5f) want = Mathf.Clamp(Mathf.Atan2(back - front, 1.2f) * Mathf.Rad2Deg, -20f, 20f);
        slope = Mathf.Lerp(slope, want, 1f - Mathf.Exp(-8f * dt));
        Body.localRotation = Quaternion.Euler(slope, 0f, 0f);
    }

    void Pose(float now, float dt)
    {
        bool low = Kind is WildKind.Crocodile or WildKind.Lizard;
        float s = speed / Size, stride = s < .15f ? Paddling ? .4f : 0f : Mathf.Lerp(.4f, 1f, Mathf.InverseLerp(.8f, 5.6f, s));
        float bite = Mathf.Clamp01((now - biteAt) / .4f), snap = bite < 1f ? Mathf.Sin(bite * Mathf.PI) : 0f;
        float head = stride > 0f ? 4f : Alert ? 12f + Mathf.Sin(now * 6f) * 3f : 9f + Mathf.Sin(now * .7f + seed) * 7f;
        gait += dt * (low ? 1.5f + stride * 10f : 2f + stride * 13f);
        rig.Paw = Alert && Kind == WildKind.Boar && stride <= 0f && snap <= 0f ? 1f : 0f;
        rig.Pose(gait, low ? stride * .65f : stride, low ? -snap * 8f : head + snap * 16f, 0f, snap, Mathf.Sin(now * (stride > 0f ? 9f : 1.2f) + seed) * (low ? .6f : .35f), now * .35f + seed);
    }

    void Animate(float dt)
    {
        float s = speed / Size;
        int playing = s > 3.2f ? 3 : s > 1.3f ? 2 : s > .15f || Paddling ? 1 : Alert ? 4 : 0;
        float sum = 0f;
        for (int i = 0; i < 5; i++) sum += Mathf.SmoothStep(0f, 1f, pace[i] = Mathf.MoveTowards(pace[i], i == playing ? 1f : 0f, dt * 4.5f));
        Tick(0, dt);
        Tick(4, dt);
        // Walk, trot and run keep the same phase while they blend, so the legs never cross.
        int main = 1;
        for (int i = 2; i < 4; i++) if (pace[i] > pace[main]) main = i;
        Tick(main, dt * (main == 1 ? Mathf.Clamp(s / .8f, .7f, 1.8f) : main == 2 ? Mathf.Clamp(s / 2.1f, .7f, 1.5f) : Mathf.Clamp(s / 4.2f, .75f, 1.4f)));
        double phase = time[main] / clips[main].GetAnimationClip().length;
        for (int i = 0; i < 5; i++)
        {
            if (i is > 0 and < 4) time[i] = phase * clips[i].GetAnimationClip().length;
            clips[i].SetTime(time[i]);
            mixer.SetInputWeight(i, sum > .001f ? Mathf.SmoothStep(0f, 1f, pace[i]) / sum : i == 0 ? 1f : 0f);
        }
    }

    void Tick(int clip, float step) => time[clip] = (time[clip] + step) % clips[clip].GetAnimationClip().length;

    // ---- Portraits for the call list, taken of the model itself ----

    static readonly Dictionary<WildKind, Sprite> portraits = new();

    public static Sprite Portrait(WildKind kind)
    {
        if (portraits.TryGetValue(kind, out Sprite ready) && ready != null) return ready;
        var stage = new GameObject("Potret");
        stage.transform.position = new Vector3(0f, 4000f, 0f);
        var pet = stage.AddComponent<WildPet>();
        if (!pet.Build(kind, 1, 1f)) { Destroy(stage); return null; }
        pet.enabled = false;
        pet.rig?.Pose(0f, 0f, kind is WildKind.Crocodile or WildKind.Lizard ? 0f : 2f, 0f, .25f, 0f, 0f);
        var parts = stage.GetComponentsInChildren<Renderer>();
        Bounds bounds = parts[0].bounds;
        foreach (Renderer part in parts) bounds.Encapsulate(part.bounds);
        // The whole animal, seen from the front quarter.
        Vector3 aim = bounds.center;
        var eye = new GameObject("Kamera Potret").AddComponent<Camera>();
        eye.transform.SetParent(stage.transform, false);
        eye.enabled = false;
        eye.orthographic = true;
        eye.transform.position = aim + new Vector3(3.2f, 1.5f, 3f);
        eye.transform.LookAt(aim);
        float reach = 0f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = eye.transform.InverseTransformPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 1 & 2) - 1)));
            reach = Mathf.Max(reach, Mathf.Abs(corner.x), Mathf.Abs(corner.y));
        }
        eye.orthographicSize = reach * .9f;
        eye.nearClipPlane = .1f; eye.farClipPlane = 12f;
        eye.clearFlags = CameraClearFlags.SolidColor;
        eye.backgroundColor = Color.clear;
        var light = new GameObject("Lampu Potret").AddComponent<Light>();
        light.transform.SetParent(stage.transform, false);
        light.transform.position = aim + new Vector3(1.6f, 2f, 2.4f);
        light.type = LightType.Point; light.range = 9f; light.intensity = 5f; light.color = new Color(1f, .97f, .9f);
        var target = RenderTexture.GetTemporary(192, 192, 24, RenderTextureFormat.ARGB32);
        bool fog = RenderSettings.fog;
        RenderSettings.fog = false;
        eye.targetTexture = target;
        eye.Render();
        RenderSettings.fog = fog;
        RenderTexture before = RenderTexture.active;
        RenderTexture.active = target;
        var picture = new Texture2D(192, 192, TextureFormat.RGBA32, true) { name = "Potret " + kind };
        picture.ReadPixels(new Rect(0, 0, 192, 192), 0, 0);
        picture.Apply(true, true);
        RenderTexture.active = before;
        eye.targetTexture = null;
        RenderTexture.ReleaseTemporary(target);
        stage.SetActive(false);
        Destroy(stage);
        return portraits[kind] = Sprite.Create(picture, new Rect(0, 0, 192, 192), new Vector2(.5f, .5f), 100f);
    }
}
