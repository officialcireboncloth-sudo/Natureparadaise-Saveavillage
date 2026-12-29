using UnityEngine;

/// <summary>
/// Animates a farm animal model that came without bones (for example a Tripo export): the static mesh is rigged at
/// runtime by <see cref="ProceduralRig"/> and posed from what the animal's <see cref="AnimalRoutine"/> is doing:
/// walking legs while it moves, head down and chewing while it grazes, a calm idle with tail swishes and the odd head
/// turn while it stands, or while the player milks or brushes it. Needs a readable mesh lying along its X axis.
/// </summary>
[DisallowMultipleComponent]
public sealed class RiggedFarmAnimal : MonoBehaviour
{
    [Tooltip("Langkah kaki per meter berjalan.")]
    [SerializeField] float stepsPerMetre = 1.1f;
    [Tooltip("Seberapa dalam kepala menunduk saat makan rumput (derajat).")]
    [SerializeField] float grazePitch = 42f;
    public enum HeadEnd { Tebak, PlusX, MinusX }
    [Tooltip("Ujung mesh tempat kepala. Tebak = dari kerapatan detail; isi jika rig membalik depan-belakang.")]
    [SerializeField] HeadEnd head = HeadEnd.Tebak;
    [Tooltip("Bentuk tubuh untuk pembagian tulang.")]
    [SerializeField] ProceduralRig.Kind build = ProceduralRig.Kind.Cow;

    /// <summary>Activity to show when there is no AnimalRoutine (previews and tests).</summary>
    [System.NonSerialized] public string previewActivity;
    public bool IsRigged => rig != null;

    ProceduralRig rig;
    AnimalRoutine routine;
    Vector3 lastPosition;
    float gait, stride, headPitch, headYaw, chew, tail, seed;
    float lookTimer, lookTarget;

    // Rig as soon as the model is spawned, so code that caches renderers (housing hides them) sees the skinned one.
    void Awake() => Init();

    /// <summary>Rigs the model. Called on spawn; previews in edit mode call it themselves.</summary>
    public void Init()
    {
        if (rig != null) return;
        var old = GetComponentInChildren<MeshRenderer>();
        bool visible = old == null || old.enabled;
        rig = ProceduralRig.Build(gameObject, build, head == HeadEnd.PlusX ? 1f : head == HeadEnd.MinusX ? -1f : 0f);
        if (rig == null) { enabled = false; return; }
        var skin = GetComponentInChildren<SkinnedMeshRenderer>();
        skin.enabled = visible;
        // The rig wants the body along X; turn the model so its head faces the animal's forward (+Z).
        var holder = skin.transform;
        holder.localRotation = Quaternion.Euler(0f, rig.HeadSign > 0f ? -90f : 90f, 0f);
    }

    void Start()
    {
        routine = GetComponentInParent<AnimalRoutine>();
        lastPosition = transform.position;
        seed = (GetInstanceID() & 255) * .37f;
    }

    void LateUpdate() => Step(Time.deltaTime, Time.time);

    /// <summary>Poses the rig for one frame; previews in edit mode drive it with their own clock.</summary>
    public void Step(float deltaTime, float time)
    {
        if (rig == null) return;
        float dt = Mathf.Max(deltaTime, 1e-4f), now = time + seed;
        Vector3 delta = transform.position - lastPosition; delta.y = 0f;
        lastPosition = transform.position;
        float speed = delta.magnitude / dt;
        if (speed > 6f) speed = 0f; // teleports (housing, release) are not steps

        string activity = routine != null ? routine.Activity : previewActivity ?? string.Empty;
        bool grazing = activity == "Makan rumput";
        bool walking = speed > .05f && !grazing;

        gait += speed * stepsPerMetre * Mathf.PI * dt;
        stride = Mathf.MoveTowards(stride, walking ? Mathf.Clamp01(speed / 1.4f) : 0f, dt * 3f);

        // Head: down to the grass while grazing, a slight nod with each step, otherwise an occasional look around.
        float pitchGoal = grazing ? grazePitch : walking ? 4f + Mathf.Sin(gait * 2f) * 3f : 0f;
        lookTimer -= dt;
        if (lookTimer <= 0f)
        {
            lookTimer = Random.Range(2.5f, 6f);
            lookTarget = walking || grazing ? 0f : Random.Range(-25f, 25f);
        }
        headPitch = Mathf.Lerp(headPitch, pitchGoal, 1f - Mathf.Exp(-dt * 3f));
        headYaw = Mathf.Lerp(headYaw, grazing ? Mathf.Sin(now * .7f) * 8f : lookTarget, 1f - Mathf.Exp(-dt * 2f));

        // Chewing bobs the head a little; the tail swishes harder now and then (flies).
        chew = grazing ? Mathf.Sin(now * 9f) * .5f + .5f : 0f;
        float swish = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * .45f)), 6f);
        // The tail bones also carry the rump, so keep the swing small.
        tail = Mathf.Sin(now * (2.2f + swish * 5f)) * (.1f + swish * .3f) + stride * Mathf.Sin(gait) * .1f;

        rig.Pose(gait, stride, headPitch + chew * 4f, headYaw, 0f, tail, now * .25f);
    }
}
