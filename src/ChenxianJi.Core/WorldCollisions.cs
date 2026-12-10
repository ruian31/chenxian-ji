namespace ChenxianJi.Core;

public readonly record struct BoxCollider2D(float CenterX, float CenterZ, float HalfX, float HalfZ);
public readonly record struct CircleCollider2D(float X, float Z, float Radius);
public readonly record struct OccluderBox3D(float CenterX, float CenterZ, float HalfX, float HalfZ, float Height);

public static class WorldCollisions
{
    public const float PlayerRadius = 0.42f;

    public static readonly IReadOnlyList<BoxCollider2D> Boxes =
    [
        // =========================================================================
        // 1. NORTH WALLED CITY FORTIFICATIONS (正北古城主城: X in [-36, 36], Z in [-74, -18])
        //    South Gate opening: X in [-4.2, 4.2] at Z = -18 (8.4m grand arched gateway)
        // =========================================================================
        new(0.0f, -74.0f, 36.8f, 1.4f),     // 北城墙
        new(-36.0f, -46.0f, 1.4f, 28.8f),   // 西城墙
        new(36.0f, -46.0f, 1.4f, 28.8f),    // 东城墙
        new(-20.5f, -18.0f, 16.3f, 1.4f),   // 南城墙西段 (X: -36.8 .. -4.2)
        new(20.5f, -18.0f, 16.3f, 1.4f),    // 南城墙东段 (X: 4.2 .. 36.8)

        // =========================================================================
        // 2. NORTH WALLED CITY CENTRAL AXIS & FOUR QUARTERS (24+ city structures)
        // =========================================================================
        new(0.0f, -36.0f, 1.50f, 0.90f),    // 照灵镜台 (中轴广场)
        new(0.0f, -54.2f, 1.05f, 0.60f),    // 问心石碑 (宝塔前广场)
        new(0.0f, -62.0f, 3.60f, 3.60f),    // 城北五层八角宝塔

        // 西南坊 · 商贸坊 (X in [-33, -7], Z in [-39, -22])
        new(-12.0f, -25.5f, 2.20f, 1.50f),  // 凡居集市
        new(-26.0f, -26.0f, 3.20f, 2.20f),  // 商贸二层客楼
        new(-12.0f, -35.0f, 2.70f, 2.00f),  // 临街布庄
        new(-26.0f, -36.0f, 3.00f, 2.10f),  // 粮栈大堂
        new(-31.5f, -31.0f, 1.80f, 1.40f),  // 西角小铺

        // 东南坊 · 百工医药坊 (X in [7, 33], Z in [-39, -22])
        new(13.0f, -25.5f, 2.70f, 2.00f),   // 打铁铺
        new(26.0f, -26.0f, 2.75f, 2.10f),   // 回春药铺
        new(13.0f, -35.5f, 2.10f, 1.50f),   // 木作工棚
        new(26.0f, -36.0f, 2.75f, 2.00f),   // 染布工坊
        new(31.5f, -31.5f, 1.20f, 2.80f),   // 东坊染布晾架

        // 西北坊 · 府邸客舍坊 (X in [-33, -7], Z in [-70, -48])
        new(-25.0f, -52.0f, 3.80f, 2.60f),  // 西城重檐大宅院
        new(-12.0f, -52.0f, 3.10f, 2.20f),  // 书院楼阁
        new(-26.0f, -64.0f, 2.75f, 2.00f),  // 北院民居甲
        new(-13.0f, -64.0f, 2.75f, 2.00f),  // 北院民居乙
        new(-31.2f, -58.0f, 2.20f, 2.10f),  // 西厢别馆

        // 东北坊 · 酒肆宗祠坊 (X in [7, 33], Z in [-70, -48])
        new(13.0f, -52.0f, 3.45f, 2.50f),   // 望山酒肆 (二层楼)
        new(26.0f, -52.0f, 3.80f, 2.60f),   // 东城重檐府邸
        new(26.0f, -64.0f, 3.00f, 2.10f),   // 宗祠正堂
        new(13.0f, -64.0f, 2.75f, 2.00f),   // 东厢客馆
        new(31.2f, -58.0f, 2.20f, 1.90f),   // 东隅茶居

        // =========================================================================
        // 3. SOUTH GATE PLAZA (城门三岔枢纽广场)
        // =========================================================================
        new(-6.2f, -13.5f, 0.90f, 0.45f),   // 山门驿牌
        new(11.5f, -13.5f, 1.35f, 1.25f),   // 土地祠

        // =========================================================================
        // 4. HARBOR PENINSULA BUILDINGS (湖心半岛商港: X in [-52, -22], Z in [-12, 16])
        // =========================================================================
        new(-31.0f, -7.5f, 3.30f, 2.40f),   // 青溪驿站
        new(-42.0f, -7.5f, 3.10f, 2.20f),   // 渡口货栈
        new(-38.0f, 9.5f, 3.10f, 2.20f),    // 港湾酒楼
        new(-28.0f, 9.5f, 2.70f, 2.00f),    // 船行商铺

        // =========================================================================
        // 5. FARMLAND, WATERWHEEL, SOUTH SLOPE HAMLET & BAMBOO GROVE STRUCTURES
        // =========================================================================
        new(-3.5f, 22.0f, 2.05f, 1.40f),    // 山风茶棚
        new(15.5f, 20.5f, 2.70f, 2.00f),    // 田心农家院正屋
        new(15.5f, 28.0f, 2.50f, 1.85f),    // 田心农家院南厢
        new(23.5f, 24.0f, 1.50f, 0.80f),    // 石磨晒谷架
        new(-5.5f, 5.5f, 2.60f, 1.95f),     // 西缘农舍甲
        new(-6.5f, 34.5f, 2.60f, 1.95f),    // 西缘农舍乙
        new(45.5f, 16.0f, 2.60f, 2.10f),    // 溪畔水车磨坊
        new(-21.0f, 47.0f, 2.65f, 1.95f),   // 南坡小农院甲
        new(-14.0f, 54.5f, 2.65f, 1.95f),   // 南坡小农院乙
        new(68.0f, 60.0f, 2.20f, 1.75f),    // 竹间茅舍

        // =========================================================================
        // 6. WEST LAKE WATER BOUNDARIES (open along Peninsula, 3 Piers, Bridge ① & Bridge ②)
        // =========================================================================
        new(-62.75f, -47.25f, 25.25f, 34.75f), // 西北外湖与瀑潭 (X: -88..-37.5, Z: -82..-12.5)
        new(-24.0f, -13.15f, 13.5f, 3.35f),    // 桥①以北内湾 (X: -37.5..-10.5, Z: -16.5..-9.8)
        new(-73.1f, 18.75f, 14.9f, 31.25f),    // 码头以西深水大湖 (X: -88..-58.2, Z: -12.5..50.0)
        new(-55.2f, -11.1f, 3.0f, 1.4f),       // 北栈以北水面 (X: -58.2..-52.2, Z: -12.5..-9.7)
        new(-55.2f, -4.75f, 3.0f, 1.05f),      // 北栈与主栈间水面 (X: -58.2..-52.2, Z: -5.8..-3.7)
        new(-55.2f, 25.85f, 3.0f, 24.15f),     // 主栈以南西湖水面 (X: -58.2..-52.2, Z: 1.7..50.0)
        new(-49.7f, 33.1f, 2.5f, 16.9f),       // 钓栈以西水面 (X: -52.2..-47.2, Z: 16.2..50.0)
        new(-44.5f, 35.85f, 2.7f, 14.15f),     // 钓栈尽头以南水面 (X: -47.2..-41.8, Z: 21.7..50.0)
        new(-34.3f, 30.1f, 7.5f, 13.9f),       // 钓栈与桥②之间湖面 (X: -41.8..-26.8, Z: 16.2..44.0)
        new(-15.85f, 11.15f, 5.35f, 15.35f),   // 半岛以东内湾水面 (X: -21.2..-10.5, Z: -4.2..26.5)

        // =========================================================================
        // 7. EAST WATERFALL, STREAM & SOUTH CREEK BAY (open across Bridge ③ & Bridge ④)
        // =========================================================================
        new(67.0f, -23.0f, 21.0f, 13.0f),      // 东北宽幅大瀑布崖壁与瀑潭 (X: 46..88, Z: -36..-10)
        new(25.1f, -8.0f, 6.1f, 2.2f),         // 城东溪流西段 (X: 19.0..31.2, Z: -10.2..-5.8)
        new(46.9f, -8.0f, 9.1f, 2.2f),         // 城东溪流东段 (X: 37.8..56.0, Z: -10.2..-5.8)
        new(51.0f, 9.6f, 2.5f, 15.4f),         // 水车东岸溪流 (X: 48.5..53.5, Z: -5.8..25.0)
        new(47.0f, 29.5f, 5.0f, 4.5f),         // 桥④上游弯道水面 (X: 42.0..52.0, Z: 25.0..34.0)
        new(29.5f, 40.75f, 5.5f, 3.75f),       // 桥④下游溪流 (X: 24.0..35.0, Z: 37.0..44.5)
        new(19.0f, 53.25f, 7.0f, 8.75f),       // 南溪水湾 / 凡居荷塘水面 (X: 12.0..26.0, Z: 44.5..62.0)
        new(21.0f, 69.0f, 5.0f, 7.0f),         // 南溪出口 (X: 16.0..26.0, Z: 62.0..76.0)

        // =========================================================================
        // 8. OUTER BASIN CLIFF BOUNDARIES (Northeast Arch Cliff & Far NW Ridge)
        // =========================================================================
        new(64.0f, -59.0f, 24.0f, 23.0f),      // 东北天生桥与崖顶高亭山崖 (X: 40..88, Z: -82..-36)
    ];

    public static readonly IReadOnlyList<CircleCollider2D> Circles =
    [
        // City inner landmarks (well, bell/drum pavilions flanking Pagoda, blossom trees)
        new(19.5f, -31.5f, 1.25f),  // 辘轳古井
        new(-7.8f, -59.0f, 1.55f),  // 宝塔西钟亭
        new(7.8f, -59.0f, 1.55f),   // 宝塔东鼓亭
        new(-19.0f, -31.0f, 0.90f), // 城内粉桃①
        new(-19.0f, -58.0f, 0.90f), // 城内粉桃②
        new(19.0f, -58.0f, 0.90f),  // 城内粉桃③
        new(-7.0f, -21.5f, 0.85f),  // 城内粉桃④
        new(7.0f, -21.5f, 0.85f),   // 城内粉桃⑤
        new(19.5f, -43.5f, 0.90f),  // 城内粉桃⑥

        // Plaza wishing tree & Bamboo pavilion
        new(15.2f, -13.8f, 1.15f),  // 城门古树
        new(60.0f, 48.0f, 2.05f),   // 东南竹林凉亭 (十里长亭)

        // Residents (11 ancient villagers placed across City, Plaza, Harbor, Farmland & South Hamlet)
        new(-9.0f, -25.5f, 0.42f),  // 钱掌柜
        new(-6.5f, 22.0f, 0.42f),   // 柳婶
        new(1.5f, 12.0f, 0.42f),    // 老周
        new(9.5f, -25.5f, 0.42f),   // 陈铁山
        new(22.0f, -26.5f, 0.42f),  // 苏白术
        new(8.6f, -52.0f, 0.42f),   // 杜三娘
        new(-15.5f, 49.0f, 0.42f),  // 林阿婆
        new(14.2f, -12.5f, 0.42f),  // 白先生
        new(-29.5f, -3.5f, 0.42f),  // 陆驿丞
        new(-49.5f, -1.0f, 0.42f),  // 沈船老大
        new(-44.5f, 14.2f, 0.42f),  // 顾青舟
    ];

    // 幽翠灵林 obstacles (unchanged)
    public static readonly IReadOnlyList<CircleCollider2D> WildsCircles =
    [
        new(-14.0f, 9.0f, 0.92f), new(14.0f, 9.0f, 0.90f),
        new(-14.5f, -1.0f, 0.96f), new(14.8f, -1.5f, 0.88f),
        new(-13.5f, -13.0f, 1.00f), new(14.2f, -16.0f, 0.92f),
        new(-6.2f, 6.2f, 0.72f), new(6.5f, 6.4f, 0.76f),
        new(-5.8f, -4.5f, 0.68f), new(5.8f, -5.2f, 0.72f),
        new(-3.5f, 8.2f, 0.30f), new(3.5f, 8.2f, 0.30f),
        new(-4.5f, -13.5f, 0.30f), new(4.5f, -13.5f, 0.30f),
    ];

    /// <summary>
    /// 3D roof/wall/canopy occluders used by the camera auto-orbit system to detect when the player
    /// is hidden behind tall city walls, the Grand Pagoda, inns, or harbor warehouses.
    /// </summary>
    public static readonly IReadOnlyList<OccluderBox3D> SanctuaryOccluders =
    [
        // City walls & South Gate Tower
        new(-20.5f, -18.0f, 16.4f, 1.6f, 6.4f),  // 南城墙西段
        new(20.5f, -18.0f, 16.4f, 1.6f, 6.4f),   // 南城墙东段
        new(0.0f, -18.0f, 5.2f, 2.2f, 11.5f),    // 宏伟南城门楼
        new(0.0f, -62.0f, 4.2f, 4.2f, 20.0f),    // 城北五层八角宝塔

        // City Four Quarters tall buildings
        new(-26.0f, -26.0f, 3.5f, 2.5f, 6.8f),   // 商贸二层客楼
        new(-26.0f, -36.0f, 3.2f, 2.3f, 5.2f),   // 粮栈大堂
        new(13.0f, -25.5f, 2.9f, 2.2f, 4.8f),    // 打铁铺
        new(26.0f, -26.0f, 2.9f, 2.3f, 4.8f),    // 回春药铺
        new(-25.0f, -52.0f, 4.0f, 2.8f, 7.6f),   // 西城重檐大宅院
        new(-12.0f, -52.0f, 3.4f, 2.5f, 7.2f),   // 书院楼阁
        new(13.0f, -52.0f, 3.65f, 2.75f, 7.8f),  // 望山酒肆 (二层楼)
        new(26.0f, -52.0f, 4.0f, 2.8f, 7.6f),    // 东城重檐府邸
        new(26.0f, -64.0f, 3.2f, 2.3f, 5.4f),    // 宗祠正堂

        // Harbor Peninsula buildings
        new(-31.0f, -7.5f, 3.5f, 2.6f, 5.4f),    // 青溪驿站
        new(-42.0f, -7.5f, 3.3f, 2.4f, 5.0f),    // 渡口货栈
        new(-38.0f, 9.5f, 3.4f, 2.5f, 6.8f),     // 港湾酒楼
        new(-28.0f, 9.5f, 2.9f, 2.2f, 4.8f),     // 船行商铺

        // Farmland, Mill & Bamboo Pavilion
        new(15.5f, 20.5f, 2.9f, 2.2f, 4.6f),     // 田心农家院
        new(45.5f, 16.0f, 2.8f, 2.3f, 4.8f),     // 溪畔水车磨坊
        new(60.0f, 48.0f, 2.4f, 2.4f, 5.2f),     // 东南竹林凉亭
    ];

    public const float DefaultCamHorizontalDist = 22.4722f; // sqrt(8^2 + 21^2)
    public const float DefaultCamHeight = 17.0f;

    public static bool IsCameraOccluded(
        float playerX,
        float playerZ,
        float camYaw,
        float camExtraHeight = 0f,
        ZoneId zone = ZoneId.Sanctuary,
        float margin = 0.25f)
    {
        if (zone != ZoneId.Sanctuary) return false;

        var dirX = MathF.Sin(camYaw) * DefaultCamHorizontalDist;
        var dirY = DefaultCamHeight + camExtraHeight;
        var dirZ = MathF.Cos(camYaw) * DefaultCamHorizontalDist;

        var groundY = WorldTerrain.GetGroundHeight(playerX, playerZ, zone);
        var rayOx = playerX;
        var rayOy = groundY + 1.15f;
        var rayOz = playerZ;

        foreach (var box in SanctuaryOccluders)
        {
            var boxBaseY = WorldTerrain.GetGroundHeight(box.CenterX, box.CenterZ, zone);
            if (RayHitsBox3D(
                rayOx, rayOy, rayOz,
                dirX, dirY, dirZ,
                box.CenterX - box.HalfX - margin, box.CenterX + box.HalfX + margin,
                boxBaseY, boxBaseY + box.Height + margin * 0.5f,
                box.CenterZ - box.HalfZ - margin, box.CenterZ + box.HalfZ + margin))
            {
                return true;
            }
        }
        return false;
    }

    public static (float Yaw, float ExtraHeight, bool FoundClear) FindBestClearCameraYaw(
        float playerX,
        float playerZ,
        float currentYaw,
        ZoneId zone = ZoneId.Sanctuary)
    {
        float[] offsetsDeg = [0f, 35f, -35f, 65f, -65f, 95f, -95f, 130f, -130f, 165f, -165f, 180f];
        foreach (var deg in offsetsDeg)
        {
            var cand = NormalizeAngle(currentYaw + deg * (MathF.PI / 180f));
            if (!IsCameraOccluded(playerX, playerZ, cand, 0f, zone, margin: 0.35f))
                return (cand, 0f, true);
        }

        const float liftHeight = 9.0f;
        foreach (var deg in offsetsDeg)
        {
            var cand = NormalizeAngle(currentYaw + deg * (MathF.PI / 180f));
            if (!IsCameraOccluded(playerX, playerZ, cand, liftHeight, zone, margin: 0.20f))
                return (cand, liftHeight, true);
        }

        return (currentYaw, liftHeight, false);
    }

    public static float NormalizeAngle(float rad)
    {
        while (rad > MathF.PI) rad -= MathF.PI * 2f;
        while (rad < -MathF.PI) rad += MathF.PI * 2f;
        return rad;
    }

    private static bool RayHitsBox3D(
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        float minX, float maxX,
        float minY, float maxY,
        float minZ, float maxZ)
    {
        var tMin = 0.01f;
        var tMax = 1.0f;

        if (!Slab(ox, dx, minX, maxX, ref tMin, ref tMax)) return false;
        if (!Slab(oy, dy, minY, maxY, ref tMin, ref tMax)) return false;
        if (!Slab(oz, dz, minZ, maxZ, ref tMin, ref tMax)) return false;
        return tMax >= tMin;
    }

    private static bool Slab(float o, float d, float minV, float maxV, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(d) < 1e-6f)
            return o >= minV && o <= maxV;

        var inv = 1f / d;
        var t1 = (minV - o) * inv;
        var t2 = (maxV - o) * inv;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = MathF.Max(tMin, t1);
        tMax = MathF.Min(tMax, t2);
        return tMin <= tMax;
    }

    public static (float X, float Z) ResolvePosition(float x, float z, float radius = PlayerRadius)
        => ResolvePosition(x, z, ZoneId.Sanctuary, radius);

    public static (float X, float Z) ResolvePosition(float x, float z, ZoneId zone, float radius = PlayerRadius)
    {
        var halfX = zone == ZoneId.Wilds ? CombatRules.WildsHalfExtentX : CombatRules.WorldHalfExtentX;
        var minZ = zone == ZoneId.Wilds ? CombatRules.WildsMinZ : CombatRules.WorldMinZ;
        var maxZ = zone == ZoneId.Wilds ? CombatRules.WildsMaxZ : CombatRules.WorldMaxZ;

        x = Math.Clamp(x, -halfX + radius, halfX - radius);
        z = Math.Clamp(z, minZ + radius, maxZ - radius);

        var boxes = zone == ZoneId.Wilds ? Array.Empty<BoxCollider2D>() : (IReadOnlyList<BoxCollider2D>)Boxes;
        var circles = zone == ZoneId.Wilds ? WildsCircles : Circles;

        for (int iter = 0; iter < 3; iter++)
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
