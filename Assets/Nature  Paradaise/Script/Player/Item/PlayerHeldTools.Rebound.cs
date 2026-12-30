using UnityEngine;

/// <summary>
/// The tool that bounces off: from the moment it strikes it flies back up in both hands, its head knocks the player on the
/// forehead, and the body stays dizzy for a while with one hand on the sore spot.
/// </summary>
public sealed partial class PlayerHeldTools
{
    /// <summary>Seconds from the strike until the tool meets the forehead, and until the dizziness is over.</summary>
    public const float ReboundFlight = .24f, ReboundSeconds = 3.2f;
    float reboundAt = -100f;
    bool reboundHeld;
    Vector3 reboundGrip;
    Quaternion reboundFrom;

    /// <summary>The player's head, for what circles around it.</summary>
    public Transform Head { get { if (rightHand == null) ResolveHand(); FindBody(); return head; } }
    /// <summary>Distance between the tool's head and the forehead at the knock (for the test).</summary>
    public float ReboundGap { get; private set; } = -1f;
    bool Rebounding => Time.time >= reboundAt && Time.time < reboundAt + ReboundSeconds;

    public void BeginRebound(float untilStrike) { reboundAt = Time.time + untilStrike; reboundHeld = false; ReboundGap = -1f; }
    public void EndRebound() => reboundAt = -100f;

    static float Ease(float from, float to, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

    Vector3 Forehead()
    {
        Vector3 top = head.childCount > 0 && head.GetChild(0).name.Contains("Top") ? head.GetChild(0).position : head.position + head.up * .22f;
        return Vector3.Lerp(head.position, top, .62f) + Vector3.ProjectOnPlane(transform.forward, (top - head.position).normalized).normalized * .12f;
    }

    // Before the tool is posed: the body. Thrown back by the knock, then swaying in a circle on soft knees.
    void PoseDizzyBody()
    {
        if (!Rebounding) return;
        FindBody();
        if (head == null || placementSpine == null) return;
        float t = Time.time - reboundAt, knock = Ease(ReboundFlight - .03f, ReboundFlight + .06f, t) * (1f - Ease(ReboundFlight + .1f, ReboundFlight + .6f, t));
        float dizzy = Ease(ReboundFlight + .25f, ReboundFlight + .8f, t) * (1f - Ease(ReboundSeconds - .6f, ReboundSeconds, t));
        float round = (t - ReboundFlight) * 2f * Mathf.PI / 1.15f;
        if (placementHips != null && leftFoot != null && rightFoot != null)
        {
            Vector3 left = leftFoot.position, right = rightFoot.position;
            Quaternion leftTurn = leftFoot.rotation, rightTurn = rightFoot.rotation;
            placementHips.position += transform.right * (Mathf.Sin(round) * .055f * dizzy) + transform.forward * (Mathf.Cos(round) * .03f * dizzy - .07f * knock) - Vector3.up * (.045f * dizzy + .03f * knock);
            SolveArm(leftThigh, leftShin, leftFoot, left, leftTurn);
            SolveArm(rightThigh, rightShin, rightFoot, right, rightTurn);
        }
        placementSpine.rotation = Quaternion.AngleAxis(-16f * knock + Mathf.Cos(round) * 6f * dizzy + 5f * dizzy, transform.right)
            * Quaternion.AngleAxis(-Mathf.Sin(round) * 9f * dizzy, transform.forward) * placementSpine.rotation;
        head.rotation = Quaternion.AngleAxis(-26f * knock + Mathf.Cos(round - .7f) * 9f * dizzy, transform.right)
            * Quaternion.AngleAxis(-Mathf.Sin(round - .7f) * 15f * dizzy, transform.forward) * head.rotation;
    }

    // After it: the hands. The tool flies from where it struck to the forehead, then sinks back into its normal hold.
    void PoseRebound(Transform tool, PlayerToolVisualCatalog.Entry entry)
    {
        if (!Rebounding || head == null || rightHand == null) return;
        float t = Time.time - reboundAt;
        if (!reboundHeld) { reboundHeld = true; reboundGrip = transform.InverseTransformPoint(tool.position); reboundFrom = Quaternion.Inverse(transform.rotation) * tool.rotation; }
        float hold = 1f - Ease(ReboundFlight + .12f, ReboundFlight + .6f, t);
        if (hold > 0f)
        {
            // Quick at once, like something that springs off; the shaft ends leaning over the player.
            float fly = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / ReboundFlight), 1.7f);
            Vector3 shaft = Quaternion.AngleAxis(-112f, transform.right) * transform.forward;
            Quaternion over = Quaternion.LookRotation(shaft, Vector3.Cross(transform.right, shaft));
            Transform impact = tool.Find("ToolImpact");
            Vector3 blunt = impact != null ? new Vector3(0f, -Mathf.Abs(impact.localPosition.y), impact.localPosition.z) * entry.scale : Vector3.forward * .5f;
            Quaternion turn = Quaternion.Slerp(transform.rotation * reboundFrom, over, fly);
            Vector3 grip = Vector3.Lerp(transform.TransformPoint(reboundGrip), Forehead() - over * blunt, fly);
            turn = Quaternion.Slerp(tool.rotation, turn, hold);
            grip = Vector3.Lerp(tool.position, grip, hold);
            Quaternion wrist = turn * Quaternion.Inverse(Quaternion.Euler(entry.handEuler));
            Vector3 palm = rightPalmOffset + entry.handPosition;
            if (hold < 1f) wrist = Quaternion.Slerp(rightHand.rotation, wrist, hold);
            grip = ReachableGrip(rightArm, rightForearm, rightHand, grip, wrist * palm);
            SolveArm(rightArm, rightForearm, rightHand, grip - wrist * palm, wrist);
            grip = rightHand.position + rightHand.rotation * palm;
            tool.SetPositionAndRotation(grip, turn);
            if (leftHand != null && t < ReboundFlight + .14f)
                SolveArm(leftArm, leftForearm, leftHand, grip + turn * (entry.secondHandGrip * entry.scale) - leftHand.rotation * leftPalmOffset, leftHand.rotation);
            if (t >= ReboundFlight && ReboundGap < 0f) ReboundGap = Vector3.Distance(grip + turn * blunt, Forehead());
        }
        // The free hand goes up and rubs the bump.
        float rub = Ease(ReboundFlight + .14f, ReboundFlight + .55f, t) * (1f - Ease(ReboundSeconds - .7f, ReboundSeconds - .1f, t));
        if (rub <= 0f || leftHand == null || leftGrip == null) return;
        Vector3 spot = Forehead() - transform.right * .07f + Vector3.up * .05f + (transform.right * Mathf.Sin(t * 13f) + Vector3.up * Mathf.Cos(t * 13f)) * .018f;
        Quaternion flat = Turned(leftGrip, transform.right * .75f + Vector3.up * .5f - transform.forward * .25f, Vector3.up * .6f - transform.right * .4f);
        Quaternion hand = Quaternion.Slerp(leftHand.rotation, flat, rub);
        Vector3 from = leftHand.position + leftHand.rotation * leftPalmOffset;
        // Around the front of the chest, not through it.
        Vector3 way = Vector3.Lerp(from, spot, rub) + transform.forward * (.16f * Mathf.Sin(Mathf.PI * rub));
        SolveArm(leftArm, leftForearm, leftHand, way - hand * leftPalmOffset, hand);
    }
}
