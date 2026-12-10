namespace ChenxianJi.Core;

/// <summary>
/// Pure-math deterministic terrain heightfield shared by server logic, collision/camera systems,
/// and the Godot 3D client mesh & actor placement for the Mortal Basin ("一城·一港·一湖·一田园·双瀑奇观").
/// </summary>
public static class WorldTerrain
{
    public const float WaterLevel = -0.35f;
    public const float CityGroundY = 1.20f;
    public const float PlazaGroundY = 0.95f;
    public const float HarborGroundY = 0.75f;
    public const float PierDeckY = 0.45f;
    public const float FarmlandGroundY = 0.28f;

    /// <summary>
    /// Returns the walkable surface Y elevation at world coordinates (x, z).
    /// Wilds remains flat at Y = 0.
    /// </summary>
    public static float GetGroundHeight(float x, float z, ZoneId zone = ZoneId.Sanctuary)
    {
        if (zone != ZoneId.Sanctuary)
            return 0f;

        // 1. Bridge ①: City-Harbor Stone Arch Bridge (X in [-22, -10], Z in [-10.2, -3.8])
        if (x >= -22.5f && x <= -9.5f && z >= -10.2f && z <= -3.8f)
        {
            var t = Math.Clamp((x - (-22f)) / 12f, 0f, 1f);
            var baseY = Lerp(HarborGroundY, PlazaGroundY, t);
            var arch = MathF.Sin(t * MathF.PI) * 1.15f;
            return baseY + arch;
        }

        // 2. Bridge ②: South Harbor Long Stone Bridge (X in [-27.2, -20.8], Z in [15.5, 28.5])
        if (x >= -27.2f && x <= -20.8f && z >= 15.5f && z <= 28.5f)
        {
            var t = Math.Clamp((z - 16f) / 12f, 0f, 1f);
            var baseY = Lerp(HarborGroundY, 0.34f, t);
            var arch = MathF.Sin(t * MathF.PI) * 1.05f;
            return baseY + arch;
        }

        // 3. Bridge ③: East City Stream Bridge (X in [31.0, 38.0], Z in [-12.0, -4.0])
        if (x >= 31.0f && x <= 38.0f && z >= -12.0f && z <= -4.0f)
        {
            var t = Math.Clamp((z - (-11.5f)) / 7.0f, 0f, 1f);
            var baseY = Lerp(0.95f, FarmlandGroundY, t);
            var arch = MathF.Sin(t * MathF.PI) * 0.92f;
            return baseY + arch;
        }

        // 4. Bridge ④: South Field Stone Arch Bridge (X in [34.5, 41.5], Z in [34.0, 43.0])
        if (x >= 34.5f && x <= 41.5f && z >= 34.0f && z <= 43.0f)
        {
            var t = Math.Clamp((z - 34.5f) / 8.0f, 0f, 1f);
            var baseY = Lerp(FarmlandGroundY, 0.80f, t);
            var arch = MathF.Sin(t * MathF.PI) * 1.05f;
            return baseY + arch;
        }

        // 5. Harbor Peninsula & Wooden Piers (X in [-59, -21], Z in [-13, 22])
        if (x >= -59f && x <= -21.5f && z >= -13f && z <= 22f)
        {
            // Wooden piers extending west (X < -51.5) or south (Z > 15.5) step down gently
            if (x < -51.2f)
            {
                var pt = SmoothStep(-51.2f, -52.6f, x);
                return Lerp(HarborGroundY, PierDeckY, pt);
            }
            if (z > 15.5f && x >= -48f && x <= -41f)
            {
                var pt = SmoothStep(15.5f, 17.0f, z);
                return Lerp(HarborGroundY, PierDeckY, pt);
            }
            return HarborGroundY;
        }

        // 6. North Walled City Plateau (X in [-38, 38], Z <= -16) & South Gate Apron (Z in [-16, -2])
        if (x >= -38.5f && x <= 38.5f && z <= -2f)
        {
            if (z <= -17f)
            {
                // Subtle imperial terrace lift around the North Grand Pagoda (0, -62)
                var pagodaDist = MathF.Sqrt(x * x + (z + 62f) * (z + 62f));
                var pagodaLift = (1f - SmoothStep(7f, 14f, pagodaDist)) * 0.45f;
                return CityGroundY + pagodaLift;
            }
            if (z <= -10f)
            {
                var t = SmoothStep(-17f, -10f, z);
                return Lerp(CityGroundY, PlazaGroundY, t);
            }
            var rampT = SmoothStep(-10f, -2f, z);
            return Lerp(PlazaGroundY, FarmlandGroundY, rampT);
        }

        // 7. Southwest Mountain Staircase Trail (X <= -24, Z >= 44)
        if (x <= -24f && z >= 44f)
        {
            // Rises smoothly along the SW diagonal ridge toward (-76, 66)
            var along = Math.Clamp(((-24f - x) * 0.85f + (z - 46f) * 0.55f) / 56f, 0f, 1f);
            var stairSlope = SmoothStep(0f, 1f, along) * 8.2f;
            return 0.34f + stairSlope;
        }

        // 8. Southeast Bamboo Grove Foothills (X >= 36, Z >= 34)
        if (x >= 36f && z >= 34f)
        {
            var bx = SmoothStep(36f, 74f, x);
            var bz = SmoothStep(34f, 66f, z);
            var hill = (bx * 0.65f + bz * 0.55f) * 1.45f;
            return 0.62f + hill;
        }

        // 9. Farmland & Lakeside South Road subtle undulating micro-relief
        var subtle = MathF.Sin(x * 0.06f) * MathF.Cos(z * 0.07f) * 0.05f;
        return FarmlandGroundY + subtle;
    }

    /// <summary>
    /// Helper returning whether (x, z) lies inside the playable West Lake / Stream water surface
    /// (used for terrain mesh depression & shoreline styling).
    /// </summary>
    public static bool IsWaterSurface(float x, float z)
    {
        // West Lake outer basin (excluding Harbor Peninsula and Bridges ① & ②)
        bool inPeninsula = x >= -52.2f && x <= -21.8f && z >= -12.2f && z <= 16.2f;
        bool onBridge1 = x >= -22.5f && x <= -9.5f && z >= -9.8f && z <= -4.2f;
        bool onBridge2 = x >= -26.8f && x <= -21.2f && z >= 15.5f && z <= 28.0f;

        if (!inPeninsula && !onBridge1 && !onBridge2)
        {
            if (x <= -37.5f && z <= -12.2f) return true;
            if (x <= -52.2f && z >= -12.2f && z <= 48.0f) return true;
            if (x >= -52.2f && x <= -26.8f && z >= 16.2f && z <= 44.0f) return true;
            if (x >= -21.2f && x <= -10.8f && z >= -4.2f && z <= 26.2f) return true;
            if (x >= -37.5f && x <= -10.8f && z >= -16.5f && z <= -9.8f) return true;
        }

        // East Waterfall Plunge Pool & Stream (excluding Bridges ③ & ④)
        bool onBridge3 = x >= 31.2f && x <= 37.8f && z >= -11.0f && z <= -5.0f;
        bool onBridge4 = x >= 35.0f && x <= 41.0f && z >= 34.5f && z <= 42.5f;
        if (!onBridge3 && !onBridge4)
        {
            if (x >= 46.0f && z >= -36.0f && z <= -10.0f) return true;
            if (x >= 19.0f && x <= 56.0f && z >= -10.2f && z <= -5.8f) return true;
            if (x >= 48.5f && x <= 53.5f && z >= -5.8f && z <= 25.0f) return true;
            if (x >= 42.0f && x <= 52.0f && z >= 25.0f && z <= 34.0f) return true;
            if (x >= 24.0f && x <= 35.0f && z >= 37.0f && z <= 44.5f) return true;
            if (x >= 12.0f && x <= 26.0f && z >= 44.5f && z <= 62.0f) return true;
            if (x >= 16.0f && x <= 26.0f && z >= 62.0f && z <= 78.0f) return true;
        }

        return false;
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
