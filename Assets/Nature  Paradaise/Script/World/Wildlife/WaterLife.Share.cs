using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Crabs and frogs on a visit: the owner's game leads them, also around its guests, and a guest sees those. Reeds and lily pads are the same everywhere by themselves.</summary>
public sealed partial class WaterLife
{
    const float Told = 45f;
    const int Hidden = 1, Digging = 2, Hopping = 4, Swimming = 8;

    readonly Dictionary<(int, int, int), Creature> owners = new();
    readonly HashSet<(int, int, int)> toldNow = new();
    readonly List<(int, int, int)> gone = new();
    int shownWorld;

    public static void Report(StringBuilder text)
    {
        if (instance == null) return;
        foreach (Patch patch in instance.patches.Values)
            foreach (Creature c in patch.creatures)
            {
                if (!WildShare.Tells(c.position, Told)) continue;
                int flags = (c.hiddenUntil > Time.time ? Hidden : 0) | (c.sinkStart >= 0f ? Digging : 0) | (c.hopStart >= 0f ? Hopping : 0) | (c.swimming ? Swimming : 0);
                Vector3 at = c.hopStart >= 0f ? c.hopTo : c.position;
                text.AppendFormat(CultureInfo.InvariantCulture, "c\t{0}\t{1}\t{2}\t{3:0.00}\t{4:0.00}\t{5:0.00}\t{6:0}\t{7:0.00}\t{8}\n",
                    c.cellX, c.cellZ, (int)c.kind, at.x, at.y, at.z, Mathf.Repeat(c.heading, 360f), c.root.localScale.x, flags);
            }
    }

    public static void BeginRead() { if (instance != null) instance.toldNow.Clear(); }

    public static void Follow(string[] part)
    {
        if (instance == null || part.Length < 10) return;
        var key = (int.Parse(part[1]), int.Parse(part[2]), int.Parse(part[3]));
        var kind = (Kind)key.Item3;
        if (kind != Kind.Crab && kind != Kind.Frog) return;
        Vector3 at = new(F(part[4]), F(part[5]), F(part[6]));
        float heading = F(part[7]);
        int flags = int.Parse(part[9]);
        instance.toldNow.Add(key);
        if (!instance.owners.TryGetValue(key, out Creature c))
        {
            GameObject go = instance.Take(kind, 0);
            go.transform.localScale = Vector3.one * F(part[8]);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, heading, 0f));
            instance.owners[key] = c = new Creature { kind = kind, root = go.transform, position = at, heading = heading, seed = key.Item1 * .7f };
            instance.counts[kind]++;
        }
        c.swimming = (flags & Swimming) != 0;
        bool hidden = (flags & Hidden) != 0;
        if (hidden && c.root.gameObject.activeSelf)
        {
            if (kind == Kind.Frog) WaterRipples.Emit(c.position, .45f); // it dived
            c.root.gameObject.SetActive(false);
        }
        else if (!hidden && !c.root.gameObject.activeSelf)
        {
            c.root.gameObject.SetActive(true);
            c.position = at;
            c.sinkStart = -1f;
        }
        if ((flags & Digging) != 0 && c.sinkStart < 0f) c.sinkStart = Time.time;
        if ((flags & Hopping) != 0 && c.hopStart < 0f && (at - c.position).sqrMagnitude > .01f) BeginHop(c, at, Time.time);
        c.home = at;
        c.toHeading = heading;
    }

    public static void EndRead()
    {
        if (instance == null) return;
        instance.gone.Clear();
        foreach (var key in instance.owners.Keys) if (!instance.toldNow.Contains(key)) instance.gone.Add(key);
        foreach (var key in instance.gone)
        {
            instance.Give(instance.owners[key].kind, instance.owners[key].root.gameObject);
            instance.owners.Remove(key);
        }
    }

    void ForgetOwners()
    {
        foreach (Creature c in owners.Values) Give(c.kind, c.root.gameObject);
        owners.Clear();
    }

    void ShowOwners(float now, float dt)
    {
        foreach (Creature c in owners.Values)
        {
            if (!c.root.gameObject.activeSelf) continue;
            if (c.sinkStart >= 0f)
            {
                c.root.position = c.position + Vector3.down * (.16f * Mathf.Clamp01((now - c.sinkStart) / .6f));
                continue;
            }
            if (Hop(c, now)) continue;
            c.pace = WildShare.Glide(ref c.position, ref c.heading, c.home, c.toHeading, c.pace, dt);
            bool moving = c.pace > .12f;
            float step = moving ? Mathf.Sin(now * 28f + c.seed) : 0f;
            if (c.kind == Kind.Crab) c.root.SetPositionAndRotation(c.position + Vector3.up * (Mathf.Abs(step) * .012f), Quaternion.Euler(0f, c.heading, step * 5f));
            else c.root.SetPositionAndRotation(c.position, Quaternion.Euler(c.swimming && c.pace > .35f ? step * 6f : 0f, c.heading, 0f));
        }
    }

    static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);
}
