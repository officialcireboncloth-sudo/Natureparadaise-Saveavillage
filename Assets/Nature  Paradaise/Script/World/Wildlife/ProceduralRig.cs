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
    public enum Kind { Boar, Crocodile, Lizard, Cow }

    sealed class Layout
    {
        public Mesh skinned;
        public Vector3[] bonePositions;
        public float headSign, length, height;
        /// <summary>Degrees the jaw bone turns up from the modelled pose to shut the mouth (models are often made gaping).</summary>
        public float jawClose;
        public Vector3 headTip;
    }

    // Bone order in the skinned mesh.
    const int Body = 0, Head = 1, Jaw = 2, Tail1 = 3, Tail2 = 4, LegFL = 5, LegFR = 6, LegBL = 7, LegBR = 8, BoneCount = 9;
    static readonly Dictionary<(Mesh, Kind, float), Layout> Cache = new();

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

    /// <param name="headSign">1 or -1 when the head end (+X or -X) is known; 0 guesses it from the mesh detail.</param>
    public static ProceduralRig Build(GameObject model, Kind kind, float headSign = 0f)
    {
        var filter = model.GetComponentInChildren<MeshFilter>();
        var renderer = filter != null ? filter.GetComponent<MeshRenderer>() : null;
        if (filter == null || renderer == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return null;
        Mesh source = filter.sharedMesh;
        headSign = headSign > 0f ? 1f : headSign < 0f ? -1f : 0f;
        // Unity unloads the rigged copy once nothing uses it (scene change, UnloadUnusedAssets): build it again then.
        if (!Cache.TryGetValue((source, kind, headSign), out Layout layout) || layout.skinned == null)
            Cache[(source, kind, headSign)] = layout = MakeLayout(source, kind, headSign);

        var rig = new ProceduralRig { layout = layout };
        Transform holder = filter.transform;
        Material[] materials = renderer.sharedMaterials;
        // Edit-mode previews rig too, where only DestroyImmediate is allowed.
        if (Application.isPlaying) { Object.Destroy(renderer); Object.Destroy(filter); }
        else { Object.DestroyImmediate(renderer); Object.DestroyImmediate(filter); }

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
        // jaw 0 shuts the mouth (even when the model was made gaping), 1 opens it a little past the modelled pose.
        bones[Jaw].localRotation = rest[Jaw] * Quaternion.AngleAxis(Mathf.Lerp(layout.jawClose, -8f, Mathf.Clamp01(jaw)), Vector3.forward * s);
        bones[Tail1].localRotation = rest[Tail1] * Quaternion.AngleAxis(tail * 14f, Vector3.up);
        bones[Tail2].localRotation = rest[Tail2] * Quaternion.AngleAxis(tail * 22f, Vector3.up);
    }

    void SetPitch(int bone, float degrees) =>
        bones[bone].localRotation = rest[bone] * Quaternion.AngleAxis(degrees * layout.headSign, Vector3.forward);

    /// <summary>1 when a body lying along X has its head at +X, -1 at -X: the head end carries more detail.</summary>
    public static float HeadSignOf(Mesh mesh)
    {
        if (mesh == null || !mesh.isReadable) return 1f;
        Bounds bounds = mesh.bounds;
        float xMin = bounds.min.x, length = Mathf.Max(.01f, bounds.size.x);
        int low = 0, high = 0;
        foreach (Vector3 p in mesh.vertices)
        {
            float t = (p.x - xMin) / length;
            if (t < .22f) low++; else if (t > .78f) high++;
        }
        return high >= low ? 1f : -1f;
    }

    static Layout MakeLayout(Mesh mesh, Kind kind, float headSign)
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
        float s = headSign != 0f ? headSign : high >= low ? 1f : -1f;
        float U(Vector3 p) => s > 0f ? (p.x - xMin) / length : 1f - (p.x - xMin) / length;
        float XAt(float u) => s > 0f ? xMin + u * length : xMin + (1f - u) * length;

        // Lizards (biawak) share the crocodile's low, splayed build but keep their mouth as modelled.
        bool croc = kind == Kind.Crocodile || kind == Kind.Lizard, jawed = kind == Kind.Crocodile;
        // Cows: long neck and legs, front legs reach far forward, a deep belly and udder between the legs.
        bool cow = kind == Kind.Cow;
        float neck = croc ? .76f : cow ? .8f : .72f;
        float jawU = .79f, mouthY = yMin + height * .36f;
        float tail1 = croc ? .42f : cow ? .07f : .1f, tail2 = croc ? .2f : cow ? .03f : .04f;
        float legTop = yMin + height * (croc ? .34f : cow ? .4f : .42f);
        float legFrom = croc ? .3f : cow ? .04f : .08f, legTo = croc ? .76f : cow ? .9f : .74f, legSplit = croc ? .55f : cow ? .5f : .42f;

        bool IsLeg(Vector3 p, float u)
        {
            if (p.y > legTop || u < legFrom || u > legTo) return false;
            // Crocodile legs splay sideways from a belly that lies almost on the ground.
            if (croc) return Mathf.Abs(p.z - zMid) > halfWidth * .55f;
            // A cow's belly and udder hang between the legs, down the middle: they stay with the body.
            return !cow || Mathf.Abs(p.z - zMid) > halfWidth * .3f || p.y < yMin + height * .12f;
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
        positions[Head] = new Vector3(XAt(neck), yMin + height * (croc ? .45f : cow ? .7f : .62f), zMid);
        positions[Jaw] = new Vector3(XAt(jawU), mouthY, zMid);
        positions[Tail1] = new Vector3(XAt(tail1), yMin + height * (croc ? .4f : .7f), zMid);
        positions[Tail2] = new Vector3(XAt(tail2), yMin + height * (croc ? .35f : .68f), zMid);
        for (int leg = 0; leg < 4; leg++)
        {
            Vector3 centre = counts[leg] > 0 ? sums[leg] / counts[leg]
                : new Vector3(XAt(leg < 2 ? legTo - .08f : legFrom + .08f), legTop, zMid + (leg % 2 == 0 ? 1f : -1f) * halfWidth * .6f);
            positions[LegFL + leg] = new Vector3(centre.x, legTop, centre.z);
        }

        // The open mouth: the widest empty wedge seen from the jaw hinge. Below its middle is the lower jaw.
        float jawSplit = 0f, jawClose = 0f;
        if (jawed) MouthWedge(v, positions[Jaw], U, jawU, length, out jawSplit, out jawClose);
        bool InLowerJaw(Vector3 p, float u) =>
            u > jawU && Mathf.Atan2(p.y - positions[Jaw].y, Mathf.Abs(p.x - positions[Jaw].x)) * Mathf.Rad2Deg < jawSplit;

        // Weights: legs are rigid; head and tail blend into the body over a short band.
        var weights = new BoneWeight[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 p = v[i];
            float u = U(p);
            if (IsLeg(p, u))
            {
                // Cow legs blend into the body over their top tenth, so the hip and shoulder do not tear.
                weights[i] = cow ? Two(LegOf(p, u), Mathf.InverseLerp(legTop, legTop - height * .1f, p.y), Body) : One(LegOf(p, u));
                continue;
            }
            if (jawed && InLowerJaw(p, u)) { weights[i] = One(Jaw); continue; }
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
        return new Layout { skinned = skinned, bonePositions = positions, headSign = s, length = length, height = height, headTip = tip, jawClose = jawClose };
    }

    /// <summary>
    /// Finds the open mouth on the front of the snout: seen from the hinge at the corner of the mouth, the vertices of
    /// the upper and lower jaw fill two angle ranges with an empty wedge between them. Teeth are thin and few, so a
    /// degree holding only a handful of vertices counts as empty. split: the wedge's middle angle (lower jaw below it);
    /// close: how many degrees the lower jaw turns up to shut. A model made with its mouth shut gives close ~0.
    /// </summary>
    static void MouthWedge(Vector3[] v, Vector3 hinge, System.Func<Vector3, float> u, float jawU, float length, out float split, out float close)
    {
        const int From = -70, Bins = 120;
        var count = new int[Bins];
        int total = 0;
        foreach (Vector3 p in v)
        {
            if (u(p) < jawU + (1f - jawU) * .5f) continue; // front half of the snout: clear of the mouth corner
            float reach = Mathf.Abs(p.x - hinge.x);
            if (reach < length * .03f) continue;
            int bin = Mathf.FloorToInt(Mathf.Atan2(p.y - hinge.y, reach) * Mathf.Rad2Deg) - From;
            if (bin < 0 || bin >= Bins) continue;
            count[bin]++;
            total++;
        }
        split = 0f;
        close = 0f;
        if (total == 0) return;
        int sparse = Mathf.Max(2, total / 200);
        int bestStart = -1, bestLength = 0;
        for (int i = 0; i < Bins; i++)
        {
            if (count[i] > sparse) continue;
            int j = i;
            while (j < Bins && count[j] <= sparse) j++;
            // Only a wedge with jaw on both sides is a mouth.
            if (i > 0 && j < Bins && j - i > bestLength) { bestStart = i; bestLength = j - i; }
            i = j;
        }
        if (bestStart < 0) return;
        split = From + bestStart + bestLength * .5f;
        // Shut means gum meets gum with the teeth interlocked: widen the wedge past the teeth to the solid jaw on each side.
        int dense = Mathf.Max(sparse * 2, total / 35);
        int low = bestStart - 1, high = bestStart + bestLength;
        while (low > 0 && count[low] < dense) low--;
        while (high < Bins - 1 && count[high] < dense) high++;
        close = Mathf.Clamp(high - low + 6f, 0f, 45f);
    }

    static BoneWeight One(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

    static BoneWeight Two(int a, float weightA, int b)
    {
        weightA = Mathf.Clamp01(weightA);
        return new BoneWeight { boneIndex0 = a, weight0 = weightA, boneIndex1 = b, weight1 = 1f - weightA };
    }
}
