namespace ChenxianJi.Core;

public sealed record LinanVenue(
    MortalSiteDef Site,
    string Description,
    IReadOnlyList<(string Id, string Label)> Actions);

public static class LinanVenues
{
    private const int GoodsLimit = 9;
    private const int VegetableYield = 2;
    private const int GrowSeconds = 12;
    private const int FeedSeconds = 8;
    private const int MealPrice = 3;
    private const int RoomPrice = 5;
    private const int DyePrice = 2;
    private const int VegetablePrice = 3;
    private const int EggPrice = 5;
    private const int FirewoodPrice = 3;
    private const int ClothPrice = 5;

    public static readonly LinanVenue Garden = new(
        new("vegetable_garden", "南畦菜地", "播种 · 收菜", 26f, 15.5f, 2.3f),
        "田埂边备着菜种。沿垄撒种，等青菜长成便可送到城里的杂货铺。",
        [("sow-vegetables", "撒播菜种"), ("harvest-vegetables", $"采收青菜 (+{VegetableYield})")]);

    public static readonly LinanVenue Pasture = new(
        new("pasture", "溪东牧场", "喂养 · 收鸡蛋", 68.8f, 29.1f, 3f),
        "溪东篱笆里养着鸡、牛和猪。添一把稻谷喂鸡，等母鸡归窝便能捡蛋。",
        [("feed", "喂鸡 (1稻谷)"), ("collect-eggs", "捡鸡蛋 (+1)")]);

    public static readonly LinanVenue Woodlot = new(
        new("woodlot", "松岭伐木场", "劈柴 · 取木料", -45f, 62f, 2.8f),
        "山坡上堆着晾干的木段。把木段劈成柴捆，带回城里换铜钱。",
        [("split-firewood", "劈柴 (+1木柴)")]);

    public static readonly LinanVenue GeneralStore = new(
        new("general_store", "杂货铺", "收购农产与手作 · 卖稻种", -28.7f, -31f, 2.3f),
        "掌柜收青菜、鸡蛋、劈好的柴捆和染布，也替农户留了稻种。",
        [
            ("sell-vegetables", $"卖青菜 (+{VegetablePrice}铜钱)"),
            ("sell-eggs", $"卖鸡蛋 (+{EggPrice}铜钱)"),
            ("sell-firewood", $"卖木柴 (+{FirewoodPrice}铜钱)"),
            ("sell-cloth", $"卖染布 (+{ClothPrice}铜钱)"),
            ("buy", $"买稻种 (-{MortalRules.RiceSeedPrice}铜钱)"),
        ]);

    public static readonly LinanVenue NoodleStall = new(
        new("noodle_stall", "青汤面摊", "吃面 · 回气血", -7.55f, -39.3f, 2.2f),
        "摊主在灶上滚着一锅青汤。坐下吃碗热面，便可回满气血。",
        [("eat-noodles", $"吃碗热面 (-{MealPrice}铜钱)")]);

    public static readonly LinanVenue Inn = new(
        new("inn", "聚福客栈", "投宿 · 回气血", -26f, -22.6f, 2.3f),
        "西坊客栈在门前挂着暖灯。投宿歇息后可回满气血。",
        [("stay", $"投宿歇息 (-{RoomPrice}铜钱)")]);

    public static readonly LinanVenue DyeWorks = new(
        new("dye_works", "东坊染织坊", "织布 · 染色", 26f, -32.5f, 2.5f),
        "檐下晾着靛蓝和茜红的布匹。用坊里的丝线和染料织染一匹布，可拿去杂货铺出售。",
        [("weave-and-dye", $"织染布匹 (-{DyePrice}铜钱)")]);

    public static readonly LinanVenue Watermill = new(
        new("watermill", "溪畔水磨坊", "水车碾米", 35.8f, 17.4f, 2.4f),
        "溪水推着木轮转动。送一份稻谷进磨，粮栈按精米价结钱。",
        [("grind", $"水磨碾米 (1稻谷 → {MortalRules.MilledRicePrice}铜钱)")]);

    public static readonly LinanVenue Academy = new(
        new("academy", "青云书院", "读书 · 阅临安州志", -12f, -48.2f, 2.5f),
        "书院廊下有抄本可阅，记着水路、农事与古城旧闻。",
        [("read-gazetteer", "翻读州志")]);

    public static readonly LinanVenue AncestralHall = new(
        new("ancestral_hall", "镇远宗祠", "行礼 · 访乡俗", 26f, -60.4f, 2.5f),
        "祠前收着族谱和节令供器。乡人每逢春秋祭期，便在这里敬祖。",
        [("pay-respects", "向先祖行礼")]);

    public static IReadOnlyList<LinanVenue> All { get; } =
        [Garden, Pasture, Woodlot, GeneralStore, NoodleStall, Inn, DyeWorks, Watermill, Academy, AncestralHall];

    // Footprints shared by the scenery, movement collision, and map.
    public static readonly BoxCollider2D PasturePens = new(68.8f, 24.4f, 7.5f, 3.15f);
    public static readonly BoxCollider2D WoodShelter = new(-45f, 66f, 1.75f, 1.35f);
    public static readonly BoxCollider2D NoodleStand = new(-10.5f, -39.3f, 1.5f, 2.2f);

    private static readonly string[] Gazetteer =
    [
        "《临安州志·水利》东溪出自飞瀑，春日引水入南畦，过夏仍有余流供水磨碾米。",
        "《临安州志·舟楫》青溪渡早发粮船，晚泊乌篷。山货与新米在此换盐，驿站按印验货。",
        "《临安州志·岁时》新米初收，乡人先蒸一甑奉祖，再把米糕送给邻舍，谓之尝新。",
    ];

    public static LinanVenue? Find(string siteId) => All.FirstOrDefault(venue => venue.Site.Id == siteId);

    public static string? GetRequirementError(string action, MortalStateView state) => action switch
    {
        "sow-vegetables" when state.VegetablesReadyInSec.HasValue => "菜种已经撒下，等长成后再收。",
        "harvest-vegetables" when state.VegetablesReadyInSec != 0 => "菜还没长成，请先播种并等菜苗长大。",
        "harvest-vegetables" when state.Vegetables > GoodsLimit - VegetableYield => "菜篮快满了，先去杂货铺卖些青菜。",
        "feed" when state.EggsReadyInSec.HasValue => "食槽里已有稻谷，等鸡归窝后再捡蛋。",
        "feed" when state.Rice <= 0 => "手上没有喂鸡用的稻谷。",
        "collect-eggs" when state.EggsReadyInSec != 0 => "请先喂鸡，等母鸡归窝再捡蛋。",
        "collect-eggs" when state.Eggs >= GoodsLimit => "蛋篮已满，先去杂货铺卖些鸡蛋。",
        "split-firewood" when state.Firewood >= GoodsLimit => "柴捆已经背满，先送到杂货铺。",
        "weave-and-dye" when state.DyedCloth >= GoodsLimit => "布包已满，先去杂货铺卖些染布。",
        "weave-and-dye" when state.Coins < DyePrice => $"织染所需丝线与染料共 {DyePrice} 铜钱。",
        "sell-vegetables" when state.Vegetables <= 0 => "菜篮里没有青菜可卖。",
        "sell-eggs" when state.Eggs <= 0 => "蛋篮里没有鸡蛋可卖。",
        "sell-firewood" when state.Firewood <= 0 => "手上没有柴捆可卖。",
        "sell-cloth" when state.DyedCloth <= 0 => "手上没有染布可卖。",
        "buy" when state.Coins < MortalRules.RiceSeedPrice => $"买一袋稻种需 {MortalRules.RiceSeedPrice} 铜钱。",
        "buy" when state.Seeds >= 99 => "稻种袋已满。",
        "eat-noodles" when state.Coins < MealPrice => $"一碗青汤面需 {MealPrice} 铜钱。",
        "stay" when state.Coins < RoomPrice => $"客房一晚需 {RoomPrice} 铜钱。",
        "grind" when state.Rice <= 0 => "手上没有稻谷可磨。",
        _ => null,
    };

    public static string GetDescription(LinanVenue venue, MortalStateView state) => venue.Site.Id switch
    {
        "vegetable_garden" when state.VegetablesReadyInSec is 0 => "菜心已经长成，可以沿田垄采收了。",
        "vegetable_garden" when state.VegetablesReadyInSec is int seconds => $"菜苗还要约 {seconds} 秒长成。",
        "pasture" when state.EggsReadyInSec is 0 => "母鸡都回了窝，草窝里的鸡蛋可以收了。",
        "pasture" when state.EggsReadyInSec is int seconds => $"鸡已喂过，大约 {seconds} 秒后可以捡蛋。",
        _ => venue.Description,
    };

    internal static (bool Ok, string Message, bool RestoredHp) Act(
        LinanVenue venue, MortalState state, string action, double nowSec, Random rng)
    {
        if (!venue.Actions.Any(offer => offer.Id == action))
            return (false, "此处无法进行这项事务。", false);
        if (GetRequirementError(action, state.ToView(nowSec)) is { } error)
            return (false, error, false);

        switch (action)
        {
            case "sow-vegetables":
                state.VegetablesReadyAtSec = nowSec + GrowSeconds;
                return (true, "菜种已撒进田垄，等菜心长成就可采收。", false);
            case "harvest-vegetables":
                state.VegetablesReadyAtSec = null;
                state.Vegetables += VegetableYield;
                return (true, $"采得青菜 ×{VegetableYield}。城西杂货铺收鲜菜。", false);
            case "feed":
                state.Rice--;
                state.EggsReadyAtSec = nowSec + FeedSeconds;
                return (true, "撒下一把稻谷，等吃饱的母鸡归窝后再捡蛋。", false);
            case "collect-eggs":
                state.EggsReadyAtSec = null;
                state.Eggs++;
                return (true, "从草窝里捡到鸡蛋 ×1。", false);
            case "split-firewood":
                state.Firewood++;
                return (true, "将晒干的木段劈齐扎紧，得木柴 ×1。", false);
            case "weave-and-dye":
                state.Coins -= DyePrice;
                state.DyedCloth++;
                return (true, "织好了布，上过靛染，得染布 ×1。", false);
            case "sell-vegetables":
                state.Vegetables--;
                return Sell("青菜", VegetablePrice);
            case "sell-eggs":
                state.Eggs--;
                return Sell("鸡蛋", EggPrice);
            case "sell-firewood":
                state.Firewood--;
                return Sell("木柴", FirewoodPrice);
            case "sell-cloth":
                state.DyedCloth--;
                return Sell("染布", ClothPrice);
            case "buy":
                return MortalRules.Act(state, "market", "buy", nowSec, rng);
            case "eat-noodles":
                state.Coins -= MealPrice;
                return (true, "一碗青汤面下肚，气血已回满。", true);
            case "stay":
                state.Coins -= RoomPrice;
                return (true, "你在客房歇了一宿，醒来气血已回满。", true);
            case "grind":
                var result = MortalRules.Act(state, "mill", "grind", nowSec, rng);
                return result.Ok
                    ? (true, $"水轮带动石磨碾出新米，粮栈付给你 {MortalRules.MilledRicePrice} 铜钱。", false)
                    : result;
            case "read-gazetteer":
                return (true, Gazetteer[rng.Next(Gazetteer.Length)], false);
            case "pay-respects":
                return (true, "你在供桌前肃立三揖，廊下的风轻轻拂过香案。", false);
            default:
                return (false, "此处无法进行这项事务。", false);
        }

        (bool, string, bool) Sell(string goods, int price)
        {
            state.Coins += price;
            return (true, $"杂货铺收下{goods} ×1，付你 {price} 铜钱。", false);
        }
    }
}
