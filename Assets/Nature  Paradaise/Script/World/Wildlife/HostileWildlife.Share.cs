using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Boars and crocodiles on a visit: told by the owner's game, shown in that of the guests (<see cref="WildShare"/>).</summary>
public sealed partial class HostileWildlife
{
    readonly Dictionary<int, Animal> shown = new();

    public static void Report(StringBuilder text)
    {
        if (instance == null) return;
        foreach (Animal a in instance.animals)
            if (WildShare.Tells(a.position)) WildShare.Write(text, 'h', a.quarry.Id, (int)a.species, a.root.position, a.heading, (int)a.state, a.quarry, a.scale, a.basker);
    }

    public static void Follow(WildShare.Note note)
    {
        if (instance == null || instance.self == null || instance.catalog == null) return;
        float now = Time.time;
        var state = (State)note.state;
        if (!instance.shown.TryGetValue(note.id, out Animal a))
        {
            var species = (Species)note.kind;
            a = instance.pools[note.kind].Count > 0 ? instance.pools[note.kind].Pop() : instance.Create(species);
            a.position = a.home = a.target = note.at;
            a.heading = note.heading;
            a.surface = note.at.y;
            a.seed = note.id * 1.7f % 10f;
            a.scale = note.scale;
            a.pace = a.gait = a.slope = 0f;
            a.seenHurt = -100f;
            a.root.localScale = Vector3.one * a.scale;
            a.root.SetPositionAndRotation(note.at, Quaternion.Euler(0f, note.heading, 0f));
            a.root.gameObject.SetActive(true);
            a.mark.gameObject.SetActive(false);
            Begin(a, note.level);
            a.quarry.Lead(note.id);
            Enter(a, state, now);
            instance.shown[note.id] = a;
            instance.animals.Add(a);
        }
        a.told = note.at;
        a.toldHeading = note.heading;
        a.basker = note.special;
        if (a.state != state)
        {
            if (a.species == Species.Crocodile && state == State.Alert && !a.basker) WaterRipples.Emit(note.at, .9f);
            Enter(a, state, now);
        }
        a.quarry.Follow(note);
    }

    public static void Forget(HashSet<int> alive)
    {
        if (instance == null) return;
        for (int i = instance.animals.Count - 1; i >= 0; i--)
        {
            Animal a = instance.animals[i];
            if (alive.Contains(a.quarry.Id)) continue;
            instance.shown.Remove(a.quarry.Id);
            instance.Give(a);
            instance.animals.RemoveAt(i);
        }
    }

    void ShowOwners(float now, float dt)
    {
        foreach (Animal a in animals)
        {
            if (a.quarry.Dead)
            {
                if (a.mark.gameObject.activeSelf) a.mark.gameObject.SetActive(false);
                a.quarry.Carcass(self);
                continue;
            }
            a.pace = WildShare.Glide(ref a.position, ref a.heading, a.told, a.toldHeading, a.pace, dt);
            bool boar = a.species == Species.Boar;
            if (a.quarry.Weak)
            {
                float since = a.stateSince;
                State state = a.state;
                LieDown(a, now, dt);
                a.state = state; a.stateSince = since;
            }
            else if (boar) ShowBoar(a, now, dt);
            else ShowCrocodile(a, now, dt);
            // How deep it lies was decided in the owner's game.
            if (!boar) a.root.SetPositionAndRotation(a.position, Quaternion.Euler(0f, a.heading, 0f));
            UpdateMark(a, now);
        }
    }

    void ShowBoar(Animal a, float now, float dt)
    {
        float t = now - a.stateSince, stride = a.pace < .15f ? 0f : Mathf.Lerp(.35f, 1f, a.pace / 5.5f);
        float head = a.state switch
        {
            State.Idle => 18f + Mathf.Sin(now * .7f + a.seed) * 14f,
            State.Alert => 15f + Mathf.Sin(t * 7f) * 5f,
            State.Attack => 14f,
            State.Recover => 10f + Mathf.Sin(t * 9f) * 3f,
            State.Flee => -4f,
            _ => 5f,
        };
        if (a.rig != null) { a.rig.Kneel = 0f; a.rig.Paw = a.state == State.Alert ? 1f : 0f; }
        a.gait += dt * (2f + stride * 13f);
        a.rig?.Pose(a.gait, stride, head, 0f, 0f, Mathf.Sin(now * 5f + a.seed) * .4f, now * .4f + a.seed);
        Place(a);
    }

    void ShowCrocodile(Animal a, float now, float dt)
    {
        float t = now - a.stateSince, k = Mathf.Clamp01(t / .42f), stride = Mathf.Clamp01(a.pace / 2.5f);
        float jaw = a.state switch
        {
            State.Alert => Mathf.Clamp01((t - .5f) / .3f) * .45f,
            State.Attack => k < .3f ? Mathf.Lerp(.45f, 1f, k / .3f) : k < .75f ? 1f : Mathf.Clamp01(1f - (k - .75f) / .1f),
            State.Chase => .15f,
            _ => 0f,
        };
        float tail = a.state switch
        {
            State.Alert => Mathf.Sin(t * 14f) * .8f,
            State.Attack => Mathf.Sin(t * 30f),
            State.Chase => Mathf.Sin(now * 13f) * .8f,
            State.Return => Mathf.Sin(now * 8f) * .6f,
            _ => Mathf.Sin(now * .7f + a.seed) * .25f,
        };
        if (a.rig != null) a.rig.Kneel = 0f;
        a.gait += dt * (1.5f + stride * 10f);
        a.rig?.Pose(a.gait, stride * .6f, -jaw * 6f, 0f, jaw, tail, now * .3f + a.seed);
    }
}
