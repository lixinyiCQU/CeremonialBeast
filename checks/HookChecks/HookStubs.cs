using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;

namespace BaseLib.Utils
{
    public sealed class SpireField<TKey, TValue>(Func<TValue> factory) where TKey : class
    {
        private sealed class Box { public TValue Value = default!; }
        private readonly ConditionalWeakTable<TKey, Box> _values = new();
        public TValue Get(TKey key) => _values.GetValue(key, _ => new Box { Value = factory() }).Value;
        public void Set(TKey key, TValue value) => _values.GetValue(key, _ => new Box()).Value = value;
    }
}
namespace BaseLib.Abstracts { public class CustomPowerModel : PowerModel; }
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch(Type type, string name, Type[] arguments) : Attribute
    {
        public Type TargetType { get; } = type;
        public string MethodName { get; } = name;
        public Type[] ArgumentTypes { get; } = arguments;
    }
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyPrefix : Attribute;
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyPostfix : Attribute;
    [AttributeUsage(AttributeTargets.Method)] public sealed class HarmonyFinalizer : Attribute;
}
namespace MegaCrit.Sts2.Core.Combat
{
    public enum CombatSide { Player, Enemy }
    public interface ICombatState { List<Player> Players { get; } List<Creature> HittableEnemies { get; } }
    public sealed class CombatState : ICombatState
    {
        public List<Player> Players { get; } = [];
        public List<Creature> HittableEnemies { get; } = [];
    }
}
namespace MegaCrit.Sts2.Core.Entities.Cards
{
    public enum CardType { Attack, Skill, Power }
    public enum AutoPlayType { None }
    public enum CardTag { Ringing }
    public sealed class CardPlay { public CardModel Card { get; set; } = null!; }
}
namespace MegaCrit.Sts2.Core.Entities.Powers
{
    public enum PowerType { Buff, Debuff }
    public enum PowerStackType { None, Counter, Single }
    public enum PowerInstanceType { None, Instanced }
}
namespace MegaCrit.Sts2.Core.Entities.Relics { public enum RelicRarity { Common } }
namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature
    {
        private int _currentHp = 100;
        public int CurrentHp
        {
            get => _currentHp;
            set { int before = _currentHp; _currentHp = value; if (before != value) CurrentHpChanged?.Invoke(before, value); }
        }
        public event Action<int, int>? CurrentHpChanged;
        public int HpListenerCount => CurrentHpChanged?.GetInvocationList().Length ?? 0;
        public int MaxHp { get; set; } = 100;
        public bool IsAlive => CurrentHp > 0;
        public int CurrentHpSetCalls { get; set; }
        public decimal Block { get; set; }
        public CombatSide Side { get; set; }
        public ICombatState? CombatState { get; set; }
        public Player? Player { get; set; }
        public Dictionary<Type, decimal> Stats { get; } = [];
        public HashSet<Type> Powers { get; } = [];
        public Dictionary<Type, PowerModel> PowerInstances { get; } = [];
        public T? GetPower<T>() where T : PowerModel => PowerInstances.GetValueOrDefault(typeof(T)) as T;
        public bool HasPower<T>() => Powers.Contains(typeof(T));
        public decimal GetPowerAmount<T>() => Stats.GetValueOrDefault(typeof(T));
    }
    public sealed class DamageResult { public int UnblockedDamage { get; init; } }
}
namespace MegaCrit.Sts2.Core.Entities.Players
{
    public sealed class Player
    {
        public Creature Creature { get; } = new();
        public List<RelicModel> Relics { get; } = [];
    }
}
namespace MegaCrit.Sts2.Core.GameActions.Multiplayer
{
    public class PlayerChoiceContext;
    public sealed class ThrowingPlayerChoiceContext : PlayerChoiceContext;
}
namespace MegaCrit.Sts2.Core.Entities.Multiplayer { }
namespace MegaCrit.Sts2.Core.ValueProps { public enum ValueProp { Move, Unpowered } }
namespace MegaCrit.Sts2.Core.ValueProps
{
    public static class ValuePropExtensions { public static bool IsPoweredAttack(this ValueProp props) => props == ValueProp.Move; }
}
namespace MegaCrit.Sts2.Core.Rooms { public sealed class CombatRoom; }
namespace MegaCrit.Sts2.Core.Audio { }
namespace MegaCrit.Sts2.Core.HoverTips
{
    public interface IHoverTip;
    public enum StaticHoverTip { Block }
    public static class HoverTipFactory { public static IHoverTip Static(StaticHoverTip _) => null!; }
}
namespace MegaCrit.Sts2.Core.Localization.DynamicVars
{
    public class DynamicVar;
    public sealed class BlockVar(decimal value, ValueProp props) : DynamicVar
    {
        public decimal Value { get; } = value;
        public ValueProp Props { get; } = props;
    }
    public sealed class DynamicVarSet { public BlockVar Block { get; } = new(8, ValueProp.Unpowered); }
}
namespace MegaCrit.Sts2.Core.Models
{
    public class CardModel
    {
        public Player Owner { get; set; } = null!;
        public CardType Type { get; set; }
        public HashSet<CardTag> Tags { get; } = [];
    }
    public class PowerModel
    {
        public Creature Owner { get; set; } = null!;
        public ICombatState CombatState => Owner.CombatState!;
        public decimal Amount { get; set; }
        public bool Removed { get; set; }
        public virtual PowerType Type => PowerType.Buff;
        public virtual PowerStackType StackType => PowerStackType.None;
        public virtual PowerInstanceType InstanceType => PowerInstanceType.None;
        public virtual string? CustomPackedIconPath => null;
        public virtual string? CustomBigIconPath => null;
        public virtual bool ShouldPlay(CardModel card, AutoPlayType autoPlay) => true;
        public virtual decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay) => 1;
        public virtual Task AfterApplied(Creature? applier, CardModel? source) => Task.CompletedTask;
        public virtual Task AfterRemoved(Creature oldOwner) => Task.CompletedTask;
        public virtual Task AfterCombatEnd(CombatRoom room) => Task.CompletedTask;
        public virtual Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player) => Task.CompletedTask;
        public virtual Task BeforeSideTurnStart(PlayerChoiceContext context, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combat) => Task.CompletedTask;
        public virtual Task AfterPowerAmountChanged(PlayerChoiceContext context, PowerModel power, decimal amount, Creature? applier, CardModel? source) => Task.CompletedTask;
        public virtual Task AfterDamageReceived(PlayerChoiceContext context, Creature target, DamageResult result, ValueProp props, Creature? dealer, CardModel? card) => Task.CompletedTask;
        public virtual Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants) => Task.CompletedTask;
        public virtual Task AfterDamageGiven(PlayerChoiceContext context, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? card) => Task.CompletedTask;
        public virtual Task AfterCardPlayed(PlayerChoiceContext context, CardPlay play) => Task.CompletedTask;
        protected void Flash() { }
    }
    public class RelicModel
    {
        public Player Owner { get; set; } = null!;
        public virtual MegaCrit.Sts2.Core.Entities.Relics.RelicRarity Rarity => default;
        protected virtual IEnumerable<MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar> CanonicalVars => [];
        protected virtual IEnumerable<MegaCrit.Sts2.Core.HoverTips.IHoverTip> ExtraHoverTips => [];
        public MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVarSet DynamicVars { get; } = new();
        public virtual Task BeforeCombatStart() => Task.CompletedTask;
        public void Flash() { }
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers
{
    public sealed class StrengthPower : PowerModel;
    public sealed class DexterityPower : PowerModel;
}
namespace CeremonialBeast.CeremonialBeastCode.Character
{
    public static class CeremonialBeast { public const string StunSfx = "stun"; }
}
namespace CeremonialBeast.CeremonialBeastCode.Cards { public class CeremonialBeastCard : CardModel; }
namespace CeremonialBeast.CeremonialBeastCode.Powers
{
    public class CeremonialBeastPower : BaseLib.Abstracts.CustomPowerModel;
    public sealed class SacrilegiousCeremonyPower : PowerModel;
    public sealed class AdaptiveBodyPower : PowerModel;
}
namespace CeremonialBeast.CeremonialBeastCode.Relics
{
    public class CeremonialBeastRelic : RelicModel;
    public sealed class PaleAntlers : RelicModel;
}
namespace CeremonialBeast.CeremonialBeastCode
{
    public static class CustomTags { public const CardTag Ringing = CardTag.Ringing; }
    public static class PowerCmd
    {
        public static Task<T?> Apply<T>(PlayerChoiceContext context, Creature target, decimal amount, Creature? applier, CardModel? card) where T : PowerModel
        {
            MegaCrit.Sts2.Core.Commands.CommandLog.LastPowerContext = context;
            target.Stats[typeof(T)] = target.Stats.GetValueOrDefault(typeof(T)) + amount;
            return Task.FromResult<T?>(null);
        }
        public static Task Remove(PowerModel power) { power.Removed = true; return Task.CompletedTask; }
    }
}
namespace MegaCrit.Sts2.Core.Commands
{
    public static class CommandLog { public static PlayerChoiceContext? LastPowerContext; }
    public static class Cmd { public static Task Wait(float _) => Task.CompletedTask; }
    public static class SfxCmd { public static void Play(string _) { } }
    public static class CreatureCmd
    {
        public static List<(Creature Target, decimal Amount)> HealLog { get; } = [];
        public static Func<Creature, decimal, decimal>? HealModifierForCheck;
        public static Func<Creature, Task>? AfterHealForCheck;
        public static Task GainBlock(Creature target, MegaCrit.Sts2.Core.Localization.DynamicVars.BlockVar amount, CardPlay? play)
        { target.Block += amount.Value; return Task.CompletedTask; }
        public static Task TriggerAnim(Creature target, string trigger, float delay) => Task.CompletedTask;
        public static Task Damage(PlayerChoiceContext context, IEnumerable<Creature> targets, decimal damage, ValueProp props, Creature dealer, CardModel? source, object? animation) => Task.CompletedTask;
        public static Task<decimal> SetMaxHp(Creature target, decimal amount)
        { int old = target.MaxHp; target.MaxHp = (int)amount; target.CurrentHp = Math.Min(target.CurrentHp, target.MaxHp); return Task.FromResult<decimal>(target.MaxHp - old); }
        public static Task SetCurrentHp(Creature target, decimal amount)
        { target.CurrentHpSetCalls++; if (amount <= 0) throw new InvalidOperationException("Setting zero HP re-enters Kill"); target.CurrentHp = (int)amount; return Task.CompletedTask; }
        public static Task Heal(Creature target, decimal amount, bool anim = true)
        {
            CeremonialBeast.CeremonialBeastCode.Powers.TipharethPower.HealingPatch.Prefix(target, out var state);
            try
            {
                Task result = HealCore(target, amount);
                CeremonialBeast.CeremonialBeastCode.Powers.TipharethPower.HealingPatch.Postfix(target, state, ref result);
                return result;
            }
            finally
            {
                CeremonialBeast.CeremonialBeastCode.Powers.TipharethPower.HealingPatch.Finalizer(target, state);
            }
        }
        private static async Task HealCore(Creature target, decimal amount)
        {
            HealLog.Add((target, amount));
            if (HealLog.Count > 100) throw new InvalidOperationException("Healing chain did not terminate");
            decimal adjusted = HealModifierForCheck?.Invoke(target, amount) ?? amount;
            target.CurrentHp = (int)Math.Min(target.MaxHp, target.CurrentHp + adjusted);
            if (AfterHealForCheck != null) await AfterHealForCheck(target);
        }
    }
}
