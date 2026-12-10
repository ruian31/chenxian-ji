using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

internal static class WorldMapTerrain
{
    private static readonly Color Meadow = new("#536b52");
    private static readonly Color Highland = new("#a49e7a");
    private static readonly Color DeepWater = new("#183b49");
    private static readonly Color ShallowWater = new("#386b72");
    private static readonly Color Bank = new("#8bab8e");
    private static readonly Color Road = new("#a89872");
    private static readonly Color Deck = new("#b7ab87");
    private static readonly Color Forest = new("#355b4f");
    private static readonly Color Clearing = new("#6f8261");
    private static readonly Color Contour = new("#303c37");
    private static readonly Color Stone = new("#8b9185");

    public static Rect2 GetBounds(ZoneId zone) => zone == ZoneId.Wilds
        ? new Rect2(-CombatRules.WildsHalfExtentX, CombatRules.WildsMinZ,
            CombatRules.WildsHalfExtentX * 2f, CombatRules.WildsMaxZ - CombatRules.WildsMinZ)
        : new Rect2(-CombatRules.WorldHalfExtentX, CombatRules.WorldMinZ,
            CombatRules.WorldHalfExtentX * 2f, CombatRules.WorldMaxZ - CombatRules.WorldMinZ);

    public static Texture2D CreateTexture(ZoneId zone, Vector2 wildsAltar)
    {
        var bounds = GetBounds(zone);
        var size = (Vector2I)(bounds.Size * (360f / MathF.Max(bounds.Size.X, bounds.Size.Y)));
        var step = bounds.Size / new Vector2(size.X, size.Y);
        var pixels = new byte[size.X * size.Y * 3];
        for (int row = 0; row < size.Y; row++)
        for (int col = 0; col < size.X; col++)
        {
            var point = bounds.Position + new Vector2(col + 0.5f, row + 0.5f) * step;
            var color = zone == ZoneId.Wilds
                ? GetWildsColor(point, bounds, wildsAltar)
                : GetSanctuaryColor(point);
            var index = (row * size.X + col) * 3;
            pixels[index] = (byte)Math.Clamp(color.R * 255f, 0f, 255f);
            pixels[index + 1] = (byte)Math.Clamp(color.G * 255f, 0f, 255f);
            pixels[index + 2] = (byte)Math.Clamp(color.B * 255f, 0f, 255f);
        }

        using var image = Image.CreateFromData(size.X, size.Y, false, Image.Format.Rgb8, pixels);
        return ImageTexture.CreateFromImage(image);
    }

    private static Color GetSanctuaryColor(Vector2 point)
    {
        var (x, z) = (point.X, point.Y);
        if (WorldTerrain.IsOnBridge(x, z) || WorldTerrain.IsOnPier(x, z)) return Deck;

        var shore = WorldTerrain.SignedWaterDistance(x, z);
        if (shore < 0f)
        {
            var water = ShallowWater.Lerp(DeepWater, Mathf.SmoothStep(0f, 13f, -shore));
            return water.Lerp(Bank, 0.54f * Mathf.SmoothStep(-0.85f, 0f, shore));
        }

        var height = WorldBuilder.GetBasinTerrainHeight(x, z, shore);
        var neighborShore = WorldTerrain.SignedWaterDistance(x - 0.8f, z - 0.8f);
        var slope = height - WorldBuilder.GetBasinTerrainHeight(x - 0.8f, z - 0.8f, neighborShore);
        var grain = MathF.Sin(x * 0.62f + z * 0.31f) * MathF.Cos(z * 0.56f - x * 0.24f);
        var land = Meadow.Lerp(Highland, Mathf.SmoothStep(0f, 16f, height));
        land *= 1f + grain * 0.035f - Math.Clamp(slope * 0.24f, -0.16f, 0.23f);
        if (height > 2f)
        {
            var contourDistance = MathF.Abs(height - MathF.Round(height / 2f) * 2f);
            land = land.Lerp(Contour, 0.23f * (1f - Mathf.SmoothStep(0.02f, 0.2f, contourDistance)));
        }
        land = land.Lerp(Bank, 0.45f * (1f - Mathf.SmoothStep(0f, 1.35f, shore)));
        return land.Lerp(Road, 0.72f * (1f - Mathf.SmoothStep(-0.6f, 0.45f, WorldBuilder.DistanceToRoads(x, z))));
    }

    private static Color GetWildsColor(Vector2 point, Rect2 bounds, Vector2 altar)
    {
        var portal = new Vector2(CombatRules.WildsPortalZone.X, CombatRules.WildsPortalZone.Z);
        var edge = (point - bounds.GetCenter()) / (bounds.Size * 0.5f);
        var clearing = 1f - Mathf.SmoothStep(0.16f, 1.10f, edge.Length());
        var grain = MathF.Sin(point.X * 1.78f) * MathF.Cos(point.Y * 1.62f);
        var land = Forest.Lerp(Clearing, clearing * 0.62f + grain * 0.045f);
        var axis = portal - altar;
        var along = Math.Clamp((point - altar).Dot(axis) / axis.LengthSquared(), 0f, 1f);
        var trail = point.DistanceTo(altar + axis * along);
        land = land.Lerp(Road, 0.62f * (1f - Mathf.SmoothStep(1.35f, 1.8f, trail)));
        var stone = MathF.Max(1f - Mathf.SmoothStep(3.8f, 4.35f, point.DistanceTo(altar)),
            1f - Mathf.SmoothStep(2.45f, 2.8f, point.DistanceTo(portal)));
        return land.Lerp(Stone, stone * 0.85f);
    }
}
