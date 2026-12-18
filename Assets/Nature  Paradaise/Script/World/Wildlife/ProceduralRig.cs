using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Rigs a static four-legged animal mesh at runtime: bones for body, head, jaw (crocodile), two tail segments and four
/// legs, with every vertex weighted by where it sits on the body (along the length, height and side). The model's
/// MeshRenderer becomes a SkinnedMeshRenderer driven by <see cref="Pose"/>. The body must lie along the mesh X axis;
/// which end is the head is found from the detail (eyes, ears, teeth make the head end denser).
/// </summary>
public sealed class ProceduralRig
{
    public enum Kind { Boar, Crocodile }

    sealed class Layout
    {
        public Mesh skinned;
        public Vector3[] bonePositions;
        public float headSign, length, height;
        public Vector3 headTip;
    }

    // Bone order in the skinned mesh.
    const int Body = 0, Head = 1, Jaw = 2, Tail1 = 3, Tail2 = 4, LegFL = 5, LegFR = 6, LegBL = 7, LegBR = 8, BoneCount = 9;
    static readonly Dictionary<(Mesh, Kind), Layout> Cache = new();

    readonly Transform[] bones = new Transform[BoneCount];
    readonly Quaternion[] rest = new Quaternion[BoneCount];
    Layout layout;

    /// <summary>1 when the head is at +X in model space, -1 at -X.</summary>
    public float HeadSign => layout.headSign;
    public float Length => layout.length;
    public float Height => layout.height;
    /// <summary>Snout tip in the model's local space.</summary>
    public Vector3 HeadTipLocal => layout.headTip;
    public Transform HeadBone => bones[Head];

    public static ProceduralRig Build(GameObject model, Kind kind)
    {
        var filter = model.GetComponentInChildren<MeshFilter>();
        var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
        if (filter == null || renderer == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return null;
        Mesh source = filter.sharedMesh;
        if (!Cache.TryGetValue((source, kind), out Layout layout)) Cache[(source, kind)] = layout = MakeLayout(source, kind);

        var rig = new ProceduralRig { layout = layout };
        Transform holder = filter.transform;
        Material[] materials = renderer.sharedMaterials;
        Object.Destroy(renderer);
        Object.Destroy(filter);

        string[] names = { "Body", "Head", "Jaw", "Tail1", "Tail2", "LegFL", "LegFR", "LegBL", "LegBR" };
        int[] parent = { -1, Body, Head, Body, Tail1, Body, Body, Body, Body };
        for (int i = 0; i < BoneCount; i++)
        {
            var bone = new GameObject(names[i]).transform;
            bone.SetParent(parent[i] < 0 ? holder : rig.bones[parent[i]], false);
            Vector3 parentPos = parent[i] < 0 ? Vector3.zero : layout.bonePositions[parent[i]];
            bone.localPosition = layout.bonePositions[i] - parentPos;
            rig.bones[i] = bone;
            rig.rest[i] = bone.localRotation;
        }
        var skin = holder.gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = layout.skinned;
        skin.bones = rig.bones;
        skin.rootBone = rig.bones[Body];
        skin.sharedMaterials = materials;
        skin.shadowCastingMode = ShadowCastingMode.On;
        skin.lightProbeUsage = LightProbeUsage.Off;
        skin.reflectionProbeUsage = ReflectionProbeUsage.Off;
        Bounds b = layout.skinned.bounds;
        b.center -= layout.bonePositions[Body];
        b.Expand(new Vector3(.6f, .6f, .6f));
        skin.localBounds = b;
        return rig;
    }

    /// <summary>
    /// Poses the animal. gait: walk cycle phase in radians; stride: 0 standing .. 1 full gallop; headPitch: degrees, +
    /// nods down; headYaw: degrees, + turns left; jaw: 0 closed .. 1 wide open; tail: -1..1 side swing; breathe: 0..1.
    /// </summary>
    public void Pose(float gait, float stride, float headPitch, float headYaw, float jaw, float tail, float breathe)
    {
        float s = layout.headSign;
        float swing = 32f * stride;
        // Diagonal pairs move together (trot): front-left with back-right.
        SetPitch(LegFL, Mathf.Sin(gait) * swing);
        SetPitch(LegBR, Mathf.Sin(gait) * swing);
        SetPitch(LegFR, Mathf.Sin(gait + Mathf.PI) * swing);
        SetPitch(LegBL, Mathf.Sin(gait + Mathf.PI) * swing);
        // Body: bob with each step and a slow breath.
        bones[Body].localPosition = layout.bonePositions[Body] + Vector3.up * (Mathf.Abs(Mathf.Sin(gait)) * .035f * stride * layout.height
                                                                               + Mathf.Sin(breathe * Mathf.PI * 2f) * .006f * layout.height);
        bones[Body].localRotation = rest[Body] * Quaternion.AngleAxis(Mathf.Sin(gait * 2f) * 2f * stride, Vector3.forward * s);
        bones[Head].localRotation = rest[Head] * Quaternion.AngleAxis(headYaw * s, Vector3.up) * Quaternion.AngleAxis(-headPitch, Vector3.forward * s);
        bones[Jaw].localRotation = rest[Jaw] * Quaternion.AngleAxis(-jaw * 28f, Vector3.forward * s);
        bones[Tail1].localRotation = rest[Tail1] * Quaternion.AngleAxis(tail * 14f, Vector3.up);
        bones[Tail2].localRotation = rest[Tail2] * Quaternion.AngleAxis(tail * 22f, Vector3.up);
    }

    void SetPitch(int bone, float degrees) =>
        bones[bone].localRotation = rest[bone] * Quaternion.AngleAxis(degrees * layout.headSign, Vector3.forward);

    static Layout MakeLayout(Mesh mesh, Kind kind)
    {
        Vector3[] v = mesh.vertices;
        Bounds bounds = mesh.bounds;
        float xMin = bounds.min.x, length = Mathf.Max(.01f, bounds.size.x), yMin = bounds.min.y, height = Mathf.Max(.01f, bounds.size.y);
        float zMid = bounds.center.z, halfWidth = Mathf.Max(.01f, bounds.extents.z);

        // The head end carries more detail (eyes, ears, tusks or teeth) than the rump or the tail tip.
        int low = 0, high = 0;
        foreach (Vector3 p in v)
        {
            float t = (p.x - xMin) / length;
            if (t < .22f) low++; else if (t > .78f) high++;
        }
        float s = high >= low ? 1f : -1f;
        float U(Vector3 p) => s > 0f ? (p.x - xMin) / length : 1f - (p.x - xMin) / length;
        float XAt(float u) => s > 0f ? xMin + u * length : xMin + (1f - u) * length;

        bool croc = kind == Kind.Crocodile;
        float neck = croc ? .76f : .72f;
        float jawU = .79f, mouthY = yMin + height * .36f;
        float tail1 = croc ? .42f : .1f, tail2 = croc ? .2f : .04f;
        float legTop = yMin + height * (croc ? .34f : .42f);
        float legFrom = croc ? .3f : .08f, legTo = croc ? .76f : .74f, legSplit = croc ? .55f : .42f;

        bool IsLeg(Vector3 p, float u)
        {
            if (p.y > legTop || u < legFrom || u > legTo) return false;
            // Crocodile legs splay sideways from a belly that lies almost on the ground.
            return !croc || Mathf.Abs(p.z - zMid) > halfWidth * .55f;
        }
        int LegOf(Vector3 p, float u) => (u > legSplit ? 0 : 2) + (p.z - zMid >= 0f ? 0 : 1) + LegFL;

        // Leg pivots at the hips, above the middle of each leg's vertices.
        var sums = new Vector3[4];
        var counts = new int[4];
        foreach (Vector3 p in v)
        {
            float u = U(p);
            if (!IsLeg(p, u)) continue;
            int leg = LegOf(p, u) - LegFL;
            sums[leg] += p;
            counts[leg]++;
        }
        var positions = new Vector3[BoneCount];
        float bodyY = legTop + (bounds.max.y - legTop) * .3f;
        positions[Body] = new Vector3(XAt(.5f), bodyY, zMid);
        positions[Head] = new Vector3(XAt(neck), yMin + height * (croc ? .45f : .62f), zMid);
        positions[Jaw] = new Vector3(XAt(jawU), mouthY, zMid);
        positions[Tail1] = new Vector3(XAt(tail1), yMin + height * (croc ? .4f : .7f), zMid);
        positions[Tail2] = new Vector3(XAt(tail2), yMin + height * (croc ? .35f : .68f), zMid);
        for (int leg = 0; leg < 4; leg++)
        {
            Vector3 centre = counts[leg] > 0 ? sums[leg] / counts[leg]
                : new Vector3(XAt(leg < 2 ? legTo - .08f : legFrom + .08f), legTop, zMid + (leg % 2 == 0 ? 1f : -1f) * halfWidth * .6f);
            positions[LegFL + leg] = new Vector3(centre.x, legTop, centre.z);
        }

        // Weights: legs are rigid; head and tail blend into the body over a short band.
        var weights = new BoneWeight[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = v[i];
            float u = U(p);
            if (IsLeg(p, u)) { weights[i] = One(LegOf(p, u)); continue; }
            if (croc && u > jawU && p.y < mouthY) { weights[i] = One(Jaw); continue; }
            if (u > neck - .04f)
            {
                float t = Mathf.InverseLerp(neck - .04f, neck + .04f, u);
                weights[i] = Two(Head, t, Body);
                continue;
            }
            if (u < tail1 + .03f)
            {
                if (u < tail2 + .03f)
                {
                    float t = Mathf.InverseLerp(tail2 + .03f, tail2 - .03f, u);
                    weights[i] = Two(Tail2, t, Tail1);
                }
                else
                {
                    float t = Mathf.InverseLerp(tail1 + .03f, tail1 - .03f, u);
                    weights[i] = Two(Tail1, t, Body);
                }
                continue;
            }
            weights[i] = One(Body);
        }

        Mesh skinned = Object.Instantiate(mesh);
        skinned.name = mesh.name + " (rigged)";
        skinned.boneWeights = weights;
        var bind = new Matrix4x4[BoneCount];
        for (int i = 0; i < BoneCount; i++) bind[i] = Matrix4x4.Translate(-positions[i]);
        skinned.bindposes = bind;

        // Snout tip: the furthest head vertex along the body.
        Vector3 tip = positions[Head];
        float best = -1f;
        foreach (Vector3 p in v)
        {
            float u = U(p);
            if (u > best) { best = u; tip = p; }
        }
        tip.y = positions[Head].y;
        return new Layout { skinned = skinned, bonePositions = positions, headSign = s, length = length, height = height, headTip = tip };
    }

    static BoneWeight One(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

    static BoneWeight Two(int a, float weightA, int b)
    {
        weightA = Mathf.Clamp01(weightA);
        return new BoneWeight { boneIndex0 = a, weight0 = weightA, boneIndex1 = b, weight1 = 1f - weightA };
    }
}
