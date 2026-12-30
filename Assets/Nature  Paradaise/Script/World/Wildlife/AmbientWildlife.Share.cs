using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>The peaceful animals on a visit: told by the owner's game, shown in that of the guests (<see cref="WildShare"/>).</summary>
public sealed partial class AmbientWildlife
{
    readonly Dictionary<int, Animal> shown = new();

    public static void Report(StringBuilder text)
    {
        if (instance == null) return;
        foreach (Animal a in instance.animals)
        {
            if (!WildShare.Tells(a.position)) continue;
            // The python's bite is played by each game itself, so only where it lies is told.
            Vector3 at = a.root.position - (a.lunge > 0f ? Forward(a) * (a.lunge * a.scale) : Vector3.zero);
            WildShare.Write(text, 'a', a.id, (int)a.species, at, a.heading, (int)a.state, a.quarry, a.scale, false, a.pitch);
        }
    }

    public static void Follow(WildShare.Note note)
    {
        if (instance == null || instance.self == null || instance.catalog == null || instance.Prefab((Species)note.kind) == null) return;
        float now = Time.time;
        var state = (State)note.state;
        if (!instance.shown.TryGetValue(note.id, out Animal a))
        {
            a = instance.pools[note.kind].Count > 0 ? instance.pools[note.kind].Pop() : instance.Create((Species)note.kind);
            a.id = note.id;
            a.position = a.home = a.target = note.at;
            a.heading = note.heading;
            a.seed = note.id * 1.7f % 10f;
            a.scale = note.scale;
            a.sink = a.pitch = a.lunge = a.rear = a.pace = 0f;
            a.root.localScale = Vector3.one * a.scale;
            a.body.localScale = Vector3.one;
            a.body.localPosition = Vector3.zero;
            a.root.SetPositionAndRotation(note.at, Quaternion.Euler(0f, note.heading, 0f));
            a.root.gameObject.SetActive(true);
            a.mark.gameObject.SetActive(false);
            if (a.quarry != null) { Begin(a, note.level); a.quarry.Lead(note.id); }
            Enter(a, state, now);
            instance.shown[note.id] = a;
            instance.animals.Add(a);
        }
        a.told = note.at;
        a.toldHeading = note.heading;
        a.toldPitch = note.extra;
        if (a.state != state) Enter(a, state, now);
        a.quarry?.Follow(note);
    }

    public static void Forget(HashSet<int> alive)
    {
        if (instance == null) return;
        for (int i = instance.animals.Count - 1; i >= 0; i--)
        {
            Animal a = instance.animals[i];
            if (alive.Contains(a.id)) continue;
            instance.shown.Remove(a.id);
            instance.Give(a);
            instance.animals.RemoveAt(i);
        }
    }

    void ShowOwners(float now, float dt)
    {
        foreach (Animal a in animals)
        {
            if (a.quarry != null && a.quarry.Dead)
            {
                if (a.mark.gameObject.activeSelf) a.mark.gameObject.SetActive(false);
                a.quarry.Carcass(self);
                continue;
            }
            a.pace = WildShare.Glide(ref a.position, ref a.heading, a.told, a.toldHeading, a.pace, dt);
            a.pitch = Mathf.Lerp(a.pitch, a.toldPitch, 1f - Mathf.Exp(-9f * dt));
            float t = now - a.stateSince, stride = a.pace < .08f ? 0f : 1f;
            bool weak = a.quarry != null && a.quarry.Weak;
            if (a.rig != null) a.rig.Kneel = weak ? 1f : 0f;
            switch (a.species)
            {
                case Species.Deer:
                case Species.Tapir:
                    bool deer = a.species == Species.Deer;
                    stride *= Mathf.Lerp(.35f, 1f, a.pace / 5f);
                    float head = weak ? 20f + Mathf.Sin(now * 3.2f) * 4f : a.state == State.Flee ? -8f : a.state == State.Idle ? (deer ? 9f : 16f) + Mathf.Sin(now * .6f + a.seed) * (deer ? 9f : 12f) : 4f;
                    a.gait += dt * (2f + stride * (deer ? 14f : 11f));
                    a.rig?.Pose(a.gait, stride, head, 0f, 0f, Mathf.Sin(now * (deer ? 3f : 2f) + a.seed) * (deer ? .3f : .08f), now * .35f + a.seed);
                    Place(a);
                    break;
                case Species.MonitorLizard:
                    stride *= Mathf.Clamp(a.pace / 2.5f, .5f, 1f);
                    a.gait += dt * (1.5f + stride * 9f);
                    a.rig?.Pose(a.gait, stride * .7f, 0f, stride > 0f ? 0f : Mathf.Sin(now * .8f + a.seed) * 12f, 0f, Mathf.Sin(now * (stride > 0f ? 9f : 1.2f) + a.seed) * (stride > 0f ? .7f : .2f), now * .3f + a.seed);
                    break;
                case Species.Python:
                    a.rear = Mathf.MoveTowards(a.rear, a.state is State.Alert or State.Strike ? 1f : 0f, dt * 3f);
                    float k = Mathf.Clamp01(t / .45f);
                    a.lunge = a.state == State.Strike ? (k < .4f ? k / .4f : 1f - (k - .4f) / .6f) * 1.1f : 0f;
                    a.body.localScale = new Vector3(1f, 1f + Mathf.Sin(now * 1.3f + a.seed) * .025f + a.rear * .3f, 1f);
                    break;
                case Species.Heron:
                    a.body.localPosition = a.state == State.Fly ? Vector3.up * (Mathf.Sin(t * 14f) * .08f) : Vector3.zero;
                    break;
            }
            if (a.species is not (Species.Deer or Species.Tapir))
            {
                // How high it floats, dives or flies was decided in the owner's game.
                a.root.SetPositionAndRotation(a.position + Forward(a) * (a.lunge * a.scale), Quaternion.Euler(0f, a.heading, 0f));
                a.body.localRotation = Quaternion.Euler(a.pitch, 0f, 0f);
            }
            UpdateMark(a, now);
        }
    }
}
