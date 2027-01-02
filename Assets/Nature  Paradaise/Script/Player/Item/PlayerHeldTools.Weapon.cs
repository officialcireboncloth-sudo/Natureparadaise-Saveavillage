using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How the body holds the bow, slingshot and spear. There are no clips for them: the walk goes on underneath, the upper body
/// turns side-on, both arms are solved onto the weapon and the fingers close around it, so aiming works in any direction
/// and while walking. Every move has a wind-up, a quick middle and a follow-through.
/// Weapon prefabs: +Z towards the target, +Y up, pivot in the grip. Bow and slingshot carry "TipA", "TipB" (ends of the
/// string), "Nock" (its middle at rest), "Load" (what flies) and "String" (a LineRenderer).
/// </summary>
public sealed partial class PlayerHeldTools
{
    /// <summary>Finger bones of one hand and which way its fingers and thumb point in the hand's own space.</summary>
    internal sealed class Grip
    {
        public Transform hand;
        public Quaternion frame = Quaternion.identity;
        public float side;
        public readonly List<Transform[]> fingers = new();
        public Transform[] thumb;
    }

    Transform weapon, tipA, tipB, nock, load, head, neck;
    readonly List<Transform> back = new();
    LineRenderer cord;
    Grip leftGrip, rightGrip;
    Vector3 smoothAim = Vector3.forward;
    float stance;
    int spearMove;

    void FindBody()
    {
        if (back.Count > 0 || placementSpine == null) return;
        foreach (Transform bone in GetComponentsInChildren<Transform>(true))
        {
            string name = bone.name.Replace("mixamorig:", "");
            if (name == "Head") head = bone;
            else if (name == "Neck") neck = bone;
        }
        for (Transform bone = neck != null ? neck.parent : placementSpine; bone != null && bone != placementHips && back.Count < 4; bone = bone.parent) back.Insert(0, bone);
        if (back.Count == 0) back.Add(placementSpine);
        leftGrip = GripOf(leftHand, -1f);
        rightGrip = GripOf(rightHand, 1f);
    }

    internal static Grip GripOf(Transform hand, float side)
    {
        var grip = new Grip { hand = hand, side = side };
        if (hand == null) return grip;
        Transform index = null, middle = null, last = null;
        foreach (string finger in new[] { "Index", "Middle", "Ring", "Pinky", "Thumb" })
        {
            Transform root = null;
            foreach (Transform bone in hand.GetComponentsInChildren<Transform>(true))
                if (bone.name.EndsWith("Hand" + finger + "1")) { root = bone; break; }
            if (root == null) continue;
            var chain = new List<Transform> { root };
            while (chain.Count < 4 && chain[^1].childCount > 0) chain.Add(chain[^1].GetChild(0));
            if (finger == "Thumb") { grip.thumb = chain.ToArray(); continue; }
            grip.fingers.Add(chain.ToArray());
            if (finger == "Index") index = root;
            if (finger == "Middle") middle = root;
            if (finger is "Ring" or "Pinky") last = root;
        }
        middle = middle != null ? middle : index;
        if (index == null || last == null) return grip;
        Quaternion inverse = Quaternion.Inverse(hand.rotation);
        grip.frame = Quaternion.LookRotation(inverse * (middle.position - hand.position), inverse * (index.position - last.position));
        return grip;
    }

    /// <summary>The hand's rotation when its fingers point one way and the thumb side another.</summary>
    static Quaternion Turned(Grip grip, Vector3 fingers, Vector3 thumb) => Quaternion.LookRotation(fingers, thumb) * Quaternion.Inverse(grip.frame);

    /// <summary>Closes the fingers, independent of what the clip does with them. 0 = flat hand, 1 = fist around a shaft.</summary>
    static void Close(Grip grip, float curl, float weight)
    {
        if (grip == null || grip.hand == null || weight <= 0f) return;
        Quaternion frame = grip.hand.rotation * grip.frame;
        Vector3 along = frame * Vector3.forward, thumb = frame * Vector3.up;
        Vector3 palm = Vector3.Cross(along, thumb) * grip.side, axis = Vector3.Cross(along, palm);
        foreach (Transform[] chain in grip.fingers)
        {
            float bent = 0f;
            for (int i = 0; i + 1 < chain.Length; i++)
            {
                bent += (i == 0 ? 62f : i == 1 ? 88f : 48f) * curl;
                Bend(chain[i], chain[i + 1], Quaternion.AngleAxis(bent, axis) * along, weight);
            }
        }
        if (grip.thumb == null) return;
        for (int i = 0; i + 1 < grip.thumb.Length; i++)
        {
            Vector3 open = (thumb * .8f + along * .6f).normalized, shut = (palm * (.55f + .2f * i) + along * .6f + thumb * (.25f - .3f * i)).normalized;
            Bend(grip.thumb[i], grip.thumb[i + 1], Vector3.Slerp(open, shut, curl), weight);
        }
    }

    internal static void Bend(Transform bone, Transform next, Vector3 way, float weight)
    {
        Vector3 now = next.position - bone.position;
        if (now.sqrMagnitude < 1e-10f) return;
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(now, way), weight) * bone.rotation;
    }

    static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * t * (t * (t * 6f - 15f) + 10f); }
    static float Out(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }

    void PoseWeapon(Transform tool, PlayerToolVisualCatalog.Entry entry)
    {
        if (rightArm == null || leftArm == null || leftHand == null) return;
        FindBody();
        if (weapon != tool)
        {
            weapon = tool;
            tipA = tool.Find("TipA"); tipB = tool.Find("TipB"); nock = tool.Find("Nock"); load = tool.Find("Load");
            cord = tool.Find("String")?.GetComponent<LineRenderer>();
            if (cord != null) { cord.useWorldSpace = true; cord.positionCount = 3; }
        }
        float raised = Ease(HuntingWeapons.Raised), draw = HuntingWeapons.Draw;
        Vector3 aim = HuntingWeapons.Aim;
        // The body may still be turning: never bend an arm backwards.
        Vector3 local = transform.InverseTransformDirection(aim);
        if (local.z < .3f) aim = transform.TransformDirection(new Vector3(Mathf.Clamp(local.x, -.9f, .9f), Mathf.Clamp(local.y, -.6f, .6f), .5f).normalized);
        // Small jumps of the target (another animal picked) become a turn instead of a jerk.
        smoothAim = HuntingWeapons.Raised < .05f ? aim : Vector3.Slerp(smoothAim, aim, 1f - Mathf.Exp(-22f * Time.deltaTime));
        // Standing still the feet turn along; walking, the legs keep going where they go.
        float still = movement != null ? 1f - Mathf.Clamp01(movement.PlanarVelocity.magnitude / .6f) : 1f;
        stance = Mathf.MoveTowards(stance, still, Time.deltaTime * 4f);
        if (entry.tool == PlayerToolType.Spear) PoseSpear(tool, entry, smoothAim, raised, draw);
        else PoseString(tool, entry, smoothAim, raised, draw);
    }

    /// <summary>Turns hips and back side-on (positive = left shoulder ahead), leans along the aim, and keeps the face on the target.</summary>
    void Twist(float degrees, float lean, float raised)
    {
        Quaternion face = head != null ? head.rotation : Quaternion.identity;
        Vector3 side = transform.right;
        float hips = placementHips != null ? degrees * .42f * stance : 0f;
        if (hips != 0f) placementHips.rotation = Quaternion.AngleAxis(hips, Vector3.up) * placementHips.rotation;
        foreach (Transform bone in back)
            bone.rotation = Quaternion.AngleAxis((degrees - hips) / back.Count, Vector3.up) * Quaternion.AngleAxis(lean / back.Count, side) * bone.rotation;
        if (head == null) return;
        // The neck takes half of the way back, so the head does not sit on a wrung neck.
        Quaternion toFace = face * Quaternion.Inverse(head.rotation);
        if (neck != null) neck.rotation = Quaternion.Slerp(Quaternion.identity, toFace, .5f) * neck.rotation;
        head.rotation = Quaternion.Slerp(head.rotation, face, Mathf.Lerp(1f, .94f, raised));
    }

    /// <summary>Lowers the body a little and shifts it; the feet stay on the ground, one ahead and one behind.</summary>
    void Brace(Vector3 shift, Vector3 aim, float apart)
    {
        if (placementHips == null || leftFoot == null || rightFoot == null || shift.sqrMagnitude < 1e-6f) return;
        Vector3 left = leftFoot.position, right = rightFoot.position;
        Quaternion leftTurn = leftFoot.rotation, rightTurn = rightFoot.rotation;
        Vector3 ahead = new Vector3(aim.x, 0f, aim.z).normalized * apart;
        left += ahead; right -= ahead;
        placementHips.position += shift;
        SolveArm(leftThigh, leftShin, leftFoot, left, leftTurn);
        SolveArm(rightThigh, rightShin, rightFoot, right, rightTurn);
    }

    static float ArmLength(Transform shoulder, Transform elbow, Transform hand) =>
        Vector3.Distance(shoulder.position, elbow.position) + Vector3.Distance(elbow.position, hand.position);

    /// <summary>Brings a palm to a point with the hand turned a given way and the elbow on the side of the pole.</summary>
    internal static void Reach(Transform shoulder, Transform elbow, Transform hand, Vector3 palmOffset, Vector3 palm, Quaternion wrist, Vector3 pole, float weight)
    {
        if (weight <= 0f) return;
        Quaternion rest = Quaternion.Slerp(hand.rotation, wrist, weight);
        Vector3 target = Vector3.Lerp(hand.position, palm - wrist * palmOffset, weight);
        Vector3 a = shoulder.position, b = elbow.position;
        float upper = Vector3.Distance(a, b), lower = Vector3.Distance(b, hand.position);
        Vector3 delta = target - a;
        if (delta.sqrMagnitude < 1e-5f) return;
        // Never quite straight: a locked elbow snaps.
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(upper - lower) + .001f, (upper + lower) * .992f);
        Vector3 axis = delta.normalized;
        Vector3 own = Vector3.ProjectOnPlane(b - a, axis).normalized, wanted = Vector3.ProjectOnPlane(pole, axis).normalized;
        Vector3 bend = Vector3.ProjectOnPlane(Vector3.Slerp(own, wanted, weight), axis).normalized;
        if (bend == Vector3.zero) bend = wanted;
        float along = (upper * upper - lower * lower + distance * distance) / (2f * distance);
        Vector3 joint = a + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        shoulder.rotation = Quaternion.FromToRotation(b - a, joint - a) * shoulder.rotation;
        elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, a + axis * distance - elbow.position) * elbow.rotation;
        // The forearm takes half of the hand's roll; otherwise the wrist is wrung like a cloth.
        Vector3 bone = (hand.position - elbow.position).normalized;
        Quaternion roll = rest * Quaternion.Inverse(elbow.rotation);
        Vector3 part = Vector3.Project(new Vector3(roll.x, roll.y, roll.z), bone);
        float angle = 2f * Mathf.Atan2(Vector3.Dot(part, bone), roll.w) * Mathf.Rad2Deg;
        angle = Mathf.Repeat(angle + 180f, 360f) - 180f;
        elbow.rotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -120f, 120f) * .5f, bone) * elbow.rotation;
        hand.rotation = rest;
    }

    /// <summary>The point at a distance from the shoulder on the line through a point along the aim.</summary>
    static Vector3 OnLine(Vector3 start, Vector3 aim, Vector3 shoulder, float distance)
    {
        Vector3 from = start - shoulder;
        float half = Vector3.Dot(from, aim), rest = half * half - (from.sqrMagnitude - distance * distance);
        return start + aim * (-half + Mathf.Sqrt(Mathf.Max(0f, rest)));
    }

    void PoseString(Transform tool, PlayerToolVisualCatalog.Entry entry, Vector3 aim, float raised, float draw)
    {
        bool bow = entry.tool == PlayerToolType.Bow;
        float since = HuntingWeapons.SinceShot;
        bool shot = since < .5f && !HuntingWeapons.Loaded;
        // The hand first finds the string, then pulls: slowly at the end, where it is hardest.
        float pull = Mathf.Sin(Mathf.Clamp01((draw - .12f) / .88f) * Mathf.PI * .5f);
        float kick = shot ? Out(since / .07f) * (1f - Ease(since / .5f)) : 0f;
        float breath = Mathf.Sin(Time.time * 2.1f) * raised;
        float pitch = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;

        Twist(((bow ? 62f : 46f) + 10f * pull + 5f * kick) * raised, (-pitch * .6f - 3f * pull + breath * .5f) * raised, raised);
        Brace(Vector3.down * ((bow ? .025f : .035f) * raised * stance) - aim * (.02f * pull * stance), aim, (bow ? .11f : .07f) * raised * stance);

        Vector3 right = Vector3.Cross(Vector3.up, aim).normalized, up = Vector3.Cross(aim, right);
        // Full draw ends at the corner of the mouth; the weapon stands where the line from there passes the straight left arm.
        Vector3 cheek = (head != null ? head.position : leftArm.position + Vector3.up * .15f) + right * .085f + aim * .07f - up * (bow ? .0f : -.015f) + up * (breath * .003f);
        Quaternion aimed = Quaternion.LookRotation(Quaternion.AngleAxis((bow ? 16f : 9f) * kick, right) * aim, up) * Quaternion.Euler(0f, 0f, bow ? -8f : 0f);
        // The string's middle, not the grip, is level with the cheek.
        if (nock != null) cheek -= Vector3.ProjectOnPlane(aimed * nock.localPosition, aim);
        Vector3 stand = OnLine(cheek, aim, leftArm.position, ArmLength(leftArm, leftForearm, leftHand) * (bow ? .97f : .93f)) + aim * (.02f * kick);
        // The bow arm swings up from the leg a little ahead of the turn, in an arc to the front.
        Vector3 carriedPalm = leftHand.position + leftHand.rotation * leftPalmOffset;
        Vector3 palm = Vector3.Lerp(carriedPalm, stand, raised) + transform.forward * (Mathf.Sin(raised * Mathf.PI) * .08f);
        Reach(leftArm, leftForearm, leftHand, leftPalmOffset, palm, Turned(leftGrip, (aim - up * .1f).normalized, up), -up - right * .5f, raised);
        Close(leftGrip, .82f, 1f);
        palm = leftHand.position + leftHand.rotation * leftPalmOffset;

        // Carried in the left hand, slanting forward along the leg.
        Quaternion carried = bow ? Quaternion.LookRotation(transform.forward * .72f - transform.up * .7f - transform.right * .25f, transform.forward * .7f + transform.up * .7f)
            : Quaternion.LookRotation(transform.forward, transform.up);
        Quaternion turn = Quaternion.Slerp(carried, aimed, raised);
        tool.SetPositionAndRotation(palm + turn * entry.handPosition, turn);
        if (nock == null || tipA == null || tipB == null) return;

        Vector3 rest = nock.position;
        float most = bow ? .5f : .4f;
        Vector3 full = rest - aim * Mathf.Min(most, Mathf.Max(.1f, Vector3.Dot(rest - cheek, aim)));
        Vector3 pulled = Vector3.Lerp(rest, full, pull);
        bool loaded = HuntingWeapons.Loaded && raised > .45f;
        if (raised > 0f)
        {
            // Let go, the hand flies back past the ear and opens.
            Vector3 hand = shot ? full - aim * (.1f * Out(since / .12f)) + (right * .07f - up * .05f) * Ease(since / .4f) : pulled;
            float busy = HuntingWeapons.Loaded || shot ? raised : raised * .55f;
            Quaternion wrist = Turned(rightGrip, (aim + right * (-.12f + .3f * kick)).normalized, (up + right * .15f).normalized);
            // The string lies in the fingers, in front of the palm.
            Reach(rightArm, rightForearm, rightHand, rightPalmOffset, hand - aim * .045f, wrist, -aim + up * .35f + right * .4f, busy);
            Close(rightGrip, shot ? Mathf.Lerp(.75f, .25f, Out(since / .1f)) : HuntingWeapons.Loaded ? .7f : .4f, busy);
        }
        // The weapon hangs on the right hand's grip point, which has just moved: put it back in the left hand.
        tool.SetPositionAndRotation(palm + turn * entry.handPosition, turn);
        Vector3 middle = loaded ? pulled : rest;
        // The string hums after the shot.
        if (since < .35f && !loaded) middle += turn * Vector3.forward * (Mathf.Sin(since * 90f) * .03f * (1f - since / .35f));
        if (cord != null) { cord.SetPosition(0, tipA.position); cord.SetPosition(1, middle); cord.SetPosition(2, tipB.position); }
        if (load == null) return;
        if (load.gameObject.activeSelf != loaded) load.gameObject.SetActive(loaded);
        // The arrow's tail is on the string (its pivot is in the middle of the shaft); a pebble lies in it.
        if (loaded) load.SetPositionAndRotation(middle + turn * Vector3.forward * (bow ? .3f : 0f), turn);
    }

    void PoseSpear(Transform tool, PlayerToolVisualCatalog.Entry entry, Vector3 aim, float raised, float draw)
    {
        float stab = HuntingWeapons.Stab, cast = HuntingWeapons.SinceCast;
        bool thrown = cast < HuntingWeapons.CastSeconds;
        // Coming down, the arms leave from the move they were in, not by way of another one.
        if (stab >= 0f) spearMove = 1;
        else if (thrown) spearMove = 2;
        else if (HuntingWeapons.Aiming || HuntingWeapons.Raised <= 0f) spearMove = 0;
        if (spearMove == 1 && stab < 0f) stab = 1f;
        if (spearMove == 2 && !thrown) { thrown = true; cast = HuntingWeapons.CastSeconds; }
        float pitch = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
        float reach = ArmLength(rightArm, rightForearm, rightHand);
        Vector3 right = Vector3.Cross(Vector3.up, aim).normalized, up = Vector3.Cross(aim, right);
        // Carried upright beside the body, leaning a little forward.
        Quaternion shaft = Quaternion.LookRotation(transform.up * .93f + transform.forward * .36f, -transform.forward);
        Quaternion aimed = Quaternion.LookRotation(aim, Vector3.up);

        if (stab >= 0f)
        {
            // Both hands on the shaft: back, a quick thrust with the whole body behind it, and home again.
            float wind = stab < .26f ? Ease(stab / .26f) : 1f - Out((stab - .26f) / .12f);
            float push = stab < .26f ? 0f : stab < .5f ? Out((stab - .26f) / .14f) : 1f - Ease((stab - .5f) / .5f);
            Twist((30f + 16f * wind - 52f * push) * raised, (13f * push - 4f * wind) * raised, raised);
            Brace((aim * (.13f * push - .05f * wind) + Vector3.down * (.03f + .05f * push)) * (raised * stance), aim, .13f * raised * stance);
            Vector3 low = rightArm.position - Vector3.up * .24f + right * .02f;
            Vector3 hold = low + aim * (reach * (.12f - .22f * wind + .68f * push)) + Vector3.up * (.1f * push);
            Reach(rightArm, rightForearm, rightHand, rightPalmOffset, hold, Turned(rightGrip, (-up + aim * (.25f + .5f * push)).normalized, aim), -aim - up * .3f + right * .5f, raised);
            Close(rightGrip, .9f, 1f);
            Vector3 fore = rightHand.position + rightHand.rotation * rightPalmOffset + aim * .3f;
            Reach(leftArm, leftForearm, leftHand, leftPalmOffset, fore, Turned(leftGrip, (right * .8f + aim * .35f + up * .2f).normalized, aim), -up - right * .6f, raised);
            Close(leftGrip, .8f, raised);
        }
        else if (thrown)
        {
            // The arm whips over the shoulder and swings down across the body; back and hips lead it.
            float whip = Ease(cast / (HuntingWeapons.CastDelay * 1.25f)), down = Ease((cast - HuntingWeapons.CastDelay) / (HuntingWeapons.CastSeconds - HuntingWeapons.CastDelay) * 1.15f);
            Twist((Mathf.Lerp(58f, -34f, Out(cast / (HuntingWeapons.CastDelay * 1.6f))) + 14f * down) * raised, (Mathf.Lerp(-10f, 15f, whip) - 4f * down) * raised, raised);
            Brace((aim * (-.05f + .16f * whip) + Vector3.down * (.03f + .04f * whip)) * (raised * stance), aim, .12f * raised * stance);
            Vector3 start = rightArm.position - aim * .2f + up * .22f + right * .1f, high = rightArm.position + aim * (reach * .75f) + up * (reach * .55f),
                end = rightArm.position + aim * (reach * .55f) - up * (reach * .6f) - right * .22f;
            Vector3 palm = Vector3.Lerp(Vector3.Lerp(start, high, whip), end, down) + aim * (Mathf.Sin(down * Mathf.PI) * .12f);
            Vector3 fingers = Vector3.Slerp((up - aim * .25f).normalized, (aim * .7f - up * .7f).normalized, Mathf.Max(whip * .6f, down));
            Reach(rightArm, rightForearm, rightHand, rightPalmOffset, palm, Turned(rightGrip, fingers, Vector3.Slerp(-aim, (-right + up * .3f).normalized, Mathf.Max(whip * .4f, down))), right + up * .2f - aim * .3f, raised);
            Close(rightGrip, HuntingWeapons.SpearAway ? .25f : .8f, 1f);
            // The pointing arm is pulled in to the side.
            Vector3 point = leftArm.position + (aim * .8f - right * .25f + up * .05f) * (ArmLength(leftArm, leftForearm, leftHand) * .9f), tucked = leftArm.position - up * .27f - right * .08f - aim * .02f;
            Reach(leftArm, leftForearm, leftHand, leftPalmOffset, Vector3.Lerp(point, tucked, whip), Turned(leftGrip, Vector3.Slerp(aim, (aim - up * .5f).normalized, whip), up), -up - right * .5f - aim * .4f * whip, raised * (1f - .8f * down));
            Close(leftGrip, .35f + .4f * whip, raised);
        }
        else
        {
            // Drawn back over the shoulder, the other hand pointing at the target, the weight on the back foot.
            float pull = HuntingWeapons.Loaded ? Ease(draw * .6f + .4f) : .45f, breath = Mathf.Sin(Time.time * 2.4f) * .004f;
            Twist((38f + 20f * pull) * raised, (-pitch * .4f - 10f * pull) * raised, raised);
            Brace((-aim * (.05f * pull) + Vector3.down * .03f) * (raised * stance), aim, .11f * raised * stance);
            Vector3 palm = rightArm.position - aim * (.02f + .18f * pull) + up * (.2f + breath) + right * .1f;
            Vector3 own = rightHand.position + rightHand.rotation * rightPalmOffset;
            // Up along the side, not through the chest.
            palm = Vector3.Lerp(own, palm, raised) + right * (Mathf.Sin(raised * Mathf.PI) * .12f);
            Reach(rightArm, rightForearm, rightHand, rightPalmOffset, palm, Turned(rightGrip, (up - aim * .25f).normalized, -aim), right - up * .5f - aim * .2f, raised);
            Close(rightGrip, .85f, 1f);
            Reach(leftArm, leftForearm, leftHand, leftPalmOffset, leftArm.position + (aim * .8f - right * .25f + up * .05f) * (ArmLength(leftArm, leftForearm, leftHand) * .9f),
                Turned(leftGrip, aim, (up + right * .5f).normalized), -up - right * .5f, raised);
            Close(leftGrip, .35f, raised);
        }
        if (HuntingWeapons.SpearAway) { tool.localScale = Vector3.zero; return; }
        tool.SetPositionAndRotation(rightHand.position + rightHand.rotation * (rightPalmOffset + entry.handPosition), Quaternion.Slerp(shaft, aimed, raised));
    }
}
