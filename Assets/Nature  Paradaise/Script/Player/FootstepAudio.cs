using System;
using UnityEngine;

[DisallowMultipleComponent]
/// <summary>
/// Memutar langkah berdasarkan jarak tempuh dan memilih variasi suara sesuai permukaan tanah.
/// Sistem berbasis jarak menjaga cadence konsisten saat kecepatan movement berubah.
/// </summary>
public sealed class FootstepAudio : MonoBehaviour
{
    [Serializable]
    /// <summary>Pemetaan Physics Material/tag permukaan ke kumpulan audio langkah.</summary>
    public sealed class SurfaceProfile
    {
        public string label = "Grass";
        [Tooltip("Opsional: cocok berdasarkan Physics Material.")]
        public PhysicsMaterial physicsMaterial;
        [Tooltip("Opsional: cocok berdasarkan Tag collider, misalnya Grass atau Wood.")]
        public string surfaceTag;
        public AudioClip[] clips;
        [Range(0f, 2f)] public float volumeMultiplier = 1f;
    }

    [SerializeField] PlayerController movement;
    [SerializeField] AudioSource audioSource;
    [SerializeField] LayerMask groundMask = ~0;
    [SerializeField, Min(0.1f)] float groundCheckDistance = 1.4f;
    [SerializeField, Min(0.1f)] float walkStepDistance = .53f;
    [SerializeField, Min(0.1f)] float runStepDistance = .91f;
    [SerializeField, Min(0.1f)] float sprintStepDistance = .91f;
    [SerializeField, Range(0f, 1f)] float baseVolume = 0.65f;
    [SerializeField] AudioClip[] defaultClips;
    [SerializeField] SurfaceProfile[] surfaces;

    float travelledDistance;
    int lastClipIndex = -1;

    void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerController>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // the listener hangs on the camera, far above: one's own steps are always near
    }

    void Update()
    {
        if (movement == null || !movement.IsGrounded || movement.CurrentSpeed < 0.15f)
        {
            travelledDistance = 0f;
            return;
        }

        travelledDistance += movement.CurrentSpeed * Time.deltaTime;
        float requiredDistance = movement.CurrentMode switch
        {
            PlayerController.MovementMode.Sprint => sprintStepDistance,
            PlayerController.MovementMode.Run => runStepDistance,
            _ => walkStepDistance
        };

        if (travelledDistance < requiredDistance)
            return;

        travelledDistance %= requiredDistance;
        PlayFootstep();
    }

    // Bisa dipanggil langsung dari Animation Event untuk sinkronisasi animasi final.
    public void PlayFootstep()
    {
        AudioClip[] clips = defaultClips;
        float volumeMultiplier = 1f;
        if (Physics.Raycast(transform.position + Vector3.up * 0.35f, Vector3.down, out RaycastHit hit, groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            SurfaceProfile profile = FindProfile(hit.collider);
            if (profile != null && profile.clips != null && profile.clips.Length > 0)
            {
                clips = profile.clips;
                volumeMultiplier = profile.volumeMultiplier;
            }
        }

        if (clips == null || clips.Length == 0)
        {
            // Nothing set by hand: the recordings for the ground underfoot (Resources/Audio/Langkah).
            LastGround = GroundUnder(transform.position);
            AudioClip step = HuntSounds.Recorded("Langkah/" + LastGround);
            if (step == null) return;
            audioSource.pitch = UnityEngine.Random.Range(.94f, 1.06f);
            GameAudio.PlayOneShot(audioSource, step, GameAudioBus.Main, movement != null && movement.CurrentMode == PlayerController.MovementMode.Walk ? .24f * GameAudio.StepVolume : .32f * GameAudio.StepVolume); // barely there, as in other cosy games
            Steps++;
            return;
        }

        int index = clips.Length == 1 ? 0 : UnityEngine.Random.Range(0, clips.Length);
        if (index == lastClipIndex && clips.Length > 1)
            index = (index + 1) % clips.Length;
        lastClipIndex = index;
        if (clips[index] != null)
            GameAudio.PlayOneShot(audioSource, clips[index], GameAudioBus.Main, baseVolume * volumeMultiplier * GameAudio.StepVolume);
    }

    /// <summary>For tests: what the last step fell on, and how many were heard.</summary>
    public static string LastGround { get; private set; } = "-";
    public static int Steps { get; private set; }

    static readonly string[] Wooden = { "kayu", "wood", "jembatan", "bridge", "dek", "deck", "papan", "plank", "dermaga", "pier", "dock", "lantai", "floor", "teras", "porch", "rumah", "house", "barn", "ngarai" };
    static readonly string[] Stony = { "batu", "stone", "rock", "tangga", "stair", "plaza", "paving", "tebing", "marmer", "brick" };
    static bool Any(string name, string[] words) { foreach (string w in words) if (name.Contains(w)) return true; return false; }

    /// <summary>Name of the set of steps for the ground at a place: Air, Salju, Pasir, Tanah, Rumput, Kayu or Batu.</summary>
    public static string GroundUnder(Vector3 at)
    {
        if (!Physics.Raycast(at + Vector3.up * .35f, Vector3.down, out RaycastHit hit, 1.6f, ~0, QueryTriggerInteraction.Ignore)) return "Rumput";
        if (FishingWaterSurface.TrySample(hit.point, out float water, out _) && water > hit.point.y + .03f) return "Air";
        if (hit.collider.GetComponentInParent<FieldArea>() != null) return "Tanah";
        switch (FootstepDust.GroundAt(at, out _))
        {
            case FootstepDust.Ground.Snow: return "Salju";
            case FootstepDust.Ground.Sand: return "Pasir";
        }
        if (hit.collider is TerrainCollider && hit.collider.TryGetComponent(out Terrain terrain) && terrain.terrainData != null) return Painted(terrain, hit.point);
        // Built things: by their name, or the name of what they belong to.
        Transform t = hit.collider.transform;
        for (int i = 0; i < 4 && t != null; i++, t = t.parent)
        {
            string name = t.name.ToLowerInvariant();
            if (Any(name, Stony)) return "Batu";
            if (Any(name, Wooden)) return "Kayu";
        }
        return WeatherSystem.IsPlayerOutdoors() ? "Batu" : "Kayu";
    }

    static string Painted(Terrain terrain, Vector3 point)
    {
        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        if (layers == null || layers.Length == 0 || data.alphamapLayers == 0) return "Rumput";
        Vector3 local = point - terrain.transform.position;
        int x = Mathf.Clamp(Mathf.FloorToInt(local.x / data.size.x * data.alphamapWidth), 0, data.alphamapWidth - 1);
        int z = Mathf.Clamp(Mathf.FloorToInt(local.z / data.size.z * data.alphamapHeight), 0, data.alphamapHeight - 1);
        float[,,] weights = data.GetAlphamaps(x, z, 1, 1);
        float stone = 0f, earth = 0f;
        for (int i = 0; i < layers.Length && i < weights.GetLength(2); i++)
        {
            if (layers[i] == null) continue;
            string name = layers[i].name.ToLowerInvariant();
            if (Any(name, Stony)) stone += weights[0, 0, i];
            else if (name.Contains("dirt") || name.Contains("earth") || name.Contains("path") || name.Contains("tanah") || name.Contains("jalan") || name.Contains("soil")) earth += weights[0, 0, i];
        }
        return stone > .5f ? "Batu" : earth > .5f ? "Tanah" : "Rumput";
    }

    SurfaceProfile FindProfile(Collider ground)
    {
        if (surfaces == null)
            return null;

        for (int i = 0; i < surfaces.Length; i++)
        {
            SurfaceProfile profile = surfaces[i];
            if (profile == null) continue;
            if (profile.physicsMaterial != null && ground.sharedMaterial == profile.physicsMaterial)
                return profile;
            if (!string.IsNullOrWhiteSpace(profile.surfaceTag) && ground.tag == profile.surfaceTag)
                return profile;
        }
        return null;
    }
}
