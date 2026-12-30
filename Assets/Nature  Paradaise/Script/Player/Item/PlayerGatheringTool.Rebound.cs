using System.Collections;
using UnityEngine;

/// <summary>
/// A blow that can never work: a tool of too low a level, a hammer on a tree, an axe on a rock. The tool springs back onto
/// the player's own head and little birds circle it until the dizziness is over. Costs nothing but the time.
/// </summary>
public sealed partial class PlayerGatheringTool
{
    /// <summary>True while the player is being knocked and dizzy.</summary>
    public bool IsDizzy { get; private set; }

    static bool Stands(Component thing) => thing is WorldGatherable rock ? rock.isActiveAndEnabled && rock.CanHammer : thing is WorldTree tree && tree.isActiveAndEnabled && tree.IsAvailable;

    /// <summary>Walks up to the rock or tree and strikes it in vain; the message says what is needed instead.</summary>
    void StrikeInVain(PlayerToolType tool, Component thing, string message)
    {
        var shape = thing.GetComponent<Collider>();
        PlayerToolApproach.For(this).Begin(this,
            () => thing is WorldGatherable rock ? rock.GetInteractionPoint(transform.position + Vector3.up * .6f) : shape != null ? shape.ClosestPoint(transform.position + Vector3.up * .7f) : thing.transform.position,
            .8f, () => StartCoroutine(ReboundRoutine(tool, thing, message)), () => thing != null && Stands(thing), thing.transform);
    }

    IEnumerator ReboundRoutine(PlayerToolType tool, Component thing, string message)
    {
        BeginTimedAction();
        IsDizzy = true;
        bool hammer = tool == PlayerToolType.Hammer;
        var tree = thing as WorldTree;
        var rock = thing as WorldGatherable;
        if (rock != null) FaceGatherable(rock); else movement?.FaceTowardsInteraction(thing.transform.position);
        Vector3 point = tree != null ? AxeHitPoint(tree) : rock.GetInteractionPoint(transform.position + Vector3.up * .8f);
        float strike = hammer ? hammerImpactDelay : AxeContactTime;
        var hands = GetComponent<PlayerHeldTools>();
        if (hammer) hands?.BeginWorkAction(tool, point, strike); else hands?.BeginWorkAction(tool, point, strike, strike);
        hands?.BeginRebound(strike);
        status?.PulseActivity(PlayerMovementState.ToolAction);
        TriggerAnimation(hammer ? hammerTrigger : axeTrigger);
        RestoreAxeAnimator();
        axeAnimator = movement != null ? movement.CharacterAnimator : null;
        if (axeAnimator != null) { axeAnimatorSpeed = axeAnimator.speed; if (!hammer) SetAxeAnimatorSpeed(axeAnimatorSpeed * AxeSwingSpeed); }
        yield return new WaitForSeconds(strike);

        // It strikes and springs off.
        Vector3 back = transform.position - point; back.y = .5f;
        FarmActionEffects.Burst(tree != null ? FarmEffect.Axe : FarmEffect.Hammer, point, back.normalized, .16f, 1, false);
        HuntSounds.Play(tree != null ? HuntSounds.Kind.Thud : HuntSounds.Kind.Clang, point, .6f, tree != null ? 1.3f : 1f);
        cameraFollow?.AddImpulse(.12f, .12f);
        yield return new WaitForSeconds(PlayerHeldTools.ReboundFlight);
        RestoreAxeAnimator();

        // On the head.
        HuntSounds.Play(HuntSounds.Kind.Bonk, transform.position, .7f);
        cameraFollow?.AddImpulse(.16f, .16f);
        SaveLoadFeedback.Instance?.ShowMessage(message);
        float dizzy = PlayerHeldTools.ReboundSeconds - PlayerHeldTools.ReboundFlight;
        DizzyBirds.Show(hands != null ? hands.Head : null, transform, dizzy);
        yield return new WaitForSeconds(dizzy);
        StopDizzy();
        EndTimedAction();
    }

    void StopDizzy()
    {
        if (!IsDizzy) return;
        IsDizzy = false;
        GetComponent<PlayerHeldTools>()?.EndRebound();
        DizzyBirds.Hide(transform);
    }
}
