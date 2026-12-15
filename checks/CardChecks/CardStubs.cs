// The card methods are production code. Game commands, UI and combat state are
// simulated at their boundary; these checks do not replace in-game integration.
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace BaseLib.Abstracts
{
    public class CustomEnchantmentModel : EnchantmentModel
    {
        protected virtual string? CustomIconPath => null;
    }
}
namespace BaseLib.Utils { }
namespace BaseLib.Patches.Content { }
namespace MegaCrit.Sts2.Core.Models.Enchantments { }
namespace MegaCrit.Sts2.Core.Entities.Powers { }
namespace MegaCrit.Sts2.Core.GameActions.Multiplayer { public sealed class PlayerChoiceContext; }
namespace MegaCrit.Sts2.Core.ValueProps
{
    [Flags] public enum ValueProp { Move = 1, Unblockable = 2, Unpowered = 4 }
}
namespace MegaCrit.Sts2.Core.Entities.Cards
{
    public enum CardType { None, Attack, Skill, Power, Status, Curse, Quest }
    public enum CardRarity { Basic, Common, Uncommon, Rare }
    public enum TargetType { Self, AnyEnemy, AllEnemies, AllAllies }
    public enum CardKeyword { Exhaust, Innate }
    public enum CardMultiplayerConstraint { None, MultiplayerOnly }
    public enum CardTag { Ringing }
    public enum CardPreviewMode { Normal }
    public enum PileType { Deck, Hand }
    public sealed class CardPlay { public Creature? Target { get; init; } }
    public sealed class CardPile { public List<CardModel> Cards { get; } = []; }
    public static class Piles { public static CardPile GetPile(this PileType _, Player owner) => owner.Deck; }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    public sealed class Player
    {
        public Creature Creature { get; set; } = new();
        public CardPile Deck { get; } = new();
        public List<CardModel> Hand { get; } = [];
        public RunState RunState { get; } = new();
    }
    public sealed class RunState { public RandomSources Rng { get; } = new(); }
    public sealed class RandomSources { public SelectionRng CombatCardSelection { get; } = new(); }
    public sealed class SelectionRng { public T NextItem<T>(IReadOnlyList<T> items) => items[0]; }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature
    {
        public int MaxHp { get; set; } = 86;
        public int CurrentHp { get; set; } = 86;
        public int RingingEntries { get; set; }
        public MegaCrit.Sts2.Core.Combat.CombatState CombatState { get; set; } = new();
        public bool IsAlive => CurrentHp > 0;
        public List<PowerModel> Powers { get; } = [];
    }
    public sealed class DamageResult { public bool WasTargetKilled { get; init; } }
}
namespace MegaCrit.Sts2.Core.Combat
{
    public sealed class CombatState
    {
        public List<Player> Players { get; } = [];
        public T CreateCard<T>(Player owner) where T : CardModel, new() => new() { Owner = owner };
    }
}
namespace MegaCrit.Sts2.Core.Models
{
    public class PowerModel { public bool ShouldOwnerDeathTriggerFatal() => true; }
    public class EnchantmentModel
    {
        public virtual bool CanEnchant(CardModel card) => card.CanBeEnchanted && card.Enchantment == null;
        public EnchantmentModel ToMutable() => (EnchantmentModel)MemberwiseClone();
    }
    public static class ModelDb { public static T Enchantment<T>() where T : EnchantmentModel, new() => new(); }
    public class CardModel
    {
        private Dictionary<string, DynamicVar>? _vars;
        public Player Owner { get; set; } = new();
        public EnchantmentModel? Enchantment { get; set; }
        public CardModel? DeckVersion { get; set; }
        public bool CanBeEnchanted { get; set; } = true;
        public virtual bool CanBeGeneratedInCombat => true;
        public MegaCrit.Sts2.Core.Combat.CombatState CombatState => Owner.Creature.CombatState;
        public bool IsUpgraded { get; set; }
        public HashSet<CardKeyword> AddedKeywords { get; } = [];
        public virtual string CustomPortraitPath => "";
        public virtual CardMultiplayerConstraint MultiplayerConstraint => CardMultiplayerConstraint.None;
        protected virtual IEnumerable<DynamicVar> CanonicalVars => [];
        protected virtual IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips => [];
        protected virtual HashSet<CardTag> CanonicalTags => [];
        public virtual IEnumerable<CardKeyword> CanonicalKeywords => [];
        public DynamicVarSet DynamicVars
        {
            get
            {
                _vars ??= CanonicalVars.ToDictionary(v => v.Name);
                foreach (var value in _vars.Values) value.Owner = this;
                return new(_vars);
            }
        }
        protected virtual void OnUpgrade() { }
        protected void AddKeyword(CardKeyword keyword) => AddedKeywords.Add(keyword);
        public void UpgradeForCheck() { IsUpgraded = true; OnUpgrade(); }
        protected void RemoveKeyword(CardKeyword _) { }
        public void EnchantInternal(EnchantmentModel enchantment, decimal _) => Enchantment = enchantment;
    }
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars
{
    public class DynamicVar(string name, decimal value)
    {
        public string Name { get; } = name;
        public decimal BaseValue { get; set; } = value;
        public CardModel Owner { get; set; } = null!;
        public void UpgradeValueBy(decimal value) => BaseValue += value;
        public virtual void UpdateCardPreview(CardModel card, CardPreviewMode mode, Creature? target, bool hooks) { }
    }
    public sealed class DamageVar : DynamicVar
    {
        public DamageVar(decimal value, ValueProp props) : base("Damage", value) { }
    }
    public sealed class RepeatVar(int value) : DynamicVar("Repeat", value);
    public sealed class CalculationBaseVar(decimal value) : DynamicVar("CalculationBase", value);
    public sealed class CalculationExtraVar(decimal value) : DynamicVar("CalculationExtra", value);
    public sealed class PowerVar<T>(decimal value) : DynamicVar(typeof(T).Name, value);
    public sealed class CalculatedVar(string name) : DynamicVar(name, 0)
    {
        private Func<CardModel, Creature?, decimal> _multiplier = null!;
        public CalculatedVar WithMultiplier(Func<CardModel, Creature?, decimal> value) { _multiplier = value; return this; }
        public decimal Calculate(Creature? target) => Owner.DynamicVars["CalculationBase"].BaseValue
            + Owner.DynamicVars["CalculationExtra"].BaseValue * _multiplier(Owner, target);
    }
    public sealed class DynamicVarSet(Dictionary<string, DynamicVar> vars)
    {
        public DynamicVar this[string name] => vars[name];
        public DynamicVar Damage => this["Damage"];
    }
}
namespace MegaCrit.Sts2.Core.HoverTips
{
    public interface IHoverTip;
    public enum StaticHoverTip { Fatal }
    public static class HoverTipFactory
    {
        public static IHoverTip Static(StaticHoverTip _) => null!;
        public static IHoverTip FromPower<T>() => null!;
        public static IEnumerable<IHoverTip> FromEnchantment<T>() => [];
        public static IHoverTip FromCard<T>(bool upgraded) => null!;
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers { public sealed class WeakPower; public sealed class VulnerablePower; }
namespace MegaCrit.Sts2.Core.Models.Cards { public sealed class Justice : CardModel; }
namespace MegaCrit.Sts2.Core.Commands.Builders
{
    public sealed class AttackCommand
    {
        public static bool KillTarget { get; set; }
        public static int LastHitCount { get; set; }
        public IEnumerable<List<DamageResult>> Results => [new() { new() { WasTargetKilled = KillTarget } }];
        public AttackCommand FromCard(CardModel card, CardPlay play) => this;
        public AttackCommand WithHitCount(int count) { LastHitCount = count; return this; }
        public AttackCommand Targeting(Creature target) => this;
        public Task<AttackCommand> Execute(PlayerChoiceContext context) => Task.FromResult(this);
    }
}
namespace MegaCrit.Sts2.Core.Commands
{
    public static class DamageCmd
    {
        public static Builders.AttackCommand Attack(decimal amount) => new();
    }
    public static class CreatureCmd
    {
        public static List<(decimal Amount, PlayerChoiceContext Context)> DamageCalls { get; } = [];
        public static Task Damage(PlayerChoiceContext context, Creature target, decimal amount, ValueProp props, CardModel card, CardPlay play)
        { DamageCalls.Add((amount, context)); return Task.CompletedTask; }
    }
    public static class CardCmd
    {
        public static List<CardModel> Enchanted { get; } = [];
        public static void Enchant<T>(CardModel card, decimal amount) where T : EnchantmentModel, new()
        {
            var enchantment = new T();
            if (!enchantment.CanEnchant(card)) throw new InvalidOperationException("Invalid enchantment target");
            card.EnchantInternal(enchantment, amount);
            Enchanted.Add(card);
        }
        public static void Preview(CardModel card) { }
        public static void Upgrade(CardModel card) => card.UpgradeForCheck();
    }
    public static class CardPileCmd
    {
        public static Player? LastCreator;
        public static Task AddGeneratedCardsToCombat(IEnumerable<CardModel> cards, PileType pile, Player creator)
        {
            if (pile != PileType.Hand) throw new InvalidOperationException("Expected hand destination");
            foreach (var card in cards) card.Owner.Hand.Add(card);
            LastCreator = creator;
            return Task.CompletedTask;
        }
    }
}
namespace CeremonialBeast.CeremonialBeastCode
{
    public static class CustomTags { public static CardTag Ringing => CardTag.Ringing; }
    public static class PowerCmd
    {
        public static List<PlayerChoiceContext> Contexts { get; } = [];
        public static Task Apply<T>(PlayerChoiceContext context, Creature target, decimal amount, Creature applier, CardModel card)
        { Contexts.Add(context); return Task.CompletedTask; }
    }
}
namespace CeremonialBeast.CeremonialBeastCode.Powers
{
    public sealed class RingingPower { public static int GetRingingCount(Creature owner) => owner.RingingEntries; }
    public sealed class TipharethPower;
}
namespace CeremonialBeast.CeremonialBeastCode.Cards
{
    public abstract class CeremonialBeastCard : CardModel
    {
        protected CeremonialBeastCard(int cost, CardType type, CardRarity rarity, TargetType target) { }
        protected virtual Task OnPlayCard(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
        public Task PlayForCheck(PlayerChoiceContext context, Creature target) => OnPlayCard(context, new() { Target = target });
    }
}
