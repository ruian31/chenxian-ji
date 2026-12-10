using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

internal sealed partial class PastureAnimal : Node3D
{
    internal enum Kind { Chicken, Ox, Pig }

    private readonly record struct Gait(float Speed, float Stride, float Swing, float Bob, float WalkTime, float RestTime);

    public Kind Species { get; init; }
    public Vector2 TrackCenter { get; init; }
    public Vector2 TrackRadius { get; init; }
    public float StartAngle { get; init; }
    public float ActivityOffset { get; init; }

    private Node3D _model = null!;
    private Node3D _head = null!;
    private Node3D _tail = null!;
    private (Node3D Joint, float Phase)[] _legs = [];
    private Gait _gait;
    private float _angle;
    private float _activity;
    private float _stridePhase;
    private float _age;

    public override void _Ready()
    {
        _model = GetNode<Node3D>("Model");
        _head = Joint("HeadPivot");
        _tail = Joint("TailPivot");
        _legs = Species == Kind.Chicken
            ? [(Joint("FrontLeft"), 0f), (Joint("FrontRight"), MathF.PI)]
            : [(Joint("FrontLeft"), 0f), (Joint("FrontRight"), MathF.PI),
               (Joint("HindLeft"), MathF.Tau * 0.75f), (Joint("HindRight"), MathF.Tau * 0.25f)];
        _gait = Species switch
        {
            Kind.Chicken => new(0.86f, 0.31f, 0.58f, 0.033f, 2.8f, 1.65f),
            Kind.Ox => new(0.60f, 0.81f, 0.33f, 0.024f, 4.5f, 2.75f),
            _ => new(0.73f, 0.48f, 0.43f, 0.023f, 3.6f, 2.15f),
        };
        _angle = StartAngle;
        _activity = ActivityOffset;
        _age = ActivityOffset;
        PlaceOnTrack();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;

        var dt = MathF.Min((float)delta, 0.1f);
        _age += dt;
        _activity = (_activity + dt) % (_gait.WalkTime + _gait.RestTime);
        var walkBlend = Mathf.SmoothStep(0f, 0.32f, _activity)
            * Mathf.SmoothStep(0f, 0.38f, _gait.WalkTime - _activity);
        var idleTime = _activity - _gait.WalkTime;
        var forageBlend = Mathf.SmoothStep(0f, 0.32f, idleTime)
            * Mathf.SmoothStep(0f, 0.35f, _gait.RestTime - idleTime);

        // A common angular rate lets animals slow into the tight ends of their loops.
        var previous = Position;
        _angle = (_angle + dt * _gait.Speed * walkBlend / MathF.Max(TrackRadius.X, TrackRadius.Y)) % MathF.Tau;
        PlaceOnTrack();
        var travel = new Vector2(Position.X - previous.X, Position.Z - previous.Z).Length();
        _stridePhase = (_stridePhase + travel * MathF.Tau / (_gait.Stride * Scale.X)) % MathF.Tau;
        var poseWeight = walkBlend * Mathf.Lerp(0.58f, 1f, MathF.Abs(MathF.Cos(_angle)));

        foreach (var (joint, phase) in _legs)
            joint.Rotation = new Vector3(MathF.Sin(_stridePhase + phase) * _gait.Swing * poseWeight, 0f, 0f);

        var step = MathF.Sin(_stridePhase);
        _model.Position = Vector3.Up * (MathF.Abs(step) * _gait.Bob * poseWeight);
        var headTilt = Species switch
        {
            Kind.Chicken => 1.51f * MathF.Pow(0.5f + 0.5f * MathF.Sin(idleTime * 17f), 4f),
            Kind.Ox => 1.22f + 0.055f * MathF.Sin(idleTime * 4.2f),
            _ => 1.02f + 0.11f * MathF.Sin(idleTime * 8f),
        };
        var headTurn = Species == Kind.Pig ? 0.19f * MathF.Sin(idleTime * 8f) : 0f;
        var nod = Species == Kind.Chicken ? 0.19f : 0.10f;
        _head.Rotation = new Vector3(headTilt * forageBlend + nod * step * poseWeight, headTurn * forageBlend, 0f);
        _tail.Rotation = new Vector3(0.075f * step * poseWeight, 0.30f * MathF.Sin(_age * (Species == Kind.Ox ? 2.8f : 6.1f)), 0f);
    }

    private void PlaceOnTrack()
    {
        var (sin, cos) = MathF.SinCos(_angle);
        var point = TrackCenter + new Vector2(TrackRadius.X * cos, TrackRadius.Y * sin);
        Position = new Vector3(point.X, WorldTerrain.GetGroundHeight(point.X, point.Y), point.Y);
        Rotation = Vector3.Up * MathF.Atan2(-TrackRadius.X * sin, TrackRadius.Y * cos);
    }

    private Node3D Joint(string name) =>
        _model.FindChild(name, recursive: true, owned: false) as Node3D
        ?? throw new InvalidOperationException($"{Species} 模型缺少关节 {name}。");
}
