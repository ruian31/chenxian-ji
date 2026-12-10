using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class WellVisuals(Node3D well)
{
    private static readonly Vector3 Axle = new(0f, 1.54f, 0f);
    private static readonly Vector3 GripOffset = new(1.30f, -0.32f, 0f);
    private static readonly float GroundY = WorldTerrain.CityGroundY + 0.03f;
    private readonly Node3D? _crank = well.FindChild("WellCrank", true, false) as Node3D;
    private readonly Node3D? _rope = well.FindChild("WellRope", true, false) as Node3D;
    private readonly Node3D? _bucket = well.FindChild("WellBucket", true, false) as Node3D;

    private static float CrankAngle(float phase) => Mathf.Tau * 2f * Mathf.SmoothStep(0.12f, 0.90f, phase);

    public static Vector3 GripPosition(float phase)
    {
        var local = Axle + GripOffset.Rotated(Vector3.Right, CrankAngle(phase));
        return new Vector3(MortalWork.Well.X, GroundY, MortalWork.Well.Z) + local.Rotated(Vector3.Up, MortalWork.WellYaw);
    }

    public void Apply(float phase)
    {
        if (_crank is not null) _crank.Rotation = new Vector3(CrankAngle(phase), 0f, 0f);
        var lift = Mathf.SmoothStep(0.15f, 0.88f, phase) * (1f - Mathf.SmoothStep(0.90f, 1f, phase));
        if (_rope is not null) _rope.Scale = new Vector3(1f, 1f - lift * 0.66f, 1f);
        if (_bucket is not null) _bucket.Position = new Vector3(0f, 0.96f + lift * 0.38f, 0f);
    }
}

public static partial class WorldBuilder
{
    private static WellVisuals BuildWell(Node3D parent)
    {
        var site = MortalWork.Well;
        var well = PlaceBlenderAsset(parent, "village_well",
            new Vector3(site.X, WorldTerrain.CityGroundY + 0.03f, site.Z), MortalWork.WellYaw, Vector3.One);
        AddShadowDisc(well, 3.8f, 0.34f);
        return new WellVisuals(well);
    }
}
