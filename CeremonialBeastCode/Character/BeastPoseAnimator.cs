using System.Collections.Generic;
using Godot;
using CeremonialBeast.CeremonialBeastCode.Powers;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace CeremonialBeast.CeremonialBeastCode.Character;

public sealed partial class BeastPoseAnimator : Node
{
    private MegaSprite _sprite = null!;
    private MegaAnimationState _animationState = null!;
    private Creature _creature = null!;
    private float _hitDelay;
    private bool _antlerPending;
    private bool _antlerActive;
    private float _breathWeight;
    private PoseBone? _head;
    private PoseBone? _shoulders;
    private PoseBone? _chest;
    private Callable _restore;
    private Callable _apply;
    private Callable _started;
    private Callable _interrupted;

    internal static BeastPoseAnimator Attach(Node2D body, MegaSprite sprite, Creature creature, float hitDelay)
    {
        if (body.GetNodeOrNull<BeastPoseAnimator>("BeastPoseAnimator") is { } existing)
            return existing;
        BeastPoseAnimator node = new()
        {
            Name = "BeastPoseAnimator", _sprite = sprite, _creature = creature, _hitDelay = hitDelay
        };
        body.AddChild(node);
        return node;
    }

    public override void _Ready()
    {
        _animationState = _sprite.GetAnimationState();
        // These bindings add the bone getters absent from the game's MegaBone wrapper.
        PoseSprite source = new(_sprite.BoundObject);
        using PoseSkeleton? skeleton = source.GetPoseSkeleton();
        _head = skeleton?.FindPoseBone("head");
        _shoulders = skeleton?.FindPoseBone("shoulders");
        _chest = skeleton?.FindPoseBone("body_front");
        _restore = Callable.From<GodotObject>(_ => RestorePose());
        _apply = Callable.From<GodotObject>(_ => ApplyPose());
        _started = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, _) =>
        {
            _antlerActive = _antlerPending && _animationState.GetCurrentAnimationName() == "attack";
            _antlerPending = false;
        });
        _interrupted = Callable.From<GodotObject, GodotObject, GodotObject>((_, _, _) => _antlerActive = false);
        _sprite.ConnectBeforeAnimationStateApply(_restore);
        _sprite.ConnectBeforeWorldTransformsChange(_apply);
        _sprite.ConnectAnimationStarted(_started);
        _sprite.ConnectAnimationInterrupted(_interrupted);
    }

    internal void PrepareAntlerToss() => _antlerPending = true;

    private void ApplyPose()
    {
        using MegaTrackEntry? track = _animationState.GetCurrent(0);
        string? clip = track?.GetAnimationName();
        if (!_creature.IsAlive || track == null)
        {
            _antlerActive = false;
            _breathWeight = 0f;
            return;
        }

        BeastPose pose;
        if (_antlerActive && clip == "attack")
        {
            _breathWeight = 0f;
            pose = BeastPose.AntlerToss(track.GetTrackTime(), _hitDelay);
        }
        else if (clip == "idle_loop" && !_creature.HasPower<RingingPower>())
        {
            bool lowHealth = BeastPose.CanBreathe(_creature.IsAlive, false, clip, _creature.CurrentHp, _creature.MaxHp);
            _breathWeight = Mathf.MoveToward(_breathWeight, lowHealth ? 1f : 0f, (float)GetProcessDeltaTime() * 5f);
            if (_breathWeight <= 0f)
                return;
            pose = BeastPose.Breathing(track.GetTrackTime(), _breathWeight);
        }
        else
        {
            _breathWeight = 0f;
            return;
        }
        _head?.Apply(pose.HeadRotation, 0f, 1f);
        _shoulders?.Apply(pose.ShoulderRotation, 0f, 1f);
        _chest?.Apply(0f, pose.ChestY, pose.ChestScaleY);
    }

    private void RestorePose()
    {
        _head?.Restore();
        _shoulders?.Restore();
        _chest?.Restore();
    }

    public override void _ExitTree()
    {
        if (GodotObject.IsInstanceValid(_sprite.BoundObject))
        {
            RestorePose();
            // The game's node pool can clear these connections before _ExitTree.
            DisconnectIfConnected("before_animation_state_apply", _restore);
            DisconnectIfConnected("before_world_transforms_change", _apply);
            DisconnectIfConnected("animation_started", _started);
            DisconnectIfConnected("animation_interrupted", _interrupted);
        }
        Release(_head);
        Release(_shoulders);
        Release(_chest);
        _animationState?.Dispose();
    }

    private void DisconnectIfConnected(StringName signal, Callable callback)
    {
        if (_sprite.BoundObject.IsConnected(signal, callback))
            _sprite.BoundObject.Disconnect(signal, callback);
    }

    private static void Release(PoseBone? bone)
    {
        if (bone != null && GodotObject.IsInstanceValid(bone.BoundObject))
            bone.Dispose();
    }

    private sealed class PoseSprite(Variant native) : MegaSprite(native)
    {
        internal PoseSkeleton? GetPoseSkeleton()
        {
            using Variant value = Call("get_skeleton");
            return value.AsGodotObject() == null ? null : new PoseSkeleton(value);
        }
    }

    private sealed class PoseSkeleton(Variant native) : MegaSkeleton(native)
    {
        internal PoseBone? FindPoseBone(string name)
        {
            using Variant value = Call("find_bone", name);
            return value.AsGodotObject() == null ? null : new PoseBone(value);
        }
    }

    private sealed class PoseBone(Variant native) : MegaSpineBinding(native)
    {
        protected override string SpineClassName => "SpineBone";
        protected override IEnumerable<string> SpineMethods =>
            ["get_rotation", "get_y", "get_scale_y", "set_rotation", "set_y", "set_scale_y"];
        private bool _applied;
        private float _rotation;
        private float _y;
        private float _scaleY;

        internal void Apply(float rotation, float y, float scaleY)
        {
            _rotation = Call("get_rotation").AsSingle();
            _y = Call("get_y").AsSingle();
            _scaleY = Call("get_scale_y").AsSingle();
            Call("set_rotation", _rotation + rotation);
            Call("set_y", _y + y);
            Call("set_scale_y", _scaleY * scaleY);
            _applied = true;
        }

        internal void Restore()
        {
            if (!_applied || !GodotObject.IsInstanceValid(BoundObject))
                return;
            Call("set_rotation", _rotation);
            Call("set_y", _y);
            Call("set_scale_y", _scaleY);
            _applied = false;
        }
    }
}
