using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum CharacterSlot { Body, Eyes, Brows, Hair, Top, Bottom, Shoes, Bag }

/// <summary>The separate pieces of one sex: bald body, eyes, brows, hair, clothes. Only what is worn is loaded; all hang on the player's own bones, so every animation fits.</summary>
public sealed class CharacterParts : ScriptableObject
{
    [Serializable]
    public sealed class Part
    {
        [Tooltip("File with the points, and the picture, both in Resources/Characters/<folder>.")] public string shape, picture;
        public string label; public CharacterSlot slot;
        [Tooltip("This garment's own number, -1: hides nothing.")] public int bit = -1;
        [Tooltip("The colour the picture was painted in.")] public Color tone = Color.white;
    }
    public string folder; public List<Part> parts = new();
    [Tooltip("The bones the points hang on, where each is at rest, and how to get there.")] public string[] bones; public Vector3[] joints; public Matrix4x4[] binds; public bool mirrored;
    public Material template;
    [Tooltip("The bare figure and its movements, for the character screen.")] public GameObject figure; public RuntimeAnimatorController moves;

    public static CharacterParts Of(bool female) => Resources.Load<CharacterParts>("Characters/" + (female ? "Cewek" : "Cowok"));
    readonly Dictionary<CharacterSlot, Part[]> sorted = new();
    public Part[] Options(CharacterSlot slot) { if (!sorted.TryGetValue(slot, out var all)) sorted[slot] = all = parts.Where(p => p.slot == slot).ToArray(); return all; }
    void OnValidate() => sorted.Clear();
    public int Find(CharacterSlot slot, string shape) => Mathf.Max(0, Array.FindIndex(Options(slot), p => p.shape == shape));

    public Texture2D Picture(Part part) => Resources.Load<Texture2D>($"Characters/{folder}/{part.picture}");
    readonly Dictionary<string, bool> known = new();
    /// <summary>A bag lies on each top in its own way, and long hair goes into a hood: the file made for this top, if there is one.</summary>
    public string ShapeWith(Part part, Part top)
    {
        if (top == null || part.slot is not (CharacterSlot.Hair or CharacterSlot.Bag)) return part.shape;
        string name = part.shape + "_" + top.shape; if (!known.TryGetValue(name, out bool there)) { var file = Resources.Load<TextAsset>($"Characters/{folder}/{name}"); known[name] = there = file != null; if (there) Resources.UnloadAsset(file); }
        return there ? name : part.shape;
    }
    public Shape Points(string shape)
    {
        var file = Resources.Load<TextAsset>($"Characters/{folder}/{shape}"); if (file == null) return null;
        var read = new Shape(file.bytes); Resources.UnloadAsset(file); return read;
    }

    /// <summary>Hides the one-piece body and hangs an empty outfit on its bones.</summary>
    public CharacterOutfit Wear(SkinnedMeshRenderer body)
    {
        var holder = new GameObject(CharacterOutfit.Name) { layer = body.gameObject.layer }; holder.transform.SetParent(body.transform.parent, false);
        var outfit = holder.AddComponent<CharacterOutfit>(); outfit.Begin(this, body); body.enabled = false; return outfit;
    }

    /// <summary>The points of one piece, as Blender wrote them.</summary>
    public sealed class Shape
    {
        public readonly Vector3[] points, normals; public readonly Vector2[] uv; public readonly BoneWeight[] weights; public readonly ushort[] triangles;
        /// <summary>For each triangle: the garments that hide it. Null: none ever does.</summary>
        public readonly long[] hidden;

        public Shape(byte[] b)
        {
            int n = BitConverter.ToInt32(b, 0), t = BitConverter.ToInt32(b, 4); bool hides = b[8] == 1; float F(int i) => BitConverter.ToSingle(b, i);
            Vector3 low = new(F(9), F(13), F(17)), size = new Vector3(F(21), F(25), F(29)) / 65535f; int p = 33;
            points = new Vector3[n]; normals = new Vector3[n]; uv = new Vector2[n]; weights = new BoneWeight[n]; triangles = new ushort[t * 3];
            for (int i = 0; i < n; i++, p += 25)
            {
                points[i] = new(low.x + size.x * BitConverter.ToUInt16(b, p), low.y + size.y * BitConverter.ToUInt16(b, p + 2), low.z + size.z * BitConverter.ToUInt16(b, p + 4));
                normals[i] = new((sbyte)b[p + 6] / 127f, (sbyte)b[p + 7] / 127f, (sbyte)b[p + 8] / 127f); uv[i] = new(F(p + 9), F(p + 13));
                weights[i] = new BoneWeight { boneIndex0 = b[p + 17], boneIndex1 = b[p + 18], boneIndex2 = b[p + 19], boneIndex3 = b[p + 20], weight0 = b[p + 21] / 255f, weight1 = b[p + 22] / 255f, weight2 = b[p + 23] / 255f, weight3 = b[p + 24] / 255f };
            }
            Buffer.BlockCopy(b, p, triangles, 0, t * 6); if (hides) { hidden = new long[t]; Buffer.BlockCopy(b, p + t * 6, hidden, 0, t * 8); }
        }
    }

    // ---------- Build ----------

    /// <summary>How every bone's flesh grows with this build. The same rule moves skin, hair and clothes, so they keep fitting.</summary>
    public Vector3[] Build(Shape shape, CharacterLook look, bool face = false)
    {
        int bones_ = bones.Length; var grow = new float[bones_]; var along = new Vector3[bones_]; var trunk = new bool[bones_]; var seat = new bool[bones_]; int head = Array.IndexOf(bones, "mixamorig:Head");
        for (int b = 0; b < bones_; b++)
        {
            string name = bones[b].Replace("mixamorig:", ""); string side = name.StartsWith("Left") ? "Left" : name.StartsWith("Right") ? "Right" : ""; string limb = name[side.Length..];
            var (fat, shoulder, hip, strong, to) = limb switch
            {
                "Hips" => (.24f, 0f, .16f, 0f, null), "Spine" => (.30f, .01f, .07f, -.03f, null), "Spine1" => (.25f, .05f, 0f, .03f, null), "Spine2" => (.15f, .13f, 0f, .09f, null), "Neck" => (.14f, .06f, 0f, .08f, null),
                "Shoulder" => (.12f, .13f, 0f, .10f, "Arm"), "Arm" => (.24f, .16f, 0f, .20f, "ForeArm"), "ForeArm" => (.14f, .06f, 0f, .10f, "Hand"), "UpLeg" => (.25f, 0f, .14f, .08f, "Leg"), "Leg" => (.15f, 0f, .03f, .08f, "Foot"), _ => (0f, 0f, 0f, 0f, (string)null)
            };
            grow[b] = look.weight * fat + look.shoulders * shoulder + look.hips * hip + look.muscle * strong; int end = to == null ? -1 : Array.IndexOf(bones, "mixamorig:" + side + to);
            along[b] = end < 0 ? Vector3.forward : (joints[end] - joints[b]).normalized; trunk[b] = name.StartsWith("Spine") || name == "Hips"; seat[b] = name == "Hips" || limb == "UpLeg";
        }
        static float Hill(float x, float wide) => Mathf.Exp(-x * x / (wide * wide));
        var made = new Vector3[shape.points.Length];
        for (int i = 0; i < made.Length; i++)
        {
            Vector3 at = shape.points[i], move = default; float onHead = 0, onTrunk = 0, onSeat = 0; var w = shape.weights[i];
            void Add(int b, float much) { if (much <= 0) return; if (b == head) onHead += much; if (trunk[b]) onTrunk += much; if (seat[b]) onSeat += much; if (grow[b] == 0) return; var off = at - joints[b]; off -= along[b] * Vector3.Dot(off, along[b]); move += off * (much * grow[b]); }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            // Blender looks along minus y: the belly and the chest go that way.
            if (onTrunk > 0)
            {
                float front = Mathf.Clamp01((.01f - at.y) / .05f) * onTrunk; move.y -= look.weight * .030f * Hill(at.z - .60f, .075f) * front; move.y += look.hips * .012f * Hill(at.z - .535f, .06f) * Mathf.Clamp01((at.y - .02f) / .05f) * onTrunk;
                float two = Hill(at.z - .715f, .040f) * (Hill(at.x - .045f, .040f) + Hill(at.x + .045f, .040f)) * front; move.y -= look.chest * .018f * two; move.z += look.chestLift * .011f * two;
            }
            if (onSeat > 0) { float behind = Hill(at.z - .530f, .045f) * (Hill(at.x - .045f, .045f) + Hill(at.x + .045f, .045f)) * Mathf.Clamp01((at.y - .02f) / .04f) * onSeat; move.y += look.seat * .018f * behind; move.z += look.seatLift * .012f * behind; }
            if (onHead > 0)
            {
                var h = at - joints[head]; float low = Mathf.Clamp01((.055f - h.z) / .05f); move.x += onHead * look.weight * h.x * .08f * low;
                move += onHead * CharacterFaces.Warp(h, folder == "Cewek", look.headShape, face);
            }
            made[i] = at + move;
        }
        return made;
    }
}
