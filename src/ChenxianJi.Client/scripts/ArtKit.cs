using Godot;

namespace ChenxianJi.Client;

public static class ArtKit
{
    private static Shader? _waterShader;
    private static Shader? _waterfallShader;
    private static Shader? _terrainShader;
    private static Shader? _runeShader;
    private static Shader? _foliageShader;
    private static Shader? _lanternPoolShader;
    private static readonly Dictionary<string, StandardMaterial3D> SharedPbrCache = [];

    private static Shader LoadShader(ref Shader? cache, string path)
    {
        cache ??= GD.Load<Shader>(path);
        return cache;
    }

    public static ShaderMaterial CreateWaterMat(Color shallow, Color deep, float speed = 0.50f, float scale = 3.8f)
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _waterShader, "res://assets/shaders/stylized_water.gdshader") };
        mat.SetShaderParameter("shallow_color", shallow);
        mat.SetShaderParameter("deep_color", deep);
        mat.SetShaderParameter("wave_speed", speed);
        mat.SetShaderParameter("wave_scale", scale);
        return mat;
    }

    public static ShaderMaterial CreateWaterfallMat(float speed = 1.45f, float streakScale = 7.5f)
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _waterfallShader, "res://assets/shaders/waterfall.gdshader") };
        mat.SetShaderParameter("flow_speed", speed);
        mat.SetShaderParameter("streak_scale", streakScale);
        return mat;
    }

    public static ShaderMaterial CreateBasinTerrainMat()
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _terrainShader, "res://assets/shaders/basin_terrain.gdshader") };
        mat.SetShaderParameter("grass_albedo", GD.Load<Texture2D>("res://assets/textures/meadow_grass_albedo.png"));
        mat.SetShaderParameter("grass_normal", GD.Load<Texture2D>("res://assets/textures/meadow_grass_normal.png"));
        mat.SetShaderParameter("road_albedo", GD.Load<Texture2D>("res://assets/textures/earth_path_albedo.png"));
        mat.SetShaderParameter("road_normal", GD.Load<Texture2D>("res://assets/textures/earth_path_normal.png"));
        mat.SetShaderParameter("stone_albedo", GD.Load<Texture2D>("res://assets/textures/stone_courtyard_albedo.png"));
        mat.SetShaderParameter("stone_normal", GD.Load<Texture2D>("res://assets/textures/stone_courtyard_normal.png"));
        mat.SetShaderParameter("cliff_albedo", GD.Load<Texture2D>("res://assets/textures/stone_carved_albedo.png"));
        mat.SetShaderParameter("cliff_normal", GD.Load<Texture2D>("res://assets/textures/stone_carved_normal.png"));
        return mat;
    }

    public static ShaderMaterial CreateRuneRingMat(Color color, float speed = 0.40f)
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _runeShader, "res://assets/shaders/rune_ring.gdshader") };
        mat.SetShaderParameter("ring_color", color);
        mat.SetShaderParameter("speed", speed);
        return mat;
    }

    public static ShaderMaterial CreateFoliageMat(Color baseColor, Color tipColor, float windStrength = 0.06f)
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _foliageShader, "res://assets/shaders/stylized_foliage.gdshader") };
        mat.SetShaderParameter("albedo_color", baseColor);
        mat.SetShaderParameter("tip_color", tipColor);
        mat.SetShaderParameter("wind_strength", windStrength);
        return mat;
    }

    public static ShaderMaterial CreateLanternPoolMat(Color color)
    {
        var mat = new ShaderMaterial { Shader = LoadShader(ref _lanternPoolShader, "res://assets/shaders/lantern_pool.gdshader") };
        mat.SetShaderParameter("glow_color", color);
        return mat;
    }

    private static StandardMaterial3D BuildTexturedPbr(
        string texStem,
        Color tint,
        float roughness,
        float metallic = 0f,
        float normalScale = 0.85f,
        Vector2? uvScale = null)
    {
        var albedo = GD.Load<Texture2D>($"res://assets/textures/{texStem}_albedo.png");
        var normal = GD.Load<Texture2D>($"res://assets/textures/{texStem}_normal.png");
        var mat = new StandardMaterial3D
        {
            AlbedoColor = tint,
            AlbedoTexture = albedo,
            Roughness = roughness,
            Metallic = metallic,
            NormalEnabled = normal is not null,
            NormalTexture = normal,
            NormalScale = normalScale,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        if (uvScale is not null)
        {
            mat.Uv1Scale = new Vector3(uvScale.Value.X, uvScale.Value.Y, 1f);
        }
        return mat;
    }

    private static StandardMaterial3D BuildFoliagePbr(string texStem, Color tint, Color backlight)
    {
        var mat = BuildTexturedPbr(texStem, tint, roughness: 0.78f, normalScale: 0.55f);
        mat.BacklightEnabled = true;
        mat.Backlight = backlight * 0.48f;
        return mat;
    }

    public static StandardMaterial3D CreateCourtyardStoneMat(Vector2 uvScale) =>
        BuildTexturedPbr("stone_courtyard", new Color(0.82f, 0.80f, 0.75f), roughness: 0.86f, normalScale: 0.98f, uvScale: uvScale);

    public static StandardMaterial3D CreateMountainTreadMat()
    {
        var mat = BuildTexturedPbr("stone_carved", Colors.White, roughness: 0.94f, normalScale: 0.75f);
        mat.VertexColorUseAsAlbedo = true;
        return mat;
    }

    public static StandardMaterial3D CreateSageMeadowMat(Vector2 uvScale) =>
        BuildTexturedPbr("meadow_grass", Colors.White, roughness: 0.94f, normalScale: 0.80f, uvScale: uvScale);

    public static StandardMaterial3D CreateEarthPathMat(Vector2 uvScale) =>
        BuildTexturedPbr("earth_path", Colors.White, roughness: 0.94f, normalScale: 0.90f, uvScale: uvScale);

    public static StandardMaterial3D CreateSoilFurrowMat(Vector2 uvScale) =>
        BuildTexturedPbr("soil_furrow", Colors.White, roughness: 0.96f, normalScale: 1.10f, uvScale: uvScale);

    public static StandardMaterial3D CreateWoodPlankMat(Vector2 uvScale) =>
        BuildTexturedPbr("wood_timber", new Color(1.06f, 1.02f, 0.96f), roughness: 0.82f, normalScale: 0.85f, uvScale: uvScale);

    private static StandardMaterial3D? ResolveSharedBlenderMaterial(string matName)
    {
        if (SharedPbrCache.TryGetValue(matName, out var cached))
            return cached;

        StandardMaterial3D? mat = matName switch
        {
            "Mat_WoodTimber" => BuildTexturedPbr("wood_timber", Colors.White, roughness: 0.78f, normalScale: 0.85f),
            "Mat_DarkWood" => BuildTexturedPbr("wood_timber", new Color(0.52f, 0.42f, 0.36f), roughness: 0.72f, normalScale: 0.85f),
            "Mat_WoodCrimson" => BuildTexturedPbr("wood_crimson", Colors.White, roughness: 0.56f, normalScale: 0.70f),
            "Mat_StoneCarved" => BuildTexturedPbr("stone_carved", new Color(0.76f, 0.82f, 0.84f), roughness: 0.84f, normalScale: 0.95f),
            "Mat_StoneCoping" => BuildTexturedPbr("stone_carved", new Color(1.18f, 1.20f, 1.15f), roughness: 0.78f, normalScale: 0.80f),
            "Mat_PlasterWall" => BuildTexturedPbr("plaster_wall", Colors.White, roughness: 0.90f, normalScale: 0.65f),
            "Mat_RoofTealA" => BuildTexturedPbr("roof_teal", new Color(0.92f, 0.98f, 1.0f), roughness: 0.46f, metallic: 0.08f, normalScale: 0.90f),
            "Mat_RoofTealB" => BuildTexturedPbr("roof_teal", new Color(1.08f, 1.12f, 1.10f), roughness: 0.48f, metallic: 0.08f, normalScale: 0.90f),
            "Mat_RoofRustA" => BuildTexturedPbr("roof_rust", new Color(0.94f, 0.94f, 0.94f), roughness: 0.66f, normalScale: 0.85f),
            "Mat_RoofRustB" => BuildTexturedPbr("roof_rust", new Color(1.08f, 1.04f, 1.02f), roughness: 0.68f, normalScale: 0.85f),
            "Mat_RoofSlateA" => BuildTexturedPbr("roof_teal", new Color(0.72f, 0.76f, 0.82f), roughness: 0.58f, metallic: 0.05f, normalScale: 0.90f),
            "Mat_RoofSlateB" => BuildTexturedPbr("roof_teal", new Color(0.86f, 0.90f, 0.96f), roughness: 0.60f, metallic: 0.05f, normalScale: 0.90f),
            "Mat_RoofTeaA" => BuildTexturedPbr("wood_timber", new Color(0.84f, 0.78f, 0.68f), roughness: 0.78f, normalScale: 0.75f),
            "Mat_RoofTeaB" => BuildTexturedPbr("wood_timber", new Color(0.96f, 0.88f, 0.76f), roughness: 0.80f, normalScale: 0.75f),
            "Mat_RidgeSlate" => BuildTexturedPbr("stone_carved", new Color(0.45f, 0.62f, 0.66f), roughness: 0.56f, metallic: 0.12f, normalScale: 0.80f),
            "Mat_BrickWall" => BuildTexturedPbr("stone_carved", new Color(0.88f, 0.50f, 0.42f), roughness: 0.88f, normalScale: 0.95f),
            "Mat_PineBark" => BuildTexturedPbr("wood_timber", new Color(0.68f, 0.52f, 0.42f), roughness: 0.92f, normalScale: 1.05f),
            "Mat_PineDark" => BuildTexturedPbr("meadow_grass", new Color(0.55f, 0.88f, 0.74f), roughness: 0.86f, normalScale: 0.70f),
            "Mat_PineTop" => BuildTexturedPbr("meadow_grass", new Color(0.84f, 1.12f, 0.86f), roughness: 0.84f, normalScale: 0.65f),
            "Mat_GinkgoDark" => BuildTexturedPbr("meadow_grass", new Color(1.42f, 1.06f, 0.36f), roughness: 0.82f, normalScale: 0.65f),
            "Mat_GinkgoGold" => BuildTexturedPbr("meadow_grass", new Color(1.75f, 1.42f, 0.52f), roughness: 0.76f, normalScale: 0.60f),
            "Mat_BurlapSack" => BuildTexturedPbr("plaster_wall", new Color(0.86f, 0.76f, 0.56f), roughness: 0.94f, normalScale: 0.90f),
            "Mat_ClothIndigo" => BuildTexturedPbr("plaster_wall", new Color(0.28f, 0.48f, 0.72f), roughness: 0.86f, normalScale: 0.55f),
            "Mat_ClothOchre" => BuildTexturedPbr("plaster_wall", new Color(0.96f, 0.76f, 0.32f), roughness: 0.86f, normalScale: 0.55f),
            "Mat_ClothMadder" => BuildTexturedPbr("plaster_wall", new Color(0.80f, 0.32f, 0.28f), roughness: 0.86f, normalScale: 0.55f),
            "Mat_HempRope" => BuildTexturedPbr("wood_timber", new Color(0.98f, 0.88f, 0.64f), roughness: 0.92f, normalScale: 0.80f),
            "Mat_CityStone" => BuildTexturedPbr("stone_carved", new Color(0.68f, 0.70f, 0.70f), roughness: 0.88f, normalScale: 1.05f),
            "Mat_CityCrenel" => BuildTexturedPbr("stone_carved", new Color(0.80f, 0.81f, 0.78f), roughness: 0.84f, normalScale: 0.95f),
            "Mat_SailCream" => BuildTexturedPbr("plaster_wall", new Color(0.94f, 0.86f, 0.70f), roughness: 0.86f, normalScale: 0.60f),
            "Mat_BlossomPink" => BuildFoliagePbr("meadow_grass", new Color(1.45f, 0.80f, 0.98f), new Color(0.95f, 0.48f, 0.65f)),
            "Mat_BlossomDeep" => BuildFoliagePbr("meadow_grass", new Color(1.28f, 0.52f, 0.74f), new Color(0.82f, 0.32f, 0.50f)),
            "Mat_BlossomCream" => BuildFoliagePbr("meadow_grass", new Color(1.62f, 1.24f, 1.34f), new Color(1.00f, 0.74f, 0.82f)),
            "Mat_MapleRed" => BuildFoliagePbr("meadow_grass", new Color(1.36f, 0.26f, 0.16f), new Color(0.92f, 0.22f, 0.12f)),
            "Mat_MapleOrange" => BuildFoliagePbr("meadow_grass", new Color(1.52f, 0.56f, 0.18f), new Color(1.00f, 0.42f, 0.14f)),
            "Mat_MapleGold" => BuildFoliagePbr("meadow_grass", new Color(1.68f, 0.96f, 0.24f), new Color(1.00f, 0.64f, 0.18f)),
            "Mat_BambooCulm" => BuildTexturedPbr("wood_timber", new Color(0.42f, 0.72f, 0.28f), roughness: 0.54f, normalScale: 0.65f),
            "Mat_BambooLeaf" => BuildFoliagePbr("meadow_grass", new Color(0.32f, 0.72f, 0.26f), new Color(0.28f, 0.62f, 0.20f)),
            "Mat_BambooTip" => BuildFoliagePbr("meadow_grass", new Color(0.52f, 0.88f, 0.32f), new Color(0.44f, 0.78f, 0.24f)),
            "Mat_CliffRock" => BuildTexturedPbr("stone_carved", new Color(0.52f, 0.56f, 0.57f), roughness: 0.94f, normalScale: 1.30f),
            "Mat_CliffMoss" => BuildFoliagePbr("meadow_grass", new Color(0.38f, 0.64f, 0.26f), new Color(0.22f, 0.44f, 0.16f)),
            "Mat_LotusLeaf" => BuildFoliagePbr("meadow_grass", new Color(0.30f, 0.68f, 0.34f), new Color(0.22f, 0.56f, 0.26f)),
            "Mat_LotusPetal" => BuildFoliagePbr("plaster_wall", new Color(1.02f, 0.68f, 0.78f), new Color(0.96f, 0.52f, 0.66f)),
            _ => null,
        };

        if (mat is not null)
        {
            SharedPbrCache[matName] = mat;
        }
        return mat;
    }

    /// <summary>
    /// Binds Blender exported mesh nodes onto our single shared Godot PBR texture/normal-map library.
    /// Keeps every .glb tiny while giving the entire village rich normal-mapped surface relief!
    /// </summary>
    public static void ApplySharedPbrMaterials(Node node)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var orig = mi.GetActiveMaterial(s);
                var name = orig?.ResourceName ?? "";
                if (string.IsNullOrEmpty(name) && mi.Name.ToString().StartsWith("Mesh_"))
                {
                    name = mi.Name.ToString()[5..];
                }
                var shared = ResolveSharedBlenderMaterial(name);
                if (shared is not null)
                {
                    mi.SetSurfaceOverrideMaterial(s, shared);
                }
            }
        }
        foreach (Node child in node.GetChildren())
        {
            ApplySharedPbrMaterials(child);
        }
    }

    public static StandardMaterial3D CreateSoftShadowMat(float opacity = 0.46f)
    {
        const int size = 64;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                var dx = (x - size * 0.5f) / (size * 0.5f);
                var dy = (y - size * 0.5f) / (size * 0.5f);
                var d = MathF.Sqrt(dx * dx + dy * dy);
                var a = Math.Clamp((1f - d) * opacity, 0f, opacity);
                img.SetPixel(x, y, new Color(0.14f, 0.17f, 0.22f, a));
            }
        }
        var tex = ImageTexture.CreateFromImage(img);
        return new StandardMaterial3D
        {
            AlbedoTexture = tex,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
    }
}
