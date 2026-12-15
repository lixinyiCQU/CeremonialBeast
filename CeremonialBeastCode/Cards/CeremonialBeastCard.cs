using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using CeremonialBeast.CeremonialBeastCode.Character;
using CeremonialBeast.CeremonialBeastCode.Extensions;
using MegaCrit.Sts2.Core.Audio;
using MegaCrit.Sts2.Core.Commands; 
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer; 
using CeremonialBeast.CeremonialBeastCode.Powers;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Nodes.Combat;
using BeastCharacter = CeremonialBeast.CeremonialBeastCode.Character.CeremonialBeast;

namespace CeremonialBeast.CeremonialBeastCode.Cards;
public enum RingingBehavior
{
    Blocked,
    Require,
    Exempt,
    Dynamic
}

[Pool(typeof(CeremonialBeastCardPool))]
public abstract class CeremonialBeastCard(int cost, CardType type, CardRarity rarity, TargetType target) :
    CustomCardModel(cost, type, rarity, target)
{
    public override string CustomPortraitPath => $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath => CustomPortraitPath;
    public override string BetaPortraitPath => CustomPortraitPath;

    public virtual RingingBehavior RingingInteractBehavior => RingingBehavior.Blocked;

    protected virtual bool UsesPlowAnimation => false;
    protected virtual bool UsesChargeShield => false;

    protected override bool IsPlayable
    {
        get
        {
            bool basePlayable = base.IsPlayable;

            if (Owner?.Creature == null)
            {
                return basePlayable;
            }

            bool hasRinging = Owner.Creature.HasPower<RingingPower>();
            bool hasSacrilegiousCeremony = Owner.Creature.HasPower<SacrilegiousCeremonyPower>();

            switch (RingingInteractBehavior)
            {
                case RingingBehavior.Require:
                    return basePlayable && hasRinging;

                case RingingBehavior.Exempt:
                case RingingBehavior.Dynamic:
                    return basePlayable;

                case RingingBehavior.Blocked:
                default:
                    if (hasSacrilegiousCeremony) return basePlayable;
                    return basePlayable && !hasRinging;
            }
        }
    }
    protected override bool ShouldGlowGoldInternal => 
        RingingInteractBehavior == RingingBehavior.Require ? IsPlayable : base.ShouldGlowGoldInternal;

    protected sealed override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        bool alreadyInRinging = Owner?.Creature?.HasPower<RingingPower>() ?? false;
        bool entersRingingFromThisCard = !alreadyInRinging && this.Tags.Contains(CustomTags.Ringing);
        bool usePlowAnimation = UsesPlowAnimation;

        if (this.Tags.Contains(CustomTags.Ringing))
        {
            await PowerCmd.Apply<RingingPower>(
                choiceContext,
                Owner!.Creature, 
                1m, 
                Owner.Creature, 
                this
            );
        }

        BeastChargeVfx? chargeShield = null;
        try
        {
            if (Owner?.Creature is { IsAlive: true } && Owner.Character != null)
            {
                if (usePlowAnimation)
                {
                    SfxCmd.Play(BeastCharacter.PlowSfx);
                    await CreatureCmd.TriggerAnim(Owner.Creature, "Plow", 0f);
                    if (UsesChargeShield && Owner.Creature.GetCreatureNode() is { } chargeNode)
                        chargeShield = BeastChargeVfx.Create(chargeNode);
                    await Cmd.Wait(0.5f);
                }
                else if (Type == CardType.Power)
                {
                    SfxCmd.Play(BeastCharacter.ShrillSfx);
                    await CreatureCmd.TriggerAnim(Owner.Creature, "Cast", Owner.Character.CastAnimDelay);
                }
            }

            // Visual cancellation must never skip or repeat the card's gameplay effects.
            await OnPlayCard(choiceContext, cardPlay);

            if (usePlowAnimation && Owner?.Creature is { IsAlive: true } creature)
            {
                await Cmd.Wait(0.2f, ignoreCombatEnd: true);
                var node = creature.GetCreatureNode();
                if (creature.IsAlive && GodotObject.IsInstanceValid(node) && node.IsInsideTree()
                    && node.SpineAnimation.GetCurrentAnimationName() == "plow")
                {
                    if (GodotObject.IsInstanceValid(chargeShield))
                        chargeShield.FadeOut();
                    SfxCmd.Play(BeastCharacter.PlowEndSfx);
                    await CreatureCmd.TriggerAnim(creature, "EndPlow", 0f);
                    await WaitForPlowEnd(creature, node);
                }
            }

            if (entersRingingFromThisCard && Owner?.Creature is { IsAlive: true } ringingCreature
                && ringingCreature.HasPower<RingingPower>())
            {
                SfxCmd.Play(BeastCharacter.StunSfx);
                await CreatureCmd.TriggerAnim(ringingCreature, "Stun", 0.6f);
            }
        }
        finally
        {
            if (GodotObject.IsInstanceValid(chargeShield))
                chargeShield.QueueFree();
        }
    }

    private static async Task WaitForPlowEnd(Creature creature, NCreature node)
    {
        // ponytail: bounded visual polling; use track-specific events if more actions need it.
        float elapsed = 0f;
        while (creature.IsAlive && GodotObject.IsInstanceValid(node) && node.IsInsideTree()
            && node.SpineAnimation.GetCurrentAnimationName() == "plow_end" && elapsed < 3f)
        {
            float step = Mathf.Min(node.GetCurrentAnimationTimeRemaining(), 1f / 60f);
            if (step <= 0f)
                break;
            try
            {
                if (!await Cmd.TryWait(step, node.DeathAnimCancelToken.Token, ignoreCombatEnd: true))
                    break;
            }
            catch (OperationCanceledException) when (node.DeathAnimCancelToken.IsCancellationRequested)
            {
                break;
            }
            elapsed += step;
        }
    }

    protected virtual Task OnPlayCard(PlayerChoiceContext choiceContext, CardPlay play)
    {
        return Task.CompletedTask;
    }
}
