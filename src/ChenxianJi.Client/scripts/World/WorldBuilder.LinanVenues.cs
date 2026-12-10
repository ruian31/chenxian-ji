using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public static partial class WorldBuilder
{
    private static (float X, float Z, float HalfW)[][] GetLinanVenuePaths() =>
    [
        [(46.8f, 43.9f, 1.35f), (51f, 37f, 1.1f), (59f, 31f, 1.0f), (68.8f, 29.1f, 1.15f), (75f, 29.1f, 0.8f)],
        [(-42f, WorldTerrain.MountainTrailZ(16f), 1.0f), (-42.5f, 60f, 0.9f), (-45f, 62f, 1.05f)],
    ];

    private static void BuildLinanVenues(Node3D parent, SystemFont font)
    {
        var district = new Node3D { Name = "LinanVenues" };
        parent.AddChild(district);

        var timber = MakeMat(new Color("#6e4e34"), 0.9f);
        var thatch = MakeMat(new Color("#af883f"), 0.94f);
        var paleWood = MakeMat(new Color("#bc9562"), 0.88f);
        var clay = MakeMat(new Color("#694a3d"), 0.68f);
        var iron = MakeMat(new Color("#333e3f"), 0.66f);
        var noodle = LinanVenues.NoodleStand;
        var noodleStall = PlaceBlenderPropWithTitle(district, "tea_shelter",
            VenueGround(noodle.CenterX, noodle.CenterZ), MathF.PI * 0.5f, LinanVenues.NoodleStall.Site.Name,
            new Vector3(0f, 2.23f, 2.34f), -24f, 5.5f, font);
        AddCylinder(noodleStall, new Vector3(-0.65f, 1.08f, 0.65f), 0.33f, 0.42f, iron);
        AddCylinder(noodleStall, new Vector3(-0.65f, 1.32f, 0.65f), 0.36f, 0.07f, clay);
        for (int i = 0; i < 3; i++)
            AddCylinder(noodleStall, new Vector3(0.10f + i * 0.24f, 0.96f, 0.76f), 0.105f, 0.095f, clay);
        AddPointLight(noodleStall, new Vector3(0f, 1.77f, 0.92f), new Color("#ffc984"), 0.85f, 3.8f);

        AddVenueBoard(district, 29.3f, 14.6f, LinanVenues.Garden.Site.Name, timber, font);
        AddVenueBoard(district, 36.35f, 18.7f, LinanVenues.Watermill.Site.Name, timber, font);

        var pasture = new Node3D { Name = "EastCreekPasture" };
        district.AddChild(pasture);
        BuildLinanPasture(pasture, timber, thatch, paleWood, font);

        var woodlot = new Node3D { Name = "PineRidgeWoodlot" };
        district.AddChild(woodlot);
        BuildLinanWoodlot(woodlot, timber, thatch, paleWood, font);
    }

    private static void BuildLinanPasture(Node3D parent, Material timber, Material thatch, Material paleWood, SystemFont font)
    {
        var pens = LinanVenues.PasturePens;
        var west = pens.CenterX - pens.HalfX;
        var east = pens.CenterX + pens.HalfX;
        var north = pens.CenterZ - pens.HalfZ;
        var south = pens.CenterZ + pens.HalfZ;
        var penWidth = pens.HalfX * 2f / 3f;
        var entrance = LinanVenues.Pasture.Site;
        AddVenueBoard(parent, entrance.X + 1.2f, entrance.Z + 0.95f, entrance.Name, timber, font);
        AddFenceRun(new Vector2(west, north), new Vector2(east, north), 9);
        AddFenceRun(new Vector2(west, south), new Vector2(east, south), 9);

        for (int i = 0; i <= 3; i++)
        {
            var x = west + i * penWidth;
            AddFenceRun(new Vector2(x, north), new Vector2(x, south), 3);
        }

        var shelters = new[]
        {
            (Species: PastureAnimal.Kind.Chicken, Sign: "鸡舍", Height: 1.35f),
            (Species: PastureAnimal.Kind.Ox, Sign: "牛棚", Height: 2.12f),
            (Species: PastureAnimal.Kind.Pig, Sign: "猪圈", Height: 1.58f),
        };
        for (int i = 0; i < shelters.Length; i++)
        {
            var shelter = shelters[i];
            var x = west + (i + 0.5f) * penWidth;
            var shelterRoot = BuildVenueShelter(parent, x, north + 1.45f, new Vector2(3.5f, 2.25f),
                shelter.Height, timber, thatch);
            MountPlaque(shelterRoot, new Vector3(0f, shelter.Height + 0.06f, 1.40f),
                shelter.Sign, 0.65f, 0.30f, font);
            if (shelter.Species == PastureAnimal.Kind.Chicken)
            {
                foreach (var dx in new[] { -0.75f, 0f, 0.75f })
                {
                    AddBox(shelterRoot, new Vector3(dx, 0.20f, -0.43f), new Vector3(0.63f, 0.4f, 0.57f), timber);
                    AddBox(shelterRoot, new Vector3(dx, 0.42f, -0.43f), new Vector3(0.54f, 0.07f, 0.48f), thatch);
                }
            }
            var trough = VenueGround(x + 1.0f, pens.CenterZ - 1.55f);
            AddBox(parent, trough + new Vector3(0, 0.17f, 0), new Vector3(0.90f, 0.38f, 0.48f), timber);
            AddBox(parent, trough + new Vector3(0, 0.36f, 0), new Vector3(0.76f, 0.04f, 0.31f), paleWood);

            PlacePastureAnimals(parent, shelter.Species, new Vector2(x, pens.CenterZ));
        }

        void AddFenceRun(Vector2 start, Vector2 end, int bays)
        {
            for (int i = 0; i <= bays; i++)
            {
                var post = start.Lerp(end, (float)i / bays);
                // The front and rear runs already supply posts where each divider meets them.
                if (start.X == end.X && (i == 0 || i == bays)) continue;
                AddBox(parent, VenueGround(post.X, post.Y) + Vector3.Up * 0.49f,
                    new Vector3(0.15f, 1.02f, 0.15f), timber);
            }

            var a = VenueGround(start.X, start.Y);
            var b = VenueGround(end.X, end.Y);
            foreach (var height in new[] { 0.34f, 0.72f })
            {
                var rail = new MeshInstance3D
                {
                    Position = a.Lerp(b, 0.5f) + Vector3.Up * height,
                    Quaternion = new Quaternion(Vector3.Right, (b - a).Normalized()),
                    Mesh = new BoxMesh { Size = new Vector3(a.DistanceTo(b), 0.105f, 0.11f) },
                    MaterialOverride = paleWood,
                };
                parent.AddChild(rail);
            }
        }
    }

    private static void PlacePastureAnimals(Node3D parent, PastureAnimal.Kind species, Vector2 pen)
    {
        // Separate loops keep animals clear of the posts, trough and neighboring animals.
        (Vector2 Offset, Vector2 Radius, float Angle, float Activity, float Scale, Color Coat)[] tracks = species switch
        {
            PastureAnimal.Kind.Chicken =>
            [
                (new(-1.50f, 0.82f), new(0.56f, 0.92f), 0.45f, 0.45f, 0.83f, new Color(1.00f, 1.00f, 1.00f)),
                (new(0.02f, 1.72f), new(0.48f, 0.87f), 2.35f, 1.65f, 0.72f, new Color(1.08f, 1.04f, 0.96f)),
                (new(1.51f, 0.82f), new(0.49f, 0.92f), 4.75f, 3.60f, 0.78f, new Color(0.92f, 0.84f, 0.78f)),
            ],
            PastureAnimal.Kind.Ox =>
            [
                (new(-1.12f, 1.26f), new(0.21f, 0.65f), 0.60f, 0.25f, 0.87f, new Color(1.00f, 1.00f, 1.00f)),
                (new(1.16f, 1.28f), new(0.21f, 0.65f), 3.65f, 4.95f, 0.82f, new Color(0.84f, 0.78f, 0.73f)),
            ],
            _ =>
            [
                (new(-1.16f, 1.01f), new(0.42f, 1.11f), 2.76f, 0.80f, 0.90f, new Color(1.00f, 1.00f, 1.00f)),
                (new(1.14f, 0.96f), new(0.37f, 0.92f), 5.42f, 3.94f, 0.76f, new Color(0.92f, 0.86f, 0.82f)),
            ],
        };

        var asset = $"animals/{species.ToString().ToLowerInvariant()}";
        for (int i = 0; i < tracks.Length; i++)
        {
            var track = tracks[i];
            var model = InstantiateBlenderModel(asset);
            if (model is null) continue;
            model.Name = "Model";
            var animal = new PastureAnimal
            {
                Name = $"{species}{i + 1}",
                Species = species,
                Scale = Vector3.One * track.Scale,
                TrackCenter = pen + track.Offset,
                TrackRadius = track.Radius,
                StartAngle = track.Angle,
                ActivityOffset = track.Activity,
                CoatTint = track.Coat,
            };
            animal.AddChild(model);
            AddShadowDisc(animal, species == PastureAnimal.Kind.Ox ? 2.0f : 1.0f, 0.31f);
            parent.AddChild(animal);
        }
    }

    private static void BuildLinanWoodlot(Node3D parent, Material timber, Material thatch, Material paleWood, SystemFont font)
    {
        var shed = LinanVenues.WoodShelter;
        BuildVenueShelter(parent, shed.CenterX, shed.CenterZ, new Vector2(shed.HalfX * 2f, shed.HalfZ * 2f),
            1.85f, timber, thatch);
        var entrance = LinanVenues.Woodlot.Site;
        AddVenueBoard(parent, entrance.X + 2.55f, entrance.Z + 0.85f, entrance.Name, timber, font);

        var logStack = new Node3D { Position = VenueGround(shed.CenterX, shed.CenterZ) };
        parent.AddChild(logStack);
        for (int row = 0; row < 3; row++)
        for (int i = 0; i < 5 - row; i++)
        {
            var log = new Node3D
            {
                Position = new Vector3((i - (4 - row) * 0.5f) * 0.29f, 0.21f + row * 0.245f, 0.04f),
                RotationDegrees = new Vector3(90f, 0f, 0f),
            };
            logStack.AddChild(log);
            AddCylinder(log, Vector3.Zero, 0.148f, 1.94f, timber, segments: 10);
            foreach (var end in new[] { -0.98f, 0.98f })
                AddCylinder(log, new Vector3(0f, end, 0f), 0.123f, 0.018f, paleWood, segments: 10);
        }

        foreach (var (x, z, radius) in new[] { (-47.2f, 64.0f, 0.40f), (-43.1f, 65.6f, 0.27f), (-48.4f, 61.0f, 0.34f) })
        {
            var ground = VenueGround(x, z);
            AddCylinder(parent, ground + Vector3.Up * 0.21f, radius, 0.51f, timber, segments: 10);
            AddCylinder(parent, ground + Vector3.Up * 0.47f, radius * 0.9f, 0.022f, paleWood, segments: 10);
        }
        PlaceBlenderAsset(parent, "scholar_pine", VenueGround(-49.6f, 63.5f), 0.8f, Vector3.One * 0.95f);
        PlaceBlenderAsset(parent, "scholar_pine", VenueGround(-42.1f, 68.5f), -0.5f, Vector3.One * 0.85f);
    }

    private static Node3D BuildVenueShelter(Node3D parent, float x, float z, Vector2 size, float height,
        Material timber, Material thatch)
    {
        var root = new Node3D { Position = VenueGround(x, z) };
        parent.AddChild(root);
        foreach (int side in new[] { -1, 1 })
        {
            foreach (int end in new[] { -1, 1 })
            {
                var dx = size.X * 0.44f * side;
                var dz = size.Y * 0.44f * end;
                var groundOffset = VenueGround(x + dx, z + dz).Y - root.Position.Y - 0.09f;
                AddBox(root, new Vector3(dx, (height + groundOffset) * 0.5f, dz),
                    new Vector3(0.15f, height - groundOffset, 0.15f), timber);
            }

            var roof = new MeshInstance3D
            {
                Position = new Vector3(0, height + 0.27f, side * size.Y * 0.26f),
                RotationDegrees = new Vector3(side * 23f, 0f, 0f),
                Mesh = new BoxMesh { Size = new Vector3(size.X + 0.42f, 0.19f, size.Y * 0.66f) },
                MaterialOverride = thatch,
            };
            root.AddChild(roof);
        }
        AddBox(root, new Vector3(0f, height - 0.095f, 0f), new Vector3(size.X, 0.16f, 0.17f), timber);
        var ridge = new Node3D { Position = new Vector3(0, height + 0.56f, 0), RotationDegrees = new Vector3(0, 0, 90f) };
        root.AddChild(ridge);
        AddCylinder(ridge, Vector3.Zero, 0.10f, size.X + 0.50f, thatch, segments: 8);
        return root;
    }

    private static void AddVenueBoard(Node3D parent, float x, float z, string title, Material timber, SystemFont font)
    {
        var ground = VenueGround(x, z);
        AddBox(parent, ground + Vector3.Up * 0.55f, new Vector3(0.11f, 1.15f, 0.11f), timber);
        AddBox(parent, ground + Vector3.Up * 1.12f, new Vector3(title.Length * 0.22f + 0.25f, 0.35f, 0.09f), timber);
        AddSign(parent, ground + new Vector3(0f, 1.13f, 0.061f), title, new Color("#ffdfa1"), font, fontSize: 23);
    }

    private static Vector3 VenueGround(float x, float z) => new(x, Gy(x, z), z);
}
