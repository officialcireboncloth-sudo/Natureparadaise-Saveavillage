using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// One wilderness for everyone on a visit: the wild animals live in the owner's game only. They appear around every
/// person there and choose whom to run from or go after; a guest's own animals stay away and the owner's are shown in
/// their place, moved by what the owner's game says five times a second. At home again, or on the farm of someone who
/// is away, each game makes its own animals as always.
/// </summary>
public static class WildShare
{
    /// <summary>0: the own wilderness, 1: the owner's, told by the owner's game, 2: that of an owner who is away, made here.</summary>
    public static int World => !CoopSession.IsGuest ? 0 : CoopSession.HostAway ? 2 : 1;
    public static bool Following => World == 1;

    // ---- People ----

    static readonly List<Transform> people = new();
    static readonly List<CoopAvatar> guests = new();

    /// <summary>Everyone outdoors: the player of this game (unless indoors) and the guests.</summary>
    public static List<Transform> Gather(Transform self, bool indoors)
    {
        people.Clear();
        guests.Clear();
        if (!indoors) people.Add(self);
        if (CoopSession.IsHost) CoopSession.GuestsOutside(guests);
        foreach (CoopAvatar guest in guests) people.Add(guest.Feet);
        return people;
    }

    /// <summary>The person nearest to a place; stays with the one it was unless another is clearly nearer.</summary>
    public static Transform Nearest(Vector3 at, Transform before)
    {
        if (people.Count == 0) return null;
        if (people.Count == 1) return people[0];
        Transform best = before;
        float least = float.MaxValue;
        foreach (Transform one in people)
        {
            float d = Distance(one.position, at) - (one == before ? 2f : 0f);
            if (d < least) { least = d; best = one; }
        }
        return best;
    }

    public static float NearestDistance(Vector3 at)
    {
        float least = float.MaxValue;
        foreach (Transform one in people) least = Mathf.Min(least, Distance(one.position, at));
        return least;
    }

    /// <summary>The guest who stands here; null for the player of this game.</summary>
    public static CoopAvatar Guest(Transform feet)
    {
        foreach (CoopAvatar guest in guests) if (guest != null && guest.Feet == feet) return guest;
        return null;
    }

    static float Distance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ---- What the owner's game tells ----

    public sealed class Note
    {
        public int id, kind, state, level;
        public Vector3 at;
        public float heading, health, scale, extra;
        public bool weak, roused, under, special;
    }

    const float Told = 95f;

    /// <summary>Only what a guest could see is worth telling.</summary>
    public static bool Tells(Vector3 at, float range = Told)
    {
        foreach (CoopAvatar guest in guests) if (Distance(guest.Feet.position, at) < range) return true;
        return false;
    }

    public static void Write(StringBuilder text, char herd, int id, int kind, Vector3 at, float heading, int state, Quarry quarry, float scale, bool special = false, float extra = 0f)
    {
        int flags = (quarry != null && quarry.Weak ? 1 : 0) | (quarry != null && quarry.Roused ? 2 : 0) | (quarry != null && quarry.Cover <= 0f ? 4 : 0) | (special ? 8 : 0);
        text.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:0.00}\t{4:0.00}\t{5:0.00}\t{6:0}\t{7}\t{8}\t{9:0}\t{10:0.00}\t{11}\t{12:0.0}\n",
            herd, id, kind, at.x, at.y, at.z, Mathf.Repeat(heading, 360f), state, quarry?.Level ?? 1, quarry?.Health ?? 1f, scale, flags, extra);
    }

    public static string Report(Transform self)
    {
        Gather(self, false);
        var text = new StringBuilder();
        HostileWildlife.Report(text);
        AmbientWildlife.Report(text);
        WolfPack.Report(text);
        SavannaHerds.Report(text);
        return text.ToString();
    }

    static readonly Note note = new();
    static readonly HashSet<int> alive = new();

    /// <summary>The whole list each time: whatever is no longer in it is gone.</summary>
    public static void Read(string payload)
    {
        if (!Following) return;
        alive.Clear();
        foreach (string line in payload.Split('\n'))
        {
            var part = line.Split('\t');
            if (part.Length < 13) continue;
            note.id = int.Parse(part[1], CultureInfo.InvariantCulture);
            note.kind = int.Parse(part[2], CultureInfo.InvariantCulture);
            note.at = new Vector3(F(part[3]), F(part[4]), F(part[5]));
            note.heading = F(part[6]);
            note.state = int.Parse(part[7], CultureInfo.InvariantCulture);
            note.level = int.Parse(part[8], CultureInfo.InvariantCulture);
            note.health = F(part[9]);
            note.scale = F(part[10]);
            int flags = int.Parse(part[11], CultureInfo.InvariantCulture);
            note.weak = (flags & 1) != 0; note.roused = (flags & 2) != 0; note.under = (flags & 4) != 0; note.special = (flags & 8) != 0;
            note.extra = F(part[12]);
            alive.Add(note.id);
            switch (part[0])
            {
                case "h": HostileWildlife.Follow(note); break;
                case "a": AmbientWildlife.Follow(note); break;
                case "w": WolfPack.Follow(note); break;
                case "k": SavannaHerds.Follow(note); break;
            }
        }
        HostileWildlife.Forget(alive);
        AmbientWildlife.Forget(alive);
        WolfPack.Forget(alive);
        SavannaHerds.Forget(alive);
    }

    static float F(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    // ---- Moving what is shown ----

    /// <summary>Eases towards the newest place. Returns how fast that was, smoothed, for the legs.</summary>
    public static float Glide(ref Vector3 at, ref float heading, Vector3 to, float toHeading, float pace, float dt)
    {
        if (dt <= 0f) return pace;
        Vector3 before = at;
        // Too far to have walked: it was somewhere else all along.
        at = (to - at).sqrMagnitude > 100f ? to : Vector3.Lerp(at, to, 1f - Mathf.Exp(-7f * dt));
        heading = Mathf.LerpAngle(heading, toHeading, 1f - Mathf.Exp(-9f * dt));
        return Mathf.Lerp(pace, Mathf.Min(10f, Distance(before, at) / dt), 1f - Mathf.Exp(-8f * dt));
    }
}
