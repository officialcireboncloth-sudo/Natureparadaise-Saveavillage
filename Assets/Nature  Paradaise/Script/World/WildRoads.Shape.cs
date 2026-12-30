using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The ground work of <see cref="WildRoads"/>: straightens the painted road at the bridges, cuts the summit trail into the
/// slope, all on the terrain copy that exists only while playing. Plus the stone steps of
/// the summit trail, one merged mesh per cell.
/// </summary>
public sealed partial class WildRoads
{
    static Mesh[] rocks;
    readonly Dictionary<Vector2Int, List<int>> stoneCells = new();
    readonly Dictionary<Vector2Int, GameObject> stoneShown = new();

    public static WildRoadPlan Plan => instance != null && instance.root != null ? instance.plan : null;

    // ---- Terrain copy ----

    void ShapeGround()
    {
        var host = island.GetComponent<TerrainRuntimeDataHost>();
        if (host == null) host = island.gameObject.AddComponent<TerrainRuntimeDataHost>();
        if (!host.EnsureInitialized()) return;
        TerrainData data = host.RuntimeData;
        // The vegetation repaints itself after every change, over one box around all of them: do ours in small boxes instead.
        var vegetation = island.GetComponent<TerrainLayerVegetation>();
        bool listening = vegetation != null && vegetation.enabled;
        if (listening) vegetation.enabled = false;
        Vector3 o = island.GetPosition();
        var changed = new List<Bounds>();
        CutTrail(data, o, changed);
        Repaint(data, o, changed);
        if (GrowMeadow(data) || !listening) return; // the meadow takes the place of the grass painted there
        vegetation.enabled = true;
        foreach (Bounds b in changed) vegetation.RefreshWorldBounds(b);
    }

    void CutTrail(TerrainData data, Vector3 o, List<Bounds> changed)
    {
        const int Leg = 24; // pieces of the trail, so a diagonal path does not touch its whole bounding box
        int res = data.heightmapResolution;
        for (int start = 0; start < plan.trail.Count - 1; start += Leg)
        {
            Bounds b = new(plan.trail[start], Vector3.zero);
            for (int i = start; i <= Mathf.Min(start + Leg, plan.trail.Count - 1); i++) b.Encapsulate(plan.trail[i]);
            b.Expand(16f);
            changed.Add(b);
            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - o.x) / data.size.x * (res - 1)), 0, res - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - o.x) / data.size.x * (res - 1)), 0, res - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - o.z) / data.size.z * (res - 1)), 0, res - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z - o.z) / data.size.z * (res - 1)), 0, res - 1);
            // Always from the untouched heights, so overlapping pieces agree.
            float[,] heights = island.GetComponent<TerrainRuntimeDataHost>().SourceData.GetHeights(x0, z0, x1 - x0 + 1, z1 - z0 + 1);
            for (int z = 0; z < heights.GetLength(0); z++)
            for (int x = 0; x < heights.GetLength(1); x++)
            {
                var p = new Vector2(o.x + (x + x0) / (res - 1f) * data.size.x, o.z + (z + z0) / (res - 1f) * data.size.z);
                heights[z, x] = Mathf.Clamp01((plan.Shaped(p, o.y + heights[z, x] * data.size.y) - o.y) / data.size.y);
            }
            data.SetHeightsDelayLOD(x0, z0, heights);
        }
        data.SyncHeightmap();
    }

    void Repaint(TerrainData data, Vector3 o, List<Bounds> changed)
    {
        int w = data.alphamapWidth, h = data.alphamapHeight;
        var cell = new Vector2(data.size.x / w, data.size.z / h);
        var from = new Vector2(o.x, o.z);
        void Region(Bounds b, System.Action<float[,,], int, int> edit)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - o.x) / cell.x), 0, w - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - o.x) / cell.x), 1, w);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((b.min.z - o.z) / cell.y), 0, h - 1), z1 = Mathf.Clamp(Mathf.CeilToInt((b.max.z - o.z) / cell.y), 1, h);
            float[,,] maps = data.GetAlphamaps(x0, z0, x1 - x0, z1 - z0);
            edit(maps, x0, z0);
            data.SetAlphamaps(x0, z0, maps);
        }
        foreach (WildRoadPlan.Stroke stroke in plan.strokes)
        {
            // Long strokes in pieces as well.
            for (int start = 0; start < stroke.points.Count - 1; start += 24)
            {
                var part = new WildRoadPlan.Stroke { halfWidth = stroke.halfWidth, erase = stroke.erase, points = stroke.points.GetRange(start, Mathf.Min(25, stroke.points.Count - start)) };
                Bounds b = new(new Vector3(part.points[0].x, 0f, part.points[0].y), Vector3.zero);
                foreach (Vector2 p in part.points) b.Encapsulate(new Vector3(p.x, 0f, p.y));
                b.Expand(new Vector3(8f, 10f, 8f));
                changed.Add(b);
                Region(b, (maps, x0, z0) => plan.Paint(maps, x0, z0, from, cell, part));
            }
        }
    }

    // ---- Stones ----

    void ClearStones()
    {
        stoneShown.Clear();
        if (stoneCells.Count > 0) return;
        for (int i = 0; i < plan.stones.Count; i++)
        {
            Vector2Int c = CellOf(plan.stones[i].position);
            if (!stoneCells.TryGetValue(c, out List<int> list)) stoneCells[c] = list = new List<int>();
            list.Add(i);
        }
    }

    // One new cell per call; far ones are only switched off and kept for the way back.
    void ShowStones(Vector3 centre)
    {
        foreach (var pair in stoneShown)
        {
            bool near = Distance(pair.Key, centre) < HideRadius;
            if (pair.Value.activeSelf != near) pair.Value.SetActive(near);
        }
        Vector2Int middle = CellOf(centre), best = default;
        float nearest = ShowRadius;
        int reach = Mathf.CeilToInt(ShowRadius / Cell);
        for (int x = -reach; x <= reach; x++)
        for (int z = -reach; z <= reach; z++)
        {
            var c = new Vector2Int(middle.x + x, middle.y + z);
            if (!stoneCells.ContainsKey(c) || stoneShown.ContainsKey(c)) continue;
            float d = Distance(c, centre);
            if (d < nearest) { nearest = d; best = c; }
        }
        if (nearest < ShowRadius) stoneShown[best] = BuildStones(stoneCells[best]);
    }

    GameObject BuildStones(List<int> list)
    {
        rocks ??= new[] { Rock(3), Rock(8), Rock(21) };
        var go = new GameObject("Batu Jalan");
        go.transform.SetParent(root, false);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        foreach (int i in list)
        {
            WildRoadPlan.Stone s = plan.stones[i];
            Mesh rock = rocks[i % rocks.Length];
            Vector3 shape = s.kind switch
            {
                WildRoadPlan.StoneKind.Step => new Vector3(1f, .3f, .66f),
                _ => new Vector3(.78f, .74f, 1f),
            } * s.size;
            float sink = s.kind == WildRoadPlan.StoneKind.Step ? -.02f : shape.y * .24f;
            Quaternion turn = Quaternion.Euler(0f, s.yaw + (s.kind == WildRoadPlan.StoneKind.Step ? 0f : i % 2 * 180f), 0f);
            Vector2 uv = plan.stoneUvs.Count > 0 ? plan.stoneUvs[i % plan.stoneUvs.Count] : Vector2.zero;
            int first = vertices.Count;
            Vector3[] v = rock.vertices, n = rock.normals;
            for (int k = 0; k < v.Length; k++)
            {
                vertices.Add(s.position + turn * Vector3.Scale(v[k], shape) + Vector3.up * sink);
                normals.Add((turn * new Vector3(n[k].x / shape.x, n[k].y / shape.y, n[k].z / shape.z)).normalized);
                uvs.Add(uv);
            }
            foreach (int t in rock.triangles) triangles.Add(first + t);
        }
        var mesh = new Mesh { name = "Batu Jalan", indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = plan.stoneMaterial;
        renderer.shadowCastingMode = Mobile ? ShadowCastingMode.Off : ShadowCastingMode.On;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    /// <summary>A rounded boulder about 1 m across with flat facets: a subdivided icosahedron pushed around a little.</summary>
    static Mesh Rock(int seed)
    {
        float g = (1f + Mathf.Sqrt(5f)) * .5f;
        var p = new List<Vector3> { new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g), new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1) };
        int[] t = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        Vector3 Push(Vector3 v)
        {
            v.Normalize();
            float lump = Mathf.PerlinNoise(v.x * 1.3f + seed, v.z * 1.3f + v.y + seed * 2f) - .5f;
            // Squarer than a ball, like a worked field stone.
            var box = new Vector3(Mathf.Sign(v.x) * Mathf.Pow(Mathf.Abs(v.x), .62f), Mathf.Sign(v.y) * Mathf.Pow(Mathf.Abs(v.y), .62f), Mathf.Sign(v.z) * Mathf.Pow(Mathf.Abs(v.z), .62f));
            return Vector3.Lerp(v, box, .7f) * (.47f + lump * .2f);
        }
        var vertices = new List<Vector3>();
        void Face(Vector3 a, Vector3 b, Vector3 c) { vertices.Add(Push(a)); vertices.Add(Push(b)); vertices.Add(Push(c)); }
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = p[t[i]].normalized, b = p[t[i + 1]].normalized, c = p[t[i + 2]].normalized, ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            Face(a, ab, ca); Face(ab, b, bc); Face(ca, bc, c); Face(ab, bc, ca);
        }
        var order = new int[vertices.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        var mesh = new Mesh { name = "Batu", hideFlags = HideFlags.HideAndDontSave };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(order, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
