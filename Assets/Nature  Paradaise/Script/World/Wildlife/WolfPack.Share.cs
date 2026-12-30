using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>Wolves on a visit: told by the owner's game, shown in that of the guests (<see cref="WildShare"/>).</summary>
public sealed partial class WolfPack
{
    readonly Dictionary<int, Wolf> shown = new();

    public static void Report(StringBuilder text)
    {
        if (instance == null) return;
        foreach (Pack p in instance.packs)
            foreach (Wolf w in p.wolves)
                if (WildShare.Tells(w.root.position)) WildShare.Write(text, 'w', w.quarry.Id, 0, w.quarry.Dead ? w.root.position : w.position, w.heading, (int)w.state, w.quarry, w.scale, w.leader);
    }

    public static void Follow(WildShare.Note note)
    {
        if (instance == null || instance.self == null || instance.items == null || instance.items.wolf == null) return;
        if (!instance.shown.TryGetValue(note.id, out Wolf w))
        {
            // One crowd is enough: who hunts with whom is the owner's game's business.
            if (instance.packs.Count == 0) instance.packs.Add(new Pack());
            w = instance.Join(instance.packs[0], note.at, note.heading, note.scale, note.special, note.level);
            w.quarry.Lead(note.id);
            instance.shown[note.id] = w;
        }
        w.told = note.at;
        w.toldHeading = note.heading;
        var state = (State)note.state;
        if (w.state != state)
        {
            if (state == State.Crouch) HuntSounds.Play(HuntSounds.Kind.Growl, note.at, .42f, 1.15f);
            Enter(w, state, Time.time, 60f);
        }
        w.quarry.Follow(note);
    }

    public static void Forget(HashSet<int> alive)
    {
        if (instance == null || instance.packs.Count == 0) return;
        List<Wolf> wolves = instance.packs[0].wolves;
        for (int i = wolves.Count - 1; i >= 0; i--)
        {
            if (alive.Contains(wolves[i].quarry.Id)) continue;
            instance.shown.Remove(wolves[i].quarry.Id);
            instance.Give(wolves[i]);
            wolves.RemoveAt(i);
        }
    }

    void ShowOwners(float now, float dt)
    {
        foreach (Pack p in packs)
            foreach (Wolf w in p.wolves)
            {
                if (w.quarry.Dead)
                {
                    if (w.mark.gameObject.activeSelf) w.mark.gameObject.SetActive(false);
                    w.quarry.Carcass(self);
                    continue;
                }
                Vector3 before = w.position;
                float turned = w.heading;
                w.speed = WildShare.Glide(ref w.position, ref w.heading, w.told, w.toldHeading, w.speed, dt);
                w.backwards = w.speed > .3f && Vector3.Dot(w.position - before, Forward(w)) < 0f;
                w.turned = Mathf.DeltaAngle(turned, w.heading) / dt;
                w.lean = Mathf.Lerp(w.lean, Mathf.Clamp(-w.turned * .035f * Mathf.Clamp01(w.speed / 2.5f), -11f, 11f), 1f - Mathf.Exp(-9f * dt));
                w.hop = w.state == State.Leap ? Mathf.Sin(Mathf.Clamp01((now - w.since) / LeapSeconds) * Mathf.PI) * .55f : Mathf.MoveTowards(w.hop, 0f, dt * 2f);
                Settle(w);
                Animate(w, dt);
                Mark(w, now);
            }
    }
}
