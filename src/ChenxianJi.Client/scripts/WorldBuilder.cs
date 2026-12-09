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
    public required List<Node3D> KoiFish;
    public required List<MeshInstance3D> TeaSteamPuffs;
    public required MeshInstance3D TeleportRune;
    public required Vector3 PondCenter;
    public required Vector3 TeaPotPos;
    public required Vector3 FloatRestPos;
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

    public static SanctuaryVisualRefs BuildSanctuary(SystemFont font)
    {
        var root = new Node3D { Name = "ChenxianSanctuary" };

        // 1. Refined misty celadon-daylight atmosphere with balanced ACES contrast
        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.42f, 0.51f, 0.60f),
            SkyHorizonColor = new Color(0.58f, 0.66f, 0.72f),
            GroundBottomColor = new Color(0.28f, 0.35f, 0.42f),
            GroundHorizonColor = new Color(0.48f, 0.56f, 0.64f),
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.64f, 0.74f, 0.80f),
            AmbientLightEnergy = 0.56f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.94f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.07f,
            AdjustmentSaturation = 1.02f,
            FogEnabled = true,
            FogLightColor = new Color(0.46f, 0.54f, 0.62f),
            FogDensity = 0.0044f,
            GlowEnabled = true,
            GlowIntensity = 0.42f,
            GlowBloom = 0.16f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
        };
        var lightingRoot = new Node3D { Name = "SharedLighting" };
        var worldEnv = new WorldEnvironment { Environment = env };
        lightingRoot.AddChild(worldEnv);

        var sun = new DirectionalLight3D
        {
            LightColor = new Color(1.0f, 0.94f, 0.84f),
            LightEnergy = 0.98f,
            ShadowEnabled = true,
            ShadowBlur = 1.8f,
            ShadowNormalBias = 1.2f,
        };
        sun.RotationDegrees = new Vector3(-46f, -36f, 0f);
        lightingRoot.AddChild(sun);

        var rimFill = new DirectionalLight3D
        {
            LightColor = new Color(0.56f, 0.72f, 0.90f),
            LightEnergy = 0.30f,
            ShadowEnabled = false,
        };
        rimFill.RotationDegrees = new Vector3(-26f, 145f, 0f);
        lightingRoot.AddChild(rimFill);

        // Shared Normal-Mapped PBR ground materials
        var courtyardStone = ArtKit.CreateCourtyardStoneMat(new Vector2(6.5f, 5.0f));
        var sageMeadow = ArtKit.CreateSageMeadowMat(new Vector2(7f, 6f));
        var earthPath = ArtKit.CreateEarthPathMat(new Vector2(2.6f, 7f));
        var earthCross = ArtKit.CreateEarthPathMat(new Vector2(7f, 1.4f));
        var arenaPlanks = ArtKit.CreateWoodPlankMat(new Vector2(4.5f, 3.0f));
        var cliffRockMat = MakeMat(new Color(0.28f, 0.35f, 0.42f), 0.92f);
        var snowDriftMat = MakeMat(new Color(0.89f, 0.92f, 0.95f), 0.86f);
        var streamWaterMat = ArtKit.CreateWaterMat(
            new Color(0.22f, 0.49f, 0.54f, 0.92f),
            new Color(0.11f, 0.28f, 0.35f, 0.98f),
            speed: 0.45f,
            scale: 4.5f);

        // 2. Ground terraces + sunken river + Blender arched stone bridge
        AddBox(root, new Vector3(0, -0.35f, -10.5f), new Vector3(48, 0.7f, 22), courtyardStone);
        AddBox(root, new Vector3(0, -0.35f, 15.2f), new Vector3(48, 0.7f, 23), sageMeadow);

        AddBox(root, new Vector3(0, -0.72f, 2.2f), new Vector3(48, 0.3f, 4.4f), MakeMat(new Color(0.16f, 0.22f, 0.26f), 0.95f));
        AddWaterPlane(root, new Vector3(0, -0.22f, 2.2f), new Vector2(48f, 3.8f), streamWaterMat);
        var bankMat = MakeMat(new Color(0.54f, 0.59f, 0.60f), 0.86f);
        AddBox(root, new Vector3(0, -0.05f, 0.35f), new Vector3(48, 0.36f, 0.42f), bankMat);
        AddBox(root, new Vector3(0, -0.05f, 4.05f), new Vector3(48, 0.36f, 0.42f), bankMat);

        // Blender 4.5 Arched Stone Bridge (青石拱桥)
        PlaceBlenderAsset(root, "stone_bridge", new Vector3(0, 0, 2.2f), 0f, Vector3.One);

        // Soft normal-mapped earth roads + stone curb stones
        AddBox(root, new Vector3(0, 0.012f, 11.4f), new Vector3(4.5f, 0.03f, 15.2f), earthPath);
        AddBox(root, new Vector3(0, 0.014f, 8.6f), new Vector3(26.0f, 0.03f, 2.8f), earthCross);
        AddBox(root, new Vector3(5.6f, 0.014f, 14.8f), new Vector3(11.6f, 0.03f, 2.2f), earthCross);
        AddBox(root, new Vector3(-4.2f, 0.014f, 16.5f), new Vector3(9.6f, 0.03f, 1.8f), earthCross);
        AddBox(root, new Vector3(5.8f, 0.014f, 19.6f), new Vector3(11.2f, 0.03f, 2.0f), earthCross);

        var curbMat = MakeMat(new Color(0.72f, 0.69f, 0.61f), 0.88f);
        for (int i = 0; i < 12; i++)
        {
            var pz = 4.9f + i * 1.15f;
            if (MathF.Abs(pz - 8.6f) < 1.6f || MathF.Abs(pz - 14.8f) < 1.2f) continue;
            AddBox(root, new Vector3(-2.42f, 0.045f, pz), new Vector3(0.32f, 0.08f, 0.72f), curbMat);
            AddBox(root, new Vector3(2.42f, 0.045f, pz), new Vector3(0.32f, 0.08f, 0.72f), curbMat);
        }

        // 3. NORTH CULTIVATOR PLAZA: Hexagram Array + Blender Pavilions (任务殿 / 云津仙楼) + Sparring Deck
        var altarPos = new Vector3(CombatRules.SpiritMirrorZone.X, 0, CombatRules.SpiritMirrorZone.Z);
        var teleportRune = BuildHexagramArray(root, altarPos, new Color(0.62f, 0.88f, 1.0f));
        BuildAwakeningStele(root, altarPos + new Vector3(0, 0, -2.6f), font);
        BuildSparringDeck(root, new Vector3(0, 0, -13.5f), arenaPlanks);

        PlaceBlenderPavilion(root, "mortal_inn", new Vector3(-12.2f, 0, -7.2f), 0.14f, 1.12f, "任务殿", font);
        PlaceBlenderPavilion(root, "granary_hall", new Vector3(12.2f, 0, -7.2f), -0.14f, 1.12f, "云津仙楼", font);

        BuildEdgeRail(root, new Vector3(-14.5f, 0, 0.35f), 19f, 0f);
        BuildEdgeRail(root, new Vector3(14.5f, 0, 0.35f), 19f, 0f);
        BuildCliffBorder(root, cliffRockMat, snowDriftMat);

        // 4. SOUTH MORTAL QUARTER — 100% Blender 4.5 + Shared PBR Models!
        PlaceBlenderPavilion(root, "mortal_inn", new Vector3(-14.8f, 0, 5.6f), 0.16f, 1.0f, "山门客舍", font);
        PlaceBlenderPavilion(root, "granary_hall", new Vector3(15.0f, 0, 5.6f), -0.22f, 1.0f, "粮栈", font);

        // 4A. 南畦稻田 (farm) with normal-mapped tilled soil + swaying crops
        var farmSite = MortalRules.Sites.First(s => s.Id == "farm");
        var (riceSprouts, riceMature) = BuildRiceField(root, new Vector3(farmSite.X, 0, farmSite.Z));

        // 4B. 凡居荷塘 (fishing)
        var fishSite = MortalRules.Sites.First(s => s.Id == "fishing");
        var pondPos = new Vector3(fishSite.X, 0, fishSite.Z);
        var (koiList, fishingFloat, fishingRipple, floatRest) = BuildLotusPond(root, pondPos);

        // 4C. 山门驿牌 (Blender errands_board.glb: center (0, 1.56, 0.78), tilt -12 deg)
        var errandSite = MortalRules.Sites.First(s => s.Id == "errands");
        PlaceBlenderPropWithTitle(root, "errands_board", new Vector3(errandSite.X, 0, errandSite.Z), -0.18f, "山门驿牌", new Vector3(0, 1.571f, 0.834f), -12f, 3.2f, font);

        // 4D. 凡居集市 (Blender market_stall.glb: center (0, 2.22, 2.24), tilt -24 deg)
        var marketSite = MortalRules.Sites.First(s => s.Id == "market");
        PlaceBlenderPropWithTitle(root, "market_stall", new Vector3(marketSite.X, 0, marketSite.Z), 0f, "凡居集市", new Vector3(0, 2.244f, 2.295f), -24f, 6.0f, font);

        // 4E. 木作工棚 (Blender workshop_stall.glb: center (0, 2.22, 2.24), tilt -24 deg)
        var workshopSite = MortalRules.Sites.First(s => s.Id == "workshop");
        PlaceBlenderPropWithTitle(root, "workshop_stall", new Vector3(workshopSite.X, 0, workshopSite.Z), 0f, "木作工棚", new Vector3(0, 2.244f, 2.295f), -24f, 6.0f, font);

        // 4F. 山风茶棚 (Blender tea_shelter.glb: center (0, 2.20, 2.18), tilt -24 deg)
        var teaSite = MortalRules.Sites.First(s => s.Id == "tea");
        var teaPos = new Vector3(teaSite.X, 0, teaSite.Z);
        PlaceBlenderPropWithTitle(root, "tea_shelter", teaPos, 0f, "山风茶棚", new Vector3(0, 2.224f, 2.235f), -24f, 6.0f, font);
        var (teaSteam, teaPotPos) = BuildTeaSteamPuffs(root, teaPos + new Vector3(-0.55f, 1.32f, 0.60f));

        // 4G. 照灵镜 (Blender spirit_mirror.glb)
        var mirrorSite = MortalRules.Sites.First(s => s.Id == "mirror");
        var mirrorPos = new Vector3(mirrorSite.X, 0, mirrorSite.Z);
        var mirrorRoot = PlaceBlenderAsset(root, "spirit_mirror", mirrorPos, 0f, Vector3.One);
        AddShadowDisc(mirrorRoot, 4.4f, 0.40f);
        AddPointLight(mirrorRoot, new Vector3(0, 1.85f, 0.9f), new Color(0.50f, 0.92f, 0.86f), 1.55f, 7.2f);
        MountPlaque(mirrorRoot, new Vector3(0, 2.88f, 0.16f), "照灵镜", 1.15f, 0.34f, font, tiltDeg: -10f);

        // 4H. 3 位凡居居民
        foreach (var res in MortalRules.Residents)
            BuildSculptedResident(root, res, font);

        // 5. Blender Sculpted Scholar Pines (迎客松 / 覆雪青松, instanced across valley)
        (float x, float z, float s, bool snowy)[] pines =
        [
            (-18.5f, -13.5f, 1.15f, true), (-14.5f, -17.5f, 1.0f, true), (-8.5f, -18.5f, 1.25f, true),
            (8.5f, -18.5f, 1.2f, true), (15.5f, -14.5f, 1.1f, true), (19.0f, -10.5f, 1.0f, true),
            (-18.2f, -1.8f, 1.05f, true), (18.2f, -1.8f, 1.1f, true),
            (-18.5f, 11.5f, 1.0f, false), (-16.5f, 19.2f, 1.05f, false), (18.5f, 11.2f, 1.0f, false),
            (17.5f, 20.8f, 1.05f, false), (-12.5f, 22.8f, 0.95f, false), (5.5f, 23.0f, 0.92f, false),
        ];
        for (int i = 0; i < pines.Length; i++)
        {
            var (x, z, s, snowy) = pines[i];
            var pRoot = PlaceBlenderAsset(root, snowy ? "snow_pine" : "scholar_pine", new Vector3(x, 0, z), i * 0.7f, Vector3.One * s);
            AddShadowDisc(pRoot, 3.6f * s, 0.44f);
            if (snowy)
            {
                pRoot.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, 0.015f, 0),
                    Mesh = MeshKit.CreateSnowDriftMesh(1.9f, 1.5f, i * 0.7f),
                    MaterialOverride = snowDriftMat,
                });
            }
        }

        ScatterVillageNature(root, cliffRockMat);

        // 6. Blender Paper Lantern Posts (凡居纸灯柱 + ground glow pool)
        Vector3[] lanterns =
        [
            new(-2.85f, 0, 4.7f), new(2.85f, 0, 4.7f),
            new(-2.85f, 0, -0.6f), new(2.85f, 0, -0.6f),
            new(-5.4f, 0, 8.6f), new(5.4f, 0, 8.6f),
            new(-3.1f, 0, 16.4f), new(3.1f, 0, 16.4f),
            new(8.2f, 0, 18.8f),
        ];
        for (int i = 0; i < lanterns.Length; i++)
        {
            var lp = lanterns[i];
            var yaw = lp.X < 0 ? 0f : MathF.PI;
            var lRoot = PlaceBlenderAsset(root, "village_lantern", lp, yaw, Vector3.One);
            AddPointLight(lRoot, new Vector3(-0.32f, 1.95f, 0), new Color(1.0f, 0.80f, 0.48f), 0.85f, 6.0f);
            lRoot.AddChild(new MeshInstance3D
            {
                Position = new Vector3(-0.32f, 0.04f, 0),
                Mesh = new PlaneMesh { Size = new Vector2(3.8f, 3.8f) },
                MaterialOverride = ArtKit.CreateLanternPoolMat(new Color(1.0f, 0.78f, 0.44f, 0.24f)),
            });
        }

        AddSnowParticles(root);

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
            KoiFish = koiList,
            TeaSteamPuffs = teaSteam,
            TeleportRune = teleportRune,
            PondCenter = pondPos,
            TeaPotPos = teaPotPos,
            FloatRestPos = floatRest,
        };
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
        AddShadowDisc(g, 9.2f, 0.44f);
        AddPointLight(g, new Vector3(0, 2.2f, 2.7f), new Color(1.0f, 0.78f, 0.44f), 1.35f, 7.5f);
        // Exact normal-offset from Blender plaque center (0, 3.20, 2.73), thickness 0.08, tilt -24 deg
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

    private static void PlaceBlenderPropWithTitle(
        Node3D parent,
        string stem,
        Vector3 pos,
        float yaw,
        string title,
        Vector3 titleLocalPos,
        float titleTiltDeg,
        float shadowSize,
        SystemFont font)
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

    private static MeshInstance3D BuildHexagramArray(Node3D parent, Vector3 pos, Color runeColor)
    {
        var g = new Node3D { Position = pos };
        parent.AddChild(g);
        AddCylinder(g, new Vector3(0, 0.11f, 0), 2.85f, 0.22f, MakeMat(new Color(0.24f, 0.30f, 0.39f), 0.84f), segments: 12);
        AddCylinder(g, new Vector3(0, 0.23f, 0), 2.45f, 0.04f, MakeMat(new Color(0.18f, 0.24f, 0.33f), 0.82f), segments: 12);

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
        var granite = MakeMat(new Color(0.36f, 0.45f, 0.47f), 0.84f);
        var coping = MakeMat(new Color(0.78f, 0.83f, 0.80f), 0.80f);
        AddBox(g, new Vector3(0, 0.18f, 0), new Vector3(1.8f, 0.36f, 0.95f), granite);
        AddBox(g, new Vector3(0, 1.55f, 0), new Vector3(1.05f, 2.45f, 0.42f), MakeMat(new Color(0.24f, 0.33f, 0.39f), 0.68f));
        AddBox(g, new Vector3(0, 1.55f, 0.22f), new Vector3(0.42f, 1.85f, 0.05f), MakeMat(new Color(0.55f, 0.88f, 0.96f), 0.2f, emission: new Color(0.45f, 0.84f, 0.98f), emissionEnergy: 1.4f));
        AddBox(g, new Vector3(0, 2.86f, 0), new Vector3(1.36f, 0.20f, 0.64f), coping);
        MountPlaque(g, new Vector3(0, 2.45f, 0.26f), "问心石碑", 1.25f, 0.36f, font);
    }

    private static void BuildSparringDeck(Node3D parent, Vector3 pos, StandardMaterial3D planksMat)
    {
        var g = new Node3D { Position = pos };
        parent.AddChild(g);
        var stone = MakeMat(new Color(0.68f, 0.72f, 0.72f), 0.86f);
        var wood = MakeMat(new Color(0.42f, 0.28f, 0.20f), 0.84f);
        var banner = MakeMat(new Color(0.32f, 0.56f, 0.54f), 0.78f);

        AddBox(g, new Vector3(0, 0.18f, 0), new Vector3(11.6f, 0.36f, 7.8f), wood);
        AddBox(g, new Vector3(0, 0.38f, 0), new Vector3(11.2f, 0.06f, 7.4f), planksMat);
        for (int s = 0; s < 3; s++)
            AddBox(g, new Vector3(0, 0.06f * (s + 1), 4.65f - s * 0.32f), new Vector3(3.6f, 0.12f * (s + 1), 0.38f), stone);
        foreach (var sx in new[] { -5.65f, 5.65f })
        {
            AddBox(g, new Vector3(sx, 0.72f, 0), new Vector3(0.14f, 0.12f, 7.4f), wood);
            foreach (var sz in new[] { -3.6f, 0f, 3.6f })
                AddBox(g, new Vector3(sx, 0.64f, sz), new Vector3(0.18f, 0.76f, 0.18f), wood);
            AddBox(g, new Vector3(sx, 1.35f, 3.6f), new Vector3(0.10f, 1.7f, 0.10f), wood);
            AddBox(g, new Vector3(sx, 1.75f, 3.92f), new Vector3(0.06f, 0.72f, 0.52f), banner);
        }
    }

    private static (Node3D Sprouts, Node3D Mature) BuildRiceField(Node3D parent, Vector3 pos)
    {
        var farm = new Node3D { Position = pos };
        parent.AddChild(farm);
        var soil = ArtKit.CreateSoilFurrowMat(new Vector2(2.6f, 2.0f));
        var wood = ArtKit.CreateWoodPlankMat(new Vector2(2f, 1f));

        AddBox(farm, new Vector3(0, 0.06f, 0), new Vector3(7.8f, 0.12f, 5.8f), soil);
        foreach (var side in new[] { -1f, 1f })
        {
            for (int i = -2; i <= 2; i++)
                AddBox(farm, new Vector3(i * 1.85f, 0.40f, side * 3.0f), new Vector3(0.14f, 0.80f, 0.14f), wood);
            AddBox(farm, new Vector3(0, 0.56f, side * 3.0f), new Vector3(7.6f, 0.10f, 0.09f), wood);
            AddBox(farm, new Vector3(0, 0.30f, side * 3.0f), new Vector3(7.6f, 0.09f, 0.08f), wood);
        }

        var sprouts = new Node3D { Name = "RiceSprouts", Visible = false };
        var mature = new Node3D { Name = "RiceMature", Visible = false };
        farm.AddChild(sprouts);
        farm.AddChild(mature);

        var greenMat = ArtKit.CreateFoliageMat(new Color(0.42f, 0.58f, 0.30f), new Color(0.58f, 0.74f, 0.38f), windStrength: 0.045f);
        var goldMat = ArtKit.CreateFoliageMat(new Color(0.82f, 0.65f, 0.26f), new Color(0.95f, 0.80f, 0.38f), windStrength: 0.08f);

        for (int r = 0; r < 7; r++)
        {
            for (int c = -3; c <= 3; c++)
            {
                var px = (r - 3f) * 1.02f + ((c % 2) * 0.12f);
                var pz = c * 0.72f;
                AddCone(sprouts, new Vector3(px, 0.30f, pz), 0.16f, 0.38f, greenMat);
                AddCone(mature, new Vector3(px, 0.54f, pz), 0.22f, 0.90f, goldMat);
            }
        }
        return (sprouts, mature);
    }

    private static (List<Node3D> Koi, Node3D Float, MeshInstance3D Ripple, Vector3 FloatRest) BuildLotusPond(Node3D parent, Vector3 pos)
    {
        var pond = new Node3D { Position = pos };
        parent.AddChild(pond);

        var pondWaterMat = ArtKit.CreateWaterMat(
            new Color(0.22f, 0.50f, 0.45f, 0.92f),
            new Color(0.11f, 0.30f, 0.30f, 0.96f),
            speed: 0.35f,
            scale: 3.0f);

        AddCylinder(pond, new Vector3(0, 0.04f, 0), 3.30f, 0.10f, MakeMat(new Color(0.46f, 0.53f, 0.46f), 0.88f), segments: 24);
        AddCylinder(pond, new Vector3(0, 0.10f, 0), 3.00f, 0.06f, pondWaterMat, segments: 24);

        var rockMesh = MeshKit.CreateFacetedRockMesh(55);
        var rockMat = MakeMat(new Color(0.42f, 0.49f, 0.49f), 0.90f);
        for (int i = 0; i < 12; i++)
        {
            var a = i * (MathF.PI * 2f / 12f);
            if (MathF.Abs(a) < 0.45f) continue;
            var r = 3.18f + (i % 3) * 0.12f;
            pond.AddChild(new MeshInstance3D
            {
                Position = new Vector3(MathF.Cos(a) * r, 0.10f, MathF.Sin(a) * r),
                Scale = new Vector3(0.54f + (i % 3) * 0.14f, 0.22f + (i % 2) * 0.08f, 0.50f),
                Rotation = new Vector3(0, a, 0),
                Mesh = rockMesh,
                MaterialOverride = rockMat,
            });
        }

        var wood = ArtKit.CreateWoodPlankMat(new Vector2(1.5f, 1.0f));
        AddBox(pond, new Vector3(2.55f, 0.16f, -0.35f), new Vector3(2.1f, 0.14f, 1.4f), wood);

        var padMat = MakeMat(new Color(0.42f, 0.59f, 0.33f), 0.80f);
        var petalMat = MakeMat(new Color(0.90f, 0.65f, 0.63f), 0.62f);
        for (int i = 0; i < 11; i++)
        {
            var angle = i * 0.62f + 0.5f;
            var dist = 1.15f + (i % 3) * 0.48f;
            var lp = new Vector3(MathF.Cos(angle) * dist, 0.145f, MathF.Sin(angle) * dist);
            AddCylinder(pond, lp, 0.22f + (i % 2) * 0.06f, 0.03f, padMat, segments: 10);
            if (i % 3 == 0)
            {
                for (int p = 0; p < 5; p++)
                {
                    var pa = p * MathF.PI * 2f / 5f;
                    AddCone(pond, lp + new Vector3(MathF.Cos(pa) * 0.08f, 0.08f, MathF.Sin(pa) * 0.08f), 0.07f, 0.12f, petalMat);
                }
            }
        }

        var koiColors = new[]
        {
            new Color(0.89f, 0.61f, 0.35f),
            new Color(0.78f, 0.36f, 0.29f),
            new Color(0.94f, 0.86f, 0.69f),
            new Color(0.78f, 0.43f, 0.29f),
            new Color(0.92f, 0.76f, 0.51f),
        };
        var koiList = new List<Node3D>();
        foreach (var kc in koiColors)
        {
            var fish = new Node3D();
            var fMat = MakeMat(kc, 0.45f);
            AddBox(fish, new Vector3(0, 0.17f, 0), new Vector3(0.15f, 0.07f, 0.42f), fMat);
            AddBox(fish, new Vector3(0, 0.17f, -0.25f), new Vector3(0.22f, 0.04f, 0.16f), fMat);
            pond.AddChild(fish);
            koiList.Add(fish);
        }

        var floatRest = new Vector3(0.95f, 0.22f, -0.35f);
        var fishingFloat = new Node3D { Position = floatRest, Visible = false };
        AddBox(fishingFloat, Vector3.Zero, new Vector3(0.10f, 0.22f, 0.10f), MakeMat(new Color(0.86f, 0.28f, 0.22f), 0.35f));
        pond.AddChild(fishingFloat);

        var ripple = new MeshInstance3D
        {
            Position = new Vector3(floatRest.X, 0.155f, floatRest.Z),
            Mesh = new TorusMesh { InnerRadius = 0.24f, OuterRadius = 0.28f, Rings = 20, RingSegments = 6 },
            MaterialOverride = MakeMat(new Color(0.76f, 0.92f, 0.82f), 0.2f),
            Visible = false,
        };
        pond.AddChild(ripple);

        return (koiList, fishingFloat, ripple, floatRest);
    }

    private static void BuildEdgeRail(Node3D parent, Vector3 pos, float span, float yaw)
    {
        var g = new Node3D { Position = pos, Rotation = new Vector3(0, yaw, 0) };
        parent.AddChild(g);
        var coping = MakeMat(new Color(0.78f, 0.82f, 0.79f), 0.82f);
        var brass = MakeMat(new Color(0.82f, 0.68f, 0.40f), 0.50f, metallic: 0.30f);

        int spaces = Math.Max(1, (int)MathF.Round(span / 1.75f));
        for (int i = 0; i <= spaces; i++)
        {
            var px = span * (i / (float)spaces - 0.5f);
            AddBox(g, new Vector3(px, 0.42f, 0), new Vector3(0.24f, 0.84f, 0.24f), coping);
            AddBox(g, new Vector3(px, 0.88f, 0), new Vector3(0.28f, 0.10f, 0.28f), brass);
        }
        AddBox(g, new Vector3(0, 0.54f, 0), new Vector3(span, 0.13f, 0.13f), coping);
        AddBox(g, new Vector3(0, 0.24f, 0), new Vector3(span, 0.11f, 0.13f), coping);
    }

    private static void BuildCliffBorder(Node3D parent, StandardMaterial3D rockMat, StandardMaterial3D snowMat)
    {
        var rockMesh = MeshKit.CreateFacetedRockMesh(17);
        for (int i = 0; i < 18; i++)
        {
            var x = -22f + i * 2.6f;
            var sz = 1.6f + (i % 3) * 0.45f;
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(x, -0.35f, -21.2f + (i % 2) * 0.7f),
                Scale = new Vector3(sz, sz * 1.15f, sz * 0.9f),
                Rotation = new Vector3(0.2f * i, 0.7f * i, 0),
                Mesh = rockMesh,
                MaterialOverride = rockMat,
            });
        }
        foreach (var (sx, sz, sw, sd, seed) in new[]
        {
            (-15.5f, -11.5f, 2.8f, 2.1f, 1.1f), (15.5f, -11.0f, 2.6f, 2.0f, 2.3f),
            (-9.0f, -1.8f, 2.4f, 1.5f, 3.4f), (9.5f, -2.0f, 2.3f, 1.6f, 4.7f),
            (-16.5f, -2.2f, 2.5f, 1.9f, 5.2f), (16.5f, -2.4f, 2.6f, 1.8f, 6.1f),
        })
        {
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(sx, 0.015f, sz),
                Mesh = MeshKit.CreateSnowDriftMesh(sw, sd, seed),
                MaterialOverride = snowMat,
            });
        }
    }

    private static void BuildSculptedResident(Node3D parent, ResidentDef res, SystemFont font)
    {
        var g = new Node3D { Position = new Vector3(res.X, 0, res.Z) };
        parent.AddChild(g);
        var r = ((res.RobeHex >> 16) & 0xFF) / 255f;
        var gr = ((res.RobeHex >> 8) & 0xFF) / 255f;
        var b = (res.RobeHex & 0xFF) / 255f;
        var robeCol = new Color(r, gr, b);

        AddShadowDisc(g, 1.25f, 0.44f);
        var body = ActorVisual.CreateSculptedResident(robeCol, robeCol.Lightened(0.16f), new Color(0.56f, 0.44f, 0.30f));
        g.AddChild(body);
        AddSign(g, new Vector3(0, 2.28f, 0), $"{res.Name}", new Color(0.98f, 0.95f, 0.86f), font, fontSize: 26);
    }

    private static void MountPlaque(Node3D parent, Vector3 pos, string text, float w, float h, SystemFont font, float tiltDeg = 0f)
    {
        var plaque = new Node3D { Position = pos, RotationDegrees = new Vector3(tiltDeg, 0, 0) };
        parent.AddChild(plaque);
        AddBox(plaque, Vector3.Zero, new Vector3(w, h, 0.08f), MakeMat(new Color(0.34f, 0.23f, 0.17f), 0.76f));
        AddBox(plaque, new Vector3(0, 0, -0.01f), new Vector3(w + 0.08f, h + 0.08f, 0.05f), MakeMat(new Color(0.74f, 0.60f, 0.40f), 0.55f, metallic: 0.25f));
        plaque.AddChild(new Label3D
        {
            Position = new Vector3(0, 0, 0.055f),
            Text = text,
            Font = font,
            FontSize = 36,
            OutlineSize = 4,
            Modulate = new Color(0.97f, 0.88f, 0.67f),
            PixelSize = 0.0085f,
        });
    }

    private static void ScatterVillageNature(Node3D parent, StandardMaterial3D rockMat)
    {
        var rockMesh = MeshKit.CreateFacetedRockMesh(33);
        var mossMat = MakeMat(new Color(0.34f, 0.54f, 0.36f), 0.86f);
        var flowerColors = new[] { new Color(0.96f, 0.86f, 0.58f), new Color(0.86f, 0.62f, 0.55f), new Color(0.92f, 0.90f, 0.85f) };

        (float x, float z)[] clusters =
        [
            (-4.6f, 13.8f), (-14.5f, 15.2f), (4.8f, 11.8f), (4.6f, 17.6f),
            (6.6f, 21.5f), (-2.0f, 20.6f), (3.4f, 21.0f), (-15.5f, 9.8f), (15.5f, 11.2f),
        ];
        for (int i = 0; i < clusters.Length; i++)
        {
            var (px, pz) = clusters[i];
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(px, 0.18f, pz),
                Scale = new Vector3(0.45f, 0.26f, 0.42f),
                Rotation = new Vector3(0, i * 0.8f, 0),
                Mesh = rockMesh,
                MaterialOverride = rockMat,
            });
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(px - 0.03f, 0.32f, pz),
                Scale = new Vector3(0.36f, 0.10f, 0.34f),
                Mesh = rockMesh,
                MaterialOverride = mossMat,
            });
            for (int f = 0; f < 3; f++)
            {
                var fm = MakeMat(flowerColors[(i + f) % flowerColors.Length], 0.72f);
                AddBox(parent, new Vector3(px + 0.55f + f * 0.24f, 0.11f, pz + (f % 2) * 0.32f), new Vector3(0.11f, 0.11f, 0.11f), fm);
            }
        }
    }

    private static void AddSnowParticles(Node3D parent)
    {
        var snowProc = new ParticleProcessMaterial
        {
            EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
            EmissionBoxExtents = new Vector3(24f, 1f, 24f),
            Direction = new Vector3(-0.16f, -1f, 0.10f),
            Spread = 12f,
            InitialVelocityMin = 1.2f,
            InitialVelocityMax = 2.0f,
            Gravity = new Vector3(0, -0.25f, 0),
            ScaleMin = 0.05f,
            ScaleMax = 0.10f,
            Color = new Color(0.92f, 0.96f, 1.0f, 0.55f),
        };
        var snowMesh = new SphereMesh { Radius = 0.5f, Height = 1.0f, RadialSegments = 6, Rings = 4 };
        snowMesh.Material = MakeMat(new Color(0.95f, 0.97f, 1.0f), 0.2f, emission: new Color(0.85f, 0.92f, 1.0f), emissionEnergy: 0.4f);
        parent.AddChild(new GpuParticles3D
        {
            Position = new Vector3(0, 12f, 0),
            Amount = 160,
            Lifetime = 7.0f,
            Preprocess = 3.0f,
            ProcessMaterial = snowProc,
            DrawPass1 = snowMesh,
        });
    }

    public static StandardMaterial3D MakeMat(
        Color albedo,
        float roughness = 0.80f,
        float metallic = 0f,
        Color? emission = null,
        float emissionEnergy = 0f)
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

    public static void AddShadowDisc(Node3D parent, float diameter, float opacity = 0.46f)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.025f, 0),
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
