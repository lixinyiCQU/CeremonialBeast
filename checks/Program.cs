using CeremonialBeast.CeremonialBeastCode.Character;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

// Run: dotnet run --project checks/BeastAnimationChecks.csproj
// These checks exercise the real state machine; they do not render or validate
// native Spine timing, clip events, death particles, sound or game combat hooks.
var tests = new (string Name, Action Run)[]
{
    ("initial posture follows Ringing", () =>
    {
        Expect(new Fixture().State, "idle_loop");
        Expect(new Fixture(ringing: true).State, "stun_loop");
    }),
    ("Ringing actions return to stun_loop", () =>
    {
        foreach (var (trigger, clip) in Actions())
        {
            var f = new Fixture(ringing: true);
            f.Animator.SetTrigger(trigger);
            Expect(f.State, clip, "stun_loop");
            f.State.CompleteCurrent();
            Expect(f.State, "stun_loop");
        }
    }),
    ("ordinary actions return to idle_loop", () =>
    {
        foreach (var (trigger, clip) in Actions())
        {
            var f = new Fixture();
            f.Animator.SetTrigger(trigger);
            Expect(f.State, clip, "idle_loop");
            f.State.CompleteCurrent();
            Expect(f.State, "idle_loop");
        }
    }),
    ("Ringing removal replaces an action's queued posture", () =>
    {
        foreach (var (trigger, _) in Actions())
        {
            var f = new Fixture(ringing: true);
            f.Animator.SetTrigger(trigger);
            f.Creature.Ringing = false;
            f.Animator.SetTrigger("Unstun");
            Expect(f.State, "wake_up", "idle_loop");
            f.State.CompleteCurrent();
            Expect(f.State, "idle_loop");
        }
    }),
    ("entering Ringing replaces an action's queued posture", () =>
    {
        var f = new Fixture();
        f.Animator.SetTrigger("Attack");
        f.Creature.Ringing = true;
        f.Animator.SetTrigger("Stun");
        Expect(f.State, "stun", "stun_loop");
        f.State.CompleteCurrent();
        Expect(f.State, "stun_loop");
    }),
    ("stale posture triggers cannot change a living posture", () =>
    {
        var f = new Fixture();
        f.Animator.SetTrigger("Stun");
        Expect(f.State, "idle_loop");
        f.Creature.Ringing = true;
        f.Animator.SetTrigger("Idle");
        f.Animator.SetTrigger("Unstun");
        Expect(f.State, "stun_loop");
    }),
    ("death clears queued posture and blocks living triggers", () =>
    {
        foreach (var death in new[] { (Trigger: "Dead", Clip: "die"), (Trigger: "PlowDead", Clip: "plow_end_die") })
        {
            var f = new Fixture(ringing: true);
            f.Animator.SetTrigger("Attack");
            f.Creature.IsAlive = false;
            f.Animator.SetTrigger(death.Trigger);
            Expect(f.State, death.Clip);
            foreach (var trigger in new[] { "Hit", "Attack", "AntlerToss", "Cast", "Stun", "Unstun", "Plow", "PlowCharge", "PlowHit", "EndPlow", "Idle", "Revive" })
            {
                f.Animator.SetTrigger(trigger);
                Expect(f.State, death.Clip);
            }
            f.State.CompleteCurrent();
            Expect(f.State, death.Clip);
        }
    }),
    ("Idle and Revive restore the current living posture", () =>
    {
        foreach (bool ringing in new[] { false, true })
        {
            var f = new Fixture(ringing);
            f.Animator.SetTrigger("Plow");
            Expect(f.State, "plow");
            f.Animator.SetTrigger("Idle");
            Expect(f.State, ringing ? "stun_loop" : "idle_loop");
            f.Creature.IsAlive = false;
            f.Animator.SetTrigger("Dead");
            f.Creature.IsAlive = true;
            f.Animator.SetTrigger("Revive");
            Expect(f.State, "wake_up", ringing ? "stun_loop" : "idle_loop");
            f.State.CompleteCurrent();
            Expect(f.State, ringing ? "stun_loop" : "idle_loop");
        }
    }),
    ("antler gesture belongs to the requested attack only", () =>
    {
        var f = new Fixture();
        f.Animator.SetTrigger("Attack");
        if (f.AntlerTossRequests != 0) throw new Exception("Ordinary attack requested the antler gesture.");
        f.Animator.SetTrigger("AntlerToss");
        if (f.AntlerTossRequests != 1) throw new Exception("Antler gesture was not requested exactly once.");
        Expect(f.State, "attack", "idle_loop");
        f.Animator.SetTrigger("Hit");
        Expect(f.State, "hurt", "idle_loop");
        f.Creature.IsAlive = false;
        f.Animator.SetTrigger("Dead");
        f.Animator.SetTrigger("AntlerToss");
        if (f.AntlerTossRequests != 1) throw new Exception("Dead creature requested an antler gesture.");
        Expect(f.State, "die");
    }),
    ("low health is strictly below 25 percent", () =>
    {
        if (!BeastPose.IsLowHealth(24, 100) || BeastPose.IsLowHealth(25, 100)
            || BeastPose.IsLowHealth(26, 100) || BeastPose.IsLowHealth(0, 100)
            || BeastPose.IsLowHealth(1, 0)) throw new Exception("Low health threshold is incorrect.");
    }),
    ("breathing never overlays Ringing, hurt, attack, charge or death", () =>
    {
        if (!BeastPose.CanBreathe(true, false, "idle_loop", 20, 100)) throw new Exception("Low idle cannot breathe.");
        foreach (var (trigger, clip) in Actions().Append(("Plow", "plow")).Append(("Dead", "die")).Append(("Stun", "stun_loop")))
        {
            var f = new Fixture();
            f.Animator.SetTrigger(trigger);
            var before = f.State.Current;
            if (BeastPose.CanBreathe(true, false, clip, 20, 100)) throw new Exception($"Breathing overlaid {clip}.");
            if (before != f.State.Current) throw new Exception("Health threshold interrupted an action.");
        }
        if (BeastPose.CanBreathe(true, true, "idle_loop", 20, 100)
            || BeastPose.CanBreathe(false, false, "idle_loop", 20, 100)) throw new Exception("Breathing ignored posture priority.");
    }),
    ("antler curve lowers, lifts at the existing hit time, then restores", () =>
    {
        foreach (float delay in new[] { 0.15f, 0.4f, 1.0f })
        {
            if (BeastPose.AntlerToss(0f, delay) != BeastPose.Neutral
                || BeastPose.AntlerToss(delay * 0.7f, delay).HeadRotation <= 0f
                || BeastPose.AntlerToss(delay, delay).HeadRotation >= 0f
                || BeastPose.AntlerToss(delay + 0.5f, delay) != BeastPose.Neutral)
                throw new Exception($"Antler gesture failed for hit delay {delay}.");
        }
        if (BeastPose.Breathing(0.2f, 0f) != BeastPose.Neutral) throw new Exception("Breathing did not fade from neutral.");
    }),
    ("two creature instances keep independent states and queues", () =>
    {
        var first = new Fixture(ringing: true);
        var second = new Fixture();
        first.Animator.SetTrigger("Attack");
        second.Animator.SetTrigger("Cast");
        first.Creature.IsAlive = false;
        first.Animator.SetTrigger("Dead");
        Expect(first.State, "die");
        Expect(second.State, "shrill", "idle_loop");
        second.State.CompleteCurrent();
        Expect(second.State, "idle_loop");
        Expect(first.State, "die");
    })
};

int failed = 0;
foreach (var test in tests)
{
    try
    {
        test.Run();
        Console.WriteLine($"PASS {test.Name}");
    }
    catch (Exception error)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {test.Name}: {error.Message}");
    }
}
Console.WriteLine($"{tests.Length - failed}/{tests.Length} animation checks passed.");
if (failed == 0 && args.FirstOrDefault(argument => argument.StartsWith("--pose-samples=")) is { } sampleArgument)
{
    var samples = new List<string> { "pose,time,head,shoulders,chest_y,chest_scale_y" };
    for (int frame = 0; frame <= 120; frame++)
    {
        float time = frame / 60f;
        foreach (string name in new[] { "antler", "breathing" })
        {
            BeastPose pose = name == "antler" ? BeastPose.AntlerToss(time, 0.4f) : BeastPose.Breathing(time);
            samples.Add(FormattableString.Invariant($"{name},{time},{pose.HeadRotation},{pose.ShoulderRotation},{pose.ChestY},{pose.ChestScaleY}"));
        }
    }
    File.WriteAllLines(sampleArgument["--pose-samples=".Length..], samples);
}
return failed == 0 ? 0 : 1;

static (string Trigger, string Clip)[] Actions() =>
    [("Hit", "hurt"), ("Attack", "attack"), ("AntlerToss", "attack"), ("Cast", "shrill"), ("PlowHit", "hurt"), ("EndPlow", "plow_end")];

static void Expect(MegaAnimationState state, string current, params string[] queued)
{
    bool loop = current is "idle_loop" or "stun_loop";
    if (state.Current?.Animation != current || state.Current.Loop != loop || !state.QueuedAnimations.SequenceEqual(queued))
        throw new InvalidOperationException($"Expected {current} -> [{string.Join(", ", queued)}], got {state.Current?.Animation} -> [{string.Join(", ", state.QueuedAnimations)}].");
}

sealed class Fixture
{
    public Creature Creature { get; }
    public CreatureAnimator Animator { get; }
    public MegaAnimationState State { get; }
    public int AntlerTossRequests { get; private set; }

    public Fixture(bool ringing = false)
    {
        Creature = new Creature { Ringing = ringing };
        var sprite = new MegaSprite();
        State = sprite.GetAnimationState();
        Animator = BeastAnimator.Create(sprite, Creature, () => AntlerTossRequests++);
    }
}
