using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;

namespace CeremonialBeast.CeremonialBeastCode.Powers;

public sealed class TipharethPower : CeremonialBeastPower
{
    // Scope suppression to this async healing chain, so independent player actions still trigger.
    private static readonly AsyncLocal<bool> SharingHealing = new();

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override string CustomPackedIconPath => "res://CeremonialBeast/images/powers/tiphareth_power.png";
    public override string CustomBigIconPath => CustomPackedIconPath;

    private async Task ShareAfterHealing(Task original, ICombatState combat, int amount)
    {
        await original;
        if (Owner.CombatState != combat
            || !Owner.IsAlive || Owner.GetPower<TipharethPower>() != this)
            return;

        int sharedAmount = (int)Math.Ceiling(amount / 2m);
        var recipients = combat.Players.Where(player => player.Creature != Owner
            && player.Creature.IsAlive).ToList();
        if (recipients.Count == 0)
            return;

        Flash();
        bool previous = SharingHealing.Value;
        SharingHealing.Value = true;
        try
        {
            foreach (var player in recipients)
            {
                if (Owner.CombatState != combat)
                    break;
                if (player.Creature.IsAlive && player.Creature.CombatState == combat)
                    await CreatureCmd.Heal(player.Creature, sharedAmount);
            }
        }
        finally
        {
            SharingHealing.Value = previous;
        }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Heal), new Type[] { typeof(Creature), typeof(decimal), typeof(bool) })]
    internal static class HealingPatch
    {
        internal sealed class HealSnapshot(TipharethPower power, ICombatState combat)
        {
            internal TipharethPower Power { get; } = power;
            internal ICombatState Combat { get; } = combat;
            internal int Amount { get; private set; }
            private bool _recorded;

            internal void Record(int before, int after)
            {
                if (_recorded)
                    return;
                _recorded = true;
                Amount = Math.Max(0, after - before);
            }
        }

        [HarmonyPrefix]
        internal static void Prefix(Creature creature, out HealSnapshot? __state)
        {
            __state = null;
            if (SharingHealing.Value || !creature.IsAlive
                || creature.CombatState is not { } combat || creature.GetPower<TipharethPower>() is not { } power)
                return;
            __state = new(power, combat);
            creature.CurrentHpChanged += __state.Record;
        }

        [HarmonyPostfix]
        internal static void Postfix(Creature creature, HealSnapshot? __state, ref Task __result)
        {
            if (__state == null)
                return;
            creature.CurrentHpChanged -= __state.Record;
            // Heal changes HP before its first await. Capture that first actual delta,
            // including BaseLib healing modifiers and the Max HP cap, not the requested amount.
            if (__state.Amount > 0)
                __result = __state.Power.ShareAfterHealing(__result, __state.Combat, __state.Amount);
        }

        [HarmonyFinalizer]
        internal static void Finalizer(Creature creature, HealSnapshot? __state)
        {
            if (__state != null)
                creature.CurrentHpChanged -= __state.Record;
        }
    }
}
