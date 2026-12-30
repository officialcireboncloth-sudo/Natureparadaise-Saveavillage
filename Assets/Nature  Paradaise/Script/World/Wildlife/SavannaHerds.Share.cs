using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>The savanna herds on a visit: told by the owner's game, shown in that of the guests (<see cref="WildShare"/>).</summary>
public sealed partial class SavannaHerds
{
    readonly Dictionary<int, (Group group, Member member)> shown = new();

    public static void Report(StringBuilder text)
    {
        if (instance == null) return;
        for (int i = 0; i < instance.groups.Count; i++)
            foreach (Member m in instance.groups[i].members)
                if (WildShare.Tells(m.body.position)) WildShare.Write(text, 'k', m.id, i * 100 + m.look, m.body.position, m.body.eulerAngles.y, (int)m.clip, null, m.size);
    }

    public static void Follow(WildShare.Note note)
    {
        int herd = note.kind / 100, look = note.kind % 100;
        if (instance == null || herd >= instance.groups.Count) return;
        Group g = instance.groups[herd];
        if (!instance.shown.TryGetValue(note.id, out var found))
        {
            if (look >= g.herd.prefabs.Count) return;
            Member m = instance.Join(g, look, note.at, note.heading, note.scale);
            if (m == null) return;
            m.id = note.id;
            instance.shown[note.id] = found = (g, m);
        }
        found.member.told = note.at;
        found.member.toldHeading = note.heading;
        found.member.clip = (Clip)note.state;
    }

    public static void Forget(HashSet<int> alive)
    {
        if (instance == null) return;
        List<int> gone = null;
        foreach (int id in instance.shown.Keys) if (!alive.Contains(id)) (gone ??= new List<int>()).Add(id);
        if (gone == null) return;
        foreach (int id in gone)
        {
            var (group, member) = instance.shown[id];
            instance.shown.Remove(id);
            group.members.Remove(member);
            Discard(member);
        }
    }

    void ShowOwners(float dt)
    {
        if (dt <= 0f) return;
        foreach (Group g in groups)
            foreach (Member m in g.members)
            {
                Vector3 at = m.body.position;
                m.speed = WildShare.Glide(ref at, ref m.heading, m.told, m.toldHeading, m.speed, dt);
                m.body.SetPositionAndRotation(at, Quaternion.Euler(0f, m.heading, 0f));
                Animate(g.herd, m, dt);
            }
    }
}
