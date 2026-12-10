using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual
{
    private float _swimBlend;
    private float _swimPhase;

    private float UpdateSwimFacing(float dt, Vector2 movement, float speed)
    {
        var depth = WorldTerrain.WaterLevel - Position.Y;
        var targetBlend = _isFlying ? 0f : Mathf.SmoothStep(0.45f, 0.95f, depth);
        _swimBlend = Mathf.MoveToward(_swimBlend, targetBlend, dt * 5f);

        if (_swimBlend == 0f || speed < 0.35f || _isAttacking)
            return _targetYaw;

        var swimYaw = Mathf.Atan2(movement.X, movement.Y);
        return Mathf.LerpAngle(_targetYaw, swimYaw, _swimBlend);
    }

    private void ApplySwimmingPose(float dt, float moving, float yaw)
    {
        if (_heldSword is not null) _heldSword.Visible = _swimBlend < 0.6f || _isAttacking;

        if (_swimBlend == 0f)
        {
            if (_head is not null) _head.Rotation = Vector3.Zero;
            _swimPhase = 0f;
            return;
        }

        // Trade the upright treading pose for a forward reach and a broad outward pull.
        var propulsion = Mathf.SmoothStep(0.12f, 0.85f, moving);
        _swimPhase = (_swimPhase + dt * Mathf.Lerp(3.1f, 6.1f, propulsion)) % Mathf.Tau;
        var lift = Mathf.Sin(_swimPhase);
        var pull = (1f - Mathf.Cos(_swimPhase)) * 0.5f;
        var pitch = Mathf.Lerp(0.18f, 1.16f, propulsion) + 0.04f * lift;

        var armPitch = Mathf.Lerp(-0.65f + 0.35f * pull, -2.95f + 1.65f * pull, propulsion);
        var armSpread = Mathf.Lerp(0.85f + 0.3f * pull, 0.12f + 1.15f * pull, propulsion);
        BlendSwimJoint(_leftArm, new Vector3(armPitch, 0f, -armSpread));
        if (!_isAttacking) BlendSwimJoint(_rightArm, new Vector3(armPitch, 0f, armSpread));

        var kick = Mathf.Sin(_swimPhase * 2f) * Mathf.Lerp(0.12f, 0.28f, propulsion);
        var legSpread = 0.05f + 0.23f * pull * propulsion;
        BlendSwimJoint(_leftLeg, new Vector3(kick, 0f, -legSpread));
        BlendSwimJoint(_rightLeg, new Vector3(-kick, 0f, legSpread));
        if (!_isAttacking) BlendSwimJoint(_torso, Vector3.Zero);
        if (_head is not null) _head.Rotation = new Vector3(-pitch * 0.75f * _swimBlend, 0f, 0f);

        // Keep the neck at the waterline and lean around the hips as the stroke extends.
        var neckHeight = _head?.Position.Y ?? 1.5f;
        var height = WorldTerrain.WaterLevel - Position.Y - neckHeight * Mathf.Cos(pitch) + lift * 0.055f;
        var swimmingOffset = new Vector3(0f, height, -0.9f * Mathf.Sin(pitch)).Rotated(Vector3.Up, yaw);
        _modelRoot.Position = _modelRoot.Position.Lerp(swimmingOffset, _swimBlend);
        _modelRoot.Rotation = new Vector3(pitch * _swimBlend, yaw, 0f);
    }

    private void BlendSwimJoint(Node3D? joint, Vector3 rotation)
    {
        if (joint is not null) joint.Rotation = joint.Rotation.Lerp(rotation, _swimBlend);
    }
}
