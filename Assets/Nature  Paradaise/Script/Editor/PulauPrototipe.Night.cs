using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// What shines at night: lamps, torches, the fire, strings of small lights on the square and the windows of the houses.
internal static partial class PulauPrototipe
{
    static readonly List<GameObject> houses = new();
    static readonly List<Vector3> beads = new(); // small lights on the strings of flags

    static readonly Color Lamplight = new(1f, .74f, .42f), Firelight = new(1f, .5f, .16f);

    /// <summary>Glass on each building that is told by the hue of its picture: from, to, least saturation, least brightness.</summary>
    static readonly (string house, Vector4 glass)[] Panes =
    {
        ("RumahEmbun", new(.45f, .68f, .1f, .12f)), ("Rumah_Nelayan", new(2f, 2f, 1f, 1f)),
    };

    static void Night(Transform island, StringBuilder log)
    {
        var root = new GameObject("Cahaya Malam").transform; root.SetParent(island, false); Physics.SyncTransforms();
        var s = new Glow(); int lights = 0;
        void Lamp(Transform at, Vector3 p, Color color, float strength, float range)
        {
            var go = new GameObject("Cahaya"); go.transform.SetParent(at, true); go.transform.position = p; var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.intensity = strength; l.range = range; l.shadows = LightShadows.None; l.enabled = false;
        }
        foreach (var t in island.GetComponentsInChildren<Transform>(true).ToArray())
        {
            Vector3 up = t.position + Vector3.up * t.lossyScale.y;
            if (t.name == "Lampu_Kembar" || t.name == "Lampu_Laut" || t.name.StartsWith("Lampu_Desa"))
            {
                bool large = t.name == "Lampu_Kembar"; var glass = LampGlass(t.name).Select(g => t.TransformPoint(g)).ToArray(); Vector3 mid = glass.Aggregate(Vector3.zero, (a, b) => a + b) / glass.Length; Lamp(t, mid + Vector3.back * .3f, Lamplight, large ? 1.6f : 1.35f, large ? 10f : 8f);
                foreach (Vector3 g in glass) { s.Disc(g, .3f, Lamplight, 1f, 0f); s.Disc(g, 1.15f, Lamplight, .32f, 0f); } s.Pool(Down(mid - Vector3.up * .5f), large ? 3.8f : 3.3f, Lamplight, .34f, 0f); lights++;
            }
            else if (t.name == "Obor_Pantai") { Lamp(t, t.position + Vector3.up * 2f, Firelight, 1.3f, 7f); Vector3 g = t.position + Vector3.up * 1.95f; s.Disc(g, .3f, Firelight, 1f, 1f); s.Disc(g, 1.2f, Firelight, .38f, 1f); s.Pool(Down(t.position + Vector3.up * 1.4f), 2.6f, Firelight, .3f, 1f); }
            else if (t.name == "Mercusuar") { Vector3 g = t.position + Vector3.up * LampHigh; Lamp(t, g + Vector3.back * 1.2f, Lamplight, 2.4f, 13f); s.Disc(g, .5f, Lamplight, 1f, 0f); s.Disc(g, 2.4f, Lamplight, .5f, 0f); s.Disc(g, 6f, Lamplight, .16f, 0f); s.Pool(Down(t.position + Vector3.back * 1.5f + Vector3.up * 1.5f), 4f, Lamplight, .3f, 0f); }
            else if (t.name == "Api_Unggun") { Lamp(t, t.position + Vector3.up * 1f, Firelight, 2.2f, 10f); Vector3 g = t.position + Vector3.up * .45f; s.Disc(g, .6f, Firelight, 1f, 1f); s.Disc(g, 2.4f, Firelight, .4f, 1f); s.Pool(Down(t.position + Vector3.up * .8f), 4.6f, Firelight, .42f, 1f); }
            else if (t.name.StartsWith("Lampu_Taman") && t.GetComponent<LODGroup>() != null) { Bounds b = Box(t.gameObject); Vector3 g = new(b.center.x, Mathf.Lerp(b.min.y, b.max.y, .74f), b.center.z); Lamp(t, g + Vector3.back * .2f + Vector3.up * .3f, Lamplight, 1f, 6f); s.Disc(g, .24f, Lamplight, .9f, 0f); s.Disc(g, .85f, Lamplight, .34f, 0f); s.Pool(Down(t.position + Vector3.up), 2.4f, Lamplight, .3f, 0f); }
        }
        // Lamps that came with a light of their own: the wooden street lamps and those on the bridges.
        foreach (var l in island.GetComponentsInChildren<Light>(true).Where(l => l.type != LightType.Directional && l.name != "Cahaya"))
        {
            s.Disc(l.transform.position, .26f, Lamplight, 1f, 0f); s.Disc(l.transform.position, 1.05f, Lamplight, .34f, 0f); s.Pool(Down(l.transform.position - Vector3.up * .5f), 3.3f, Lamplight, .32f, 0f); lights++;
        }
        foreach (var (at, size, real) in cosyLights) { if (size < 0f) { if (real) Lamp(root, at, Lamplight, 1.5f, 7f); else { s.Disc(at, -size * .5f, Lamplight, .55f, 0f); s.Pool(Down(at), -size * 3.4f, Lamplight, .2f, 0f); } lights++; continue; } if (real) Lamp(root, at + Vector3.back * .3f, Lamplight, 1f, 6f); s.Disc(at, size * .45f, Lamplight, .9f, 0f); s.Disc(at, size * 1.7f, Lamplight, .32f, 0f); s.Pool(Down(at), 1.4f + size * 1.6f, Lamplight, .28f, 0f); lights++; }
        foreach (Vector3 b in beads) { s.Disc(b, .075f, Lamplight, 1f, 0f); s.Disc(b, .28f, Lamplight, .3f, 0f); }

        // Windows.
        var shown = new List<Renderer>(); int panes = 0;
        foreach (var house in houses)
        {
            Bounds b = Box(house); Vector3 door = new(b.center.x, house.transform.position.y + 2f, b.min.z - .2f); Lamp(house.transform, door, Lamplight, 1.3f, 7f); s.Pool(Down(door), 2.8f, Lamplight, .3f, 0f);
            Vector4 glass = new(.47f, .595f, .1f, .12f); foreach (var p in Panes) if (house.name.StartsWith(p.house)) glass = p.glass;
            var parts = new Dictionary<Material, (List<Vector3> at, List<Vector2> uv)>();
            foreach (var r in house.GetComponentsInChildren<MeshRenderer>())
            {
                var lod = r.GetComponentInParent<LODGroup>(); if (lod != null && !lod.GetLODs()[0].renderers.Contains(r)) continue;
                var mesh = r.GetComponent<MeshFilter>().sharedMesh; if (mesh == null) continue;
                using var open = MeshUtility.AcquireReadOnlyMeshData(mesh); var data = open[0]; int n = data.vertexCount;
                using var at = new Unity.Collections.NativeArray<Vector3>(n, Unity.Collections.Allocator.TempJob); data.GetVertices(at);
                using var uv = new Unity.Collections.NativeArray<Vector2>(n, Unity.Collections.Allocator.TempJob); if (data.HasVertexAttribute(VertexAttribute.TexCoord0)) data.GetUVs(0, uv);
                for (int k = 0; k < data.subMeshCount && k < r.sharedMaterials.Length; k++)
                {
                    Material m = r.sharedMaterials[k]; if (m == null || m.name.StartsWith("M_Atap") || m.name == "M_Rumah_Desa" || new[] { "Trim", "Roof", "Iron", "Sign", "Tackle", "Letter", "Stone", "Timber", "Wall", "Plaster", "Wood", "Leaves", "Foliage" }.Any(m.name.Contains)) continue;
                    var picture = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null; Color plain = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    bool all = m.HasProperty("_Surface") && m.GetFloat("_Surface") > .5f || m.name.Contains("Window") || m.name.Contains("Lantern") || m.name == "NP_CozyGlow_01"; Color.RGBToHSV(plain, out float h, out float sat, out float v);
                    if (picture == null && !all) { all = h > .48f && h < .64f && sat > .12f && v > .3f; if (!all) continue; }
                    Color[] pixels = all ? null : Pixels(picture); Material look = Pane(all ? null : picture, glass); using var tri = new Unity.Collections.NativeArray<int>(data.GetSubMesh(k).indexCount, Unity.Collections.Allocator.TempJob); data.GetIndices(tri, k);
                    // A picture that lies mostly on slopes is the roof.
                    if (!all && m.name.StartsWith("Material_")) { float slope = 0f, wall = 0f; for (int i = 0; i < tri.Length; i += 3) { Vector3 w = Vector3.Cross(r.transform.TransformVector(at[tri[i + 1]] - at[tri[i]]), r.transform.TransformVector(at[tri[i + 2]] - at[tri[i]])); if (w.normalized.y is > .3f and < .95f) slope += w.magnitude; else if (Mathf.Abs(w.normalized.y) < .1f) wall += w.magnitude; } if (slope > wall * .5f) continue; }
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        Vector3 A(int c) => r.transform.TransformPoint(at[tri[i + c]]); Vector3 a = A(0), c2 = A(1), d = A(2), way = Vector3.Cross(c2 - a, d - a).normalized; if (way.y > .45f || way.z > .3f) continue;
                        if (!all)
                        {
                            bool any = false; for (int q = 0; q < 7 && !any; q++) { Vector2 u = q < 3 ? uv[tri[i + q]] : q == 3 ? (uv[tri[i]] + uv[tri[i + 1]] + uv[tri[i + 2]]) / 3f : (uv[tri[i + q - 4]] + uv[tri[i + (q - 3) % 3]]) * .5f; Color.RGBToHSV(pixels[Mathf.Clamp((int)(Mathf.Repeat(u.y, 1f) * Seen), 0, Seen - 1) * Seen + Mathf.Clamp((int)(Mathf.Repeat(u.x, 1f) * Seen), 0, Seen - 1)], out float hh, out float ss, out float vv); any = hh > glass.x - .02f && hh < glass.y + .02f && ss > glass.z - .05f && vv > glass.w - .05f; }
                            if (!any) continue;
                        }
                        if (!parts.TryGetValue(look, out var list)) parts[look] = list = (new(), new()); for (int c = 0; c < 3; c++) { list.at.Add(A(c) + way * .012f); list.uv.Add(uv[tri[i + c]]); }
                    }
                }
            }
            if (parts.Count == 0) { log.AppendLine($"tanpa jendela: {house.name}"); continue; }
            var one = Kept($"Jendela_{houses.IndexOf(house)}"); one.indexFormat = parts.Sum(p => p.Value.at.Count) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; one.SetVertices(parts.SelectMany(p => p.Value.at).ToList()); one.SetUVs(0, parts.SelectMany(p => p.Value.uv).ToList()); one.subMeshCount = parts.Count;
            int first = 0, sub = 0; foreach (var p in parts) { one.SetTriangles(Enumerable.Range(first, p.Value.at.Count).ToArray(), sub++); first += p.Value.at.Count; } one.RecalculateBounds(); EditorUtility.SetDirty(one); AssetDatabase.SaveAssetIfDirty(one);
            bool own = homeLevels.Contains(house); var pane = Shown(root, "Jendela Menyala", one, parts.Keys.ToArray()); if (own) pane.transform.SetParent(house.transform, true); shown.Add(pane); panes += first / 3;
        }
        shown.AddRange(s.Done(root));
        root.gameObject.AddComponent<NightGlow>().shown = shown.ToArray();
        log.AppendLine($"cahaya malam: {lights} lampu jadi, {island.GetComponentsInChildren<Light>(true).Length} cahaya, jendela {panes} segitiga, pendar {s.Count} titik");
    }

    static Renderer Shown(Transform parent, string name, Mesh mesh, params Material[] looks)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterials = looks; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
    }

    static Mesh Kept(string name) { string path = $"{Home}/{name}.asset"; var m = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); } m.Clear(); return m; }

    static Material Pane(Texture picture, Vector4 glass)
    {
        string path = $"{Home}/M_Jendela_{(picture == null ? "Polos" : picture.name)}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Nature Paradise/World/Night Window")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Nature Paradise/World/Night Window"); m.SetTexture("_BaseMap", picture); m.SetVector("_Hue", glass); m.SetFloat("_All", picture == null ? 1f : 0f); EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); return m;
    }

    /// <summary>The floor below a lamp.</summary>
    static Vector3 Down(Vector3 g_)
    {
        float land = Terrain.activeTerrains.First(t => t.name == "Tanah").SampleHeight(g_) + Origin.y, best = land; var here = g_;
        foreach (var hit in Physics.RaycastAll(g_, Vector3.down, 12f)) if (hit.normal.y > .75f && !hit.collider.isTrigger && hit.point.y > best && hit.point.y < g_.y - .3f && hit.collider is not CapsuleCollider) best = hit.point.y;
        here.y = best; return here;
    }

    sealed class Glow
    {
        sealed class Part { public readonly List<Vector3> at = new(); public readonly List<Vector2> uv = new(), kind = new(); public readonly List<Color> tone = new(); public readonly List<int> tri = new(); }
        readonly Dictionary<Vector2Int, Part> parts = new(); public int Count;
        Part Here(Vector3 p) { Count++; var c = new Vector2Int(Mathf.FloorToInt(p.x / 60f), Mathf.FloorToInt(p.z / 60f)); if (!parts.TryGetValue(c, out var l)) parts[c] = l = new(); return l; }
        static Color With(Color c, float a) { c = c.linear; c.a = a; return c; }
        public void Disc(Vector3 p, float size, Color tone, float strength, float flicker)
        {
            var l = Here(p); int i = l.at.Count; foreach (var c in new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) }) { l.at.Add(p); l.uv.Add(c); l.kind.Add(new Vector2(size, flicker)); l.tone.Add(With(tone, strength)); } l.tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        /// <summary>Light on the ground; it follows the ground unless it lies on a floor above it.</summary>
        public void Pool(Vector3 p, float reach, Color tone, float strength, float flicker)
        {
            var land = Terrain.activeTerrains.First(t => t.name == "Tanah"); float Y(Vector3 q) { float g = land.SampleHeight(q) + Origin.y; return Mathf.Abs(p.y - land.SampleHeight(p) - Origin.y) > .12f ? p.y : g; }
            var l = Here(p); int first = l.at.Count; void Add(float r, float a) { Vector2 d = new(Mathf.Cos(a) * r, Mathf.Sin(a) * r); Vector3 q = p + new Vector3(d.x, 0f, d.y) * reach; float y = Y(q); bool floor = Mathf.Abs(p.y - land.SampleHeight(p) - Origin.y) > .12f; float lit = floor ? land.SampleHeight(q) + Origin.y > p.y - .12f || Physics.Raycast(q + Vector3.up * .6f, Vector3.down, .9f) ? 1f : 0f : y < Sea ? 0f : 1f - Smooth(.35f, 1.2f, Mathf.Abs(y - p.y)); q.y = y + .07f; l.at.Add(q); l.uv.Add(d); l.kind.Add(new Vector2(0f, flicker)); l.tone.Add(With(tone, strength * lit)); }
            Add(0f, 0f); const int n = 14; for (int ring = 1; ring <= 4; ring++) for (int k = 0; k < n; k++) Add(ring * .25f, k * Mathf.PI * 2f / n);
            for (int k = 0; k < n; k++) { int q = (k + 1) % n; l.tri.AddRange(new[] { first, first + 1 + q, first + 1 + k }); for (int ring = 0; ring < 3; ring++) { int a = first + 1 + ring * n, b = a + n; l.tri.AddRange(new[] { a + k, a + q, b + q, a + k, b + q, b + k }); } }
        }
        public List<Renderer> Done(Transform root)
        {
            string path = Home + "/M_Pendar.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(Shader.Find("Nature Paradise/World/Night Halo")); AssetDatabase.CreateAsset(m, path); }
            var made = new List<Renderer>();
            foreach (var (c, l) in parts)
            {
                var mesh = Kept($"Pendar_{c.x}_{c.y}"); mesh.SetVertices(l.at); mesh.SetUVs(0, l.uv); mesh.SetUVs(1, l.kind); mesh.SetColors(l.tone); mesh.SetTriangles(l.tri, 0); mesh.RecalculateBounds(); var b = mesh.bounds; b.Expand(3f); mesh.bounds = b; EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssetIfDirty(mesh);
                made.Add(Shown(root, "Pendar Lampu", mesh, m));
            }
            return made;
        }
    }
}
