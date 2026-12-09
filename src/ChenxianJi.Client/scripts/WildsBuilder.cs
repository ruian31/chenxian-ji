using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class WildsVisualRefs
{
    public required Node3D Root;
    public required Godot.Environment WildsEnv;
    public required MeshInstance3D ReturnPortalRune;
    public required MeshInstance3D AltarSealRune;
    public required List<Node3D> FloatingCrystals;
}

public static class WildsBuilder
{
    public static WildsVisualRefs BuildWilds(SystemFont font)
    {
        var root = new Node3D { Name = "YoucuiWilds", Visible = false };

        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.14f, 0.28f, 0.29f),
            SkyHorizonColor = new Color(0.24f, 0.42f, 0.40f),
            GroundBottomColor = new Color(0.10f, 0.18f, 0.17f),
            GroundHorizonColor = new Color(0.18f, 0.32f, 0.30f),
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color(0.50f, 0.74f, 0.70f),
            AmbientLightEnergy = 0.66f,
            TonemapMode = Godot.Environment.ToneMapper.Aces,
            TonemapExposure = 0.96f,
            AdjustmentEnabled = true,
            AdjustmentContrast = 1.08f,
            AdjustmentSaturation = 1.08f,
            FogEnabled = true,
            FogLightColor = new Color(0.16f, 0.32f, 0.30f),
            FogDensity = 0.0052f,
            GlowEnabled = true,
            GlowIntensity = 0.55f,
            GlowBloom = 0.22f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
        };

        // Deep jade forest ground using shared PBR textures
        var forestGround = ArtKit.CreateSageMeadowMat(new Vector2(8f, 8f));
        forestGround.AlbedoColor = new Color(0.34f, 0.52f, 0.46f);
        forestGround.Roughness = 0.88f;
        AddBox(root, new Vector3(0, -0.35f, -3.2f), new Vector3(52, 0.7f, 52), forestGround);

        // Central stone hunting trail connecting South Return Portal -> North Demon Altar
        var trailMat = ArtKit.CreateEarthPathMat(new Vector2(2.4f, 9f));
        trailMat.AlbedoColor = new Color(0.50f, 0.58f, 0.54f);
        AddBox(root, new Vector3(0, 0.015f, -2.6f), new Vector3(3.4f, 0.04f, 26f), trailMat);

        // Outer cliff rim boundary rocks
        var rockMat = WorldBuilder.MakeMat(new Color(0.20f, 0.31f, 0.31f), 0.90f);
        for (int i = 0; i < 16; i++)
        {
            var z = -22f + i * 2.4f;
            AddBoulder(root, new Vector3(-18.2f, 0.5f, z), 1.6f + (i % 3) * 0.45f, rockMat);
            AddBoulder(root, new Vector3(18.2f, 0.5f, z), 1.5f + ((i + 1) % 3) * 0.45f, rockMat);
        }

        // South Return Teleport Array (matches wilds-world.js at (0, 11.2))
        var portalPos = new Vector3(CombatRules.WildsPortalZone.X, 0.05f, CombatRules.WildsPortalZone.Z);
        AddCylinder(root, portalPos + new Vector3(0, 0.06f, 0), 2.5f, 2.8f, 0.16f, WorldBuilder.MakeMat(new Color(0.28f, 0.38f, 0.42f), 0.78f));
        var returnRune = new MeshInstance3D
        {
            Position = portalPos + new Vector3(0, 0.17f, 0),
            Mesh = new PlaneMesh { Size = new Vector2(4.9f, 4.9f) },
            MaterialOverride = ArtKit.CreateRuneRingMat(new Color(0.54f, 0.86f, 1.0f, 0.92f), speed: 0.95f),
        };
        root.AddChild(returnRune);
        AddLabel(root, portalPos + new Vector3(0, 1.75f, 0), "归宗传送阵 · 按 F 返回尘仙山门", font, new Color(0.76f, 0.94f, 1.0f));

        // North Ancient Beast Altar (matches wilds-world.js at (0, -16.5))
        var altarPos = new Vector3(0f, 0.18f, -16.5f);
        AddCylinder(root, altarPos, 3.8f, 4.4f, 0.36f, WorldBuilder.MakeMat(new Color(0.26f, 0.30f, 0.38f), 0.82f));
        var altarSeal = new MeshInstance3D
        {
            Position = new Vector3(0f, 0.39f, -16.5f),
            Mesh = new PlaneMesh { Size = new Vector2(7.0f, 7.0f) },
            MaterialOverride = ArtKit.CreateRuneRingMat(new Color(1.0f, 0.62f, 0.48f, 0.82f), speed: -0.65f),
        };
        root.AddChild(altarSeal);
        AddLabel(root, new Vector3(0f, 2.0f, -16.5f), "幽翠灵林 · 妖王古坛", font, new Color(1.0f, 0.82f, 0.66f));

        // Emerald spirit pines matching WorldCollisions.WildsCircles
        (float X, float Z, float Scale)[] pines =
        [
            (-14.0f, 9.0f, 1.30f), (14.0f, 9.0f, 1.25f),
            (-14.5f, -1.0f, 1.35f), (14.8f, -1.5f, 1.20f),
            (-13.5f, -13.0f, 1.40f), (14.2f, -16.0f, 1.30f),
            (-6.2f, 6.2f, 1.00f), (6.5f, 6.4f, 1.05f),
            (-5.8f, -4.5f, 0.95f), (5.8f, -5.2f, 1.00f),
        ];
        foreach (var (px, pz, s) in pines)
        {
            var g = new Node3D { Position = new Vector3(px, 0, pz), Rotation = new Vector3(0, (px + pz) * 0.7f, 0), Scale = Vector3.One * s };
            root.AddChild(g);
            var pine = WorldBuilder.InstantiateBlenderModel("scholar_pine");
            if (pine is not null) g.AddChild(pine);
            WorldBuilder.AddShadowDisc(g, 3.6f, 0.44f);
        }

        // 4 Jade spirit lanterns
        (float X, float Z)[] lanterns = [(-3.5f, 8.2f), (3.5f, 8.2f), (-4.5f, -13.5f), (4.5f, -13.5f)];
        foreach (var (lx, lz) in lanterns)
        {
            var g = new Node3D { Position = new Vector3(lx, 0, lz) };
            root.AddChild(g);
            var lantern = WorldBuilder.InstantiateBlenderModel("village_lantern");
            if (lantern is not null) g.AddChild(lantern);
            g.AddChild(new OmniLight3D
            {
                Position = new Vector3(0, 2.2f, 0),
                LightColor = new Color(0.56f, 0.96f, 0.78f),
                LightEnergy = 1.6f,
                OmniRange = 8.5f,
            });
            g.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 0.04f, 0),
                Mesh = new PlaneMesh { Size = new Vector2(4.2f, 4.2f) },
                MaterialOverride = ArtKit.CreateLanternPoolMat(new Color(0.45f, 0.95f, 0.76f, 0.24f)),
            });
        }

        // Spirit herb & cold-iron mineral crystal clusters from wilds-world.js
        var floating = new List<Node3D>();
        (float X, float Z, bool IsHerb)[] nodes =
        [
            (-8.5f, 3.5f, true), (8.8f, 2.2f, true), (-9.8f, -8.6f, true), (10.2f, -7.8f, true),
            (-11.5f, -2.4f, false), (11.2f, -13.4f, false),
        ];
        var herbMat = WorldBuilder.MakeMat(new Color(0.49f, 0.94f, 0.84f), 0.30f, emission: new Color(0.24f, 0.78f, 0.66f), emissionEnergy: 1.2f);
        var ironMat = WorldBuilder.MakeMat(new Color(0.65f, 0.79f, 1.0f), 0.28f, metallic: 0.35f, emission: new Color(0.32f, 0.56f, 0.94f), emissionEnergy: 1.2f);
        foreach (var (nx, nz, isHerb) in nodes)
        {
            var cluster = new Node3D { Position = new Vector3(nx, 0, nz) };
            root.AddChild(cluster);
            AddCylinder(cluster, new Vector3(0, 0.16f, 0), 0.38f, 0.48f, 0.32f, rockMat);
            for (int c = 0; c < 3; c++)
            {
                var ang = c * MathF.Tau / 3f;
                var crystal = new MeshInstance3D
                {
                    Position = new Vector3(MathF.Cos(ang) * 0.22f, 0.56f + c * 0.06f, MathF.Sin(ang) * 0.22f),
                    Rotation = new Vector3(MathF.Sin(ang) * 0.25f, ang, -MathF.Cos(ang) * 0.25f),
                    Mesh = isHerb
                        ? new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.13f, Height = 0.68f, RadialSegments = 5 }
                        : new PrismMesh { Size = new Vector3(0.26f, 0.62f, 0.26f) },
                    MaterialOverride = isHerb ? herbMat : ironMat,
                };
                cluster.AddChild(crystal);
                floating.Add(crystal);
            }
        }

        // Subtle drifting jade fireflies / spirit motes
        var particles = new GpuParticles3D
        {
            Position = new Vector3(0, 2.6f, -3f),
            Amount = 64,
            Lifetime = 6.0,
            ProcessMaterial = new ParticleProcessMaterial
            {
                EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box,
                EmissionBoxExtents = new Vector3(16f, 2.2f, 18f),
                Gravity = new Vector3(0.18f, 0.08f, -0.06f),
                InitialVelocityMin = 0.08f,
                InitialVelocityMax = 0.26f,
                ScaleMin = 0.06f,
                ScaleMax = 0.12f,
            },
            DrawPass1 = new SphereMesh
            {
                Radius = 0.09f,
                Height = 0.18f,
                Material = WorldBuilder.MakeMat(new Color(0.62f, 0.98f, 0.84f), 0.2f, emission: new Color(0.55f, 0.96f, 0.80f), emissionEnergy: 2.0f),
            },
        };
        root.AddChild(particles);

        return new WildsVisualRefs
        {
            Root = root,
            WildsEnv = env,
            ReturnPortalRune = returnRune,
            AltarSealRune = altarSeal,
            FloatingCrystals = floating,
        };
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

    private static void AddCylinder(Node3D parent, Vector3 pos, float topR, float botR, float h, Material mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Mesh = new CylinderMesh { TopRadius = topR, BottomRadius = botR, Height = h, RadialSegments = 12 },
            MaterialOverride = mat,
        });
    }

    private static void AddBoulder(Node3D parent, Vector3 pos, float r, Material mat)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = pos,
            Scale = new Vector3(r * 1.15f, r * 0.72f, r),
            Mesh = new SphereMesh { Radius = 1f, Height = 2f, RadialSegments = 7, Rings = 5 },
            MaterialOverride = mat,
        });
    }

    private static void AddLabel(Node3D parent, Vector3 pos, string text, SystemFont font, Color color)
    {
        parent.AddChild(new Label3D
        {
            Position = pos,
            Text = text,
            Font = font,
            FontSize = 30,
            OutlineSize = 7,
            PixelSize = 0.0095f,
            Modulate = color,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        });
    }
}
