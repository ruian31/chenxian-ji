namespace ChenxianJi.Core;

public readonly record struct HarborPier(float ShoreX, float ShoreZ, float Width, float Length, bool FacesWest)
{
    public (float X, float Z) At(float along, float across = 0f) => FacesWest
        ? (ShoreX - along, ShoreZ + across)
        : (ShoreX + across, ShoreZ + along);

    public bool Contains(float x, float z)
    {
        float halfWidth = Width * 0.5f;
        return FacesWest
            ? x >= ShoreX - Length && x <= ShoreX && MathF.Abs(z - ShoreZ) <= halfWidth
            : z >= ShoreZ && z <= ShoreZ + Length && MathF.Abs(x - ShoreX) <= halfWidth;
    }
}

/// <summary>
/// Pure-math deterministic terrain & continuous SDF hydrology shared by server logic,
/// collisions, camera occlusion, and the Godot 3D client mesh & actor placement.
/// </summary>
public static class WorldTerrain
{
    public const float WaterLevel = -0.35f;
    public const float CityGroundY = 1.25f;
    public const float PlazaGroundY = 0.98f;
    public const float HarborGroundY = 0.78f;
    public const float HarborQuaySurfaceY = HarborGroundY + 0.07f;
    public const float PierDeckY = HarborQuaySurfaceY + 0.005f;
    public const float FarmlandGroundY = 0.30f;
    private const float BankBlendWidth = 2.4f;

    // Each deck starts on the paved quay and extends toward the lake.
    public static IReadOnlyList<HarborPier> HarborPiers { get; } =
    [
        new(-51.25f, -1.0f, 4.8f, 6.75f, FacesWest: true),
        new(-51.25f, -7.8f, 4.3f, 6.75f, FacesWest: true),
        new(-44.5f, 15.15f, 4.8f, 6.35f, FacesWest: false),
    ];

    public const float MountainTrailStartX = -26f;
    public const int MountainTrailLength = 48;
    public const float MountainTrailHalfWidth = 1.55f;

    // Distances west of the trailhead. Earth landings link the stone flights.
    public static IReadOnlyList<(int Start, int End)> MountainTrailFlights { get; } =
        [(2, 12), (14, 28), (31, 44)];

    public static float MountainTrailZ(float along)
    {
        float t = along / MountainTrailLength;
        return 51.5f + 14.5f * t + MathF.Sin(t * MathF.PI * 2.2f) * 3.2f;
    }

    public static float MountainTreadHeight(int step) =>
        MountainSlopeHeight(MountainTrailStartX - (step + 1), MountainTrailZ(step + 1)) + 0.025f;

    // Continuous Main East-West River polyline (NE Plunge Pool -> Bridge ③ -> Inner Harbor Bay -> West Lake)
    private static readonly (float X, float Z, float HalfWidth)[] MainRiverPts =
    [
        (58f, -16.5f, 7.5f),
        (46f, -12.5f, 5.2f),
        (32f, -8.5f,  4.0f),
        (18f, -6.0f,  3.5f),   // Crossed by Bridge ③ (X=18, Z in [-10.5, -1.5])
        (4f,  -5.5f,  3.6f),
        (-9f, -6.2f,  4.2f),
        (-16f, -9.5f, 5.4f),   // Connects directly into Inner Harbor Bay & under Bridge ① (Z=-11.5)
    ];

    // Continuous Meandering Farmland Creek polyline (forks from Main River -> Waterwheel -> Bridge ④ -> South Creek Bay -> South Exit)
    private static readonly (float X, float Z, float HalfWidth)[] FarmCreekPts =
    [
        (30f, -8.0f, 3.8f),
        (38f,  2.5f, 3.6f),
        (45.5f, 15.5f, 3.6f),  // Flows directly past Waterwheel Mill (west bank at X=41.5, wheel at X=42.8)
        (43.5f, 27.0f, 3.6f),
        (36.0f, 37.0f, 3.6f),  // Crossed by Bridge ④ (X=36, Z=37)
        (25.5f, 44.5f, 4.0f),
        (17.5f, 53.5f, 6.6f),  // Widens smoothly into South Creek Bay (凡居荷塘)
        (20.5f, 65.0f, 4.6f),
        (26.5f, 82.0f, 5.0f),
        (32.0f, 104.0f, 5.5f),
    ];

    /// <summary>
    /// Smooth signed distance to water surface: negative = inside water, 0 = shoreline, positive = dry land.
    /// Bridges NEVER fill in the riverbed underneath! Water flows 100% continuously under all 4 bridges.
    /// </summary>
    public static float SignedWaterDistance(float x, float z)
    {
        float d = 999f;

        // 1. Main East-West River (NE Plunge Pool -> Bridge ③ -> Inner Bay)
        d = MathF.Min(d, PolylineSdf(x, z, MainRiverPts));

        // 2. Meandering Farmland Creek (Main River -> Waterwheel -> Bridge ④ -> South Creek Bay -> South Exit)
        d = MathF.Min(d, PolylineSdf(x, z, FarmCreekPts));

        // 3. West Lake (organic rounded basin surrounding the Harbor Peninsula & Lake Islands)
        // Outer West Lake main body
        float dWestOuter = RoundedBoxSdf(x, z, -65f, -4f, 25f, 48f, 12f);
        // Northwest Lake Bay reaching NW Waterfall (-48, -50) & NW Water Arch (-82, -46)
        float dNwBay = RoundedBoxSdf(x, z, -62f, -44f, 22f, 16f, 9f);
        // Inner Harbor Bay east of Peninsula (X in [-21.5, -10.5], Z in [-15.5, 25.5]) — connects seamlessly to Main River & South Lake!
        float dInnerBay = RoundedBoxSdf(x, z, -16.0f, 5.5f, 5.8f, 20.5f, 3.2f);
        // South Harbor Channel (under Bridge ② at X=-24, Z=22, linking Inner Bay to West Lake)
        float dSouthChannel = RoundedBoxSdf(x, z, -36.0f, 27.5f, 22.0f, 11.5f, 7.5f);

        float dLake = SmoothMin(SmoothMin(dWestOuter, dNwBay, 4.0f), SmoothMin(dInnerBay, dSouthChannel, 3.5f), 3.5f);

        // Subtract the Harbor Peninsula (dry stone quay island: X in [-51.8, -22.2], Z in [-13.0, 15.8])
        float dPeninsula = RoundedBoxSdf(x, z, -37.0f, 1.4f, 14.8f, 14.4f, 1.8f);
        dLake = MathF.Max(dLake, -dPeninsula);

        // Subtract the North Walled City Plateau & South Gate Plaza (dry land north of river!)
        float dCityLand = RoundedBoxSdf(x, z, 0f, -46f, 38.5f, 30.0f, 2.5f);
        dLake = MathF.Max(dLake, -dCityLand);

        // Subtract the 3 Lake Islands + West Shore Pavilion Promontory + Bridge ② South Landing Promontory!
        float dPavIsland = CircleSdf(x, z, -68f, 4f, 7.6f);
        float dPineIso1 = CircleSdf(x, z, -46f, 30f, 4.4f);
        float dPineIso2 = CircleSdf(x, z, -35f, 34f, 3.6f);
        float dWestShore = CircleSdf(x, z, -70f, -28f, 9.8f);
        float dBridge2Landing = RoundedBoxSdf(x, z, -17.5f, 34.5f, 9.5f, 6.8f, 4.5f);
        dLake = MathF.Max(dLake, -dPavIsland);
        dLake = MathF.Max(dLake, -dPineIso1);
        dLake = MathF.Max(dLake, -dPineIso2);
        dLake = MathF.Max(dLake, -dWestShore);
        dLake = MathF.Max(dLake, -dBridge2Landing);

        d = SmoothMin(d, dLake, 2.4f);

        // Keep South Gate Plaza (X in [-10.5, 16], Z in [-17, -10.2]) cleanly dry
        float dPlaza = RoundedBoxSdf(x, z, 3.0f, -13.6f, 13.5f, 3.5f, 1.2f);
        d = MathF.Max(d, -dPlaza);

        // Keep the Walled City interior strictly dry
        d = MathF.Max(d, -dCityLand);

        return d;
    }

    public static bool IsWaterSurface(float x, float z) => SignedWaterDistance(x, z) < 0f;

    /// <summary>
    /// Returns true if (x, z) lies on one of the 3 walkable Harbor wooden piers.
    /// </summary>
    public static bool IsOnPier(float x, float z)
    {
        foreach (var pier in HarborPiers)
            if (pier.Contains(x, z)) return true;
        return false;
    }

    /// <summary>
    /// Returns true if (x, z) lies on one of the 4 walkable bridge decks spanning over water.
    /// </summary>
    public static bool IsOnBridge(float x, float z)
    {
        // Bridge ①: City-Harbor Stone Arch Bridge (X in [-22.5, -9.5], Z in [-13.8, -8.8])
        if (x >= -22.5f && x <= -9.5f && z >= -13.8f && z <= -8.8f) return true;
        // Bridge ②: South Harbor Long Stone Bridge (X in [-27.0, -21.0], Z in [15.2, 29.0])
        if (x >= -27.0f && x <= -21.0f && z >= 15.2f && z <= 29.0f) return true;
        // Bridge ③: East Plaza Stream Bridge (X in [14.8, 21.2], Z in [-10.8, -1.2])
        if (x >= 14.8f && x <= 21.2f && z >= -10.8f && z <= -1.2f) return true;
        // Bridge ④: South Field Stone Arch Bridge (centered at (36, 37), angled NW-SE across Farm Creek)
        float dx4 = x - 36.0f, dz4 = z - 37.0f;
        float ca = MathF.Cos(0.55f), sa = MathF.Sin(0.55f);
        float lx4 = dx4 * ca - dz4 * sa;
        float lz4 = dx4 * sa + dz4 * ca;
        if (MathF.Abs(lx4) <= 2.9f && MathF.Abs(lz4) <= 5.2f) return true;

        return false;
    }

    /// <summary>
    /// Returns the terrain-mesh surface height (carving continuous deep riverbeds UNDER all 4 bridges!).
    /// Used by WorldBuilder to generate the 3D terrain mesh without dirt clipping through bridges.
    /// </summary>
    public static float GetTerrainMeshHeight(float x, float z) =>
        GetTerrainMeshHeight(x, z, SignedWaterDistance(x, z));

    private static float GetTerrainMeshHeight(float x, float z, float waterDist)
    {
        float landY = GetLandElevationNoBridges(x, z);

        if (waterDist < 0f)
        {
            // Smoothly descend from shoreline (0) down to deep riverbed (-1.75m)
            float depthT = SmoothStep(0f, -3.2f, waterDist);
            return Lerp(WaterLevel + 0.08f, WaterLevel - 1.55f, depthT);
        }

        // Gentle bank transition within 2.4m of the water edge (except vertical stone harbor quay)
        bool onQuay = x >= -52.5f && x <= -21.5f && z >= -13.5f && z <= 16.5f;
        if (!onQuay && waterDist < BankBlendWidth)
        {
            float bankT = SmoothStep(0f, BankBlendWidth, waterDist);
            return Lerp(WaterLevel + 0.08f, landY, bankT);
        }

        return landY;
    }

    public static float GetActorHeight(float x, float z, ZoneId zone, bool isFlying = false)
    {
        if (zone != ZoneId.Sanctuary || IsOnBridge(x, z) || IsOnPier(x, z))
            return GetGroundHeight(x, z, zone);

        float waterDist = SignedWaterDistance(x, z);
        if (waterDist >= BankBlendWidth)
            return GetGroundHeight(x, z, zone);

        float height = GetTerrainMeshHeight(x, z, waterDist);
        return isFlying ? MathF.Max(height, WaterLevel) : height;
    }

    /// <summary>
    /// Returns the walkable surface Y elevation for actors, NPCs, props, and camera focus
    /// (including smooth parabolic arches on all 4 bridges and wooden piers).
    /// </summary>
    public static float GetGroundHeight(float x, float z, ZoneId zone = ZoneId.Sanctuary)
    {
        if (zone != ZoneId.Sanctuary)
            return 0f;

        // 1. Bridge ①: City-Harbor Stone Arch Bridge (X in [-22.5, -9.5], Z in [-13.8, -8.8])
        if (x >= -22.5f && x <= -9.5f && z >= -13.8f && z <= -8.8f)
        {
            var t = Math.Clamp((x - (-22f)) / 12f, 0f, 1f);
            return Lerp(HarborGroundY, PlazaGroundY, t) + MathF.Sin(t * MathF.PI) * 1.15f;
        }

        // 2. Bridge ②: South Harbor Long Stone Bridge (X in [-27.0, -21.0], Z in [15.2, 29.0])
        if (x >= -27.0f && x <= -21.0f && z >= 15.2f && z <= 29.0f)
        {
            var t = Math.Clamp((z - 15.5f) / 13.0f, 0f, 1f);
            return Lerp(HarborGroundY, 0.36f, t) + MathF.Sin(t * MathF.PI) * 1.10f;
        }

        // 3. Bridge ③: East Plaza Stream Bridge (X in [14.8, 21.2], Z in [-10.8, -1.2])
        if (x >= 14.8f && x <= 21.2f && z >= -10.8f && z <= -1.2f)
        {
            var t = Math.Clamp((z - (-10.5f)) / 9.0f, 0f, 1f);
            return Lerp(PlazaGroundY, FarmlandGroundY, t) + MathF.Sin(t * MathF.PI) * 1.05f;
        }

        // 4. Bridge ④: South Field Stone Arch Bridge (centered at (36, 37), angled across creek)
        {
            float dx4 = x - 36.0f, dz4 = z - 37.0f;
            float ca = MathF.Cos(0.55f), sa = MathF.Sin(0.55f);
            float lx4 = dx4 * ca - dz4 * sa;
            float lz4 = dx4 * sa + dz4 * ca;
            if (MathF.Abs(lx4) <= 2.9f && MathF.Abs(lz4) <= 5.2f)
            {
                var t = Math.Clamp((lz4 + 5.0f) / 10.0f, 0f, 1f);
                return Lerp(FarmlandGroundY, 0.78f, t) + MathF.Sin(t * MathF.PI) * 1.10f;
            }
        }

        if (IsOnPier(x, z)) return PierDeckY;

        float landY = GetLandElevationNoBridges(x, z);
        float along = MountainTrailStartX - x;
        if (along >= 0f && along < MountainTrailLength)
        {
            float across = MathF.Abs(z - MountainTrailZ(along));
            if (across <= MountainTrailHalfWidth)
            {
                foreach (var (start, end) in MountainTrailFlights)
                    if (along >= start && along < end)
                        return MountainTreadHeight((int)along);
            }
        }

        return landY;
    }

    private static float GetLandElevationNoBridges(float x, float z)
    {
        // Harbor Peninsula plateau
        if (x >= -52.5f && x <= -21.5f && z >= -13.5f && z <= 16.5f)
            return HarborGroundY;

        // North Walled City Plateau & South Gate Plaza
        if (x >= -38.5f && x <= 38.5f && z <= -9.5f)
        {
            if (z <= -17.0f)
            {
                var pagodaDist = MathF.Sqrt(x * x + (z + 62f) * (z + 62f));
                var pagodaLift = (1f - SmoothStep(7f, 14f, pagodaDist)) * 0.45f;
                return CityGroundY + pagodaLift;
            }
            var t = SmoothStep(-17.0f, -10.5f, z);
            return Lerp(CityGroundY, PlazaGroundY, t);
        }

        // Lake Islands & West Shore Promontory
        float dPavIsland = MathF.Sqrt((x + 68f) * (x + 68f) + (z - 4f) * (z - 4f));
        if (dPavIsland < 8.5f)
            return 0.45f + (1f - SmoothStep(1.5f, 8.5f, dPavIsland)) * 1.05f;

        float dWestShore = MathF.Sqrt((x + 70f) * (x + 70f) + (z + 28f) * (z + 28f));
        if (dWestShore < 10.5f)
            return 0.55f + (1f - SmoothStep(2.0f, 10.5f, dWestShore)) * 1.15f;

        // Grade the trail bed across the hillside. Stone treads sit above this smooth surface.
        if (x <= -24f && z >= 44f)
        {
            float slopeY = MountainSlopeHeight(x, z);
            float along = MountainTrailStartX - x;
            if (along < -2f || along > MountainTrailLength + 2f) return slopeY;

            float centerZ = MountainTrailZ(along);
            float shoulder = SmoothStep(MountainTrailHalfWidth + 0.8f, MountainTrailHalfWidth + 2.4f, MathF.Abs(z - centerZ));
            float endBlend = SmoothStep(-2f, 1f, along) * (1f - SmoothStep(MountainTrailLength - 1f, MountainTrailLength + 2f, along));
            return Lerp(slopeY, MountainSlopeHeight(x, centerZ), (1f - shoulder) * endBlend);
        }

        // Southeast Bamboo Grove Foothills (X >= 36, Z >= 34)
        if (x >= 36f && z >= 34f)
        {
            var bx = SmoothStep(36f, 74f, x);
            var bz = SmoothStep(34f, 66f, z);
            return 0.62f + (bx * 0.65f + bz * 0.55f) * 1.45f;
        }

        // Gentle terraced relief across the Farmland valley
        var subtle = MathF.Sin(x * 0.055f) * MathF.Cos(z * 0.065f) * 0.06f;
        return FarmlandGroundY + subtle;
    }

    private static float MountainSlopeHeight(float x, float z)
    {
        float ascent = ((-24f - x) * 0.85f + (z - 46f) * 0.55f) / 56f;
        return 0.34f + SmoothStep(0f, 1f, ascent) * 8.2f;
    }

    private static float PolylineSdf(float px, float pz, (float X, float Z, float HalfWidth)[] pts)
    {
        float minD = 999f;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            var (ax, az, aw) = pts[i];
            var (bx, bz, bw) = pts[i + 1];
            float abx = bx - ax, abz = bz - az;
            float lenSq = abx * abx + abz * abz;
            float t = lenSq > 1e-5f ? Math.Clamp(((px - ax) * abx + (pz - az) * abz) / lenSq, 0f, 1f) : 0f;
            float cx = ax + abx * t;
            float cz = az + abz * t;
            float dist = MathF.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz));
            float w = aw + (bw - aw) * t;
            minD = MathF.Min(minD, dist - w);
        }
        return minD;
    }

    private static float CircleSdf(float px, float pz, float cx, float cz, float r) =>
        MathF.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz)) - r;

    private static float RoundedBoxSdf(float px, float pz, float cx, float cz, float hx, float hz, float r)
    {
        float qx = MathF.Abs(px - cx) - (hx - r);
        float qz = MathF.Abs(pz - cz) - (hz - r);
        float outDist = MathF.Sqrt(MathF.Max(qx, 0f) * MathF.Max(qx, 0f) + MathF.Max(qz, 0f) * MathF.Max(qz, 0f));
        float inDist = MathF.Min(MathF.Max(qx, qz), 0f);
        return outDist + inDist - r;
    }

    private static float SmoothMin(float a, float b, float k)
    {
        float h = Math.Clamp(0.5f + 0.5f * (b - a) / k, 0f, 1f);
        return Lerp(b, a, h) - k * h * (1f - h);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0f, 1f);

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        var t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
