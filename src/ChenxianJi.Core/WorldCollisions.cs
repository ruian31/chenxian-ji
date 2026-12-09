namespace ChenxianJi.Core;

public readonly record struct BoxCollider2D(float CenterX, float CenterZ, float HalfX, float HalfZ);
public readonly record struct CircleCollider2D(float X, float Z, float Radius);

public static class WorldCollisions
{
    public const float PlayerRadius = 0.42f;

    public static readonly IReadOnlyList<BoxCollider2D> Boxes =
    [
        // Mountain stream & embankments (open only across the stone bridge x in [-2.2, 2.2])
        new(-14.5f, 2.2f, 12.1f, 1.95f),
        new(14.5f, 2.2f, 12.1f, 1.95f),

        // Northern pavilions & awakening stele
        new(-12.2f, -7.2f, 3.55f, 2.55f),
        new(12.2f, -7.2f, 3.55f, 2.55f),
        new(0.0f, -9.1f, 0.98f, 0.56f),

        // Southern mortal pavilions
        new(-14.8f, 5.6f, 3.05f, 2.05f),
        new(15.0f, 5.6f, 3.05f, 2.05f),

        // Mortal quarter stalls, notice board, spirit mirror & rice-field north/south fences
        new(-3.4f, 6.2f, 0.92f, 0.42f),     // 山门驿牌
        new(10.2f, 8.8f, 2.05f, 1.40f),     // 凡居集市
        new(10.6f, 14.8f, 2.05f, 1.40f),    // 木作工棚
        new(11.4f, 20.0f, 2.05f, 1.40f),    // 山风茶棚
        new(0.0f, 17.2f, 1.52f, 0.94f),     // 照灵镜台
        new(-10.5f, 7.5f, 3.85f, 0.16f),    // 稻田北栅栏
        new(-10.5f, 13.5f, 3.85f, 0.16f),   // 稻田南栅栏
    ];

    public static readonly IReadOnlyList<CircleCollider2D> Circles =
    [
        // Lotus pond water body (players stand along shore/pier to fish without walking on water)
        new(-7.2f, 18.0f, 2.95f),

        // Residents
        new(7.8f, 8.4f, 0.42f),    // 钱掌柜
        new(9.2f, 19.6f, 0.42f),   // 柳婶
        new(-5.8f, 11.4f, 0.42f),  // 老周

        // Pine trunks
        new(-18.5f, -13.5f, 0.55f), new(-14.5f, -17.5f, 0.55f), new(-8.5f, -18.5f, 0.55f),
        new(8.5f, -18.5f, 0.55f), new(15.5f, -14.5f, 0.55f), new(19.0f, -10.5f, 0.55f),
        new(-18.2f, -1.8f, 0.55f), new(18.2f, -1.8f, 0.55f),
        new(-18.5f, 11.5f, 0.55f), new(-16.5f, 19.2f, 0.55f), new(18.5f, 11.2f, 0.55f),
        new(17.5f, 20.8f, 0.55f), new(-12.5f, 22.8f, 0.55f), new(5.5f, 23.0f, 0.55f),
    ];

    // 幽翠灵林 obstacles matching xuejin-wendao/src/regions/wilds-world.js
    public static readonly IReadOnlyList<CircleCollider2D> WildsCircles =
    [
        // Emerald spirit pine trunks
        new(-14.0f, 9.0f, 0.92f), new(14.0f, 9.0f, 0.90f),
        new(-14.5f, -1.0f, 0.96f), new(14.8f, -1.5f, 0.88f),
        new(-13.5f, -13.0f, 1.00f), new(14.2f, -16.0f, 0.92f),
        new(-6.2f, 6.2f, 0.72f), new(6.5f, 6.4f, 0.76f),
        new(-5.8f, -4.5f, 0.68f), new(5.8f, -5.2f, 0.72f),

        // Lantern stands
        new(-3.5f, 8.2f, 0.30f), new(3.5f, 8.2f, 0.30f),
        new(-4.5f, -13.5f, 0.30f), new(4.5f, -13.5f, 0.30f),
    ];

    public static (float X, float Z) ResolvePosition(float x, float z, float radius = PlayerRadius)
        => ResolvePosition(x, z, ZoneId.Sanctuary, radius);

    /// <summary>
    /// Resolves sliding 2D circle-vs-AABB and circle-vs-circle collisions for the active zone.
    /// </summary>
    public static (float X, float Z) ResolvePosition(float x, float z, ZoneId zone, float radius = PlayerRadius)
    {
        var halfX = zone == ZoneId.Wilds ? CombatRules.WildsHalfExtentX : CombatRules.WorldHalfExtentX;
        var minZ = zone == ZoneId.Wilds ? CombatRules.WildsMinZ : CombatRules.WorldMinZ;
        var maxZ = zone == ZoneId.Wilds ? CombatRules.WildsMaxZ : CombatRules.WorldMaxZ;

        x = Math.Clamp(x, -halfX + radius, halfX - radius);
        z = Math.Clamp(z, minZ + radius, maxZ - radius);

        var boxes = zone == ZoneId.Wilds ? Array.Empty<BoxCollider2D>() : (IReadOnlyList<BoxCollider2D>)Boxes;
        var circles = zone == ZoneId.Wilds ? WildsCircles : Circles;

        for (int iter = 0; iter < 2; iter++)
        {
            foreach (var b in boxes)
            {
                var closestX = Math.Clamp(x, b.CenterX - b.HalfX, b.CenterX + b.HalfX);
                var closestZ = Math.Clamp(z, b.CenterZ - b.HalfZ, b.CenterZ + b.HalfZ);
                var dx = x - closestX;
                var dz = z - closestZ;
                var distSq = dx * dx + dz * dz;

                if (distSq < radius * radius)
                {
                    if (distSq > 0.00001f)
                    {
                        var dist = MathF.Sqrt(distSq);
                        var push = radius - dist;
                        x += (dx / dist) * push;
                        z += (dz / dist) * push;
                    }
                    else
                    {
                        var penX = b.HalfX + radius - MathF.Abs(x - b.CenterX);
                        var penZ = b.HalfZ + radius - MathF.Abs(z - b.CenterZ);
                        if (penX < penZ)
                            x += x >= b.CenterX ? penX : -penX;
                        else
                            z += z >= b.CenterZ ? penZ : -penZ;
                    }
                }
            }

            foreach (var c in circles)
            {
                var dx = x - c.X;
                var dz = z - c.Z;
                var minDist = radius + c.Radius;
                var distSq = dx * dx + dz * dz;
                if (distSq < minDist * minDist)
                {
                    if (distSq > 0.00001f)
                    {
                        var dist = MathF.Sqrt(distSq);
                        var push = minDist - dist;
                        x += (dx / dist) * push;
                        z += (dz / dist) * push;
                    }
                    else
                    {
                        z += minDist;
                    }
                }
            }
        }

        x = Math.Clamp(x, -halfX + radius, halfX - radius);
        z = Math.Clamp(z, minZ + radius, maxZ - radius);
        return (x, z);
    }
}
