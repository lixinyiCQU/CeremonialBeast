using CeremonialBeast.CeremonialBeastCode.Powers;
using CeremonialBeast.CeremonialBeastCode.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

// Links real production hook implementations; command/UI/engine boundaries are stubs.
var tests = new (string Name, Func<Task> Run)[]
{
    ("each bell triggers once per owner and resets each combat", async () =>
    {
        var combat = new CombatState();
        var first = NewPlayer(combat);
        var second = NewPlayer(combat);
        var a = new RustedCopperBell { Owner = first };
        var b = new RustedCopperBell { Owner = second };
        await a.BeforeCombatStart();
        await b.BeforeCombatStart();
        await a.TriggerBellEffect(null, combat);
        await a.TriggerBellEffect(null, combat);
        await b.TriggerBellEffect(null, combat);
        Require(first.Creature.Block == 8 && second.Creature.Block == 8, "one player consumed another player's bell");
        await a.BeforeCombatStart();
        await a.TriggerBellEffect(null, new CombatState());
        Require(first.Creature.Block == 16, "bell did not reset for a new combat");
    }),
    ("Rain Dance waits for its owner and activates once", async () =>
    {
        var combat = new CombatState();
        var owner = NewPlayer(combat);
        var ally = NewPlayer(combat);
        var power = new RainDancePower { Owner = owner.Creature, Amount = 3 };
        await power.AfterPlayerTurnStart(new PlayerChoiceContext(), ally);
        Require(owner.Creature.Stats.Count == 0, "another player triggered Rain Dance");
        var context = new PlayerChoiceContext();
        await power.AfterPlayerTurnStart(context, owner);
        await power.AfterPlayerTurnStart(context, owner);
        Require(owner.Creature.Stats.Values.Sum() == 6, "owner activation was missing or duplicated");
        Require(ReferenceEquals(CommandLog.LastPowerContext, context), "existing choice context was lost");
        await power.AfterSideTurnEnd(context, CombatSide.Player, [owner.Creature]);
        Require(owner.Creature.Stats.Values.Sum() == 0 && power.Removed, "temporary stats did not expire");
    }),
    ("Gigantification cleanup preserves death without invoking another kill", async () =>
    {
        var creature = new Creature { MaxHp = 200, CurrentHp = 0 };
        var power = new GigantificationPower { Owner = creature };
        GigantificationPower.BonusHpTracker.Set(creature, 100);
        await power.AfterRemoved(creature);
        Require(creature.MaxHp == 100 && creature.CurrentHp == 0, "cleanup revived the dead owner");
        Require(creature.CurrentHpSetCalls == 0, "zero HP setter would re-enter official Kill");
        await power.AfterCombatEnd(new CombatRoom());
        Require(creature.MaxHp == 100, "cleanup ran twice");
        var living = new Creature { MaxHp = 200, CurrentHp = 90 };
        GigantificationPower.BonusHpTracker.Set(living, 100);
        await new GigantificationPower { Owner = living }.AfterRemoved(living);
        Require(living.MaxHp == 100 && living.CurrentHp == 45, "living HP ratio changed");
    }),
    ("Ringing counts are isolated by creature and combat", async () =>
    {
        var combat = new CombatState();
        var first = NewPlayer(combat);
        var second = NewPlayer(combat);
        await new RingingPower { Owner = first.Creature }.AfterApplied(null, null);
        await new RingingPower { Owner = first.Creature }.AfterApplied(null, null);
        await new RingingPower { Owner = second.Creature }.AfterApplied(null, null);
        Require(RingingPower.GetRingingCount(first.Creature) == 2, "first player's count is incorrect");
        Require(RingingPower.GetRingingCount(second.Creature) == 1, "ally's Ringing leaked into the count");
        first.Creature.CombatState = new CombatState();
        Require(RingingPower.GetRingingCount(first.Creature) == 0, "prior combat count leaked");
        first.Creature.CombatState = null;
        Require(RingingPower.GetRingingCount(first.Creature) == 0, "out-of-combat preview must be zero");
    }),
    ("Plow death cleanup cannot recreate attributes or retain temporary debts", async () =>
    {
        foreach (bool reversed in new[] { false, true })
        {
            var player = NewPlayer(new CombatState());
            if (reversed) player.Relics.Add(new PaleAntlers());
            player.Creature.Stats[typeof(PlowPower)] = 4;
            var power = new PlowPower { Owner = player.Creature };
            await power.BeforeSideTurnStart(new PlayerChoiceContext(), CombatSide.Player, [player.Creature], player.Creature.CombatState!);
            player.Creature.CurrentHp = 0;
            player.Creature.Stats.Clear(); // Official death clears all powers before AfterRemoved.
            await power.AfterRemoved(player.Creature);
            Require(player.Creature.Stats.Count == 0, "death cleanup recreated attribute powers");
            player.Creature.CurrentHp = 50;
            await power.AfterRemoved(player.Creature);
            Require(player.Creature.Stats.Count == 0, "temporary debts survived death cleanup");
        }
    }),
    ("Plow living cleanup still reverses normal and Pale Antlers attributes", async () =>
    {
        foreach (bool reversed in new[] { false, true })
        {
            var player = NewPlayer(new CombatState());
            if (reversed) player.Relics.Add(new PaleAntlers());
            player.Creature.Stats[typeof(PlowPower)] = 4;
            var power = new PlowPower { Owner = player.Creature };
            await power.BeforeSideTurnStart(new PlayerChoiceContext(), CombatSide.Player, [player.Creature], player.Creature.CombatState!);
            Require(player.Creature.Stats[typeof(StrengthPower)] == (reversed ? -4 : 4), "Strength setup is incorrect");
            Require(player.Creature.Stats[typeof(DexterityPower)] == (reversed ? 4 : -4), "Dexterity setup is incorrect");
            await power.AfterRemoved(player.Creature);
            Require(player.Creature.Stats[typeof(StrengthPower)] == 0 && player.Creature.Stats[typeof(DexterityPower)] == 0,
                "living cleanup failed to reverse temporary attributes");
        }
    }),
    ("Dance of Death cannot retain pending damage after removal or combat", async () =>
    {
        var owner = NewPlayer(new CombatState());
        var power = new DanceOfDeathPower { Owner = owner.Creature };
        DanceOfDeathPower.StoredDamage.Set(owner.Creature, 24);
        await power.AfterCombatEnd(new CombatRoom());
        Require(power.RealDamage == 0, "pending damage survived the end of combat");
        DanceOfDeathPower.StoredDamage.Set(owner.Creature, 12);
        await power.AfterRemoved(owner.Creature);
        Require(power.RealDamage == 0, "pending damage survived death or power removal");
    }),
    ("Sacrifice Blood includes lethal attack damage and filters other sources", async () =>
    {
        var owner = NewPlayer(new CombatState());
        owner.Creature.CurrentHp = 20;
        var target = new Creature { CurrentHp = 0 };
        var attack = new CardModel { Owner = owner, Type = CardType.Attack };
        var power = new SacrificeBloodPower { Owner = owner.Creature };
        var context = new PlayerChoiceContext();
        // Official damage broadcasts Given for a lethal hit and skips Received.
        await power.AfterDamageGiven(context, owner.Creature, new DamageResult { UnblockedDamage = 11 }, ValueProp.Move, target, attack);
        await power.AfterDamageGiven(context, target, new DamageResult { UnblockedDamage = 100 }, ValueProp.Move, owner.Creature, attack);
        await power.AfterDamageGiven(context, owner.Creature, new DamageResult { UnblockedDamage = 100 }, ValueProp.Move, target,
            new CardModel { Owner = owner, Type = CardType.Skill });
        await power.AfterCardPlayed(context, new CardPlay { Card = attack });
        Require(owner.Creature.CurrentHp == 25 && power.Removed, "lethal attack was excluded or wrong sources were included");
        await power.AfterCardPlayed(context, new CardPlay { Card = attack });
        Require(owner.Creature.CurrentHp == 25, "damage accumulator was reused");
    }),
    ("Tiphareth shares actual capped healing and rounds one HP upward", async () =>
    {
        var (_, players) = HealingPlayers(2);
        players[0].Creature.CurrentHp = 99;
        await CreatureCmd.Heal(players[0].Creature, 20);
        Require(players[0].Creature.CurrentHp == 100 && players[1].Creature.CurrentHp == 21,
            "overhealing was shared instead of the one actual restored HP");
        Require(CreatureCmd.HealLog.Count == 2, "shared healing bounced back");
        CreatureCmd.HealLog.Clear();
        await CreatureCmd.Heal(players[0].Creature, 20);
        Require(CreatureCmd.HealLog.Count == 1 && players[1].Creature.CurrentHp == 21,
            "full-health healing must not trigger sharing");
    }),
    ("Tiphareth observes healing modifiers and excludes later HP changes", async () =>
    {
        var (_, players) = HealingPlayers(2);
        var owner = players[0].Creature;
        CreatureCmd.HealModifierForCheck = (target, amount) => target == owner ? amount * 2 : amount;
        // Simulate a synchronous later hook changing the same HP after HealInternal.
        CreatureCmd.AfterHealForCheck = target => { if (target == owner) target.CurrentHp += 7; return Task.CompletedTask; };
        await CreatureCmd.Heal(owner, 2);
        Require(owner.CurrentHp == 31 && players[1].Creature.CurrentHp == 22,
            "sharing must use the four modified HP, not requested HP or later HP changes");
        Require(owner.HpListenerCount == 0, "heal observation listener leaked");
    }),
    ("multiple Tiphareth owners do not retrigger shared heals", async () =>
    {
        var (_, players) = HealingPlayers(3);
        await CreatureCmd.Heal(players[0].Creature, 5);
        Require(players.Select(player => player.Creature.CurrentHp).SequenceEqual([25, 23, 23])
            && CreatureCmd.HealLog.Count == 3, "Tiphareth owners amplified each other's shared healing");
    }),
    ("independent healing chains are not suppressed while another awaits", async () =>
    {
        var (_, players) = HealingPlayers(3);
        var gate = new TaskCompletionSource();
        bool gated = false;
        CreatureCmd.AfterHealForCheck = target =>
        {
            if (target != players[0].Creature || gated) return Task.CompletedTask;
            gated = true;
            return gate.Task;
        };
        Task first = CreatureCmd.Heal(players[0].Creature, 5);
        Require(!first.IsCompleted && players[0].Creature.HpListenerCount == 0, "observation must end before awaiting heal hooks");
        await CreatureCmd.Heal(players[1].Creature, 1);
        gate.SetResult();
        await first;
        Require(players.Select(player => player.Creature.CurrentHp).SequenceEqual([26, 24, 24]),
            "an independent player's heal was suppressed or attributed to the pending heal");
    }),
    ("Tiphareth still shares a final-enemy heal while the same combat power exists", async () =>
    {
        var (combat, players) = HealingPlayers(2);
        combat.HittableEnemies.Clear();
        await CreatureCmd.Heal(players[0].Creature, 3);
        Require(players[1].Creature.CurrentHp == 22, "last-enemy lifesteal healing was discarded");
    }),
    ("Tiphareth stops sharing after combat changes and removes event listeners", async () =>
    {
        var (_, players) = HealingPlayers(2);
        var owner = players[0].Creature;
        var gate = new TaskCompletionSource();
        CreatureCmd.AfterHealForCheck = _ => gate.Task;
        Task heal = CreatureCmd.Heal(owner, 4);
        owner.CombatState = new CombatState();
        gate.SetResult();
        await heal;
        Require(players[1].Creature.CurrentHp == 20 && owner.HpListenerCount == 0,
            "a pending heal escaped into a different combat or leaked a listener");
        TipharethPower.HealingPatch.Prefix(owner, out var snapshot);
        TipharethPower.HealingPatch.Finalizer(owner, snapshot);
        Require(owner.HpListenerCount == 0, "the exception finalizer must unsubscribe too");
    }),
    ("Tiphareth restores suppression after a shared heal faults", async () =>
    {
        var (_, players) = HealingPlayers(2);
        CreatureCmd.AfterHealForCheck = target => target == players[1].Creature
            ? Task.FromException(new InvalidOperationException("simulated heal failure")) : Task.CompletedTask;
        bool failed = false;
        try { await CreatureCmd.Heal(players[0].Creature, 5); }
        catch (InvalidOperationException) { failed = true; }
        Require(failed, "original heal failure must propagate");
        CreatureCmd.AfterHealForCheck = null;
        CreatureCmd.HealLog.Clear();
        await CreatureCmd.Heal(players[0].Creature, 1);
        Require(CreatureCmd.HealLog.Count == 2, "a failed sharing chain permanently suppressed later heals");
    })
};
int failed = 0;
foreach (var test in tests)
{
    try { await test.Run(); Console.WriteLine($"PASS {test.Name}"); }
    catch (Exception error) { failed++; Console.Error.WriteLine($"FAIL {test.Name}: {error.Message}"); }
}
Console.WriteLine($"{tests.Length - failed}/{tests.Length} hook checks passed.");
return failed == 0 ? 0 : 1;

static Player NewPlayer(CombatState combat)
{
    var player = new Player();
    player.Creature.Player = player;
    player.Creature.CombatState = combat;
    combat.Players.Add(player);
    return player;
}
static (CombatState Combat, Player[] Players) HealingPlayers(int count)
{
    CreatureCmd.HealLog.Clear();
    CreatureCmd.HealModifierForCheck = null;
    CreatureCmd.AfterHealForCheck = null;
    var combat = new CombatState();
    var players = Enumerable.Range(0, count).Select(_ => NewPlayer(combat)).ToArray();
    foreach (var player in players)
    {
        player.Creature.CurrentHp = 20;
        player.Creature.PowerInstances[typeof(TipharethPower)] = new TipharethPower { Owner = player.Creature };
    }
    return (combat, players);
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
