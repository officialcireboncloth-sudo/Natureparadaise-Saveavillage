using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Which places the player can sit on, for every kind of chair, bench, hammock and swing on the island (see SeatSpot).
internal static partial class PulauPrototipe
{
    /// <summary>Where the player's knees are.</summary>
    const float SeatHigh = .4f;
    /// <summary>Makes a thing smaller where it stands, with the lights on it.</summary>
    static void Shrink(Transform t, float by)
    {
        Bounds was = Box(t.gameObject); Vector3 from = t.position; t.localScale *= by; Bounds now = Box(t.gameObject); t.position += Vector3.up * (was.min.y - now.min.y); was.Expand(.2f);
        for (int i = 0; i < cosyLights.Count; i++) { var (at, size, real) = cosyLights[i]; if (was.Contains(at)) cosyLights[i] = (t.position + (at - from) * by, size, real); }
    }

    static float grown;
    /// <summary>The size that makes the villagers as tall as the player, measured at their heads.</summary>
    static float Grown
    {
        get
        {
            if (grown > 0f) return grown;
            float Head(string path) { var go = Object.Instantiate(At(path)); go.transform.position = Vector3.zero; go.transform.localScale = Vector3.one * (path == PlayerPath ? go.transform.localScale.x : 1f); var a = go.GetComponentsInChildren<Animator>().FirstOrDefault(x => x.isHuman); float y = a == null ? 0f : a.GetBoneTransform(HumanBodyBones.Head).position.y - Mathf.Min(a.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, a.GetBoneTransform(HumanBodyBones.RightFoot).position.y); Object.DestroyImmediate(go); return y; }
            float player = Head(PlayerPath), villager = Head(Farmpack + "Characters/TFP_Male_Worker_03A.prefab"); grown = player > .3f && villager > .3f ? player / villager : .7f; Debug.Log($"ukuran warga {grown:0.000} (kepala pemain {player:0.00} m, warga {villager:0.00} m)"); return grown;
        }
    }

    static void Seating(Transform island, StringBuilder log)
    {
        var known = new Dictionary<string, (SeatSpot.Kind kind, (float x, float y, float z, float turn)[] seats)>();
        void Know(string name, SeatSpot.Kind kind, params (float, float, float, float)[] seats) => known[name] = (kind, seats);
        const SeatSpot.Kind chair = SeatSpot.Kind.Chair, ground = SeatSpot.Kind.Ground;
        (float, float, float, float) In(float x, float y, float z) => (x, y, z, Mathf.Atan2(-x, -z) * Mathf.Rad2Deg); // looks at the middle
        Know("Kursi_Santai", SeatSpot.Kind.Deck, (0f, .32f, -.1f, 180f)); Know("Ayunan_Jaring", SeatSpot.Kind.Hammock, (.05f, .44f, 0f, 90f)); Know("Ayunan_Pergola", chair, (0f, .53f, -.05f, 180f));
        Know("Meja_Bantal", ground, In(-.95f, .2f, .1f), In(.95f, .2f, .05f), In(0f, .2f, .95f), In(.1f, .2f, -.95f)); Know("Piknik", ground, (.22f, .07f, .2f, 180f), (-.8f, .07f, .3f, 180f));
        Know("Bangku_Batu", chair, (-.4f, .48f, 0f, 180f), (.4f, .48f, 0f, 180f)); Know("Meja_Teh", chair, new[] { 45f, 135f, 225f, 315f }.Select(a => In(Mathf.Sin(a * Mathf.Deg2Rad) * .95f, .54f, Mathf.Cos(a * Mathf.Deg2Rad) * .95f)).ToArray());
        Know("Pojok_Baca", chair, (-.05f, .4f, 0f, 180f)); Know("Meja_Panen", chair, (-.5f, .48f, .7f, 180f), (.5f, .48f, .7f, 180f), (-.5f, .48f, -.7f, 0f), (.5f, .48f, -.7f, 0f)); Know("Kanvas_Lukis", chair, (.15f, .5f, -.95f, 0f));
        Know("Meja_Catur", chair, In(-1f, .56f, 0f), In(1f, .56f, 0f)); Know("Bangku_Pandang", chair, (-.35f, .4f, 0f, 180f), (.35f, .4f, 0f, 180f)); Know("Bangku Laut", chair, (-.35f, .4f, 0f, 180f), (.35f, .4f, 0f, 180f));
        Know("Bangku_Pohon", chair, Enumerable.Range(0, 8).Select(k => { float a = 22.5f + k * 45f; return (Mathf.Sin(a * Mathf.Deg2Rad) * .86f, .475f, Mathf.Cos(a * Mathf.Deg2Rad) * .86f, a); }).ToArray());
        Know("Bangku_Kayu_Apung", chair, (.1f, .51f, 0f, 180f)); Know("Alat Mancing", chair, (-3.3f, .4f, -2.3f, 180f), (3.3f, .4f, -2.3f, 180f));
        Know("TFP_Wooden_Bench_01A", chair, (0f, .59f, -.3f, 90f), (0f, .59f, .3f, 90f)); Know("TFP_Bench_01A", chair, (.08f, .49f, -.4f, 90f), (.08f, .49f, .4f, 90f)); Know("Bangku_Dermaga", chair, (-.85f, .61f, -.14f, 180f), (.85f, .61f, -.14f, 180f));
        Know("Kursi_Pantai", SeatSpot.Kind.Lounger, (-.12f, .58f, -.32f, 90f)); Know("Tikar_Piknik", ground, (.65f, .02f, .15f, 180f));

        foreach (string colour in new[] { "Hijau", "Merah", "Kuning" }) Know("Meja_Payung_" + colour, chair, new[] { 45f, 135f, 225f, 315f }.Select(a => In(Mathf.Sin(a * Mathf.Deg2Rad) * .92f, .4f, Mathf.Cos(a * Mathf.Deg2Rad) * .92f)).ToArray());
        Know("Bangku_Alun", chair, (-.8f, .4f, -.02f, 184f), (0f, .4f, -.02f, 180f), (.8f, .4f, -.02f, 176f)); Know("Tribun", chair, (-.85f, .395f, 0f, 180f), (0f, .395f, 0f, 180f), (.85f, .395f, 0f, 180f)); Know("Bangku_Tim", chair, (-.35f, .4f, .1f, 180f), (.35f, .4f, .1f, 180f));

        int things = 0, places = 0, shrunk = 0;
        foreach (var t in island.GetComponentsInChildren<Transform>().Where(t => t.name == "TFP_Wooden_Stool_01A").ToArray()) { Shrink(t, .82f); shrunk++; }
        foreach (var t in island.GetComponentsInChildren<Transform>())
        {
            if (!known.TryGetValue(t.name, out var k)) continue;
            float wide = k.kind switch { SeatSpot.Kind.Chair => t.name == "Ayunan_Pergola" ? .88f : Mathf.Min(1f, SeatHigh / (k.seats[0].y * t.lossyScale.x)), SeatSpot.Kind.Lounger => Mathf.Min(1f, .43f / (k.seats[0].y * t.lossyScale.x)), SeatSpot.Kind.Ground => 1f, _ => .88f };
            if (wide < .985f) { Shrink(t, wide); shrunk++; }
            var spot = t.gameObject.AddComponent<SeatSpot>(); spot.kind = k.kind;
            if (t.name is "Ayunan_Jaring" or "Ayunan_Pergola")
            {
                bool net = t.name == "Ayunan_Jaring"; var c = new Craft(8); if (net) c.HammockCloth(t.localEulerAngles.y < 180f ? Tone.CoralRed : Tone.RoofTeal, Tone.Cream); else c.SwingBench();
                var part = Made(t, net ? "Jaring" : "Dudukan", c, t.TransformPoint(net ? new Vector3(0f, 1.26f, 0f) : new Vector3(0f, 2.3f, .05f)), t.eulerAngles.y); spot.swing = part.transform; spot.seen = part.GetComponent<Renderer>();
            }
            foreach (var s0 in k.seats) { var s = s0; if (t.name == "TFP_Wooden_Bench_01A" && (Quaternion.Euler(0f, t.eulerAngles.y + 90f, 0f) * Vector3.forward).z > .1f) s.turn = -90f; /* no back: look south, at the road */ Vector3 world = t.position + Quaternion.Euler(0f, t.eulerAngles.y, 0f) * new Vector3(s.x, s.y, s.z) * t.lossyScale.x; spot.seats.Add(new SeatSpot.Seat { at = (spot.swing != null ? spot.swing : t).InverseTransformPoint(world), turn = s.turn }); places++; }
            things++;
        }
        log.AppendLine($"tempat duduk: {things} benda, {places} tempat, {shrunk} dikecilkan");
    }
}
