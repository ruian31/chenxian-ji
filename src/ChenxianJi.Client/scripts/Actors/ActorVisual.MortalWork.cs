using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual
{
    private static readonly StandardMaterial3D WorkWood = WorldBuilder.MakeMat(new Color(0.48f, 0.29f, 0.13f), 0.78f);
    private static readonly StandardMaterial3D WorkSteel = WorldBuilder.MakeMat(new Color(0.62f, 0.72f, 0.73f), 0.36f, metallic: 0.55f);
    private static readonly StandardMaterial3D WorkWater = WorldBuilder.MakeMat(new Color(0.39f, 0.75f, 0.85f), 0.26f);
    private static readonly StandardMaterial3D LineMaterial = WorldBuilder.MakeMat(new Color(0.90f, 0.85f, 0.67f), 0.54f);
    private const float RodLength = 1.80f;

    private MortalWorkKind _workKind;
    private float _workPhase;
    private float _snapshotWorkPhase;
    private Node3D? _workHand;
    private Node3D? _sickle;
    private Node3D? _wateringPail;
    private MeshInstance3D? _pouringWater;
    private Node3D? _fishingRod;
    private MeshInstance3D[]? _fishingLine;
    private Node3D? _caughtFish;

    private void BindMortalWork(Node3D rig)
    {
        _workHand = rig.FindChild("ArmR_Hand", true, false) as Node3D;
        _sickle = null;
        _wateringPail = null;
        _pouringWater = null;
        _fishingRod = null;
        _fishingLine = null;
        _caughtFish = null;
    }

    private void UpdateMortalWorkFromSnapshot(ActorSnapshot snap)
    {
        if (snap.Work != _workKind || snap.WorkProgress != _snapshotWorkPhase)
            _workPhase = snap.WorkProgress;
        _workKind = snap.Work;
        _snapshotWorkPhase = snap.WorkProgress;
    }

    private void AnimateMortalWork(float dt)
    {
        bool fishing = MortalWork.IsPondFishing(_workKind) || MortalWork.IsRiverFishing(_workKind);
        if (_sickle is not null) _sickle.Visible = _workKind == MortalWorkKind.HarvestRice;
        if (_wateringPail is not null) _wateringPail.Visible = _workKind == MortalWorkKind.WaterRice;
        if (_fishingRod is not null) _fishingRod.Visible = fishing;
        if (_workKind == MortalWorkKind.None || _workHand is null || _rigNode is null) return;

        var duration = MortalWork.PoseSeconds(_workKind);
        if (duration > 0f)
            _workPhase = MathF.Min(_workPhase + dt / duration, _snapshotWorkPhase + 1f / (30f * duration));
        var phase = Mathf.Clamp(_workPhase, 0f, 1f);

        if (fishing)
        {
            AnimateFishing(phase, dt);
        }
        else if (_workKind == MortalWorkKind.DrawWater)
        {
            var grip = WellVisuals.GripPosition(phase);
            var reach = Mathf.SmoothStep(0f, 0.15f, phase) * (1f - Mathf.SmoothStep(0.90f, 1f, phase));
            BendForWork(0.13f * reach, 0f, 0.06f * reach);
            ReachFor(_rightArm, grip, reach);
            BlendWorkJoint(_leftArm, new Vector3(-0.44f, 0f, -0.25f), reach);
        }
        else
        {
            AnimateFarmWork(phase);
        }

        if (_heldSword is not null) _heldSword.Visible = false;
    }

    private void AnimateFarmWork(float phase)
    {
        var bend = Mathf.SmoothStep(0f, 0.30f, phase) * (1f - Mathf.SmoothStep(0.82f, 1f, phase));
        if (_workKind == MortalWorkKind.WaterRice)
        {
            _wateringPail ??= BuildWateringPail();
            var pour = Mathf.SmoothStep(0.24f, 0.46f, phase) * (1f - Mathf.SmoothStep(0.76f, 1f, phase));
            BendForWork(0.31f * bend, 0.04f, 0.10f * bend);
            BlendWorkJoint(_rightArm, new Vector3(-1.12f, 0f, -0.12f), bend);
            BlendWorkJoint(_leftArm, new Vector3(-0.81f, 0.28f, -0.18f), bend);
            _wateringPail.Rotation = new Vector3(0.73f + pour * 0.95f, 0f, 0.06f);
            var lip = _wateringPail.ToGlobal(new Vector3(0f, -0.15f, 0.13f));
            _pouringWater!.Visible = pour > 0.30f;
            if (_pouringWater.Visible)
                PlaceWorkSegment(_pouringWater, lip, Position + _modelRoot.Basis.Z * 0.78f + Vector3.Up * 0.12f, pour);
            return;
        }

        var stroke = Mathf.SmoothStep(0.42f, 0.72f, phase);
        bool harvest = _workKind == MortalWorkKind.HarvestRice;
        var twist = harvest ? Mathf.Lerp(0.33f, -0.30f, stroke) : -0.12f;
        BendForWork((harvest ? 0.93f : 1.12f) * bend, twist * bend, (harvest ? 0.18f : 0.31f) * bend);
        var forward = _modelRoot.Basis.Z;
        var right = _modelRoot.Basis.X;
        var height = harvest ? 0.35f : Mathf.Lerp(0.65f, 0.12f, stroke);
        var sweep = harvest ? Mathf.Lerp(0.39f, -0.22f, stroke) : 0.01f;
        ReachFor(_rightArm, Position + forward * 0.65f + right * sweep + Vector3.Up * height, bend);
        ReachFor(_leftArm, Position + forward * 0.55f - right * 0.22f + Vector3.Up * 0.50f, bend);

        if (harvest)
        {
            _sickle ??= BuildSickle();
            _sickle.Rotation = new Vector3(0.62f, -stroke * 0.9f, -0.62f);
        }
    }

    private void BendForWork(float pitch, float twist, float lower)
    {
        if (_torso is not null)
        {
            var waist = new Vector3(0f, 0.92f, 0f);
            _torso.Rotation = new Vector3(pitch, twist, 0f);
            _torso.Position = waist - _torso.Basis * waist - Vector3.Up * lower * 0.48f;
        }
        _modelRoot.Position -= Vector3.Up * lower * 0.52f;
        var knee = lower * 2.25f;
        BlendWorkJoint(_leftLeg, new Vector3(-knee, 0f, -0.13f), Mathf.Min(1f, lower * 5f));
        BlendWorkJoint(_rightLeg, new Vector3(knee, 0f, 0.06f), Mathf.Min(1f, lower * 5f));
        if (_head is not null) _head.Rotation = new Vector3(-pitch * 0.44f, 0f, 0f);
    }

    private void ReachFor(Node3D? arm, Vector3 target, float weight)
    {
        if (arm is null || _torso is null) return;
        var direction = _torso.ToLocal(target) - arm.Position;
        if (direction.LengthSquared() < 0.001f) return;
        var current = arm.Quaternion;
        var reach = new Quaternion((current * Vector3.Down).Normalized(), direction.Normalized());
        arm.Quaternion = current.Slerp(reach * current, weight);
    }

    private static void BlendWorkJoint(Node3D? joint, Vector3 rotation, float weight)
    {
        if (joint is not null) joint.Rotation = joint.Rotation.Lerp(rotation, weight);
    }

    private void AnimateFishing(float phase, float dt)
    {
        if (_fishingRod is null) BuildFishingProps();
        var rod = _fishingRod!;
        var (_, face) = MortalWork.GetWorkPosition(_workKind, 0);
        var water = new Vector3(face.X, WorldTerrain.WaterLevel + 0.13f, face.Y);
        var yaw = Mathf.Atan2(water.X - Position.X, water.Z - Position.Z);
        _modelRoot.Rotation = new Vector3(0f, Mathf.LerpAngle(_modelRoot.Rotation.Y, yaw, Mathf.Min(1f, dt * 20f)), 0f);

        bool casting = _workKind is MortalWorkKind.CastPond or MortalWorkKind.CastRiver;
        bool reeling = _workKind is MortalWorkKind.ReelPond or MortalWorkKind.ReelRiver;
        var swing = casting
            ? Mathf.SmoothStep(0f, 0.35f, phase) * (1f - Mathf.SmoothStep(0.39f, 0.67f, phase))
            : reeling
                ? Mathf.SmoothStep(0.05f, 0.37f, phase) * (1f - Mathf.SmoothStep(0.83f, 1f, phase))
                : 0f;
        BendForWork(reeling ? -0.19f * swing : 0.03f, swing * 0.19f, 0f);
        BlendWorkJoint(_rightArm, new Vector3(-0.94f - swing * (casting ? 1.72f : 1.05f), 0f, -0.12f), 1f);
        BlendWorkJoint(_leftArm, new Vector3(-0.73f - swing * 0.48f, 0.15f, -0.36f), 0.8f);
        rod.Rotation = new Vector3(2.07f + (casting ? 0.21f : 0.35f) * swing, 0f, -0.03f);

        var tip = rod.ToGlobal(Vector3.Up * RodLength);
        var catchPosition = Position + _modelRoot.Basis.Z * 0.88f - _modelRoot.Basis.X * 0.24f + Vector3.Up * 1.36f;
        var lineEnd = casting
            ? tip.Lerp(water, Mathf.SmoothStep(0.56f, 1f, phase))
            : reeling
                ? water.Lerp(catchPosition, Mathf.SmoothStep(0.27f, 0.87f, phase))
                : water;
        if (casting) lineEnd.Y += Mathf.Sin(Mathf.SmoothStep(0.56f, 1f, phase) * Mathf.Pi) * 0.38f;
        var middle = tip.Lerp(lineEnd, 0.50f) + Vector3.Down * 0.13f;
        var line = _fishingLine!;
        line[0].Visible = line[1].Visible = !casting || phase >= 0.58f;
        if (line[0].Visible)
        {
            PlaceWorkSegment(line[0], tip, middle);
            PlaceWorkSegment(line[1], middle, lineEnd);
        }
        _caughtFish!.Visible = reeling && phase > 0.43f;
        if (_caughtFish.Visible)
        {
            _caughtFish.GlobalPosition = lineEnd + Vector3.Down * 0.14f;
            _caughtFish.Rotation = new Vector3(Mathf.Sin(phase * 39f) * 0.47f, yaw, Mathf.Sin(phase * 28f) * 0.42f);
        }
    }

    private Node3D BuildSickle()
    {
        var sickle = new Node3D { Name = "RiceSickle" };
        _workHand!.AddChild(sickle);
        AddWorkMesh(sickle, new CylinderMesh { TopRadius = 0.023f, BottomRadius = 0.028f, Height = 0.26f }, WorkWood);
        var blade = new SurfaceTool();
        blade.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Inner(int step) => SickleEdge(step, 0.124f);
        Vector3 Outer(int step) => SickleEdge(step, 0.124f + 0.064f * Mathf.Sin(step / 12f * Mathf.Pi));
        for (int step = 0; step < 12; step++)
        {
            Vector3[] corners = [Inner(step), Outer(step), Outer(step + 1), Inner(step), Outer(step + 1), Inner(step + 1)];
            foreach (var point in corners) blade.AddVertex(point);
            for (int index = corners.Length - 1; index >= 0; index--) blade.AddVertex(corners[index]);
        }
        blade.GenerateNormals();
        AddWorkMesh(sickle, blade.Commit(), WorkSteel);
        return sickle;
    }

    private static Vector3 SickleEdge(int step, float radius)
    {
        var angle = Mathf.Lerp(Mathf.Pi, -0.30f, step / 12f);
        return new Vector3(0.124f + radius * Mathf.Cos(angle), 0.12f + radius * Mathf.Sin(angle), 0f);
    }

    private Node3D BuildWateringPail()
    {
        var pail = new Node3D { Name = "WateringPail" };
        _workHand!.AddChild(pail);
        var body = AddWorkMesh(pail, new CylinderMesh { TopRadius = 0.145f, BottomRadius = 0.105f, Height = 0.23f }, WorkWood);
        body.Position = Vector3.Down * 0.25f;
        var water = AddWorkMesh(pail, new CylinderMesh { TopRadius = 0.133f, BottomRadius = 0.133f, Height = 0.012f }, WorkWater);
        water.Position = Vector3.Down * 0.13f;
        var handle = AddWorkMesh(pail, new TorusMesh { InnerRadius = 0.124f, OuterRadius = 0.141f }, WorkSteel);
        handle.Position = Vector3.Down * 0.13f;
        handle.Rotation = new Vector3(Mathf.Pi / 2f, 0f, 0f);
        _pouringWater = AddWorkMesh(pail, new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.014f, Height = 1f }, WorkWater);
        _pouringWater.TopLevel = true;
        return pail;
    }

    private void BuildFishingProps()
    {
        _fishingRod = new Node3D { Name = "BambooFishingRod" };
        _workHand!.AddChild(_fishingRod);
        var shaft = AddWorkMesh(_fishingRod, new CylinderMesh { TopRadius = 0.014f, BottomRadius = 0.040f, Height = RodLength }, WorkWood);
        shaft.Position = Vector3.Up * (RodLength * 0.5f);
        var grip = AddWorkMesh(_fishingRod, new CylinderMesh { TopRadius = 0.047f, BottomRadius = 0.047f, Height = 0.24f }, WorkSteel);
        grip.Position = Vector3.Up * 0.04f;

        var lineMesh = new CylinderMesh { TopRadius = 0.008f, BottomRadius = 0.008f, Height = 1f, RadialSegments = 6 };
        _fishingLine = [AddWorkMesh(_fishingRod, lineMesh, LineMaterial), AddWorkMesh(_fishingRod, lineMesh, LineMaterial)];
        foreach (var line in _fishingLine) line.TopLevel = true;

        _caughtFish = new Node3D { Name = "CaughtFish", TopLevel = true, Visible = false };
        _fishingRod.AddChild(_caughtFish);
        var body = AddWorkMesh(_caughtFish, new SphereMesh { Radius = 0.13f, Height = 0.46f }, WorkSteel);
        body.Scale = new Vector3(0.55f, 1f, 1f);
        var tail = AddWorkMesh(_caughtFish, new CylinderMesh
        {
            TopRadius = 0.02f, BottomRadius = 0.16f, Height = 0.18f, RadialSegments = 4,
        }, WorkWater);
        tail.Position = Vector3.Down * 0.25f;
        tail.Scale = new Vector3(0.21f, 1f, 0.80f);
    }

    private static MeshInstance3D AddWorkMesh(Node3D parent, Mesh mesh, Material material)
    {
        var prop = new MeshInstance3D { Mesh = mesh, MaterialOverride = material };
        parent.AddChild(prop);
        return prop;
    }

    private static void PlaceWorkSegment(MeshInstance3D mesh, Vector3 start, Vector3 end, float width = 1f)
    {
        var axis = end - start;
        if (axis.LengthSquared() < 0.0001f) return;
        mesh.GlobalPosition = (start + end) * 0.5f;
        mesh.Quaternion = new Quaternion(Vector3.Up, axis.Normalized());
        mesh.Scale = new Vector3(width, axis.Length(), width);
    }
}
