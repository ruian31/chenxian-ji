using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class RiceFieldVisuals(MultiMesh sprouts, MultiMesh mature)
{
    public void Apply(MortalStateView state)
    {
        sprouts.VisibleInstanceCount = state.Plot switch
        {
            PlotStage.Empty => state.FarmWorkProgress,
            PlotStage.Dry or PlotStage.Growing => MortalWork.RiceClumpCount,
            _ => 0,
        };
        mature.VisibleInstanceCount = state.Plot == PlotStage.Ripe
            ? MortalWork.RiceClumpCount - state.FarmWorkProgress
            : 0;
    }
}

public static partial class WorldBuilder
{
    private const float FarmPlotWidth = 8.0f;
    private const float FarmPlotDepth = 5.6f;
    private const float FarmSoilHeight = 0.09f;
    private const float VegetableRidgeHeight = 0.17f;
    private const float VegetableColumnSpacing = 0.90f;
    private const int VegetableColumns = 8;
    private enum FarmCrop { GreenRice, GoldenRice, Vegetables }

    private static readonly (float X, float Z, FarmCrop Crop)[] FarmPlots =
    [
        // West bank rows share the grid of the playable field at (6, 12).
        (6f, 4f, FarmCrop.GreenRice), (16f, 4f, FarmCrop.GoldenRice), (26f, 4f, FarmCrop.GreenRice),
        (16f, 12f, FarmCrop.GreenRice), (26f, 12f, FarmCrop.Vegetables),
        (6f, 20f, FarmCrop.GoldenRice), (26f, 20f, FarmCrop.GreenRice),
        (6f, 28f, FarmCrop.Vegetables), (26f, 28f, FarmCrop.GoldenRice),
        (6f, 36f, FarmCrop.GoldenRice), (16f, 36f, FarmCrop.GreenRice),
        (6f, 44f, FarmCrop.GreenRice),
        // A matching row across the creek.
        (56f, 4f, FarmCrop.GoldenRice), (56f, 12f, FarmCrop.GreenRice), (56f, 20f, FarmCrop.GoldenRice),
    ];

    private static bool IsNearFarmPlot(float x, float z)
    {
        bool NearPlot(float plotX, float plotZ) =>
            MathF.Abs(x - plotX) < FarmPlotWidth * 0.5f + 0.45f &&
            MathF.Abs(z - plotZ) < FarmPlotDepth * 0.5f + 0.45f;

        if (NearPlot(MortalWork.Farm.X, MortalWork.Farm.Z)) return true;
        foreach (var plot in FarmPlots)
            if (NearPlot(plot.X, plot.Z)) return true;
        return false;
    }

    private static RiceFieldVisuals BuildFarmPlots(Node3D parent)
    {
        var fields = new Node3D { Name = "FarmPlots" };
        parent.AddChild(fields);

        var bund = BuildFarmBundMesh();
        var bundMat = ArtKit.CreateEarthPathMat(Vector2.One);
        bundMat.AlbedoColor = new Color(0.86f, 0.75f, 0.58f);
        var tilledSoil = ArtKit.CreateSoilFurrowMat(new Vector2(1.5f, 1.2f));
        var bedMaterials = new Dictionary<FarmCrop, Material>
        {
            [FarmCrop.GreenRice] = MakeMat(new Color(0.24f, 0.29f, 0.15f), 0.82f),
            [FarmCrop.GoldenRice] = MakeMat(new Color(0.42f, 0.33f, 0.14f), 0.90f),
            [FarmCrop.Vegetables] = MakeMat(new Color(0.26f, 0.18f, 0.12f), 0.96f),
        };
        var waterSheen = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.40f, 0.31f, 0.26f),
            Roughness = 0.30f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };

        var greenRice = BuildArchedSheafMesh(0.26f, 0.57f, droop: 0.16f);
        var goldenRice = BuildArchedSheafMesh(0.30f, 0.77f, droop: 0.23f);
        var greenRiceMat = ArtKit.CreateFoliageMat(new Color(0.18f, 0.40f, 0.10f), new Color(0.46f, 0.66f, 0.18f), windStrength: 0.05f);
        var goldenRiceMat = ArtKit.CreateFoliageMat(new Color(0.65f, 0.42f, 0.10f), new Color(0.92f, 0.73f, 0.24f), windStrength: 0.07f);
        var vegetables = new SphereMesh { Radius = 0.21f, Height = 0.30f, RadialSegments = 8, Rings = 5 };
        var vegetableMat = MakeMat(new Color(0.22f, 0.44f, 0.16f), 0.82f);
        var transforms = new Dictionary<FarmCrop, List<Transform3D>>
        {
            [FarmCrop.GreenRice] = [],
            [FarmCrop.GoldenRice] = [],
            [FarmCrop.Vegetables] = [],
        };
        var random = new Random(2026);

        foreach (var (x, z, crop) in FarmPlots)
        {
            var bed = AddFarmBed(fields, new Vector3(x, Gy(x, z), z), bund, bundMat, bedMaterials[crop]);
            if (crop == FarmCrop.GreenRice)
                AddWaterPlane(bed, new Vector3(0, FarmSoilHeight + 0.015f, 0),
                    new Vector2(FarmPlotWidth - 0.84f, FarmPlotDepth - 0.84f), waterSheen);

            if (crop == FarmCrop.Vegetables)
            {
                for (int column = 0; column < VegetableColumns; column++)
                {
                    var ridgeX = (column - (VegetableColumns - 1) * 0.5f) * VegetableColumnSpacing;
                    AddBox(bed, new Vector3(ridgeX, VegetableRidgeHeight - 0.045f, 0),
                        new Vector3(0.45f, 0.09f, FarmPlotDepth - 1.05f), tilledSoil);
                }
                AddPlantRows(transforms[crop], bed.Position + Vector3.Up * (VegetableRidgeHeight + 0.10f),
                    VegetableColumns, 6, VegetableColumnSpacing, 0.69f, random);
            }
            else
            {
                AddPlantRows(transforms[crop], bed.Position + Vector3.Up * FarmSoilHeight, 12, 9, 0.60f, 0.48f, random);
            }
        }

        AddCropMultiMesh(fields, "GoldenRiceMultiMesh", goldenRice, goldenRiceMat, transforms[FarmCrop.GoldenRice]);
        AddCropMultiMesh(fields, "EmeraldPaddyMultiMesh", greenRice, greenRiceMat, transforms[FarmCrop.GreenRice]);
        AddCropMultiMesh(fields, "VegetableMultiMesh", vegetables, vegetableMat, transforms[FarmCrop.Vegetables]);

        var farm = MortalWork.Farm;
        var playable = AddFarmBed(fields, new Vector3(farm.X, Gy(farm.X, farm.Z), farm.Z), bund, bundMat, tilledSoil);
        playable.Name = "PlayableRiceField";

        var cropTransforms = new List<Transform3D>(MortalWork.RiceClumpCount);
        for (int index = 0; index < MortalWork.RiceClumpCount; index++)
        {
            var crop = MortalWork.RiceClumpPosition(index);
            var offset = new Vector3(crop.X - farm.X, FarmSoilHeight, crop.Y - farm.Z);
            var basis = new Basis(Vector3.Up, random.NextSingle() * MathF.Tau);
            cropTransforms.Add(new Transform3D(basis, offset));
        }

        var sprouts = AddCropMultiMesh(playable, "Seedlings", BuildArchedSheafMesh(0.22f, 0.38f, droop: 0.08f),
            greenRiceMat, cropTransforms)!;
        // VisibleInstanceCount displays a prefix. Reverse the ripe crop so the first stroke removes the first clump.
        cropTransforms.Reverse();
        var mature = AddCropMultiMesh(playable, "RipeRice", goldenRice, goldenRiceMat, cropTransforms)!;
        sprouts.VisibleInstanceCount = 0;
        mature.VisibleInstanceCount = 0;
        return new RiceFieldVisuals(sprouts, mature);
    }

    private static Node3D AddFarmBed(Node3D parent, Vector3 position, Mesh bund, Material bundMat, Material soilMat)
    {
        var bed = new Node3D { Position = position };
        parent.AddChild(bed);
        bed.AddChild(new MeshInstance3D { Mesh = bund, MaterialOverride = bundMat });
        AddBox(bed, new Vector3(0, FarmSoilHeight - 0.06f, 0),
            new Vector3(FarmPlotWidth - 0.77f, 0.12f, FarmPlotDepth - 0.77f), soilMat);
        return bed;
    }

    private static void AddPlantRows(
        List<Transform3D> plants, Vector3 origin, int columns, int rows, float stepX, float stepZ, Random random)
    {
        for (int column = 0; column < columns; column++)
        for (int row = 0; row < rows; row++)
        {
            float x = (column - (columns - 1) * 0.5f) * stepX;
            float z = (row - (rows - 1) * 0.5f) * stepZ;
            float scale = 0.90f + 0.17f * random.NextSingle();
            var basis = new Basis(Vector3.Up, random.NextSingle() * MathF.Tau).Scaled(Vector3.One * scale);
            plants.Add(new Transform3D(basis, origin + new Vector3(x, 0, z)));
        }
    }

    private static ArrayMesh BuildFarmBundMesh()
    {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(uint.MaxValue);
        Vector2[] corners = [new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)];
        (float Inset, float Height)[] profile = [(0f, -0.38f), (0.115f, 0.18f), (0.32f, 0.18f), (0.42f, 0.06f)];

        Vector3 GetVertex(int corner, int layer) => new(
            corners[corner].X * (FarmPlotWidth * 0.5f - profile[layer].Inset),
            profile[layer].Height,
            corners[corner].Y * (FarmPlotDepth * 0.5f - profile[layer].Inset));

        void AddVertex(Vector3 vertex)
        {
            surface.SetUV(new Vector2(vertex.X, vertex.Z) * 0.65f);
            surface.AddVertex(vertex);
        }

        // The four corners are joined along one ring, with no overlapping coplanar faces.
        for (int layer = 0; layer < profile.Length - 1; layer++)
        for (int corner = 0; corner < corners.Length; corner++)
        {
            int next = (corner + 1) % corners.Length;
            var outerA = GetVertex(corner, layer);
            var outerB = GetVertex(next, layer);
            var innerA = GetVertex(corner, layer + 1);
            var innerB = GetVertex(next, layer + 1);
            AddVertex(outerA);
            AddVertex(outerB);
            AddVertex(innerB);
            AddVertex(outerA);
            AddVertex(innerB);
            AddVertex(innerA);
        }
        surface.GenerateNormals();
        surface.GenerateTangents();
        return surface.Commit();
    }
}
