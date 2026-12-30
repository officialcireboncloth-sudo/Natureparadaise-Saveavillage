using UnityEngine;

/// <summary>
/// Lets grass, flowers, bushes and crops bend away from the player and swing back afterwards. The bending itself is in
/// Resources/Shaders/PlantTouch.hlsl, shared by the plant shaders; this only tells it where the legs are (first entry)
/// and where they just were (the others: each place swings out like a spring). No colliders, no per-plant work.
/// </summary>
[DefaultExecutionOrder(400)]
public sealed class PlantTouch : MonoBehaviour
{
    const int Count = 7;
    const float Reach = 1.15f, Every = .5f, SwingSeconds = 1.5f;

    static readonly int TouchId = Shader.PropertyToID("_NP_Touch"), PushId = Shader.PropertyToID("_NP_TouchPush"), AgeId = Shader.PropertyToID("_NP_TouchAge");
    readonly Vector4[] touch = new Vector4[Count], push = new Vector4[Count], age = new Vector4[Count];
    readonly float[] left = new float[Count];
    Transform player;
    Vector3 last, dropped, along;
    float nextSearch;
    int next = 1;

    /// <summary>Where the player's legs are now and how strongly they push along the walk (0 when standing).</summary>
    public static Vector3 Legs { get; private set; }
    public static Vector3 Along { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        var go = new GameObject("Plant Touch");
        DontDestroyOnLoad(go);
        go.AddComponent<PlantTouch>();
    }

    void OnDisable()
    {
        System.Array.Clear(touch, 0, Count);
        Shader.SetGlobalVectorArray(AgeId, age);
        Shader.SetGlobalVectorArray(TouchId, touch);
        Shader.SetGlobalVectorArray(PushId, push);
    }

    void LateUpdate()
    {
        if (player == null)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 1f;
            var controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            player = controller.transform;
            last = dropped = player.position;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 at = player.position, move = at - last;
        last = at;
        move.y = 0f;
        if (move.magnitude > 3f) { dropped = at; move = Vector3.zero; } // moved by the game, not on foot
        Vector3 speed = Vector3.ClampMagnitude(move / dt, 5f) / 5f;
        along = Vector3.Lerp(along, speed, 1f - Mathf.Exp(-9f * dt));
        Legs = at; Along = along;

        touch[0] = new Vector4(at.x, at.y, at.z, Reach);
        push[0] = new Vector4(along.x * .36f, .035f + along.magnitude * .1f, along.z * .36f, along.magnitude * .022f);
        Vector3 step = at - dropped;
        step.y = 0f;
        if (step.magnitude > Every)
        {
            touch[next] = new Vector4(dropped.x, dropped.y, dropped.z, Reach);
            push[next] = push[0];
            left[next] = Time.time;
            next = next % (Count - 1) + 1;
            dropped = at;
        }
        age[0].x = -1f;
        for (int i = 1; i < Count; i++)
        {
            age[i].x = Time.time - left[i];
            if (touch[i].w > 0f && age[i].x > SwingSeconds) touch[i].w = 0f;
        }
        Shader.SetGlobalVectorArray(AgeId, age);
        Shader.SetGlobalVectorArray(TouchId, touch);
        Shader.SetGlobalVectorArray(PushId, push);
    }
}
