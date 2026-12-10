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
    public Color CoatTint { get; init; } = Colors.White;

    private Node3D _model = null!;
    private Node3D _head = null!;
    private Node3D _tail = null!;
    private Node3D? _earLeft;
    private Node3D? _earRight;
    private Node3D? _wingLeft;
    private Node3D? _wingRight;
    private Vector3 _headRestPos;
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
        _headRestPos = _head.Position;
        _tail = Joint("TailPivot");
        _earLeft = OptionalJoint("EarLeft");
        _earRight = OptionalJoint("EarRight");
        _wingLeft = OptionalJoint("WingLeft");
        _wingRight = OptionalJoint("WingRight");
        _legs = Species == Kind.Chicken
            ? [(Joint("FrontLeft"), 0f), (Joint("FrontRight"), MathF.PI)]
            : [(Joint("FrontLeft"), 0f), (Joint("FrontRight"), MathF.PI),
               (Joint("HindLeft"), MathF.Tau * 0.75f), (Joint("HindRight"), MathF.Tau * 0.25f)];
        _gait = Species switch
        {
            Kind.Chicken => new(0.86f, 0.31f, 0.56f, 0.028f, 2.8f, 1.85f),
            Kind.Ox => new(0.58f, 0.82f, 0.31f, 0.022f, 4.6f, 3.05f),
            _ => new(0.71f, 0.48f, 0.41f, 0.021f, 3.6f, 2.35f),
        };
        _angle = StartAngle;
        _activity = ActivityOffset;
        _age = ActivityOffset;
        ApplyCoatTint();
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
        var breathRate = Species switch { Kind.Chicken => 4.2f, Kind.Ox => 1.55f, _ => 2.25f };
        var breath = MathF.Sin(_age * breathRate);
        _model.Position = Vector3.Up * (MathF.Abs(step) * _gait.Bob * poseWeight);
        _model.Scale = new Vector3(1f + breath * 0.011f, 1f + breath * 0.008f, 1f);

        // Species-characteristic head & foraging motion
        var headTilt = Species switch
        {
            Kind.Chicken => 1.38f * MathF.Pow(0.5f + 0.5f * MathF.Sin(idleTime * 15.5f), 4f),
            Kind.Ox => 1.05f + 0.075f * MathF.Sin(idleTime * 3.8f),
            _ => 0.88f + 0.12f * MathF.Sin(idleTime * 7.2f),
        };
        var headTurn = Species switch
        {
            Kind.Chicken => 0.24f * MathF.Sin(_age * 1.9f) * (1f - forageBlend * 0.65f),
            Kind.Ox => 0.14f * MathF.Sin(_age * 0.85f) + 0.08f * MathF.Sin(idleTime * 2.6f) * forageBlend,
            _ => 0.20f * MathF.Sin(idleTime * 6.8f) * forageBlend + 0.09f * MathF.Sin(_age * 1.2f),
        };
        var nod = Species == Kind.Chicken ? 0.16f : 0.085f;
        _head.Rotation = new Vector3(headTilt * forageBlend + nod * step * poseWeight, headTurn, 0f);

        // Authentic avian head-bob forward/back synchronized with each chicken step
        if (Species == Kind.Chicken)
            _head.Position = _headRestPos + Vector3.Back * (-0.022f * step * poseWeight);

        var tailFreq = Species == Kind.Ox ? 2.6f : 5.8f;
        var tailAmp = Species == Kind.Ox ? 0.24f : 0.30f;
        _tail.Rotation = new Vector3(0.065f * step * poseWeight, tailAmp * MathF.Sin(_age * tailFreq), 0f);

        // Periodic lifelike ear flicks for oxen and pigs
        if (_earLeft is not null && _earRight is not null)
        {
            var flickL = MathF.Pow(MathF.Max(0f, MathF.Sin(_age * 1.15f + 0.4f)), 16f);
            var flickR = MathF.Pow(MathF.Max(0f, MathF.Sin(_age * 1.15f + 2.3f)), 16f);
            _earLeft.Rotation = new Vector3(0.06f * step * poseWeight, -0.26f * flickL, 0.22f * flickL);
            _earRight.Rotation = new Vector3(0.06f * step * poseWeight, 0.26f * flickR, -0.22f * flickR);
        }

        // Subtle wing settle / occasional brief ruffle for chickens
        if (_wingLeft is not null && _wingRight is not null)
        {
            var ruffle = MathF.Pow(MathF.Max(0f, MathF.Sin(_age * 0.78f + 1.1f)), 24f) * (1f - walkBlend);
            var flap = 0.04f * MathF.Abs(step) * poseWeight + 0.22f * ruffle * MathF.Sin(_age * 22f);
            _wingLeft.Rotation = new Vector3(0f, 0f, -flap);
            _wingRight.Rotation = new Vector3(0f, 0f, flap);
        }
    }

    private void ApplyCoatTint()
    {
        if (CoatTint == Colors.White) return;
        var cache = new Dictionary<Material, StandardMaterial3D>();
        ApplyTintRecursive(_model, cache);
    }

    private void ApplyTintRecursive(Node node, Dictionary<Material, StandardMaterial3D> cache)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                if (mi.GetActiveMaterial(s) is not StandardMaterial3D std) continue;
                if (!std.ResourceName.StartsWith("Baked_", StringComparison.Ordinal)) continue;
                if (!cache.TryGetValue(std, out var tinted))
                {
                    tinted = (StandardMaterial3D)std.Duplicate();
                    tinted.AlbedoColor = std.AlbedoColor * CoatTint;
                    cache[std] = tinted;
                }
                mi.SetSurfaceOverrideMaterial(s, tinted);
            }
        }
        foreach (Node child in node.GetChildren())
            ApplyTintRecursive(child, cache);
    }

    private void PlaceOnTrack()
    {
        var (sin, cos) = MathF.SinCos(_angle);
        var point = TrackCenter + new Vector2(TrackRadius.X * cos, TrackRadius.Y * sin);
        Position = new Vector3(point.X, WorldTerrain.GetGroundHeight(point.X, point.Y), point.Y);
        Rotation = Vector3.Up * MathF.Atan2(-TrackRadius.X * sin, TrackRadius.Y * cos);
    }

    private Node3D Joint(string name) =>
        OptionalJoint(name)
        ?? throw new InvalidOperationException($"{Species} 模型缺少关节 {name}。");

    private Node3D? OptionalJoint(string name) =>
        _model.FindChild(name, recursive: true, owned: false) as Node3D;
}
