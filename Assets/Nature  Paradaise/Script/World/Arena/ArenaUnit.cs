using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One of those who fight in the arena (<see cref="ArenaMatch"/>): the player, a computer fighter or an animal. Its HP
/// belongs to the match alone. Opponents carry a <see cref="Quarry"/>, so the player's own weapons, aim and bars work on
/// them as they do in the wild; the player's side has HP of its own.
/// </summary>
public sealed class ArenaUnit
{
    public readonly ArenaMatch match;
    public readonly int team; // 0 = the player's side
    public readonly string name;
    public readonly bool player;
    public readonly int level;
    public WildPet pet;
    public WildKind kind;
    public ArenaFighter fighter;
    public ArenaUnit owner;
    public Transform root;
    public Quarry quarry;
    public float length, height, bite, pause, run, reach;

    float health, most, nextBite, nextLook, landAt = -1f, hurtAt = -100f, side;
    Vector3 lunge;
    ArenaUnit target, struck;
    Vector3 before;
    /// <summary>How it moves now, metres a second.</summary>
    public Vector3 Pace { get; private set; }
    public ArenaUnit Target => fighter != null ? fighter.Foe : target;
    HeadBar bar;
    Transform ring;

    public ArenaUnit(ArenaMatch match, int team, string name, int level, bool player)
    {
        this.match = match; this.team = team; this.name = name; this.level = level; this.player = player;
        side = Random.value < .5f ? -1f : 1f;
    }

    public float Health => quarry != null ? quarry.Health : health;
    public float Most => quarry != null ? quarry.MaxHealth : most;
    public float Share => Mathf.Clamp01(Health / Mathf.Max(1f, Most));
    public bool Out => Health <= 0f;
    public float HurtAt => quarry != null ? quarry.HurtAt : hurtAt;
    /// <summary>An animal that lost is taken away after a few seconds; then this is where it was.</summary>
    public Vector3 At => root != null ? lastAt = root.position : lastAt;
    Vector3 lastAt;
    public Vector3 Centre => At + Vector3.up * (height * .55f);
    public float Radius => player || fighter != null ? .32f : length * .32f;

    /// <summary>hp is the whole amount, for opponents too.</summary>
    public void Arm(float hp)
    {
        most = health = hp;
        before = root.position;
        if (team == 1)
        {
            quarry = new Quarry(root);
            // Quarry adds 14 percent for every level; here the amount is already right.
            quarry.Begin(name, Mathf.Max(1, level), hp / (1f + .14f * (Mathf.Clamp(level, 1, Quarry.MaxLevel) - 1)), length / root.lossyScale.y, height / root.lossyScale.y, 0, 0, 0);
        }
        ring = ArenaMatch.Ring(root, team, Mathf.Max(.55f, length * .55f) * 2f);
    }

    public void Hurt(float damage, ArenaUnit by, Vector3 point)
    {
        if (Out || !match.Fighting) return;
        damage = Mathf.Max(1f, Mathf.Round(damage * Random.Range(.88f, 1.12f)));
        if (quarry != null) quarry.Hit(damage, by.At, point, false);
        else { health = Mathf.Max(0f, health - damage); hurtAt = Time.time; }
        struck = by;
        if (!player) HuntEffects.Flash(root);
        HuntEffects.Stop(point, Vector3.up, new Color(.93f, .83f, .62f));
        HuntSounds.Play(HuntSounds.Kind.Hit, point, player ? .5f : .3f, 1.1f);
        if (player) match.PlayerHurt(damage);
    }

    /// <summary>Everything an animal does; the fighters have <see cref="ArenaFighter"/>.</summary>
    public void Tick(float dt)
    {
        if (root == null) return;
        if (dt > 0f) { Pace = Vector3.Lerp(Pace, Vector3.ClampMagnitude((root.position - before) / dt, 8f), 1f - Mathf.Exp(-8f * dt)); before = root.position; }
        if (ring != null) { ring.position = root.position + Vector3.up * .05f; ring.rotation = Quaternion.identity; }
        if (pet == null || Out || !match.Fighting) return;
        float now = Time.time;
        if (now >= nextLook || target == null || target.Out) { nextLook = now + Random.Range(.5f, .8f); target = match.Prey(this, target, struck); }
        pet.Alert = target != null;
        if (target == null) return;
        Vector3 to = target.At - At; to.y = 0f;
        float far = to.magnitude, touch = Radius + target.Radius + .32f + reach;
        // The bite lands a moment after the lunge began, if the other one is still there.
        if (landAt > 0f && now >= landAt)
        {
            landAt = -1f;
            if (far < touch + .45f) target.Hurt(bite, this, Vector3.Lerp(Centre, target.Centre, .75f));
        }
        if (pet.Body != null)
        {
            lunge = Vector3.MoveTowards(lunge, Vector3.zero, dt * 1.6f);
            pet.Body.localPosition = lunge / Mathf.Max(.01f, root.lossyScale.y);
        }
        Vector3 way = far > .01f ? to / far : root.forward;
        if (far > touch)
        {
            // Not all on one line: they come from their own side and only close in at the end.
            Vector3 go = (way + Vector3.Cross(Vector3.up, way) * (side * .45f * Mathf.InverseLerp(touch, touch + 4f, far)) + match.Apart(this)).normalized;
            float pace = run * Mathf.Lerp(.55f, 1f, Mathf.InverseLerp(touch, touch + 1.5f, far));
            root.position = match.Inside(At + go * (pace * dt), Radius);
            Turn(go, dt, 9f);
            return;
        }
        root.position = match.Inside(At + match.Apart(this) * (run * .35f * dt), Radius);
        Turn(way, dt, 12f);
        if (now < nextBite) return;
        nextBite = now + pause * Random.Range(.9f, 1.2f);
        landAt = now + .18f;
        lunge = Vector3.forward * .32f;
        pet.Bite();
    }

    void Turn(Vector3 way, float dt, float speed)
    {
        if (way.sqrMagnitude > .001f) root.rotation = Quaternion.Slerp(root.rotation, Quaternion.LookRotation(way), 1f - Mathf.Exp(-speed * dt));
    }

    /// <summary>Name and HP over a hurt one of the player's side; opponents show theirs through Quarry.</summary>
    public void Bar(Camera view)
    {
        if (quarry != null || player) return;
        bool show = view != null && !Out && match.Fighting && Time.time - hurtAt < 4f;
        if (!show) { if (Out) bar?.Empty(); else bar?.Hide(); return; }
        bar ??= new HeadBar(true);
        bar.Show(view, At + Vector3.up * (height + .2f), Health, Most, pet != null ? level : 0, name);
    }

    public void Clear()
    {
        bar?.Hide();
        quarry?.End();
        if (ring != null) Object.Destroy(ring.gameObject);
        ring = null;
    }

    public void Fallen()
    {
        if (ring != null) Object.Destroy(ring.gameObject);
        ring = null;
        if (pet != null) pet.Fall();
        HuntSounds.Play(HuntSounds.Kind.Down, Centre, .5f);
        quarry?.End();
        bar?.Empty();
    }
}
