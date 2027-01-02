using System.Linq;
using UnityEngine;

/// <summary>
/// Holds the carried thing with the arms after the animation has been played: big things in both arms before the chest,
/// small ones on the open right hand. Works on the player's own bones, so it fits every walking and standing clip.
/// </summary>
public sealed class CarriedItemPose
{
    sealed class Arm
    {
        public Transform upper, lower, hand, index, middle, ring;
        public bool Ready => upper != null && lower != null && hand != null && index != null && middle != null && ring != null;
        public Vector3 Fingers => (middle.position - hand.position).normalized;
        /// <summary>Out of the palm: to where a held thing lies.</summary>
        public Vector3 Palm(bool right) { var n = Vector3.Cross(index.position - hand.position, ring.position - hand.position).normalized; return right ? -n : n; }
        public float Reach => Vector3.Distance(hand.position, middle.position);
    }

    readonly Transform player, spine;
    readonly Arm right, left;
    float weight;
    Vector3 half = Vector3.one * .1f;
    bool both;

    public bool Ready => right.Ready && left.Ready && spine != null;

    public CarriedItemPose(Transform player)
    {
        this.player = player; var all = player.GetComponentsInChildren<Transform>(true);
        Transform Find(params string[] names) { foreach (string name in names) { var bone = all.FirstOrDefault(t => t.name == name || t.name == "mixamorig:" + name); if (bone != null) return bone; } return null; }
        Arm Make(string side)
        {
            var hand = Find(side + "Hand"); var lower = hand != null ? hand.parent : null;
            return new Arm { hand = hand, lower = lower, upper = lower != null ? lower.parent : null, index = Find($"Ctrl_Index1_{side}", side + "HandIndex1"), middle = Find($"Ctrl_Middle1_{side}", side + "HandMiddle1"), ring = Find($"Ctrl_Pinky1_{side}", side + "HandPinky1", $"Ctrl_Ring1_{side}", side + "HandRing1") };
        }
        right = Make("Right"); left = Make("Left"); spine = Find("Spine2", "Spine1", "Spine");
    }

    /// <summary>Lays a long thing across the arms, and remembers how big it is. Call after it has been fitted to the hand.</summary>
    public static void Across(GameObject visual) { if (Size(visual, out var box) && box.z > box.x * 1.25f) visual.transform.localRotation = Quaternion.Euler(0, 90, 0) * visual.transform.localRotation; }

    public void Take(GameObject visual) { if (!Size(visual, out var box)) return; half = box * .5f; both = Mathf.Max(box.x, box.y, box.z) > .26f; weight = 0; }

    static bool Size(GameObject visual, out Vector3 size)
    {
        // Measured as if the thing stood before a player who looks along the z axis.
        size = default; var frame = visual.transform.parent; bool any = false; var box = new Bounds();
        foreach (var part in visual.GetComponentsInChildren<Renderer>())
        {
            if (!part.enabled) continue; var local = part.localBounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)); var p = Quaternion.Inverse(frame.rotation) * (part.transform.TransformPoint(corner) - frame.position);
                if (!any) { box = new Bounds(p, Vector3.zero); any = true; } else box.Encapsulate(p);
            }
        }
        size = box.size; return any;
    }

    /// <summary>After the animation: moves the arms and the anchor the thing hangs on. Without a thing the arms go back softly.</summary>
    public void Apply(Transform anchor, bool holding)
    {
        weight = Mathf.MoveTowards(weight, holding ? 1 : 0, Time.deltaTime * 7f); if (weight <= .001f || !Ready) return;
        float w = Mathf.SmoothStep(0, 1, weight); Vector3 f = player.forward, r = player.right, u = Vector3.up; f.y = 0; f.Normalize();
        Vector3 chest = spine.position, from = anchor.position; var turn = anchor.rotation;
        if (both)
        {
            // Wide things rest on the forearms, narrow ones are held at their sides.
            float side = Mathf.Min(half.x, .17f); bool wide = half.x > .19f; float low = wide ? half.y : half.y * .35f;
            Vector3 middle = chest + f * (.17f + Mathf.Min(half.z, .18f)) + u * (wide ? -.08f : -.05f);
            foreach (bool isRight in new[] { true, false })
            {
                var arm = isRight ? right : left; float way = isRight ? 1 : -1;
                Vector3 palm = wide ? (u - r * way * .25f).normalized : (-r * way + u * .45f).normalized, fingers = (wide ? f * .75f - r * way * .65f : f - r * way * .1f + u * .1f).normalized;
                Vector3 touch = middle + r * way * (wide ? side : half.x) - u * low;
                Pose(arm, isRight, touch, palm, fingers, -u * .75f + r * way * .55f - f * .25f, w);
            }
            anchor.SetPositionAndRotation(Vector3.Lerp(from, middle, w), Quaternion.Slerp(turn, Quaternion.LookRotation(f, u), w));
        }
        else
        {
            Vector3 middle = chest + r * .17f + f * .29f - u * .07f, touch = middle - u * half.y;
            Pose(right, true, touch, (u - r * .15f).normalized, (f - r * .25f + u * .08f).normalized, -u + r * .3f - f * .3f, w);
            anchor.SetPositionAndRotation(Vector3.Lerp(from, middle, w), Quaternion.Slerp(turn, Quaternion.LookRotation(f, u), w));
        }
    }

    static void Pose(Arm arm, bool isRight, Vector3 touch, Vector3 palm, Vector3 fingers, Vector3 elbowWay, float w)
    {
        // Turn of the hand that brings its own palm and fingers to the wanted directions.
        fingers = Vector3.ProjectOnPlane(fingers, palm).normalized; Vector3 ownFingers = arm.Fingers, ownPalm = Vector3.ProjectOnPlane(arm.Palm(isRight), ownFingers).normalized;
        var wrist = Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(ownFingers, ownPalm)) * arm.hand.rotation;
        Vector3 target = touch - fingers * arm.Reach * .75f - palm * .022f;
        Quaternion upper = arm.upper.rotation, lower = arm.lower.rotation, hand = arm.hand.rotation;
        Vector3 a = arm.upper.position; float one = Vector3.Distance(a, arm.lower.position), two = Vector3.Distance(arm.lower.position, arm.hand.position); Vector3 way = target - a;
        float far = Mathf.Clamp(way.magnitude, Mathf.Abs(one - two) + .001f, (one + two) * .995f); way.Normalize();
        float along = (one * one - two * two + far * far) / (2 * far); Vector3 bend = a + way * along + Vector3.ProjectOnPlane(elbowWay, way).normalized * Mathf.Sqrt(Mathf.Max(0, one * one - along * along));
        arm.upper.rotation = Quaternion.FromToRotation(arm.lower.position - a, bend - a) * arm.upper.rotation;
        arm.lower.rotation = Quaternion.FromToRotation(arm.hand.position - arm.lower.position, a + way * far - arm.lower.position) * arm.lower.rotation;
        if (w >= 1) { arm.hand.rotation = wrist; return; }
        Quaternion newUpper = arm.upper.rotation, newLower = arm.lower.rotation;
        arm.upper.rotation = Quaternion.Slerp(upper, newUpper, w); arm.lower.rotation = Quaternion.Slerp(lower, newLower, w); arm.hand.rotation = Quaternion.Slerp(hand, wrist, w);
    }
}
