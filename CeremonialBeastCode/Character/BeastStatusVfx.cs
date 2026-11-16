using Godot;
using CeremonialBeast.CeremonialBeastCode.Powers;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;

namespace CeremonialBeast.CeremonialBeastCode.Character;

public static class BeastStatusVfx
{
    private const string BottomSkeleton = "res://animations/backgrounds/ceremonial_beast/bg_ceremonial_beast_bottom_skel_data.tres";
    private const string TopSkeleton = "res://animations/backgrounds/ceremonial_beast/bg_ceremonial_beast_top_skel_data.tres";
    private const string CircleMask = "shader_type canvas_item; render_mode blend_add; void fragment() { if (UV.x < 0.30 || UV.x > 0.88 || UV.y < 0.71) discard; }";
    private const string BottomSkullMask = "shader_type canvas_item; render_mode blend_add; void fragment() { if (UV.x < 0.88) discard; }";
    private const string TopSkullMask = "shader_type canvas_item; render_mode blend_add; void fragment() { if (UV.x < 0.75) discard; }";

    public static void Attach(Node2D body, Creature creature)
    {
        Node parent = body.GetParent();
        Node2D root = new()
        {
            Name = "BeastStatusVfx",
            ZIndex = body.ZIndex
        };
        parent.AddChild(root);
        parent.MoveChild(root, body.GetIndex());

        StatusController controller = new(root, creature);
        Godot.Timer timer = new()
        {
            Name = "StatusPollTimer",
            WaitTime = 0.1,
            Autostart = true
        };
        timer.Timeout += controller.Refresh;
        root.AddChild(timer);
        controller.Refresh();
    }

    private sealed class StatusController(Node2D root, Creature creature)
    {
        private Node2D? _circleLayer;
        private Node2D? _bottomSkullLayer;
        private Node2D? _topSkullLayer;
        private bool _formActive;
        private bool _lowHealthActive;

        public void Refresh()
        {
            bool lowHealth = creature.IsAlive && creature.CurrentHp * 4m <= creature.MaxHp;
            bool hasForm = creature.IsAlive && creature.GetPower<CeremonialFormPower>() != null;
            if (hasForm == _formActive && lowHealth == _lowHealthActive)
                return;

            _formActive = hasForm;
            _lowHealthActive = lowHealth;
            _circleLayer?.QueueFree();
            _bottomSkullLayer?.QueueFree();
            _topSkullLayer?.QueueFree();
            _circleLayer = null;
            _bottomSkullLayer = null;
            _topSkullLayer = null;

            if (hasForm)
            {
                _circleLayer = CreateLayer(BottomSkeleton, new Vector2(-1100f, -500f), 0.25f,
                    "glow_spawn", "glow_idle", CircleMask);
            }

            if (lowHealth)
            {
                _bottomSkullLayer = CreateLayer(BottomSkeleton, new Vector2(-1100f, -500f), 0.25f,
                    "skulls_spawn", "glow_and_skulls_idle", BottomSkullMask);
                _topSkullLayer = CreateLayer(TopSkeleton, new Vector2(-1138f, -578f), 0.278f,
                    "skulls_spawn", "glow_and_skulls_idle", TopSkullMask);
                _topSkullLayer.ZIndex = 2;
            }
        }

        private Node2D CreateLayer(string skeletonPath, Vector2 position, float scale,
            string spawnAnimation, string idleAnimation, string mask)
        {
            var layer = (Node2D)ClassDB.Instantiate("SpineSprite").AsGodotObject();
            layer.Set("skeleton_data_res", GD.Load<Resource>(skeletonPath));
            ShaderMaterial material = new() { Shader = new Shader { Code = mask } };
            layer.Set("normal_material", material);
            layer.Set("additive_material", material);
            layer.Position = position;
            layer.Scale = Vector2.One * scale;
            root.AddChild(layer);

            MegaSprite sprite = new(layer);
            root.RunWhenSpineReady(sprite, animation =>
            {
                animation.SetAnimation(spawnAnimation, loop: false);
                animation.AddAnimation(idleAnimation);
            });
            return layer;
        }

    }
}
