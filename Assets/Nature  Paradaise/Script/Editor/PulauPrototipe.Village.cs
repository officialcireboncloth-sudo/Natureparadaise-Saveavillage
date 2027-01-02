using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The houses, shops and gardens of the village. The buildings are the ones the game already has; copies of the cottage get roofs of other colours.
internal static partial class PulauPrototipe
{
    const string Farmpack = Root + "/Pack/Toon Series/Toon Farm Pack/Prefabs/";
    static GameObject At(string path) { var p = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (p == null) throw new System.IO.FileNotFoundException(path); return p; }
    static readonly List<Rect> built = new(); // footprints on the plan

    static Bounds Box(GameObject go) => go.GetComponentsInChildren<Renderer>().Where(r => r is MeshRenderer or SkinnedMeshRenderer).Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });

    /// <summary>Only what one sees: no doors to other scenes, no lights, no sounds.</summary>
    static void Bare(GameObject go)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
        for (int turn = 0; turn < 4; turn++) foreach (var c in go.GetComponentsInChildren<Component>(true).Where(c => c is MonoBehaviour or UnityEngine.Light or AudioSource or Rigidbody or Joint || c is Collider { isTrigger: true }).ToArray()) if (c != null) Object.DestroyImmediate(c);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) if (r is MeshRenderer && r.GetComponent<TMPro.TMP_Text>() != null) Object.DestroyImmediate(r.gameObject);
    }

    /// <summary>A building whose south front stands at this point of the plan.</summary>
    static GameObject Building(Transform parent, Shape base_, string path, Vector2 door, float turn, float size = 1f, float lift = .07f, float porch = 1.15f)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(At(path), parent); Bare(go); go.transform.rotation = Quaternion.Euler(0f, turn, 0f); go.transform.localScale *= size;
        Bounds b = Box(go); Vector3 to = InWorld(door, 0f); var foot = Rect.MinMaxRect(door.x - b.extents.x / Metre, door.y - b.size.z / Metre, door.x + b.extents.x / Metre, door.y);
        float high = -99f, low = 99f; for (int i = 0; i <= 6; i++) for (int j = 0; j <= 6; j++) { float h = High(new Vector2(Mathf.Lerp(foot.xMin, foot.xMax, i / 6f), Mathf.Lerp(foot.yMin, foot.yMax, j / 6f))); high = Mathf.Max(high, h); low = Mathf.Min(low, h); }
        float pivot = go.transform.position.y; if (go.name.StartsWith("Gaya_")) { float left = (b.center.x - b.extents.x - go.transform.position.x) / Metre, right = (b.center.x + b.extents.x - go.transform.position.x) / Metre; foot = Rect.MinMaxRect(door.x + left, foot.yMin, door.x + right, foot.yMax); b.center = new Vector3(go.transform.position.x, b.center.y, b.center.z); }
        go.transform.position += new Vector3(to.x - b.center.x, 0f, to.z - b.min.z); var p = go.transform.position; p.y = Sea + high + lift; go.transform.position = p;
        Vector3 c = InWorld(foot.center, 0f); bool slab = porch < 50f; if (!slab) porch = 0f; float deep = high - low + lift + .5f; Vector3 half = new(b.extents.x - .5f, 0f, b.extents.z - .3f - porch * .5f); c.z += porch * .5f;
        if (slab) base_.Box(new Vector3(c.x, Sea + high + lift - .03f - deep * .5f, c.z), Vector3.right * half.x, Vector3.up * deep * .5f, Vector3.forward * half.z, 1f);
        if (!go.GetComponentsInChildren<Collider>().Any(k => k.enabled && k.bounds.size.x > 1.5f)) { var stop = new GameObject("Batas"); stop.transform.SetParent(go.transform, true); stop.transform.position = c + Vector3.up * (high + 2f); stop.transform.rotation = Quaternion.identity; var box = stop.AddComponent<BoxCollider>(); box.size = new Vector3(b.size.x - .9f, 4f, b.size.z - .9f) / 1f; stop.transform.localScale = new Vector3(1f / go.transform.lossyScale.x, 1f / go.transform.lossyScale.y, 1f / go.transform.lossyScale.z); }
        built.Add(foot); houses.Add(go); return go;
    }

    // ---- Roofs of another colour ----

    static readonly Dictionary<Texture, Color[]> seen = new(); const int Seen = 512;
    static Color[] Pixels(Texture t)
    {
        if (seen.TryGetValue(t, out var c)) return c; var small = RenderTexture.GetTemporary(Seen, Seen, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, small); RenderTexture.active = small;
        var read = new Texture2D(Seen, Seen, TextureFormat.RGBA32, false); read.ReadPixels(new Rect(0, 0, Seen, Seen), 0, 0); RenderTexture.active = null; RenderTexture.ReleaseTemporary(small); seen[t] = c = read.GetPixels(); Object.DestroyImmediate(read); return c;
    }

    /// <summary>Gives the faces whose colour lies between two hues, above a height, a material with another tint.</summary>
    static void Roof(GameObject house, string name, float fromHue, float toHue, float above, Color tint)
    {
        int number = 0;
        foreach (var filter in house.GetComponentsInChildren<MeshFilter>())
        {
            var r = filter.GetComponent<MeshRenderer>(); Mesh mesh = filter.sharedMesh; if (r == null || mesh == null) continue;
            using var open = MeshUtility.AcquireReadOnlyMeshData(mesh); var data = open[0]; int count = data.vertexCount; // the houses keep no copy that code may read
            Vector2[] Uv(int channel) { if (!data.HasVertexAttribute(channel == 0 ? VertexAttribute.TexCoord0 : VertexAttribute.TexCoord1)) return new Vector2[0]; using var l = new Unity.Collections.NativeArray<Vector2>(count, Unity.Collections.Allocator.TempJob); data.GetUVs(channel, l); return l.ToArray(); }
            Vector3[] at, normals; Vector4[] tangents = new Vector4[0]; Color32[] tones = new Color32[0]; using (var l = new Unity.Collections.NativeArray<Vector3>(count, Unity.Collections.Allocator.TempJob)) { data.GetVertices(l); at = l.ToArray(); data.GetNormals(l); normals = l.ToArray(); }
            if (data.HasVertexAttribute(VertexAttribute.Tangent)) { using var l = new Unity.Collections.NativeArray<Vector4>(count, Unity.Collections.Allocator.TempJob); data.GetTangents(l); tangents = l.ToArray(); }
            if (data.HasVertexAttribute(VertexAttribute.Color)) { using var l = new Unity.Collections.NativeArray<Color32>(count, Unity.Collections.Allocator.TempJob); data.GetColors(l); tones = l.ToArray(); }
            int[] Tri(int s) { using var l = new Unity.Collections.NativeArray<int>(data.GetSubMesh(s).indexCount, Unity.Collections.Allocator.TempJob); data.GetIndices(l, s); return l.ToArray(); }
            var uv = Uv(0); if (uv.Length != at.Length) continue; var materials = r.sharedMaterials.ToList(); var parts = new List<int[]>(); bool any = false;
            for (int s = 0; s < mesh.subMeshCount && s < materials.Count; s++)
            {
                var keep = new List<int>(); var roof = new List<int>(); Material m = materials[s]; Texture t = m != null && m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null; int[] tri = Tri(s); Color[] pixels = t == null ? null : Pixels(t);
                for (int k = 0; k < tri.Length; k += 3)
                {
                    Vector3 mid = filter.transform.TransformPoint((at[tri[k]] + at[tri[k + 1]] + at[tri[k + 2]]) / 3f); Vector2 u = (uv[tri[k]] + uv[tri[k + 1]] + uv[tri[k + 2]]) / 3f; bool is_ = false;
                    if (pixels != null && mid.y - house.transform.position.y > above) { Color.RGBToHSV(pixels[Mathf.Clamp((int)(Mathf.Repeat(u.y, 1f) * Seen), 0, Seen - 1) * Seen + Mathf.Clamp((int)(Mathf.Repeat(u.x, 1f) * Seen), 0, Seen - 1)], out float h, out float sat, out _); is_ = h > fromHue && h < toHue && sat > .12f; }
                    (is_ ? roof : keep).AddRange(new[] { tri[k], tri[k + 1], tri[k + 2] });
                }
                parts.Add(keep.ToArray()); if (roof.Count == 0) continue; any = true;
                string path = $"{Home}/M_Atap_{name}_{m.name.Replace(" | ", " ")}.mat"; var other = AssetDatabase.LoadAssetAtPath<Material>(path); if (other == null) { other = new Material(m); AssetDatabase.CreateAsset(other, path); }
                other.shader = m.shader; other.CopyPropertiesFromMaterial(m); other.SetColor("_BaseColor", tint); if (other.HasProperty("_Saturation")) other.SetFloat("_Saturation", .15f); EditorUtility.SetDirty(other); AssetDatabase.SaveAssetIfDirty(other);
                parts.Add(roof.ToArray()); materials.Insert(parts.Count - 1, other);
            }
            if (!any) continue;
            string where = $"{Home}/Rumah_{name}_{number++}.asset"; var copy = AssetDatabase.LoadAssetAtPath<Mesh>(where); if (copy == null) { copy = new Mesh(); AssetDatabase.CreateAsset(copy, where); }
            copy.Clear(); copy.indexFormat = mesh.indexFormat; copy.vertices = at; copy.normals = normals; if (tangents.Length > 0) copy.tangents = tangents; copy.uv = uv; var second = Uv(1); if (second.Length > 0) copy.uv2 = second; if (tones.Length > 0) copy.colors32 = tones; copy.subMeshCount = parts.Count; for (int s = 0; s < parts.Count; s++) copy.SetTriangles(parts[s], s); copy.RecalculateBounds();
            EditorUtility.SetDirty(copy); AssetDatabase.SaveAssetIfDirty(copy); filter.sharedMesh = copy; r.sharedMaterials = materials.Take(parts.Count).ToArray();
        }
    }

    // ---- Many plants in one mesh ----

    /// <summary>Plants that come with a simpler model show that one from 20 metres on.</summary>
    static void Bunch(Transform parent, string name, IEnumerable<(GameObject prefab, Vector3 at, float turn, float size)> all, bool shadow)
    {
        var list = all.ToList(); bool simpler = list.Count > 0 && list.All(p => p.prefab.GetComponentInChildren<LODGroup>() is LODGroup g && g.lodCount > 1 && g.GetLODs()[1].renderers.All(r => r is MeshRenderer && r.GetComponent<MeshFilter>().sharedMesh.isReadable));
        var near = Bunch(parent, name, list, shadow, 0); if (!simpler) return;
        var root = new GameObject(name + " (jarak)").transform; root.SetParent(parent, false); foreach (var r in near) r.transform.SetParent(root, false);
        var far = Bunch(root, name + "_Jauh", list, shadow, 1); var lod = root.gameObject.AddComponent<LODGroup>(); lod.SetLODs(new[] { new LOD(.0433f, near), new LOD(.0005f, far) }); lod.RecalculateBounds(); lod.size = 1f;
    }

    static Renderer[] Bunch(Transform parent, string name, List<(GameObject prefab, Vector3 at, float turn, float size)> all, bool shadow, int level)
    {
        var byMaterial = new Dictionary<Material, List<CombineInstance>>(); var made = new List<Renderer>();
        foreach (var (prefab, at, turn, size) in all)
        {
            Matrix4x4 place = Matrix4x4.TRS(at, Quaternion.Euler(0f, turn, 0f), Vector3.one * size) * Matrix4x4.TRS(Vector3.zero, prefab.transform.localRotation, prefab.transform.localScale) * prefab.transform.worldToLocalMatrix;
            var lods = prefab.GetComponentInChildren<LODGroup>(); var drawn = lods != null ? lods.GetLODs()[level].renderers : prefab.GetComponentsInChildren<Renderer>();
            foreach (var r in drawn) if (r is MeshRenderer && r.TryGetComponent(out MeshFilter f) && f.sharedMesh != null && f.sharedMesh.isReadable)
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++) { Material m = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; if (!byMaterial.TryGetValue(m, out var l)) byMaterial[m] = l = new(); l.Add(new CombineInstance { mesh = f.sharedMesh, subMeshIndex = s, transform = place * r.transform.localToWorldMatrix }); }
        }
        int n = 0;
        foreach (var (material, list) in byMaterial)
        {
            string path = $"{Home}/{name}_{n++}.asset"; var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (mesh == null) { mesh = new Mesh(); AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear(); mesh.indexFormat = list.Sum(c => c.mesh.vertexCount) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.CombineMeshes(list.ToArray(), true, true); if (Leafy(material)) Feet(mesh, list); EditorUtility.SetDirty(mesh);
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = mesh; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Leafy(material) ? Painted(material, true) : material; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; made.Add(r);
        }
        return made.ToArray();
    }

    static readonly (string name, float gap, float size)[] Crops = { ("Cabbage_Plant_03A", 1.15f, .95f), ("Tomato_Plant_03B", 1.5f, .9f), ("Carrot_Plant_03A", .9f, 1f), ("Pepper_Plant_04A", 1.4f, .85f), ("Pumpkin_Module_01A", 1.3f, 1.5f), ("Salad_Plant_03A", .95f, 1.45f), ("Sunflower_01A_Open", 1.3f, .72f), ("Eggplant_Plant_04A", 1.5f, .8f), ("Potato_Plant_03A", 1.5f, .75f), ("Cauliflower_Plant_04A", 1.15f, 1.1f) };

    static void Garden(Transform parent, int number, Rect bed, int kind, int second)
    {
        var random = new System.Random(number * 31 + 5); float R() => (float)random.NextDouble(); var all = new List<(GameObject, Vector3, float, float)>();
        float half = second < 0 ? bed.width : bed.width * .5f; int rows = Mathf.Max(1, Mathf.FloorToInt((bed.height - 5f) * Metre / 1.45f));
        for (int part = 0; part < (second < 0 ? 1 : 2); part++)
        {
            var (name, gap, size) = Crops[part == 0 ? kind : second]; var prefab = At(Farmpack + "Vegetation/Agricultural Plants/TFP_" + name + ".prefab"); int count = Mathf.FloorToInt((half - 4f) * Metre / gap);
            for (int r = 0; r <= rows; r++) for (int k = 0; k <= count; k++)
            {
                var p = new Vector2(bed.xMin + part * half + 2f + (count == 0 ? .5f : k / (float)count) * (half - 4f), bed.yMin + 3f + r / (float)rows * (bed.height - 6f)); all.Add((prefab, InWorld(p, High(p) - (name.StartsWith("Tomato") ? .02f : 0f)), name.StartsWith("Sunflower") ? 90f : 0f, size * (.85f + .3f * R())));
            }
        }
        Bunch(parent, "Kebun_" + number, all, true);
    }

    static bool Walkway(Vector2 p, float room) => roads[p] < RoadWidth * .5f + room || doors[p] < 9f + room || OnWall(p) || OnPatio(p);

    /// <summary>Fence panels along a line, none where a path goes through.</summary>
    static void Panels(Transform parent, List<Vector2> corners, bool closed, string model = "P_Fence_01_Summer")
    {
        var line = new List<Vector2>(corners); if (closed) line.Add(corners[0]); const float panel = 12.3f; GameObject prefab = Model(model);
        for (int i = 0; i + 1 < line.Count; i++)
        {
            Vector2 a = line[i], b = line[i + 1]; int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / panel)); float stretch = (b - a).magnitude / n / panel;
            for (int k = 0; k < n; k++) { Vector2 p = Vector2.Lerp(a, b, k / (float)n), q = Vector2.Lerp(a, b, (k + 1f) / n), m = (p + q) * .5f; if (Walkway(m, 5f) || Walkway(p, 1f) || Walkway(q, 1f) || Wet(m) < RiverHalf + 5f) continue; Between(parent, prefab, InWorld(p, High(p)), InWorld(q, High(q)), stretch); }
        }
    }
    static void Between(Transform parent, GameObject prefab, Vector3 a, Vector3 b, float stretch)
    {
        var go = Stand(parent, prefab, Vector3.zero, 0f, Vector3.one); Bounds box = Box(go); bool along = box.size.x > box.size.z; Vector3 way = b - a; float length = Mathf.Max(box.size.x, box.size.z), grow = way.magnitude / length;
        go.transform.localScale = Vector3.Scale(go.transform.localScale, along ? new Vector3(grow, 1f, 1f) : new Vector3(1f, 1f, grow)); go.transform.rotation = Quaternion.LookRotation(along ? Vector3.Cross(way, Vector3.up).normalized : way.normalized, Vector3.up); if (along) go.transform.rotation = Quaternion.FromToRotation(go.transform.right, way.normalized) * go.transform.rotation;
        Vector3 off = go.transform.rotation * Vector3.Scale(new Vector3(box.center.x, 0f, box.center.z), along ? new Vector3(grow, 1f, 1f) : new Vector3(1f, 1f, grow)); go.transform.position = (a + b) * .5f - off - Vector3.up * .06f;
        var stop = go.AddComponent<BoxCollider>(); stop.center = go.transform.InverseTransformPoint((a + b) * .5f + Vector3.up * .8f); Vector3 s = go.transform.lossyScale; stop.size = along ? new Vector3(way.magnitude / s.x, 1.8f / s.y, .25f / s.z) : new Vector3(.25f / s.x, 1.8f / s.y, way.magnitude / s.z);
    }

    static void Village(Transform island, StringBuilder log)
    {
        PrepareTripo(); built.Clear(); houses.Clear(); fences.Clear(); seen.Clear(); var parent = new GameObject("Desa").transform; parent.SetParent(island, false); var base_ = new Shape();
        const string modules = Root + "/Prefabs/ShopsMobile/Modules/", cottage = Root + "/Prefabs/PlayerHouse/Exterior/HouseExterior_Lv1.prefab", dew = Root + "/mesh/Buildings/RumahEmbun/RumahEmbun.prefab";
        void House(string kind, Vector2 door, string colour, Color tint) { if (Mine(door)) return; var h = Building(parent, base_, kind, door + Vector2.down * 3f, 180f); if (colour == null) return; if (kind == cottage) Roof(h, colour, .13f, .45f, 2.2f, tint); else Roof(h, colour, .42f, .62f, 1.8f, tint); }
        homePaint = null; void Raised(string name, Vector2 door) { if (!Mine(door)) Building(parent, base_, Raise(name), door + Vector2.down * (name.StartsWith("Rumah") ? 3f : 0f), 0f, 1f, .42f, 99f); }
        void Own(string name, Vector2 door) { if (!Mine(door)) Building(parent, base_, Made(name), door + Vector2.down * 3f, 0f, 1f, .04f, name == "Rumah_Nelayan" ? 99f : 1.15f); }
        Raised("Rumah1", new(592, 668)); House(dew, new(664, 668), null, default); Own("Rumah_Jerami", new(784, 668)); House(dew, new(852, 668), "Merah", new Color(1.7f, .7f, .55f));
        Raised("Rumah2", new(584, 776)); Own("Rumah_Atap_Hijau", new(660, 776)); Own("Rumah_Joglo", new(946, 668)); Own("Rumah_Nelayan", new(1226, 860)); Own("Warung_Kayu", new(1078, 870)); House(dew, new(1018, 668), "Oranye", new Color(2f, 1.15f, .5f));
        Raised("Perpustakaan", new(1156, 269)); Raised("Klinik", new(1196, 401)); Raised("TokoAyam", new(1268, 401));
        Raised("KedaiKopi", new(1124, 401)); Raised("Kafe", new(1006, 401)); Raised("TempatIbadah", new(945, 292));
        Raised("TokoBangunan", HouseCounter); Raised("TokoPancing", new(1040, 1046));
        { var shop = houses[^1].transform; Vector3 p = shop.position; p.y = Sea + QuayHigh + VerandaUp + .12f; shop.position = p; } // it stands in the sea, on the veranda at the end of the pier (FishVeranda)
        Raised("Lumbung", new(1240, 596)); Raised("KandangAyam", new(1150, 572));
        base_.Put("Pondasi_Desa", parent, Granite(true), false);

        // Gardens beside the houses, and a few rows on the farm.
        int[] first = { 2, 3, 5, 7, 8, 9, 1 }, second = { 9, -1, -1, -1, -1, -1, -1 };
        for (int i = 0; i < Beds.Length; i++) Garden(parent, i + 8, Beds[i], first[i], second[i]);
        foreach (int i in new[] { 0 }) { Rect r = Beds[i]; r.xMin -= 4f; r.xMax += 4f; r.yMin -= 4f; r.yMax += 4f; Panels(parent, new() { new(r.xMin, r.yMax), new(r.xMin, r.yMin), new(r.xMax, r.yMin), new(r.xMax, r.yMax) }, false); }
        log.AppendLine($"bangunan {built.Count}");
    }
}
