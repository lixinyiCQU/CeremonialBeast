using Godot;
using CeremonialBeast.CeremonialBeastCode.Powers;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace CeremonialBeast.CeremonialBeastCode.Character;

public sealed partial class BeastStatusVfx : Node2D
{
    private const string NodeName = "BeastStatusVfx";
    private Node2D _body = null!;
    private Creature _creature = null!;
    private MegaSprite _sprite = null!;
    private Polygon2D? _circle;
    private Polygon2D? _breath;
    private Tween? _circleFade;
    private Tween? _breathFade;
    private bool _formActive;
    private bool _lowHealthActive;
    private double _pollElapsed;
    private Callable _bodyExiting;

    public static void Attach(Node2D body, Creature creature)
    {
        if (body.GetParent() is not Node2D parent || parent.HasNode(NodeName))
            return;
        BeastStatusVfx effects = new()
        {
            Name = NodeName,
            _body = body,
            _creature = creature,
            _sprite = new MegaSprite(body),
            ZIndex = body.ZIndex
        };
        parent.AddChild(effects);
        parent.MoveChild(effects, body.GetIndex());
    }

    public override void _Ready()
    {
        var scene = GD.Load<PackedScene>("res://CeremonialBeast/scenes/vfx/beast_status.tscn");
        if (scene == null || !scene.CanInstantiate())
        {
            MainFile.Logger.Warn("Beast status VFX scene is unavailable; continuing without decorative effects.");
            QueueFree();
            return;
        }
        Node instance = scene.Instantiate();
        if (instance is not Node2D visuals
            || visuals.GetNodeOrNull<Polygon2D>("RitualCircle") is not { } circle
            || visuals.GetNodeOrNull<Polygon2D>("LowHealthBreath") is not { } breath
            || circle.Material is not ShaderMaterial { Shader: not null }
            || breath.Material is not ShaderMaterial { Shader: not null }
            || circle.Texture == null || breath.Texture == null)
        {
            instance.Free();
            MainFile.Logger.Warn("Beast status VFX scene has invalid layers; continuing without decorative effects.");
            QueueFree();
            return;
        }
        _circle = circle;
        _breath = breath;
        AddChild(visuals);
        _bodyExiting = Callable.From(OnBodyExiting);
        _body.Connect(Node.SignalName.TreeExiting, _bodyExiting);
        RefreshStatus();
        UpdatePositions();
    }

    public override void _Process(double delta)
    {
        if (!GodotObject.IsInstanceValid(_body) || !_body.IsInsideTree())
        {
            QueueFree();
            return;
        }
        if (!_creature.IsAlive)
        {
            // Keep only the invisible controller for a possible player revive.
            HideImmediately(_circle, ref _circleFade);
            HideImmediately(_breath, ref _breathFade);
            _formActive = _lowHealthActive = false;
            return;
        }
        _pollElapsed += delta;
        if (_pollElapsed >= 0.1)
        {
            _pollElapsed = 0;
            RefreshStatus();
        }
        UpdatePositions();
    }

    public override void _ExitTree()
    {
        StopFade(ref _circleFade);
        StopFade(ref _breathFade);
        if (GodotObject.IsInstanceValid(_body) && _body.IsConnected(Node.SignalName.TreeExiting, _bodyExiting))
            _body.Disconnect(Node.SignalName.TreeExiting, _bodyExiting);
    }

    private void OnBodyExiting() => QueueFree();

    private void RefreshStatus()
    {
        bool form = _creature.IsAlive && _creature.HasPower<CeremonialFormPower>();
        bool lowHealth = _creature.IsAlive && _creature.MaxHp > 0
            && _creature.CurrentHp * 4m < _creature.MaxHp;
        if (form != _formActive)
        {
            _formActive = form;
            Fade(_circle, ref _circleFade, form);
        }
        if (lowHealth != _lowHealthActive)
        {
            _lowHealthActive = lowHealth;
            Fade(_breath, ref _breathFade, lowHealth);
        }
    }

    private void UpdatePositions()
    {
        if (_circle == null || _breath == null || GetParent() is not Node2D parent)
            return;
        float size = Mathf.Abs(_body.Scale.Y) / 0.45f;
        float facing = _body.Scale.X < 0f ? 1f : -1f;
        if (_circle.Visible)
        {
            Transform2D? torso = _sprite.GetGlobalBoneTransform("body_front");
            if (torso.HasValue)
            {
                // Follow internal Plow travel horizontally while keeping the circle on the floor.
                Vector2 position = parent.ToLocal(torso.Value.Origin);
                _circle.Position = new Vector2(position.X - 75f * facing * size, _body.Position.Y + 20f * size);
                _circle.Scale = Vector2.One * size;
            }
        }
        if (_breath.Visible)
        {
            Transform2D? head = _sprite.GetGlobalBoneTransform("head");
            if (head.HasValue)
            {
                _breath.Position = parent.ToLocal(head.Value.Origin) + new Vector2(30f * facing * size, 35f * size);
                _breath.Scale = new Vector2(facing * size, size);
            }
        }
    }

    private void Fade(Node2D? layer, ref Tween? transition, bool active)
    {
        if (layer == null)
            return;
        StopFade(ref transition);
        layer.Show();
        transition = CreateTween();
        transition.TweenProperty(layer, "modulate:a", active ? 1f : 0f, active ? 0.5 : 0.35)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        if (!active)
            transition.TweenCallback(Callable.From(layer.Hide));
    }

    private static void HideImmediately(Node2D? layer, ref Tween? transition)
    {
        StopFade(ref transition);
        if (layer == null)
            return;
        layer.Hide();
        layer.Modulate = new Color(1f, 1f, 1f, 0f);
    }

    private static void StopFade(ref Tween? transition)
    {
        if (GodotObject.IsInstanceValid(transition))
            transition!.Kill();
        transition = null;
    }
}
