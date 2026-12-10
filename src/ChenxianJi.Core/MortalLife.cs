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
    public int Vegetables { get; set; }
    public int Eggs { get; set; }
    public int Firewood { get; set; }
    public int DyedCloth { get; set; }
    public double? VegetablesReadyAtSec { get; set; }
    public double? EggsReadyAtSec { get; set; }
    public bool Planted { get; set; }
    public int FarmWorkProgress { get; set; }
    public double RipeAtSec { get; set; }
    public double BiteAtSec { get; set; }
    public double RiverBiteAtSec { get; set; }
    public bool WorkshopPrepared { get; set; }
    public bool HasParcel { get; set; }
    public bool HasDockCargo { get; set; }
    public bool ForgeHeated { get; set; }
    public string FortuneSign { get; set; } = "";
    public List<string> CompletedTasks { get; set; } = [];
    public Dictionary<string, int> WorkCounts { get; set; } = [];
    public string SpiritRoot { get; set; } = "";
    public string MortalTalent { get; set; } = "";
    public int ChatCursor { get; set; }
    public int RumorCursor { get; set; }
    public int PavilionLoreCursor { get; set; }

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
        var riverLineInWater = RiverBiteAtSec > 0;
        var riverBiteRem = riverLineInWater ? Math.Max(0, (int)Math.Ceiling(RiverBiteAtSec - nowSec)) : 0;
        return new MortalStateView
        {
            Coins = Coins,
            Seeds = Seeds,
            Rice = Rice,
            Fish = Fish,
            Vegetables = Vegetables,
            Eggs = Eggs,
            Firewood = Firewood,
            DyedCloth = DyedCloth,
            VegetablesReadyInSec = SecondsUntil(VegetablesReadyAtSec, nowSec),
            EggsReadyInSec = SecondsUntil(EggsReadyAtSec, nowSec),
            Plot = stage,
            FarmWorkProgress = FarmWorkProgress,
            RipeRemainingSec = ripeRem,
            LineInWater = lineInWater,
            BiteRemainingSec = biteRem,
            RiverLineInWater = riverLineInWater,
            RiverBiteRemainingSec = riverBiteRem,
            WorkshopPrepared = WorkshopPrepared,
            HasParcel = HasParcel,
            HasDockCargo = HasDockCargo,
            ForgeHeated = ForgeHeated,
            FortuneSign = FortuneSign,
            CompletedTasks = [.. CompletedTasks],
            ReadyForMirror = CompletedTasks.Count >= MortalRules.RequiredTasksForMirror,
            SpiritRoot = SpiritRoot,
            MortalTalent = MortalTalent,
            Message = lastMessage,
        };
    }

    private static int? SecondsUntil(double? readyAt, double nowSec) =>
        readyAt is { } time ? Math.Max(0, (int)Math.Ceiling(time - nowSec)) : null;
}

public sealed class MortalStateView
{
    public int Coins { get; set; }
    public int Seeds { get; set; }
    public int Rice { get; set; }
    public int Fish { get; set; }
    public int Vegetables { get; set; }
    public int Eggs { get; set; }
    public int Firewood { get; set; }
    public int DyedCloth { get; set; }
    public int? VegetablesReadyInSec { get; set; }
    public int? EggsReadyInSec { get; set; }
    public PlotStage Plot { get; set; }
    public int FarmWorkProgress { get; set; }
    public MortalWorkKind Work { get; set; }
    public int RipeRemainingSec { get; set; }
    public bool LineInWater { get; set; }
    public int BiteRemainingSec { get; set; }
    public bool RiverLineInWater { get; set; }
    public int RiverBiteRemainingSec { get; set; }
    public bool WorkshopPrepared { get; set; }
    public bool HasParcel { get; set; }
    public bool HasDockCargo { get; set; }
    public bool ForgeHeated { get; set; }
    public string FortuneSign { get; set; } = "";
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
    public const int RiceSeedPrice = 4;
    public const int MilledRicePrice = 11;

    public static readonly IReadOnlyList<MortalTaskDef> Tasks =
    [
        new("farm", "收一季稻", "在南畦稻田播种、浇水并收割。"),
        new("market", "做成一笔买卖", "在凡居集市卖出稻谷或鲜鱼。"),
        new("workshop", "交一份木工件", "在木作工棚备料，再交付木件。"),
        new("fishing", "钓起一尾鱼", "在荷塘抛竿，等鱼咬钩后收线。"),
        new("errands", "跑一趟送货单", "在驿牌领取包裹，送到木作工棚。"),
        new("smithy", "打一把好铁器", "在东街打铁铺鼓风添炭，再锻打成器。"),
        new("apothecary", "理一帖百草药", "在回春药铺帮分草药或抓药煎汤。"),
        new("mill", "推一盘新稻米", "在村中石磨晒谷场碾米或翻晒稻谷。"),
        new("ferry", "走一趟渡口货运", "在牌坊外青溪驿站领货箱，送至南岸青溪渡口装船。"),
        new("river_fishing", "江湾钓得肥鱼", "在青溪渡口西侧江湾钓栈抛竿垂钓深水大鱼。"),
    ];

    public static readonly IReadOnlyList<MortalSiteDef> Sites =
    [
        // Southeast Farmland, Waterwheel & South Creek Bay
        new("farm", "南畦稻田", "播种 · 浇水 · 收割", 6.0f, 12.0f, 5.0f),
        new("fishing", "凡居荷塘", "抛竿垂钓 · 观锦鲤", 14.0f, 53.5f, 5.2f),
        new("tea", "山风茶棚", "品茗歇脚 · 回满气血", -3.5f, 22.0f, 3.6f),
        new("mill", "石磨晒谷场", "推磨碾米 · 翻晒竹匾稻谷", 22.0f, 24.0f, 4.2f),
        new("pavilion", "十里长亭", "竹林远眺 · 读山川风物", 60.0f, 48.0f, 4.2f),
        // South Gate Plaza (城门三岔广场)
        new("errands", "山门驿牌", "领取送货包裹", -6.2f, -14.2f, 3.0f),
        new("shrine", "土地祠", "焚香祈福 · 求古坊签文", 10.5f, -14.2f, 3.6f),
        // North Walled City Four Quarters & Central Axis (正北古城主城)
        new("mirror", "照灵镜", "查验灵根与天赋", 0.0f, -36.0f, 3.4f),
        new("market", "凡居集市", "卖稻卖鱼 · 买稻种", -12.0f, -25.5f, 3.8f),
        new("smithy", "打铁铺", "鼓风添炭 · 锻打铁器", 13.0f, -25.5f, 4.4f),
        new("apothecary", "回春药铺", "分拣草药 · 煎汤调气血", 26.0f, -26.0f, 4.4f),
        new("workshop", "木作工棚", "备料交货 · 收包裹", 13.0f, -35.5f, 3.8f),
        new("well", "辘轳古井", "摇辘轳汲山泉清冽井水", 19.5f, -31.5f, 3.2f),
        new("tavern", "望山酒肆", "温酒歇脚 · 打听山野传闻", 13.0f, -52.0f, 5.0f),
        // West Lake Harbor Peninsula (湖心半岛商港)
        new("post", "青溪驿站", "领渡口货箱 · 驿馆歇脚", -31.0f, -7.5f, 4.8f),
        new("ferry", "青溪渡口", "货箱装船 · 批售农鱼 · 奇货贸易", -54.5f, -1.0f, 5.0f),
        new("river_fishing", "江湾钓栈", "深水抛竿 · 钓江湾肥鱼", -44.5f, 19.5f, 4.4f),
        .. LinanVenues.All.Select(venue => venue.Site),
    ];

    public static readonly IReadOnlyList<ResidentDef> Residents =
    [
        new(
            "resident_merchant", "钱掌柜", "粮栈集市掌柜", -9.0f, -25.5f, 0x93604Cu,
            [
                "这筐是新筛的米，晒过一遍才有这股香。",
                "上午来的人都买小半袋，够家里吃三天。",
                "东南田心新修了石磨晒谷场，稻谷碾成精米卖价可比毛谷高出不少。",
            ]),
        new(
            "resident_tea", "柳婶", "山风茶棚东家", -6.5f, 22.0f, 0x656C81u,
            [
                "刚收工的都爱来坐一会儿，吹吹湖风喝碗热茶。",
                "顺着北边古城门望进去，五层大宝塔的飞檐在晴空下可气派了。",
                "往西过港南长桥就是商港码头，往东穿过稻田便是竹林凉亭。",
            ]),
        new(
            "resident_gardener", "老周", "南畦守田人", 1.5f, 12.0f, 0x657952u,
            [
                "田埂上湿，脚下慢一点。稻苗浇完水很快就能抽穗。",
                "东头溪畔架了大木水车，借着东北大瀑布引下来的清溪，整片梯田都不愁水。",
                "咱们这片山谷安稳得很，哪怕将来登宝塔引气进了仙门，也常回来走走。",
            ]),
        new(
            "resident_blacksmith", "陈铁山", "打铁铺铁匠师傅", 9.5f, -25.5f, 0x5A4338u,
            [
                "打铁讲究火候！先拉两下风箱把炭火烧透，铁胚红亮了才经得起千锤百炼。",
                "山门里的仙师御剑乘风，咱们凡人照样靠手里的铁锤、锄头过好安生日子。",
                "炉火正旺，想帮忙锻两把镰刀锄头挣些铜钱，尽管上前搭把手！",
            ]),
        new(
            "resident_doctor", "苏白术", "回春堂坐堂大夫", 22.0f, -26.5f, 0x4A6B62u,
            [
                "屋檐下晒的都是山里采来的金银花、艾叶与黄精，晴日里香气能飘半条街。",
                "若在幽翠灵林沾了蛇毒或寒气，回来喝一碗温补安神汤最管用。",
                "药柜里百子抽屉刚分完一半，你若有空，来铺前搭手分拣几味草药也是桩善事。",
            ]),
        new(
            "resident_tavern", "杜三娘", "望山酒肆东家", 8.6f, -52.0f, 0x8A3E3Au,
            [
                "客官里面请！门口那几坛青梅老酒封了三秋，揭开泥封香得能勾住过路仙鹤。",
                "南北行商、采药人、下山历练的弟子都爱在咱楼上歇脚，山野里的奇闻一箩筐。",
                "楼外正对着城北五层宝塔与桃花庭院，傍晚灯笼点起来可热闹了。",
            ]),
        new(
            "resident_weaver", "林阿婆", "南坡织布阿婆", -15.5f, 49.0f, 0x6B6258u,
            [
                "南坡这几间青瓦小院住了三代人，出门就是西南盘山石阶，登上去能望见整片大湖。",
                "每天早上我都去城里东南坊的辘轳古井打两桶山泉水，清甜得很。",
                "东边南溪水湾长满荷叶锦鲤，风轻的时候坐岸边歇脚，心里头最清净。",
            ]),
        new(
            "resident_storyteller", "白先生", "城门古树说书人", 13.2f, -13.5f, 0x485B76u,
            [
                "听我一句闲谈：往北入南城门便是四大坊市与五层宝塔，往西过城港石拱桥便抵湖心商港。",
                "宝塔前立着问心石碑，后方灵坛更有六芒传送阵直通北境幽翠灵林。",
                "听说幽翠灵林里蛰伏着十七种奇异妖兽，用冰火雷相克之法破势，最见奇效！",
            ]),
        new(
            "resident_postmaster", "陆驿丞", "青溪驿站主事", -29.5f, -3.5f, 0x4F5B6Au,
            [
                "进了湖心半岛商港便是官道驿站，往来城池与大湖的文书、粮袋与铁器都在此转运。",
                "若得空闲，不妨替驿站扛一箱急件送到西头「青溪渡口」木栈装船，脚钱厚实着呢！",
                "东南竹林深处那座十里长亭最适合听风观瀑，不少远行书生都在亭里留过墨宝。",
            ]),
        new(
            "resident_boatman", "沈船老大", "青溪渡口船主", -49.5f, -1.0f, 0x5B6E68u,
            [
                "西湖水脉深阔，咱这艘高桅大帆船日日载着古城的新米、青梅酒顺水远航。",
                "渡口收稻谷与鲜鱼比城里集市还高出一两文钱，毕竟省了挑夫转手的功夫！",
                "南边伸入湖心的江湾钓栈水深鱼肥，拿钓竿坐那儿，常能钓上肥硕大鱼甚至青溪灵鲤。",
            ]),
        new(
            "resident_trader", "顾青舟", "南来奇货行商", -44.5f, 14.2f, 0x7A5442u,
            [
                "在下走南闯北，专收山野奇珍。听闻幽翠灵林妖兽出没，若得妖兽材料，渡口高价收购！",
                "莫小瞧这座山谷古城，城港相依、瀑布灌田、背靠仙山，比百里外的州府还要富庶。",
                "风顺水清，等这批货箱齐备，明天卯时咱就解缆起航！",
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
        ["smithy"] = "百炼沉心",
        ["apothecary"] = "识草辨药",
        ["mill"] = "勤勉踏实",
        ["ferry"] = "通达四方",
        ["river_fishing"] = "观澜知时",
    };

    private static readonly string[] PavilionLoreLines =
    [
        "【古道碑记】牌坊外青石古道南接青溪大渡，北望尘仙雪崖，百年来车马帆影不绝。",
        "【长亭旧诗】「青溪一曲映孤帆，十里长亭柳色闲。莫道凡尘无妙境，半盏粗茶看远山。」",
        "【水乡风物】每逢秋汛，青溪深水常有赤尾灵鲤跃出水面，老渔翁说那是山门灵气顺溪流下的缘故。",
        "【驿路见闻】南来北往的货船常在渡口歇泊一夜，船头红灯倒映水面，与古坊灯火遥相呼应。",
    ];

    private static readonly string[] TavernRumors =
    [
        "行商低声道：「北边幽翠灵林的炎棘巨蜥与赤焰雄狮最怕寒霜灵诀，浇上一记寒魄新星立见奇效。」",
        "采药客笑道：「岩甲蟹、苔背巨鳄这些水风妖兽，见了惊雷剑气便浑身麻痹，破势极快！」",
        "老猎户抿口酒：「霜角白鹿、织雾蛛与青纹巨蟒皆属冰毒一脉，玄火离火龙卷一卷便退避三舍。」",
        "游方道人轻叹：「遇上苍雷灵龙、岩背巨象这等重甲巨兽蓄势时，莫硬抗，掐准时机敲响镇魂铃可一举破势！」",
        "过路书生道：「凡居古坊原是百年前尘仙山脚下的驿镇，如今灯火安稳，仙凡两不惊扰。」",
    ];

    private static readonly string[] ShrineFortunes =
    [
        "【上上签】青溪照月云开处，一剑凌霜问仙途。宜破境、宜远行。",
        "【上吉签】稻浪千重风送暖，市井烟火自长宁。宜耕作、宜商贸。",
        "【上吉签】百炼炉红金石鸣，心定手稳百事成。宜锻器、宜治艺。",
        "【中吉签】古树红绸风里动，山泉一盏涤尘心。宜品茗、宜访友。",
        "【吉签】荷风拂水锦鲤跃，静待良机鱼自来。宜垂钓、宜静守。",
        "【上上签】雷火交鸣破迷雾，守心持正遇贵人。宜历练幽翠灵林。",
    ];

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

        if (LinanVenues.Find(siteId) is { } venue)
            return LinanVenues.Act(venue, state, action, nowSec, rng);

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

        var workError = MortalWork.GetRequirementError(state, MortalWork.GetKind(siteId, action), nowSec);
        if (workError is not null)
            return (false, workError, false);

        switch ((siteId, action))
        {
            case ("farm", "plant"):
                state.Seeds--;
                state.Planted = true;
                state.FarmWorkProgress = 0;
                state.RipeAtSec = 0;
                return (true, "已播下稻种，请接着浇水。", false);

            case ("farm", "water"):
                state.RipeAtSec = nowSec + RiceGrowSeconds;
                return (true, $"浇水完成！约 {(int)RiceGrowSeconds} 秒后稻穗成熟，可先去荷塘或集市逛逛。", false);

            case ("farm", "harvest"):
                state.Rice += 3;
                state.Seeds = Math.Min(99, state.Seeds + 1);
                state.Planted = false;
                state.FarmWorkProgress = 0;
                state.RipeAtSec = 0;
                var firstHarvest = !state.CompletedTasks.Contains("farm");
                if (firstHarvest) state.Coins += 6;
                Complete("farm");
                return (true, firstHarvest ? "收成入袋：稻谷 ×3、留种 ×1，首收赏 6 铜钱！" : "收成入袋：稻谷 ×3、留种 ×1。", false);

            case ("market", "buy"):
                if (state.Coins < RiceSeedPrice || state.Seeds >= 99)
                    return (false, $"铜钱不足（需 {RiceSeedPrice} 铜钱）或稻种已满。", false);
                state.Coins -= RiceSeedPrice;
                state.Seeds++;
                return (true, $"购入稻种 ×1，花费 {RiceSeedPrice} 铜钱。", false);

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
                state.BiteAtSec = nowSec + FishBiteSeconds;
                return (true, "已抛竿入塘，留意浮漂动静……", false);

            case ("fishing", "reel"):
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

            case ("smithy", "stoke"):
                if (state.ForgeHeated)
                    return (false, "炉火已经通红炽烈，可直接上铁砧锻打。", false);
                state.ForgeHeated = true;
                return (true, "拉动风箱添入木炭，砖炉火星四溅，铁胚已烧得通红！", false);

            case ("smithy", "forge"):
                if (!state.ForgeHeated)
                    return (false, "炭火未旺，请先鼓风添炭烧红铁胚。", false);
                state.ForgeHeated = false;
                state.Coins += 11;
                Complete("smithy");
                return (true, "叮当淬火成器！陈铁山称赞手艺稳当，付你工钱 11 铜钱。", false);

            case ("apothecary", "sort-herbs"):
                state.Coins += 7;
                Complete("apothecary");
                return (true, "你替苏大夫分拣好当归、金银花与艾叶，收下酬劳 7 铜钱。", false);

            case ("apothecary", "brew"):
                if (state.Coins < 5)
                    return (false, "铜钱不足（抓药煎汤需 5 铜钱），可先帮大夫分拣草药。", false);
                state.Coins -= 5;
                Complete("apothecary");
                return (true, "砂罐温火煎出一碗回春安神汤，饮罢百脉通畅，气血回满！", true);

            case ("tavern", "drink-wine"):
                if (state.Coins < 6)
                    return (false, "铜钱不足（一壶青梅老酒需 6 铜钱）。", false);
                state.Coins -= 6;
                return (true, "杜三娘温来一壶三秋青梅酒，配一碟茴香豆，暖胃舒心，气血回满！", true);

            case ("tavern", "rumor"):
                var rumor = TavernRumors[state.RumorCursor % TavernRumors.Length];
                state.RumorCursor++;
                return (true, rumor, false);

            case ("well", "draw-water"):
                var extraTip = state.GetPlotStage(nowSec) == PlotStage.Dry ? "（南畦稻田正待浇水，这井水甘冽正好用得上。）" : "";
                return (true, $"吱呀摇起辘轳，汲得一桶清冽山泉井水，掬水洗尘，气血回满。{extraTip}", true);

            case ("mill", "grind"):
                if (state.Rice <= 0)
                    return (false, "手上没有稻谷可碾，可先翻晒竹匾稻谷或去南畦收稻。", false);
                state.Rice--;
                state.Coins += MilledRicePrice;
                Complete("mill");
                return (true, $"推动青石磨盘碾出雪白精米，粮栈当场收走，得 {MilledRicePrice} 铜钱！", false);

            case ("mill", "dry-grain"):
                state.Coins += 5;
                Complete("mill");
                return (true, "你将竹匾里的金黄稻谷与红椒翻晒均匀，领得工钱 5 铜钱。", false);

            case ("shrine", "pray"):
                if (state.Coins < 2)
                    return (false, "香火钱不足（需 2 铜钱），也可诚心免费叩拜求签。", false);
                state.Coins -= 2;
                state.FortuneSign = ShrineFortunes[rng.Next(ShrineFortunes.Length)];
                return (true, $"三炷清香袅袅升起，抽得竹签：{state.FortuneSign}", false);

            case ("shrine", "bow"):
                state.FortuneSign = ShrineFortunes[rng.Next(ShrineFortunes.Length)];
                return (true, $"你在土地祠前诚心一拜，古树红绸轻拂，得签文：{state.FortuneSign}", false);

            case ("post", "take-cargo"):
                if (state.HasDockCargo)
                    return (false, "渡口货箱已经在你手中，快送往正南「青溪渡口」木栈桥装船吧。", false);
                state.HasDockCargo = true;
                return (true, "已从青溪驿站领取加封货箱，请沿青石古道送往正南「青溪渡口」装船！", false);

            case ("post", "rest"):
                return (true, "在驿站廊下歇脚饮了一碗粗茶，掸去一路风尘，气血已回满。", true);

            case ("ferry", "deliver-cargo"):
                if (!state.HasDockCargo)
                    return (false, "手中暂无驿站货箱，请先往西北「青溪驿站」领取货单。", false);
                state.HasDockCargo = false;
                state.Coins += 14;
                Complete("ferry");
                return (true, "货箱稳稳装上青篷大商船！沈船老大爽快付你脚钱 14 铜钱。", false);

            case ("ferry", "export-rice"):
                if (state.Rice <= 0)
                    return (false, "手上没有可装船批售的稻谷。", false);
                state.Rice--;
                state.Coins += 9;
                Complete("market");
                return (true, "青溪渡口高价收走稻谷 ×1 装船外销，实得 9 铜钱！", false);

            case ("ferry", "export-fish"):
                if (state.Fish <= 0)
                    return (false, "手上没有可装船批售的鲜鱼。", false);
                state.Fish--;
                state.Coins += 10;
                Complete("market");
                return (true, "青溪渡口水路收走鲜鱼 ×1，实得 10 铜钱！", false);

            case ("river_fishing", "cast"):
                state.RiverBiteAtSec = nowSec + FishBiteSeconds;
                return (true, "已在江湾钓栈抛竿入深水，水面波光潋滟……", false);

            case ("river_fishing", "reel"):
                state.RiverBiteAtSec = 0;
                state.Fish = Math.Min(99, state.Fish + 2);
                Complete("river_fishing");
                var bonusKoi = rng.Next(3) == 0;
                if (bonusKoi)
                {
                    state.Coins += 6;
                    return (true, "大鱼上钩！钓起肥鱼 ×2，竟还带出一尾青溪灵鲤，赏 6 铜钱！", false);
                }
                return (true, "江湾水深鱼肥，收线喜得鲜鱼 ×2！可就近在青溪渡口高价出售。", false);

            case ("pavilion", "gaze"):
                var lore = PavilionLoreLines[state.PavilionLoreCursor % PavilionLoreLines.Length];
                state.PavilionLoreCursor++;
                return (true, $"{lore}（江风拂面，心神舒畅，气血回满。）", true);

            default:
                return (false, "此处无法进行这项事务。", false);
        }
    }
}
