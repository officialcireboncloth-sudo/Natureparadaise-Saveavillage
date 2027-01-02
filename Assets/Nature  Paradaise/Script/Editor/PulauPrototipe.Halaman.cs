using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// The yard of the player's house: the square hedge, the sell box of plain matt boards and the letter box in a pillar of bricks.
internal static partial class PulauPrototipe
{
    /// <summary>A square hedge that is open in front, with two posts of timber.</summary>
    static void YardHedge(Transform parent, StringBuilder log)
    {
        var c = new Craft(77); var go = new GameObject("Pagar Tanaman Rumah", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); var line = new List<Vector3>(); var flat = new List<Vector2>();
        // From the right post round the back to the left one; the corners are a little rounded, as shears leave them.
        Rect h = HomeYard; const float soft = 3.2f; var all = new List<Vector2> { new(HouseDoor.x + 9f, h.yMax) }; foreach (var (x, y, from) in new[] { (h.xMax - soft, h.yMax - soft, 90f), (h.xMax - soft, h.yMin + soft, 0f), (h.xMin + soft, h.yMin + soft, -90f), (h.xMin + soft, h.yMax - soft, -180f) }) for (int k = 0; k <= 4; k++) { float w = (from - k * 22.5f) * Mathf.Deg2Rad; all.Add(new Vector2(x + Mathf.Cos(w) * soft, y + Mathf.Sin(w) * soft)); } all.Add(new(HouseDoor.x - 9f, h.yMax));
        foreach (Vector2 p in Even(all, 2.6f)) { flat.Add(p); line.Add(InWorld(p, High(p))); }
        c.Hedge(line); c.Gate(line[0], line[0] - line[1], 0); c.Gate(line[^1], line[^1] - line[^2], 0);
        // A few white and pink blossoms in the green.
        var r = new System.Random(12); for (int i = 2; i < line.Count - 2; i++) if (r.NextDouble() < .55) { float x = (float)r.NextDouble() - .5f; Vector3 way = (line[i + 1] - line[i]).normalized, side = Vector3.Cross(Vector3.up, way) * (x < 0f ? -1f : 1f); c.Ball(line[i] + side * .42f + Vector3.up * (.35f + .5f * (float)r.NextDouble()), .055f, r.NextDouble() < .6 ? Tone.White : Tone.Pink, 5, .8f); c.Ball(line[i] + way * .2f + side * .2f + Vector3.up * 1.03f, .05f, Tone.White, 5, .8f); }
        for (int k = 0; k + 1 < line.Count; k += 4)
        {
            Vector3 p = line[k], q = line[Mathf.Min(k + 4, line.Count - 1)]; if ((q - p).magnitude < .2f) continue; var stop = new GameObject("Batas"); stop.transform.SetParent(go.transform, false); stop.transform.SetPositionAndRotation((p + q) * .5f + Vector3.up * .6f, Quaternion.LookRotation(new Vector3(q.x - p.x, 0f, q.z - p.z)));
            stop.AddComponent<BoxCollider>().size = new Vector3(.65f, 1.6f, new Vector2(q.x - p.x, q.z - p.z).magnitude + .1f);
        }
        go.GetComponent<MeshFilter>().sharedMesh = c.Keep("Pagar_Melingkar"); go.GetComponent<MeshRenderer>().sharedMaterial = homePaint; fences.AddRange(flat); log.AppendLine($"pagar rumah {line.Count} titik");
    }

    static GameObject Part(Transform parent, string name, Craft c, string keep) { var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = c.Keep(keep); go.GetComponent<MeshRenderer>().sharedMaterial = homePaint; return go; }
    static void Hide(GameObject go) { foreach (var l in go.GetComponentsInChildren<LODGroup>(true)) l.enabled = false; foreach (var m in go.GetComponentsInChildren<Renderer>(true)) m.enabled = false; }

    /// <summary>The sell box: dry boards between four posts, with a lid that opens towards the back. The game's box keeps its work.</summary>
    static void Wooden(GameObject box)
    {
        Hide(box); var show = box.GetComponentInChildren<ShippingBinPresentation>(true); var body = new GameObject("Rupa Kotak Jual").transform; body.SetParent(box.transform, false); body.localPosition = Vector3.zero;
        const float half = .74f, deep = .42f, tall = .68f; var c = new Craft(21); c.Box(new Vector3(0f, .1f, 0f), Vector3.right * (half - .03f), Vector3.up * .03f, Vector3.forward * (deep - .03f), Tone.Brown, .6f);
        foreach (int s in new[] { -1, 1 })
        {
            for (int k = 0; k < 4; k++) { float y = .15f + k * .145f; c.Box(new Vector3(0f, y, s * deep), Vector3.right * (half - .05f), Vector3.up * .066f, Vector3.forward * .025f, Tone.Plank, .24f + .14f * c.R()); c.Box(new Vector3(s * half, y, 0f), Vector3.right * .025f, Vector3.up * .066f, Vector3.forward * (deep - .04f), Tone.Plank, .26f + .14f * c.R()); }
            foreach (int f in new[] { -1, 1 }) c.Beam(new Vector3(s * half, -.06f, f * deep), new Vector3(s * half, tall + .02f, f * deep), .12f, .12f, Vector3.forward * f, Tone.Timber, .32f);
        }
        // A painted coin on the front, so that one sees what the box is for.
        c.Box(new Vector3(0f, .37f, deep + .035f), Vector3.right * .2f, Vector3.up * .15f, Vector3.forward * .015f, Tone.Timber, .2f); for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f, b = (i + 1) * Mathf.PI / 6f; c.Face(Vector3.forward, Tone.Mustard, (new Vector3(0f, .37f, deep + .056f), .2f), (new Vector3(Mathf.Cos(a) * .1f, .37f + Mathf.Sin(a) * .1f, deep + .056f), .3f), (new Vector3(Mathf.Cos(b) * .1f, .37f + Mathf.Sin(b) * .1f, deep + .056f), .3f)); }
        Part(body, "Badan", c, "Kotak_Jual_Badan");
        var hinge = new GameObject("Engsel").transform; hinge.SetParent(body, false); hinge.localPosition = new Vector3(0f, tall + .02f, -deep); var l = new Craft(22);
        for (int k = 0; k < 4; k++) l.Box(new Vector3(0f, .035f + (k == 1 || k == 2 ? .012f : 0f), .03f + k * .235f), Vector3.right * (half + .07f), Vector3.up * .035f, Vector3.forward * .113f, Tone.Plank, .2f + .13f * l.R()); foreach (int s in new[] { -1, 1 }) l.Box(new Vector3(s * .5f, .09f, deep), Vector3.right * .05f, Vector3.up * .025f, Vector3.forward * (deep + .02f), Tone.Timber, .3f); l.Box(new Vector3(0f, .03f, deep * 2f + .09f), Vector3.right * .11f, Vector3.up * .02f, Vector3.forward * .035f, Tone.Rope, .3f);
        Part(hinge, "Tutup", l, "Kotak_Jual_Tutup"); if (show != null) Set(show, s => s.FindProperty("lidPivot").objectReferenceValue = hinge);
    }

    /// <summary>The letter box: a pillar of red bricks under a small roof, a door for the letters and a flag that stands up when there is post.</summary>
    static void Bricked(GameObject post)
    {
        Hide(post); var mail = post.GetComponentInChildren<Mailbox>(true); var body = new GameObject("Rupa Kotak Surat").transform; body.SetParent(post.transform, false); var c = new Craft(31); const float w = .29f, tall = 1.16f;
        c.Box(new Vector3(0f, tall * .5f, 0f), Vector3.right * (w - .025f), Vector3.up * tall * .5f, Vector3.forward * (w - .025f), Tone.Wall, .5f); c.Box(new Vector3(0f, .05f, 0f), Vector3.right * (w + .07f), Vector3.up * .09f, Vector3.forward * (w + .07f), Tone.Stone, .35f);
        int rows = 11; float high = (tall - .15f) / rows; for (int row = 0; row < rows; row++) for (int k = 0; k < 4; k++)
        {
            Quaternion q = Quaternion.Euler(0f, k * 90f, 0f); Vector3 n = q * Vector3.forward, x = q * Vector3.right; float from = -w, y = .15f + (row + .5f) * high; bool shift = (row + k) % 2 == 0; float[] parts = shift ? new[] { .5f, .5f } : new[] { .25f, .5f, .25f };
            foreach (float part in parts) { float wide = part * w * 2f; c.Box(n * (w - .012f) + x * (from + wide * .5f) + Vector3.up * y, x * (wide * .5f - .008f), Vector3.up * (high * .5f - .008f), n * .02f, c.R() < .7f ? Tone.Clay : Tone.RoofRed, .2f + .25f * c.R()); from += wide; }
        }
        c.Box(new Vector3(0f, tall + .03f, 0f), Vector3.right * (w + .06f), Vector3.up * .035f, Vector3.forward * (w + .06f), Tone.Stone, .25f);
        foreach (int s in new[] { -1, 1 }) { Vector3 low = new(s * (w + .13f), tall + .07f, 0f), top = new(0f, tall + .34f, 0f), up = new Vector3(s * .27f, w + .1f, 0f).normalized; c.Box((low + top) * .5f, (top - low) * .5f, up * .025f, Vector3.forward * (w + .1f), Tone.RoofStraw, .25f); foreach (int f in new[] { -1, 1 }) c.Face(Vector3.forward * f, Tone.Cream, (new Vector3(-w, tall + .06f, f * w), .3f), (new Vector3(w, tall + .06f, f * w), .3f), (new Vector3(0f, tall + .31f, f * w), .2f)); }
        c.Beam(new Vector3(0f, tall + .36f, -w - .11f), new Vector3(0f, tall + .36f, w + .11f), .08f, .06f, Vector3.up, Tone.Timber);
        const float mid = .83f, front = w + .012f; c.Box(new Vector3(0f, mid, front), Vector3.right * .2f, Vector3.up * .17f, Vector3.forward * .02f, Tone.Timber, .3f); c.Box(new Vector3(0f, mid, front + .012f), Vector3.right * .16f, Vector3.up * .13f, Vector3.forward * .012f, Tone.Coffee, .8f); Part(body, "Badan", c, "Kotak_Surat_Badan");
        // The flap hangs at its lower edge and falls open to the front.
        var flap = new GameObject("Pintu").transform; flap.SetParent(body, false); flap.localPosition = new Vector3(0f, mid - .13f, front + .03f); var d = new Craft(32); d.Box(new Vector3(0f, .13f, 0f), Vector3.right * .158f, Vector3.up * .128f, Vector3.forward * .014f, Tone.RoofTeal, .25f); d.Box(new Vector3(0f, .19f, .018f), Vector3.right * .09f, Vector3.up * .014f, Vector3.forward * .006f, Tone.Dark, .7f); d.Ball(new Vector3(0f, .07f, .025f), .02f, Tone.Brass, 6, 1f); Part(flap, "Daun Pintu", d, "Kotak_Surat_Pintu");
        var flag = new GameObject("Bendera").transform; flag.SetParent(body, false); flag.localPosition = new Vector3(w + .03f, .78f, .08f); var g = new Craft(33); g.Ball(Vector3.zero, .03f, Tone.Brass, 6, 1f); g.Beam(Vector3.zero, new Vector3(0f, .34f, 0f), .028f, .02f, Vector3.right, Tone.Timber); g.Box(new Vector3(0f, .28f, .075f), Vector3.right * .01f, Vector3.up * .055f, Vector3.forward * .075f, Tone.Red, .2f); Part(flag, "Kain", g, "Kotak_Surat_Bendera");
        if (mail != null) Set(mail, s => { s.FindProperty("door").objectReferenceValue = flap; s.FindProperty("flag").objectReferenceValue = flag; s.FindProperty("doorOpenEuler").vector3Value = new Vector3(80f, 0f, 0f); s.FindProperty("flagRaisedEuler").vector3Value = Vector3.zero; s.FindProperty("flagLoweredEuler").vector3Value = new Vector3(95f, 0f, 0f); });
    }
}
