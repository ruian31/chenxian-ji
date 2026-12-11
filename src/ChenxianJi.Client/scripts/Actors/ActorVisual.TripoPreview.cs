using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual
{
    private const string TripoModelStem = "characters/tripo_cultivator";
    private static readonly StringName TripoIdle = new("idle");
    private static readonly StringName TripoWalk = new("walk");
    private static readonly StringName TripoRun = new("run");
    private static readonly StringName TripoSwim = new("swim");
    private static readonly StringName TripoCast = new("cast_a_spell");
    private static readonly StringName TripoBow = new("bow");

    private Node3D? _tripoModel;
    private AnimationPlayer? _tripoAnimation;
    private bool _tripoPreviewEnabled;
    private bool _tripoHasWalk;
    private bool _tripoHasRun;
    private bool _tripoHasSwim;
    private bool _tripoHasCast;
    private float _tripoCastSpeed = 1f;

    internal static bool HasTripoPreviewAsset =>
        ResourceLoader.Exists($"res://assets/models/{TripoModelStem}.glb", "PackedScene");

    internal bool SetTripoPreview(bool enabled)
    {
        if (!enabled)
        {
            _tripoPreviewEnabled = false;
            return true;
        }

        if (!_isLocal || !HasTripoPreviewAsset) return false;
        if (_tripoModel is null)
        {
            var model = LoadModelScene(TripoModelStem);
            if (model is null) return false;

            var animation = model.FindChildren("*", "AnimationPlayer", true, false)
                .OfType<AnimationPlayer>().FirstOrDefault();
            if (animation is not null)
            {
                _tripoHasWalk = animation.HasAnimation(TripoWalk);
                _tripoHasRun = animation.HasAnimation(TripoRun);
                _tripoHasSwim = animation.HasAnimation(TripoSwim);
                _tripoHasCast = animation.HasAnimation(TripoCast);
            }

            if (animation is null || !animation.HasAnimation(TripoIdle) || !(_tripoHasWalk || _tripoHasRun))
            {
                model.Free();
                GD.PushWarning("The Tripo preview requires an idle clip and a walk or run clip.");
                return false;
            }

            _tripoModel = model;
            _tripoAnimation = animation;
            model.Name = "TripoCultivator";
            model.Visible = false;
            foreach (var mi in model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                mi.ExtraCullMargin = 4.0f;
            AddChild(model);
            animation.GetAnimation(TripoIdle).LoopMode = Animation.LoopModeEnum.Linear;
            if (_tripoHasWalk) animation.GetAnimation(TripoWalk).LoopMode = Animation.LoopModeEnum.Linear;
            if (_tripoHasRun) animation.GetAnimation(TripoRun).LoopMode = Animation.LoopModeEnum.Linear;
            if (_tripoHasSwim) animation.GetAnimation(TripoSwim).LoopMode = Animation.LoopModeEnum.Linear;
            if (_tripoHasCast) animation.GetAnimation(TripoCast).LoopMode = Animation.LoopModeEnum.None;
        }

        _tripoPreviewEnabled = true;
        return true;
    }

    internal void PlayTripoCast(bool fastCombat = false)
    {
        if (_tripoModel is not { Visible: true } || _tripoAnimation is null || _swimBlend > 0.22f)
            return;

        if (_tripoHasCast)
        {
            _tripoCastSpeed = fastCombat ? 1.65f : 1f;
            _tripoAnimation.SpeedScale = _tripoCastSpeed;
            _tripoAnimation.Play(TripoCast, 0.12);
            return;
        }

        if (_smoothHumanMove <= 0.20f && _tripoAnimation.HasAnimation(TripoBow))
        {
            _tripoCastSpeed = 1f;
            _tripoAnimation.SpeedScale = 1f;
            _tripoAnimation.Play(TripoBow, 0.14);
        }
    }

    private bool UpdateTripoPreview(float moveSpeed, float yaw)
    {
        if (_tripoModel is null || _tripoAnimation is null) return false;
        var swimming = _swimBlend > 0.22f;
        var showPreview = _tripoPreviewEnabled && !_isFlying && !_isDodging && !IsSwinging
            && (!swimming || _tripoHasSwim) && _workKind == MortalWorkKind.None;

        if (!showPreview)
        {
            if (_tripoModel.Visible)
            {
                _tripoModel.Visible = false;
                _tripoAnimation.Stop();
                if (_rigNode is not null) _rigNode.Visible = true;
            }
            return false;
        }

        _tripoModel.Visible = true;
        _tripoModel.Rotation = new Vector3(0f, yaw, 0f);
        if (swimming)
        {
            var swimOffsetY = (WorldTerrain.WaterLevel - Position.Y - 0.42f) * _swimBlend;
            _tripoModel.Position = new Vector3(0f, swimOffsetY, 0f);
        }
        else
        {
            _tripoModel.Position = Vector3.Zero;
        }

        if (_rigNode is not null) _rigNode.Visible = false;
        _nameLabel.Position = Vector3.Up * (swimming ? HumanNameHeight - 0.45f : HumanNameHeight);

        if (swimming)
        {
            var swimSpeed = moveSpeed > 0.25f ? Math.Clamp(moveSpeed / 1.8f, 0.85f, 1.85f) : 0.65f;
            _tripoAnimation.SpeedScale = swimSpeed;
            if (_tripoAnimation.CurrentAnimation != TripoSwim || !_tripoAnimation.IsPlaying())
                _tripoAnimation.Play(TripoSwim, 0.18);
            return true;
        }

        var smoothSpeed = _smoothHumanMove * 4.0f;
        var isOneShotActive = (_tripoAnimation.CurrentAnimation == TripoCast || _tripoAnimation.CurrentAnimation == TripoBow)
            && _tripoAnimation.IsPlaying();
        if (isOneShotActive && smoothSpeed <= 0.65f)
        {
            _tripoAnimation.SpeedScale = _tripoCastSpeed;
            return true;
        }

        var clip = TripoIdle;
        var speed = 1f;
        if (smoothSpeed > 0.25f)
        {
            var wasRunning = _tripoAnimation.CurrentAnimation == TripoRun;
            var runThreshold = wasRunning ? 2.1f : 2.6f;
            var useRun = _tripoHasRun && (!_tripoHasWalk || smoothSpeed >= runThreshold);
            clip = useRun ? TripoRun : TripoWalk;
            // Match Tripo H3.5 natural stride speed at 1.87m character height (walk ~1.66 m/s, run ~6.08 m/s).
            speed = Math.Clamp(smoothSpeed / (useRun ? 5.2f : 1.66f), 0.72f, 1.65f);
        }

        _tripoAnimation.SpeedScale = speed;
        if (_tripoAnimation.CurrentAnimation != clip || !_tripoAnimation.IsPlaying())
            _tripoAnimation.Play(clip, 0.14);
        return true;
    }
}
