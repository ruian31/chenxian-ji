using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class SanctuaryVisualRefs
{
    public required Node3D Root;
    public required Node3D LightingRoot;
    public required WorldEnvironment WorldEnv;
    public required Godot.Environment SanctuaryEnv;
    public required DirectionalLight3D SunLight;
    public required Node3D RiceSprouts;
    public required Node3D RiceMature;
    public required Node3D FishingFloat;
    public required MeshInstance3D FishingRipple;
    public required Node3D RiverFishingFloat;
    public required MeshInstance3D RiverFishingRipple;
    public required List<Node3D> KoiFish;
    public required List<MeshInstance3D> TeaSteamPuffs;
    public required List<MeshInstance3D> IncensePuffs;
    public required Node3D WaterwheelRotor;
    public required OmniLight3D ForgeFireLight;
    public required List<Node3D> SwayingClothRacks;
    public required List<(Node3D Node, float BaseY, float Phase)> FloatingBoats;
    public required MeshInstance3D TeleportRune;
    public required Vector3 PondCenter;
    public required Vector3 TeaPotPos;
    public required Vector3 ShrineIncensePos;
    public required Vector3 FloatRestPos;
    public required Vector3 RiverFloatRestPos;
}

public static class WorldBuilder
{
    private static readonly Dictionary<string, PackedScene?> ModelCache = [];

    public static SystemFont CreateCjkFont()
    {
        return new SystemFont
        {
            FontNames = ["Noto Serif CJK SC", "Noto Sans CJK SC", "AR PL UMing CN", "Droid Sans Fallback"],
            Antialiasing = TextServer.FontAntialiasing.Gray,
        };
    }

    public static Node3D? InstantiateBlenderModel(string stem)
    {
        if (!ModelCache.TryGetValue(stem, out var packed))
        {
            packed = GD.Load<PackedScene>($"res://assets/models/{stem}.glb");
            ModelCache[stem] = packed;
        }
        if (packed is null) return null;
        var inst = packed.Instantiate<Node3D>();
        ArtKit.ApplySharedPbrMaterials(inst);
        return inst;
    }

    private static float Gy(float x, float z) => WorldTerrain.GetGroundHeight(x, z, ZoneId.Sanctuary);

    public static SanctuaryVisualRefs BuildSanctuary(SystemFont font)
    {
        var root = new Node3D { Name = "ChenxianSanctuary" };

        // 1. Filmic Forward+ sunlit basin atmosphere: SSAO contact grounding, SSIL warm bounce, crisp PCF13 shadows & golden sun!
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.18f, 0.46f, 0.84f),
            SkyHorizonColor = new Color(0.60f, 0.80f, 0.92f),
            GroundBottomColor = new Color(0.20f, 0.34f, 0.22f),
            GroundHorizonColor = new Color(0.46f, 0.64f, 0.64f),
            SunAngleMax = 24f,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 0.65f,
            AmbientLightColor = new Color(0.56f, 0.68f, 0.80f),
            AmbientLightEnergy = 0.44f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.92f,
            TonemapWhite = 5.5f,
            AdjustmentEnabled = true,
            AdjustmentBrightness = 1.02f,
            AdjustmentContrast = 1.11f,
            AdjustmentSaturation = 1.16f,
            SsaoEnabled = true,
            SsaoRadius = 1.85f,
            SsaoIntensity = 1.65f,
            SsaoPower = 1.35f,
            SsaoDetail = 0.65f,
            SsilEnabled = true,
            SsilRadius = 4.5f,
            SsilIntensity = 0.42f,
            FogEnabled = true,
            FogLightColor = new Color(0.68f, 0.82f, 0.92f),
            FogDensity = 0.00075f,
            FogAerialPerspective = 0.32f,
            GlowEnabled = true,
            GlowIntensity = 0.32f,
            GlowBloom = 0.14f,
            GlowHdrThreshold = 1.05f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
        };
        var lightingRoot = new Node3D { Name = "SharedLighting" };
        var worldEnv = new WorldEnvironment { Environment = env };
        lightingRoot.AddChild(worldEnv);

        var sun = new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.93f, 0.80f),
            LightEnergy = 1.18f,
            ShadowEnabled = true,
            ShadowBlur = 1.4f,
            ShadowNormalBias = 1.25f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
            DirectionalShadowMaxDistance = 300f,
            DirectionalShadowBlendSplits = true,
        };
        sun.RotationDegrees = new Vector3(-44f, -34f, 0f);
        lightingRoot.AddChild(sun);

        var rimFill = new DirectionalLight3D
        {
            LightColor = new Color(0.52f, 0.74f, 0.96f),
            LightEnergy = 0.24f,
            ShadowEnabled = false,
        };
        rimFill.RotationDegrees = new Vector3(-26f, 146f, 0f);
        lightingRoot.AddChild(rimFill);

        // 2. High-resolution 1.0m splatted terrain mesh (carving smooth continuous riverbeds under ALL 4 bridges!)
        BuildBasinTerrainMesh(root);
        var lakeWaterMat = ArtKit.CreateWaterMat(
            new Color(0.12f, 0.58f, 0.60f, 0.78f),
            new Color(0.03f, 0.22f, 0.36f, 0.96f),
            speed: 0.48f,
            scale: 4.0f);
        BuildWaterAndDualWaterfalls(root, lakeWaterMat);

        // 3. Stone embankments, paved streets, bridges and the southwest mountain trail
        BuildRoadsEmbankmentsAndBridges(root);
        BuildMountainTrail(root);

        // 4. Region A: North Walled City (72m x 56m, 6 towers, South Gate, Grand Pagoda & 24+ Four-Quarter buildings)
        var (teleportRune, forgeFireLight, swayingClothRacks) = BuildNorthWalledCity(root, font);

        // 5. Region B: South Gate Hub Plaza (Errands Board, Earth Shrine, Wishing Tree)
        var (incensePuffs, shrineIncensePos) = BuildSouthGatePlaza(root, font);

        // 6. Region C: West Lake, Harbor Peninsula, 3 Wooden Piers, Fleet & Lake Islands
        var (floatingBoats, riverFloat, riverRipple, riverFloatRest) = BuildWestLakeAndHarbor(root, font);

        // 7. Region D: Detailed 3D MultiMesh Terraced Farmland, Waterwheel Mill, South Creek Bay & South Slope Hamlet
        var (riceSprouts, riceMature, waterwheelRotor, teaSteam, teaPotPos, koiList, fishingFloat, fishingRipple, floatRest, pondCenter)
            = BuildFarmlandWaterwheelAndSouthBay(root, lakeWaterMat, font);

        // 8. Region E & F: Southeast Bamboo Grove, Shoreline Ecology, Meadow Grass/Wildflowers, Forested Mountains & Drifting Petals!
        BuildBambooGroveAndMountainWonders(root, font);
        BuildShorelineEcology(root);
        BuildMeadowGrassFlowersAndForest(root);
        BuildDriftingBlossomPetals(root);

        // 9. All 11 ancient residents placed cleanly at ground elevation across the basin
        BuildResidents(root, font);

        return new SanctuaryVisualRefs
        {
            Root = root,
            LightingRoot = lightingRoot,
            WorldEnv = worldEnv,
            SanctuaryEnv = env,
            SunLight = sun,
            RiceSprouts = riceSprouts,
            RiceMature = riceMature,
            FishingFloat = fishingFloat,
            FishingRipple = fishingRipple,
            RiverFishingFloat = riverFloat,
            RiverFishingRipple = riverRipple,
            KoiFish = koiList,
            TeaSteamPuffs = teaSteam,
            IncensePuffs = incensePuffs,
            WaterwheelRotor = waterwheelRotor,
            ForgeFireLight = forgeFireLight,
            SwayingClothRacks = swayingClothRacks,
            FloatingBoats = floatingBoats,
            TeleportRune = teleportRune,
            PondCenter = pondCenter,
            TeaPotPos = teaPotPos,
            ShrineIncensePos = shrineIncensePos,
            FloatRestPos = floatRest,
            RiverFloatRestPos = riverFloatRest,
        };
    }

    // =========================================================================
    // 2. HIGH-RES 1.0m SPLATTED BASIN TERRAIN MESH (Continuous Riverbeds + Curved Splat Roads)
    // =========================================================================
    private static readonly (float X, float Z, float HalfW)[][] BasinRoadPolylines =
    [
        // South Gate Plaza east apron -> Bridge ③ -> Farmland Central Crossroad -> Bridge ④ -> Bamboo Pavilion
        [(0f, -12.8f, 3.2f), (12f, -12.5f, 2.4f), (18f, -10.5f, 2.2f)],
        [(18f, -1.5f, 2.2f), (19f, 10f, 1.9f), (21f, 22f, 1.9f), (28f, 30f, 1.9f), (32.5f, 33.5f, 2.0f)],
        [(39.5f, 40.5f, 2.0f), (49f, 45f, 1.8f), (59f, 48f, 2.0f)],
        // Bridge ② South Exit -> Lakeside Main Road -> Tea Shelter -> South Slope Hamlet -> SW Mountain Stairs
        [(-24f, 28.5f, 2.2f), (-15f, 28.0f, 2.0f), (-8f, 23.0f, 2.0f), (-2f, 12.0f, 1.9f), (4f, 2.0f, 1.9f), (18f, -1.5f, 2.0f)],
        [(-15f, 28.0f, 2.0f), (-13f, 38.0f, 2.0f), (-16f, 49.0f, 2.2f), (-26f, 51.5f, 2.0f)],
        // South Slope Hamlet -> South Creek Bay Fishing Shore
        [(-14f, 51.0f, 1.8f), (-2f, 53.0f, 1.7f), (10.5f, 53.5f, 1.9f)],
        // Farmland East-West Crosspath -> Waterwheel Mill
        [(-2f, 12.0f, 1.6f), (12f, 13.5f, 1.6f), (26f, 15.0f, 1.6f), (37.5f, 16.0f, 1.8f)],
    ];

    private static float DistanceToRoads(float x, float z)
    {
        float minD = DistanceToMountainTrail(x, z);
        foreach (var poly in BasinRoadPolylines)
        {
            for (int i = 0; i < poly.Length - 1; i++)
            {
                var (ax, az, aw) = poly[i];
                var (bx, bz, bw) = poly[i + 1];
                float abx = bx - ax, abz = bz - az;
                float lenSq = abx * abx + abz * abz;
                float t = lenSq > 1e-5f ? Math.Clamp(((x - ax) * abx + (z - az) * abz) / lenSq, 0f, 1f) : 0f;
                float cx = ax + abx * t;
                float cz = az + abz * t;
                float d = MathF.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) - (aw + (bw - aw) * t);
                if (d < minD) minD = d;
            }
        }
        return minD;
    }

    private static float DistanceToMountainTrail(float x, float z)
    {
        float along = Math.Clamp(WorldTerrain.MountainTrailStartX - x, 0f, WorldTerrain.MountainTrailLength);
        float dx = x - (WorldTerrain.MountainTrailStartX - along);
        float dz = z - WorldTerrain.MountainTrailZ(along);
        return MathF.Sqrt(dx * dx + dz * dz) - WorldTerrain.MountainTrailHalfWidth;
    }

    private static void BuildBasinTerrainMesh(Node3D parent)
    {
        const float minX = -112f, maxX = 112f;
        const float minZ = -104f, maxZ = 98f;
        const float step = 1.0f; // Crisp 1.0m resolution -> ultra-smooth curved shorelines & zero blockiness!
        int cols = (int)((maxX - minX) / step);
        int rows = (int)((maxZ - minZ) / step);

        var heights = new float[cols + 1, rows + 1];
        var splats = new Color[cols + 1, rows + 1];

        for (int c = 0; c <= cols; c++)
        {
            float x = minX + c * step;
            for (int r = 0; r <= rows; r++)
            {
                float z = minZ + r * step;
                float waterDist = WorldTerrain.SignedWaterDistance(x, z);
                float y = WorldTerrain.GetTerrainMeshHeight(x, z);

                // Smooth outer mountain basin rim (only on dry outer land, zero spikes!)
                if (waterDist > 0.5f)
                {
                    float edgeX = MathF.Max(0f, MathF.Abs(x) - 86f);
                    float edgeNorth = MathF.Max(0f, -76f - z);
                    float swBlend = Math.Clamp((-36f - x) / 30f, 0f, 1f);
                    swBlend = swBlend * swBlend * (3f - 2f * swBlend);
                    float edgeSouth = swBlend * MathF.Max(0f, z - 72f);
                    float edgeRim = MathF.Sqrt(edgeX * edgeX + edgeNorth * edgeNorth + edgeSouth * edgeSouth);
                    if (edgeRim > 0.1f)
                    {
                        float ridgeNoise = MathF.Sin(x * 0.09f) * MathF.Cos(z * 0.08f) * 1.8f + MathF.Sin((x + z) * 0.05f) * 1.4f;
                        y += MathF.Pow(edgeRim * 0.16f, 1.32f) * 3.4f + MathF.Max(0f, ridgeNoise);
                    }

                    // Northeast Waterfall cliff massif & Arch ridge (X >= 56, Z <= -20)
                    if (x >= 55f && z <= -19f)
                    {
                        float cx = Math.Clamp((x - 55f) / 14f, 0f, 1f);
                        float cz = Math.Clamp((-19f - z) / 14f, 0f, 1f);
                        y = MathF.Max(y, 1.2f + cx * cz * 17.5f);
                    }

                    // Northwest Waterfall cliff massif (X <= -46, Z <= -48)
                    if (x <= -45f && z <= -47f)
                    {
                        float cx = Math.Clamp((-45f - x) / 14f, 0f, 1f);
                        float cz = Math.Clamp((-47f - z) / 14f, 0f, 1f);
                        y = MathF.Max(y, 1.0f + cx * cz * 18.0f);
                    }
                }

                // Compute 4-channel terrain splat weights: R=EarthRoad, G=MeadowGrass, B=ShoreSand, A=StoneCourt
                float wRoad = 0f, wGrass = 1f, wSand = 0f, wStone = 0f;

                bool inCity = x >= -36.5f && x <= 36.5f && z >= -74.5f && z <= -17.5f;
                bool inQuay = x >= -52.2f && x <= -21.8f && z >= -13.2f && z <= 16.0f;

                if (inCity || inQuay)
                {
                    wStone = 1.0f;
                    wGrass = 0.0f;
                }
                else if (waterDist < 1.8f)
                {
                    // Smooth sandy/pebbled riverbank & submerged riverbed visible under translucent water!
                    float sandT = 1.0f - Math.Clamp((waterDist + 0.4f) / 2.2f, 0f, 1f);
                    wSand = sandT;
                    wGrass = 1.0f - sandT;
                }

                // Paint smooth curved earthen roads directly onto dry land (NEVER floating over water!)
                if (!inCity && !inQuay && waterDist > 0.35f)
                {
                    float roadD = DistanceToRoads(x, z);
                    if (roadD < 1.2f)
                    {
                        float rt = 1.0f - Math.Clamp((roadD + 0.5f) / 1.7f, 0f, 1f);
                        rt = rt * rt * (3f - 2f * rt);
                        wRoad = rt;
                        wGrass *= (1.0f - rt);
                        wSand *= (1.0f - rt * 0.7f);
                    }
                }

                heights[c, r] = y;
                splats[c, r] = new Color(wRoad, wGrass, wSand, wStone);
            }
        }

        // Fast indexed ArrayMesh build (single C#->C++ upload, ~100x faster than SurfaceTool.AddVertex!)
        int vCols = cols + 1;
        int vRows = rows + 1;
        int vertCount = vCols * vRows;
        var verts = new Vector3[vertCount];
        var norms = new Vector3[vertCount];
        var colsArr = new Color[vertCount];
        var uvs = new Vector2[vertCount];
        const float uvScale = 0.12f;

        for (int c = 0; c < vCols; c++)
        {
            float x = minX + c * step;
            for (int r = 0; r < vRows; r++)
            {
                float z = minZ + r * step;
                int idx = c * vRows + r;
                verts[idx] = new Vector3(x, heights[c, r], z);
                colsArr[idx] = splats[c, r];
                uvs[idx] = new Vector2(x * uvScale, z * uvScale);

                // Smooth central-difference vertex normal
                float hL = heights[Math.Max(0, c - 1), r];
                float hR = heights[Math.Min(cols, c + 1), r];
                float hD = heights[c, Math.Max(0, r - 1)];
                float hU = heights[c, Math.Min(rows, r + 1)];
                norms[idx] = new Vector3(hL - hR, 2f * step, hD - hU).Normalized();
            }
        }

        var indices = new int[cols * rows * 6];
        int ptr = 0;
        for (int c = 0; c < cols; c++)
        {
            for (int r = 0; r < rows; r++)
            {
                int i00 = c * vRows + r;
                int i10 = (c + 1) * vRows + r;
                int i01 = c * vRows + (r + 1);
                int i11 = (c + 1) * vRows + (r + 1);
                indices[ptr++] = i00; indices[ptr++] = i10; indices[ptr++] = i11;
                indices[ptr++] = i00; indices[ptr++] = i11; indices[ptr++] = i01;
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = verts;
        arrays[(int)Mesh.ArrayType.Normal] = norms;
        arrays[(int)Mesh.ArrayType.Color] = colsArr;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);

        parent.AddChild(new MeshInstance3D
        {
            Name = "BasinTerrainMesh",
            Mesh = mesh,
            MaterialOverride = ArtKit.CreateBasinTerrainMat(),
        });
    }

    // =========================================================================
    // 2B. DUAL TURQUOISE WATER SYSTEM & DUAL ANIMATED WATERFALLS
    // =========================================================================
    private static void BuildWaterAndDualWaterfalls(Node3D parent, ShaderMaterial waterMat)
    {
        // One continuous shimmering water plane across the entire basin — land naturally rises above Y=-0.35!
        AddWaterPlane(parent, new Vector3(0f, WorldTerrain.WaterLevel, -4f), new Vector2(232f, 212f), waterMat);

        var waterfallMat = ArtKit.CreateWaterfallMat(speed: 1.65f, streakScale: 8.5f);
        var mistMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.97f, 1.0f, 0.42f),
            EmissionEnabled = true,
            Emission = new Color(0.84f, 0.94f, 1.0f),
            EmissionEnergyMultiplier = 0.30f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 0.6f,
        };

        BuildNortheastWaterfall(parent);

        // 2. NORTHWEST HIGH WATERFALL (prominent tall white cascade out of the NW cliff!)
        parent.AddChild(new MeshInstance3D
        {
            Position = new Vector3(-47.5f, 7.2f, -51.5f),
            Rotation = new Vector3(-0.18f, 0.18f, 0f),
            Mesh = new PlaneMesh { Size = new Vector2(5.8f, 15.8f), Orientation = PlaneMesh.OrientationEnum.Z },
            MaterialOverride = waterfallMat,
        });
        AddWaterfallSplash(parent, new Vector3(-47.0f, WorldTerrain.WaterLevel + 0.12f, -48.5f), radius: 3.4f, mistMat);
    }

    private static void BuildNortheastWaterfall(Node3D parent)
    {
        var waterfall = new Node3D { Name = "NortheastWaterfall" };
        parent.AddChild(waterfall);
        PlaceBlenderAsset(waterfall, "basin_cliff_peak", new Vector3(59.8f, -1.7f, -29f), -0.17f,
            new Vector3(1.22f, 1.10f, 1.02f));

        var impact = new Vector3(57.85f, WorldTerrain.WaterLevel, -20.5f);
        // The channel starts inside the upper ledge, curls over the rock, and fans out into the pool.
        (Vector3 Center, float Width)[] profile =
        [
            (new(60.0f, 14.7f, -29.9f), 2.25f),
            (new(59.7f, 13.9f, -26.3f), 2.85f),
            (new(59.3f, 12.7f, -24.6f), 3.65f),
            (new(58.8f, 8.1f, -22.7f), 4.40f),
            (new(58.15f, 3.1f, -21.5f), 4.90f),
            (impact + new Vector3(0f, 0.30f, 0f), 5.80f),
            (impact + new Vector3(-0.10f, -0.13f, 0.65f), 6.20f),
        ];
        var flowMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/waterfall_cascade.gdshader"),
            RenderPriority = 1,
        };
        waterfall.AddChild(new MeshInstance3D
        {
            Name = "Cascade",
            Position = impact,
            Mesh = BuildWaterfallMesh(profile, impact),
            MaterialOverride = flowMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        var foamMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/waterfall_impact.gdshader"),
            RenderPriority = 2,
        };
        waterfall.AddChild(new MeshInstance3D
        {
            Name = "PlungePoolFoam",
            Position = impact + new Vector3(-0.20f, 0.04f, 1.10f),
            Mesh = new PlaneMesh { Size = new Vector2(10.60f, 7.60f) },
            MaterialOverride = foamMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        AddWaterfallMist(waterfall, impact);
    }

    private static ArrayMesh BuildWaterfallMesh((Vector3 Center, float Width)[] profile, Vector3 origin)
    {
        const int across = 12;
        const int stepsPerSegment = 6;
        int rows = (profile.Length - 1) * stepsPerSegment;
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int row = 0; row <= rows; row++)
        {
            int segment = Math.Min(row / stepsPerSegment, profile.Length - 2);
            float t = (row - segment * stepsPerSegment) / (float)stepsPerSegment;
            var (from, fromWidth) = profile[segment];
            var (to, toWidth) = profile[segment + 1];
            var before = profile[Math.Max(0, segment - 1)].Center;
            var after = profile[Math.Min(profile.Length - 1, segment + 2)].Center;
            var center = from.CubicInterpolate(to, before, after, t);
            float width = Mathf.Lerp(fromWidth, toWidth, t);
            float progress = row / (float)rows;
            float curvature = Mathf.Sin(progress * Mathf.Pi);
            for (int col = 0; col <= across; col++)
            {
                float u = col / (float)across;
                float cross = u * 2f - 1f;
                float bulge = (1f - cross * cross) * 0.36f * curvature;
                float fold = Mathf.Sin(u * 29f + progress * 12f) * 0.08f * curvature;
                surface.SetUV(new Vector2(u, progress));
                surface.AddVertex(center - origin + new Vector3(cross * width * 0.5f, 0f, bulge + fold));

                if (row == 0 || col == 0) continue;
                int lowerRight = row * (across + 1) + col;
                int upperRight = lowerRight - across - 1;
                surface.AddIndex(upperRight - 1);
                surface.AddIndex(upperRight);
                surface.AddIndex(lowerRight - 1);
                surface.AddIndex(upperRight);
                surface.AddIndex(lowerRight);
                surface.AddIndex(lowerRight - 1);
            }
        }
        surface.GenerateNormals();
        return surface.Commit();
    }

    private static void AddWaterfallMist(Node3D parent, Vector3 impact)
    {
        var mist = new StandardMaterial3D
        {
            AlbedoTexture = new GradientTexture2D
            {
                Width = 32,
                Height = 32,
                Fill = GradientTexture2D.FillEnum.Radial,
                FillFrom = new Vector2(0.5f, 0.5f),
                FillTo = new Vector2(1f, 0.5f),
                Gradient = new Gradient
                {
                    Offsets = [0f, 0.40f, 1f],
                    Colors = [new(0.86f, 0.96f, 0.99f, 0.64f), new(0.86f, 0.96f, 0.99f, 0.26f), new(0.86f, 0.96f, 0.99f, 0f)],
                },
            },
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles,
            BillboardKeepScale = true,
            VertexColorUseAsAlbedo = true,
            RenderPriority = 3,
        };
        var process = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(2.25f, 0.08f, 0.30f),
            Direction = new Vector3(-0.10f, 1f, 0.70f),
            Spread = 48f,
            InitialVelocityMin = 0.8f,
            InitialVelocityMax = 2.6f,
            Gravity = new Vector3(0, -1.4f, 0),
            ScaleMin = 0.40f,
            ScaleMax = 1.15f,
            ColorRamp = new GradientTexture1D
            {
                Gradient = new Gradient
                {
                    Offsets = [0f, 0.20f, 0.55f, 1f],
                    Colors = [new(1f, 1f, 1f, 0f), new(1f, 1f, 1f, 0.68f), new(1f, 1f, 1f, 0.38f), new(1f, 1f, 1f, 0f)],
                },
            },
        };
        parent.AddChild(new GpuParticles3D
        {
            Name = "PlungePoolMist",
            Position = impact + new Vector3(0f, 0.22f, 0.46f),
            Amount = 36,
            Lifetime = 1.45f,
            Preprocess = 1.45f,
            VisibilityAabb = new Aabb(new Vector3(-6f, -2f, -3f), new Vector3(12f, 7f, 9f)),
            ProcessMaterial = process,
            DrawPass1 = new QuadMesh { Size = new Vector2(2.35f, 1.95f), Material = mist },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    private static void AddWaterfallSplash(Node3D parent, Vector3 center, float radius, StandardMaterial3D mistMat)
    {
        // Soft translucent foaming ripple rings (no hard opaque white disc!)
        for (int i = 0; i < 2; i++)
        {
            var r = radius * (0.58f + i * 0.34f);
            parent.AddChild(new MeshInstance3D
            {
                Position = center + new Vector3(0, 0.04f + i * 0.02f, 0),
                Mesh = new TorusMesh { InnerRadius = r * 0.72f, OuterRadius = r, Rings = 22, RingSegments = 6 },
                MaterialOverride = mistMat,
            });
        }
        var proc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere,
            EmissionSphereRadius = radius * 0.65f,
            Direction = new Vector3(0, 1f, 0.35f),
            Spread = 60f,
            InitialVelocityMin = 1.6f,
            InitialVelocityMax = 3.2f,
            Gravity = new Vector3(0, -2.6f, 0),
            ScaleMin = 0.45f,
            ScaleMax = 1.15f,
            Color = new Color(0.95f, 0.99f, 1.0f, 0.42f),
        };
        var mistMesh = new SphereMesh { Radius = 0.55f, Height = 1.1f, RadialSegments = 8, Rings = 5 };
        mistMesh.Material = mistMat;
        parent.AddChild(new GpuParticles3D
        {
            Position = center + new Vector3(0, 0.55f, 0),
            Amount = 64,
            Lifetime = 1.6f,
            Preprocess = 1.2f,
            ProcessMaterial = proc,
            DrawPass1 = mistMesh,
        });
    }

    // =========================================================================
    // 3. ROADS, STONE EMBANKMENTS & FOUR BRIDGES
    // =========================================================================
    private static void BuildRoadsEmbankmentsAndBridges(Node3D parent)
    {
        var flagstoneAxis = ArtKit.CreateCourtyardStoneMat(new Vector2(3.6f, 22f));
        var flagstoneCross = ArtKit.CreateCourtyardStoneMat(new Vector2(20f, 2.5f));
        var flagstonePlaza = ArtKit.CreateCourtyardStoneMat(new Vector2(8f, 8f));
        var stoneRetain = MakeMat(new Color(0.48f, 0.51f, 0.52f), 0.88f);

        // City paved flagstone avenue network (Y = CityGroundY + 0.03)
        float cy = WorldTerrain.CityGroundY + 0.025f;
        AddBox(parent, new Vector3(0f, cy, -44f), new Vector3(9.0f, 0.05f, 52f), flagstoneAxis);        // 中轴御道
        AddBox(parent, new Vector3(0f, cy, -43.5f), new Vector3(64f, 0.05f, 5.2f), flagstoneCross);     // 东西横街
        AddBox(parent, new Vector3(-19f, cy, -46f), new Vector3(3.8f, 0.05f, 48f), flagstoneAxis);      // 西坊纵街
        AddBox(parent, new Vector3(19f, cy, -46f), new Vector3(3.8f, 0.05f, 48f), flagstoneAxis);       // 东坊纵街
        AddCylinder(parent, new Vector3(0f, cy + 0.01f, -36f), 6.2f, 0.06f, flagstonePlaza, segments: 20); // 照灵镜广场
        AddCylinder(parent, new Vector3(0f, Gy(0f, -62f) + 0.01f, -62f), 9.2f, 0.08f, flagstonePlaza, segments: 16); // 宝塔广场

        // South Gate Hub Plaza stone court (strictly north of Main River Z=-5.5, reaching Bridge ③ at X=18!)
        AddBox(parent, new Vector3(5.5f, WorldTerrain.PlazaGroundY + 0.02f, -13.6f), new Vector3(31f, 0.06f, 6.8f), flagstonePlaza);

        // Harbor Peninsula weathered flagstone quay on TOP + carved stone seawall strictly underneath
        float hy = WorldTerrain.HarborGroundY;
        var harborFlagstone = ArtKit.CreateCourtyardStoneMat(new Vector2(9.5f, 8.5f));
        AddBox(parent, new Vector3(-37f, hy - 0.68f, 1.4f), new Vector3(30.4f, 1.36f, 28.6f), stoneRetain);
        AddBox(parent, new Vector3(-37f, WorldTerrain.HarborQuaySurfaceY - 0.04f, 1.4f), new Vector3(29.8f, 0.08f, 28.0f), harborFlagstone);

        // (Curved dirt roads are now seamlessly splatted directly into BasinTerrainMesh — ZERO floating road boxes!)

        // =========================================================================
        // FOUR UNIFIED SCULPTED STONE ARCH BRIDGES SPANNING OVER DEEP FLOWING WATER
        // (Zero dirt mounds underneath; clean stone abutments seated into both banks!)
        // =========================================================================
        // Bridge ①: 城港大石拱桥 (X: -22 .. -10 at Z = -11.3, East-West spanning Plaza <-> Harbor Peninsula)
        PlaceBlenderAsset(parent, "long_stone_bridge", new Vector3(-16.0f, 0.88f, -11.3f), MathF.PI * 0.5f, new Vector3(1.06f, 1.06f, 1.00f));

        // Bridge ②: 港南长石桥 (X = -24, Z: 15.5 .. 28.5, North-South spanning Harbor Peninsula <-> South Shore)
        PlaceBlenderAsset(parent, "long_stone_bridge", new Vector3(-24.0f, 0.62f, 22.0f), 0f, new Vector3(1.06f, 1.06f, 1.06f));

        // Bridge ③: 城东石拱桥 (X = 18, Z: -10.5 .. -1.5, North-South spanning South Gate Plaza East <-> North Farmland)
        PlaceBlenderAsset(parent, "long_stone_bridge", new Vector3(18.0f, 0.72f, -6.0f), 0f, new Vector3(1.00f, 1.04f, 0.78f));

        // Bridge ④: 田南石拱桥 (center (36, 37), angled +0.55 rad spanning Farmland <-> SE Bamboo Grove)
        PlaceBlenderAsset(parent, "long_stone_bridge", new Vector3(36.0f, 0.60f, 37.0f), 0.55f, new Vector3(0.98f, 1.05f, 0.84f));
    }

    private static void BuildMountainTrail(Node3D parent)
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(uint.MaxValue);
        var rng = new Random(52);

        Vector3 Edge(float along, float side, float y) => new(
            WorldTerrain.MountainTrailStartX - along, y,
            WorldTerrain.MountainTrailZ(along) + side * WorldTerrain.MountainTrailHalfWidth);

        static Vector3 Bury(Vector3 edge) => new(edge.X, WorldTerrain.GetTerrainMeshHeight(edge.X, edge.Z) - 0.07f, edge.Z);

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            surface.SetColor(color);
            surface.SetUV(Vector2.Zero); surface.AddVertex(a);
            surface.SetUV(Vector2.Right); surface.AddVertex(b);
            surface.SetUV(Vector2.One); surface.AddVertex(c);
            surface.SetUV(Vector2.Zero); surface.AddVertex(a);
            surface.SetUV(Vector2.One); surface.AddVertex(c);
            surface.SetUV(Vector2.Down); surface.AddVertex(d);
        }

        var stone = new Color(0.59f, 0.57f, 0.51f);
        var mortar = new Color(0.26f, 0.24f, 0.20f);
        foreach (var (start, end) in WorldTerrain.MountainTrailFlights)
        {
            for (int step = start; step < end; step++)
            {
                float y = WorldTerrain.MountainTreadHeight(step);
                float jointA = -0.55f + rng.NextSingle() * 0.43f;
                float jointB = 0.12f + rng.NextSingle() * 0.43f;
                float[] cuts = [-1f, jointA - 0.021f, jointA + 0.021f, jointB - 0.021f, jointB + 0.021f, 1f];
                for (int i = 0; i < cuts.Length - 1; i++)
                {
                    var tint = i % 2 == 0 ? stone.Lerp(Colors.White, 0.15f + 0.55f * rng.NextSingle()) : mortar;
                    var frontLeft = Edge(step, cuts[i], y);
                    var frontRight = Edge(step, cuts[i + 1], y);
                    var backLeft = Edge(step + 1, cuts[i], y);
                    var backRight = Edge(step + 1, cuts[i + 1], y);
                    Quad(frontLeft, frontRight, backRight, backLeft, tint);
                    Quad(Bury(frontLeft), Bury(frontRight), frontRight, frontLeft, tint.Darkened(0.16f));
                }

                var fl = Edge(step, -1f, y);
                var fr = Edge(step, 1f, y);
                var bl = Edge(step + 1, -1f, y);
                var br = Edge(step + 1, 1f, y);
                Quad(fl, bl, Bury(bl), Bury(fl), mortar);
                Quad(br, fr, Bury(fr), Bury(br), mortar);
                if (step == end - 1) Quad(bl, br, Bury(br), Bury(bl), mortar);
            }
        }

        surface.GenerateNormals();
        surface.GenerateTangents();
        parent.AddChild(new MeshInstance3D
        {
            Name = "MountainTrailTreads",
            Mesh = surface.Commit(),
            MaterialOverride = ArtKit.CreateMountainTreadMat(),
        });
    }

    // =========================================================================
    // 4. REGION A: NORTH WALLED CITY (72m x 56m · 6 Towers · 24+ Buildings)
    // =========================================================================
    private static (MeshInstance3D TeleportRune, OmniLight3D ForgeFireLight, List<Node3D> ClothRacks)
        BuildNorthWalledCity(Node3D parent, SystemFont font)
    {
        float cy = WorldTerrain.CityGroundY;

        // 4A. City Perimeter Walls (North Z=-74, West X=-36, East X=36, South Z=-18 with 8.4m Gate opening)
        // North wall: 6 x 12m segments spanning [-36, +36]
        for (int i = 0; i < 6; i++)
            PlaceBlenderAsset(parent, "city_wall_segment", new Vector3(-30f + i * 12f, cy, -74f), MathF.PI, Vector3.One);

        // West & East walls: 5 segments spanning [-74, -18] (56m -> scale X by 56/60 = 0.933)
        for (int i = 0; i < 5; i++)
        {
            float wz = -68.4f + i * 11.2f;
            PlaceBlenderAsset(parent, "city_wall_segment", new Vector3(-36f, cy, wz), MathF.PI * 0.5f, new Vector3(0.94f, 1f, 1f));
            PlaceBlenderAsset(parent, "city_wall_segment", new Vector3(36f, cy, wz), -MathF.PI * 0.5f, new Vector3(0.94f, 1f, 1f));
        }

        // South wall East & West sections flanking the Grand South Gate (opening X in [-4.2, 4.2])
        foreach (var sx in new[] { -29.8f, -18.2f, -10.0f, 10.0f, 18.2f, 29.8f })
        {
            float sxScale = MathF.Abs(sx) < 12f ? 0.55f : 1.0f;
            PlaceBlenderAsset(parent, "city_wall_segment", new Vector3(sx, cy, -18f), 0f, new Vector3(sxScale, 1f, 1f));
        }

        // Grand South Gate Tower (0, -18) — clear 8.4m archway!
        var gateRoot = PlaceBlenderAsset(parent, "city_south_gate", new Vector3(0f, cy, -18f), 0f, Vector3.One);
        AddPointLight(gateRoot, new Vector3(-3.2f, 4.5f, 2.8f), new Color(1.0f, 0.72f, 0.36f), 1.4f, 10f);
        AddPointLight(gateRoot, new Vector3(3.2f, 4.5f, 2.8f), new Color(1.0f, 0.72f, 0.36f), 1.4f, 10f);
        AddSign(gateRoot, new Vector3(0f, 9.2f, 2.4f), "尘 仙 古 城", new Color(1.0f, 0.92f, 0.68f), font, fontSize: 44);

        // 4 Corner Towers + 2 South Flank Watchtowers (6 imposing fortress towers!)
        foreach (var (tx, tz, yaw) in new[]
        {
            (-36f, -74f, 0f), (36f, -74f, 0f),
            (-36f, -18f, 0f), (36f, -18f, 0f),
            (-20f, -18f, 0f), (20f, -18f, 0f),
        })
        {
            PlaceBlenderAsset(parent, "city_corner_tower", new Vector3(tx, cy, tz), yaw, Vector3.One);
        }

        // 4B. Central Axis Landmarks (Inner Gate -> Spirit Mirror -> Sparring Deck -> Awakening Stele -> Grand Pagoda -> Wilds Portal)
        PlaceBlenderAsset(parent, "city_inner_gate", new Vector3(0f, cy, -25.5f), 0f, Vector3.One);

        var mirrorSite = MortalRules.Sites.First(s => s.Id == "mirror");
        var mirrorRoot = PlaceBlenderAsset(parent, "spirit_mirror", new Vector3(mirrorSite.X, cy, mirrorSite.Z), 0f, Vector3.One);
        AddShadowDisc(mirrorRoot, 4.4f, 0.38f);
        AddPointLight(mirrorRoot, new Vector3(0, 1.85f, 0.9f), new Color(0.50f, 0.92f, 0.86f), 1.55f, 7.5f);
        MountPlaque(mirrorRoot, new Vector3(0, 2.88f, 0.16f), "照灵镜", 1.15f, 0.34f, font, tiltDeg: -10f);

        // Practice Sparring Deck for the Golem between Mirror & Stele
        var arenaPlanks = ArtKit.CreateWoodPlankMat(new Vector2(2.6f, 2.6f));
        AddBox(parent, new Vector3(0f, cy + 0.06f, -45.5f), new Vector3(6.8f, 0.12f, 5.4f), arenaPlanks);

        // Awakening Stele (问心石碑) in front of the Grand Pagoda
        var altarPos = new Vector3(CombatRules.SpiritMirrorZone.X, Gy(0f, -52f), CombatRules.SpiritMirrorZone.Z);
        BuildAwakeningStele(parent, new Vector3(0f, Gy(0f, -54.2f), -54.2f), font);

        // Majestic Five-Story North Grand Pagoda (城北五层八角宝塔)
        var pagodaRoot = PlaceBlenderAsset(parent, "grand_pagoda", new Vector3(0f, Gy(0f, -62f), -62f), 0f, Vector3.One);
        AddShadowDisc(pagodaRoot, 11.5f, 0.44f);
        AddPointLight(pagodaRoot, new Vector3(0f, 5.2f, 4.8f), new Color(1.0f, 0.82f, 0.48f), 1.8f, 14f);
        // Twin Bell & Drum Pavilions flanking the Pagoda
        PlaceBlenderAsset(parent, "lotus_pavilion", new Vector3(-7.8f, Gy(-7.8f, -59f), -59f), 0.25f, Vector3.One * 0.95f);
        PlaceBlenderAsset(parent, "lotus_pavilion", new Vector3(7.8f, Gy(7.8f, -59f), -59f), -0.25f, Vector3.One * 0.95f);

        // Wilds Hexagram Teleport Array behind the Grand Pagoda
        var portalPos = new Vector3(CombatRules.SanctuaryPortalZone.X, Gy(0f, -70f), CombatRules.SanctuaryPortalZone.Z);
        var teleportRune = BuildHexagramArray(parent, portalPos, new Color(0.55f, 0.92f, 1.0f));
        AddSign(parent, portalPos + new Vector3(0, 2.4f, 0), "幽翠灵林 · 传送阵", new Color(0.76f, 0.96f, 1.0f), font, fontSize: 30);

        // 4C. FOUR QUARTERS (20+ Dense Ancient City Buildings)
        // --- 西南坊 · 商贸坊 ---
        var marketSite = MortalRules.Sites.First(s => s.Id == "market");
        PlaceBlenderPropWithTitle(parent, "market_stall", new Vector3(marketSite.X, cy, marketSite.Z), 0f, "凡居集市", new Vector3(0, 2.244f, 2.295f), -24f, 6.0f, font);
        PlaceBlenderPavilion(parent, "mortal_inn", new Vector3(-26f, cy, -26f), 0.08f, 1.04f, "聚福客栈", font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-12f, cy, -35f), 0f, Vector3.One);
        PlaceBlenderPavilion(parent, "granary_hall", new Vector3(-26f, cy, -36f), 0.0f, 1.0f, "古城粮栈", font);
        PlaceBlenderAsset(parent, "market_stall", new Vector3(-31.5f, cy, -31f), MathF.PI * 0.5f, Vector3.One * 0.88f);

        // --- 东南坊 · 百工医药坊 ---
        var smithySite = MortalRules.Sites.First(s => s.Id == "smithy");
        var smithyRoot = PlaceBlenderPropWithTitle(parent, "smithy_forge", new Vector3(smithySite.X, cy, smithySite.Z), 0f, "打铁铺", new Vector3(0, 2.616f, 2.642f), -24f, 7.2f, font);
        var forgeFireLight = new OmniLight3D
        {
            Position = new Vector3(-1.05f, 1.38f, 0.62f),
            LightColor = new Color(1.0f, 0.56f, 0.22f),
            LightEnergy = 1.95f,
            OmniRange = 7.2f,
        };
        smithyRoot.AddChild(forgeFireLight);

        var apothSite = MortalRules.Sites.First(s => s.Id == "apothecary");
        var apothRoot = PlaceBlenderPropWithTitle(parent, "apothecary_shop", new Vector3(apothSite.X, cy, apothSite.Z), 0f, "回春药铺", new Vector3(0, 2.696f, 2.662f), -24f, 7.4f, font);
        AddPointLight(apothRoot, new Vector3(0, 2.15f, 2.25f), new Color(1.0f, 0.84f, 0.54f), 1.15f, 6.8f);

        var workshopSite = MortalRules.Sites.First(s => s.Id == "workshop");
        PlaceBlenderPropWithTitle(parent, "workshop_stall", new Vector3(workshopSite.X, cy, workshopSite.Z), 0f, "木作工棚", new Vector3(0, 2.244f, 2.295f), -24f, 6.0f, font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(26f, cy, -36f), 0f, Vector3.One);

        var wellSite = MortalRules.Sites.First(s => s.Id == "well");
        var wellRoot = PlaceBlenderAsset(parent, "village_well", new Vector3(wellSite.X, cy + 0.03f, wellSite.Z), 0.2f, Vector3.One);
        AddShadowDisc(wellRoot, 3.8f, 0.34f);

        var clothRacks = new List<Node3D>();
        foreach (var (cx, cz, yaw) in new[] { (31.5f, -30.0f, 0.08f), (31.5f, -33.2f, -0.06f) })
        {
            var cr = PlaceBlenderAsset(parent, "cloth_rack", new Vector3(cx, cy, cz), yaw, Vector3.One);
            clothRacks.Add(cr);
        }

        // --- 西北坊 · 府邸客舍坊 ---
        PlaceBlenderAsset(parent, "city_mansion", new Vector3(-25f, cy, -52f), 0f, Vector3.One);
        PlaceBlenderPavilion(parent, "ancient_tavern", new Vector3(-12f, cy, -52f), 0f, 0.92f, "青云书院", font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-26f, cy, -64f), 0.05f, Vector3.One);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-13f, cy, -64f), -0.04f, Vector3.One);
        PlaceBlenderAsset(parent, "mortal_inn", new Vector3(-31.2f, cy, -58f), MathF.PI * 0.5f, Vector3.One * 0.82f);

        // --- 东北坊 · 酒肆宗祠坊 ---
        var tavernSite = MortalRules.Sites.First(s => s.Id == "tavern");
        var tavernRoot = PlaceBlenderPropWithTitle(parent, "ancient_tavern", new Vector3(tavernSite.X, cy, tavernSite.Z), 0f, "望山酒肆", new Vector3(0, 2.896f, 3.102f), -24f, 9.6f, font);
        AddPointLight(tavernRoot, new Vector3(0, 2.2f, 2.95f), new Color(1.0f, 0.68f, 0.36f), 1.45f, 8.5f);
        PlaceBlenderAsset(parent, "city_mansion", new Vector3(26f, cy, -52f), 0f, Vector3.One);
        PlaceBlenderPavilion(parent, "granary_hall", new Vector3(26f, cy, -64f), 0f, 1.02f, "镇远宗祠", font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(13f, cy, -64f), 0f, Vector3.One);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(31.2f, cy, -58f), -MathF.PI * 0.5f, Vector3.One * 0.85f);

        // Pink Blossom Trees & Warm Street Lanterns inside the Walled City
        foreach (var (bx, bz, s, yaw) in new[]
        {
            (-19.0f, -31.0f, 1.05f, 0.4f), (-19.0f, -58.0f, 1.15f, 1.2f), (19.0f, -58.0f, 1.12f, 2.1f),
            (-7.0f, -21.5f, 0.92f, 0.8f), (7.0f, -21.5f, 0.95f, 1.9f), (19.5f, -43.5f, 1.08f, 0.2f),
            (-31.0f, -44.0f, 1.00f, 2.8f), (31.0f, -44.0f, 1.00f, 0.9f),
        })
        {
            PlaceBlenderAsset(parent, "blossom_tree", new Vector3(bx, cy, bz), yaw, Vector3.One * s);
        }

        foreach (var (lx, lz) in new[]
        {
            (-5.2f, -22f), (5.2f, -22f), (-5.2f, -32f), (5.2f, -32f),
            (-5.2f, -44f), (5.2f, -44f), (-5.2f, -55f), (5.2f, -55f),
            (-18f, -22f), (18f, -22f), (-18f, -43f), (18f, -43f),
        })
        {
            PlaceBlenderAsset(parent, "village_lantern", new Vector3(lx, cy, lz), 0f, Vector3.One);
        }

        return (teleportRune, forgeFireLight, clothRacks);
    }

    // =========================================================================
    // 5. REGION B: SOUTH GATE HUB PLAZA
    // =========================================================================
    private static (List<MeshInstance3D> Incense, Vector3 IncensePos) BuildSouthGatePlaza(Node3D parent, SystemFont font)
    {
        var errandSite = MortalRules.Sites.First(s => s.Id == "errands");
        float ey = Gy(errandSite.X, errandSite.Z);
        PlaceBlenderPropWithTitle(parent, "errands_board", new Vector3(errandSite.X, ey, errandSite.Z), 0.15f, "山门驿牌", new Vector3(0, 1.571f, 0.834f), -12f, 3.2f, font);

        var shrineSite = MortalRules.Sites.First(s => s.Id == "shrine");
        float sy = Gy(shrineSite.X, shrineSite.Z);
        var shrinePos = new Vector3(shrineSite.X, sy, shrineSite.Z);
        PlaceBlenderPropWithTitle(parent, "earth_shrine", shrinePos, -0.15f, "土地祠", new Vector3(0, 2.15f, 1.32f), -14f, 4.2f, font);
        var incensePos = shrinePos + new Vector3(0f, 0.88f, 1.15f);
        var incensePuffs = BuildIncenseSmokePuffs(parent, incensePos);

        PlaceBlenderAsset(parent, "wishing_tree", new Vector3(14.0f, Gy(14.0f, -14.2f), -14.2f), 0.4f, Vector3.One * 1.1f);
        PlaceBlenderAsset(parent, "road_milestone", new Vector3(-6.2f, Gy(-6.2f, -11.5f), -11.5f), 0.1f, Vector3.One);

        // Pink blossoms framing the outer South City Wall (strictly on dry land north of Main River!)
        foreach (var (bx, bz, s) in new[]
        {
            (-11.5f, -15.5f, 1.08f), (-26.5f, -15.2f, 1.02f),
            (22.0f, -15.2f, 1.10f), (28.5f, -15.0f, 0.96f),
        })
        {
            PlaceBlenderAsset(parent, "blossom_tree", new Vector3(bx, Gy(bx, bz), bz), bx * 0.3f, Vector3.One * s);
        }

        return (incensePuffs, incensePos);
    }

    // =========================================================================
    // 6. REGION C: WEST LAKE, HARBOR PENINSULA, 3 PIERS, FLEET & ISLANDS
    // =========================================================================
    private static (List<(Node3D, float, float)> Boats, Node3D RiverFloat, MeshInstance3D RiverRipple, Vector3 RiverFloatRest)
        BuildWestLakeAndHarbor(Node3D parent, SystemFont font)
    {
        float hy = WorldTerrain.HarborGroundY;
        var boats = new List<(Node3D, float, float)>();

        // Harbor Peninsula buildings (bustling waterfront rows + stalls + lanterns!)
        var postSite = MortalRules.Sites.First(s => s.Id == "post");
        PlaceBlenderPropWithTitle(parent, "post_station", new Vector3(postSite.X, hy, postSite.Z), 0f, "青溪驿站", new Vector3(0, 2.764f, 2.676f), -24f, 8.2f, font);
        PlaceBlenderPropWithTitle(parent, "ferry_warehouse", new Vector3(-42f, hy, -7.5f), 0f, "渡口货栈", new Vector3(0, 2.65f, 2.48f), -24f, 7.6f, font);
        PlaceBlenderPavilion(parent, "mortal_inn", new Vector3(-38f, hy, 9.5f), MathF.PI, 1.0f, "望湖商楼", font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-28f, hy, 9.5f), MathF.PI, Vector3.One);
        PlaceBlenderAsset(parent, "market_stall", new Vector3(-48.0f, hy, -9.2f), 0.1f, Vector3.One * 0.92f);
        PlaceBlenderAsset(parent, "tea_shelter", new Vector3(-47.5f, hy, 9.2f), MathF.PI - 0.15f, Vector3.One * 0.92f);
        PlaceBlenderAsset(parent, "ancient_carriage", new Vector3(-25.5f, hy, 2.2f), 0.35f, Vector3.One);
        PlaceBlenderAsset(parent, "wooden_cart", new Vector3(-46.5f, hy, 3.8f), -0.4f, Vector3.One);
        PlaceBlenderAsset(parent, "wooden_cart", new Vector3(-34.5f, hy, 2.0f), 0.8f, Vector3.One);
        foreach (var (lx, lz) in new[] { (-24f, -3f), (-35f, -3f), (-46f, -3f), (-24f, 5f), (-35f, 5f), (-46f, 5f) })
            PlaceBlenderAsset(parent, "village_lantern", new Vector3(lx, hy, lz), 0f, Vector3.One);

        var pileMat = ArtKit.CreateWoodPlankMat(Vector2.One);
        pileMat.AlbedoColor = new Color(0.48f, 0.39f, 0.32f);
        var mainPier = BuildHarborPier(parent, WorldTerrain.HarborPiers[0], pileMat);
        var fishPier = BuildHarborPier(parent, WorldTerrain.HarborPiers[2], pileMat);
        BuildHarborPier(parent, WorldTerrain.HarborPiers[1], pileMat);
        AddSign(mainPier, new Vector3(0f, 2.6f, 2.7f), "青溪渡口", new Color(1.0f, 0.90f, 0.65f), font, fontSize: 30);
        AddSign(fishPier, new Vector3(0f, 2.5f, 2.7f), "江湾钓栈", new Color(0.84f, 0.96f, 1.0f), font, fontSize: 28);

        // River Fishing Float & Ripple at South Fishing Pier tip
        var riverFloatRest = new Vector3(-44.5f, WorldTerrain.WaterLevel + 0.08f, 23.2f);
        var riverFloat = new Node3D { Position = riverFloatRest, Visible = false };
        parent.AddChild(riverFloat);
        AddCylinder(riverFloat, Vector3.Zero, 0.07f, 0.36f, MakeMat(new Color(0.96f, 0.30f, 0.22f), 0.35f), segments: 8);
        AddCylinder(riverFloat, new Vector3(0, 0.20f, 0), 0.04f, 0.18f, MakeMat(new Color(0.98f, 0.94f, 0.80f), 0.35f), segments: 8);

        var riverRipple = new MeshInstance3D
        {
            Position = new Vector3(riverFloatRest.X, WorldTerrain.WaterLevel + 0.03f, riverFloatRest.Z),
            Mesh = new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.29f, Rings = 16, RingSegments = 6 },
            MaterialOverride = MakeMat(new Color(0.86f, 0.96f, 1.0f), 0.2f, emission: new Color(0.74f, 0.92f, 1.0f), emissionEnergy: 0.7f),
            Visible = false,
        };
        parent.AddChild(riverRipple);

        // Harbor Fleet: Tall Chinese Sailboat + Merchant Barge + 5 Canopy Boats!
        float wy = WorldTerrain.WaterLevel - 0.12f;
        void AddFloatingShip(string stem, Vector3 pos, float yaw, float scale, float phase)
        {
            var ship = PlaceBlenderAsset(parent, stem, pos, yaw, Vector3.One * scale);
            boats.Add((ship, pos.Y, phase));
        }

        AddFloatingShip("tall_sailboat", new Vector3(-58.5f, wy, 9.5f), 0.35f, 1.12f, 0.0f);
        AddFloatingShip("merchant_barge", new Vector3(-62.0f, wy, -4.55f), 0.12f, 1.05f, 1.1f);
        AddFloatingShip("canopy_boat", new Vector3(-55.4f, wy, -11.1f), 0f, 1.0f, 2.0f);
        AddFloatingShip("canopy_boat", new Vector3(-51.5f, wy, 20.5f), -0.45f, 0.95f, 2.9f);
        AddFloatingShip("canopy_boat", new Vector3(-34.5f, wy, 19.8f), 0.55f, 0.95f, 3.8f);
        AddFloatingShip("canopy_boat", new Vector3(-16.5f, wy, 6.5f), -0.85f, 0.92f, 4.7f);
        AddFloatingShip("canopy_boat", new Vector3(-16.0f, wy, 13.5f), -0.60f, 0.90f, 5.4f);

        // Lake Islands: 1) Pavilion Island (-68, 4), 2) Two Rocky Pine Islets (-46, 30) & (-35, 34)
        PlaceBlenderAsset(parent, "lotus_pavilion", new Vector3(-68f, 1.15f, 4f), 0.3f, Vector3.One * 1.15f);
        PlaceBlenderAsset(parent, "scholar_pine", new Vector3(-72.5f, 0.85f, 2.5f), 0.6f, Vector3.One * 1.1f);
        PlaceBlenderAsset(parent, "scholar_pine", new Vector3(-64.2f, 0.80f, 6.2f), 1.4f, Vector3.One * 0.95f);

        PlaceBlenderAsset(parent, "scholar_pine", new Vector3(-46.5f, 0.95f, 30.0f), 0.4f, Vector3.One * 1.15f);
        PlaceBlenderAsset(parent, "scholar_pine", new Vector3(-35.0f, 0.80f, 34.0f), 1.9f, Vector3.One * 0.95f);

        // West Shore Waterfront Pavilions & Stepped Stone Jetty (-70, -28)
        PlaceBlenderAsset(parent, "mortal_inn", new Vector3(-71f, 1.45f, -28.5f), 0.65f, Vector3.One * 1.02f);
        PlaceBlenderAsset(parent, "roadside_pavilion", new Vector3(-65.5f, 1.35f, -24.5f), 0.55f, Vector3.One * 0.95f);
        var jettyStone = ArtKit.CreateCourtyardStoneMat(new Vector2(2.2f, 1.6f));
        AddBox(parent, new Vector3(-63.2f, 0.72f, -22.2f), new Vector3(3.4f, 1.2f, 2.8f), jettyStone);
        AddBox(parent, new Vector3(-61.8f, 0.36f, -21.2f), new Vector3(2.8f, 0.9f, 2.4f), jettyStone);
        AddBox(parent, new Vector3(-60.6f, 0.04f, -20.4f), new Vector3(2.4f, 0.6f, 2.2f), jettyStone);
        AddFloatingShip("canopy_boat", new Vector3(-58.5f, wy, -22.5f), 0.95f, 0.95f, 6.1f);

        // Floating Lotus Clusters around the West Lake & South Creek Bay
        foreach (var (lx, lz, s) in new[]
        {
            (-60f, 18f, 1.2f), (-52f, 26f, 1.1f), (-30f, 24f, 1.0f), (-15f, 19f, 1.0f),
            (-62f, -15f, 1.1f), (-32f, -13f, 1.0f), (16f, 49f, 1.25f), (21f, 55f, 1.2f), (14f, 57f, 1.1f),
        })
        {
            PlaceBlenderAsset(parent, "lotus_cluster", new Vector3(lx, WorldTerrain.WaterLevel + 0.03f, lz), lx * 0.7f, Vector3.One * s);
        }

        return (boats, riverFloat, riverRipple, riverFloatRest);
    }

    private static Node3D BuildHarborPier(Node3D parent, HarborPier pier, Material pileMat)
    {
        // The GLB origin is the shore end, with its treads at +0.14 and length along +Z.
        const float modelDeckHeight = 0.14f;
        float modelY = WorldTerrain.PierDeckY - modelDeckHeight;
        var scale = new Vector3(pier.Width / 4.4f, 1f, pier.Length / 6.4f);
        var deck = PlaceBlenderAsset(parent, "wooden_pier", new Vector3(pier.ShoreX, modelY, pier.ShoreZ),
            pier.FacesWest ? -MathF.PI * 0.5f : 0f, scale);

        // Extend the existing bollards from their GLB bases down into the riverbed.
        foreach (float along in new[] { 0.8f, 2.4f, 4.0f, 5.6f, 6.25f })
        {
            foreach (float across in new[] { -2.08f, 2.08f })
            {
                var (x, z) = pier.At(along * scale.Z, across * scale.X);
                float bottom = WorldTerrain.GetTerrainMeshHeight(x, z) - modelY - 0.1f;
                const float top = -0.38f;
                if (bottom < top)
                    AddCylinder(deck, new Vector3(across, (bottom + top) * 0.5f, along), 0.136f, top - bottom, pileMat, segments: 10);
            }
        }

        return deck;
    }

    // =========================================================================
    // 7. REGION D: DETAILED 3D MULTIMESH TERRACED FARMLAND, WATERWHEEL & SOUTH BAY
    // =========================================================================
    private static (
        Node3D RiceSprouts,
        Node3D RiceMature,
        Node3D WaterwheelRotor,
        List<MeshInstance3D> TeaSteam,
        Vector3 TeaPotPos,
        List<Node3D> KoiFish,
        Node3D FishingFloat,
        MeshInstance3D FishingRipple,
        Vector3 FloatRestPos,
        Vector3 PondCenter)
        BuildFarmlandWaterwheelAndSouthBay(Node3D parent, ShaderMaterial waterMat, SystemFont font)
    {
        // Interactive Farm Plot (南畦稻田 at (6, 12))
        var farmSite = MortalRules.Sites.First(s => s.Id == "farm");
        float fy = Gy(farmSite.X, farmSite.Z);
        var (riceSprouts, riceMature) = BuildInteractiveRiceField(parent, new Vector3(farmSite.X, fy, farmSite.Z));

        // Richly sculpted terraced paddies with textured soil, flooded water sheen, wooden fences,
        // thatched farmer shelters, AND thousands of 3D MultiMesh swaying rice stalks & emerald shoots!
        var bundMat = ArtKit.CreateEarthPathMat(new Vector2(2.8f, 2.2f));
        var soilMat = ArtKit.CreateSoilFurrowMat(new Vector2(3.6f, 2.6f));
        var fenceWoodMat = MakeMat(new Color(0.46f, 0.34f, 0.22f), 0.88f);
        var strawMat = MakeMat(new Color(0.82f, 0.68f, 0.32f), 0.92f);
        var paddySheenMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.22f, 0.48f, 0.44f, 0.46f),
            Roughness = 0.12f,
            Metallic = 0.10f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };

        // 0 = lush green rice shoots (flooded paddy), 1 = vibrant golden ripe rice, 2 = dark-soil vegetable rows
        (float x, float z, float w, float d, float yaw, int style)[] plots =
        [
            (7.0f,  4.2f,  9.2f, 5.8f,  0.07f, 0),
            (17.5f, 4.5f,  9.6f, 6.0f, -0.05f, 1),
            (28.5f, 3.8f,  9.8f, 6.2f,  0.06f, 0),
            (16.8f, 11.8f, 9.4f, 5.8f,  0.04f, 1),
            (28.0f, 11.5f, 9.6f, 6.2f, -0.06f, 2),
            (36.0f, 9.2f,  6.8f, 5.2f,  0.12f, 1),
            (4.8f,  21.5f, 8.8f, 6.4f, -0.05f, 1),
            (29.0f, 20.5f, 9.4f, 6.2f,  0.05f, 0),
            (36.2f, 23.2f, 6.8f, 5.4f, -0.10f, 1),
            (4.5f,  30.2f, 9.4f, 6.4f,  0.06f, 2),
            (26.5f, 29.8f, 8.8f, 6.2f, -0.08f, 1),
            (4.0f,  38.8f, 8.8f, 5.8f, -0.04f, 1),
            (15.2f, 38.0f, 9.0f, 5.8f,  0.05f, 0),
            // East bank paddies across the creek (northeast of Bamboo Grove!)
            (55.5f, 3.5f,  9.2f, 6.2f,  0.10f, 1),
            (56.5f, 13.0f, 9.4f, 6.4f, -0.08f, 0),
            (56.0f, 22.5f, 8.8f, 5.8f,  0.06f, 1),
        ];

        var goldTransforms = new List<Transform3D>(4096);
        var greenTransforms = new List<Transform3D>(4096);
        var vegTransforms = new List<Transform3D>(1024);
        var rng = new Random(2026);

        // Recessed paddy bed floor (warm golden stubble for ripe rice, wet dark soil + water sheen for emerald rice, tilled soil for veggies)
        var goldBedMat = MakeMat(new Color(0.56f, 0.44f, 0.16f), 0.90f);
        var greenBedMat = MakeMat(new Color(0.20f, 0.34f, 0.14f), 0.72f);

        foreach (var (px, pz, w, d, yaw, style) in plots)
        {
            float py = Gy(px, pz);
            var g = new Node3D { Position = new Vector3(px, py, pz), Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(g);

            // Sculpted raised earthen bund border (4 separate perimeter berms so interior sits recessed like real terraced paddies!)
            float rimH = 0.24f, rimT = 0.42f;
            AddBox(g, new Vector3(0, rimH * 0.5f, -d * 0.5f), new Vector3(w + rimT, rimH, rimT), bundMat);
            AddBox(g, new Vector3(0, rimH * 0.5f,  d * 0.5f), new Vector3(w + rimT, rimH, rimT), bundMat);
            AddBox(g, new Vector3(-w * 0.5f, rimH * 0.5f, 0), new Vector3(rimT, rimH, d + rimT), bundMat);
            AddBox(g, new Vector3( w * 0.5f, rimH * 0.5f, 0), new Vector3(rimT, rimH, d + rimT), bundMat);

            // Recessed paddy bed floor
            var bedMat = style == 1 ? goldBedMat : (style == 0 ? greenBedMat : soilMat);
            AddBox(g, new Vector3(0, 0.06f, 0), new Vector3(w - 0.1f, 0.08f, d - 0.1f), bedMat);
            if (style == 0)
            {
                AddWaterPlane(g, new Vector3(0, 0.125f, 0), new Vector2(w - 0.25f, d - 0.25f), paddySheenMat);
            }

            // Populate lush velvety 3D crop sheaves (dense overlapping arched stalks -> zero spiky sparse gaps!)
            float cosY = MathF.Cos(yaw), sinY = MathF.Sin(yaw);
            float spacingX = style == 2 ? 0.74f : 0.48f;
            float spacingZ = style == 2 ? 0.88f : 0.46f;
            int cols = Math.Max(4, (int)((w - 0.6f) / spacingX));
            int rows = Math.Max(4, (int)((d - 0.6f) / spacingZ));

            for (int r = 0; r < rows; r++)
            {
                float lz = -d * 0.5f + 0.42f + (d - 0.84f) * (r / (float)Math.Max(1, rows - 1));
                if (style == 2)
                {
                    AddBox(g, new Vector3(0, 0.14f, lz), new Vector3(w - 0.65f, 0.15f, 0.46f), soilMat);
                }
                for (int c = 0; c < cols; c++)
                {
                    float lx = -w * 0.5f + 0.42f + (w - 0.84f) * (c / (float)Math.Max(1, cols - 1));
                    lx += (float)(rng.NextDouble() - 0.5) * 0.16f;
                    float lzj = lz + (float)(rng.NextDouble() - 0.5) * 0.14f;

                    float wx = px + lx * cosY + lzj * sinY;
                    float wz = pz - lx * sinY + lzj * cosY;
                    if (WorldTerrain.SignedWaterDistance(wx, wz) < 1.25f) continue;

                    float sc = 0.88f + (float)rng.NextDouble() * 0.34f;
                    float rotY = (float)(rng.NextDouble() * MathF.PI * 2f);
                    var basis = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.12f, rotY, (float)(rng.NextDouble() - 0.5) * 0.12f))
                                     .Scaled(new Vector3(sc, sc * (style == 1 ? 1.12f : 0.90f), sc));
                    float cyY = py + (style == 2 ? 0.24f : 0.10f);
                    var xf = new Transform3D(basis, new Vector3(wx, cyY, wz));

                    if (style == 1) goldTransforms.Add(xf);
                    else if (style == 0) greenTransforms.Add(xf);
                    else vegTransforms.Add(xf);
                }
            }

            // Rustic low wooden fence posts along one edge of select plots
            if (style != 2 && (int)MathF.Abs(px) % 2 == 0)
            {
                int posts = Math.Max(3, (int)(w / 1.8f));
                for (int i = 0; i <= posts; i++)
                {
                    float fx = -w * 0.5f + w * (i / (float)posts);
                    AddCylinder(g, new Vector3(fx, 0.44f, d * 0.5f + 0.15f), 0.045f, 0.72f, fenceWoodMat, segments: 6);
                }
                AddBox(g, new Vector3(0, 0.56f, d * 0.5f + 0.15f), new Vector3(w, 0.06f, 0.07f), fenceWoodMat);
            }
        }

        // Render dense velvety drooping rice sheaves & leafy vegetables in 3 ultra-fast MultiMeshInstance3D draw calls!
        AddCropMultiMesh(parent, "GoldenRiceMultiMesh", BuildArchedSheafMesh(0.42f, 0.76f, droop: 0.28f),
            ArtKit.CreateFoliageMat(new Color(0.76f, 0.56f, 0.14f), new Color(1.00f, 0.88f, 0.34f), windStrength: 0.075f), goldTransforms);
        AddCropMultiMesh(parent, "EmeraldPaddyMultiMesh", BuildArchedSheafMesh(0.36f, 0.56f, droop: 0.18f),
            ArtKit.CreateFoliageMat(new Color(0.20f, 0.48f, 0.14f), new Color(0.56f, 0.82f, 0.26f), windStrength: 0.055f), greenTransforms);
        AddCropMultiMesh(parent, "VegetableMultiMesh", new SphereMesh { Radius = 0.25f, Height = 0.28f, RadialSegments = 8, Rings = 5 },
            MakeMat(new Color(0.22f, 0.54f, 0.20f), 0.78f), vegTransforms);

        // Rustic Thatched Field Shelters (2田间茅草凉棚) & Golden Haystacks tucked along farmland paths!
        foreach (var (sx, sz, yaw) in new[] { (11.5f, 33.5f, 0.25f), (33.0f, 27.5f, -0.45f) })
        {
            var sh = new Node3D { Position = new Vector3(sx, Gy(sx, sz), sz), Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(sh);
            foreach (var (cx, cz) in new[] { (-1.1f, -0.9f), (1.1f, -0.9f), (-1.1f, 0.9f), (1.1f, 0.9f) })
                AddCylinder(sh, new Vector3(cx, 1.05f, cz), 0.075f, 2.1f, fenceWoodMat, segments: 6);
            AddCone(sh, new Vector3(0, 2.38f, 0), 2.05f, 1.05f, strawMat);
            AddBox(sh, new Vector3(0, 0.35f, 0), new Vector3(1.4f, 0.12f, 0.55f), fenceWoodMat);
        }
        foreach (var (hx, hz, hs) in new[] { (10.5f, 20.5f, 1.0f), (11.8f, 22.0f, 0.85f), (24.5f, 21.0f, 0.95f), (-10.5f, 46.5f, 1.05f) })
        {
            float hy = Gy(hx, hz);
            AddCylinder(parent, new Vector3(hx, hy + 0.42f * hs, hz), 0.70f * hs, 0.84f * hs, strawMat, segments: 10);
            AddCone(parent, new Vector3(hx, hy + 1.24f * hs, hz), 0.78f * hs, 0.90f * hs, strawMat);
        }

        // Tea Shelter (山风茶棚 at (-3.5, 22)) + rising tea steam
        var teaSite = MortalRules.Sites.First(s => s.Id == "tea");
        var teaPos = new Vector3(teaSite.X, Gy(teaSite.X, teaSite.Z), teaSite.Z);
        PlaceBlenderPropWithTitle(parent, "tea_shelter", teaPos, 0.15f, "山风茶棚", new Vector3(0, 2.224f, 2.235f), -24f, 6.0f, font);
        var (teaSteam, teaPotPos) = BuildTeaSteamPuffs(parent, teaPos + new Vector3(-0.55f, 1.32f, 0.60f));

        // Central Farmland Courtyard (田心农家院) & Stone Mill (石磨晒谷场)
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(15.5f, Gy(15.5f, 20.5f), 20.5f), 0.08f, Vector3.One);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(15.5f, Gy(15.5f, 28.0f), 28.0f), -0.12f, Vector3.One * 0.92f);
        PlaceBlenderAsset(parent, "stone_mill", new Vector3(23.5f, Gy(23.5f, 24.0f) + 0.03f, 24.0f), 0.15f, Vector3.One);

        // Western Roadside Farm Cottages & South Slope Hamlet
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-5.5f, Gy(-5.5f, 5.5f), 5.5f), 0.25f, Vector3.One * 0.94f);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-6.5f, Gy(-6.5f, 34.5f), 34.5f), 0.35f, Vector3.One * 0.94f);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-21.0f, Gy(-21f, 47f), 47.0f), 0.42f, Vector3.One);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(-14.0f, Gy(-14f, 54.5f), 54.5f), -0.25f, Vector3.One * 0.95f);

        // East Bank Waterwheel Mill (溪畔水车磨坊 at (39.2, 16) with spinning wheel dipping directly into Meandering Creek at X=42.8!)
        float wwy = Gy(39.2f, 16.0f);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(39.2f, wwy, 16.0f), MathF.PI * 0.5f, Vector3.One * 0.96f);
        var wwFrame = PlaceBlenderAsset(parent, "waterwheel_frame", new Vector3(42.5f, WorldTerrain.WaterLevel + 0.18f, 16.0f), MathF.PI * 0.5f, Vector3.One * 1.15f);
        var waterwheelRotor = new Node3D { Name = "WaterwheelRotor", Position = new Vector3(0, 1.68f, 0) };
        wwFrame.AddChild(waterwheelRotor);
        var wwWheel = InstantiateBlenderModel("waterwheel_wheel");
        if (wwWheel is not null) waterwheelRotor.AddChild(wwWheel);

        // Farmland pink blossoms (strictly on dry banks!)
        foreach (var (bx, bz, s) in new[]
        {
            (-1.5f, 3.5f, 1.05f), (34.5f, 15.0f, 1.12f), (37.5f, 11.0f, 0.96f),
            (-11.0f, 38.0f, 1.10f), (-23.0f, 53.0f, 1.18f), (51.0f, 9.0f, 1.00f),
        })
        {
            PlaceBlenderAsset(parent, "blossom_tree", new Vector3(bx, Gy(bx, bz), bz), bz * 0.4f, Vector3.One * s);
        }

        // South Creek Bay (凡居荷塘 at (17.5, 53.5)) — Koi Fish, Fishing Float & Ripple
        var pondCenter = new Vector3(17.5f, WorldTerrain.WaterLevel + 0.02f, 53.5f);
        var koiRoot = new Node3D { Position = pondCenter };
        parent.AddChild(koiRoot);
        var koiList = new List<Node3D>();
        var koiColors = new[] { new Color(0.98f, 0.42f, 0.16f), new Color(0.98f, 0.88f, 0.44f), new Color(0.96f, 0.96f, 0.96f), new Color(0.95f, 0.30f, 0.20f) };
        for (int i = 0; i < 4; i++)
        {
            var koi = new Node3D();
            AddBox(koi, Vector3.Zero, new Vector3(0.16f, 0.10f, 0.44f), MakeMat(koiColors[i], 0.35f));
            koiRoot.AddChild(koi);
            koiList.Add(koi);
        }

        var floatRest = new Vector3(13.6f, WorldTerrain.WaterLevel + 0.08f, 53.5f);
        var fishingFloat = new Node3D { Position = floatRest, Visible = false };
        parent.AddChild(fishingFloat);
        AddCylinder(fishingFloat, Vector3.Zero, 0.06f, 0.32f, MakeMat(new Color(0.96f, 0.32f, 0.22f), 0.35f), segments: 8);

        var fishingRipple = new MeshInstance3D
        {
            Position = new Vector3(floatRest.X, WorldTerrain.WaterLevel + 0.03f, floatRest.Z),
            Mesh = new TorusMesh { InnerRadius = 0.20f, OuterRadius = 0.26f, Rings = 14, RingSegments = 6 },
            MaterialOverride = MakeMat(new Color(0.86f, 0.96f, 1.0f), 0.2f, emission: new Color(0.74f, 0.92f, 1.0f), emissionEnergy: 0.7f),
            Visible = false,
        };
        parent.AddChild(fishingRipple);

        return (riceSprouts, riceMature, waterwheelRotor, teaSteam, teaPotPos, koiList, fishingFloat, fishingRipple, floatRest, pondCenter);
    }

    private static ArrayMesh BuildArchedSheafMesh(float spread, float height, float droop)
    {
        // Soft, drooping 5-frond arched rice sheaf (fans gently outward like heavy sunlit grain ears — zero spiky cones!)
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int fronds = 5;
        for (int b = 0; b < fronds; b++)
        {
            float ang = b * (MathF.PI * 2f / fronds);
            float dx = MathF.Cos(ang);
            float dz = MathF.Sin(ang);
            float px = -dz * (spread * 0.28f);
            float pz = dx * (spread * 0.28f);

            var baseL = new Vector3(-px, 0f, -pz);
            var baseR = new Vector3(px, 0f, pz);
            var midL = new Vector3(dx * spread * 0.45f - px * 0.85f, height * 0.68f, dz * spread * 0.45f - pz * 0.85f);
            var midR = new Vector3(dx * spread * 0.45f + px * 0.85f, height * 0.68f, dz * spread * 0.45f + pz * 0.85f);
            var tip = new Vector3(dx * spread * 1.05f, height - droop, dz * spread * 1.05f);

            // Lower quad (UV.y: 1.0 at root -> 0.42 at bend)
            st.SetUV(new Vector2(0, 1.0f)); st.AddVertex(baseL);
            st.SetUV(new Vector2(1, 1.0f)); st.AddVertex(baseR);
            st.SetUV(new Vector2(1, 0.42f)); st.AddVertex(midR);

            st.SetUV(new Vector2(0, 1.0f)); st.AddVertex(baseL);
            st.SetUV(new Vector2(1, 0.42f)); st.AddVertex(midR);
            st.SetUV(new Vector2(0, 0.42f)); st.AddVertex(midL);

            // Upper drooping grain ear triangle (UV.y: 0.42 -> 0.0 at sunlit tip!)
            st.SetUV(new Vector2(0, 0.42f)); st.AddVertex(midL);
            st.SetUV(new Vector2(1, 0.42f)); st.AddVertex(midR);
            st.SetUV(new Vector2(0.5f, 0.0f)); st.AddVertex(tip);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildTuftMesh(float radius, float height) => BuildArchedSheafMesh(radius, height, droop: height * 0.16f);

    // =========================================================================
    // 8C. LUSH MEADOW GRASS, WILDFLOWERS, FORESTED HILLS & DRIFTING PETALS
    // =========================================================================
    private static void BuildMeadowGrassFlowersAndForest(Node3D parent)
    {
        var grassTransforms = new List<Transform3D>(3500);
        var whiteFlowerXfs = new List<Transform3D>(300);
        var goldFlowerXfs = new List<Transform3D>(300);
        var hillCanopyDark = new List<Transform3D>(250);
        var hillCanopyLight = new List<Transform3D>(250);
        var rng = new Random(888);

        for (float x = -74f; x <= 76f; x += 2.1f)
        {
            for (float z = -54f; z <= 68f; z += 2.1f)
            {
                // Keep Walled City interior, Harbor Quay, Bridges & core roads tidy
                if (x >= -37.5f && x <= 37.5f && z >= -75.5f && z <= -16.5f) continue;
                if (x >= -53.0f && x <= -21.0f && z >= -14.0f && z <= 17.0f) continue;
                if (WorldTerrain.IsOnBridge(x, z) || WorldTerrain.IsOnPier(x, z)) continue;
                if (x >= -1f && x <= 42f && z >= 0f && z <= 42f) continue; // Don't clutter inside rice paddies
                if (DistanceToRoads(x, z) < 1.1f) continue;

                float wd = WorldTerrain.SignedWaterDistance(x, z);
                if (wd < 1.1f) continue;

                float jx = x + (float)(rng.NextDouble() - 0.5) * 1.5f;
                float jz = z + (float)(rng.NextDouble() - 0.5) * 1.5f;
                if (DistanceToMountainTrail(jx, jz) < 0.22f) continue;
                float y = WorldTerrain.GetTerrainMeshHeight(jx, jz);
                if (y > 9.0f) continue;

                if (rng.NextDouble() < 0.62)
                {
                    float s = 0.65f + (float)rng.NextDouble() * 0.60f;
                    var b = Basis.FromEuler(new Vector3(0, (float)rng.NextDouble() * 6.28f, 0))
                                 .Scaled(new Vector3(s, s * 0.85f, s));
                    grassTransforms.Add(new Transform3D(b, new Vector3(jx, y - 0.02f, jz)));
                }
                if (rng.NextDouble() < 0.085)
                {
                    float s = 0.75f + (float)rng.NextDouble() * 0.55f;
                    var b = Basis.FromEuler(new Vector3(0, (float)rng.NextDouble() * 6.28f, 0))
                                 .Scaled(new Vector3(s, s, s));
                    var xf = new Transform3D(b, new Vector3(jx, y + 0.14f, jz));
                    if (rng.NextDouble() < 0.55) whiteFlowerXfs.Add(xf);
                    else goldFlowerXfs.Add(xf);
                }
            }
        }

        // Clothe the surrounding mountain basin ridges & slopes with rich layered forest canopies!
        for (float x = -104f; x <= 104f; x += 6.2f)
        {
            for (float z = -98f; z <= 82f; z += 6.2f)
            {
                bool onOuterSlope = MathF.Abs(x) > 74f || z < -74f || (x > 52f && z < -18f) || (x < -46f && z < -46f);
                if (!onOuterSlope) continue;
                float wd = WorldTerrain.SignedWaterDistance(x, z);
                if (wd < 1.5f) continue;

                float jx = x + (float)(rng.NextDouble() - 0.5) * 3.8f;
                float jz = z + (float)(rng.NextDouble() - 0.5) * 3.8f;
                float y = WorldTerrain.GetTerrainMeshHeight(jx, jz);
                if (y < 1.2f || y > 18.5f) continue;

                float s = 1.6f + (float)rng.NextDouble() * 1.9f;
                var b = Basis.FromEuler(new Vector3((float)(rng.NextDouble() - 0.5) * 0.2f, (float)rng.NextDouble() * 6.28f, 0))
                             .Scaled(new Vector3(s * 1.15f, s * 0.78f, s * 1.10f));
                var xf = new Transform3D(b, new Vector3(jx, y + s * 0.45f, jz));
                if (rng.NextDouble() < 0.55) hillCanopyDark.Add(xf);
                else hillCanopyLight.Add(xf);
            }
        }

        AddCropMultiMesh(parent, "MeadowGrassMultiMesh", BuildArchedSheafMesh(0.32f, 0.44f, droop: 0.10f),
            ArtKit.CreateFoliageMat(new Color(0.22f, 0.46f, 0.16f), new Color(0.46f, 0.74f, 0.24f), windStrength: 0.055f), grassTransforms);

        var bloomMesh = new SphereMesh { Radius = 0.12f, Height = 0.14f, RadialSegments = 6, Rings = 4 };
        AddCropMultiMesh(parent, "WhiteWildflowers", bloomMesh, MakeMat(new Color(0.98f, 0.96f, 0.88f), 0.70f), whiteFlowerXfs);
        AddCropMultiMesh(parent, "GoldWildflowers", bloomMesh, MakeMat(new Color(0.98f, 0.84f, 0.28f), 0.70f), goldFlowerXfs);

        var treeBlob = new SphereMesh { Radius = 1.25f, Height = 1.9f, RadialSegments = 9, Rings = 6 };
        AddCropMultiMesh(parent, "HillsideForestDark", treeBlob, MakeMat(new Color(0.16f, 0.36f, 0.16f), 0.88f), hillCanopyDark);
        AddCropMultiMesh(parent, "HillsideForestLight", treeBlob, MakeMat(new Color(0.28f, 0.50f, 0.18f), 0.86f), hillCanopyLight);
    }

    private static void BuildDriftingBlossomPetals(Node3D parent)
    {
        var proc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(48f, 4f, 44f),
            Direction = new Vector3(0.75f, -0.35f, 0.35f),
            Spread = 24f,
            InitialVelocityMin = 1.0f,
            InitialVelocityMax = 2.1f,
            Gravity = new Vector3(0, -0.18f, 0),
            ScaleMin = 0.12f,
            ScaleMax = 0.24f,
            Color = new Color(1.0f, 0.76f, 0.86f, 0.82f),
        };
        var petalMesh = new PlaneMesh { Size = new Vector2(0.45f, 0.30f) };
        petalMesh.Material = MakeMat(new Color(1.0f, 0.78f, 0.88f), 0.45f, emission: new Color(0.96f, 0.68f, 0.80f), emissionEnergy: 0.25f);
        parent.AddChild(new GpuParticles3D
        {
            Name = "DriftingBlossomPetals",
            Position = new Vector3(0f, 11f, -24f),
            Amount = 140,
            Lifetime = 9.0f,
            Preprocess = 4.0f,
            ProcessMaterial = proc,
            DrawPass1 = petalMesh,
        });
    }

    private static void AddCropMultiMesh(Node3D parent, string name, Mesh mesh, Material mat, List<Transform3D> transforms)
    {
        if (transforms.Count == 0) return;
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh,
            InstanceCount = transforms.Count,
        };
        for (int i = 0; i < transforms.Count; i++)
            mm.SetInstanceTransform(i, transforms[i]);
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            MaterialOverride = mat,
        });
    }

    // =========================================================================
    // 8B. SHORELINE ECOLOGY: RIVERBANK BOULDERS & SWAYING REED CLUSTERS (MultiMesh)
    // =========================================================================
    private static void BuildShorelineEcology(Node3D parent)
    {
        var rockTransforms = new List<Transform3D>(512);
        var reedTransforms = new List<Transform3D>(1024);
        var rng = new Random(777);

        for (float x = -78f; x <= 68f; x += 2.6f)
        {
            for (float z = -54f; z <= 68f; z += 2.6f)
            {
                // Skip stone Harbor Quay, Walled City walls & bridges
                if (x >= -53.5f && x <= -20.5f && z >= -14.5f && z <= 17.5f) continue;
                if (x >= -38.5f && x <= 38.5f && z >= -76.5f && z <= -14.5f) continue;
                if (WorldTerrain.IsOnBridge(x, z) || WorldTerrain.IsOnPier(x, z)) continue;

                float wd = WorldTerrain.SignedWaterDistance(x, z);
                if (wd >= -0.35f && wd <= 1.25f)
                {
                    float jx = x + (float)(rng.NextDouble() - 0.5) * 1.4f;
                    float jz = z + (float)(rng.NextDouble() - 0.5) * 1.4f;
                    if (WorldTerrain.IsOnBridge(jx, jz)) continue;
                    float y = WorldTerrain.GetTerrainMeshHeight(jx, jz);

                    double roll = rng.NextDouble();
                    if (roll < 0.30)
                    {
                        // Natural rounded river boulder sitting half-submerged along the bank
                        float s = 0.45f + (float)rng.NextDouble() * 0.65f;
                        var b = Basis.FromEuler(new Vector3((float)rng.NextDouble() * 0.4f, (float)rng.NextDouble() * 6.28f, (float)rng.NextDouble() * 0.4f))
                                     .Scaled(new Vector3(s * 1.25f, s * 0.68f, s * 1.05f));
                        rockTransforms.Add(new Transform3D(b, new Vector3(jx, MathF.Max(WorldTerrain.WaterLevel - 0.1f, y - 0.06f), jz)));
                    }
                    else if (roll < 0.68)
                    {
                        // Swaying emerald shoreline reeds
                        for (int k = 0; k < 2; k++)
                        {
                            float rx = jx + (float)(rng.NextDouble() - 0.5) * 0.8f;
                            float rz = jz + (float)(rng.NextDouble() - 0.5) * 0.8f;
                            float s = 0.75f + (float)rng.NextDouble() * 0.55f;
                            var b = Basis.FromEuler(new Vector3(0, (float)rng.NextDouble() * 6.28f, 0))
                                         .Scaled(new Vector3(s, s * 1.15f, s));
                            reedTransforms.Add(new Transform3D(b, new Vector3(rx, MathF.Max(WorldTerrain.WaterLevel - 0.05f, y - 0.04f), rz)));
                        }
                    }
                }
            }
        }

        var rockMesh = new SphereMesh { Radius = 0.65f, Height = 1.1f, RadialSegments = 7, Rings = 4 };
        AddCropMultiMesh(parent, "ShoreBoulders", rockMesh, MakeMat(new Color(0.36f, 0.41f, 0.40f), 0.92f), rockTransforms);
        AddCropMultiMesh(parent, "ShoreReeds", BuildTuftMesh(0.28f, 1.15f),
            ArtKit.CreateFoliageMat(new Color(0.18f, 0.42f, 0.20f), new Color(0.38f, 0.62f, 0.26f), windStrength: 0.08f), reedTransforms);
    }

    // =========================================================================
    // 8. REGION E & F: BAMBOO GROVE, FOUR CORNER WONDERS & BASIN MOUNTAIN RING
    // =========================================================================
    private static void BuildBambooGroveAndMountainWonders(Node3D parent, SystemFont font)
    {
        // 8A. Southeast Bamboo Grove Pavilion (十里长亭 at (60, 48)) & Secluded Cottage (68, 60)
        var pavSite = MortalRules.Sites.First(s => s.Id == "pavilion");
        float py = Gy(pavSite.X, pavSite.Z);
        PlaceBlenderPropWithTitle(parent, "roadside_pavilion", new Vector3(pavSite.X, py, pavSite.Z), -0.45f, "竹林长亭", new Vector3(0, 2.85f, 1.95f), -18f, 6.2f, font);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(68f, Gy(68f, 60f), 60f), -0.65f, Vector3.One * 0.82f);

        // Dense Emerald Bamboo Forest across the Southeast corner (X in [44, 84], Z in [28, 70])
        (float x, float z, float s)[] bambooSpots =
        [
            (46f, 34f, 1.15f), (52f, 32f, 1.20f), (58f, 30f, 1.10f), (65f, 32f, 1.25f), (72f, 34f, 1.18f),
            (48f, 41f, 1.12f), (54f, 39f, 1.05f), (67f, 40f, 1.22f), (74f, 42f, 1.25f), (79f, 38f, 1.15f),
            (44f, 49f, 1.20f), (50f, 52f, 1.18f), (55f, 56f, 1.22f), (62f, 55f, 1.10f), (72f, 52f, 1.25f),
            (78f, 50f, 1.20f), (42f, 58f, 1.22f), (48f, 62f, 1.25f), (56f, 64f, 1.18f), (63f, 66f, 1.22f),
            (75f, 62f, 1.28f), (81f, 58f, 1.24f), (36f, 54f, 1.12f), (34f, 62f, 1.18f),
        ];
        for (int i = 0; i < bambooSpots.Length; i++)
        {
            var (bx, bz, s) = bambooSpots[i];
            PlaceBlenderAsset(parent, "bamboo_cluster", new Vector3(bx, Gy(bx, bz) - 0.1f, bz), i * 0.75f, Vector3.One * s);
        }

        // 8B. FOUR CORNER SCENIC WONDERS (Exact Reference Image Landmarks!)
        // 1) Northeast Giant Natural Rock Arch (天生巨石拱门 at (56, -58))
        PlaceBlenderAsset(parent, "natural_rock_arch", new Vector3(56f, 11.5f, -58f), -0.42f, Vector3.One * 1.15f);

        // 2) Northeast Cliff Summit Pavilion (最右上崖顶高亭 at (80, -54))
        PlaceBlenderAsset(parent, "roadside_pavilion", new Vector3(80f, 19.2f, -54f), -0.6f, Vector3.One * 1.25f);
        PlaceBlenderAsset(parent, "scholar_pine", new Vector3(84.5f, 19.0f, -51.5f), 0.5f, Vector3.One * 1.3f);

        // 3) Northwest Natural Water Arch (左上天然水拱洞 at (-82, -46))
        PlaceBlenderAsset(parent, "natural_rock_arch", new Vector3(-82f, WorldTerrain.WaterLevel - 1.2f, -46f), 0.55f, Vector3.One * 0.85f);

        // 4) Crimson Autumn Maples perched beside NW & NE cliffs (matching reference red accents!)
        foreach (var (mx, mz, my, s) in new[]
        {
            (-56f, -54f, 14.5f, 1.35f), (-78f, -34f, 4.5f, 1.20f), (-82f, -12f, 5.2f, 1.25f),
            (72f, -38f, 15.5f, 1.30f), (48f, -48f, 10.2f, 1.15f),
        })
        {
            PlaceBlenderAsset(parent, "maple_tree", new Vector3(mx, my, mz), mx * 0.2f, Vector3.One * s);
        }

        // 8C. 360° Basin Mountain Ring & Sculpted Landscape Peaks (keeping NE Waterfall & SW Stairs unobscured!)
        (float x, float z, float y, float s, float yaw)[] peaks =
        [
            // Northern distant mountain wall behind the Walled City
            (-58f, -84f, 2f, 2.2f, 0.4f), (-32f, -92f, 4f, 2.5f, 1.1f), (-6f, -96f, 5f, 2.8f, 2.0f),
            (22f, -94f, 4f, 2.6f, 0.7f), (48f, -86f, 3f, 2.4f, 1.8f), (76f, -76f, 5f, 2.5f, 2.6f),
            // Northeast cliffs BEHIND the Waterfall & East ridge
            (74f, -34f, 5f, 1.8f, 0.9f), (86f, -20f, 4f, 2.0f, 1.6f), (90f, 0f, 2f, 1.8f, 2.2f),
            (94f, 22f, 2f, 1.8f, 0.3f), (96f, 48f, 2f, 1.9f, 1.2f),
            // Northwest cliffs BEHIND NW Waterfall & West ridge
            (-64f, -66f, 4f, 2.0f, 1.5f), (-86f, -64f, 4f, 2.2f, 0.6f), (-94f, -34f, 2f, 2.0f, 2.1f),
            (-96f, -6f, 2f, 2.0f, 1.0f), (-94f, 24f, 2f, 1.9f, 2.7f),
            // Southwest rugged flanking peaks (positioned cleanly to the west/outer side of SW stone stairs!)
            (-90f, 52f, 1f, 2.0f, 0.5f), (-82f, 74f, 1f, 1.6f, 1.4f),
        ];
        foreach (var (x, z, y, s, yaw) in peaks)
        {
            PlaceBlenderAsset(parent, "basin_cliff_peak", new Vector3(x, y, z), yaw, new Vector3(s * 1.15f, s * 1.05f, s));
        }

        // Verdant Pines dotting the basin slopes, mountain stairs, lakeshores & cliff shoulders
        foreach (var (tx, tz, s) in new[]
        {
            (-42f, -34f, 1.20f), (-40f, -62f, 1.30f), (42f, -34f, 1.20f), (44f, -54f, 1.25f),
            (-64f, 55f, 1.30f), (-52f, 66f, 1.22f), (-38f, 54f, 1.18f), (-30f, 46f, 1.15f),
            (-8f, 60f, 1.20f), (6f, 62f, 1.15f), (32f, 52f, 1.18f), (70f, 16f, 1.28f),
            (68f, -6f, 1.22f), (-76f, -18f, 1.25f), (-74f, 38f, 1.28f),
            (-58f, 48f, 1.15f), (-44f, 52f, 1.12f), (-26f, 62f, 1.20f), (2f, 48f, 1.15f),
            (32f, 66f, 1.22f), (46f, -14f, 1.10f), (52f, -32f, 1.25f), (-40f, -44f, 1.15f),
        })
        {
            PlaceBlenderAsset(parent, "scholar_pine", new Vector3(tx, Gy(tx, tz), tz), tx * 0.5f, Vector3.One * s);
        }
    }

    // =========================================================================
    // 9. RESIDENTS & REUSABLE VISUAL HELPERS
    // =========================================================================
    private static void BuildResidents(Node3D parent, SystemFont font)
    {
        foreach (var res in MortalRules.Residents)
        {
            var r = ((res.RobeHex >> 16) & 0xFF) / 255f;
            var g = ((res.RobeHex >> 8) & 0xFF) / 255f;
            var b = (res.RobeHex & 0xFF) / 255f;
            var robe = new Color(r, g, b);
            var trim = robe.Lightened(0.28f);
            var sash = robe.Darkened(0.32f);

            var node = new Node3D { Position = new Vector3(res.X, Gy(res.X, res.Z), res.Z) };
            parent.AddChild(node);
            AddShadowDisc(node, 1.35f, 0.44f);
            var mesh = ActorVisual.CreateSculptedResident(robe, trim, sash);
            node.AddChild(mesh);
            AddSign(node, new Vector3(0, 2.32f, 0), $"{res.Name} · {res.Role}", new Color(1.0f, 0.94f, 0.78f), font, fontSize: 24);
        }
    }

    private static (Node3D Sprouts, Node3D Mature) BuildInteractiveRiceField(Node3D parent, Vector3 pos)
    {
        var g = new Node3D { Position = pos };
        parent.AddChild(g);
        var ridgeMat = MakeMat(new Color(0.54f, 0.46f, 0.34f), 0.92f);
        var soilMat = ArtKit.CreateSoilFurrowMat(new Vector2(3.0f, 2.4f));
        AddBox(g, new Vector3(0, 0.06f, 0), new Vector3(8.6f, 0.14f, 6.2f), ridgeMat);
        AddBox(g, new Vector3(0, 0.11f, 0), new Vector3(7.9f, 0.08f, 5.5f), soilMat);

        var sprouts = new Node3D { Visible = false };
        var mature = new Node3D { Visible = false };
        g.AddChild(sprouts);
        g.AddChild(mature);

        var sproutMat = ArtKit.CreateFoliageMat(new Color(0.34f, 0.64f, 0.26f), new Color(0.56f, 0.82f, 0.34f), windStrength: 0.05f);
        var matureMat = ArtKit.CreateFoliageMat(new Color(0.88f, 0.72f, 0.24f), new Color(1.0f, 0.88f, 0.38f), windStrength: 0.07f);

        for (int c = -3; c <= 3; c++)
        {
            for (int r = -2; r <= 2; r++)
            {
                var px = c * 1.02f;
                var pz = r * 0.95f;
                AddCone(sprouts, new Vector3(px, 0.34f, pz), 0.16f, 0.46f, sproutMat);
                AddCone(mature, new Vector3(px, 0.56f, pz), 0.22f, 0.88f, matureMat);
            }
        }
        return (sprouts, mature);
    }

    private static Node3D PlaceBlenderAsset(Node3D parent, string stem, Vector3 pos, float yaw, Vector3 scale)
    {
        var g = new Node3D { Position = pos, Rotation = new Vector3(0, yaw, 0), Scale = scale };
        parent.AddChild(g);
        var inst = InstantiateBlenderModel(stem);
        if (inst is not null) g.AddChild(inst);
        return g;
    }

    private static void PlaceBlenderPavilion(Node3D parent, string stem, Vector3 pos, float yaw, float scale, string title, SystemFont font)
    {
        var g = PlaceBlenderAsset(parent, stem, pos, yaw, Vector3.One * scale);
        AddShadowDisc(g, 8.8f, 0.40f);
        AddPointLight(g, new Vector3(0, 2.2f, 2.7f), new Color(1.0f, 0.78f, 0.44f), 1.25f, 7.5f);
        g.AddChild(new Label3D
        {
            Position = new Vector3(0, 3.226f, 2.789f),
            RotationDegrees = new Vector3(-24f, 0, 0),
            Text = title,
            Font = font,
            FontSize = 36,
            OutlineSize = 4,
            Modulate = new Color(0.98f, 0.90f, 0.68f),
            PixelSize = 0.009f,
        });
    }

    private static Node3D PlaceBlenderPropWithTitle(
        Node3D parent, string stem, Vector3 pos, float yaw, string title,
        Vector3 titleLocalPos, float titleTiltDeg, float shadowSize, SystemFont font)
    {
        var g = PlaceBlenderAsset(parent, stem, pos, yaw, Vector3.One);
        AddShadowDisc(g, shadowSize, 0.36f);
        g.AddChild(new Label3D
        {
            Position = titleLocalPos,
            RotationDegrees = new Vector3(titleTiltDeg, 0, 0),
            Text = title,
            Font = font,
            FontSize = 32,
            OutlineSize = 4,
            Modulate = new Color(0.98f, 0.90f, 0.68f),
            PixelSize = 0.0085f,
        });
        return g;
    }

    private static void MountPlaque(Node3D parent, Vector3 localPos, string text, float w, float h, SystemFont font, float tiltDeg = -14f)
    {
        parent.AddChild(new Label3D
        {
            Position = localPos,
            RotationDegrees = new Vector3(tiltDeg, 0, 0),
            Text = text,
            Font = font,
            FontSize = 32,
            OutlineSize = 5,
            Modulate = new Color(0.98f, 0.92f, 0.70f),
            PixelSize = 0.0085f,
        });
    }

    private static MeshInstance3D BuildHexagramArray(Node3D parent, Vector3 pos, Color runeColor)
    {
        var g = new Node3D { Position = pos };
        parent.AddChild(g);
        AddCylinder(g, new Vector3(0, 0.11f, 0), 2.85f, 0.22f, MakeMat(new Color(0.28f, 0.34f, 0.42f), 0.84f), segments: 12);
        AddCylinder(g, new Vector3(0, 0.23f, 0), 2.45f, 0.04f, MakeMat(new Color(0.20f, 0.26f, 0.36f), 0.82f), segments: 12);

        var tex = MeshKit.CreateHexagramArrayTexture(runeColor);
        var runeMat = new StandardMaterial3D
        {
            AlbedoTexture = tex,
            AlbedoColor = runeColor,
            EmissionEnabled = true,
            EmissionTexture = tex,
            Emission = runeColor,
            EmissionEnergyMultiplier = 1.25f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        var rune = new MeshInstance3D
        {
            Position = new Vector3(0, 0.265f, 0),
            Mesh = new PlaneMesh { Size = new Vector2(4.7f, 4.7f) },
            MaterialOverride = runeMat,
        };
        g.AddChild(rune);
        return rune;
    }

    private static void BuildAwakeningStele(Node3D parent, Vector3 pos, SystemFont font)
    {
        var g = new Node3D { Position = pos };
        parent.AddChild(g);
        AddShadowDisc(g, 3.6f, 0.42f);
        var stone = MakeMat(new Color(0.32f, 0.38f, 0.44f), 0.78f);
        var jade = MakeMat(new Color(0.46f, 0.88f, 0.86f), 0.32f, emission: new Color(0.34f, 0.78f, 0.82f), emissionEnergy: 0.75f);
        AddBox(g, new Vector3(0, 0.24f, 0), new Vector3(2.1f, 0.48f, 1.15f), stone);
        AddBox(g, new Vector3(0, 1.85f, 0), new Vector3(1.32f, 2.75f, 0.44f), stone);
        AddBox(g, new Vector3(0, 1.90f, 0.23f), new Vector3(0.42f, 1.85f, 0.04f), jade);
        AddSign(g, new Vector3(0, 3.55f, 0), "问心石碑 · 引气入体", new Color(0.84f, 0.96f, 1.0f), font, fontSize: 30);
    }

    private static List<MeshInstance3D> BuildIncenseSmokePuffs(Node3D parent, Vector3 basePos)
    {
        var puffs = new List<MeshInstance3D>();
        var smokeMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.92f, 0.90f, 0.86f, 0.28f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 1f,
        };
        for (int i = 0; i < 5; i++)
        {
            var puff = new MeshInstance3D
            {
                Position = basePos + new Vector3(0, 0.14f + i * 0.26f, 0),
                Mesh = new SphereMesh { Radius = 0.075f, Height = 0.15f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = smokeMat,
            };
            parent.AddChild(puff);
            puffs.Add(puff);
        }
        return puffs;
    }

    private static (List<MeshInstance3D> Steam, Vector3 PotPos) BuildTeaSteamPuffs(Node3D parent, Vector3 potPos)
    {
        var puffs = new List<MeshInstance3D>();
        var steamMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.95f, 0.92f, 0.85f, 0.34f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            Roughness = 1f,
        };
        for (int i = 0; i < 4; i++)
        {
            var puff = new MeshInstance3D
            {
                Position = potPos + new Vector3(0, 0.16f + i * 0.24f, 0),
                Mesh = new SphereMesh { Radius = 0.11f, Height = 0.22f, RadialSegments = 8, Rings = 4 },
                MaterialOverride = steamMat,
            };
            parent.AddChild(puff);
            puffs.Add(puff);
        }
        return (puffs, potPos);
    }

    public static StandardMaterial3D MakeMat(
        Color albedo, float roughness = 0.80f, float metallic = 0f, Color? emission = null, float emissionEnergy = 0f)
    {
        var mat = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = roughness,
            Metallic = metallic,
        };
        if (emission is not null)
        {
            mat.EmissionEnabled = true;
            mat.Emission = emission.Value;
            mat.EmissionEnergyMultiplier = emissionEnergy;
        }
        return mat;
    }

    public static void AddShadowDisc(Node3D parent, float diameter, float opacity = 0.46f, float yOffset = 0.040f)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, yOffset, 0),
            Mesh = new PlaneMesh { Size = new Vector2(diameter, diameter) },
            MaterialOverride = ArtKit.CreateSoftShadowMat(opacity),
        });
    }

    private static void AddWaterPlane(Node3D parent, Vector3 pos, Vector2 size, Material mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new PlaneMesh { Size = size },
            MaterialOverride = mat,
        });
    }

    private static void AddBox(Node3D parent, Vector3 pos, Vector3 size, Material mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = mat,
        });
    }

    private static void AddCylinder(Node3D parent, Vector3 pos, float radius, float height, Material mat, int segments = 16)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = segments },
            MaterialOverride = mat,
        });
    }

    private static void AddCone(Node3D parent, Vector3 pos, float radius, float height, Material mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = radius, Height = height, RadialSegments = 6 },
            MaterialOverride = mat,
        });
    }

    private static void AddPointLight(Node3D parent, Vector3 pos, Color color, float energy, float range)
    {
        parent.AddChild(new OmniLight3D
        {
            Position = pos,
            LightColor = color,
            LightEnergy = energy,
            OmniRange = range,
        });
    }

    private static void AddSign(Node3D parent, Vector3 pos, string text, Color color, SystemFont font, int fontSize = 28)
    {
        parent.AddChild(new Label3D
        {
            Position = pos,
            Text = text,
            Font = font,
            FontSize = fontSize,
            OutlineSize = 7,
            Modulate = color,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            PixelSize = 0.0095f,
        });
    }
}
