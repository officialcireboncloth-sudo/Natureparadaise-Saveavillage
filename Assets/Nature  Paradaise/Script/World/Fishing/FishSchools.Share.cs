using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>Fish on a visit: every game finds the same spots in the water; where each fish swims, flees and jumps is told by the owner's game.</summary>
public sealed partial class FishSchools
{
    const float Told = 38f;
    const int GuestActive = 30; // more than this many fish around one guest are left out
    const int Hidden = 1, Jumped = 2;

    readonly Dictionary<int, Spot> byId = new();
    readonly HashSet<int> toldNow = new();
    int shownWorld;

    void Changeover()
    {
        if (shownWorld == WildShare.World) return;
        shownWorld = WildShare.World;
        foreach (Spot spot in active) Despawn(spot);
        active.Clear();
        nextRefresh = 0f;
    }

    public static void Report(StringBuilder text)
    {
        if (instance == null || instance.scanning) return;
        float now = Time.time;
        foreach (Spot spot in instance.active)
        {
            if (!WildShare.Tells(spot.home, Told)) continue;
            text.Append("f\t").Append(spot.id.ToString(CultureInfo.InvariantCulture));
            foreach (Fish fish in spot.fish)
            {
                Vector3 from = fish.position - spot.home;
                int flags = (fish.hiddenUntil > now ? Hidden : 0) | (fish.jumpStart >= 0f ? Jumped : 0);
                text.Append('\t').Append(Mathf.RoundToInt(from.x * 100f)).Append(',').Append(Mathf.RoundToInt(from.z * 100f)).Append(',')
                    .Append(Mathf.RoundToInt(Mathf.Repeat(fish.heading, 360f))).Append(',').Append(flags);
            }
            text.Append('\n');
        }
    }

    public static void BeginRead() { if (instance != null) instance.toldNow.Clear(); }

    public static void Follow(string[] part)
    {
        if (instance == null || instance.scanning || !instance.byId.TryGetValue(int.Parse(part[1]), out Spot spot) || part.Length - 2 != spot.count) return;
        instance.toldNow.Add(spot.id);
        bool fresh = !spot.Active;
        if (fresh) { instance.Spawn(spot); instance.active.Add(spot); }
        float now = Time.time;
        for (int i = 0; i < spot.count; i++)
        {
            var n = part[i + 2].Split(',');
            Fish fish = spot.fish[i];
            Vector3 to = spot.home + new Vector3(int.Parse(n[0]) * .01f, 0f, int.Parse(n[1]) * .01f);
            float since = now - fish.toldAt;
            fish.drift = fresh || since > 1.5f || since < .05f ? Vector3.zero : Vector3.ClampMagnitude((to - fish.told) / since, 4f);
            fish.told = to;
            fish.toldAt = now;
            fish.toldHeading = int.Parse(n[2]);
            int flags = int.Parse(n[3]);
            if (fresh) { fish.position = to; fish.heading = fish.toldHeading; }
            if ((flags & Hidden) != 0) fish.hiddenUntil = Mathf.Max(fish.hiddenUntil, now + 1f);
            if ((flags & Jumped) != 0 && now > fish.splashedAt + 1.5f)
            {
                fish.splashedAt = now;
                Splash(to, .6f, instance.player != null && Flat(instance.player.position - to) < 18f);
            }
        }
    }

    public static void EndRead()
    {
        if (instance == null) return;
        for (int i = instance.active.Count - 1; i >= 0; i--)
            if (!instance.toldNow.Contains(instance.active[i].id)) { Despawn(instance.active[i]); instance.active.RemoveAt(i); }
    }

    /// <summary>Swims on in the direction it was last seen going, so three messages a second look like one movement.</summary>
    void Trail(Fish fish, float dt)
    {
        if (!Visible(fish, Time.time)) return;
        Vector3 to = fish.told + fish.drift * Mathf.Min(Time.time - fish.toldAt, .6f);
        fish.position = Vector3.Lerp(fish.position, to, 1f - Mathf.Exp(-5f * dt));
        fish.heading = Mathf.LerpAngle(fish.heading, fish.toldHeading, 1f - Mathf.Exp(-5f * dt));
        float sway = Mathf.Sin(Time.time * (fish.drift.magnitude > 1f ? 16f : 6f) + fish.length * 10f) * 6f;
        fish.visual.SetPositionAndRotation(new Vector3(fish.position.x, fish.spot.home.y + .03f, fish.position.z), Quaternion.Euler(0f, fish.heading + sway, 0f));
    }

    static void Splash(Vector3 at, float size, bool sound)
    {
        FarmActionEffects.Burst(FarmEffect.FishCast, at, sound: sound);
        WaterRipples.Emit(at, size);
    }

    /// <summary>A guest has this one on the line.</summary>
    public static void TakenByGuest(int id, int index)
    {
        if (instance == null || !instance.byId.TryGetValue(id, out Spot spot) || !spot.Active || index < 0 || index >= spot.fish.Length) return;
        spot.fish[index].hiddenUntil = Time.time + 25f;
    }

    static float Same(int id, int i) => (Hash(id * 31 + 7, i * 57 + 3) & 0xFFFF) / 65535f;
}
