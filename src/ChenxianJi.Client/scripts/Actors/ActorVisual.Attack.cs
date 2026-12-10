using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual
{
    private readonly record struct SwingPose(Vector3 Arm, Vector3 Torso, Vector3 Sword)
    {
        public SwingPose Lerp(SwingPose to, float weight) =>
            new(Arm.Lerp(to.Arm, weight), Torso.Lerp(to.Torso, weight), Sword.Lerp(to.Sword, weight));
    }

    private readonly record struct SwordSwing(float Duration, SwingPose Windup, SwingPose FollowThrough);

    // The blade extends along the sword pivot's local +Y. The grip turns with each cut.
    private static readonly Vector3 SwordGuardRotation = new(1.48f, 0f, -0.45f);
    private static readonly SwordSwing FirstCut = new(0.30f,
        new(Arm: new(-0.85f, 0.60f, 0.18f), Torso: new(0.03f, 0.23f, -0.05f), Sword: new(1.88f, 0f, -0.13f)),
        new(Arm: new(-1.42f, -0.88f, -0.32f), Torso: new(0.12f, -0.34f, 0.05f), Sword: new(2.53f, 0f, -0.42f)));
    private static readonly SwordSwing SecondCut = new(0.30f,
        new(Arm: new(-1.04f, -0.68f, -0.24f), Torso: new(0.03f, -0.23f, 0.05f), Sword: new(2.21f, 0f, 0.03f)),
        new(Arm: new(-1.38f, 0.92f, 0.20f), Torso: new(0.12f, 0.34f, -0.05f), Sword: new(2.62f, 0f, 0.35f)));
    private static readonly SwordSwing FinishingCut = new(0.38f,
        new(Arm: new(-2.35f, 0.34f, 0.15f), Torso: new(-0.10f, 0.24f, -0.06f), Sword: new(2.34f, 0f, 0.04f)),
        new(Arm: new(-0.96f, -0.96f, -0.28f), Torso: new(0.22f, -0.38f, 0.06f), Sword: new(3.02f, 0f, -1.11f)));

    private const float SwordIdleSeconds = 3f;
    private const float DrawSeconds = 0.14f;
    private const float SheatheSeconds = 0.28f;
    private Node3D? _heldSword;
    private Node3D? _swordScabbard;
    private Vector3 _swordHandPosition;
    private float _swordIdleRemaining;
    private float _swordDrawAmount;

    private SwordSwing _swordSwing;
    private SwingPose _swingStartPose;
    private float _swingElapsed;
    private float _swingWindupEnd;
    private float _snapshotAttackTimer;
    private int _swingComboStep;

    private bool IsSwinging => _swingElapsed < _swordSwing.Duration;

    private void BindSword(Node3D rig)
    {
        _heldSword = rig.FindChild("SwordPivot", recursive: true, owned: false) as Node3D;
        _swordScabbard = null;
        if (_heldSword is null) return;

        _swordHandPosition = _heldSword.Position;
        _heldSword.Rotation = SwordGuardRotation;
        if (_torso is null) return;

        _swordScabbard = LoadModelScene("props/sword_scabbard");
        if (_swordScabbard is null) return;

        // Leave room for the mortal rig's slung bamboo hat behind the shoulders.
        var backOffset = _lastRealmRank <= 0 ? -0.38f : -0.26f;
        _swordScabbard.Position = new Vector3(0.31f, 1.50f, backOffset);
        var scabbardAxis = new Vector3(-0.61f, -0.79f, -0.05f).Normalized();
        _swordScabbard.Quaternion = new Quaternion(Vector3.Up, scabbardAxis);
        _torso.AddChild(_swordScabbard);
        if (_swordDrawAmount == 0f) _heldSword.GlobalTransform = _swordScabbard.GlobalTransform;
    }

    private void UpdateAttackFromSnapshot(ActorSnapshot snap)
    {
        if (_isDead)
        {
            _swordSwing = default;
            _snapshotAttackTimer = 0f;
            _swordIdleRemaining = 0f;
            _swordDrawAmount = 0f;
            return;
        }

        // Snapshots can repeat across render frames. A rising timer or a new combo step starts a swing.
        if (snap.AttackTimer > 0f &&
            (snap.AttackTimer > _snapshotAttackTimer || snap.ComboStep != _swingComboStep))
        {
            _swingComboStep = snap.ComboStep;
            _swordSwing = snap.ComboStep switch
            {
                2 => SecondCut,
                3 => FinishingCut,
                _ => FirstCut,
            };
            _swingStartPose = ReadSwingPose();
            var remainingDraw = _swordScabbard is null ? 0f : DrawSeconds * (1f - _swordDrawAmount);
            if (remainingDraw > 0f) _swingStartPose = _swingStartPose with { Sword = SwordGuardRotation };
            _swingWindupEnd = Mathf.Max(0.18f, remainingDraw / _swordSwing.Duration);
            _swingElapsed = 0f;
        }
        _snapshotAttackTimer = snap.AttackTimer;
    }

    private SwingPose ReadSwingPose() =>
        new(_rightArm?.Rotation ?? Vector3.Zero, _torso?.Rotation ?? Vector3.Zero, _heldSword?.Rotation ?? Vector3.Zero);

    private void AnimateSword(float dt, float stride, float breath)
    {
        var swingTimeLeft = IsSwinging ? _swordSwing.Duration - _swingElapsed : 0f;
        if (swingTimeLeft > 0f) _swordIdleRemaining = SwordIdleSeconds;
        var timeDrawn = Mathf.Min(dt, swingTimeLeft + _swordIdleRemaining);
        _swordIdleRemaining = Mathf.Max(0f, _swordIdleRemaining - Mathf.Max(0f, dt - swingTimeLeft));
        _swordDrawAmount = Mathf.MoveToward(_swordDrawAmount, 1f, timeDrawn / DrawSeconds);
        _swordDrawAmount = Mathf.MoveToward(_swordDrawAmount, 0f, (dt - timeDrawn) / SheatheSeconds);

        if (_heldSword is not null)
        {
            var gripPitch = (_isFlying ? -0.20f : stride * 0.18f) + breath * 2f;
            _heldSword.Position = _swordHandPosition;
            _heldSword.Rotation = SwordGuardRotation + new Vector3(gripPitch, 0f, 0f);
            _heldSword.Visible = _swordScabbard is not null || _swimBlend < 0.6f || IsSwinging;
        }

        ApplyAttackPose(dt);
        ApplySwordPlacement();
    }

    private void ApplySwordPlacement()
    {
        if (_heldSword is null || _swordScabbard is null || _swordDrawAmount >= 1f) return;

        var swordPose = _swordScabbard.GlobalTransform;
        if (_swordDrawAmount > 0f)
        {
            // Reach for the hilt, slide along the scabbard, then turn into the hand pose.
            var slide = Mathf.SmoothStep(0.16f, 0.68f, _swordDrawAmount);
            var turn = Mathf.SmoothStep(0.46f, 1f, _swordDrawAmount);
            swordPose.Origin -= swordPose.Basis.Y * (0.62f * slide);
            swordPose = swordPose.InterpolateWith(_heldSword.GlobalTransform, turn);

            if (_rightArm is not null && _torso is not null)
            {
                var arm = _rightArm.Quaternion;
                var grip = _torso.ToLocal(swordPose.Origin) - _rightArm.Position;
                if (grip.LengthSquared() > 0.001f)
                {
                    var reach = new Quaternion((arm * _swordHandPosition).Normalized(), grip.Normalized());
                    var weight = Mathf.SmoothStep(0f, 0.18f, _swordDrawAmount) * (1f - turn);
                    _rightArm.Quaternion = arm.Slerp(reach * arm, weight);
                }
            }
        }
        _heldSword.GlobalTransform = swordPose;
    }

    private void ApplyAttackPose(float dt)
    {
        if (!IsSwinging) return;

        _swingElapsed += dt;
        var progress = _swingElapsed / _swordSwing.Duration;
        var followThroughEnd = _swingWindupEnd + 0.30f;

        SwingPose pose;
        if (progress < _swingWindupEnd)
        {
            pose = _swingStartPose.Lerp(_swordSwing.Windup, Mathf.SmoothStep(0f, _swingWindupEnd, progress));
        }
        else if (progress < followThroughEnd)
        {
            pose = _swordSwing.Windup.Lerp(_swordSwing.FollowThrough,
                Mathf.SmoothStep(_swingWindupEnd, followThroughEnd, progress));
        }
        else
        {
            // The current movement pose is already applied, including swimming.
            pose = _swordSwing.FollowThrough.Lerp(ReadSwingPose(), Mathf.SmoothStep(followThroughEnd, 1f, progress));
        }

        if (_rightArm is not null) _rightArm.Rotation = pose.Arm;
        if (_torso is not null) _torso.Rotation = pose.Torso;
        if (_heldSword is not null) _heldSword.Rotation = pose.Sword;
    }
}
