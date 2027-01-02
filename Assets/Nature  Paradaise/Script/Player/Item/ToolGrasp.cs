using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One hand taking hold of a handle: the palm lies against it, the handle runs across the fingers, and every finger bends
/// until it touches. The tool itself never moves; the thickness and course of the handle are measured on its own mesh.
/// </summary>
public sealed class ToolGrasp
{
    /// <summary>A handle near one point of a tool: middle and direction in the tool's own space (metres), and its radius.</summary>
    public struct Handle { public Vector3 middle, along; public float radius; public bool found; }

    readonly PlayerHeldTools.Grip grip;
    readonly Transform shoulder, elbow, hand;
    readonly Vector3 palmOffset;
    readonly float unit;
    GameObject measured;
    Vector3 measuredAt;
    Handle handle;
    float sign;
    /// <summary>How far the last grasp had to turn the hand, and how far the palm ended from the handle (for the test).</summary>
    public float Turned { get; private set; }
    public float Gap { get; private set; }
    public Handle Held => handle;

    public ToolGrasp(Transform hand, float side)
    {
        this.hand = hand;
        elbow = hand != null ? hand.parent : null;
        shoulder = elbow != null ? elbow.parent : null;
        grip = PlayerHeldTools.GripOf(hand, side);
        palmOffset = PlayerHeldTools.PalmOffset(hand);
        unit = palmOffset.magnitude / .75f;
    }

    public void Forget() => sign = 0f;

    /// <summary>Takes hold of the tool at a point of it (the tool's own space, before its scale).</summary>
    public void Hold(Transform tool, Vector3 at, float weight, bool carries, PlayerToolVisualCatalog.Entry entry = null)
    {
        if (tool == null || shoulder == null || grip.fingers.Count == 0 || weight <= 0f) return;
        if (measured != tool.gameObject || (measuredAt - at).sqrMagnitude > 1e-8f) { measured = tool.gameObject; measuredAt = at; handle = entry != null && entry.handleRadius > 0f ? new Handle { found = true, radius = entry.handleRadius, middle = entry.handleMiddle * entry.scale, along = entry.handleAlong.normalized } : Measure(tool, at); sign = 0f; }
        if (!handle.found) return;
        Vector3 place = tool.position; Quaternion turn = tool.rotation;
        Vector3 middle = place + turn * handle.middle, along = turn * handle.along;
        Quaternion frame = hand.rotation * grip.frame;
        Vector3 fingers = frame * Vector3.forward, thumb = frame * Vector3.up;
        float same = Vector3.Dot(thumb, along);
        if (sign == 0f || same * sign < -.5f) sign = same < 0f ? -1f : 1f;
        along *= sign;
        // The shortest turn that lays the handle across the palm, then a bit towards a straight wrist.
        Vector3 ahead = Quaternion.FromToRotation(thumb, along) * fingers, straight = Vector3.ProjectOnPlane(hand.position - elbow.position, along);
        float level = straight.magnitude / Mathf.Max(.001f, Vector3.Distance(hand.position, elbow.position));
        if (level > .2f) ahead = Quaternion.AngleAxis(Vector3.SignedAngle(ahead, straight, along) * .4f * level, along) * ahead;
        ahead = Vector3.ProjectOnPlane(ahead, along).normalized;
        Quaternion wrist = Quaternion.LookRotation(ahead, along) * Quaternion.Inverse(grip.frame);
        Turned = Quaternion.Angle(hand.rotation, wrist);
        Vector3 palm = Vector3.Cross(ahead, along) * grip.side;
        float deep = unit * .19f + handle.radius;
        Vector3 pole = elbow.position - shoulder.position;
        PlayerHeldTools.Reach(shoulder, elbow, hand, palmOffset, middle - palm * deep, wrist, pole, weight);
        Vector3 left = hand.position + hand.rotation * palmOffset + hand.rotation * Quaternion.Inverse(wrist) * palm * deep - middle;
        Gap = left.magnitude;
        // The tool hangs on the hand in the hierarchy: back to where it was, or along with a hand that could not reach it.
        if (carries) tool.SetPositionAndRotation(place + left * weight, turn);
        middle += left * weight;
        Wrap(middle, along, ahead, palm, weight);
    }

    void Wrap(Vector3 middle, Vector3 along, Vector3 ahead, Vector3 palm, float weight)
    {
        float round = handle.radius + unit * .105f;
        foreach (Transform[] chain in grip.fingers)
        {
            Vector3 way = ahead;
            for (int i = 0; i + 1 < chain.Length; i++)
            {
                way = Around(chain[i].position, Vector3.Distance(chain[i].position, chain[i + 1].position), middle, along, round, way, 100f);
                PlayerHeldTools.Bend(chain[i], chain[i + 1], way, weight);
            }
        }
        if (grip.thumb == null) return;
        Vector3 over = (palm + ahead * .35f).normalized;
        for (int i = 0; i + 1 < grip.thumb.Length; i++)
        {
            float length = Vector3.Distance(grip.thumb[i].position, grip.thumb[i + 1].position);
            over = Around(grip.thumb[i].position, length * .9f, middle, along, round * 1.05f, over, 75f);
            PlayerHeldTools.Bend(grip.thumb[i], grip.thumb[i + 1], (over * .9f + along * (i == 0 ? .5f : .3f)).normalized, weight);
        }
    }

    /// <summary>The direction in which a bone of a given length ends on a circle around the handle, going on around it.</summary>
    static Vector3 Around(Vector3 from, float length, Vector3 middle, Vector3 along, float round, Vector3 before, float most)
    {
        Vector3 to = Vector3.ProjectOnPlane(middle - from, along);
        float far = to.magnitude;
        if (far < 1e-5f || length < 1e-5f) return before;
        float open = Mathf.Acos(Mathf.Clamp((far * far + length * length - round * round) / (2f * far * length), -1f, 1f)) * Mathf.Rad2Deg;
        to /= far;
        Vector3 one = Quaternion.AngleAxis(open, along) * to, two = Quaternion.AngleAxis(-open, along) * to;
        return Vector3.RotateTowards(before, Vector3.Dot(one, before) > Vector3.Dot(two, before) ? one : two, most * Mathf.Deg2Rad, 0f).normalized;
    }

    /// <summary>Cuts the mesh across at the point and looks for the closed outline there, in the direction where it is thinnest.</summary>
    public static Handle Measure(Transform tool, Vector3 at)
    {
        var best = new Handle(); float least = 0f;
        Vector3 scale = tool.lossyScale; at = Vector3.Scale(at, scale);
        var solids = new List<(Vector3[] points, int[] faces)>();
        foreach (var filter in tool.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || !filter.sharedMesh.isReadable) continue;
            var points = filter.sharedMesh.vertices;
            for (int i = 0; i < points.Length; i++) points[i] = Vector3.Scale(tool.InverseTransformPoint(filter.transform.TransformPoint(points[i])), scale);
            solids.Add((points, filter.sharedMesh.triangles));
        }
        foreach (Vector3 along in new[] { Vector3.forward, Vector3.right, Vector3.up })
        {
            var outlines = new List<(Bounds box, float round)>();
            foreach (var (points, faces) in solids)
            {
                var lines = new List<(Vector3 a, Vector3 b)>();
                for (int i = 0; i < faces.Length; i += 3)
                {
                    Vector3 first = default; int cuts = 0;
                    for (int e = 0; e < 3; e++)
                    {
                        Vector3 p = points[faces[i + e]], q = points[faces[i + (e + 1) % 3]];
                        float u = Vector3.Dot(p - at, along) + 1.3e-5f, v = Vector3.Dot(q - at, along) + 1.3e-5f;
                        if (u > 0f == v > 0f) continue;
                        Vector3 cut = Vector3.Lerp(p, q, u / (u - v));
                        if (cuts++ == 0) first = cut; else lines.Add((first, cut));
                    }
                }
                // Lines that share an end belong to one outline.
                var owner = new Dictionary<Vector3Int, int>(); var parent = new List<int>();
                int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
                int At(Vector3 p) { var key = Vector3Int.RoundToInt(p * 2000f); if (!owner.TryGetValue(key, out int i)) { owner[key] = i = parent.Count; parent.Add(i); } return i; }
                var ends = new List<(int, Vector3, Vector3)>();
                foreach (var (a, b) in lines) { int i = At(a), j = At(b); parent[Root(i)] = Root(j); ends.Add((i, a, b)); }
                var boxes = new Dictionary<int, Bounds>();
                foreach (var (i, a, b) in ends) { int r = Root(i); if (!boxes.TryGetValue(r, out var box)) box = new Bounds(a, Vector3.zero); box.Encapsulate(a); box.Encapsulate(b); boxes[r] = box; }
                foreach (var box in boxes.Values) outlines.Add((box, (box.size.x + box.size.y + box.size.z) * .25f));
            }
            // Of the outlines about equally near, the widest one: trims and seams have small outlines of their own.
            float near = .05f;
            foreach (var (box, round) in outlines) if (round >= .004f && round <= .075f) near = Mathf.Min(near, Mathf.Sqrt(box.SqrDistance(at)));
            Handle here = default;
            foreach (var (box, round) in outlines)
                if (round >= .004f && round <= .075f && round > here.radius && Mathf.Sqrt(box.SqrDistance(at)) <= near + .004f && near < .05f) here = new Handle { found = true, middle = box.center, along = along, radius = round };
            float cost = here.radius + near * .5f;
            if (!here.found || (best.found && cost >= least)) continue;
            best = here; least = along == Vector3.forward ? cost * .7f : cost;
        }
        return best;
    }
}

/// <summary>After every pose of arms and tool: both hands close around it.</summary>
[DefaultExecutionOrder(1250), DisallowMultipleComponent]
public sealed class HeldToolGrasp : MonoBehaviour
{
    PlayerHeldTools tools;
    void Awake() => tools = GetComponent<PlayerHeldTools>();
    PlayerGatheringTool gathering;
    void LateUpdate() { if (tools != null) tools.Grasp(); if (gathering == null) gathering = GetComponent<PlayerGatheringTool>(); if (gathering != null) gathering.HoldCarried(); }
}
