using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Finds water under a point so the player can fish anywhere: every enabled renderer whose material uses one of
/// the water shaders (laut, sungai, air tenang) is indexed by triangle in XZ. A point is water when a water
/// triangle lies above the terrain there. Built once per loaded scene set, no colliders added.
/// </summary>
public static class FishingWaterSurface
{
    struct Triangle
    {
        public Vector3 a, b, c;
        public FishingWaterType type;
        public Vector2 flow;          // river current in m/s on XZ (zero for still water and sea)
    }

    const float CellSize = 8f;
    const float LargeTriangle = 160f;
    static readonly List<Triangle> triangles = new();
    static readonly List<int> large = new();
    static readonly Dictionary<long, List<int>> cells = new();
    static bool built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Invalidate();
        SceneManager.sceneLoaded -= OnSceneChanged;
        SceneManager.sceneLoaded += OnSceneChanged;
        SceneManager.sceneUnloaded -= OnSceneUnloaded;
        SceneManager.sceneUnloaded += OnSceneUnloaded;
    }

    static void OnSceneChanged(Scene scene, LoadSceneMode mode) => Invalidate();
    static void OnSceneUnloaded(Scene scene) => Invalidate();

    public static void Invalidate()
    {
        built = false;
        triangles.Clear();
        large.Clear();
        cells.Clear();
    }

    public static bool TryGetWaterType(Material material, out FishingWaterType type)
    {
        type = FishingWaterType.Ocean;
        if (material == null || material.shader == null) return false;
        string shader = material.shader.name;
        string name = material.name;
        if (shader.Contains("Ocean")) { type = FishingWaterType.Ocean; return true; }
        if (shader.Contains("River")) { type = FishingWaterType.River; return true; }
        if (shader.Contains("Still Water"))
        {
            type = name.Contains("Kolam") || name.Contains("Pond") ? FishingWaterType.Pond : FishingWaterType.Lake;
            return true;
        }
        return false;
    }

    /// <summary>Water surface height and type at this XZ, when the water is above the ground.</summary>
    public static bool TrySample(Vector3 point, out float surfaceY, out FishingWaterType type)
    {
        if (!built) Build();
        float bestY = float.NegativeInfinity;
        FishingWaterType bestType = FishingWaterType.Ocean;
        bool found = false;
        void Test(int index)
        {
            Triangle t = triangles[index];
            if (!Height(t, point.x, point.z, out float y) || y <= bestY) return;
            bestY = y;
            bestType = t.type;
            found = true;
        }
        foreach (int index in large) Test(index);
        if (cells.TryGetValue(Key(Cell(point.x), Cell(point.z)), out List<int> list))
            foreach (int index in list) Test(index);
        surfaceY = bestY;
        type = bestType;
        return found && GroundHeight(point) < surfaceY - 0.05f;
    }

    static void Build()
    {
        built = true;
        foreach (MeshRenderer renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!renderer.enabled) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            if (mesh == null) continue;
            Material[] materials = renderer.sharedMaterials;
            bool any = false;
            foreach (Material material in materials) any |= TryGetWaterType(material, out _);
            if (!any) continue;
            if (!mesh.isReadable)
            {
                // Flat fallback (e.g. a sea plane): its bounds at the renderer's height.
                if (!TryGetWaterType(materials[0], out FishingWaterType flatType)) continue;
                Bounds b = renderer.bounds;
                float y = b.max.y;
                Add(new Vector3(b.min.x, y, b.min.z), new Vector3(b.min.x, y, b.max.z), new Vector3(b.max.x, y, b.max.z), flatType);
                Add(new Vector3(b.min.x, y, b.min.z), new Vector3(b.max.x, y, b.max.z), new Vector3(b.max.x, y, b.min.z), flatType);
                continue;
            }
            Vector3[] vertices = mesh.vertices;
            // River meshes carry UV1 in metres (x across, y downstream): its gradient is the flow direction.
            List<Vector2> downstream = new();
            mesh.GetUVs(1, downstream);
            Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (!TryGetWaterType(materials[sub], out FishingWaterType subType)) continue;
                int[] indices = mesh.GetTriangles(sub);
                bool river = subType == FishingWaterType.River && downstream.Count == vertices.Length;
                float flowSpeed = materials[sub].HasProperty("_FlowSpeed") ? materials[sub].GetFloat("_FlowSpeed") : 1.45f;
                for (int i = 0; i + 2 < indices.Length; i += 3)
                {
                    Vector3 a = toWorld.MultiplyPoint3x4(vertices[indices[i]]);
                    Vector3 b = toWorld.MultiplyPoint3x4(vertices[indices[i + 1]]);
                    Vector3 c = toWorld.MultiplyPoint3x4(vertices[indices[i + 2]]);
                    Vector2 flow = river
                        ? Flow(a, b, c, downstream[indices[i]].y, downstream[indices[i + 1]].y, downstream[indices[i + 2]].y, flowSpeed)
                        : Vector2.zero;
                    Add(a, b, c, subType, flow);
                }
            }
        }
    }

    static void Add(Vector3 a, Vector3 b, Vector3 c, FishingWaterType type, Vector2 flow = default)
    {
        int index = triangles.Count;
        triangles.Add(new Triangle { a = a, b = b, c = c, type = type, flow = flow });
        float minX = Mathf.Min(a.x, b.x, c.x), maxX = Mathf.Max(a.x, b.x, c.x);
        float minZ = Mathf.Min(a.z, b.z, c.z), maxZ = Mathf.Max(a.z, b.z, c.z);
        if (maxX - minX > LargeTriangle || maxZ - minZ > LargeTriangle) { large.Add(index); return; }
        for (int x = Cell(minX); x <= Cell(maxX); x++)
            for (int z = Cell(minZ); z <= Cell(maxZ); z++)
            {
                long key = Key(x, z);
                if (!cells.TryGetValue(key, out List<int> list)) cells[key] = list = new List<int>();
                list.Add(index);
            }
    }

    /// <summary>
    /// Downstream direction from the UV1 gradient, times the material's flow speed. Steeper water (rapids, the lip of
    /// a waterfall) runs faster: up to 3.5× on a steep drop.
    /// </summary>
    static Vector2 Flow(Vector3 a, Vector3 b, Vector3 c, float va, float vb, float vc, float speed)
    {
        Vector2 e1 = new(b.x - a.x, b.z - a.z), e2 = new(c.x - a.x, c.z - a.z);
        float det = e1.x * e2.y - e1.y * e2.x;
        if (Mathf.Abs(det) < 1e-5f) return Vector2.zero;
        float dv1 = vb - va, dv2 = vc - va;
        // Solve [e1; e2] * g = [dv1; dv2] for the gradient g of the downstream coordinate.
        Vector2 g = new((dv1 * e2.y - dv2 * e1.y) / det, (e1.x * dv2 - e2.x * dv1) / det);
        if (g.sqrMagnitude < 1e-6f) return Vector2.zero;
        Vector2 dir = g.normalized;
        float dy1 = b.y - a.y, dy2 = c.y - a.y;
        Vector2 h = new((dy1 * e2.y - dy2 * e1.y) / det, (e1.x * dy2 - e2.x * dy1) / det);
        float drop = Mathf.Max(0f, -Vector2.Dot(h, dir));   // metres down per metre downstream
        return dir * speed * (1f + Mathf.Clamp(drop * 6f, 0f, 2.5f));
    }

    /// <summary>River current at this point (m/s on XZ). False on still water, sea or land.</summary>
    public static bool TrySampleCurrent(Vector3 point, out Vector3 current, out float surfaceY)
    {
        if (!built) Build();
        float best = float.NegativeInfinity;
        Vector2 flow = Vector2.zero;
        void Test(int index)
        {
            Triangle t = triangles[index];
            if (!Height(t, point.x, point.z, out float y) || y <= best) return;
            best = y;
            flow = t.flow;
        }
        foreach (int index in large) Test(index);
        if (cells.TryGetValue(Key(Cell(point.x), Cell(point.z)), out List<int> list))
            foreach (int index in list) Test(index);
        surfaceY = best;
        current = new Vector3(flow.x, 0f, flow.y);
        return flow.sqrMagnitude > 0.0001f;
    }

    static bool Height(Triangle t, float x, float z, out float y)
    {
        y = 0f;
        float d = (t.b.z - t.c.z) * (t.a.x - t.c.x) + (t.c.x - t.b.x) * (t.a.z - t.c.z);
        if (Mathf.Abs(d) < 1e-6f) return false;
        float u = ((t.b.z - t.c.z) * (x - t.c.x) + (t.c.x - t.b.x) * (z - t.c.z)) / d;
        float v = ((t.c.z - t.a.z) * (x - t.c.x) + (t.a.x - t.c.x) * (z - t.c.z)) / d;
        float w = 1f - u - v;
        const float edge = -0.001f;
        if (u < edge || v < edge || w < edge) return false;
        y = u * t.a.y + v * t.b.y + w * t.c.y;
        return true;
    }

    /// <summary>Highest terrain under the point (tiles of neighbouring islands overlap).</summary>
    public static float GroundHeight(Vector3 point)
    {
        float best = float.NegativeInfinity;
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (point.x < origin.x || point.z < origin.z || point.x > origin.x + size.x || point.z > origin.z + size.z) continue;
            best = Mathf.Max(best, terrain.SampleHeight(point) + origin.y);
        }
        return best;
    }

    static int Cell(float value) => Mathf.FloorToInt(value / CellSize);
    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
}
