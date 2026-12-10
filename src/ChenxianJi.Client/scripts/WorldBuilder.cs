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

        // 1. Rich sunlit basin daylight, azure sky & balanced ACES contrast (vivid emerald-gold-sapphire palette)
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.20f, 0.48f, 0.82f),
            SkyHorizonColor = new Color(0.58f, 0.78f, 0.90f),
            GroundBottomColor = new Color(0.22f, 0.34f, 0.24f),
            GroundHorizonColor = new Color(0.46f, 0.62f, 0.62f),
            SunAngleMax = 28f,
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.50f, 0.60f, 0.70f),
            AmbientLightEnergy = 0.42f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.86f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.12f,
            AdjustmentSaturation = 1.18f,
            FogEnabled = true,
            FogLightColor = new Color(0.64f, 0.78f, 0.88f),
            FogDensity = 0.0009f,
            GlowEnabled = true,
            GlowIntensity = 0.28f,
            GlowBloom = 0.10f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
        };
        var lightingRoot = new Node3D { Name = "SharedLighting" };
        var worldEnv = new WorldEnvironment { Environment = env };
        lightingRoot.AddChild(worldEnv);

        var sun = new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.94f, 0.82f),
            LightEnergy = 1.04f,
            ShadowEnabled = true,
            ShadowBlur = 1.6f,
            ShadowNormalBias = 1.4f,
            DirectionalShadowMaxDistance = 280f,
        };
        sun.RotationDegrees = new Vector3(-46f, -34f, 0f);
        lightingRoot.AddChild(sun);

        var rimFill = new DirectionalLight3D
        {
            LightColor = new Color(0.54f, 0.72f, 0.92f),
            LightEnergy = 0.26f,
            ShadowEnabled = false,
        };
        rimFill.RotationDegrees = new Vector3(-28f, 146f, 0f);
        lightingRoot.AddChild(rimFill);

        // 2. Continuous sculpted heightfield terrain mesh + deep sapphire-emerald water & dual waterfalls
        BuildBasinTerrainMesh(root);
        var lakeWaterMat = ArtKit.CreateWaterMat(
            new Color(0.08f, 0.48f, 0.56f, 0.92f),
            new Color(0.03f, 0.22f, 0.36f, 0.97f),
            speed: 0.46f,
            scale: 14.0f);
        BuildWaterAndDualWaterfalls(root, lakeWaterMat);

        // 3. Stone embankments, paved avenues, four bridges & SW mountain staircase
        BuildRoadsEmbankmentsAndBridges(root);

        // 4. Region A: North Walled City (72m x 56m, 6 towers, South Gate, Grand Pagoda & 24+ Four-Quarter buildings)
        var (teleportRune, forgeFireLight, swayingClothRacks) = BuildNorthWalledCity(root, font);

        // 5. Region B: South Gate Hub Plaza (Errands Board, Earth Shrine, Wishing Tree)
        var (incensePuffs, shrineIncensePos) = BuildSouthGatePlaza(root, font);

        // 6. Region C: West Lake, Harbor Peninsula, 3 Wooden Piers, Fleet & Lake Islands
        var (floatingBoats, riverFloat, riverRipple, riverFloatRest) = BuildWestLakeAndHarbor(root, font);

        // 7. Region D: Southeast Golden-Green Farmland, Waterwheel Mill, South Creek Bay & South Slope Hamlet
        var (riceSprouts, riceMature, waterwheelRotor, teaSteam, teaPotPos, koiList, fishingFloat, fishingRipple, floatRest, pondCenter)
            = BuildFarmlandWaterwheelAndSouthBay(root, lakeWaterMat, font);

        // 8. Region E & F: Southeast Bamboo Grove, SW Mountain Stairs, Corner Wonders & Basin Mountain Ring
        BuildBambooGroveAndMountainWonders(root, font);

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
    // 2. CONTINUOUS BASIN TERRAIN MESH (Vertex-Colored + Normal-Mapped PBR)
    // =========================================================================
    private static void BuildBasinTerrainMesh(Node3D parent)
    {
        const float minX = -118f, maxX = 118f;
        const float minZ = -110f, maxZ = 104f;
        const float step = 2.0f;
        int cols = (int)((maxX - minX) / step);
        int rows = (int)((maxZ - minZ) / step);

        var heights = new float[cols + 1, rows + 1];
        var colors = new Color[cols + 1, rows + 1];

        for (int c = 0; c <= cols; c++)
        {
            float x = minX + c * step;
            for (int r = 0; r <= rows; r++)
            {
                float z = minZ + r * step;
                // Organic meandering distortion for natural non-boxy shorelines outside the City/Harbor quay
                bool nearQuayOrCity = (x >= -53f && x <= -20f && z >= -14f && z <= 18f)
                                   || (x >= -38f && x <= 38f && z >= -76f && z <= -16f);
                float wx = nearQuayOrCity ? x : x + MathF.Sin(z * 0.14f) * 2.1f + MathF.Cos(z * 0.07f) * 1.1f;
                float wz = nearQuayOrCity ? z : z + MathF.Cos(x * 0.13f) * 1.9f + MathF.Sin(x * 0.06f) * 1.0f;
                bool isWater = WorldTerrain.IsWaterSurface(wx, wz);
                float y;
                Color col;

                // Lake islands rising organically out of the West Lake
                float dPavIsland = MathF.Sqrt((x + 68f) * (x + 68f) + (z - 4f) * (z - 4f));
                float dPineIso1 = MathF.Sqrt((x + 46f) * (x + 46f) + (z - 30f) * (z - 30f));
                float dPineIso2 = MathF.Sqrt((x + 35f) * (x + 35f) + (z - 34f) * (z - 34f));
                float dWestShore = MathF.Sqrt((x + 70f) * (x + 70f) + (z + 28f) * (z + 28f));

                if (dPavIsland < 9.2f)
                {
                    float t = Math.Clamp(1f - dPavIsland / 9.2f, 0f, 1f);
                    y = WorldTerrain.WaterLevel - 0.6f + t * 2.15f;
                    col = t > 0.35f ? new Color(0.18f, 0.36f, 0.14f) : new Color(0.36f, 0.36f, 0.30f);
                }
                else if (dPineIso1 < 5.6f)
                {
                    float t = Math.Clamp(1f - dPineIso1 / 5.6f, 0f, 1f);
                    y = WorldTerrain.WaterLevel - 0.5f + t * 1.85f;
                    col = new Color(0.24f, 0.34f, 0.20f);
                }
                else if (dPineIso2 < 4.6f)
                {
                    float t = Math.Clamp(1f - dPineIso2 / 4.6f, 0f, 1f);
                    y = WorldTerrain.WaterLevel - 0.5f + t * 1.65f;
                    col = new Color(0.24f, 0.34f, 0.20f);
                }
                else if (dWestShore < 12.2f)
                {
                    float t = Math.Clamp(1f - dWestShore / 12.2f, 0f, 1f);
                    y = WorldTerrain.WaterLevel - 0.5f + t * 2.4f;
                    col = t > 0.42f ? new Color(0.42f, 0.42f, 0.36f) : new Color(0.22f, 0.38f, 0.16f);
                }
                else if (isWater)
                {
                    y = WorldTerrain.WaterLevel - 1.35f;
                    col = new Color(0.08f, 0.24f, 0.28f);
                }
                else
                {
                    y = WorldTerrain.GetGroundHeight(x, z, ZoneId.Sanctuary);

                    // Outer mountain basin bowl rises smoothly on North, East, West & far SW (zero hard step spikes!)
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
                    if (x >= 54f && z <= -18f)
                    {
                        float cx = Math.Clamp((x - 54f) / 14f, 0f, 1f);
                        float cz = Math.Clamp((-18f - z) / 14f, 0f, 1f);
                        y = MathF.Max(y, 1.2f + cx * cz * 17.5f);
                    }

                    // Northwest Waterfall cliff massif (X <= -46, Z <= -48)
                    if (x <= -44f && z <= -46f)
                    {
                        float cx = Math.Clamp((-44f - x) / 14f, 0f, 1f);
                        float cz = Math.Clamp((-46f - z) / 14f, 0f, 1f);
                        y = MathF.Max(y, 1.0f + cx * cz * 18.0f);
                    }

                    // Rich, grounded stylized vertex color palette (no washed-out whites!)
                    float meadowVar = MathF.Sin(x * 0.11f) * MathF.Cos(z * 0.12f) * 0.035f;
                    if (y > 7.5f)
                        col = new Color(0.24f, 0.29f, 0.26f);
                    else if (x >= -36.5f && x <= 36.5f && z >= -74.5f && z <= -17.5f)
                        col = new Color(0.46f, 0.45f, 0.40f); // Ancient city warm granite court
                    else if (x >= -52.5f && x <= -21.5f && z >= -12.5f && z <= 16.5f)
                        col = new Color(0.50f, 0.48f, 0.42f); // Harbor stone quay
                    else if (x >= 38f && z >= 30f)
                        col = new Color(0.14f + meadowVar, 0.32f + meadowVar, 0.11f); // Deep emerald bamboo moss
                    else if (x >= -10f && x <= 62f && z >= -4f && z <= 44f)
                        col = new Color(0.24f + meadowVar, 0.42f + meadowVar, 0.14f); // Lush sunlit farmland valley
                    else if (x <= -24f && z >= 44f)
                        col = new Color(0.30f, 0.36f, 0.22f); // SW rocky slope
                    else
                        col = new Color(0.22f + meadowVar, 0.38f + meadowVar, 0.15f); // Verdant meadow
                }

                heights[c, r] = y;
                colors[c, r] = col;
            }
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float uvScale = 0.08f;

        for (int c = 0; c < cols; c++)
        {
            float x0 = minX + c * step;
            float x1 = x0 + step;
            for (int r = 0; r < rows; r++)
            {
                float z0 = minZ + r * step;
                float z1 = z0 + step;

                var v00 = new Vector3(x0, heights[c, r], z0);
                var v10 = new Vector3(x1, heights[c + 1, r], z0);
                var v01 = new Vector3(x0, heights[c, r + 1], z1);
                var v11 = new Vector3(x1, heights[c + 1, r + 1], z1);

                var c00 = colors[c, r];
                var c10 = colors[c + 1, r];
                var c01 = colors[c, r + 1];
                var c11 = colors[c + 1, r + 1];

                var u00 = new Vector2(x0 * uvScale, z0 * uvScale);
                var u10 = new Vector2(x1 * uvScale, z0 * uvScale);
                var u01 = new Vector2(x0 * uvScale, z1 * uvScale);
                var u11 = new Vector2(x1 * uvScale, z1 * uvScale);

                // Triangle 1 (CCW facing +Y)
                st.SetColor(c00); st.SetUV(u00); st.AddVertex(v00);
                st.SetColor(c10); st.SetUV(u10); st.AddVertex(v10);
                st.SetColor(c11); st.SetUV(u11); st.AddVertex(v11);

                // Triangle 2
                st.SetColor(c00); st.SetUV(u00); st.AddVertex(v00);
                st.SetColor(c11); st.SetUV(u11); st.AddVertex(v11);
                st.SetColor(c01); st.SetUV(u01); st.AddVertex(v01);
            }
        }

        st.GenerateNormals();
        var mesh = st.Commit();

        var normalTex = GD.Load<Texture2D>("res://assets/textures/meadow_grass_normal.png");
        var terrainMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.90f,
            NormalEnabled = normalTex is not null,
            NormalTexture = normalTex,
            NormalScale = 0.65f,
        };

        parent.AddChild(new MeshInstance3D
        {
            Name = "BasinTerrainMesh",
            Mesh = mesh,
            MaterialOverride = terrainMat,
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

        // 1. NORTHEAST GRAND MULTI-STREAM WATERFALL (prominently facing SSW into the emerald plunge pool!)
        AddWaterPlane(parent, new Vector3(64f, 12.6f, -29f), new Vector2(18f, 9f), waterMat);
        AddWaterPlane(parent, new Vector3(60f, 8.8f, -24f), new Vector2(16f, 6f), waterMat);

        (Vector3 pos, Vector2 size, float yaw)[] neFalls =
        [
            (new Vector3(53.5f, 5.2f, -20.5f), new Vector2(5.4f, 12.2f), -0.22f),
            (new Vector3(59.2f, 5.6f, -21.8f), new Vector2(6.4f, 13.0f), -0.26f),
            (new Vector3(64.8f, 5.0f, -23.0f), new Vector2(4.2f, 11.6f), -0.32f),
        ];
        foreach (var (pos, size, yaw) in neFalls)
        {
            parent.AddChild(new MeshInstance3D
            {
                Position = pos,
                Rotation = new Vector3(-0.22f, yaw, 0f),
                Mesh = new PlaneMesh { Size = size, Orientation = PlaneMesh.OrientationEnum.Z },
                MaterialOverride = waterfallMat,
            });
        }
        AddWaterfallSplash(parent, new Vector3(58.5f, WorldTerrain.WaterLevel + 0.12f, -18.5f), radius: 4.8f, mistMat);

        // 2. NORTHWEST HIGH WATERFALL (prominent tall white cascade plunging into the North Lake Bay!)
        AddWaterPlane(parent, new Vector3(-49f, 14.5f, -57f), new Vector2(10f, 7f), waterMat);
        parent.AddChild(new MeshInstance3D
        {
            Position = new Vector3(-47.5f, 7.2f, -51.5f),
            Rotation = new Vector3(-0.18f, 0.18f, 0f),
            Mesh = new PlaneMesh { Size = new Vector2(5.8f, 15.8f), Orientation = PlaneMesh.OrientationEnum.Z },
            MaterialOverride = waterfallMat,
        });
        AddWaterfallSplash(parent, new Vector3(-47.0f, WorldTerrain.WaterLevel + 0.12f, -48.5f), radius: 3.4f, mistMat);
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
    // 3. ROADS, STONE EMBANKMENTS, FOUR BRIDGES & SW MOUNTAIN STAIRS
    // =========================================================================
    private static void BuildRoadsEmbankmentsAndBridges(Node3D parent)
    {
        var flagstoneAxis = ArtKit.CreateCourtyardStoneMat(new Vector2(3.6f, 22f));
        var flagstoneCross = ArtKit.CreateCourtyardStoneMat(new Vector2(20f, 2.5f));
        var flagstonePlaza = ArtKit.CreateCourtyardStoneMat(new Vector2(8f, 8f));
        var earthRoad = ArtKit.CreateEarthPathMat(new Vector2(2.4f, 16f));
        var stoneRetain = MakeMat(new Color(0.48f, 0.51f, 0.52f), 0.88f);
        var copingMat = MakeMat(new Color(0.76f, 0.77f, 0.72f), 0.80f);
        var woodRailMat = MakeMat(new Color(0.44f, 0.30f, 0.19f), 0.86f);

        // City paved flagstone avenue network (Y = CityGroundY + 0.03)
        float cy = WorldTerrain.CityGroundY + 0.025f;
        AddBox(parent, new Vector3(0f, cy, -44f), new Vector3(9.0f, 0.05f, 52f), flagstoneAxis);        // 中轴御道
        AddBox(parent, new Vector3(0f, cy, -43.5f), new Vector3(64f, 0.05f, 5.2f), flagstoneCross);     // 东西横街
        AddBox(parent, new Vector3(-19f, cy, -46f), new Vector3(3.8f, 0.05f, 48f), flagstoneAxis);      // 西坊纵街
        AddBox(parent, new Vector3(19f, cy, -46f), new Vector3(3.8f, 0.05f, 48f), flagstoneAxis);       // 东坊纵街
        AddCylinder(parent, new Vector3(0f, cy + 0.01f, -36f), 6.2f, 0.06f, flagstonePlaza, segments: 20); // 照灵镜广场
        AddCylinder(parent, new Vector3(0f, Gy(0f, -62f) + 0.01f, -62f), 9.2f, 0.08f, flagstonePlaza, segments: 16); // 宝塔广场

        // South Gate Hub Plaza stone court
        AddBox(parent, new Vector3(0f, WorldTerrain.PlazaGroundY + 0.02f, -11.5f), new Vector3(24f, 0.05f, 9.5f), flagstonePlaza);

        // Harbor Peninsula weathered flagstone quay on TOP + carved stone seawall strictly underneath
        float hy = WorldTerrain.HarborGroundY;
        var harborFlagstone = ArtKit.CreateCourtyardStoneMat(new Vector2(9.5f, 8.5f));
        AddBox(parent, new Vector3(-37f, hy - 0.68f, 2f), new Vector3(30.6f, 1.36f, 28.0f), stoneRetain);
        AddBox(parent, new Vector3(-37f, hy + 0.03f, 2f), new Vector3(30.2f, 0.08f, 27.6f), harborFlagstone);

        // Lakeside & Farmland curving main earthen paths
        (Vector3 p, Vector3 s, float yaw)[] paths =
        [
            (new Vector3(-4f, 0.31f, 12f), new Vector3(3.4f, 0.04f, 34f), 0.14f),   // 城门广场 -> 环湖主路
            (new Vector3(-15f, 0.33f, 35f), new Vector3(3.4f, 0.04f, 22f), 0.45f),  // 港南桥 -> 南坡小农院
            (new Vector3(-12f, 0.31f, 48f), new Vector3(3.2f, 0.04f, 18f), -0.65f), // 环湖路 -> 南坡小农院
            (new Vector3(14f, 0.30f, 12f), new Vector3(2.8f, 0.04f, 44f), 1.48f),   // 农田横贯主路 -> 水车
            (new Vector3(24f, 0.30f, 18f), new Vector3(2.6f, 0.04f, 32f), -0.22f),  // 农田纵贯路 -> 桥④
            (new Vector3(20f, 0.96f, -13f), new Vector3(2.8f, 0.04f, 30f), 1.57f),  // 城南外环道 -> 桥③
            (new Vector3(50f, 1.05f, 44f), new Vector3(2.6f, 0.04f, 22f), 1.12f),   // 桥④ -> 竹林凉亭
        ];
        foreach (var (p, s, yaw) in paths)
        {
            var node = new MeshInstance3D
            {
                Position = new Vector3(p.X, Gy(p.X, p.Z) + 0.02f, p.Z),
                Rotation = new Vector3(0, yaw, 0),
                Mesh = new BoxMesh { Size = s },
                MaterialOverride = earthRoad,
            };
            parent.AddChild(node);
        }

        // =========================================================================
        // FOUR BRIDGES FORMING THE BASIN RING ROAD (proudly arching above water!)
        // =========================================================================
        // Bridge ①: 城港大石拱桥 (X: -22 .. -10 at Z = -7, East-West arch)
        var b1 = PlaceBlenderAsset(parent, "stone_bridge", new Vector3(-16f, 1.25f, -7f), MathF.PI * 0.5f, new Vector3(1.25f, 1.25f, 2.05f));
        AddShadowDisc(b1, 10f, 0.22f, yOffset: -0.9f);

        // Bridge ②: 港南长石桥 (X = -24, Z: 16 .. 28, North-South long bridge)
        PlaceBlenderAsset(parent, "long_stone_bridge", new Vector3(-24f, 0.64f, 22f), 0f, new Vector3(1.06f, 1.05f, 1.06f));

        // Bridge ③: 城东小桥 (X = 34.5, Z: -11.5 .. -4.5, North-South stream bridge)
        PlaceBlenderAsset(parent, "stone_bridge", new Vector3(34.5f, 1.02f, -8f), 0f, new Vector3(1.12f, 1.10f, 1.45f));

        // Bridge ④: 田南石拱桥 (X = 38, Z: 34.5 .. 42.5, crossing into Bamboo Grove)
        PlaceBlenderAsset(parent, "stone_bridge", new Vector3(38f, 1.02f, 38.5f), -0.35f, new Vector3(1.18f, 1.15f, 1.65f));

        // =========================================================================
        // SOUTHWEST MOUNTAIN STONE STAIRCASE TRAIL ((-26, 52) -> (-76, 66))
        // =========================================================================
        const int stairSteps = 34;
        for (int i = 0; i < stairSteps; i++)
        {
            float t = i / (float)(stairSteps - 1);
            float sx = -26f - t * 48f;
            float sz = 51.5f + t * 14.5f + MathF.Sin(t * MathF.PI * 2.2f) * 3.2f;
            float sy = Gy(sx, sz);
            float nextX = -26f - (t + 0.03f) * 48f;
            float nextZ = 51.5f + (t + 0.03f) * 14.5f + MathF.Sin((t + 0.03f) * MathF.PI * 2.2f) * 3.2f;
            float yaw = MathF.Atan2(nextX - sx, nextZ - sz);

            var stepNode = new Node3D { Position = new Vector3(sx, sy, sz), Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(stepNode);
            AddBox(stepNode, new Vector3(0, -0.04f, 0), new Vector3(3.2f, 0.24f, 1.45f), copingMat);
            if (i % 2 == 0)
            {
                AddCylinder(stepNode, new Vector3(-1.55f, 0.52f, 0), 0.07f, 1.05f, woodRailMat, segments: 6);
                AddCylinder(stepNode, new Vector3(1.55f, 0.52f, 0), 0.07f, 1.05f, woodRailMat, segments: 6);
                AddBox(stepNode, new Vector3(-1.55f, 0.88f, 0), new Vector3(0.09f, 0.09f, 2.8f), woodRailMat);
                AddBox(stepNode, new Vector3(1.55f, 0.88f, 0), new Vector3(0.09f, 0.09f, 2.8f), woodRailMat);
            }
        }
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

        PlaceBlenderAsset(parent, "wishing_tree", new Vector3(15.2f, Gy(15.2f, -13.8f), -13.8f), 0.4f, Vector3.One * 1.1f);
        PlaceBlenderAsset(parent, "road_milestone", new Vector3(-6.2f, Gy(-6.2f, -9.2f), -9.2f), 0.1f, Vector3.One);

        // Pink blossoms framing the outer South City Wall (just like reference image!)
        foreach (var (bx, bz, s) in new[]
        {
            (-11.5f, -15.5f, 1.08f), (-26.5f, -15.2f, 1.02f),
            (22.0f, -15.2f, 1.10f), (28.5f, -15.0f, 0.96f), (7.5f, -7.5f, 0.92f),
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

        // 3 Wooden Piers extending West & South into the West Lake
        // 1) Main Ferry Pier (X in [-58, -51], Z = -1)
        var mainPier = PlaceBlenderAsset(parent, "wooden_pier", new Vector3(-54.8f, WorldTerrain.PierDeckY - 0.12f, -1.0f), -MathF.PI * 0.5f, new Vector3(1.15f, 1.0f, 1.25f));
        AddSign(mainPier, new Vector3(0f, 2.6f, 0f), "青溪渡口", new Color(1.0f, 0.90f, 0.65f), font, fontSize: 30);

        // 2) North Cargo Pier (X in [-57, -51], Z = -7.8)
        PlaceBlenderAsset(parent, "wooden_pier", new Vector3(-54.2f, WorldTerrain.PierDeckY - 0.12f, -7.8f), -MathF.PI * 0.5f, new Vector3(0.95f, 1.0f, 1.10f));

        // 3) South Fishing Pier (X = -44.5, Z in [15.5, 21.5])
        var fishPier = PlaceBlenderAsset(parent, "wooden_pier", new Vector3(-44.5f, WorldTerrain.PierDeckY - 0.12f, 18.8f), 0f, new Vector3(1.10f, 1.0f, 1.15f));
        AddSign(fishPier, new Vector3(0f, 2.5f, 0f), "江湾钓栈", new Color(0.84f, 0.96f, 1.0f), font, fontSize: 28);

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
        AddFloatingShip("merchant_barge", new Vector3(-62.5f, wy, -4.5f), 0.72f, 1.05f, 1.1f);
        AddFloatingShip("canopy_boat", new Vector3(-56.5f, wy, -11.8f), 1.30f, 1.0f, 2.0f);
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
        AddBox(parent, new Vector3(-62.5f, 0.45f, -21.5f), new Vector3(4.5f, 1.6f, 2.8f), MakeMat(new Color(0.68f, 0.70f, 0.68f), 0.85f));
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

    // =========================================================================
    // 7. REGION D: SOUTHEAST GOLDEN-GREEN FARMLAND, WATERWHEEL & SOUTH BAY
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

        // 22+ Patchwork Golden-and-Green Scenic Terraced Paddy Plots covering the SE basin delta!
        var ridgeMat = MakeMat(new Color(0.42f, 0.36f, 0.24f), 0.94f);
        var greenFieldMat = MakeMat(new Color(0.26f, 0.48f, 0.14f), 0.88f);
        var limeFieldMat = MakeMat(new Color(0.42f, 0.56f, 0.16f), 0.88f);
        var goldFieldMat = MakeMat(new Color(0.74f, 0.58f, 0.16f), 0.86f);
        var soilMat = ArtKit.CreateSoilFurrowMat(new Vector2(3.0f, 2.2f));

        (float x, float z, float w, float d, float yaw, int style)[] plots =
        [
            (6f, 2.5f, 9.5f, 6.2f, 0.08f, 1),
            (17.5f, 2.0f, 10.5f, 6.6f, -0.05f, 2),
            (30.0f, 1.5f, 11.0f, 6.8f, 0.06f, 0),
            (41.5f, 2.0f, 8.8f, 6.5f, -0.08f, 2),
            (18.0f, 10.5f, 10.5f, 6.5f, 0.04f, 2),
            (30.5f, 10.0f, 10.8f, 6.8f, -0.06f, 1),
            (40.5f, 10.2f, 7.2f, 6.2f, 0.04f, 0),
            (4.5f, 21.5f, 9.2f, 6.8f, -0.06f, 2),
            (30.0f, 19.0f, 10.2f, 6.8f, 0.05f, 0),
            (38.5f, 22.5f, 8.0f, 6.2f, -0.10f, 2),
            (4.5f, 30.5f, 9.8f, 6.6f, 0.05f, 0),
            (28.0f, 29.0f, 9.5f, 6.8f, -0.08f, 1),
            (4.0f, 39.0f, 9.2f, 6.0f, -0.04f, 2),
            (16.0f, 37.5f, 9.5f, 6.2f, 0.06f, 1),
            (59.0f, 4.0f, 8.8f, 6.2f, 0.10f, 2),
            (59.5f, 13.5f, 9.0f, 6.4f, -0.08f, 1),
            (60.5f, 23.0f, 8.5f, 6.0f, 0.05f, 0),
        ];

        var cropGreen = MakeMat(new Color(0.22f, 0.42f, 0.12f), 0.86f);
        var cropGold = MakeMat(new Color(0.80f, 0.62f, 0.14f), 0.84f);

        foreach (var (px, pz, w, d, yaw, style) in plots)
        {
            float py = Gy(px, pz);
            var g = new Node3D { Position = new Vector3(px, py, pz), Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(g);
            // Earthen bund frame
            AddBox(g, new Vector3(0, 0.05f, 0), new Vector3(w + 0.65f, 0.14f, d + 0.65f), ridgeMat);
            // Crop surface mat
            var fillMat = style == 0 ? greenFieldMat : style == 1 ? limeFieldMat : goldFieldMat;
            AddBox(g, new Vector3(0, 0.11f, 0), new Vector3(w, 0.08f, d), fillMat);
            // Furrow stripes for clear terraced farm rows from aerial view
            var stripeMat = style == 2 ? cropGold : (style == 0 ? soilMat : cropGreen);
            int stripes = Math.Max(3, (int)(d / 1.35f));
            for (int s = 0; s < stripes; s++)
            {
                float sz = -d * 0.42f + (d * 0.84f) * (s / (float)Math.Max(1, stripes - 1));
                AddBox(g, new Vector3(0, 0.19f, sz), new Vector3(w - 0.5f, 0.10f, 0.36f), stripeMat);
            }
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

        // East Bank Waterwheel Mill (溪畔水车磨坊 at (45.5, 16) with spinning wheel in stream X=48.6)
        float wwy = Gy(45.5f, 16.0f);
        PlaceBlenderAsset(parent, "ancient_cottage", new Vector3(45.5f, wwy, 16.0f), MathF.PI * 0.5f, Vector3.One * 0.96f);
        var wwFrame = PlaceBlenderAsset(parent, "waterwheel_frame", new Vector3(48.3f, WorldTerrain.WaterLevel + 0.18f, 16.0f), MathF.PI * 0.5f, Vector3.One * 1.15f);
        var waterwheelRotor = new Node3D { Name = "WaterwheelRotor", Position = new Vector3(0, 1.68f, 0) };
        wwFrame.AddChild(waterwheelRotor);
        var wwWheel = InstantiateBlenderModel("waterwheel_wheel");
        if (wwWheel is not null) waterwheelRotor.AddChild(wwWheel);

        // Farmland pink blossoms, haystacks & green trees matching reference image
        foreach (var (bx, bz, s) in new[]
        {
            (-1.0f, 2.0f, 1.05f), (38.0f, 7.5f, 1.12f), (44.0f, 9.0f, 0.96f),
            (-11.0f, 38.0f, 1.10f), (-23.0f, 53.0f, 1.18f), (55.0f, 8.0f, 1.00f),
        })
        {
            PlaceBlenderAsset(parent, "blossom_tree", new Vector3(bx, Gy(bx, bz), bz), bz * 0.4f, Vector3.One * s);
        }

        // South Creek Bay (凡居荷塘 at (16, 52)) — Koi Fish, Fishing Float & Ripple
        var pondCenter = new Vector3(16.0f, WorldTerrain.WaterLevel + 0.02f, 52.0f);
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

        var floatRest = new Vector3(13.6f, WorldTerrain.WaterLevel + 0.08f, 52.0f);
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
            (-64f, 56f, 1.30f), (-52f, 62f, 1.22f), (-38f, 58f, 1.18f), (-30f, 46f, 1.15f),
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
