using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// Rounded pillars of stone against the steep faces of the northern wall, some short, some up to the rim, close together.
internal static partial class PulauPrototipe
{
    static void Columns(Transform island, StringBuilder log)
    {
        var random = new System.Random(311); float R() => (float)random.NextDouble();
        var parts = new Dictionary<int, Shape>(); var stands = new List<Vector2>(); int count = 0;
        const float grid = 3.5f;
        for (float y = 40f; y < 440f; y += grid) for (float x = Mathf.Max(20f, wallWest - 70f); x < wallEast + 60f; x += grid)
        {
            Vector2 p = new(x + (R() - .5f) * 3f, y + (R() - .5f) * 3f);
            if (Wall(p, out _) < .3f || coast[p] < 6f || Closed(p) < 7f || Closed(p) > 46f) continue;
            Vector2 down = new(High(p - Vector2.right * 2f) - High(p + Vector2.right * 2f), High(p - Vector2.up * 2f) - High(p + Vector2.up * 2f)); float steep = down.magnitude / (4f * Metre);
            if (steep < 1.25f || down.y < -.2f * down.magnitude) continue; down.Normalize(); // the faces that turn away from the camera stay bare
            Vector2 foot = p, rim = p; for (int k = 0; k < 14 && High(foot) - High(foot + down * 1.2f) > .22f; k++) foot += down * 1.2f; for (int k = 0; k < 14 && High(rim - down * 1.2f) - High(rim) > .22f; k++) rim -= down * 1.2f;
            float low = High(foot), high = High(rim), tall = high - low; if (tall < 2f || Closed(foot) < 5.5f) continue;
            if (Mathf.Abs(Mathf.Abs(foot.x - Pool.x) - 26f) < 9f && foot.y < Pool.y) continue; // the two falls
            float wide = Mathf.Lerp(1.15f, 2.3f, R() * R() + .15f) * Mathf.Lerp(.72f, 1.12f, Mathf.InverseLerp(2f, 10f, tall)); Vector2 middle = foot - down * (wide * .42f / Metre);
            float apart = wide / Metre * 1.02f; if (stands.Any(q => (q - middle).sqrMagnitude < apart * apart)) continue;
            if (Closed(middle + down * wide / Metre) < 4.2f) continue;
            stands.Add(middle); count++;
            float share = Noise(middle, 34f) + .5f * (R() - .5f) > -.12f ? Mathf.Lerp(.86f, 1.02f, R()) : Mathf.Lerp(.42f, .8f, R());
            int part = (int)(middle.x / 110f); if (!parts.TryGetValue(part, out Shape s)) parts[part] = s = new Shape();
            Vector2 lean = (rim - foot) * share * .8f;
            Pillar(s, InWorld(middle, low - 1.5f), InWorld(middle + lean, low + tall * share + .12f), wide, R() * 6f, .72f + .28f * R(), random);
            // A lower one leans against it.
            if (R() < .55f) { Vector2 side = new Vector2(-down.y, down.x) * (R() < .5f ? 1f : -1f), at = middle + side * (wide * .8f / Metre) + down * (wide * .35f / Metre); if (Closed(at) > 5.5f) Pillar(s, InWorld(at, Mathf.Min(High(at), low) - .4f), InWorld(at + lean * .3f, low + Mathf.Min(tall * share * .55f, 3.2f)), wide * .62f, R() * 6f, .72f + .28f * R(), random); }
        }
        var holder = new GameObject("Tiang Tebing").transform; holder.SetParent(island, false);
        foreach (var (part, s) in parts) { var go = s.Put("Tiang_Tebing_" + part, holder, CliffStone(), false); }
        log.AppendLine($"tiang tebing {count}, {parts.Values.Sum(s => s.tri.Count) / 3} segitiga");
    }

    static Material CliffStone()
    {
        string path = Home + "/M_Tiang_Tebing.mat"; var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Granite(true)); UnityEditor.AssetDatabase.CreateAsset(m, path); }
        m.CopyPropertiesFromMaterial(Granite(true)); m.SetFloat("_MossAmount", .36f); m.SetFloat("_Bump", .22f);
        m.SetColor("_Dark", new Color(.72f, .70f, .665f)); m.SetColor("_Light", new Color(.90f, .875f, .83f)); m.SetColor("_Edge", new Color(1.06f, 1.04f, 1f)); m.SetColor("_Moss", new Color(.4f, .56f, .16f)); m.SetColor("_MossLight", new Color(.52f, .68f, .22f));
        UnityEditor.EditorUtility.SetDirty(m); UnityEditor.AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    /// <summary>A chiselled pillar: six or seven flat sides with worn corners, broad at the foot, its top cut off at a slant.</summary>
    static void Pillar(Shape s, Vector3 foot, Vector3 top, float wide, float turn, float own, System.Random random)
    {
        float R() => (float)random.NextDouble(); int corners = R() < .5f ? 6 : 7, sides = corners * 2, first = s.at.Count; Vector3 way = top - foot; float tall = way.magnitude;
        var corner = Enumerable.Range(0, corners).Select(k => { float a = turn + (k + .5f * (R() - .5f)) * Mathf.PI * 2f / corners; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (.9f + .22f * R()); }).ToArray();
        var around = new Vector3[sides]; for (int k = 0; k < corners; k++) { around[k * 2] = Vector3.Lerp(corner[k], corner[(k + 1) % corners], .13f); around[k * 2 + 1] = Vector3.Lerp(corner[k], corner[(k + 1) % corners], .87f); }
        Vector3 slant = new((R() - .5f) * .7f, 0f, .12f + .38f * R()); // the cut looks down to the south, where the camera is
        var shift = new Vector3((R() - .5f) * .16f, 0f, (R() - .5f) * .16f) * wide;
        var rings = new (float h, float r, float open, float worn)[] { (0f, 1.24f, .3f, 0f), (.16f, 1.14f, .8f, .05f), (.55f, 1f, .93f, .12f), (1f - .24f * wide / tall, .84f, 1f, .4f), (1f, .6f, 1f, .8f) };
        for (int i = 0; i < rings.Length; i++) for (int k = 0; k < sides; k++)
        {
            var (h, r, open, worn) = rings[i]; Vector3 at = foot + way * h + around[k] * (wide * r) + (i == 2 ? shift : Vector3.zero); if (i > 2) at += Vector3.up * Vector3.Dot(around[k] * (wide * r), slant);
            s.at.Add(at); s.uv.Add(default); s.tone.Add(new Color(open * own, worn, 0f));
        }
        s.at.Add(top + Vector3.up * .05f); s.uv.Add(default); s.tone.Add(new Color(own, .5f, 0f)); int tip = s.at.Count - 1;
        for (int ring = 0; ring + 1 < rings.Length; ring++) for (int k = 0; k < sides; k++)
        {
            int q = (k + 1) % sides, a = first + ring * sides, b = a + sides; Vector3 inside = foot + way * (rings[ring].h * .5f + rings[ring + 1].h * .5f) - Vector3.up * (ring > 2 ? .8f : 0f);
            s.Face(a + k, b + k, b + q, inside); s.Face(a + k, b + q, a + q, inside);
        }
        for (int k = 0; k < sides; k++) s.Face(tip, first + (rings.Length - 1) * sides + k, first + (rings.Length - 1) * sides + (k + 1) % sides, foot);
    }
}
