namespace ChenxianJi.Core;

public readonly record struct BoxCollider2D(float CenterX, float CenterZ, float HalfX, float HalfZ);
public readonly record struct CircleCollider2D(float X, float Z, float Radius);
public readonly record struct OccluderBox3D(float CenterX, float CenterZ, float HalfX, float HalfZ, float Height);

public static class WorldCollisions
{
    public const float PlayerRadius = 0.42f;

    public static readonly IReadOnlyList<BoxCollider2D> Boxes =
    [
        // Mountain stream & embankments across full expanded valley (open only across stone bridge x in [-2.4, 2.4])
        new(-20.4f, 2.2f, 18.0f, 1.95f),
        new(20.4f, 2.2f, 18.0f, 1.95f),

        // Northern cliff bounds keeping the upper cultivator plaza framed within X in [-24, 24]
        new(-30.5f, -11.0f, 6.5f, 11.2f),
        new(30.5f, -11.0f, 6.5f, 11.2f),

        // Northern pavilions & awakening stele
        new(-12.2f, -7.2f, 3.55f, 2.55f),
        new(12.2f, -7.2f, 3.55f, 2.55f),
        new(0.0f, -9.1f, 0.98f, 0.56f),

        // Southern core mortal pavilions
        new(-14.8f, 5.6f, 3.05f, 2.05f),
        new(15.0f, 5.6f, 3.05f, 2.05f),

        // Core mortal quarter stalls, notice board, spirit mirror & rice-field north/south fences
        new(-3.4f, 6.2f, 0.92f, 0.42f),     // 山门驿牌
        new(10.2f, 8.8f, 2.05f, 1.40f),     // 凡居集市
        new(10.6f, 14.8f, 2.05f, 1.40f),    // 木作工棚
        new(11.4f, 20.0f, 2.05f, 1.40f),    // 山风茶棚
        new(0.0f, 17.2f, 1.52f, 0.94f),     // 照灵镜台
        new(-10.5f, 7.5f, 3.85f, 0.16f),    // 稻田北栅栏
        new(-10.5f, 13.5f, 3.85f, 0.16f),   // 稻田南栅栏

        // Expanded East Ancient Commercial Street (古坊商街)
        new(23.5f, 13.5f, 2.68f, 1.98f),    // 打铁铺
        new(23.8f, 21.2f, 2.74f, 2.12f),    // 回春药铺
        new(22.8f, 30.8f, 3.45f, 2.55f),    // 望山酒肆
        new(24.45f, 34.35f, 0.85f, 0.95f),  // 酒肆露天木桌长凳
        new(30.2f, 25.5f, 1.25f, 3.10f),    // 古坊染布晾架
        new(16.6f, 25.2f, 1.15f, 0.72f),    // 东街独轮运粮车
        new(19.2f, 8.2f, 1.15f, 0.72f),     // 粮栈旁运粮车

        // Expanded Central Village Square & South Paifang Archway (村中广场与村口牌坊)
        new(7.75f, 27.8f, 1.65f, 0.75f),    // 石磨晒谷架
        new(-3.35f, 38.6f, 1.10f, 0.52f),   // 凡居古坊牌坊西柱
        new(3.35f, 38.6f, 1.10f, 0.52f),    // 凡居古坊牌坊东柱

        // Expanded West Agricultural Hamlet & Courtyard Cottages (西侧农桑与民居院落)
        new(-21.8f, 4.9f, 1.15f, 1.45f),    // 溪畔木水车与引水槽
        new(-24.2f, 23.2f, 2.74f, 1.98f),   // 西北院青瓦白墙民居
        new(-29.8f, 29.8f, 2.78f, 2.15f),   // 西院青瓦白墙民居
        new(-20.8f, 33.0f, 2.74f, 1.98f),   // 西南院青瓦白墙民居
        new(-27.2f, 26.8f, 0.95f, 0.68f),   // 西院独轮车
        new(-30.5f, 13.4f, 0.22f, 6.20f),   // 西畦梯田竹篱笆
        new(-28.4f, 23.6f, 1.80f, 0.24f),   // 西北院竹篱笆
        new(-25.8f, 34.4f, 2.10f, 0.24f),   // 西南院竹篱笆
        new(-17.8f, 29.8f, 0.24f, 1.70f),   // 东侧院墙竹篱笆
        new(-28.6f, 32.8f, 0.62f, 0.52f),   // 西院柴火垛
        new(-18.2f, 24.4f, 0.62f, 0.52f),   // 院边柴火垛

        // Southwest Earth God Shrine (土地祠)
        new(-11.8f, 34.4f, 1.32f, 1.25f),   // 土地祠

        // South Ancient Road & Qingxi Ferry Dock (牌坊外 · 青溪渡口与驿道)
        new(4.6f, 42.6f, 0.78f, 0.56f),     // 古道里程石碑
        new(-16.2f, 49.0f, 3.35f, 2.55f),   // 青溪驿站
        new(-9.2f, 53.8f, 1.75f, 0.95f),    // 古风青篷马车
        new(-24.8f, 55.6f, 2.05f, 2.05f),   // 十里长亭
        new(15.8f, 50.0f, 3.15f, 2.25f),    // 渡口货栈
        new(22.2f, 54.4f, 1.15f, 0.72f),    // 渡口运货独轮车
        new(26.4f, 51.2f, 1.15f, 0.72f),    // 东岸货车

        // Southern Qingxi Riverbay water boundary (Z >= 60.2), open ONLY along:
        //  - West Fishing Pier: X in [-17.0, -14.0], Z up to 64.4
        //  - Main Ferry Pier:   X in [-2.0, 2.0],   Z up to 66.0
        new(-28.0f, 68.1f, 11.0f, 7.9f),    // 极西江湾水面
        new(-15.5f, 70.2f, 1.5f, 5.8f),     // 江湾钓栈尽头水面
        new(-8.0f, 68.1f, 6.0f, 7.9f),      // 钓栈与主码头之间水面
        new(0.0f, 71.0f, 2.0f, 5.0f),       // 主木栈码头尽头水面
        new(20.5f, 68.1f, 18.5f, 7.9f),     // 东侧江湾与商船停泊水面
    ];

    public static readonly IReadOnlyList<CircleCollider2D> Circles =
    [
        // Lotus pond water body (players stand along shore/pier to fish without walking on water)
        new(-7.2f, 18.0f, 2.95f),
        // Lakeside lotus viewing pavilion (观荷六角亭)
        new(-11.8f, 20.4f, 1.55f),
        // Ancient stone well (辘轳古井) & stone mill (石磨)
        new(-3.8f, 26.8f, 1.25f),
        new(4.75f, 27.8f, 1.00f),
        // Ancient wishing ginkgo tree (红绸祈愿古树)
        new(-8.0f, 33.4f, 1.25f),
        // Conical straw haystacks (稻草垛) & scarecrow (稻草人)
        new(-31.6f, 24.5f, 0.78f), new(-32.4f, 26.8f, 0.70f),
        new(-24.6f, 36.2f, 0.76f), new(12.8f, 28.4f, 0.72f),
        new(-19.8f, 12.9f, 0.42f),

        // Residents (11 ancient villagers: 8 in village + 3 along south road & dock)
        new(7.8f, 8.4f, 0.42f),     // 钱掌柜
        new(9.2f, 19.6f, 0.42f),    // 柳婶
        new(-5.8f, 11.4f, 0.42f),   // 老周
        new(20.4f, 15.0f, 0.42f),   // 陈铁山
        new(21.2f, 24.4f, 0.42f),   // 苏白术
        new(19.0f, 34.4f, 0.42f),   // 杜三娘
        new(-21.4f, 26.8f, 0.42f),  // 林阿婆
        new(-6.4f, 36.2f, 0.42f),   // 白先生
        new(-11.8f, 50.8f, 0.42f),  // 陆驿丞
        new(11.4f, 52.6f, 0.42f),   // 沈船老大
        new(4.8f, 58.6f, 0.42f),    // 顾青舟

        // North snow pines
        new(-18.5f, -13.5f, 0.55f), new(-14.5f, -17.5f, 0.55f), new(-8.5f, -18.5f, 0.55f),
        new(8.5f, -18.5f, 0.55f), new(15.5f, -14.5f, 0.55f), new(19.0f, -10.5f, 0.55f),
        new(-18.2f, -1.8f, 0.55f), new(18.2f, -1.8f, 0.55f),

        // South & perimeter ancient scholar pines (flanking ancient village + south road & riverbanks)
        new(-32.5f, 8.2f, 0.58f), new(-33.2f, 18.5f, 0.58f), new(-33.0f, 36.2f, 0.58f),
        new(-25.5f, 40.5f, 0.58f), new(-14.5f, 41.2f, 0.58f),
        new(16.2f, 40.8f, 0.58f), new(26.5f, 39.8f, 0.58f),
        new(32.5f, 33.5f, 0.58f), new(33.2f, 19.2f, 0.58f), new(31.8f, 9.5f, 0.58f),
        new(14.2f, 34.5f, 0.55f), new(-16.2f, 18.8f, 0.55f),
        // South ancient road & Qingxi riverbay pines
        new(-31.8f, 47.5f, 0.58f), new(-32.6f, 56.8f, 0.58f), new(-8.2f, 44.6f, 0.56f),
        new(8.6f, 44.8f, 0.56f), new(28.5f, 46.2f, 0.58f), new(32.2f, 56.2f, 0.58f),
        new(21.6f, 58.2f, 0.55f), new(-20.2f, 57.6f, 0.55f),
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

    /// <summary>
    /// 3D roof/wall/canopy occluders used by the camera auto-orbit system to detect when the player
    /// is hidden behind a building or tall structure.
    /// </summary>
    public static readonly IReadOnlyList<OccluderBox3D> SanctuaryOccluders =
    [
        // Northern pavilions & awakening stele
        new(-12.2f, -7.2f, 3.85f, 2.85f, 5.6f),
        new(12.2f, -7.2f, 3.85f, 2.85f, 5.6f),
        new(0.0f, -9.1f, 0.90f, 0.50f, 3.0f),

        // Core mortal pavilions & stalls
        new(-14.8f, 5.6f, 3.40f, 2.40f, 5.2f),   // 山门客舍
        new(15.0f, 5.6f, 3.40f, 2.40f, 5.2f),    // 粮栈
        new(10.2f, 8.8f, 2.40f, 1.75f, 3.8f),    // 凡居集市
        new(10.6f, 14.8f, 2.40f, 1.75f, 3.8f),   // 木作工棚
        new(11.4f, 20.0f, 2.40f, 1.75f, 3.8f),   // 山风茶棚
        new(0.0f, 17.2f, 1.40f, 0.80f, 3.1f),    // 照灵镜

        // Expanded East Ancient Commercial Street
        new(23.5f, 13.5f, 2.85f, 2.15f, 4.6f),   // 打铁铺
        new(23.8f, 21.2f, 2.90f, 2.25f, 4.5f),   // 回春药铺
        new(22.8f, 30.8f, 3.65f, 2.75f, 7.4f),   // 望山酒肆 (二层楼)
        new(30.2f, 25.5f, 1.30f, 3.00f, 2.7f),   // 古坊染布晾架

        // South Paifang Archway
        new(0.0f, 38.6f, 4.60f, 1.10f, 6.6f),    // 凡居古坊牌坊

        // West Cottages, Pavilion, Shrine & Wishing Tree
        new(-24.2f, 23.2f, 2.90f, 2.15f, 4.4f),  // 西北院民居
        new(-29.8f, 29.8f, 3.00f, 2.25f, 4.4f),  // 西院民居
        new(-20.8f, 33.0f, 2.90f, 2.15f, 4.4f),  // 西南院民居
        new(-11.8f, 20.4f, 2.05f, 2.05f, 4.6f),  // 观荷六角亭
        new(-11.8f, 34.4f, 1.35f, 1.25f, 2.8f),  // 土地祠
        new(-8.0f, 33.4f, 2.40f, 2.40f, 5.2f),   // 红绸祈愿古树

        // South Ancient Road & Qingxi Ferry Dock Occluders
        new(-16.2f, 49.0f, 3.50f, 2.75f, 5.0f),  // 青溪驿站
        new(-24.8f, 55.6f, 2.35f, 2.35f, 5.1f),  // 十里长亭
        new(15.8f, 50.0f, 3.30f, 2.40f, 4.7f),   // 渡口货栈
        new(-9.2f, 53.8f, 1.85f, 1.05f, 2.4f),   // 古风青篷马车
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

        // Check ray from player torso (Y=1.15) toward orthographic camera direction
        var rayOx = playerX;
        var rayOy = 1.15f;
        var rayOz = playerZ;

        foreach (var box in SanctuaryOccluders)
        {
            if (RayHitsBox3D(
                rayOx, rayOy, rayOz,
                dirX, dirY, dirZ,
                box.CenterX - box.HalfX - margin, box.CenterX + box.HalfX + margin,
                0f, box.Height + margin * 0.5f,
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
        // Search symmetrically in increasing angular steps so we pick the minimal turn needed
        float[] offsetsDeg = [0f, 35f, -35f, 65f, -65f, 95f, -95f, 130f, -130f, 165f, -165f, 180f];
        foreach (var deg in offsetsDeg)
        {
            var cand = NormalizeAngle(currentYaw + deg * (MathF.PI / 180f));
            if (!IsCameraOccluded(playerX, playerZ, cand, 0f, zone, margin: 0.35f))
                return (cand, 0f, true);
        }

        // If tightly boxed between two tall buildings, lift camera steeper overhead as well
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
