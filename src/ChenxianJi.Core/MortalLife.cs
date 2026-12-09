namespace ChenxianJi.Core;

public enum PlotStage : byte
{
    Empty = 0,
    Dry = 1,
    Growing = 2,
    Ripe = 3,
}

public readonly record struct MortalSiteDef(
    string Id,
    string Name,
    string Subtitle,
    float X,
    float Z,
    float Radius);

public readonly record struct MortalTaskDef(
    string Id,
    string Name,
    string Description);

public readonly record struct ResidentDef(
    string Id,
    string Name,
    string Role,
    float X,
    float Z,
    uint RobeHex,
    string[] Lines);

public sealed class MortalState
{
    public int Coins { get; set; } = 12;
    public int Seeds { get; set; } = 2;
    public int Rice { get; set; }
    public int Fish { get; set; }
    public bool Planted { get; set; }
    public double RipeAtSec { get; set; }
    public double BiteAtSec { get; set; }
    public bool WorkshopPrepared { get; set; }
    public bool HasParcel { get; set; }
    public List<string> CompletedTasks { get; set; } = [];
    public Dictionary<string, int> WorkCounts { get; set; } = [];
    public string SpiritRoot { get; set; } = "";
    public string MortalTalent { get; set; } = "";
    public int ChatCursor { get; set; }

    public PlotStage GetPlotStage(double nowSec)
    {
        if (!Planted) return PlotStage.Empty;
        if (RipeAtSec <= 0) return PlotStage.Dry;
        return nowSec < RipeAtSec ? PlotStage.Growing : PlotStage.Ripe;
    }

    public MortalStateView ToView(double nowSec, string lastMessage = "")
    {
        var stage = GetPlotStage(nowSec);
        var ripeRem = stage == PlotStage.Growing ? Math.Max(0, (int)Math.Ceiling(RipeAtSec - nowSec)) : 0;
        var lineInWater = BiteAtSec > 0;
        var biteRem = lineInWater ? Math.Max(0, (int)Math.Ceiling(BiteAtSec - nowSec)) : 0;
        return new MortalStateView
        {
            Coins = Coins,
            Seeds = Seeds,
            Rice = Rice,
            Fish = Fish,
            Plot = stage,
            RipeRemainingSec = ripeRem,
            LineInWater = lineInWater,
            BiteRemainingSec = biteRem,
            WorkshopPrepared = WorkshopPrepared,
            HasParcel = HasParcel,
            CompletedTasks = [.. CompletedTasks],
            ReadyForMirror = CompletedTasks.Count >= MortalRules.RequiredTasksForMirror,
            SpiritRoot = SpiritRoot,
            MortalTalent = MortalTalent,
            Message = lastMessage,
        };
    }
}

public sealed class MortalStateView
{
    public int Coins { get; set; }
    public int Seeds { get; set; }
    public int Rice { get; set; }
    public int Fish { get; set; }
    public PlotStage Plot { get; set; }
    public int RipeRemainingSec { get; set; }
    public bool LineInWater { get; set; }
    public int BiteRemainingSec { get; set; }
    public bool WorkshopPrepared { get; set; }
    public bool HasParcel { get; set; }
    public List<string> CompletedTasks { get; set; } = [];
    public bool ReadyForMirror { get; set; }
    public string SpiritRoot { get; set; } = "";
    public string MortalTalent { get; set; } = "";
    public string Message { get; set; } = "";

    public bool HasInsight => !string.IsNullOrEmpty(SpiritRoot);
}

public static class MortalRules
{
    public const double RiceGrowSeconds = 10.0;
    public const double FishBiteSeconds = 4.5;
    public const int RequiredTasksForMirror = 2;

    public static readonly IReadOnlyList<MortalTaskDef> Tasks =
    [
        new("farm", "收一季稻", "在南畦稻田播种、浇水并收割。"),
        new("market", "做成一笔买卖", "在凡居集市卖出稻谷或鲜鱼。"),
        new("workshop", "交一份木工件", "在木作工棚备料，再交付木件。"),
        new("fishing", "钓起一尾鱼", "在荷塘抛竿，等鱼咬钩后收线。"),
        new("errands", "跑一趟送货单", "在驿牌领取包裹，送到木作工棚。"),
    ];

    public static readonly IReadOnlyList<MortalSiteDef> Sites =
    [
        new("farm", "南畦稻田", "播种 · 浇水 · 收割", -10.5f, 10.5f, 4.4f),
        new("fishing", "凡居荷塘", "抛竿垂钓 · 观锦鲤", -7.2f, 18.0f, 3.8f),
        new("errands", "山门驿牌", "领取送货包裹", -3.4f, 6.2f, 2.5f),
        new("market", "凡居集市", "卖稻卖鱼 · 买稻种", 10.2f, 8.8f, 3.4f),
        new("workshop", "木作工棚", "备料交货 · 收包裹", 10.6f, 14.8f, 3.4f),
        new("tea", "山风茶棚", "品茗歇脚 · 回满气血", 11.4f, 20.0f, 3.2f),
        new("mirror", "照灵镜", "查验灵根与天赋", 0.0f, 17.2f, 3.0f),
    ];

    public static readonly IReadOnlyList<ResidentDef> Residents =
    [
        new(
            "resident_merchant", "钱掌柜", "粮栈集市掌柜", 7.8f, 8.4f, 0x93604Cu,
            [
                "这筐是新筛的米，晒过一遍才有这股香。",
                "上午来的人都买小半袋，够家里吃三天。",
                "我这里常留一把碎米，收摊时拿去荷塘喂锦鲤。",
            ]),
        new(
            "resident_tea", "柳婶", "山风茶棚东家", 9.2f, 19.6f, 0x656C81u,
            [
                "刚收工的都爱来坐一会儿，吹吹山风喝碗热茶。",
                "顺着青石桥往北望，能数到山门前的灯。我总数着数着就忘了喝茶。",
                "靠栏那把矮凳我擦过了，累了就来歇脚。",
            ]),
        new(
            "resident_gardener", "老周", "南畦守田人", -5.8f, 11.4f, 0x657952u,
            [
                "田埂上湿，脚下慢一点。稻苗浇完水很快就能抽穗。",
                "太阳一高，锦鲤就钻进荷叶底下了，但抛竿耐心等几息总会咬钩。",
                "咱们山门凡居安稳得很，哪怕将来引气进了仙门，也常回来走走。",
            ]),
    ];

    private static readonly string[] Roots = ["水灵根", "火灵根", "雷灵根"];
    private static readonly Dictionary<string, string> Talents = new()
    {
        ["farm"] = "辨土识苗",
        ["market"] = "识货善算",
        ["workshop"] = "手稳心细",
        ["fishing"] = "耐心观水",
        ["errands"] = "识途善记",
    };

    public static MortalSiteDef? FindNearestSite(float x, float z)
    {
        MortalSiteDef? best = null;
        var bestDistSq = float.MaxValue;
        foreach (var site in Sites)
        {
            var dx = x - site.X;
            var dz = z - site.Z;
            var d2 = dx * dx + dz * dz;
            if (d2 <= site.Radius * site.Radius && d2 < bestDistSq)
            {
                bestDistSq = d2;
                best = site;
            }
        }
        return best;
    }

    public static ResidentDef? FindNearestResident(float x, float z, float radius = 2.6f)
    {
        ResidentDef? best = null;
        var bestDistSq = float.MaxValue;
        foreach (var res in Residents)
        {
            var dx = x - res.X;
            var dz = z - res.Z;
            var d2 = dx * dx + dz * dz;
            if (d2 <= radius * radius && d2 < bestDistSq)
            {
                bestDistSq = d2;
                best = res;
            }
        }
        return best;
    }

    public static (bool Ok, string Message, bool RestoredHp) Act(
        MortalState state,
        string siteId,
        string action,
        double nowSec,
        Random rng)
    {
        void Complete(string taskId)
        {
            if (!state.CompletedTasks.Contains(taskId))
                state.CompletedTasks.Add(taskId);
            state.WorkCounts[taskId] = state.WorkCounts.GetValueOrDefault(taskId) + 1;
        }

        // Resident chat
        foreach (var res in Residents)
        {
            if (res.Id == siteId)
            {
                var line = res.Lines[state.ChatCursor % res.Lines.Length];
                state.ChatCursor++;
                return (true, $"{res.Name}：「{line}」", false);
            }
        }

        var plot = state.GetPlotStage(nowSec);
        switch ((siteId, action))
        {
            case ("farm", "plant"):
                if (plot != PlotStage.Empty || state.Seeds <= 0)
                    return (false, "空田和稻种齐备后才可播种。", false);
                state.Seeds--;
                state.Planted = true;
                state.RipeAtSec = 0;
                return (true, "已播下稻种，请接着浇水。", false);

            case ("farm", "water"):
                if (plot != PlotStage.Dry)
                    return (false, "只有刚播种的稻田需要浇水。", false);
                state.RipeAtSec = nowSec + RiceGrowSeconds;
                return (true, $"浇水完成！约 {(int)RiceGrowSeconds} 秒后稻穗成熟，可先去荷塘或集市逛逛。", false);

            case ("farm", "harvest"):
                if (plot != PlotStage.Ripe)
                    return (false, "稻谷还未成熟，再等片刻。", false);
                if (state.Rice > 96)
                    return (false, "稻谷袋已满，先去集市卖掉一些。", false);
                state.Rice += 3;
                state.Seeds = Math.Min(99, state.Seeds + 1);
                state.Planted = false;
                state.RipeAtSec = 0;
                var firstHarvest = !state.CompletedTasks.Contains("farm");
                if (firstHarvest) state.Coins += 6;
                Complete("farm");
                return (true, firstHarvest ? "收成入袋：稻谷 ×3、留种 ×1，首收赏 6 铜钱！" : "收成入袋：稻谷 ×3、留种 ×1。", false);

            case ("market", "buy"):
                if (state.Coins < 4 || state.Seeds >= 99)
                    return (false, "铜钱不足（需 4 铜钱）或稻种已满。", false);
                state.Coins -= 4;
                state.Seeds++;
                return (true, "购入稻种 ×1，花费 4 铜钱。", false);

            case ("market", "sell"):
                if (state.Rice <= 0)
                    return (false, "手上没有可卖的稻谷。", false);
                state.Rice--;
                state.Coins += 7;
                Complete("market");
                return (true, "卖出稻谷 ×1，收到 7 铜钱。", false);

            case ("market", "sell-fish"):
                if (state.Fish <= 0)
                    return (false, "手上没有可卖的鲜鱼。", false);
                state.Fish--;
                state.Coins += 8;
                Complete("market");
                return (true, "卖出鲜鱼 ×1，收到 8 铜钱。", false);

            case ("workshop", "prepare"):
                if (state.WorkshopPrepared)
                    return (false, "这批木料已备好，可直接交货。", false);
                state.WorkshopPrepared = true;
                return (true, "已按工单备好一批木件，点击交货即可领工钱。", false);

            case ("workshop", "deliver"):
                if (!state.WorkshopPrepared)
                    return (false, "请先照工单备料。", false);
                state.WorkshopPrepared = false;
                state.Coins += 10;
                Complete("workshop");
                return (true, "木件交付完成，领得工钱 10 铜钱。", false);

            case ("workshop", "deliver-parcel"):
                if (!state.HasParcel)
                    return (false, "请先到山门驿牌领取送货包裹。", false);
                state.HasParcel = false;
                state.Coins += 9;
                Complete("errands");
                return (true, "驿牌包裹送达工棚，领得跑腿钱 9 铜钱！", false);

            case ("errands", "take-parcel"):
                if (state.HasParcel)
                    return (false, "包裹已经在你手中，快送去东南面的木作工棚吧。", false);
                state.HasParcel = true;
                return (true, "已领取木作包裹，请送到东南面的「木作工棚」。", false);

            case ("fishing", "cast"):
                if (state.BiteAtSec > 0)
                    return (false, "鱼线已经在水里了。", false);
                if (state.Fish >= 99)
                    return (false, "鱼篓已满，先去集市卖掉一些。", false);
                state.BiteAtSec = nowSec + FishBiteSeconds;
                return (true, "已抛竿入塘，留意浮漂动静……", false);

            case ("fishing", "reel"):
                if (state.BiteAtSec <= 0)
                    return (false, "请先抛竿。", false);
                if (nowSec < state.BiteAtSec)
                    return (false, "鱼还没咬钩，再耐着性子等一息。", false);
                state.BiteAtSec = 0;
                state.Fish++;
                Complete("fishing");
                return (true, "收线得鲜鱼 ×1！可带去凡居集市出售。", false);

            case ("mirror", "read-root"):
                if (!string.IsNullOrEmpty(state.SpiritRoot))
                    return (true, $"照灵镜映出你的资质：{state.SpiritRoot} · {state.MortalTalent}。过北桥去问心石碑即可引气入体。", false);
                if (state.CompletedTasks.Count < RequiredTasksForMirror)
                    return (false, $"先完成任意 {RequiredTasksForMirror} 项凡居生计任务（当前 {state.CompletedTasks.Count}/{RequiredTasksForMirror}），再来照灵。", false);
                var bestTask = state.CompletedTasks
                    .OrderByDescending(id => state.WorkCounts.GetValueOrDefault(id))
                    .First();
                state.SpiritRoot = Roots[rng.Next(Roots.Length)];
                state.MortalTalent = Talents.GetValueOrDefault(bestTask, "心静如水");
                return (true, $"✦ 照灵镜微光流转：测得「{state.SpiritRoot}」与凡俗天赋「{state.MortalTalent}」！现在可过北桥在照灵石碑引气成仙，也可继续留居凡坊。", false);

            case ("tea", "drink-tea"):
                return (true, "柳婶替你斟了一碗山泉热茶，浑身舒坦，气血已回满。", true);

            default:
                return (false, "此处无法进行这项事务。", false);
        }
    }
}
