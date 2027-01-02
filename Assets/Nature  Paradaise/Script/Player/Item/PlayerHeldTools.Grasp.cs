using UnityEngine;

/// <summary>Which hands hold the tool, and where on it.</summary>
public sealed partial class PlayerHeldTools
{
    ToolGrasp rightGrasp, leftGrasp;
    bool leftOnTool;
    float leftClosed;
    PlayerToolVisualCatalog.Entry grasped;
    Transform rod;
    Vector3 rodGrip;
    int rodFrame = -1;
    public ToolGrasp RightGrasp => rightGrasp;
    public ToolGrasp LeftGrasp => leftGrasp;

    /// <summary>Fishing poses its own rod; the hand still has to close around it.</summary>
    public void HoldRod(Transform rod) { this.rod = rod; rodFrame = Time.frameCount; }

    internal void Grasp()
    {
        if (rightHand == null || leftHand == null) return;
        bool fishing = rodFrame == Time.frameCount && rod != null;
        Transform tool = fishing ? rod : ActiveVisual != null ? ActiveVisual.transform : null;
        rightGrasp ??= new ToolGrasp(rightHand, 1f);
        leftGrasp ??= new ToolGrasp(leftHand, -1f);
        FindBody();
        if (tool == null || (!fishing && shown == null)) { leftClosed = 0f; Loose(rightGrip); Loose(leftGrip); return; }
        if (!fishing && HuntingWeapons.IsWeapon(shown.tool))
        {
            leftClosed = 0f;
            if (grasped != shown) { grasped = shown; rightGrasp.Forget(); leftGrasp.Forget(); }
            bool spear = shown.tool == PlayerToolType.Spear;
            if (!spear) leftGrasp.Hold(tool, Vector3.zero, 1f, false);
            else if (!HuntingWeapons.SpearAway) rightGrasp.Hold(tool, Vector3.zero, 1f, true);
            if (HuntingWeapons.Raised < .01f) Loose(spear ? leftGrip : rightGrip);
            return;
        }
        if (grasped != shown) { grasped = shown; rightGrasp.Forget(); leftGrasp.Forget(); leftClosed = 0f; }
        rightGrasp.Hold(tool, Vector3.zero, 1f, true, fishing ? null : shown);
        bool both = !fishing && leftOnTool && !(Rebounding && Time.time >= reboundAt + ReboundFlight + .1f);
        leftClosed = Mathf.MoveTowards(leftClosed, both ? 1f : 0f, Time.deltaTime * 7f);
        if (both) leftGrasp.Hold(tool, shown.secondHandGrip, leftClosed, false);
        else if (!fishing && Time.frameCount == stalksFrame)
        {
            Vector3 fingers = (stalksAhead * .75f - stalksLeft * .55f - Vector3.up * .12f).normalized;
            Reach(leftArm, leftForearm, leftHand, leftPalmOffset, Vector3.Lerp(leftHand.position + leftHand.rotation * leftPalmOffset, stalks, stalksWeight), Turned(leftGrip, fingers, (Vector3.up + stalksAhead * .2f).normalized), stalksLeft * .8f - Vector3.up * .5f - stalksAhead * .3f, stalksWeight);
            Close(leftGrip, .2f + .55f * stalksWeight, 1f);
        }
        else if (!fishing) { Loose(leftGrip); if (shown != null && UsingWorkTool(shown)) Hang(transform, leftGrip, 0f); }
    }

    /// <summary>The same for a figure on a stage: both hands hang loosely.</summary>
    public static void Relax(Transform figure, Transform left, Transform right) { Hang(figure, GripOf(left, -1f), 1f); Hang(figure, GripOf(right, 1f), 1f); }

    /// <summary>A hand that hangs beside the body: the palm towards the thigh, the fingers together and bent a little more from the first to the last.</summary>
    static void Hang(Transform figure, Grip grip, float still)
    {
        Transform hand = grip?.hand; if (hand == null || hand.parent == null || hand.parent.parent == null) return;
        Transform elbow = hand.parent, shoulder = elbow.parent;
        if (still > 0f)
        {
            Vector3 lower = (hand.position - elbow.position).normalized, fingers = (lower * .6f - figure.up * .5f + figure.forward * .06f).normalized, offset = PalmOffset(hand);
            Quaternion wrist = Turned(grip, fingers, (figure.forward - figure.right * (grip.side * .18f)).normalized);
            Reach(shoulder, elbow, hand, offset, hand.position + Quaternion.Slerp(hand.rotation, wrist, still) * offset, wrist, elbow.position - shoulder.position, still);
        }
        Quaternion frame = hand.rotation * grip.frame; Vector3 along = frame * Vector3.forward, thumb = frame * Vector3.up, palm = Vector3.Cross(along, thumb) * grip.side, axis = Vector3.Cross(along, palm);
        for (int k = 0; k < grip.fingers.Count; k++)
        {
            Transform[] chain = grip.fingers[k]; float bent = 0f, curl = .55f + .22f * k, lean = (k - 1.2f) * 3.2f;
            for (int i = 0; i + 1 < chain.Length; i++) { bent += (i == 0 ? 17f : i == 1 ? 24f : 14f) * curl; Bend(chain[i], chain[i + 1], Quaternion.AngleAxis(bent, axis) * (along + thumb * Mathf.Tan(lean * Mathf.Deg2Rad)).normalized, 1f); }
        }
        if (grip.thumb == null) return;
        for (int i = 0; i + 1 < grip.thumb.Length; i++) Bend(grip.thumb[i], grip.thumb[i + 1], (along * (.75f + .15f * i) + thumb * (.42f - .2f * i) + palm * .28f).normalized, 1f);
    }

    Vector3 stalks, stalksAhead, stalksLeft; float stalksWeight; int stalksFrame = -1;
    /// <summary>Where the free hand bunches the grass for the sickle, this frame.</summary>
    public void HoldStalks(Vector3 at, Vector3 ahead, Vector3 left, float weight) { stalks = at; stalksAhead = ahead; stalksLeft = left; stalksWeight = weight; stalksFrame = Time.frameCount; }

    /// <summary>A hand with nothing to do hangs with slightly bent fingers; the walk clips pinch thumb and finger together.</summary>
    void Loose(Grip grip)
    {
        if (rig == null || rig.runtimeAnimatorController == null || rig.IsInTransition(0) || !rig.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")) return;
        if (movement != null && (movement.IsCarrying || movement.IsRiding) || placement != null && placement.HeldItem != null || animalCarry != null && animalCarry.HasAnimal || gathering != null && gathering.IsCarrying || Rebounding) return;
        Hang(transform, grip, movement == null ? 1f : 1f - Mathf.Clamp01(movement.PlanarVelocity.magnitude / .8f));
    }
}
