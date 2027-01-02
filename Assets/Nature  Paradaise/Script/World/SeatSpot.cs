using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A chair, bench, deck chair, hammock or swing the player can use. E (or a touch on the text) sits down on the nearest free
/// place; E, the joystick or a movement key stands up again. A swing moves by itself a little and more with somebody on it.
/// </summary>
[DisallowMultipleComponent]
public sealed class SeatSpot : MonoBehaviour
{
    public enum Kind { Chair, Ground, Deck, Lounger, Hammock }

    [Serializable]
    public struct Seat
    {
        [Tooltip("Top of the seat, local to the swinging part or else to this object.")] public Vector3 at;
        [Tooltip("Which way one looks, in degrees round the vertical, local to this object.")] public float turn;
    }

    public Kind kind;
    public List<Seat> seats = new();
    [Tooltip("The part that swings round its own X axis; empty for things that stand still.")] public Transform swing;
    public Renderer seen;

    const float Reach = 1.35f, Down = .55f, Up = .45f;
    static PlayerController player;
    static float searched = -9f;
    /// <summary>Where the player sits now, or null.</summary>
    public static SeatSpot Current { get; private set; }

    PlayerBedSitPose pose;
    Quaternion turned;
    Vector3 stand;
    Transform mark;
    int place = -1;
    float since, angle;
    bool armed, rising;

    public Vector3 SeatWorld(int i) => (swing != null ? swing : transform).TransformPoint(seats[i].at);
    public Vector3 Front(int i) => Quaternion.Euler(0f, transform.eulerAngles.y + seats[i].turn, 0f) * Vector3.forward;
    /// <summary>The pelvis is a little above what one sits on.</summary>
    public Vector3 HipsWorld(int i) => SeatWorld(i) + Vector3.up * (PlayerDimensions.Height * (kind is Kind.Chair ? .07f : .06f));
    PlayerBedSitPose.Lean Lean => kind switch
    {
        Kind.Ground => new() { back = 8f, thighs = 4f, shins = 78f },
        Kind.Deck => new() { back = 30f, thighs = 18f, shins = 25f },
        Kind.Lounger => new() { back = 42f, thighs = 40f, shins = 82f },
        Kind.Hammock => new() { back = 50f, thighs = 38f, shins = 72f },
        _ => default,
    };
    string Offer => kind is Kind.Lounger or Kind.Hammock ? "E: berbaring" : "E: duduk";

    void Update()
    {
        Sway();
        if (Current == this) { Seated(); return; }
        if (Current != null) return;
        if (player == null)
        {
            if (Time.unscaledTime - searched < 1f) return;
            searched = Time.unscaledTime; player = FindFirstObjectByType<PlayerController>();
            if (player == null) return;
        }
        Vector3 at = player.transform.position;
        if ((at - transform.position).sqrMagnitude > 49f) return;
        int near = Nearest(at, out float distance);
        if (near < 0 || !Ready) return;
        if (mark == null) { mark = new GameObject("Tanda Duduk").transform; mark.SetParent(transform, false); }
        mark.position = SeatWorld(near);
        WorldInteractionPrompt.Request(this, mark, Offer, distance, .6f, Sit);
        if (PlayerInteractionTarget.PressPrompt(this, KeyCode.E)) Sit();
    }

    static bool Ready => player.isActiveAndEnabled && !player.IsMovementLocked && !player.IsRiding && !player.IsCarrying && player.CurrentSpeed < 6f;

    int Nearest(Vector3 at, out float distance)
    {
        int best = -1; distance = Reach;
        for (int i = 0; i < seats.Count; i++)
        {
            Vector3 d = SeatWorld(i) - at; if (Mathf.Abs(d.y) > 1.1f) continue;
            d.y = 0f; if (d.magnitude < distance) { distance = d.magnitude; best = i; }
        }
        return best;
    }

    void Sit()
    {
        if (Current != null || player == null || !Ready) return;
        int i = Nearest(player.transform.position, out _); if (i < 0) return;
        player.GetComponent<InventoryHotbarUI>()?.ClearSelection();
        player.GetComponent<PlayerToolHotbar>()?.CancelCurrentAction();
        pose = player.GetComponent<PlayerBedSitPose>(); if (pose == null) pose = player.gameObject.AddComponent<PlayerBedSitPose>();
        // The body turns at once while the shape of the figure still stands as it stood, then both blend.
        Quaternion before = player.transform.rotation; turned = Quaternion.LookRotation(Front(i));
        player.transform.rotation = turned;
        if (!pose.Begin(player.CharacterAnimator, HipsWorld(i), Down, Lean)) { player.transform.rotation = before; return; }
        player.AcquireMovementLock(this);
        Current = this; place = i; since = 0f; rising = false; armed = false;
        stand = player.transform.position;
        if (FreeFront(i, out Vector3 free)) { stand = free; Place(free); }
    }

    /// <summary>Free ground before the seat, where one will stand up again.</summary>
    bool FreeFront(int i, out Vector3 free)
    {
        free = default; Vector3 seat = SeatWorld(i), front = Front(i);
        if (kind == Kind.Hammock) front = Vector3.Cross(front, Vector3.up) * (Vector3.Dot(Vector3.Cross(front, Vector3.up), player.transform.position - seat) < 0f ? -1f : 1f);
        foreach (float far in new[] { .62f, .8f, 1f })
        {
            Vector3 p = seat + front * far;
            if (!Physics.Raycast(p + Vector3.up * .7f, Vector3.down, out var hit, 1.9f, ~(1 << 4), QueryTriggerInteraction.Ignore) || Vector3.Angle(hit.normal, Vector3.up) > 35f || hit.collider.transform.IsChildOf(player.transform)) continue;
            p = hit.point + Vector3.up * .05f; bool clear = true; const float r = PlayerDimensions.Radius;
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * (r + .06f), p + Vector3.up * (PlayerDimensions.Height - r), r, ~(1 << 4), QueryTriggerInteraction.Ignore)) if (!c.transform.IsChildOf(player.transform) && c is not TerrainCollider) { clear = false; break; }
            if (clear) { free = p; return true; }
        }
        return false;
    }

    static void Place(Vector3 p)
    {
        var body = player.GetComponent<CharacterController>(); bool on = body != null && body.enabled;
        if (on) body.enabled = false; player.transform.position = p; if (on) body.enabled = true;
    }

    void Seated()
    {
        // Sleep, fainting, another scene or a push from elsewhere: let go at once.
        if (player == null || !player.isActiveAndEnabled || pose == null || !pose.IsActive || player.HasMovementLockOtherThan(this) || (player.transform.position - stand).sqrMagnitude > 2.2f) { Release(); return; }
        since += Time.unscaledDeltaTime;
        if (rising) return;
        player.transform.rotation = turned;
        pose.Follow(HipsWorld(place));
        if (!pose.IsSeated) return;
        bool wants = !GameplayInput.BlocksMovement && player.ReadWorldMovementDirection().sqrMagnitude > .09f;
        if (!wants) armed = true; // the stick has to be let go once, else a runner would jump up again
        WorldInteractionPrompt.Request(this, player.transform, "E: berdiri", 0f, .9f, GetUp);
        if (wants && armed || PlayerInteractionTarget.PressPrompt(this, KeyCode.E)) GetUp();
    }

    public void GetUp()
    {
        if (Current != this || rising || pose == null) return;
        rising = true; pose.Rise(Up);
    }

    void Release()
    {
        if (Current != this) return;
        Current = null; place = -1; rising = false;
        if (pose != null) pose.End();
        if (player != null) player.ReleaseMovementLock(this);
    }

    void Sway()
    {
        if (swing == null || seen != null && !seen.isVisible) return;
        float wide = Current == this && !rising ? kind == Kind.Hammock ? 7f : 9f : 1.6f;
        angle = Mathf.MoveTowards(angle, wide, Time.deltaTime * 5f);
        swing.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.9f) * angle, 0f, 0f);
    }

    void OnDisable() => Release();
}
