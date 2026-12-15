using System.Reflection;
using CeremonialBeast.CeremonialBeastCode.Patches;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using Creature = MegaCrit.Sts2.Core.Entities.Creatures.Creature;
using BeastPowerCmd = CeremonialBeast.CeremonialBeastCode.PowerCmd;
using NativePowerCmd = MegaCrit.Sts2.Core.Commands.PowerCmd;
using BeastCharacter = CeremonialBeast.CeremonialBeastCode.Character.CeremonialBeast;

// Link the production Prefix, with only Harmony/Godot/model boundaries simulated.
var prefix = typeof(SurroundedPowerNodePatch).GetMethod("Prefix", BindingFlags.NonPublic | BindingFlags.Static)!;
var owner = new SurroundedPower { Owner = new() { Player = new() { Character = new BeastCharacter() } } };
var body = new Node2D { Scale = new(-0.45f, 0.45f), IsBeastBody = true };
owner.Facing = SurroundedPower.Direction.Right;
Expect(!Run(owner, body) && body.Scale.X == -0.45f, "Right-facing beast remains mirrored");
owner.Facing = SurroundedPower.Direction.Left;
Expect(!Run(owner, body) && body.Scale.X == 0.45f, "Left-facing beast flips once");
Expect(!Run(owner, body) && body.Scale.X == 0.45f, "Repeated direction is idempotent");

foreach (float scale in new[] { -1f, 1f })
{
    var pet = new Node2D { Scale = new(scale, 1f) };
    Expect(Run(owner, pet) && pet.Scale.X == scale, "Pet delegates to the original method without mutation");
}
Expect(Run(owner, null), "Missing body delegates to the original null-safe method");
owner.Owner.Player!.Character = new object();
Expect(Run(owner, body) && body.Scale.X == 0.45f, "Other character delegates without mutation");
var patchTargets = typeof(SurroundedPowerNodePatch).Assembly.GetTypes()
    .SelectMany(type => type.GetCustomAttributes<HarmonyPatch>()).SelectMany(patch => patch.ArgumentTypes);
Expect(patchTargets.SequenceEqual(new[] { typeof(Node2D) }), "Form holders have no Control override");
Console.WriteLine("8/8 patch checks passed.");

var context = new PlayerChoiceContext();
var target = new Creature();
var applier = new Creature();
var card = new CardModel();
var power = new PowerModel();
await BeastPowerCmd.Apply<PowerModel>(context, target, 2m, applier, card, silent: true);
ExpectForwarded(context, target, 2m, applier, card);
Expect(NativePowerCmd.LastSilent, "Single-target application retains the silent flag");
Creature[] targets = [target];
await BeastPowerCmd.Apply<PowerModel>(context, targets, 3m, applier, card, silent: true);
Expect(ReferenceEquals(NativePowerCmd.LastContext, context) && ReferenceEquals(NativePowerCmd.LastTargets, targets)
    && NativePowerCmd.LastAmount == 3m && NativePowerCmd.LastSilent, "Multi-target application retains the context and arguments");
await BeastPowerCmd.Apply(context, power, target, 4m, applier, card, silent: true);
ExpectForwarded(context, target, 4m, applier, card);
Expect(ReferenceEquals(NativePowerCmd.LastPower, power) && NativePowerCmd.LastSilent, "Non-generic application retains the instance and silent flag");
await BeastPowerCmd.Apply<PowerModel>(target, 5m, applier, card);
Expect(NativePowerCmd.LastContext is ThrowingPlayerChoiceContext && NativePowerCmd.LastAmount == 5m,
    "No-context callbacks retain their original explicit throwing behavior");
Console.WriteLine("4/4 power context forwarding checks passed.");
return 0;

static void ExpectForwarded(PlayerChoiceContext expected, Creature target, decimal amount, Creature applier, CardModel source) =>
    Expect(ReferenceEquals(NativePowerCmd.LastContext, expected) && ReferenceEquals(NativePowerCmd.LastTarget, target)
        && NativePowerCmd.LastAmount == amount && ReferenceEquals(NativePowerCmd.LastApplier, applier)
        && ReferenceEquals(NativePowerCmd.LastSource, source), "Power application must forward its actual player choice context and payload");

bool Run(SurroundedPower power, Node2D? target)
{
    object?[] arguments = [power, target, null];
    bool useOriginal = (bool)prefix.Invoke(null, arguments)!;
    if (!useOriginal)
        Expect(arguments[2] is Task { IsCompletedSuccessfully: true }, "Handled direction returns a completed task");
    return useOriginal;
}

static void Expect(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

namespace Godot
{
    public readonly record struct Vector2(float X, float Y)
    {
        public static Vector2 operator *(Vector2 a, Vector2 b) => new(a.X * b.X, a.Y * b.Y);
    }
    public sealed class Node2D
    {
        public Vector2 Scale { get; set; }
        public bool IsBeastBody { get; set; }
        public bool HasMeta(string name) => name == "ceremonial_beast_player" && IsBeastBody;
    }
}
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch(Type target, string method, Type[] argumentTypes) : Attribute
    {
        public Type Target { get; } = target;
        public string Method { get; } = method;
        public Type[] ArgumentTypes { get; } = argumentTypes;
    }
}
namespace MegaCrit.Sts2.Core.Models.Powers
{
    public sealed class SurroundedPower
    {
        public enum Direction { Right, Left }
        public Direction Facing { get; set; }
        public MegaCrit.Sts2.Core.Entities.Creatures.Creature Owner { get; set; } = new();
    }
    public sealed class Player { public object? Character { get; set; } }
}
namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature { public MegaCrit.Sts2.Core.Models.Powers.Player? Player { get; set; } }
}
namespace MegaCrit.Sts2.Core.Entities.Powers { public enum PowerType { Buff } }
namespace MegaCrit.Sts2.Core.Models
{
    public class PowerModel;
    public sealed class CardModel;
}
namespace MegaCrit.Sts2.Core.GameActions.Multiplayer
{
    public class PlayerChoiceContext;
    public sealed class ThrowingPlayerChoiceContext : PlayerChoiceContext;
}
namespace MegaCrit.Sts2.Core.Commands
{
    public static class PowerCmd
    {
        public static PlayerChoiceContext? LastContext;
        public static Creature? LastTarget, LastApplier;
        public static IEnumerable<Creature>? LastTargets;
        public static PowerModel? LastPower;
        public static CardModel? LastSource;
        public static decimal LastAmount;
        public static bool LastSilent;
        private static void Record(PlayerChoiceContext context, Creature? target, decimal amount, Creature? applier, CardModel? source, bool silent)
        {
            LastContext = context; LastTarget = target; LastAmount = amount;
            LastApplier = applier; LastSource = source; LastSilent = silent;
        }
        public static Task<T?> Apply<T>(PlayerChoiceContext context, Creature target, decimal amount, Creature? applier, CardModel? source, bool silent) where T : PowerModel
        {
            Record(context, target, amount, applier, source, silent);
            return Task.FromResult<T?>(null);
        }
        public static Task<IReadOnlyList<T>> Apply<T>(PlayerChoiceContext context, IEnumerable<Creature> targets, decimal amount, Creature? applier, CardModel? source, bool silent) where T : PowerModel
        {
            Record(context, null, amount, applier, source, silent);
            LastTargets = targets;
            return Task.FromResult<IReadOnlyList<T>>(Array.Empty<T>());
        }
        public static Task Apply(PlayerChoiceContext context, PowerModel power, Creature target, decimal amount, Creature? applier, CardModel? source, bool silent)
        {
            Record(context, target, amount, applier, source, silent);
            LastPower = power;
            return Task.CompletedTask;
        }
        public static Task Decrement(PowerModel power) => Task.CompletedTask;
        public static Task Remove<T>(Creature creature) where T : PowerModel => Task.CompletedTask;
        public static Task Remove(PowerModel? power) => Task.CompletedTask;
    }
}
namespace CeremonialBeast.CeremonialBeastCode.Character
{
    public sealed class CeremonialBeast;
}
