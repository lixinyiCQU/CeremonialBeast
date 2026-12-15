// Only the native Spine/Godot boundary is simulated. AnimState, CreatureAnimator
// and BeastAnimator are linked unchanged from the game reference and production.
namespace Godot
{
    public class GodotObject;
    public class Node : GodotObject
    {
        public string Name { get; set; } = "AnimationCheck";
    }

    public sealed class Callable
    {
        internal Action<GodotObject, GodotObject, GodotObject> Callback { get; private init; }

        public static Callable From<T1, T2, T3>(Action<T1, T2, T3> callback) => new()
        {
            Callback = (a, b, c) => callback((T1)(object)a, (T2)(object)b, (T3)(object)c)
        };
    }
}

namespace MegaCrit.Sts2.Core.Entities.Creatures
{
    public sealed class Creature
    {
        public bool IsAlive { get; set; } = true;
        public bool Ringing { get; set; }
        public bool HasPower<T>() => Ringing;
    }
}

namespace CeremonialBeast.CeremonialBeastCode.Powers
{
    public sealed class RingingPower;
}

namespace MegaCrit.Sts2.Core.Logging
{
    public static class Log
    {
        public static void Warn(string message) => throw new InvalidOperationException(message);
    }
}

namespace MegaCrit.Sts2.Core.Random
{
    public static class Rng
    {
        public static RandomSource Chaotic { get; } = new();
    }

    public sealed class RandomSource
    {
        public float NextFloat(float max) => max / 2;
        public float NextFloat(float min, float max) => (min + max) / 2;
    }
}

namespace MegaCrit.Sts2.Core.Bindings.MegaSpine
{
    public sealed class MegaSkeleton;

    public sealed class MegaTrackEntry(string animation, bool loop) : IDisposable
    {
        public string Animation { get; } = animation;
        public bool Loop { get; } = loop;
        public void SetTimeScale(float value) { }
        public void SetTrackTime(float value) { }
        public float GetAnimationEnd() => 1;
        public void Dispose() { }
    }

    public sealed class MegaSprite
    {
        private static readonly HashSet<string> Clips =
        ["idle_loop", "shrill", "attack", "hurt", "die", "plow_end_die", "stun", "stun_loop", "wake_up", "plow", "plow_end"];
        private readonly MegaAnimationState _state;
        private Godot.Callable _started;
        private Godot.Callable _completed;
        private Godot.Callable _interrupted;

        public MegaSprite() => _state = new MegaAnimationState(this);
        public object BoundObject { get; } = new Godot.Node();
        public bool HasAnimation(string animation) => Clips.Contains(animation);
        public MegaAnimationState GetAnimationState() => _state;
        public MegaSkeleton GetSkeleton() => new();
        public void ConnectAnimationStarted(Godot.Callable callback) => _started = callback;
        public void ConnectAnimationCompleted(Godot.Callable callback) => _completed = callback;
        public void ConnectAnimationInterrupted(Godot.Callable callback) => _interrupted = callback;

        internal void Started() => Emit(_started);
        internal void Completed() => Emit(_completed);
        internal void Interrupted() => Emit(_interrupted);
        private static void Emit(Godot.Callable signal)
        {
            var value = new Godot.GodotObject();
            signal?.Callback(value, value, value);
        }
    }

    public sealed class MegaAnimationState(MegaSprite sprite)
    {
        private readonly Queue<MegaTrackEntry> _queue = new();
        public MegaTrackEntry Current { get; private set; }
        public string[] QueuedAnimations => _queue.Select(track => track.Animation).ToArray();
        public MegaTrackEntry GetCurrent(int track) => Current;
        public void Update(float delta) { }
        public void Apply(MegaSkeleton skeleton) { }

        public void SetAnimation(string animation, bool loop)
        {
            if (Current != null)
                sprite.Interrupted();
            _queue.Clear();
            Current = new MegaTrackEntry(animation, loop);
            sprite.Started();
        }

        public MegaTrackEntry AddAnimationTracked(string animation, float delay, bool loop)
        {
            var track = new MegaTrackEntry(animation, loop);
            _queue.Enqueue(track);
            return track;
        }

        public void AddAnimation(string animation, float delay, bool loop) =>
            AddAnimationTracked(animation, delay, loop);

        public void CompleteCurrent()
        {
            sprite.Completed();
            if (_queue.TryDequeue(out var next))
            {
                Current = next;
                sprite.Started();
            }
        }
    }
}
