using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public interface IBeastAnimator
{
    bool IsFinishedDying { get; }
    void TriggerHit();
    void ResetAlive();
    void Update(float dt, float time, float rawMove, ActorStage stage, float stageProgress, Node3D modelRoot, float yaw);
}

/// <summary>
/// Skeletal AnimationPlayer-driven animator for Tripo Studio spirit beasts.
/// Drives idle/walk/run/windup/strike/stagger/death clips with smooth crossfades
/// and stage-synchronized attack playback.
/// </summary>
public sealed class TripoBeastAnimator : IBeastAnimator
{
    private static readonly StringName ClipIdle = new("idle");
    private static readonly StringName ClipWalk = new("walk");
    private static readonly StringName ClipRun = new("run");
    private static readonly StringName ClipWindup = new("windup");
    private static readonly StringName ClipStrike = new("strike");
    private static readonly StringName ClipAttack = new("attack");
    private static readonly StringName ClipStagger = new("stagger");
    private static readonly StringName ClipDeath = new("death");

    private readonly BeastDef _def;
    private readonly AnimationPlayer _anim;
    private readonly bool _hasIdle;
    private readonly bool _hasWalk;
    private readonly bool _hasRun;
    private readonly bool _hasWindup;
    private readonly StringName? _strikeClip;
    private readonly bool _hasStagger;
    private readonly bool _hasDeath;

    private float _smoothMove;
    private float _hitRecoil;
    private float _deadProgress;
    private bool _deathStarted;

    public bool IsFinishedDying => _deadProgress >= 1f;

    public TripoBeastAnimator(BeastDef def, Node3D rig, AnimationPlayer anim)
    {
        _def = def;
        _anim = anim;

        foreach (var mi in rig.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
            mi.ExtraCullMargin = 4.0f;

        _hasIdle = HasAndConfigureLoop(ClipIdle, Animation.LoopModeEnum.Linear);
        _hasWalk = HasAndConfigureLoop(ClipWalk, Animation.LoopModeEnum.Linear);
        _hasRun = HasAndConfigureLoop(ClipRun, Animation.LoopModeEnum.Linear);
        _hasWindup = HasAndConfigureLoop(ClipWindup, Animation.LoopModeEnum.None);
        _hasStagger = HasAndConfigureLoop(ClipStagger, Animation.LoopModeEnum.Linear);
        _hasDeath = HasAndConfigureLoop(ClipDeath, Animation.LoopModeEnum.None);

        if (HasAndConfigureLoop(ClipStrike, Animation.LoopModeEnum.None))
            _strikeClip = ClipStrike;
        else if (HasAndConfigureLoop(ClipAttack, Animation.LoopModeEnum.None))
            _strikeClip = ClipAttack;

        if (_hasIdle)
            _anim.Play(ClipIdle);
        else if (_hasWalk)
            _anim.Play(ClipWalk);
    }

    private bool HasAndConfigureLoop(StringName clip, Animation.LoopModeEnum mode)
    {
        if (!_anim.HasAnimation(clip)) return false;
        _anim.GetAnimation(clip).LoopMode = mode;
        return true;
    }

    public void TriggerHit() => _hitRecoil = 1f;

    public void ResetAlive()
    {
        _deadProgress = 0f;
        _deathStarted = false;
    }

    public void Update(float dt, float time, float rawMove, ActorStage stage, float stageProgress, Node3D modelRoot, float yaw)
    {
        _hitRecoil = MathF.Max(0f, _hitRecoil - dt * 4.5f);
        var hitPitch = -MathF.Sin(_hitRecoil * MathF.PI) * 0.14f;
        var hitKick = -MathF.Sin(_hitRecoil * MathF.PI) * 0.08f;

        if (stage == ActorStage.Dead)
        {
            _deadProgress = MathF.Min(1f, _deadProgress + dt * 1.15f);
            modelRoot.Rotation = new Vector3(0f, yaw, _hasDeath ? 0f : _deadProgress * 1.38f);
            modelRoot.Position = new Vector3(0f, _hasDeath ? 0f : -_deadProgress * 0.32f, 0f);
            if (_hasDeath && !_deathStarted)
            {
                _deathStarted = true;
                _anim.SpeedScale = 1f;
                _anim.Play(ClipDeath, 0.14);
            }
            return;
        }

        _deadProgress = 0f;
        _deathStarted = false;
        modelRoot.Rotation = new Vector3(hitPitch, yaw, 0f);
        modelRoot.Position = new Vector3(0f, 0f, hitKick);

        if (stage == ActorStage.Staggered)
        {
            if (_hasStagger)
                PlayLoop(ClipStagger, 1f, 0.14);
            else if (_hasIdle)
                PlayLoop(ClipIdle, 0.45f, 0.16);
            return;
        }

        if (stage == ActorStage.Windup && _hasWindup)
        {
            SyncClipToProgress(ClipWindup, stageProgress);
            return;
        }

        if (stage == ActorStage.Strike && _strikeClip is { } strikeClip)
        {
            SyncClipToProgress(strikeClip, stageProgress);
            return;
        }

        var targetMove = stage is ActorStage.Windup or ActorStage.Staggered ? 0f : rawMove;
        if (stage == ActorStage.Walk && targetMove < 0.28f) targetMove = 0.45f;
        _smoothMove = Mathf.Lerp(_smoothMove, Math.Clamp(targetMove, 0f, 1.4f), MathF.Min(1f, dt * 9f));

        if (_smoothMove > 0.14f && (_hasWalk || _hasRun))
        {
            var useRun = _hasRun && (!_hasWalk || _smoothMove > 0.72f);
            var clip = useRun ? ClipRun : ClipWalk;
            var speedScale = Math.Clamp(0.85f + _smoothMove * (_def.MoveSpeed * 0.28f), 0.75f, 1.95f);
            PlayLoop(clip, speedScale, 0.16);
            return;
        }

        if (_hasIdle)
            PlayLoop(ClipIdle, 1f, 0.20);
        else if (_hasWalk)
            PlayLoop(ClipWalk, 0.01f, 0.20);
    }

    private void PlayLoop(StringName clip, float speedScale, double blendSec)
    {
        _anim.SpeedScale = speedScale;
        if (_anim.CurrentAnimation != clip || !_anim.IsPlaying())
            _anim.Play(clip, blendSec);
    }

    private void SyncClipToProgress(StringName clip, float progress)
    {
        var anim = _anim.GetAnimation(clip);
        var length = anim?.Length ?? 0.5f;
        if (_anim.CurrentAnimation != clip)
            _anim.Play(clip, 0.08);
        _anim.SpeedScale = 0f;
        _anim.Seek(Math.Clamp(progress, 0f, 1f) * length, update: true);
    }
}
