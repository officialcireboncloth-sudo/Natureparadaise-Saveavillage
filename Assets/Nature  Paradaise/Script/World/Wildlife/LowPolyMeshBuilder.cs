using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tiny flat-shaded mesh builder for the small runtime wildlife and water dressing (crabs, frogs, lily pads, reeds).
/// Every triangle gets its own vertices and face normal, which gives the faceted hand-made low-poly look.
/// </summary>
public sealed class LowPolyMeshBuilder
{
    readonly List<Vector3> vertices = new();
    readonly List<Vector3> normals = new();
    readonly List<List<int>> submeshes = new();

    public LowPolyMeshBuilder(int submeshCount)
    {
        for (int i = 0; i < submeshCount; i++) submeshes.Add(new List<int>());
    }

    // While set, every triangle is turned to face away from this point (closed convex parts) or along this direction (flat parts).
    Vector3? outwardFrom, facing;
    /// <summary>When set, upward-facing triangles go to this submesh (moss on rocks).</summary>
    public int topSubmesh = -1;

    public void Triangle(Vector3 a, Vector3 b, Vector3 c, int sub = 0)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a);
        if (normal.sqrMagnitude < 1e-12f) return;
        Vector3 wanted = outwardFrom.HasValue ? (a + b + c) / 3f - outwardFrom.Value : facing ?? normal;
        if (Vector3.Dot(normal, wanted) < 0f) { (b, c) = (c, b); normal = -normal; }
        normal.Normalize();
        if (topSubmesh >= 0 && normal.y > .62f) sub = topSubmesh;
        int start = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        normals.Add(normal); normals.Add(normal); normals.Add(normal);
        var list = submeshes[sub];
        list.Add(start); list.Add(start + 1); list.Add(start + 2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub = 0)
    {
        Triangle(a, b, c, sub);
        Triangle(a, c, d, sub);
    }

    /// <summary>Faceted ellipsoid: a few segments around and rings from top to bottom.</summary>
    public void Ellipsoid(Vector3 centre, Vector3 radii, Quaternion rotation, int segments, int rings, int sub = 0, float jitter = 0f, int seed = 0)
    {
        outwardFrom = centre;
        var random = new System.Random(seed);
        var grid = new Vector3[rings + 1, segments];
        for (int r = 0; r <= rings; r++)
        {
            float phi = Mathf.PI * r / rings;
            for (int s = 0; s < segments; s++)
            {
                float theta = 2f * Mathf.PI * s / segments;
                Vector3 unit = new(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                float bump = jitter > 0f && r > 0 && r < rings ? 1f + ((float)random.NextDouble() * 2f - 1f) * jitter : 1f;
                grid[r, s] = centre + rotation * Vector3.Scale(unit, radii) * bump;
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int n = (s + 1) % segments;
                Vector3 a = grid[r, s], b = grid[r, n], c = grid[r + 1, n], d = grid[r + 1, s];
                if (r == 0) Triangle(a, c, d, sub);
                else if (r == rings - 1) Triangle(a, b, d, sub);
                else Quad(a, b, c, d, sub);
            }
        outwardFrom = null;
    }

    public void Box(Vector3 centre, Vector3 size, Quaternion rotation, int sub = 0)
    {
        Vector3 h = size * .5f;
        outwardFrom = centre;
        Vector3 P(float x, float y, float z) => centre + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
        Quad(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), sub);     // top
        Quad(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), sub); // bottom
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), sub);     // front
        Quad(P(1, -1, -1), P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), sub); // back
        Quad(P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), sub); // left
        Quad(P(1, -1, 1), P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), sub);     // right
        outwardFrom = null;
    }

    /// <summary>Thin limb from one point to another (a square tube).</summary>
    public void Limb(Vector3 from, Vector3 to, float thickness, int sub = 0)
    {
        Vector3 axis = to - from;
        if (axis.sqrMagnitude < 1e-8f) return;
        Box((from + to) * .5f, new Vector3(thickness, thickness, axis.magnitude), Quaternion.LookRotation(axis.normalized), sub);
    }

    /// <summary>Flat pieces (pads, leaves): faces turned toward this direction.</summary>
    public void FlatFacing(Vector3? direction) => facing = direction;

    public Mesh Build(string name)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.subMeshCount = submeshes.Count;
        for (int i = 0; i < submeshes.Count; i++) mesh.SetTriangles(submeshes[i], i);
        mesh.RecalculateBounds();
        mesh.UploadMeshData(true);
        return mesh;
    }

    /// <summary>Opaque URP Lit material for the runtime wildlife; instanced so many copies cost few draw calls.</summary>
    public static Material MakeMaterial(string name, Color color, float smoothness = .2f, bool doubleSided = false)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { name = name, enableInstancing = true };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (doubleSided && material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        if (doubleSided) material.doubleSidedGI = true;
        return material;
    }
}
