using System.Numerics;

namespace ChenxianJi.Core;

public enum MortalWorkKind : byte
{
    None,
    PlantRice,
    WaterRice,
    HarvestRice,
    DrawWater,
    CastPond,
    ReelPond,
    CastRiver,
    ReelRiver,
    FishPond,
    FishRiver,
}

public static class MortalWork
{
    private const int RiceColumns = 4;
    private const int RiceRows = 3;
    public const int RiceClumpCount = RiceColumns * RiceRows;
    public const float WellYaw = 0.2f;
    public static readonly MortalSiteDef Farm = MortalRules.Sites.First(site => site.Id == "farm");
    public static readonly MortalSiteDef Well = MortalRules.Sites.First(site => site.Id == "well");
    public static readonly MortalSiteDef Pond = MortalRules.Sites.First(site => site.Id == "fishing");
    public static readonly MortalSiteDef River = MortalRules.Sites.First(site => site.Id == "river_fishing");
    public static readonly Vector2 PondFloat = new(13.6f, 53.5f);
    public static readonly Vector2 RiverFloat = new(-44.5f, 23.2f);

    public static MortalWorkKind GetKind(string siteId, string action) => (siteId, action) switch
    {
        ("farm", "plant") => MortalWorkKind.PlantRice,
        ("farm", "water") => MortalWorkKind.WaterRice,
        ("farm", "harvest") => MortalWorkKind.HarvestRice,
        ("well", "draw-water") => MortalWorkKind.DrawWater,
        ("fishing", "cast") => MortalWorkKind.CastPond,
        ("fishing", "reel") => MortalWorkKind.ReelPond,
        ("river_fishing", "cast") => MortalWorkKind.CastRiver,
        ("river_fishing", "reel") => MortalWorkKind.ReelRiver,
        _ => MortalWorkKind.None,
    };

    public static (string SiteId, string Action) GetAction(MortalWorkKind kind) => kind switch
    {
        MortalWorkKind.PlantRice => ("farm", "plant"),
        MortalWorkKind.WaterRice => ("farm", "water"),
        MortalWorkKind.HarvestRice => ("farm", "harvest"),
        MortalWorkKind.DrawWater => ("well", "draw-water"),
        MortalWorkKind.CastPond => ("fishing", "cast"),
        MortalWorkKind.ReelPond => ("fishing", "reel"),
        MortalWorkKind.CastRiver => ("river_fishing", "cast"),
        MortalWorkKind.ReelRiver => ("river_fishing", "reel"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static bool IsPerClump(MortalWorkKind kind) =>
        kind is MortalWorkKind.PlantRice or MortalWorkKind.HarvestRice;

    public static bool IsPondFishing(MortalWorkKind kind) =>
        kind is MortalWorkKind.CastPond or MortalWorkKind.ReelPond or MortalWorkKind.FishPond;

    public static bool IsRiverFishing(MortalWorkKind kind) =>
        kind is MortalWorkKind.CastRiver or MortalWorkKind.ReelRiver or MortalWorkKind.FishRiver;

    public static MortalSiteDef GetSite(MortalWorkKind kind) => kind switch
    {
        MortalWorkKind.DrawWater => Well,
        _ when IsPondFishing(kind) => Pond,
        _ when IsRiverFishing(kind) => River,
        _ => Farm,
    };

    // Traverse alternate rows in opposite directions so each pass ends near the next one.
    public static Vector2 RiceClumpPosition(int index)
    {
        int row = index / RiceColumns;
        int column = index % RiceColumns;
        if (row % 2 != 0) column = RiceColumns - 1 - column;
        return new Vector2(Farm.X + (column - 1.5f) * 1.58f, Farm.Z + (row - 1) * 1.44f);
    }

    public static (Vector2 Stand, Vector2 Face) GetWorkPosition(MortalWorkKind kind, int index)
    {
        if (IsPondFishing(kind)) return (new Vector2(11.0f, 53.5f), PondFloat);
        if (IsRiverFishing(kind)) return (new Vector2(River.X, 20.9f), RiverFloat);

        if (kind == MortalWorkKind.DrawWater)
        {
            var axle = new Vector2(MathF.Cos(WellYaw), -MathF.Sin(WellYaw));
            var center = new Vector2(Well.X, Well.Z);
            var crank = center + axle * 1.30f;
            var stand = center + axle * 1.80f + new Vector2(-axle.Y, axle.X) * 0.22f;
            return (stand, crank);
        }

        var crop = IsPerClump(kind) ? RiceClumpPosition(index) : new Vector2(Farm.X, Farm.Z + 1.44f);
        return (crop + new Vector2(0f, 0.62f), crop);
    }

    public static float PoseSeconds(MortalWorkKind kind) => kind switch
    {
        MortalWorkKind.PlantRice => 0.68f,
        MortalWorkKind.HarvestRice => 0.74f,
        MortalWorkKind.WaterRice => 1.55f,
        MortalWorkKind.DrawWater => 2.55f,
        MortalWorkKind.CastPond or MortalWorkKind.CastRiver => 1.02f,
        MortalWorkKind.ReelPond or MortalWorkKind.ReelRiver => 1.35f,
        _ => 0f,
    };

    public static string? GetRequirementError(MortalState state, MortalWorkKind kind, double nowSec)
    {
        var plot = state.GetPlotStage(nowSec);
        return kind switch
        {
            MortalWorkKind.PlantRice when plot != PlotStage.Empty || state.Seeds <= 0 =>
                "空田和稻种齐备后才可播种。",
            MortalWorkKind.WaterRice when plot != PlotStage.Dry => "只有播完种的稻田需要浇水。",
            MortalWorkKind.HarvestRice when plot != PlotStage.Ripe => "稻谷还未成熟，再等片刻。",
            MortalWorkKind.HarvestRice when state.Rice > 96 => "稻谷袋已满，先去集市卖掉一些。",
            MortalWorkKind.CastPond when state.BiteAtSec > 0 => "鱼线已经在水里了。",
            MortalWorkKind.CastRiver when state.RiverBiteAtSec > 0 => "江湾鱼线已经在深水里了，耐心留意浮漂动静。",
            MortalWorkKind.CastPond when state.Fish >= 99 => "鱼篓已满，先去集市卖掉一些。",
            MortalWorkKind.CastRiver when state.Fish >= 98 => "鱼篓快满了，先去渡口或集市卖掉一些鲜鱼。",
            MortalWorkKind.ReelPond when state.BiteAtSec <= 0 => "请先抛竿。",
            MortalWorkKind.ReelRiver when state.RiverBiteAtSec <= 0 => "请先在江湾钓栈抛竿。",
            MortalWorkKind.ReelPond when nowSec < state.BiteAtSec => "鱼还没咬钩，再耐着性子等一息。",
            MortalWorkKind.ReelRiver when nowSec < state.RiverBiteAtSec => "水下大鱼还在试饵，再稳住心神等片刻。",
            MortalWorkKind.ReelPond when state.Fish >= 99 => "鱼篓已满，先去集市卖掉一些。",
            MortalWorkKind.ReelRiver when state.Fish >= 99 => "鱼篓已满，先去渡口或集市卖掉一些。",
            _ => null,
        };
    }
}
