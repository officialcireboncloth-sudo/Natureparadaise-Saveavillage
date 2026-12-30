using UnityEngine;

/// <summary>What the dog clips do not have: the low crouch with the paws on the ground, and the stretched leap.</summary>
public sealed partial class WolfPack
{
    sealed class Leg
    {
        public Transform upper, lower, foot;
        public bool front;
        public Leg(Transform[] bones, string end, string side)
        {
            front = end == "F";
            foreach (Transform bone in bones)
            {
                if (bone.name == $"Def_{end}Leg.{side}") upper = bone;
                else if (bone.name == $"Def_{end}Shin.{side}") lower = bone;
                else if (bone.name == $"Def_{end}Foot.{side}") foot = bone;
            }
        }
        public bool Whole => upper != null && lower != null && foot != null && lower.IsChildOf(upper) && foot.IsChildOf(lower);
    }

    const float CrouchDepth = .15f;

    void FindBones(Wolf w)
    {
        Transform[] bones = w.root.GetComponentsInChildren<Transform>(true);
        w.legs = new[] { new Leg(bones, "F", "L"), new Leg(bones, "F", "R"), new Leg(bones, "B", "L"), new Leg(bones, "B", "R") };
        foreach (Transform bone in bones)
        {
            if (bone.name == "Def_Neck") w.neck = bone;
            else if (bone.name == "Def_Head") w.head = bone;
        }
    }

    void LateUpdate()
    {
        foreach (Pack p in packs)
            foreach (Wolf w in p.wolves)
                if (!w.quarry.Dead && w.legs != null) Pose(w);
    }

    void Pose(Wolf w)
    {
        Vector3 side = w.root.right;
        float stretch = w.state == State.Leap ? Mathf.Clamp01((Time.time - w.since) / LeapSeconds) : 0f;
        if (w.low > .02f && stretch <= 0f)
        {
            // The body went down with the root: the paws go back to where they stood.
            Matrix4x4 stood = Matrix4x4.TRS(w.position + Vector3.up * w.hop, Quaternion.Euler(w.slope, w.heading, 0f), Vector3.one * w.scale);
            Matrix4x4 change = stood * w.root.worldToLocalMatrix;
            foreach (Leg leg in w.legs)
                if (leg.Whole) Plant(leg, change.MultiplyPoint3x4(leg.foot.position));
        }
        else if (stretch > 0f)
        {
            // Pushed off long, gathered again for the landing.
            float reach = Mathf.Sin(Mathf.Clamp01(stretch * 1.25f) * Mathf.PI);
            foreach (Leg leg in w.legs)
                if (leg.Whole) leg.upper.rotation = Quaternion.AngleAxis((leg.front ? -56f : 48f) * reach, side) * leg.upper.rotation;
        }
        // Head low and eyes on the prey while it stalks.
        float stalk = Mathf.Max(w.low, w.stalk) * (1f - stretch);
        if (w.neck == null || w.head == null || stalk < .02f) return;
        Quaternion face = w.head.rotation;
        w.neck.rotation = Quaternion.AngleAxis(30f * stalk, side) * w.neck.rotation;
        w.head.rotation = Quaternion.Slerp(w.head.rotation, face, .85f);
    }

    static void Plant(Leg leg, Vector3 target)
    {
        Vector3 a = leg.upper.position, b = leg.lower.position, c = leg.foot.position;
        float upper = Vector3.Distance(a, b), lower = Vector3.Distance(b, c);
        Vector3 delta = target - a;
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, (upper + lower) * .998f);
        Vector3 axis = delta.normalized, bend = Vector3.ProjectOnPlane(b - Vector3.Lerp(a, c, .5f), axis).normalized;
        if (bend == Vector3.zero) return;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        Vector3 joint = a + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        Quaternion paw = leg.foot.rotation;
        leg.upper.rotation = Quaternion.FromToRotation(b - a, joint - a) * leg.upper.rotation;
        leg.lower.rotation = Quaternion.FromToRotation(leg.foot.position - leg.lower.position, a + axis * distance - leg.lower.position) * leg.lower.rotation;
        leg.foot.rotation = paw;
    }
}
