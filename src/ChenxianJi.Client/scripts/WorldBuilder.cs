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
        var flagstoneMain = ArtKit.CreateCourtyardStoneMat(new Vector2(2.4f, 22.0f));
        var flagstoneCross = ArtKit.CreateCourtyardStoneMat(new Vector2(9.6f, 1.5f));
        var flagstonePlaza = ArtKit.CreateCourtyardStoneMat(new Vector2(5.2f, 4.4f));
        var sageMeadow = ArtKit.CreateSageMeadowMat(new Vector2(12f, 13f));
        var earthPath = ArtKit.CreateEarthPathMat(new Vector2(2.6f, 9f));
        var earthCross = ArtKit.CreateEarthPathMat(new Vector2(9f, 1.6f));
        var arenaPlanks = ArtKit.CreateWoodPlankMat(new Vector2(4.5f, 3.0f));
        var cliffRockMat = MakeMat(new Color(0.28f, 0.35f, 0.42f), 0.92f);
        var snowDriftMat = MakeMat(new Color(0.89f, 0.92f, 0.95f), 0.86f);
        var streamWaterMat = ArtKit.CreateWaterMat(
            new Color(0.22f, 0.49f, 0.54f, 0.92f),
            new Color(0.11f, 0.28f, 0.35f, 0.98f),
            speed: 0.45f,
            scale: 4.5f);
        var riverBayWaterMat = ArtKit.CreateWaterMat(
            new Color(0.18f, 0.46f, 0.52f, 0.94f),
            new Color(0.08f, 0.23f, 0.32f, 0.98f),
            speed: 0.32f,
            scale: 3.4f);

        // 2. Ground terraces + extended mountain stream + Blender arched stone bridge
        AddBox(root, new Vector3(0, -0.35f, -10.5f), new Vector3(50, 0.7f, 22), courtyardStone);
        // Snowy cliff flanks bordering the northern cultivator plaza
        AddBox(root, new Vector3(-31.5f, -0.35f, -10.5f), new Vector3(15, 0.7f, 22), cliffRockMat);
        AddBox(root, new Vector3(31.5f, -0.35f, -10.5f), new Vector3(15, 0.7f, 22), cliffRockMat);
        // Expanded South Ancient Mortal Valley + Outer Ancient Road (78m wide x 57m deep, X in [-39, 39], Z in [3.5, 60.5])
        AddBox(root, new Vector3(0, -0.35f, 32.0f), new Vector3(78, 0.7f, 57), sageMeadow);

        AddBox(root, new Vector3(0, -0.72f, 2.2f), new Vector3(78, 0.3f, 4.4f), MakeMat(new Color(0.16f, 0.22f, 0.26f), 0.95f));
        AddWaterPlane(root, new Vector3(0, -0.22f, 2.2f), new Vector2(78f, 3.8f), streamWaterMat);
        var bankMat = MakeMat(new Color(0.54f, 0.59f, 0.60f), 0.86f);
        AddBox(root, new Vector3(0, -0.05f, 0.35f), new Vector3(78, 0.36f, 0.42f), bankMat);
        AddBox(root, new Vector3(0, -0.05f, 4.05f), new Vector3(78, 0.36f, 0.42f), bankMat);

        // Blender 4.5 Arched Stone Bridge (青石拱桥)
        PlaceBlenderAsset(root, "stone_bridge", new Vector3(0, 0, 2.2f), 0f, Vector3.One);

        // Layered road & plaza heights (strictly separated to prevent Z-fighting anywhere)
        // Layer 1 (top 0.010): E-W earth lanes (inside town + outside paifang post/pavilion/warehouse lanes)
        AddBox(root, new Vector3(0, 0.005f, 8.6f), new Vector3(34.0f, 0.010f, 2.8f), earthCross);
        AddBox(root, new Vector3(10.8f, 0.005f, 14.8f), new Vector3(21.6f, 0.010f, 2.3f), earthCross);
        AddBox(root, new Vector3(9.8f, 0.005f, 19.6f), new Vector3(19.6f, 0.010f, 2.1f), earthCross);
        AddBox(root, new Vector3(12.2f, 0.005f, 33.4f), new Vector3(23.5f, 0.010f, 2.4f), earthCross);
        AddBox(root, new Vector3(-4.2f, 0.005f, 16.5f), new Vector3(9.6f, 0.010f, 1.8f), earthCross);
        AddBox(root, new Vector3(-12.5f, 0.005f, 26.8f), new Vector3(24.0f, 0.010f, 2.3f), earthCross);
        AddBox(root, new Vector3(-10.5f, 0.005f, 35.8f), new Vector3(21.0f, 0.010f, 2.2f), earthCross);
        // Outer Ancient Road E-W earth spurs: to Qingxi Post Station, Ten-Li Pavilion, and Ferry Warehouse
        AddBox(root, new Vector3(-11.8f, 0.005f, 52.8f), new Vector3(23.5f, 0.010f, 2.6f), earthCross);
        AddBox(root, new Vector3(-20.4f, 0.005f, 55.6f), new Vector3(9.2f, 0.010f, 2.2f), earthCross);
        AddBox(root, new Vector3(12.4f, 0.005f, 53.6f), new Vector3(22.0f, 0.010f, 2.5f), earthCross);
        // Layer 2 (top 0.016): N-S earth lanes & west residential courtyard & river-fishing pier spur
        AddBox(root, new Vector3(-15.8f, 0.008f, 20.6f), new Vector3(2.5f, 0.016f, 24.5f), earthPath);
        AddBox(root, new Vector3(-24.8f, 0.008f, 28.2f), new Vector3(8.5f, 0.016f, 5.2f), earthCross);
        AddBox(root, new Vector3(-15.5f, 0.008f, 56.6f), new Vector3(2.6f, 0.016f, 7.6f), earthPath);
        // Layer 3 (top 0.022): East flagstone cross street (starts east of Village Square X=9.9 to avoid overlap)
        AddBox(root, new Vector3(19.8f, 0.011f, 25.4f), new Vector3(19.8f, 0.022f, 3.0f), flagstoneCross);
        // Layer 4 (top 0.028): N-S ancient flagstone avenues (青石古街延伸至青溪渡口 & 东坊商街)
        AddBox(root, new Vector3(0, 0.014f, 31.8f), new Vector3(4.6f, 0.028f, 55.4f), flagstoneMain);
        AddBox(root, new Vector3(17.4f, 0.014f, 21.8f), new Vector3(3.2f, 0.028f, 26.8f), flagstoneMain);
        // Layer 5 (top 0.034): Raised flagstone plazas (Spirit Mirror, Village Well/Mill Square, & Qingxi Dock Plaza)
        AddCylinder(root, new Vector3(0, 0.017f, 17.2f), 4.1f, 0.034f, flagstonePlaza, segments: 16);
        AddBox(root, new Vector3(1.5f, 0.017f, 27.2f), new Vector3(16.8f, 0.034f, 7.6f), flagstonePlaza);
        AddBox(root, new Vector3(0.0f, 0.017f, 57.6f), new Vector3(16.4f, 0.034f, 5.2f), flagstonePlaza);

        // Stone curb stones lining the central ancient flagstone avenue (bridge -> paifang -> dock plaza)
        var curbMat = MakeMat(new Color(0.72f, 0.69f, 0.61f), 0.88f);
        for (int i = 0; i < 44; i++)
        {
            var pz = 4.9f + i * 1.18f;
            if (pz > 54.6f) break;
            if (MathF.Abs(pz - 8.6f) < 1.7f || MathF.Abs(pz - 17.2f) < 4.2f || MathF.Abs(pz - 27.2f) < 4.2f
                || MathF.Abs(pz - 35.8f) < 1.6f || MathF.Abs(pz - 38.6f) < 1.2f || MathF.Abs(pz - 53.2f) < 1.9f)
                continue;
            AddBox(root, new Vector3(-2.44f, 0.045f, pz), new Vector3(0.32f, 0.08f, 0.72f), curbMat);
            AddBox(root, new Vector3(2.44f, 0.045f, pz), new Vector3(0.32f, 0.08f, 0.72f), curbMat);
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

        // =========================================================================
        // 4I. EXPANDED ANCIENT MORTAL QUARTER — 东侧古坊商街 (打铁铺 · 回春药铺 · 望山酒肆 · 染布架)
        // =========================================================================
        var smithySite = MortalRules.Sites.First(s => s.Id == "smithy");
        var smithyPos = new Vector3(smithySite.X, 0, smithySite.Z);
        var smithyRoot = PlaceBlenderPropWithTitle(root, "smithy_forge", smithyPos, 0f, "打铁铺", new Vector3(0, 2.616f, 2.642f), -24f, 7.2f, font);
        var forgeFireLight = new OmniLight3D
        {
            Position = new Vector3(-1.05f, 1.38f, 0.62f),
            LightColor = new Color(1.0f, 0.56f, 0.22f),
            LightEnergy = 1.95f,
            OmniRange = 6.8f,
        };
        smithyRoot.AddChild(forgeFireLight);

        var apothSite = MortalRules.Sites.First(s => s.Id == "apothecary");
        var apothPos = new Vector3(apothSite.X, 0, apothSite.Z);
        var apothRoot = PlaceBlenderPropWithTitle(root, "apothecary_shop", apothPos, 0f, "回春药铺", new Vector3(0, 2.696f, 2.662f), -24f, 7.4f, font);
        AddPointLight(apothRoot, new Vector3(0, 2.15f, 2.25f), new Color(1.0f, 0.84f, 0.54f), 1.15f, 6.8f);

        var tavernSite = MortalRules.Sites.First(s => s.Id == "tavern");
        var tavernPos = new Vector3(tavernSite.X, 0, tavernSite.Z);
        var tavernRoot = PlaceBlenderPropWithTitle(root, "ancient_tavern", tavernPos, 0f, "望山酒肆", new Vector3(0, 2.896f, 3.102f), -24f, 9.6f, font);
        AddPointLight(tavernRoot, new Vector3(0, 2.2f, 2.95f), new Color(1.0f, 0.68f, 0.36f), 1.45f, 8.5f);
        AddPointLight(tavernRoot, new Vector3(0, 5.1f, 2.25f), new Color(1.0f, 0.42f, 0.22f), 1.25f, 7.8f);

        var swayingClothRacks = new List<Node3D>();
        foreach (var (cx, cz, yaw) in new[] { (30.2f, 23.8f, 0.08f), (30.2f, 27.4f, -0.06f) })
        {
            var cr = PlaceBlenderAsset(root, "cloth_rack", new Vector3(cx, 0, cz), yaw, Vector3.One);
            AddShadowDisc(cr, 3.6f, 0.34f);
            swayingClothRacks.Add(cr);
        }

        // Ancient wooden grain handcarts parked along streets & courtyards
        foreach (var (cx, cz, yaw) in new[] { (16.6f, 25.2f, 0.35f), (19.2f, 8.2f, -0.52f), (-27.2f, 26.8f, 1.15f) })
        {
            var cart = PlaceBlenderAsset(root, "wooden_cart", new Vector3(cx, 0, cz), yaw, Vector3.One);
            AddShadowDisc(cart, 2.8f, 0.34f);
        }

        // =========================================================================
        // 4J. 中路南延 · 辘轳古井 · 石磨晒谷场 · 村口凡居古坊牌坊
        // =========================================================================
        var wellSite = MortalRules.Sites.First(s => s.Id == "well");
        var wellRoot = PlaceBlenderAsset(root, "village_well", new Vector3(wellSite.X, 0.034f, wellSite.Z), 0.22f, Vector3.One);
        AddShadowDisc(wellRoot, 3.8f, 0.36f, yOffset: 0.008f);

        var millSite = MortalRules.Sites.First(s => s.Id == "mill");
        var millRoot = PlaceBlenderAsset(root, "stone_mill", new Vector3(millSite.X, 0.034f, millSite.Z), 0f, Vector3.One);
        AddShadowDisc(millRoot, 6.2f, 0.28f, yOffset: 0.008f);

        // Grand Three-Bay Ancient Paifang Archway straddling the South Entrance Road (X=0, Z=38.6)
        var paifangRoot = PlaceBlenderPropWithTitle(root, "village_paifang", new Vector3(0, 0, 38.6f), 0f, "凡居古坊", new Vector3(0, 4.585f, 0.455f), -10f, 9.5f, font);
        AddPointLight(paifangRoot, new Vector3(-3.26f, 2.85f, 0.35f), new Color(1.0f, 0.62f, 0.30f), 1.2f, 6.5f);
        AddPointLight(paifangRoot, new Vector3(3.26f, 2.85f, 0.35f), new Color(1.0f, 0.62f, 0.30f), 1.2f, 6.5f);

        // =========================================================================
        // 4K. 西侧农桑扩建 · 溪畔旋转木水车 · 西畦梯田 · 观荷六角亭 · 白墙青瓦民居院落
        // =========================================================================
        var waterwheelRoot = PlaceBlenderAsset(root, "waterwheel_frame", new Vector3(-21.8f, 0, 4.25f), 0f, Vector3.One);
        AddShadowDisc(waterwheelRoot, 4.2f, 0.36f);
        var waterwheelRotor = new Node3D { Name = "WaterwheelRotor", Position = new Vector3(0, 1.68f, 0) };
        waterwheelRoot.AddChild(waterwheelRotor);
        var rotorMesh = InstantiateBlenderModel("waterwheel_wheel");
        if (rotorMesh is not null) waterwheelRotor.AddChild(rotorMesh);

        // Expanded terraced rice paddies & irrigation ditches west of South Rice Field
        BuildTerracedWestPaddies(root, streamWaterMat);

        // Hexagonal Lotus Viewing Pavilion on SW rim of Lotus Pond
        var lotusPav = PlaceBlenderAsset(root, "lotus_pavilion", new Vector3(-11.8f, 0, 20.4f), -0.35f, Vector3.One);
        AddShadowDisc(lotusPav, 4.6f, 0.38f);
        AddPointLight(lotusPav, new Vector3(0, 2.25f, 0), new Color(1.0f, 0.80f, 0.46f), 1.05f, 6.2f);

        // White-Plaster & Grey-Tile Courtyard Cottages (青瓦白墙民居院落)
        foreach (var (hx, hz, hyaw) in new[] { (-24.2f, 23.2f, 0.16f), (-29.8f, 29.8f, 0.42f), (-20.8f, 33.0f, -0.14f) })
        {
            var house = PlaceBlenderAsset(root, "ancient_cottage", new Vector3(hx, 0, hz), hyaw, Vector3.One);
            AddShadowDisc(house, 7.6f, 0.40f);
            AddPointLight(house, new Vector3(0.92f, 2.15f, 2.0f), new Color(1.0f, 0.78f, 0.44f), 0.95f, 5.8f);
        }
        BuildWestCourtyardDetails(root);

        // =========================================================================
        // 4L. 西南乡土祭祀 · 土地祠（香烟袅袅）与 红绸祈愿古银杏树
        // =========================================================================
        var shrineSite = MortalRules.Sites.First(s => s.Id == "shrine");
        var shrinePos = new Vector3(shrineSite.X, 0, shrineSite.Z);
        var shrineRoot = PlaceBlenderAsset(root, "earth_shrine", shrinePos, 0.12f, Vector3.One);
        AddShadowDisc(shrineRoot, 3.6f, 0.38f);
        AddPointLight(shrineRoot, new Vector3(0, 1.15f, 0.65f), new Color(1.0f, 0.64f, 0.32f), 1.10f, 5.2f);
        MountPlaque(shrineRoot, new Vector3(0, 1.70f, 0.90f), "土地祠", 0.95f, 0.30f, font, tiltDeg: -14f);
        var shrineIncensePos = shrinePos + new Vector3(0.12f, 1.24f, 1.04f);
        var incensePuffs = BuildIncenseSmokePuffs(root, shrineIncensePos);

        var wishingTree = PlaceBlenderAsset(root, "wishing_tree", new Vector3(-8.0f, 0, 33.4f), 0.35f, Vector3.One * 1.08f);
        AddShadowDisc(wishingTree, 5.6f, 0.44f);
        AddPointLight(wishingTree, new Vector3(0, 2.8f, 0.8f), new Color(1.0f, 0.80f, 0.36f), 0.95f, 6.8f);

        // =========================================================================
        // 4M. 牌坊外南扩 · 青溪驿道 · 青溪驿站 · 十里长亭 · 渡口货栈 · 青溪大渡与乌篷商船
        // =========================================================================
        // Ancient roadside milestone stele just south of Paifang Archway
        var milestoneRoot = PlaceBlenderAsset(root, "road_milestone", new Vector3(4.6f, 0, 42.6f), -0.18f, Vector3.One);
        AddShadowDisc(milestoneRoot, 2.6f, 0.36f);
        MountPlaque(milestoneRoot, new Vector3(0, 1.48f, 0.19f), "青溪古道", 0.78f, 0.24f, font, tiltDeg: -6f);

        // Qingxi Official Post Station (青溪驿站) + parked covered carriage (青篷马车)
        var postSite = MortalRules.Sites.First(s => s.Id == "post");
        var postPos = new Vector3(postSite.X, 0, postSite.Z);
        var postRoot = PlaceBlenderPropWithTitle(root, "post_station", postPos, 0f, "青溪驿站", new Vector3(0, 3.084f, 3.336f), -24f, 9.2f, font);
        AddPointLight(postRoot, new Vector3(-1.78f, 2.15f, 2.45f), new Color(1.0f, 0.56f, 0.26f), 1.35f, 7.6f);
        AddPointLight(postRoot, new Vector3(1.78f, 2.15f, 2.45f), new Color(1.0f, 0.56f, 0.26f), 1.35f, 7.6f);

        var carriageRoot = PlaceBlenderAsset(root, "ancient_carriage", new Vector3(-9.2f, 0, 53.8f), -0.26f, Vector3.One);
        AddShadowDisc(carriageRoot, 4.4f, 0.38f);
        AddPointLight(carriageRoot, new Vector3(0.86f, 1.35f, 0.80f), new Color(1.0f, 0.80f, 0.44f), 0.90f, 5.2f);

        // Ten-Li Lakeside Farewell Pavilion (十里长亭) overlooking west riverbay
        var pavSite = MortalRules.Sites.First(s => s.Id == "pavilion");
        var pavPos = new Vector3(pavSite.X, 0, pavSite.Z);
        var pavRoot = PlaceBlenderAsset(root, "roadside_pavilion", pavPos, 0.14f, Vector3.One);
        AddShadowDisc(pavRoot, 6.2f, 0.40f);
        AddPointLight(pavRoot, new Vector3(0, 2.38f, 0), new Color(1.0f, 0.80f, 0.46f), 1.25f, 7.4f);
        MountPlaque(pavRoot, new Vector3(0, 3.04f, 2.02f), "十里长亭", 1.38f, 0.38f, font, tiltDeg: -22f);

        // Qingxi Ferry Freight Warehouse (渡口货栈) + riverside freight handcarts
        var whRoot = PlaceBlenderPropWithTitle(root, "ferry_warehouse", new Vector3(15.8f, 0, 50.0f), 0f, "渡口货栈", new Vector3(0, 3.004f, 2.896f), -24f, 8.6f, font);
        AddPointLight(whRoot, new Vector3(0, 2.20f, 2.15f), new Color(1.0f, 0.78f, 0.44f), 1.35f, 7.8f);
        foreach (var (cx, cz, yaw) in new[] { (22.2f, 54.4f, -0.45f), (26.4f, 51.2f, 0.62f) })
        {
            var dCart = PlaceBlenderAsset(root, "wooden_cart", new Vector3(cx, 0, cz), yaw, Vector3.One);
            AddShadowDisc(dCart, 2.8f, 0.34f);
        }

        // Qingxi Riverbay (Z in [60.2, 77.2]) + stone embankment + twin walkable wooden piers + bobbing boats
        var (floatingBoats, riverFloat, riverRipple, riverFloatRest) = BuildQingxiRiverDock(root, riverBayWaterMat, bankMat, cliffRockMat, font);

        // 4H. 11 位古坊与渡口居民 (8 in town + 3 along south road & dock)
        foreach (var res in MortalRules.Residents)
            BuildSculptedResident(root, res, font);

        // 5. Blender Sculpted Scholar Pines (迎客松 / 覆雪青松, framing north plaza, village, & south riverbay)
        (float x, float z, float s, bool snowy)[] pines =
        [
            (-18.5f, -13.5f, 1.15f, true), (-14.5f, -17.5f, 1.0f, true), (-8.5f, -18.5f, 1.25f, true),
            (8.5f, -18.5f, 1.2f, true), (15.5f, -14.5f, 1.1f, true), (19.0f, -10.5f, 1.0f, true),
            (-18.2f, -1.8f, 1.05f, true), (18.2f, -1.8f, 1.1f, true),
            (-26.5f, -6.5f, 1.20f, true), (26.5f, -6.5f, 1.20f, true),
            // South & expanded ancient valley perimeter scholar pines
            (-32.5f, 8.2f, 1.10f, false), (-33.2f, 18.5f, 1.15f, false), (-33.0f, 36.2f, 1.12f, false),
            (-25.5f, 40.5f, 1.08f, false), (-14.5f, 41.2f, 1.05f, false),
            (16.2f, 40.8f, 1.08f, false), (26.5f, 39.8f, 1.15f, false),
            (32.5f, 33.5f, 1.10f, false), (33.2f, 19.2f, 1.08f, false), (31.8f, 9.5f, 1.05f, false),
            (14.2f, 34.5f, 0.94f, false), (-16.2f, 18.8f, 0.92f, false),
            // South ancient road & Qingxi riverbay pines
            (-31.8f, 47.5f, 1.14f, false), (-32.6f, 56.8f, 1.10f, false), (-8.2f, 44.6f, 1.02f, false),
            (8.6f, 44.8f, 1.04f, false), (28.5f, 46.2f, 1.12f, false), (32.2f, 56.2f, 1.15f, false),
            (21.6f, 58.2f, 0.96f, false), (-20.2f, 57.6f, 0.96f, false),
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

        // 6. Blender Paper Lantern Posts (凡居纸灯柱 + ground glow pool across core & expanded streets)
        Vector3[] lanterns =
        [
            new(-2.85f, 0, 4.7f), new(2.85f, 0, 4.7f),
            new(-2.85f, 0, -0.6f), new(2.85f, 0, -0.6f),
            new(-5.4f, 0, 8.6f), new(5.4f, 0, 8.6f),
            new(-3.1f, 0, 16.4f), new(3.1f, 0, 16.4f),
            new(8.2f, 0, 18.8f),
            // New lanterns along expanded ancient street, village square, west hamlet & paifang gate
            new(-2.95f, 0, 24.4f), new(2.95f, 0, 24.4f),
            new(-2.95f, 0, 32.2f), new(2.95f, 0, 32.2f),
            new(-4.8f, 0, 40.4f), new(4.8f, 0, 40.4f),
            new(15.2f, 0, 14.2f), new(15.2f, 0, 23.4f), new(15.2f, 0, 31.8f),
            new(26.6f, 0, 25.2f), new(-14.2f, 0, 26.2f), new(-16.2f, 0, 34.8f),
            // South ancient road, post station & Qingxi ferry dock lanterns
            new(-2.95f, 0, 46.8f), new(2.95f, 0, 46.8f),
            new(-2.95f, 0, 53.6f), new(2.95f, 0, 53.6f),
            new(-7.6f, 0, 58.8f), new(7.6f, 0, 58.8f),
            new(-18.2f, 0, 58.6f), new(-12.6f, 0, 58.6f),
            new(17.8f, 0, 58.4f),
        ];
        for (int i = 0; i < lanterns.Length; i++)
        {
            var lp = lanterns[i];
            var yaw = lp.X < 0 ? 0f : MathF.PI;
            var lRoot = PlaceBlenderAsset(root, "village_lantern", lp, yaw, Vector3.One);
            AddPointLight(lRoot, new Vector3(-0.32f, 1.95f, 0), new Color(1.0f, 0.80f, 0.48f), 0.85f, 6.0f);
            lRoot.AddChild(new MeshInstance3D
            {
                Position = new Vector3(-0.32f, 0.048f, 0),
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
            PondCenter = pondPos,
            TeaPotPos = teaPotPos,
            ShrineIncensePos = shrineIncensePos,
            FloatRestPos = floatRest,
            RiverFloatRestPos = riverFloatRest,
        };
    }

    private static (List<(Node3D Node, float BaseY, float Phase)> Boats, Node3D RiverFloat, MeshInstance3D RiverRipple, Vector3 RiverFloatRest)
        BuildQingxiRiverDock(Node3D parent, ShaderMaterial riverWaterMat, StandardMaterial3D bankMat, StandardMaterial3D rockMat, SystemFont font)
    {
        // Expansive Qingxi Riverbay seabed + shimmering water plane extending far south/east/west so camera never clips sky
        AddBox(parent, new Vector3(0, -0.82f, 82.2f), new Vector3(128f, 0.35f, 44.0f), MakeMat(new Color(0.11f, 0.19f, 0.24f), 0.95f));
        AddWaterPlane(parent, new Vector3(0, -0.22f, 82.2f), new Vector2(128f, 44.0f), riverWaterMat);

        // Carved granite riverside embankment along Z = 60.15 (leaving crisp joints at the two timber piers)
        AddBox(parent, new Vector3(-28.0f, -0.05f, 60.15f), new Vector3(22.0f, 0.38f, 0.56f), bankMat);
        AddBox(parent, new Vector3(-8.0f, -0.05f, 60.15f), new Vector3(11.6f, 0.38f, 0.56f), bankMat);
        AddBox(parent, new Vector3(20.6f, -0.05f, 60.15f), new Vector3(36.8f, 0.38f, 0.56f), bankMat);

        // Main Cargo Timber Pier (青溪渡口主栈桥: X in [-2.2, 2.2], Z in [59.8, 66.2])
        var mainPier = PlaceBlenderAsset(parent, "wooden_pier", new Vector3(0f, 0f, 59.8f), 0f, Vector3.One);
        AddPointLight(mainPier, new Vector3(-1.52f, 2.02f, 6.15f), new Color(1.0f, 0.50f, 0.22f), 1.45f, 8.2f);
        AddPointLight(mainPier, new Vector3(1.52f, 2.02f, 6.15f), new Color(1.0f, 0.50f, 0.22f), 1.45f, 8.2f);
        AddSign(mainPier, new Vector3(0f, 3.15f, 6.15f), "青溪渡口", new Color(0.99f, 0.92f, 0.70f), font, fontSize: 32);

        // West Riverside Deep-Water Fishing Pier (江湾钓栈: X = -15.5, Z in [59.8, 64.6])
        var fishPier = PlaceBlenderAsset(parent, "wooden_pier", new Vector3(-15.5f, 0f, 59.8f), 0f, new Vector3(0.74f, 1.0f, 0.75f));
        AddPointLight(fishPier, new Vector3(0f, 2.05f, 4.60f), new Color(1.0f, 0.72f, 0.36f), 1.15f, 6.8f);
        AddSign(fishPier, new Vector3(0f, 3.05f, 4.60f), "江湾钓栈", new Color(0.94f, 0.97f, 0.88f), font, fontSize: 28);

        // Deep-water bobbing float + ripple in front of West Fishing Pier
        var riverFloatRest = new Vector3(-15.5f, -0.15f, 66.05f);
        var riverFloat = new Node3D { Position = riverFloatRest, Visible = false };
        AddBox(riverFloat, Vector3.Zero, new Vector3(0.12f, 0.26f, 0.12f), MakeMat(new Color(0.90f, 0.28f, 0.20f), 0.35f));
        parent.AddChild(riverFloat);

        var riverRipple = new MeshInstance3D
        {
            Position = new Vector3(riverFloatRest.X, -0.205f, riverFloatRest.Z),
            Mesh = new TorusMesh { InnerRadius = 0.28f, OuterRadius = 0.33f, Rings = 20, RingSegments = 6 },
            MaterialOverride = MakeMat(new Color(0.76f, 0.94f, 0.86f), 0.2f),
            Visible = false,
        };
        parent.AddChild(riverRipple);

        // Three gently bobbing Blender boats: 1 grand merchant barge + 2 Jiangnan canopy sampans
        var boats = new List<(Node3D Node, float BaseY, float Phase)>();

        var barge = PlaceBlenderAsset(parent, "merchant_barge", new Vector3(6.2f, -0.22f, 65.4f), -0.18f, Vector3.One * 1.08f);
        AddPointLight(barge, new Vector3(3.15f, 2.15f, 0f), new Color(1.0f, 0.48f, 0.20f), 1.65f, 9.0f);
        boats.Add((barge, -0.22f, 0.0f));

        var westBoat = PlaceBlenderAsset(parent, "canopy_boat", new Vector3(-20.4f, -0.22f, 64.2f), 0.32f, Vector3.One);
        AddPointLight(westBoat, new Vector3(1.88f, 1.32f, 0f), new Color(1.0f, 0.78f, 0.42f), 1.05f, 6.2f);
        boats.Add((westBoat, -0.22f, 1.9f));

        var eastBoat = PlaceBlenderAsset(parent, "canopy_boat", new Vector3(21.8f, -0.22f, 65.2f), -2.72f, Vector3.One * 1.04f);
        AddPointLight(eastBoat, new Vector3(1.88f, 1.32f, 0f), new Color(1.0f, 0.78f, 0.42f), 1.05f, 6.2f);
        boats.Add((eastBoat, -0.22f, 3.6f));

        // Swaying waterside reeds (芦苇丛) & mossy river boulders framing the shoreline
        var reedMat = ArtKit.CreateFoliageMat(new Color(0.36f, 0.52f, 0.30f), new Color(0.76f, 0.72f, 0.44f), windStrength: 0.095f);
        var rockMesh = MeshKit.CreateFacetedRockMesh(71);
        foreach (var (rx, rz, count) in new[]
        {
            (-31.5f, 60.5f, 8), (-26.8f, 60.6f, 7), (-19.2f, 60.5f, 6),
            (-11.2f, 60.6f, 7), (-6.4f, 60.5f, 6), (8.6f, 60.5f, 6),
            (15.2f, 60.6f, 8), (24.5f, 60.5f, 8), (31.4f, 60.6f, 7),
        })
        {
            for (int i = 0; i < count; i++)
            {
                var ox = (i - count * 0.5f) * 0.34f + ((i % 2) * 0.08f);
                var oz = (i % 3 - 1) * 0.24f;
                var h = 1.05f + (i % 4) * 0.26f;
                AddCone(parent, new Vector3(rx + ox, h * 0.42f - 0.14f, rz + oz), 0.09f, h, reedMat);
            }
        }

        var riverRockMat = MakeMat(new Color(0.36f, 0.44f, 0.46f), 0.88f);
        var riverMossMat = MakeMat(new Color(0.34f, 0.54f, 0.36f), 0.86f);
        foreach (var (bx, bz, s) in new[]
        {
            (-29.2f, 63.4f, 1.45f), (15.2f, 65.4f, 1.25f), (30.2f, 64.6f, 1.55f),
        })
        {
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(bx, 0.14f, bz),
                Scale = new Vector3(s * 1.35f, s * 0.82f, s * 1.15f),
                Rotation = new Vector3(0, bx * 0.4f, 0),
                Mesh = rockMesh,
                MaterialOverride = riverRockMat,
            });
            parent.AddChild(new MeshInstance3D
            {
                Position = new Vector3(bx - 0.08f, 0.48f * s, bz),
                Scale = new Vector3(s * 1.02f, s * 0.24f, s * 0.88f),
                Rotation = new Vector3(0, bx * 0.4f, 0),
                Mesh = rockMesh,
                MaterialOverride = riverMossMat,
            });
        }

        return (boats, riverFloat, riverRipple, riverFloatRest);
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

    private static Node3D PlaceBlenderPropWithTitle(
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
        return g;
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

    private static void BuildTerracedWestPaddies(Node3D parent, ShaderMaterial waterMat)
    {
        var soil = ArtKit.CreateSoilFurrowMat(new Vector2(3.2f, 2.2f));
        var ridgeMat = MakeMat(new Color(0.46f, 0.42f, 0.34f), 0.92f);
        var bambooMat = MakeMat(new Color(0.62f, 0.56f, 0.36f), 0.84f);
        var greenCrop = ArtKit.CreateFoliageMat(new Color(0.40f, 0.60f, 0.28f), new Color(0.62f, 0.78f, 0.36f), windStrength: 0.055f);
        var goldCrop = ArtKit.CreateFoliageMat(new Color(0.84f, 0.66f, 0.24f), new Color(0.96f, 0.82f, 0.36f), windStrength: 0.075f);

        // Two scenic stepped ancient terraced rice paddies fed by the wooden waterwheel
        (Vector3 pos, Vector2 size, bool golden)[] paddies =
        [
            (new Vector3(-24.8f, 0, 10.2f), new Vector2(9.4f, 5.4f), true),
            (new Vector3(-25.6f, 0, 16.4f), new Vector2(8.8f, 4.6f), false),
        ];

        foreach (var (pos, size, golden) in paddies)
        {
            var g = new Node3D { Position = pos };
            parent.AddChild(g);
            AddBox(g, new Vector3(0, 0.06f, 0), new Vector3(size.X + 0.5f, 0.14f, size.Y + 0.5f), ridgeMat);
            AddBox(g, new Vector3(0, 0.10f, 0), new Vector3(size.X, 0.10f, size.Y), soil);
            // Thin irrigating water sheen between ridges
            AddWaterPlane(g, new Vector3(0, 0.162f, 0), new Vector2(size.X - 0.3f, size.Y - 0.3f), waterMat);

            var cropMat = golden ? goldCrop : greenCrop;
            var cols = (int)(size.X / 1.05f);
            var rows = (int)(size.Y / 0.85f);
            for (int c = 0; c < cols; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    var px = (c - (cols - 1) * 0.5f) * 1.02f + ((r % 2) * 0.14f);
                    var pz = (r - (rows - 1) * 0.5f) * 0.82f;
                    AddCone(g, new Vector3(px, golden ? 0.52f : 0.38f, pz), golden ? 0.21f : 0.17f, golden ? 0.82f : 0.52f, cropMat);
                }
            }
        }

        // Shallow stone-lined irrigation ditch from waterwheel south to paddies
        AddBox(parent, new Vector3(-21.05f, 0.04f, 7.2f), new Vector3(0.68f, 0.10f, 3.2f), ridgeMat);
        AddWaterPlane(parent, new Vector3(-21.05f, 0.10f, 7.2f), new Vector2(0.42f, 3.0f), waterMat);

        // Rustic bamboo fence along west meadow edge & traditional straw scarecrow (稻草人)
        for (int i = 0; i < 12; i++)
        {
            var fz = 7.4f + i * 1.08f;
            AddCylinder(parent, new Vector3(-30.5f, 0.42f, fz), 0.05f, 0.84f, bambooMat, segments: 6);
        }
        AddBox(parent, new Vector3(-30.5f, 0.58f, 13.4f), new Vector3(0.08f, 0.08f, 12.6f), bambooMat);
        AddBox(parent, new Vector3(-30.5f, 0.30f, 13.4f), new Vector3(0.08f, 0.08f, 12.6f), bambooMat);

        // Scarecrow overlooking the golden terraced paddy
        var sc = new Node3D { Position = new Vector3(-19.8f, 0, 12.9f), Rotation = new Vector3(0, 0.4f, 0) };
        parent.AddChild(sc);
        var woodMat = MakeMat(new Color(0.42f, 0.29f, 0.19f), 0.88f);
        var strawMat = MakeMat(new Color(0.86f, 0.72f, 0.38f), 0.90f);
        var coatMat = MakeMat(new Color(0.32f, 0.44f, 0.54f), 0.86f);
        AddCylinder(sc, new Vector3(0, 0.92f, 0), 0.055f, 1.84f, woodMat, segments: 6);
        AddBox(sc, new Vector3(0, 1.38f, 0), new Vector3(1.22f, 0.08f, 0.08f), woodMat);
        AddBox(sc, new Vector3(0, 1.18f, 0), new Vector3(0.46f, 0.62f, 0.26f), coatMat);
        AddCylinder(sc, new Vector3(0, 1.66f, 0), 0.16f, 0.26f, strawMat, segments: 8);
        AddCone(sc, new Vector3(0, 1.92f, 0), 0.44f, 0.28f, strawMat);
    }

    private static void BuildWestCourtyardDetails(Node3D parent)
    {
        var bambooMat = MakeMat(new Color(0.64f, 0.56f, 0.36f), 0.86f);
        var soil = ArtKit.CreateSoilFurrowMat(new Vector2(2.0f, 1.4f));
        var cabbageMat = MakeMat(new Color(0.44f, 0.68f, 0.36f), 0.80f);
        var radishMat = MakeMat(new Color(0.86f, 0.42f, 0.32f), 0.78f);
        var hayMat = MakeMat(new Color(0.84f, 0.70f, 0.36f), 0.92f);
        var woodMat = MakeMat(new Color(0.40f, 0.27f, 0.18f), 0.90f);

        // Bamboo courtyard fences framing the residential cottages
        void BuildBambooFence(Vector3 center, float len, float yaw)
        {
            var g = new Node3D { Position = center, Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(g);
            int posts = Math.Max(3, (int)(len / 0.42f));
            for (int i = 0; i <= posts; i++)
            {
                var px = -len * 0.5f + len * (i / (float)posts);
                AddCylinder(g, new Vector3(px, 0.48f, 0), 0.042f, 0.96f, bambooMat, segments: 6);
            }
            AddBox(g, new Vector3(0, 0.72f, 0), new Vector3(len, 0.07f, 0.08f), bambooMat);
            AddBox(g, new Vector3(0, 0.34f, 0), new Vector3(len, 0.07f, 0.08f), bambooMat);
        }

        BuildBambooFence(new Vector3(-28.4f, 0, 23.6f), 3.6f, 0.22f);
        BuildBambooFence(new Vector3(-25.8f, 0, 34.4f), 4.2f, -0.15f);
        BuildBambooFence(new Vector3(-17.8f, 0, 29.8f), 3.4f, MathF.PI * 0.5f);

        // Raised home vegetable garden bed (农家菜畦) outside west cottages
        var veg = new Node3D { Position = new Vector3(-26.2f, 0, 31.8f), Rotation = new Vector3(0, -0.10f, 0) };
        parent.AddChild(veg);
        AddBox(veg, new Vector3(0, 0.08f, 0), new Vector3(3.8f, 0.16f, 2.5f), soil);
        for (int r = -1; r <= 1; r++)
        {
            for (int c = -2; c <= 2; c++)
            {
                var cx = c * 0.68f;
                var cz = r * 0.72f;
                AddCylinder(veg, new Vector3(cx, 0.22f, cz), 0.18f, 0.16f, (r + c) % 3 == 0 ? radishMat : cabbageMat, segments: 8);
            }
        }

        // Traditional conical golden haystacks (稻草垛) & stacked firewood bundles (柴火垛)
        foreach (var (hx, hz, hs) in new[] { (-31.6f, 24.5f, 1.05f), (-32.4f, 26.8f, 0.90f), (-24.6f, 36.2f, 1.0f), (12.8f, 28.4f, 0.92f) })
        {
            AddCylinder(parent, new Vector3(hx, 0.42f * hs, hz), 0.72f * hs, 0.84f * hs, hayMat, segments: 12);
            AddCone(parent, new Vector3(hx, 1.24f * hs, hz), 0.80f * hs, 0.92f * hs, hayMat);
        }

        foreach (var (fx, fz, yaw) in new[] { (-28.6f, 32.8f, 0.3f), (-18.2f, 24.4f, -0.4f) })
        {
            var fg = new Node3D { Position = new Vector3(fx, 0, fz), Rotation = new Vector3(0, yaw, 0) };
            parent.AddChild(fg);
            for (int row = 0; row < 3; row++)
            {
                for (int c = 0; c < 4 - row; c++)
                {
                    AddBox(fg, new Vector3(-0.36f + c * 0.24f + row * 0.12f, 0.12f + row * 0.18f, 0), new Vector3(0.20f, 0.18f, 0.92f), woodMat);
                }
            }
        }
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
        for (int i = 0; i < 24; i++)
        {
            var x = -30f + i * 2.6f;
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
        // Flanking rocky ridges framing the northern cultivator plaza on X = ±25.5
        for (int i = 0; i < 8; i++)
        {
            var z = -19.5f + i * 2.6f;
            var sz = 2.0f + (i % 3) * 0.5f;
            foreach (var sx in new[] { -25.8f, 25.8f })
            {
                parent.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(sx, 0.35f, z),
                    Scale = new Vector3(sz * 1.1f, sz * 1.35f, sz),
                    Rotation = new Vector3(0.15f * i, 0.9f * i, 0),
                    Mesh = rockMesh,
                    MaterialOverride = rockMat,
                });
            }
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
            // Expanded ancient valley mossy boulders & wildflower patches
            (-6.5f, 30.8f), (-14.5f, 38.6f), (6.5f, 36.2f), (11.5f, 38.8f),
            (28.5f, 16.5f), (29.2f, 34.5f), (-28.8f, 20.2f), (-31.5f, 34.2f),
            (27.8f, 9.2f), (-19.2f, 38.2f), (21.5f, 38.2f),
            // South ancient road & Qingxi riverbay mossy boulders & wildflowers
            (-11.5f, 43.2f), (11.2f, 43.8f), (-27.8f, 50.6f), (-29.2f, 58.2f),
            (25.2f, 44.5f), (29.4f, 57.6f), (9.8f, 57.2f), (-19.6f, 53.2f),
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
            EmissionBoxExtents = new Vector3(36f, 1f, 48f),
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
            Position = new Vector3(0, 12f, 16f),
            Amount = 180,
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
