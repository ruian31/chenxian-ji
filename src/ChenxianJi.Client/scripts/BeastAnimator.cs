using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

/// <summary>
/// Per-species articulated procedural animator for all 17 wild spirit beasts.
/// Captures each joint's rest transform once on Bind() and applies smooth, non-jittering
/// Idle / Walk / Windup / Strike / Staggered / Hit / Dead animations relative to rest pose.
/// </summary>
public sealed class BeastAnimator : IBeastAnimator
{
    private readonly record struct JointRef(Node3D Node, Vector3 RestPos, Vector3 RestRot, Vector3 RestScale);

    private readonly string _species;
    private readonly JointRef? _body;
    private readonly JointRef? _spine;
    private readonly JointRef? _torso;
    private readonly JointRef? _roll;
    private readonly JointRef? _frame;
    private readonly JointRef? _neck;
    private readonly JointRef? _head;
    private readonly JointRef? _jaw;
    private readonly JointRef? _mane;
    private readonly JointRef? _trunk;
    private readonly JointRef? _tail;
    private readonly JointRef? _actL;
    private readonly JointRef? _actR;
    private readonly JointRef? _actLTip;
    private readonly JointRef? _actRTip;
    private readonly JointRef? _fingerL;
    private readonly JointRef? _fingerR;
    private readonly JointRef? _whiskerL;
    private readonly JointRef? _whiskerR;

    // Quadruped / biped legs: (hip, knee)
    private readonly (JointRef Hip, JointRef? Knee)[] _legs;
    // Arachnid / crab 8 legs: (hip, shin, side, index)
    private readonly (JointRef Hip, JointRef? Shin, int Side, int Index)[] _multiLegs;

    private float _gaitPhase;
    private float _smoothMove;
    private float _smoothPrep;
    private float _smoothStrike;
    private float _hitRecoil;
    private float _deadProgress;

    public bool IsFinishedDying => _deadProgress >= 1f;

    public BeastAnimator(string species, Node3D rig)
    {
        _species = species;
        _body = Capture(rig, "Body");
        _spine = Capture(rig, "Spine");
        _torso = Capture(rig, "Torso");
        _roll = Capture(rig, "Roll");
        _frame = Capture(rig, "Frame");
        _neck = Capture(rig, "Neck");
        _head = Capture(rig, "Head");
        _jaw = Capture(rig, "Jaw");
        _mane = Capture(rig, "Mane");
        _trunk = Capture(rig, "Trunk");
        _tail = Capture(rig, "Tail");
        _actL = Capture(rig, "ActionL");
        _actR = Capture(rig, "ActionR");
        _actLTip = _actL is not null ? Capture(_actL.Value.Node, "WingTip") ?? Capture(_actL.Value.Node, "Elbow") : null;
        _actRTip = _actR is not null ? Capture(_actR.Value.Node, "WingTip") ?? Capture(_actR.Value.Node, "Elbow") : null;
        _fingerL = _actL is not null ? Capture(_actL.Value.Node, "Finger") : null;
        _fingerR = _actR is not null ? Capture(_actR.Value.Node, "Finger") : null;
        _whiskerL = Capture(rig, "Whisker_-1");
        _whiskerR = Capture(rig, "Whisker_1");

        var legsList = new List<(JointRef, JointRef?)>();
        foreach (var nm in new[] { "LegFL", "LegFR", "LegBL", "LegBR" })
        {
            var hip = Capture(rig, nm);
            if (hip is not null)
            {
                var knee = Capture(hip.Value.Node, nm + "_Knee") ?? Capture(hip.Value.Node, "Knee");
                legsList.Add((hip.Value, knee));
            }
        }
        _legs = legsList.ToArray();

        var multiList = new List<(JointRef, JointRef?, int, int)>();
        foreach (var side in new[] { -1, 1 })
        {
            for (int i = 0; i < 4; i++)
            {
                var leg = Capture(rig, $"Leg_{side}_{i}");
                if (leg is not null)
                {
                    var shin = Capture(leg.Value.Node, "Shin");
                    multiList.Add((leg.Value, shin, side, i));
                }
            }
        }
        _multiLegs = multiList.ToArray();
    }

    public void TriggerHit() => _hitRecoil = 1f;

    public void ResetAlive() => _deadProgress = 0f;

    private static JointRef? Capture(Node3D root, string name)
    {
        if (root.FindChild(name, recursive: true, owned: false) is not Node3D n) return null;
        return new JointRef(n, n.Position, n.Rotation, n.Scale);
    }

    private static void SetRot(JointRef? j, float rx, float ry, float rz)
    {
        if (j is not { } r) return;
        r.Node.Rotation = r.RestRot + new Vector3(rx, ry, rz);
    }

    private static void SetPos(JointRef? j, float dx, float dy, float dz)
    {
        if (j is not { } r) return;
        r.Node.Position = r.RestPos + new Vector3(dx, dy, dz);
    }

    private static void SetScale(JointRef? j, Vector3 mult)
    {
        if (j is not { } r) return;
        r.Node.Scale = new Vector3(r.RestScale.X * mult.X, r.RestScale.Y * mult.Y, r.RestScale.Z * mult.Z);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / MathF.Max(0.0001f, edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public void Update(float dt, float time, float rawMove, ActorStage stage, float stageProgress, Node3D modelRoot, float yaw)
    {
        var isDead = stage == ActorStage.Dead;
        if (isDead)
        {
            _deadProgress = MathF.Min(1f, _deadProgress + dt * 1.4f);
        }
        else
        {
            _deadProgress = 0f;
        }

        _hitRecoil = MathF.Max(0f, _hitRecoil - dt * 4.2f);

        // Smooth motion blend so 30Hz snapshots never cause leg twitching
        var targetMove = isDead || stage is ActorStage.Windup or ActorStage.Staggered ? 0f : rawMove;
        if (stage == ActorStage.Walk && targetMove < 0.28f) targetMove = 0.45f;
        _smoothMove = Mathf.Lerp(_smoothMove, Math.Clamp(targetMove, 0f, 1.2f), MathF.Min(1f, dt * 9f));

        // Smooth prep (windup) and strike envelopes
        var targetPrep = stage == ActorStage.Windup ? SmoothStep(0f, 0.72f, stageProgress) : 0f;
        var targetStrike = stage == ActorStage.Strike ? MathF.Sin(Math.Clamp(stageProgress, 0f, 1f) * MathF.PI) : 0f;
        _smoothPrep = Mathf.Lerp(_smoothPrep, targetPrep, MathF.Min(1f, dt * 14f));
        _smoothStrike = Mathf.Lerp(_smoothStrike, targetStrike, MathF.Min(1f, dt * 18f));

        // Accumulate gait phase smoothly — NEVER multiply time * speed!
        var gaitRate = _species switch
        {
            "elephant" => 5.4f,
            "bear" => 6.4f,
            "ox" => 7.0f,
            "wolf" or "tiger" => 9.6f,
            "spider" or "crab" => 10.5f,
            _ => 8.0f,
        };
        if (_smoothMove > 0.03f || _smoothStrike > 0.05f)
        {
            _gaitPhase += dt * gaitRate * MathF.Max(0.45f, _smoothMove + _smoothStrike * 0.5f);
        }

        var move = _smoothMove * (1f - _deadProgress);
        var prep = _smoothPrep * (1f - _deadProgress);
        var strike = _smoothStrike * (1f - _deadProgress);
        var staggered = stage == ActorStage.Staggered ? 1f : 0f;
        var fallen = SmoothStep(0f, 0.58f, _deadProgress);

        // Root body hop / breath / hit recoil / death topple
        var isHover = _species is "dragon" or "bat";
        var walkHop = isHover ? 0f : MathF.Abs(MathF.Sin(_gaitPhase)) * 0.068f * move;
        var breath = MathF.Sin(time * 2.4f) * 0.020f * (1f - fallen);
        var shakeX = stage == ActorStage.Windup ? MathF.Sin(time * 38f) * 0.025f * prep : 0f;
        var stagWobble = staggered * MathF.Sin(time * 12f) * 0.16f;
        var rootY = MathF.Max(0f, breath + walkHop) + fallen * 0.18f;
        var rootPitch = -_hitRecoil * 0.14f + staggered * 0.10f;
        var rootRoll = fallen * 1.48f + _hitRecoil * 0.16f + stagWobble;

        modelRoot.Position = new Vector3(shakeX + fallen * 0.18f, rootY, 0f);
        modelRoot.Rotation = new Vector3(rootPitch, yaw, rootRoll);

        // Dispatch species-specific full-body joint animation!
        switch (_species)
        {
            case "crab": AnimateCrab(time, move, prep, strike); break;
            case "boar": AnimateBoar(time, move, prep, strike); break;
            case "elephant": AnimateElephant(time, move, prep, strike); break;
            case "crocodile": AnimateCrocodile(time, move, prep, strike); break;
            case "pangolin": AnimatePangolin(time, move, prep, strike, stage, stageProgress); break;
            case "deer": AnimateDeer(time, move, prep, strike); break;
            case "crane": AnimateCrane(time, move, prep, strike); break;
            case "python": AnimatePython(time, move, prep, strike); break;
            case "spider": AnimateSpider(time, move, prep, strike); break;
            case "bat": AnimateBat(time, move, prep, strike); break;
            case "bear": AnimateBear(time, move, prep, strike); break;
            case "dragon": AnimateDragon(time, move, prep, strike); break;
            case "lizard": AnimateLizard(time, move, prep, strike); break;
            case "tiger": AnimateTiger(time, move, prep, strike); break;
            case "wolf": AnimateWolf(time, move, prep, strike); break;
            case "ox": AnimateOx(time, move, prep, strike); break;
            case "lion": AnimateLion(time, move, prep, strike); break;
        }
    }

    private void AnimateQuadGait(float amount, float kneeFlex = 0.42f)
    {
        for (int i = 0; i < _legs.Length; i++)
        {
            // Diagonal pairs: FL(0) & BR(3) move together, FR(1) & BL(2) move opposite
            var phaseOffset = (i == 0 || i == 3) ? 0f : MathF.PI;
            var wave = MathF.Sin(_gaitPhase + phaseOffset);
            SetRot(_legs[i].Hip, wave * amount, 0f, 0f);
            SetRot(_legs[i].Knee, MathF.Max(0f, wave) * amount * kneeFlex, 0f, 0f);
        }
    }

    private void AnimateCrab(float time, float move, float prep, float strike)
    {
        foreach (var (hip, _, side, i) in _multiLegs)
        {
            var w = MathF.Sin(_gaitPhase + i * 2.1f);
            SetRot(hip, 0f, side * w * 0.22f * move, side * MathF.Max(0f, w) * 0.22f * move);
        }
        // Asymmetric pincers: big right claw raises higher!
        SetRot(_actR, -0.95f * prep + 0.28f * strike + MathF.Sin(time * 2.2f) * 0.05f, 0.12f + 0.36f * prep - 0.58f * strike, 0f);
        SetRot(_actL, -0.68f * prep + 0.22f * strike - MathF.Sin(time * 2.2f) * 0.05f, -(0.12f + 0.36f * prep - 0.58f * strike), 0f);
        SetRot(_fingerR, 0f, -(0.14f + 0.72f * prep - 0.16f * strike), 0f);
        SetRot(_fingerL, 0f, 0.14f + 0.72f * prep - 0.16f * strike, 0f);
        SetRot(_body, -0.14f * prep + 0.08f * strike, 0f, 0f);
    }

    private void AnimateBoar(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.56f + strike * 0.28f, 0.45f);
        if (_legs.Length > 0 && prep > 0.02f)
        {
            // Front hoof paws the ground angrily before charging!
            var paw = MathF.Sin(time * 13f);
            SetRot(_legs[0].Hip, paw * 0.38f * prep, 0f, 0f);
            SetRot(_legs[0].Knee, MathF.Max(0f, paw) * 0.55f * prep, 0f, 0f);
        }
        SetRot(_head, 0.44f * prep - 0.26f * strike + MathF.Sin(time * 2.1f) * 0.05f, 0f, 0f);
        SetRot(_body, 0.14f * prep - 0.16f * strike, 0f, 0f);
        SetRot(_tail, 0f, MathF.Sin(time * 3.4f) * (0.28f + move * 0.25f), 0f);
    }

    private void AnimateElephant(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.34f, 0.35f);
        if (_legs.Length >= 2)
        {
            // Raises front right leg high to stomp!
            SetRot(_legs[1].Hip, -0.75f * prep + 0.16f * strike + MathF.Sin(_gaitPhase + MathF.PI) * move * 0.34f, 0f, 0f);
            SetRot(_legs[1].Knee, 0.65f * prep, 0f, 0f);
        }
        SetPos(_body, 0f, 0.14f * prep - 0.10f * strike, 0f);
        SetRot(_body, -0.10f * prep + 0.08f * strike, 0f, 0.12f * prep - 0.06f * strike);
        SetRot(_head, -0.14f * prep + 0.28f * strike, 0f, 0f);
        SetRot(_trunk, 0.34f * prep - 0.32f * strike + MathF.Sin(time * 2.2f) * 0.14f, 0f, MathF.Sin(time * 1.6f) * 0.12f);
        SetRot(_actL, 0f, -(0.08f + MathF.Sin(time * 2.4f) * 0.14f + strike * 0.38f), 0f);
        SetRot(_actR, 0f, 0.08f + MathF.Sin(time * 2.4f) * 0.14f + strike * 0.38f, 0f);
        SetRot(_tail, 0f, 0f, MathF.Sin(time * 2.1f) * 0.22f);
    }

    private void AnimateCrocodile(float time, float move, float prep, float strike)
    {
        for (int i = 0; i < _legs.Length; i++)
        {
            var w = MathF.Sin(_gaitPhase + i * 2.4f);
            SetRot(_legs[i].Hip, w * 0.18f * move, w * 0.42f * move, 0f);
        }
        // Coils tail back, then whips body & tail 180 degrees!
        SetRot(_body, 0f, -0.45f * prep + 1.05f * strike, 0f);
        SetRot(_tail, 0f, -0.95f * prep + 1.15f * strike + MathF.Sin(time * 2.6f) * (0.12f + move * 0.26f), 0f);
        SetRot(_jaw, 0.06f + 0.22f * prep + 0.32f * strike, 0f, 0f);
        SetRot(_head, 0f, -0.22f * strike, 0f);
    }

    private void AnimatePangolin(float time, float move, float prep, float strike, ActorStage stage, float stageProgress)
    {
        var curl = Math.Clamp(prep * 0.95f + strike, 0f, 1f);
        var spin = stage == ActorStage.Strike ? stageProgress * MathF.Tau * 2f : 0f;
        SetPos(_roll, 0f, 0.10f * prep + 0.12f * strike, 0f);
        SetRot(_roll, -spin - 0.32f * curl, 0f, 0f);
        SetRot(_head, 1.55f * curl + MathF.Sin(time * 3.5f) * 0.04f, 0f, 0f);
        SetRot(_tail, -0.90f * curl, MathF.Sin(time * 2.8f) * 0.18f * (1f - curl), 0f);
        for (int i = 0; i < _legs.Length; i++)
        {
            var w = MathF.Sin(_gaitPhase + i * 2.4f) * move * 0.42f;
            SetRot(_legs[i].Hip, w + curl * (i % 2 == 0 ? 1.15f : -1.05f), 0f, 0f);
        }
    }

    private void AnimateDeer(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.62f + prep * 0.16f, 0.85f);
        SetPos(_body, 0f, 0.20f * prep, 0f);
        SetRot(_body, 0f, 0f, -0.14f * prep);
        SetRot(_neck, 0.24f * prep + 0.42f * strike, -0.52f * prep + 0.92f * strike, 0f);
        SetRot(_head, MathF.Sin(time * 2.0f) * 0.05f + 0.18f * strike, 0f, 0f);
    }

    private void AnimateCrane(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.65f, 0.95f);
        SetPos(_body, 0f, 0.18f * strike, 0f);
        SetRot(_head, 0.42f * prep + 0.34f * strike + MathF.Sin(time * 2.4f) * 0.04f, 0f, 0f);
        // Wide sweeping wings + feather tips
        var flapZ = -0.22f + 0.64f * prep - 0.52f * strike + MathF.Sin(time * 3.0f) * (0.05f + move * 0.10f);
        var sweepY = 0.55f - 0.72f * prep - 0.85f * strike;
        SetRot(_actR, 0f, sweepY, flapZ);
        SetRot(_actL, 0f, -sweepY, -flapZ);
        SetRot(_actRTip, 0f, 0.22f - 0.38f * prep - 0.55f * strike, 0.18f * prep - 0.34f * strike);
        SetRot(_actLTip, 0f, -(0.22f - 0.38f * prep - 0.55f * strike), -(0.18f * prep - 0.34f * strike));
    }

    private void AnimatePython(float time, float move, float prep, float strike)
    {
        SetScale(_body, new Vector3(1f - 0.10f * prep, 1f, 1f - 0.12f * prep + 0.14f * strike));
        SetRot(_body, 0f, MathF.Sin(_gaitPhase * 0.55f) * 0.22f * move, 0f);
        SetRot(_neck, -0.44f * prep + 0.92f * strike + MathF.Sin(_gaitPhase) * move * 0.12f, MathF.Sin(time * 2.2f) * (0.12f + 0.16f * move), 0f);
        SetRot(_head, 0.16f * prep - 0.48f * strike, 0f, 0f);
        SetRot(_jaw, 0.06f + 0.22f * prep + 0.62f * strike, 0f, 0f);
    }

    private void AnimateSpider(float time, float move, float prep, float strike)
    {
        SetRot(_body, 0.36f * prep - 0.24f * strike, 0f, 0f);
        SetPos(_body, 0f, 0.12f * prep, 0f);
        foreach (var (hip, shin, side, i) in _multiLegs)
        {
            var step = MathF.Sin(_gaitPhase + i * 2.2f + side);
            var frontRaise = i == 0 ? 0.48f * prep : 0.10f * prep;
            SetRot(hip, 0f, side * (0.24f * step * move + (i == 0 ? 0.38f : 0.08f) * prep), side * (0.16f * MathF.Max(0f, step) * move + frontRaise));
            SetRot(shin, 0f, 0f, side * (-0.28f * MathF.Max(0f, step) * move - frontRaise));
        }
        SetRot(_actR, 0f, 0.28f * prep - 0.30f * strike + MathF.Sin(time * 3f) * 0.05f, 0f);
        SetRot(_actL, 0f, -(0.28f * prep - 0.30f * strike + MathF.Sin(time * 3f) * 0.05f), 0f);
    }

    private void AnimateBat(float time, float move, float prep, float strike)
    {
        SetPos(_frame, 0f, 0.08f * MathF.Sin(time * 4.4f) + 0.62f * prep - 0.55f * strike, 0f);
        SetRot(_frame, -0.22f * prep + 0.62f * strike, 0f, 0f);
        SetRot(_head, -0.18f * strike, 0f, 0f);
        var flap = MathF.Sin(time * 7.2f + _gaitPhase * 0.35f) * (0.42f + move * 0.34f) * (1f - strike * 0.85f);
        SetRot(_actR, 0f, 0.14f + 0.95f * strike, 0.08f + flap - 0.38f * strike);
        SetRot(_actL, 0f, -(0.14f + 0.95f * strike), -(0.08f + flap - 0.38f * strike));
        SetRot(_actRTip, 0f, 0.18f + 0.78f * strike, -flap * 0.48f - 0.26f * strike);
        SetRot(_actLTip, 0f, -(0.18f + 0.78f * strike), flap * 0.48f + 0.26f * strike);
    }

    private void AnimateBear(float time, float move, float prep, float strike)
    {
        // Hind legs walk
        for (int i = 0; i < _legs.Length; i++)
        {
            var w = MathF.Sin(_gaitPhase + (i == 0 ? 0f : MathF.PI)) * move * 0.46f;
            SetRot(_legs[i].Hip, w, 0f, 0f);
            SetRot(_legs[i].Knee, MathF.Max(0f, w) * 0.42f, 0f, 0f);
        }
        // Rears UP onto hind legs during windup, slams down on strike!
        SetRot(_torso, -0.62f * prep + 0.10f * strike + MathF.Sin(time * 2.1f) * 0.03f, 0f, 0f);
        SetPos(_torso, 0f, 0.18f * prep - 0.04f * strike, 0f);
        var armWalkL = MathF.Sin(_gaitPhase + MathF.PI) * move * 0.46f;
        var armWalkR = MathF.Sin(_gaitPhase) * move * 0.46f;
        SetRot(_actL, armWalkL - 1.05f * prep - 0.16f * strike, 0f, -(0.34f * prep - 0.12f * strike));
        SetRot(_actR, armWalkR - 1.05f * prep - 0.16f * strike, 0f, 0.34f * prep - 0.12f * strike);
        SetRot(_actLTip, -0.50f * prep + 0.24f * strike, 0f, 0f);
        SetRot(_actRTip, -0.50f * prep + 0.24f * strike, 0f, 0f);
        SetRot(_head, 0.24f * prep + 0.18f * strike + MathF.Sin(time * 2.4f) * 0.04f, 0f, 0f);
        SetRot(_jaw, 0.06f + 0.48f * prep + 0.40f * strike, 0f, 0f);
    }

    private void AnimateDragon(float time, float move, float prep, float strike)
    {
        SetPos(_spine, 0f, MathF.Sin(time * 2.7f) * 0.12f + 0.26f * prep - 0.08f * strike, 0f);
        SetRot(_spine, -0.16f * prep + 0.16f * strike, 0f, MathF.Sin(time * 2.1f + _gaitPhase * 0.22f) * (0.07f + 0.09f * move));
        SetRot(_neck, -0.46f * prep + 0.52f * strike + MathF.Sin(time * 2.5f) * 0.05f, MathF.Sin(time * 2.1f) * (0.10f + 0.14f * move) * (1f - strike * 0.8f), 0f);
        SetRot(_head, 0.20f * prep - 0.26f * strike, 0f, 0f);
        SetRot(_jaw, 0.08f + 0.34f * prep + 0.68f * strike, 0f, 0f);
        SetRot(_tail, -0.22f * prep + 0.18f * strike + MathF.Sin(time * 2.3f) * 0.08f, MathF.Sin(time * 3.1f + _gaitPhase * 0.35f) * (0.24f + 0.24f * move) + 0.32f * prep - 0.26f * strike, 0f);
        SetRot(_whiskerR, 0f, 0.12f * MathF.Sin(time * 4.2f) - 0.28f * prep + 0.32f * strike, 0.14f * prep + 0.10f * MathF.Cos(time * 3.6f));
        SetRot(_whiskerL, 0f, -(0.12f * MathF.Sin(time * 4.2f) - 0.28f * prep + 0.32f * strike), -(0.14f * prep + 0.10f * MathF.Cos(time * 3.6f)));
        for (int i = 0; i < _legs.Length; i++)
        {
            var front = i < 2 ? 1f : -1f;
            var side = i % 2 == 0 ? -1f : 1f;
            SetRot(_legs[i].Hip, MathF.Sin(time * 2.8f + front) * (0.15f + 0.25f * move) - 0.30f * prep + 0.24f * strike, 0f, side * 0.15f * prep);
        }
    }

    private void AnimateLizard(float time, float move, float prep, float strike)
    {
        for (int i = 0; i < _legs.Length; i++)
        {
            var side = i % 2 == 0 ? -1f : 1f;
            var front = i < 2 ? 1f : -1f;
            var w = MathF.Sin(_gaitPhase + i * 2.4f);
            SetRot(_legs[i].Hip, front * 0.12f * prep, w * 0.44f * move, side * MathF.Max(0f, w) * 0.14f * move);
        }
        SetPos(_body, 0f, -0.09f * prep + 0.06f * strike, 0f);
        SetRot(_neck, -0.28f * prep + 0.24f * strike + MathF.Sin(time * 3.0f) * 0.04f, 0f, 0f);
        SetRot(_head, 0.12f * prep - 0.10f * strike, 0f, 0f);
        SetRot(_jaw, 0.05f + 0.22f * prep + 0.62f * strike, 0f, 0f);
        // Flare 10-fin fiery neck frill wide open!
        var frillAngle = 0.72f - 0.92f * prep - 0.85f * strike + MathF.Sin(time * 3.5f) * 0.06f;
        SetRot(_actR, 0f, frillAngle, 0f);
        SetRot(_actL, 0f, -frillAngle, 0f);
        SetRot(_tail, 0f, MathF.Sin(time * 3.2f + _gaitPhase * 0.45f) * (0.18f + 0.28f * move) - 0.35f * prep + 0.30f * strike, 0f);
    }

    private void AnimateTiger(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.62f, 0.55f);
        SetPos(_body, 0f, -0.18f * prep + 0.24f * strike, 0f);
        SetRot(_body, 0.14f * prep - 0.18f * strike, 0f, 0f);
        if (_legs.Length >= 4)
        {
            for (int i = 0; i < 4; i++)
            {
                var front = i < 2;
                var side = i % 2 == 0 ? -1f : 1f;
                var phaseOff = (i == 0 || i == 3) ? 0f : MathF.PI;
                var w = MathF.Sin(_gaitPhase + phaseOff) * move * 0.62f;
                if (front)
                {
                    SetRot(_legs[i].Hip, w + 0.42f * prep - 1.05f * strike, 0f, side * (0.12f * prep + 0.22f * strike));
                    SetRot(_legs[i].Knee, MathF.Max(0f, w) * 0.55f - 0.45f * prep + 0.35f * strike, 0f, 0f);
                }
                else
                {
                    SetRot(_legs[i].Hip, w - 0.36f * prep + 0.45f * strike, 0f, 0f);
                }
            }
        }
        SetRot(_head, -0.16f * prep + 0.14f * strike + MathF.Sin(time * 2.2f) * 0.04f, 0f, 0f);
        SetRot(_jaw, 0.05f + 0.42f * prep + 0.56f * strike, 0f, 0f);
        SetRot(_tail, 0.22f * prep - 0.16f * strike, MathF.Sin(time * 2.8f + _gaitPhase * 0.35f) * (0.26f + 0.22f * move) + 0.42f * prep, 0f);
    }

    private void AnimateWolf(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.66f, 0.62f);
        SetPos(_body, 0f, -0.15f * prep + 0.18f * strike, 0f);
        SetRot(_body, 0.12f * prep - 0.14f * strike, 0f, 0f);
        if (_legs.Length >= 4 && (prep > 0.02f || strike > 0.02f))
        {
            for (int i = 0; i < 4; i++)
            {
                var front = i < 2;
                var phaseOff = (i == 0 || i == 3) ? 0f : MathF.PI;
                var w = MathF.Sin(_gaitPhase + phaseOff) * move * 0.66f;
                SetRot(_legs[i].Hip, w + (front ? 0.32f * prep - 0.82f * strike : -0.32f * prep + 0.52f * strike), 0f, 0f);
            }
        }
        SetRot(_head, -0.38f * prep + 0.24f * strike + MathF.Sin(time * 2.5f) * 0.04f, 0f, 0f);
        SetRot(_jaw, 0.05f + 0.36f * prep + 0.58f * strike, 0f, 0f);
        SetRot(_tail, -0.18f * prep + 0.24f * strike, MathF.Sin(time * 3.1f + _gaitPhase * 0.38f) * (0.22f + 0.24f * move), 0f);
    }

    private void AnimateOx(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.52f + strike * 0.34f, 0.45f);
        if (_legs.Length > 0 && prep > 0.02f)
        {
            var paw = MathF.Sin(time * 11f);
            SetRot(_legs[0].Hip, paw * 0.36f * prep, 0f, 0f);
            SetRot(_legs[0].Knee, MathF.Max(0f, paw) * 0.52f * prep, 0f, 0f);
        }
        SetRot(_body, 0.14f * prep - 0.12f * strike, 0f, 0f);
        SetRot(_head, 0.52f * prep - 0.34f * strike + MathF.Sin(time * 2.0f) * 0.04f, 0f, 0f);
        SetRot(_tail, 0f, 0f, MathF.Sin(time * 2.8f) * 0.26f);
    }

    private void AnimateLion(float time, float move, float prep, float strike)
    {
        AnimateQuadGait(move * 0.58f, 0.50f);
        SetPos(_body, 0f, -0.08f * prep + 0.08f * strike, 0f);
        SetRot(_body, -0.12f * prep + 0.10f * strike, 0f, 0f);
        var maneScale = 1f + 0.18f * prep + 0.14f * strike;
        SetScale(_mane, new Vector3(maneScale, maneScale, maneScale));
        SetRot(_head, -0.32f * prep + 0.24f * strike + MathF.Sin(time * 2.2f) * 0.04f, 0f, 0f);
        SetRot(_jaw, 0.06f + 0.38f * prep + 0.68f * strike, 0f, 0f);
        SetRot(_tail, 0.18f * prep - 0.12f * strike, MathF.Sin(time * 2.7f + _gaitPhase * 0.35f) * (0.26f + 0.20f * move), 0f);
    }
}
