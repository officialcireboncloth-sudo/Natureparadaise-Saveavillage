using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Makes the finished island cheaper to draw on a phone without changing what one sees:
// long walls are cut into pieces (only the pieces in view are drawn) and many small equal things become one mesh per area.
internal static partial class PulauPrototipe
{
    const string PiecesPath = Home + "/Gabungan.asset";
    const float PieceSize = 16f;
    static Mesh pieces; static int pieceCount;

    /// <summary>All these meshes live in one file; it is made anew with every build.</summary>
    static Mesh Keep(Mesh mesh)
    {
        mesh.name = "Bagian_" + pieceCount++;
        if (pieces == null) { AssetDatabase.DeleteAsset(PiecesPath); AssetDatabase.CreateAsset(mesh, PiecesPath); pieces = mesh; } else AssetDatabase.AddObjectToAsset(mesh, pieces);
        return mesh;
    }

    static void Lighter(Transform island, StringBuilder log)
    {
        pieces = null; pieceCount = 0; int before = island.GetComponentsInChildren<MeshRenderer>().Length;
        var cut = new List<string>();
        foreach (string name in new[] { "Dinding_Batu", "Tembok_Tangga_Jalan", "Tangga_Batu_Jalan" })
            if (island.Find(name) is Transform t) cut.Add($"{name} {Cut(t.gameObject)}");
        int joined = Gather(island, out int left);
        foreach (var copy in opened.Values) if (copy != null) Object.DestroyImmediate(copy); opened.Clear();
        log.AppendLine($"diringankan: dipotong {string.Join(", ", cut)}; digabung {joined} benda ({left} tidak bisa), gambar {before} -> {island.GetComponentsInChildren<MeshRenderer>().Length}");
    }

    static (int, int) CellOf(Vector3 at) => (Mathf.FloorToInt(at.x / PieceSize), Mathf.FloorToInt(at.z / PieceSize));

    /// <summary>One long mesh becomes pieces of 16 metres, with the same corners and the same light on them.</summary>
    static int Cut(GameObject go)
    {
        Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh; var drawn = go.GetComponent<MeshRenderer>();
        Vector3[] at = mesh.vertices, normals = mesh.normals; Vector4[] tangents = mesh.tangents; Vector2[] uv = mesh.uv; Color[] tone = mesh.colors; int[] tri = mesh.triangles;
        var cells = new Dictionary<(int, int), List<int>>();
        for (int k = 0; k < tri.Length; k += 3)
        {
            var cell = CellOf((at[tri[k]] + at[tri[k + 1]] + at[tri[k + 2]]) / 3f); if (!cells.TryGetValue(cell, out var l)) cells[cell] = l = new();
            l.Add(tri[k]); l.Add(tri[k + 1]); l.Add(tri[k + 2]);
        }
        foreach (var l in cells.Values)
        {
            var index = new Dictionary<int, int>(); var used = new List<int>(); int[] mine = l.Select(i => { if (!index.TryGetValue(i, out int n)) { index[i] = n = used.Count; used.Add(i); } return n; }).ToArray();
            var part = new Mesh { indexFormat = used.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            part.SetVertices(used.Select(i => at[i]).ToArray()); part.SetNormals(used.Select(i => normals[i]).ToArray()); part.SetTangents(used.Select(i => tangents[i]).ToArray()); part.SetUVs(0, used.Select(i => uv[i]).ToArray()); part.SetColors(used.Select(i => tone[i]).ToArray());
            part.SetTriangles(mine, 0); part.RecalculateBounds(); Show(go.transform, go.name, Keep(part), drawn.sharedMaterial, drawn.shadowCastingMode, drawn.receiveShadows);
        }
        Object.DestroyImmediate(drawn); Object.DestroyImmediate(go.GetComponent<MeshFilter>()); return cells.Count;
    }

    static MeshRenderer Show(Transform parent, string name, Mesh mesh, Material material, ShadowCastingMode shadow, bool receive)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material; r.shadowCastingMode = shadow; r.receiveShadows = receive; return r;
    }

    /// <summary>Fences, planks, flowers and hanging plants: one mesh for each kind and area, with the same levels of detail at the same distance.</summary>
    static int Gather(Transform island, out int left)
    {
        var groups = new Dictionary<string, List<Transform>>(); left = 0;
        foreach (var r in island.GetComponentsInChildren<MeshRenderer>())
        {
            if (r == null || r.sharedMaterials.Length != 1 || r.sharedMaterial == null) continue;
            var filter = r.GetComponent<MeshFilter>(); Mesh mesh = filter.sharedMesh; if (mesh == null || AssetDatabase.GetAssetPath(mesh).StartsWith(Home)) continue;
            bool board = mesh.name.StartsWith("SM_Fence_01") || mesh.name.StartsWith("SM_Plank_0"), flower = Leafy(r.sharedMaterial); if (!board && !flower) continue;
            var lod = r.GetComponentInParent<LODGroup>(); if (lod != null && lod.GetComponentsInChildren<MeshRenderer>()[0] != r) continue; // once for each group
            Transform root = lod != null ? lod.transform : r.transform;
            if (root.GetComponentsInChildren<MeshFilter>().Any(f => f.sharedMesh == null || Readable(f.sharedMesh) == null)) { left++; continue; }
            string key = $"{CellOf(r.bounds.center)}|{(lod != null ? mesh.name : r.sharedMaterial.name)}|{r.shadowCastingMode}|{r.receiveShadows}|{(lod != null ? lod.lodCount : 0)}";
            if (!groups.TryGetValue(key, out var l)) groups[key] = l = new(); l.Add(root);
        }
        var parent = new GameObject("Gabungan").transform; parent.SetParent(island, false); int joined = 0;
        foreach (var (key, l) in groups)
        {
            if (l.Count < 2 && !name0(key)) continue; joined += l.Count; string name = key.Split('|')[1];
            foreach (var t in l) if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(t), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            MeshRenderer Join(IEnumerable<Renderer> all, Transform under)
            {
                var list = all.ToList(); var mesh = new Mesh(); var parts = list.Select(r => new CombineInstance { mesh = Readable(r.GetComponent<MeshFilter>().sharedMesh), transform = r.transform.localToWorldMatrix }).ToArray();
                mesh.indexFormat = parts.Sum(c => c.mesh.vertexCount) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; mesh.CombineMeshes(parts, true, true); var look = list[0].sharedMaterial; if (Leafy(look)) { Feet(mesh, parts.ToList()); look = Painted(look, true); } else { var grain = new List<Vector4>(); int each = 0; foreach (var c in parts) grain.AddRange(GrainOf(c.mesh, c.transform.lossyScale, ++each + pieceCount * 17)); if (grain.Count != mesh.vertexCount) throw new System.Exception("serat papan"); mesh.SetUVs(1, grain); look = WoodenCopy(look); } return Show(under, name, Keep(mesh), look, list[0].shadowCastingMode, list[0].receiveShadows);
            }
            var lods = l.Select(t => t.GetComponent<LODGroup>()).ToList();
            if (lods[0] == null) Join(l.Select(t => (Renderer)t.GetComponent<MeshRenderer>()), parent);
            else
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false); Vector3 middle = l.Aggregate(Vector3.zero, (s, t) => s + t.position) / l.Count; var levels = lods.Select(g => g.GetLODs()).ToList();
                float size = lods.Average(g => { Vector3 s = g.transform.lossyScale; return g.size * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); });
                var made = Enumerable.Range(0, levels[0].Length).Select(i => new LOD(levels[0][i].screenRelativeTransitionHeight, new Renderer[] { Join(levels.SelectMany(q => q[i].renderers).Where(r => r != null), go.transform) })).ToArray();
                var all = go.AddComponent<LODGroup>(); all.SetLODs(made); all.RecalculateBounds(); all.localReferencePoint = middle; all.size = size; // the size of one, so that it changes at the distance where one would
            }
            foreach (var t in l) Strip(t, island);
        }
        return joined;
    }

    static bool name0(string key) => key.Contains("|SM_Fence_01") || key.Contains("|SM_Plank_0");
    static readonly Dictionary<Mesh, Mesh> opened = new();
    /// <summary>A copy of a model whose import settings do not let scripts read it; those settings stay as they are.</summary>
    static Mesh Readable(Mesh mesh)
    {
        if (mesh.isReadable) return mesh; if (opened.TryGetValue(mesh, out var made)) return made;
        using var read = MeshUtility.AcquireReadOnlyMeshData(mesh); var data = read[0]; int n = data.vertexCount; made = new Mesh { name = mesh.name, hideFlags = HideFlags.HideAndDontSave, indexFormat = mesh.indexFormat };
        Unity.Collections.NativeArray<T> Room<T>() where T : struct => new(n, Unity.Collections.Allocator.TempJob);
        using (var a = Room<Vector3>()) { data.GetVertices(a); made.SetVertices(a); }
        if (data.HasVertexAttribute(VertexAttribute.Normal)) using (var a = Room<Vector3>()) { data.GetNormals(a); made.SetNormals(a); }
        if (data.HasVertexAttribute(VertexAttribute.Tangent)) using (var a = Room<Vector4>()) { data.GetTangents(a); made.SetTangents(a); }
        if (data.HasVertexAttribute(VertexAttribute.Color)) using (var a = Room<Color>()) { data.GetColors(a); made.SetColors(a); }
        for (int k = 0; k < 4; k++) if (data.HasVertexAttribute(VertexAttribute.TexCoord0 + k)) using (var a = Room<Vector4>()) { data.GetUVs(k, a); if (data.GetVertexAttributeDimension(VertexAttribute.TexCoord0 + k) == 2) made.SetUVs(k, a.Select(v => (Vector2)v).ToArray()); else made.SetUVs(k, a); }
        made.subMeshCount = data.subMeshCount; for (int k = 0; k < data.subMeshCount; k++) using (var a = new Unity.Collections.NativeArray<int>(data.GetSubMesh(k).indexCount, Unity.Collections.Allocator.TempJob)) { data.GetIndices(a, k); made.SetIndices(a, MeshTopology.Triangles, k); }
        return opened[mesh] = made;
    }

    static IEnumerable<Mesh> OwnMeshes() => AssetDatabase.FindAssets("t:Mesh", new[] { Home }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(a => a.EndsWith(".asset") && a != PiecesPath).Select(AssetDatabase.LoadAssetAtPath<Mesh>).Where(m => m != null);

    /// <summary>Before a build: locked meshes become empty ones that can be filled again.</summary>
    static void Unlock() { var empty = new Mesh(); foreach (var m in OwnMeshes()) if (!m.isReadable) { string name = m.name; EditorUtility.CopySerialized(empty, m); m.name = name; } Object.DestroyImmediate(empty); }

    static long Weight(Mesh m) { long n = 0; for (int i = 0; i < m.vertexBufferCount; i++) n += (long)m.GetVertexBufferStride(i) * m.vertexCount; for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) * (m.indexFormat == IndexFormat.UInt16 ? 2 : 4); return n; }

    /// <summary>Directions and colours in four bytes each, texture places in half precision where that is exact enough: less than half the memory.</summary>
    static void Slim(Mesh m)
    {
        int n = m.vertexCount; if (n == 0 || m.vertexBufferCount == 0) return; Bounds box = m.bounds; var layout = new List<VertexAttributeDescriptor>(); var write = new List<System.Action<System.IO.BinaryWriter, int>>();
        void Small(System.IO.BinaryWriter w, float x, float y, float z, float q) { static sbyte B(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 127f); w.Write(B(x)); w.Write(B(y)); w.Write(B(z)); w.Write(B(q)); }
        Vector3[] at = m.vertices, normals = m.normals; Vector4[] tangents = m.tangents; Color[] tone = m.colors;
        layout.Add(new(VertexAttribute.Position, VertexAttributeFormat.Float32, 3)); write.Add((w, i) => { w.Write(at[i].x); w.Write(at[i].y); w.Write(at[i].z); });
        if (normals.Length == n) { layout.Add(new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4)); write.Add((w, i) => Small(w, normals[i].x, normals[i].y, normals[i].z, 0f)); }
        if (tangents.Length == n) { layout.Add(new(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4)); write.Add((w, i) => Small(w, tangents[i].x, tangents[i].y, tangents[i].z, tangents[i].w)); }
        if (tone.Length == n)
        {
            bool plain = tone.All(c => c.r >= 0f && c.r <= 1f && c.g >= 0f && c.g <= 1f && c.b >= 0f && c.b <= 1f && c.a >= 0f && c.a <= 1f);
            layout.Add(new(VertexAttribute.Color, plain ? VertexAttributeFormat.UNorm8 : VertexAttributeFormat.Float16, 4)); write.Add((w, i) => { for (int k = 0; k < 4; k++) if (plain) w.Write((byte)Mathf.RoundToInt(tone[i][k] * 255f)); else w.Write(Mathf.FloatToHalf(tone[i][k])); });
        }
        for (int c = 0; c < 4; c++)
        {
            var which = VertexAttribute.TexCoord0 + c; if (!m.HasVertexAttribute(which)) continue; int wide = m.GetVertexAttributeDimension(which), room = wide == 3 ? 4 : wide; if (wide == 1) room = 2;
            var uv = new List<Vector4>(); m.GetUVs(c, uv); bool half = uv.All(v => Mathf.Abs(v.x) <= 2f && Mathf.Abs(v.y) <= 2f && Mathf.Abs(v.z) <= 2f && Mathf.Abs(v.w) <= 2f);
            layout.Add(new(which, half ? VertexAttributeFormat.Float16 : VertexAttributeFormat.Float32, half ? room : wide)); write.Add((w, i) => { for (int k = 0; k < (half ? room : wide); k++) if (half) w.Write(Mathf.FloatToHalf(uv[i][k])); else w.Write(uv[i][k]); });
        }
        var bytes = new System.IO.MemoryStream(); using (var w = new System.IO.BinaryWriter(bytes)) for (int i = 0; i < n; i++) foreach (var one in write) one(w, i);
        var all = bytes.ToArray(); m.SetVertexBufferParams(n, layout.ToArray()); m.SetVertexBufferData(all, 0, 0, all.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices); m.bounds = box;
    }

    /// <summary>After a build: a phone then keeps each mesh once, on the graphics side, and not a second time in memory.</summary>
    static void Lock(Transform island, StringBuilder log)
    {
        var solid = new HashSet<Mesh>(island.GetComponentsInChildren<MeshCollider>(true).Select(c => c.sharedMesh)); int n = 0; long was = 0, now = 0;
        foreach (var m in OwnMeshes().Concat(AssetDatabase.LoadAllAssetsAtPath(PiecesPath).OfType<Mesh>()).ToList())
        {
            if (m.isReadable && !solid.Contains(m) && !m.name.StartsWith("Interior_Kasur")) { was += Weight(m); Slim(m); now += Weight(m); var s = new SerializedObject(m); s.FindProperty("m_IsReadable").boolValue = false; s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(m); n++; }
            if (AssetDatabase.IsMainAsset(m)) AssetDatabase.SaveAssetIfDirty(m);
        }
        AssetDatabase.SaveAssetIfDirty(pieces);
        log.AppendLine($"mesh dikunci {n}, {was / 1048576f:0} -> {now / 1048576f:0} MB");
    }

    /// <summary>Takes the picture away and keeps what stops the player.</summary>
    static void Strip(Transform t, Transform island)
    {
        if (t.GetComponentInChildren<Collider>(true) == null && t.childCount == t.GetComponentsInChildren<MeshRenderer>().Count(r => r.transform.parent == t)) { Object.DestroyImmediate(t.gameObject); return; }
        foreach (var g in t.GetComponentsInChildren<LODGroup>()) Object.DestroyImmediate(g);
        foreach (var r in t.GetComponentsInChildren<MeshRenderer>()) { var f = r.GetComponent<MeshFilter>(); Object.DestroyImmediate(r); Object.DestroyImmediate(f); }
    }
}
