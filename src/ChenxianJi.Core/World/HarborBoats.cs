using System.Numerics;

namespace ChenxianJi.Core;

public sealed record HarborBoatModel(
    string Asset, string Name, float HalfLength, float HalfBeam, bool LengthAlongZ, Vector3 DeckPoint);

public sealed class HarborBoat(
    byte id, HarborBoatModel model, Vector2 center, float yaw, float scale, float wavePhase)
{
    public byte Id { get; } = id;
    public HarborBoatModel Model { get; } = model;
    public Vector2 Center { get; } = center;
    public float Yaw { get; } = yaw;
    public float Scale { get; } = scale;
    public float WavePhase { get; } = wavePhase;

    private Vector2 LocalX { get; } = new(MathF.Cos(yaw), -MathF.Sin(yaw));
    private Vector2 LocalZ { get; } = new(MathF.Sin(yaw), MathF.Cos(yaw));
    private Vector2 HullAxis => Model.LengthAlongZ ? LocalZ : LocalX;
    private float HullRadius => Model.HalfBeam * Scale;

    public Vector2 DeckPosition => Center + (LocalX * Model.DeckPoint.X + LocalZ * Model.DeckPoint.Z) * Scale;

    // Round off the bow and stern so players can move around the ends of the hull.
    private Vector2 OffsetFromHullAxis(Vector2 point)
    {
        var offset = point - Center;
        var halfAxis = Model.HalfLength * Scale - HullRadius;
        return offset - HullAxis * Math.Clamp(Vector2.Dot(offset, HullAxis), -halfAxis, halfAxis);
    }

    internal float DistanceFromHull(Vector2 point) => OffsetFromHullAxis(point).Length() - HullRadius;

    internal bool OverlapsHull(Vector2 point, float radius) =>
        OffsetFromHullAxis(point).LengthSquared() < (HullRadius + radius) * (HullRadius + radius);

    internal Vector2 PushOutsideHull(Vector2 point, float radius)
    {
        var offset = OffsetFromHullAxis(point);
        var distSq = offset.LengthSquared();
        var clearance = HullRadius + radius;
        if (distSq >= clearance * clearance) return point;
        if (distSq < 0.0000001f)
            return point + (Model.LengthAlongZ ? LocalX : LocalZ) * clearance;

        var distance = MathF.Sqrt(distSq);
        return point + offset * ((clearance - distance) / distance);
    }
}

public static class HarborBoats
{
    public const float BaseY = WorldTerrain.WaterLevel - 0.12f;
    private const float BoardingReach = 1.25f;

    private static readonly HarborBoatModel Sailboat = new(
        "tall_sailboat", "高桅帆船", 4.4f, 1.2f, true, new Vector3(0f, 1.875f, -3.25f));
    private static readonly HarborBoatModel Barge = new(
        "merchant_barge", "青篷商船", 3.225f, 1.12f, false, new Vector3(-2.05f, 0.48f, -0.12f));
    private static readonly HarborBoatModel Sampan = new(
        "canopy_boat", "乌篷轻舟", 2.265f, 0.74f, false, new Vector3(-1.38f, 0.35f, -0.22f));

    public static IReadOnlyList<HarborBoat> All { get; } =
    [
        new(1, Sailboat, new(-58.5f, 9.5f), 0.35f, 1.12f, 0.0f),
        new(2, Barge, new(-62.0f, -4.55f), 0.12f, 1.05f, 1.1f),
        new(3, Sampan, new(-55.4f, -11.1f), 0f, 1.0f, 2.0f),
        new(4, Sampan, new(-51.5f, 20.5f), -0.45f, 0.95f, 2.9f),
        new(5, Sampan, new(-34.5f, 19.8f), 0.55f, 0.95f, 3.8f),
        new(6, Sampan, new(-16.5f, 6.5f), -0.85f, 0.92f, 4.7f),
        new(7, Sampan, new(-16.0f, 13.5f), -0.60f, 0.90f, 5.4f),
        new(8, Sampan, new(-58.5f, -22.5f), 0.95f, 0.95f, 6.1f),
    ];

    public static HarborBoat? FindForBoarding(float x, float z)
    {
        var position = new Vector2(x, z);
        var nearestDistance = BoardingReach;
        HarborBoat? nearest = null;
        foreach (var boat in All)
        {
            var distance = boat.DistanceFromHull(position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = boat;
            }
        }
        return nearest;
    }
}
