using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using MegaCrit.Sts2.Core.Random;

namespace CeremonialBeast.CeremonialBeastCode.Character;

public sealed partial class BeastChargeVfx : Node2D
{
    private Creature _creature = null!;
    private Node2D _body = null!;
    private MegaSprite _sprite = null!;
    private MegaAnimationState _animation = null!;
    private ShaderMaterial _material = null!;

    public static BeastChargeVfx? Create(NCreature owner)
    {
        if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree() || !owner.SpineAnimation.IsValid)
            return null;
        var scene = GD.Load<PackedScene>("res://CeremonialBeast/scenes/vfx/charge_shield.tscn");
        if (scene == null || !scene.CanInstantiate())
        {
            MainFile.Logger.Warn("Charge shield scene is unavailable; continuing without the decorative shield.");
            return null;
        }
        Node instance = scene.Instantiate();
        if (instance is not Node2D surface
            || surface.GetNodeOrNull<Polygon2D>("Surface")?.Material is not ShaderMaterial { Shader: not null } material)
        {
            instance.Free();
            MainFile.Logger.Warn("Charge shield scene has no valid Surface shader; continuing without the shield.");
            return null;
        }
        BeastChargeVfx shield = new()
        {
            Name = "ChargeShieldVfx",
            _creature = owner.Entity,
            _body = owner.Body,
            _sprite = new MegaSprite(owner.Body),
            Modulate = new Color(1f, 1f, 1f, 0f),
            ZIndex = 5
        };
        shield._material = material;
        shield._animation = shield._sprite.GetAnimationState();
        shield.AddChild(surface);
        owner.Body.AddChild(shield);
        shield.UpdatePosition();
        shield.CreateTween().TweenProperty(shield, "modulate:a", 1f, 0.12);
        return shield;
    }

    public override void _Process(double delta)
    {
        if (!_creature.IsAlive || !GodotObject.IsInstanceValid(_body)
            || _animation.GetCurrentAnimationName() is not ("plow" or "plow_end"))
        {
            QueueFree();
            return;
        }
        UpdatePosition();
    }

    private void UpdatePosition()
    {
        // Plow moves the skeleton internally. Follow its torso, not the sprite origin
        // or the plow_target IK control; the body's mirror also flips the shield.
        Transform2D? torso = _sprite.GetGlobalBoneTransform("body_front");
        if (torso.HasValue)
            Position = _body.ToLocal(torso.Value.Origin);
    }

    public void FlashImpact()
    {
        _material.SetShaderParameter("impact", 1f);
        CreateTween().TweenProperty(_material, "shader_parameter/impact", 0f, 0.22);
    }

    public void FadeOut()
    {
        if (!GodotObject.IsInstanceValid(this) || IsQueuedForDeletion())
            return;
        Tween fade = CreateTween();
        fade.TweenProperty(this, "modulate:a", 0f, 0.18);
        fade.TweenCallback(Callable.From(QueueFree));
    }

    public static async Task PlayImpact(Creature owner, IEnumerable<Creature> targets)
    {
        var room = NCombatRoom.Instance;
        bool facingRight = (owner.GetCreatureNode()?.Body.Scale.X ?? -1f) < 0f;
        if (room != null)
        {
            var lines = NHorizontalLinesVfx.Create(new Color("BFFFC880"), 1.2, facingRight);
            room.CombatVfxContainer.AddChildSafely(lines);
            // The official lines only fade themselves; release this action's node too.
            if (lines != null)
            {
                Tween cleanup = lines.CreateTween();
                cleanup.TweenInterval(1.2);
                cleanup.TweenCallback(Callable.From(lines.QueueFree));
            }
        }
        await Cmd.Wait(0.5f);
        if (!owner.IsAlive || !GodotObject.IsInstanceValid(room) || room != NCombatRoom.Instance)
            return;
        var ownerNode = room.GetCreatureNode(owner);
        if (!GodotObject.IsInstanceValid(ownerNode) || !ownerNode.IsInsideTree())
            return;
        ownerNode.Body.GetNodeOrNull<BeastChargeVfx>("ChargeShieldVfx")?.FlashImpact();
        room.RadialBlur(facingRight ? VfxPosition.Right : VfxPosition.Left);
        var visibleTargets = targets.Where(target => target.IsAlive).Select(room.GetCreatureNode)
            .OfType<NCreature>().Where(node => GodotObject.IsInstanceValid(node) && node.IsInsideTree()).ToList();
        VfxCmd.PlayOnCreatureCenters(visibleTargets.Select(node => node.Entity), "vfx/vfx_attack_blunt");
        if (visibleTargets.FirstOrDefault() is { } first)
            room.CombatVfxContainer.AddChildSafely(NLineBurstVfx.Create(first.VfxSpawnPosition));
        NGame.Instance?.ScreenShake(ShakeStrength.Strong, ShakeDuration.Normal,
            180f + Rng.Chaotic.NextFloat(-10f, 10f));
    }
}
