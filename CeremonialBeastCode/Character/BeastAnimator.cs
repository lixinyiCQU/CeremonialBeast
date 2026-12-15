using System;
using CeremonialBeast.CeremonialBeastCode.Powers;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace CeremonialBeast.CeremonialBeastCode.Character;

internal static class BeastAnimator
{
    internal static CreatureAnimator Create(MegaSprite controller, Creature creature, Action? onAntlerToss = null)
    {
        AnimState idleState = new("idle_loop", isLooping: true);
        AnimState castState = new("shrill");
        AnimState attackState = new("attack");
        AnimState antlerState = new("attack");
        AnimState hitState = new("hurt");
        AnimState deadState = new("die");
        AnimState plowEndDeadState = new("plow_end_die");
        AnimState stunState = new("stun");
        AnimState stunLoopState = new("stun_loop", isLooping: true);
        AnimState wakeUpState = new("wake_up");
        AnimState plowState = new("plow");
        AnimState plowEndState = new("plow_end");

        Func<bool> isAlive = () => creature.IsAlive;
        Func<bool> isRinging = () => creature.IsAlive && creature.HasPower<RingingPower>();
        // Successors are queued when an action starts. Stun/Unstun replace that queue
        // when Ringing changes during playback; the condition is not a per-frame poll.
        foreach (AnimState state in new[] { castState, attackState, antlerState, hitState, wakeUpState, plowEndState })
        {
            state.AddNextState(stunLoopState, isRinging);
            state.NextState = idleState;
        }
        stunState.NextState = stunLoopState;

        CreatureAnimator animator = new(isRinging() ? stunLoopState : idleState, controller);
        animator.AddAnyState("Idle", stunLoopState, isRinging);
        animator.AddAnyState("Idle", idleState, isAlive);
        animator.AddAnyState("Revive", wakeUpState, isAlive);
        animator.AddAnyState("Cast", castState, isAlive);
        animator.AddAnyState("Attack", attackState, isAlive);
        animator.AddAnyState("AntlerToss", antlerState, () =>
        {
            if (!creature.IsAlive)
                return false;
            onAntlerToss?.Invoke();
            return true;
        });
        animator.AddAnyState("Hit", hitState, isAlive);
        animator.AddAnyState("Stun", stunState, isRinging);
        animator.AddAnyState("Unstun", wakeUpState, () => creature.IsAlive && !creature.HasPower<RingingPower>());
        animator.AddAnyState("Plow", plowState, isAlive);
        animator.AddAnyState("EndPlow", plowEndState, isAlive);
        animator.AddAnyState("PlowCharge", plowState, isAlive);
        animator.AddAnyState("PlowHit", hitState, isAlive);
        animator.AddAnyState("Dead", deadState);
        animator.AddAnyState("PlowDead", plowEndDeadState);
        return animator;
    }
}
