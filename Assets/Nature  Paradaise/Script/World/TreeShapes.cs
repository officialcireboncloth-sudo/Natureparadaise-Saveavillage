using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Where the leaves and the wood of each tree really are: a coarse grid of how much of it stands in every part of its box.
/// Measured in the editor (PulauPrototipe.Tajuk), because the meshes of a tree cannot be read while playing.
/// </summary>
public static class TreeShapes
{
    public const int Side = 20;
    /// <summary>One unit of the grid is this much optical depth across one cell.</summary>
    public const float Unit = 1f / 64f;
    public const string Path = "Effects/TreeShapes";

    public sealed class Shape { public Bounds box; public byte[] cells; }
    static Dictionary<string, Shape> known;

    public static string KeyOf(Mesh mesh) => mesh.name + "#" + mesh.vertexCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Forget() => known = null;

    public static Shape Of(Mesh mesh)
    {
        if (known == null) Load();
        return mesh != null && known.TryGetValue(KeyOf(mesh), out Shape shape) ? shape : null;
    }

    static void Load()
    {
        known = new Dictionary<string, Shape>();
        var file = Resources.Load<TextAsset>(Path);
        if (file == null) return;
        using var read = new BinaryReader(new MemoryStream(file.bytes));
        if (read.ReadInt32() != Side) return;
        for (int n = read.ReadInt32(); n > 0; n--)
        {
            string key = read.ReadString();
            Vector3 Three() => new(read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
            Vector3 centre = Three(), size = Three();
            known[key] = new Shape { box = new Bounds(centre, size), cells = read.ReadBytes(Side * Side * Side) };
        }
    }

    /// <summary>How much of the tree lies on the way from a point to the camera: 0 nothing, .7 about half hidden, 2 and more a wall.</summary>
    public static float Along(Shape shape, Transform tree, Vector3 from, Vector3 way, float far)
    {
        Vector3 p = tree.InverseTransformPoint(from), d = tree.InverseTransformVector(way * far), low = shape.box.min, size = shape.box.size;
        float enter = 0f, leave = 1f;
        for (int a = 0; a < 3; a++)
        {
            if (Mathf.Abs(d[a]) < 1e-6f) { if (p[a] < low[a] || p[a] > low[a] + size[a]) return 0f; continue; }
            float t0 = (low[a] - p[a]) / d[a], t1 = (low[a] + size[a] - p[a]) / d[a];
            if (t0 > t1) (t0, t1) = (t1, t0);
            enter = Mathf.Max(enter, t0); leave = Mathf.Min(leave, t1);
        }
        if (leave <= enter) return 0f;
        float cell = (size.x + size.y + size.z) / (3f * Side), length = d.magnitude * (leave - enter);
        int steps = Mathf.Clamp(Mathf.CeilToInt(length / cell * 1.5f), 1, 80);
        float sum = 0f, each = length / steps / cell * Unit;
        for (int i = 0; i < steps; i++)
        {
            Vector3 q = p + d * Mathf.Lerp(enter, leave, (i + .5f) / steps) - low;
            int x = Cell(q.x, size.x), y = Cell(q.y, size.y), z = Cell(q.z, size.z);
            sum += shape.cells[(y * Side + z) * Side + x] * each;
        }
        return sum;
    }

    public static int Cell(float at, float size) => Mathf.Clamp((int)(at / Mathf.Max(1e-5f, size) * Side), 0, Side - 1);
}
