using CeremonialBeast.CeremonialBeastCode.Cards;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;

// Run: dotnet run --project checks/CardChecks/CardChecks.csproj -c Release
// Production card methods run unchanged. Game command boundaries are simulated;
// the actual RingingPower counter is covered by the separate hook checks.
var context = new PlayerChoiceContext();
var target = new Creature();
var pain = new PainReversal();
pain.Owner.Creature.CurrentHp = 51;
pain.DynamicVars["LostHp"].BaseValue = 999; // Deliberately stale UI preview.
await pain.PlayForCheck(context, target);
Require(CreatureCmd.DamageCalls.Last() == (35m, context), "Pain Reversal must use live HP, not UI state");
pain.Owner.Creature.CurrentHp = 86;
await pain.PlayForCheck(context, target);
Require(CreatureCmd.DamageCalls.Count == 1, "Full HP must produce no HP loss even with stale UI state");
Console.WriteLine("PASS Pain Reversal live HP and full HP");

var sharedCombat = new MegaCrit.Sts2.Core.Combat.CombatState();
var first = new RingingEcho { Owner = new Player { Creature = new() { CombatState = sharedCombat, RingingEntries = 2 } } };
var second = new RingingEcho { Owner = new Player { Creature = new() { CombatState = sharedCombat, RingingEntries = 5 } } };
await first.PlayForCheck(context, target);
Require(AttackCommand.LastHitCount == 2, "Ringing Echo must read its first owner's count");
await second.PlayForCheck(context, target);
Require(AttackCommand.LastHitCount == 5, "Ringing Echo must read its second owner's count");
Console.WriteLine("PASS Ringing Echo owner-specific counter lookup");

AttackCommand.KillTarget = true;
var harvest = new CeremonialHarvest();
var forbidden = new CardModel { CanBeEnchanted = false };
var valid = new CardModel();
harvest.Owner.Deck.Cards.AddRange([forbidden, valid]);
await harvest.PlayForCheck(context, target);
Require(CardCmd.Enchanted.SequenceEqual([valid]), "Harvest must skip ineligible cards before random selection");
Console.WriteLine("PASS Harvest filters invalid enchantment targets");

CardCmd.Enchanted.Clear();
harvest.Owner.Deck.Cards.Clear();
harvest.Owner.Deck.Cards.Add(forbidden);
await harvest.PlayForCheck(context, target);
Require(CardCmd.Enchanted.Count == 0, "Harvest with no eligible deck cards must finish without throwing");
Console.WriteLine("PASS Harvest empty eligible set");

var stomp = new Stomp();
await stomp.PlayForCheck(context, target);
Require(CeremonialBeast.CeremonialBeastCode.PowerCmd.Contexts.Count == 2
    && CeremonialBeast.CeremonialBeastCode.PowerCmd.Contexts.All(value => ReferenceEquals(value, context)),
    "Stomp must preserve the original choice context through both power applications");
Console.WriteLine("PASS card power applications preserve the choice context");
var tiphareth = new Tiphareth();
CeremonialBeast.CeremonialBeastCode.PowerCmd.Contexts.Clear();
await tiphareth.PlayForCheck(context, target);
Require(tiphareth.MultiplayerConstraint == MegaCrit.Sts2.Core.Entities.Cards.CardMultiplayerConstraint.MultiplayerOnly
    && ReferenceEquals(CeremonialBeast.CeremonialBeastCode.PowerCmd.Contexts.Single(), context),
    "Tiphareth must stay multiplayer-only and retain the caller's choice context");
tiphareth.UpgradeForCheck();
Require(tiphareth.AddedKeywords.Contains(MegaCrit.Sts2.Core.Entities.Cards.CardKeyword.Innate), "Tiphareth+ must be Innate");
Console.WriteLine("PASS Tiphareth multiplayer constraint, context and Innate upgrade");

var combat = new MegaCrit.Sts2.Core.Combat.CombatState();
Player[] players = [new(), new(), new(), new()];
foreach (var player in players) { player.Creature.CombatState = combat; combat.Players.Add(player); }
players[0].Creature.CurrentHp = 43; // Exact half of default 86.
players[1].Creature.CurrentHp = 44;
players[2].Creature.CurrentHp = 0;
players[3].Creature.MaxHp = 85;
players[3].Creature.CurrentHp = 42;
var geburah = new Geburah { Owner = players[0] };
await geburah.PlayForCheck(context, target);
Require(players[0].Hand.Count == 1 && players[3].Hand.Count == 1
    && players[1].Hand.Count == 0 && players[2].Hand.Count == 0,
    "Geburah eligibility must include exact half, handle odd Max HP and exclude dead players");
Require(players.Where(player => player.Hand.Count > 0).All(player => player.Hand.Single() is MegaCrit.Sts2.Core.Models.Cards.Justice
    && ReferenceEquals(player.Hand.Single().Owner, player) && !player.Hand.Single().IsUpgraded)
    && ReferenceEquals(CardPileCmd.LastCreator, players[0]), "Geburah must generate native Justice for each recipient");
Console.WriteLine("PASS Geburah native Justice, recipient ownership and HP threshold");

foreach (var player in players) player.Hand.Clear();
geburah.UpgradeForCheck();
await geburah.PlayForCheck(context, target);
Require(players[0].Hand.Single().IsUpgraded && players[3].Hand.Single().IsUpgraded,
    "Geburah+ must upgrade every generated Justice");
Console.WriteLine("PASS Geburah+ upgraded Justice for each eligible player");
Console.WriteLine("8/8 card checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
