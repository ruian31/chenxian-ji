namespace ChenxianJi.Core;

public enum BeastElement : byte
{
    None = 0,
    Fire = 1,
    Thunder = 2,
    Frost = 3,
    Water = 4,
    Wind = 5,
    Earth = 6,
    Poison = 7,
}

public enum BeastAreaShape : byte
{
    Lane = 0,
    Sector = 1,
    Circle = 2,
}

public readonly record struct BeastDropDef(string Id, string Name);

public readonly record struct BeastElementInfo(
    BeastElement Element,
    string Label,
    string ColorHex,
    ElementType CounterElement);

public sealed record BeastDef(
    string Id,
    string Name,
    BeastElement Element,
    string ShapeSummary,
    string SkillName,
    string SkillCue,
    string ColorHex,
    float StrikeFraction,
    int MaxHp,
    int PoiseMax,
    float MoveSpeed,
    float Radius,
    float AttackRange,
    float WindupSec,
    float StrikeSec,
    float RecoverSec,
    int Damage,
    float TravelDistance,
    float Reach,
    float Spread,
    BeastAreaShape AreaShape,
    float AreaOffsetX,
    float AreaOffsetZ,
    float SectorStartRad,
    float SectorSweepRad,
    float HomeX,
    float HomeZ,
    IReadOnlyList<BeastDropDef> Drops);

public static class BeastCatalog
{
    public static readonly IReadOnlyDictionary<BeastElement, BeastElementInfo> Elements =
        new Dictionary<BeastElement, BeastElementInfo>
        {
            [BeastElement.None] = new(BeastElement.None, "无", "#d8c49b", ElementType.None),
            [BeastElement.Fire] = new(BeastElement.Fire, "火", "#ff7847", ElementType.Frost),
            [BeastElement.Thunder] = new(BeastElement.Thunder, "雷", "#b39eff", ElementType.None),
            [BeastElement.Frost] = new(BeastElement.Frost, "冰", "#8be6ff", ElementType.Fire),
            [BeastElement.Water] = new(BeastElement.Water, "水", "#58d5e8", ElementType.Thunder),
            [BeastElement.Wind] = new(BeastElement.Wind, "风", "#a3f2d6", ElementType.Thunder),
            [BeastElement.Earth] = new(BeastElement.Earth, "土", "#e0b068", ElementType.None),
            [BeastElement.Poison] = new(BeastElement.Poison, "毒", "#c4e673", ElementType.Fire),
        };

    // All 17 wild spirit beasts faithfully ported from xuejin-wendao (src/combat/beast-catalog.js + combat-feature.js + beast-effects.js)
    public static readonly IReadOnlyList<BeastDef> All =
    [
        new("crab", "岩甲蟹", BeastElement.Water, "青岩背甲 · 一大一小两只螯",
            "裂岩钳", "大钳抬过背甲，停顿半拍后双钳合拢激起水浪。", "#69d9ca", 0.56f,
            MaxHp: 64, PoiseMax: 60, MoveSpeed: 2.35f, Radius: 0.69f, AttackRange: 2.15f,
            WindupSec: 0.78f, StrikeSec: 0.43f, RecoverSec: 0.72f, Damage: 10, TravelDistance: 0.18f,
            Reach: 1.85f, Spread: 1.15f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -4.7f, HomeZ: 3.4f,
            [new("crab-meat", "螃蟹肉"), new("crab-claw", "蟹钳")]),

        new("boar", "铁鬃山猪", BeastElement.None, "高肩黑鬃 · 向上弯的长獠牙",
            "铁鬃冲撞", "低头刨地，随后沿直线猛冲，在尽头撑蹄急停。", "#f3a369", 0.49f,
            MaxHp: 76, PoiseMax: 70, MoveSpeed: 3.05f, Radius: 0.66f, AttackRange: 2.85f,
            WindupSec: 0.76f, StrikeSec: 0.55f, RecoverSec: 0.75f, Damage: 13, TravelDistance: 2.0f,
            Reach: 2.85f, Spread: 0.78f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 5.8f, HomeZ: 2.6f,
            [new("boar-tusk", "山猪长獠牙")]),

        new("elephant", "岩背巨象", BeastElement.Earth, "裂岩厚皮 · 重而宽的前肩",
            "震地踏", "抬起一条前腿蓄力，重踏时岩土震波向外扩散。", "#f0c47b", 0.62f,
            MaxHp: 135, PoiseMax: 100, MoveSpeed: 1.86f, Radius: 1.04f, AttackRange: 2.90f,
            WindupSec: 1.05f, StrikeSec: 0.69f, RecoverSec: 0.95f, Damage: 19, TravelDistance: 0f,
            Reach: 2.45f, Spread: 2.45f, BeastAreaShape.Circle, 0.35f, 0.75f, 0f, 0f,
            HomeX: 5.1f, HomeZ: -9.9f,
            [new("elephant-meat", "大象肉")]),

        new("crocodile", "苔背巨鳄", BeastElement.Water, "近地长身 · 长满苔痕的尾脊",
            "回身扫尾", "尾巴向一侧蓄势，随后转身卷起水浪横扫身侧和身后。", "#7ed8b2", 0.55f,
            MaxHp: 94, PoiseMax: 80, MoveSpeed: 2.46f, Radius: 0.83f, AttackRange: 2.25f,
            WindupSec: 0.84f, StrikeSec: 0.58f, RecoverSec: 0.80f, Damage: 15, TravelDistance: 0f,
            Reach: 2.35f, Spread: 2.35f, BeastAreaShape.Sector, 0f, -0.35f, -1.9f, 3.8f,
            HomeX: -10.7f, HomeZ: -5.4f,
            [new("crocodile-meat", "鳄鱼肉"), new("crocodile-plate", "苔背鳄甲")]),

        new("pangolin", "赤鳞穿山兽", BeastElement.Earth, "赤褐叠鳞 · 蜷起时合拢成甲",
            "赤甲滚撞", "埋头收爪缩成一团，卷起碎石沿弧线翻滚撞出。", "#ffad71", 0.49f,
            MaxHp: 82, PoiseMax: 75, MoveSpeed: 2.70f, Radius: 0.64f, AttackRange: 2.55f,
            WindupSec: 0.82f, StrikeSec: 0.62f, RecoverSec: 0.72f, Damage: 13, TravelDistance: 1.68f,
            Reach: 2.55f, Spread: 0.88f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -10.6f, HomeZ: 1.1f,
            [new("pangolin-scale", "穿山兽背鳞"), new("pangolin-claw", "穿山兽前爪")]),

        new("deer", "霜角白鹿", BeastElement.Frost, "浅霜枝角 · 细长的灰白身形",
            "霜角横扫", "侧跳退开，低头用枝角划出一道寒霜弧光。", "#a4e9ff", 0.58f,
            MaxHp: 70, PoiseMax: 60, MoveSpeed: 3.13f, Radius: 0.65f, AttackRange: 2.25f,
            WindupSec: 0.78f, StrikeSec: 0.54f, RecoverSec: 0.66f, Damage: 11, TravelDistance: 0f,
            Reach: 2.15f, Spread: 2.15f, BeastAreaShape.Sector, 0f, 0f, -1.12f, 2.24f,
            HomeX: 10.8f, HomeZ: 5.8f,
            [new("deer-meat", "鹿肉"), new("deer-antler", "霜角白鹿角")]),

        new("crane", "折风妖鹤", BeastElement.Wind, "朱红额冠 · 白翼下的墨黑长翎",
            "折风刃", "展翅压低长身，向前扇出一道低空疾风刃。", "#b7f1e9", 0.57f,
            MaxHp: 76, PoiseMax: 65, MoveSpeed: 2.76f, Radius: 0.61f, AttackRange: 3.10f,
            WindupSec: 0.86f, StrikeSec: 0.67f, RecoverSec: 0.74f, Damage: 14, TravelDistance: 0f,
            Reach: 3.05f, Spread: 1.38f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 9.3f, HomeZ: -4.0f,
            [new("crane-meat", "妖鹤肉"), new("crane-feather", "折风鹤翎")]),

        new("python", "青纹巨蟒", BeastElement.Poison, "青黑粗鳞 · 浅色环纹一路延至尾梢",
            "毒牙扑咬", "蛇身盘紧，抬头吐信蓄势，随后探身毒咬并收回。", "#c7ed80", 0.52f,
            MaxHp: 88, PoiseMax: 72, MoveSpeed: 2.34f, Radius: 0.72f, AttackRange: 2.20f,
            WindupSec: 0.72f, StrikeSec: 0.45f, RecoverSec: 0.68f, Damage: 14, TravelDistance: 0.32f,
            Reach: 2.15f, Spread: 0.82f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -2.6f, HomeZ: -4.1f,
            [new("python-meat", "蟒蛇肉"), new("python-skin", "青纹蟒皮")]),

        new("spider", "织雾蛛", BeastElement.Poison, "灰白长足 · 紫腹垂着细丝",
            "雾网缚", "抬起前足蓄势，吐出毒雾丝网落地缠足。", "#e3adff", 0.55f,
            MaxHp: 72, PoiseMax: 60, MoveSpeed: 2.68f, Radius: 0.65f, AttackRange: 3.05f,
            WindupSec: 0.82f, StrikeSec: 0.85f, RecoverSec: 0.72f, Damage: 10, TravelDistance: 0f,
            Reach: 1.45f, Spread: 1.45f, BeastAreaShape.Circle, 0f, 2.05f, 0f, 0f,
            HomeX: -9.0f, HomeZ: -12.2f,
            [new("spider-silk", "织雾蛛丝"), new("spider-fang", "织雾蛛螯")]),

        new("bat", "赤耳洞蝠", BeastElement.Wind, "宽大的赤耳 · 边缘破裂的翼膜",
            "掠影俯冲", "拍翼升高，在空中短暂停顿，再乘风收翼掠地。", "#ffa0a1", 0.61f,
            MaxHp: 66, PoiseMax: 55, MoveSpeed: 3.29f, Radius: 0.58f, AttackRange: 2.65f,
            WindupSec: 0.80f, StrikeSec: 0.55f, RecoverSec: 0.66f, Damage: 12, TravelDistance: 1.68f,
            Reach: 2.65f, Spread: 0.84f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 9.8f, HomeZ: -16.5f,
            [new("bat-wing", "赤耳蝠翼"), new("bat-fang", "赤耳蝠牙")]),

        new("bear", "玄岩黑熊", BeastElement.Earth, "厚实玄毛 · 胸前月白斑纹与宽掌",
            "裂地熊拍", "人立后仰高举双掌，沉身向前重拍震裂地面。", "#e8a86b", 0.58f,
            MaxHp: 112, PoiseMax: 90, MoveSpeed: 2.42f, Radius: 0.88f, AttackRange: 2.45f,
            WindupSec: 0.88f, StrikeSec: 0.52f, RecoverSec: 0.82f, Damage: 16, TravelDistance: 0.36f,
            Reach: 2.35f, Spread: 2.20f, BeastAreaShape.Sector, 0f, 0.35f, -1.32f, 2.64f,
            HomeX: -10.2f, HomeZ: 7.6f,
            [new("bear-paw", "玄岩熊掌"), new("bear-gall", "黑熊胆")]),

        new("dragon", "苍雷灵龙", BeastElement.Thunder, "青鳞长身 · 金角游须缠绕电弧凌空盘踞",
            "苍龙雷息", "盘身仰首引动天雷，张口向前喷出一道青紫雷息。", "#a8b6ff", 0.57f,
            MaxHp: 138, PoiseMax: 100, MoveSpeed: 2.85f, Radius: 0.86f, AttackRange: 3.35f,
            WindupSec: 0.92f, StrikeSec: 0.68f, RecoverSec: 0.84f, Damage: 18, TravelDistance: 0.18f,
            Reach: 3.35f, Spread: 1.05f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -8.4f, HomeZ: -17.6f,
            [new("dragon-scale", "苍雷龙鳞"), new("dragon-horn", "灵龙角")]),

        new("lizard", "炎棘巨蜥", BeastElement.Fire, "赤纹颈冠 · 脊背尖棘与长尾",
            "炽舌鞭击", "鼓起赤纹颈冠伏地聚火，瞬间甩出炽热长舌抽击。", "#ff8257", 0.53f,
            MaxHp: 76, PoiseMax: 65, MoveSpeed: 3.18f, Radius: 0.66f, AttackRange: 2.80f,
            WindupSec: 0.72f, StrikeSec: 0.46f, RecoverSec: 0.68f, Damage: 12, TravelDistance: 0.24f,
            Reach: 2.80f, Spread: 0.72f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 11.8f, HomeZ: -0.4f,
            [new("lizard-tail", "炎棘蜥尾"), new("lizard-crest", "赤纹蜥冠")]),

        new("tiger", "金纹猛虎", BeastElement.Wind, "玄金虎纹 · 阔额白颊与粗长虎尾",
            "虎啸裂爪", "压低前肩蓄势低吼，借风纵身扑出撕裂双爪。", "#ffc266", 0.54f,
            MaxHp: 104, PoiseMax: 85, MoveSpeed: 3.35f, Radius: 0.78f, AttackRange: 2.80f,
            WindupSec: 0.76f, StrikeSec: 0.54f, RecoverSec: 0.72f, Damage: 16, TravelDistance: 1.48f,
            Reach: 2.75f, Spread: 1.12f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 3.6f, HomeZ: -2.2f,
            [new("tiger-bone", "金纹虎骨"), new("tiger-fang", "猛虎獠牙")]),

        new("wolf", "银霜孤狼", BeastElement.Frost, "银灰长毛 · 竖耳蓬尾与寒目",
            "霜牙疾扑", "伏低脊背冷嗥凝霜，贴地疾冲扑咬。", "#99d9ff", 0.51f,
            MaxHp: 80, PoiseMax: 68, MoveSpeed: 3.48f, Radius: 0.66f, AttackRange: 2.85f,
            WindupSec: 0.70f, StrikeSec: 0.50f, RecoverSec: 0.65f, Damage: 14, TravelDistance: 1.72f,
            Reach: 2.85f, Spread: 0.82f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: 10.4f, HomeZ: 11.0f,
            [new("wolf-pelt", "银霜狼皮"), new("wolf-fang", "孤狼尖牙")]),

        new("ox", "玄铁蛮牛", BeastElement.Earth, "宽阔黑角 · 厚肩粗蹄如山压境",
            "裂角冲阵", "沉首刨蹄激起尘土，双角向前狂奔顶撞。", "#e0b068", 0.50f,
            MaxHp: 124, PoiseMax: 95, MoveSpeed: 2.82f, Radius: 0.88f, AttackRange: 2.95f,
            WindupSec: 0.80f, StrikeSec: 0.58f, RecoverSec: 0.78f, Damage: 17, TravelDistance: 1.92f,
            Reach: 2.95f, Spread: 0.96f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -8.8f, HomeZ: 10.2f,
            [new("ox-horn", "蛮牛玄角"), new("ox-meat", "蛮牛肉")]),

        new("lion", "赤焰雄狮", BeastElement.Fire, "赤金烈鬃 · 炽目雄躯口含烈焰",
            "狮吼烈焰", "抖开赤金鬃毛昂首聚火，张口向前喷出一片烈焰。", "#ff7847", 0.56f,
            MaxHp: 116, PoiseMax: 90, MoveSpeed: 3.12f, Radius: 0.82f, AttackRange: 3.10f,
            WindupSec: 0.84f, StrikeSec: 0.64f, RecoverSec: 0.78f, Damage: 16, TravelDistance: 0.14f,
            Reach: 3.10f, Spread: 1.15f, BeastAreaShape.Lane, 0f, 0f, 0f, 0f,
            HomeX: -4.4f, HomeZ: -8.4f,
            [new("lion-mane", "赤焰狮鬃"), new("lion-fang", "烈焰狮牙")]),
    ];

    public static readonly IReadOnlyDictionary<string, BeastDef> ById =
        All.ToDictionary(b => b.Id, StringComparer.Ordinal);

    public static readonly IReadOnlyDictionary<string, (string Name, string BeastName)> Materials =
        All.SelectMany(b => b.Drops.Select(d => (d.Id, d.Name, BeastName: b.Name)))
           .ToDictionary(x => x.Id, x => (x.Name, x.BeastName), StringComparer.Ordinal);

    public static BeastDef? Get(string? speciesId)
        => string.IsNullOrEmpty(speciesId) ? null : ById.GetValueOrDefault(speciesId);

    public static BeastElementInfo GetElementInfo(BeastElement element)
        => Elements.TryGetValue(element, out var info) ? info : Elements[BeastElement.None];

    public static bool IsCounteredBy(BeastElement beastElement, ElementType playerElement)
    {
        if (playerElement == ElementType.None) return false;
        return GetElementInfo(beastElement).CounterElement == playerElement;
    }

    /// <summary>
    /// Checks whether a target position (world space) lies inside a beast's locked attack area.
    /// Coordinates are transformed into the beast's casting local frame (localZ = forward along dir).
    /// </summary>
    public static bool CheckSkillContact(
        BeastDef beast,
        float originX,
        float originZ,
        float dirX,
        float dirZ,
        float targetX,
        float targetZ,
        float margin = 0.24f)
    {
        var dx = targetX - originX;
        var dz = targetZ - originZ;
        var localX = dx * dirZ - dz * dirX;
        var localZ = dx * dirX + dz * dirZ;

        switch (beast.AreaShape)
        {
            case BeastAreaShape.Circle:
            {
                var cx = localX - beast.AreaOffsetX;
                var cz = localZ - beast.AreaOffsetZ;
                var r = beast.Reach + margin;
                return cx * cx + cz * cz <= r * r;
            }
            case BeastAreaShape.Sector:
            {
                var cz = localZ - beast.AreaOffsetZ;
                var dist = MathF.Sqrt(localX * localX + cz * cz);
                if (dist > beast.Reach + margin) return false;
                if (dist <= margin + 0.1f) return true;
                var angle = MathF.Atan2(localX, cz);
                var angleMargin = MathF.Asin(Math.Clamp(margin / dist, 0f, 1f));
                const float tau = MathF.PI * 2f;
                var rel = ((angle - beast.SectorStartRad + angleMargin) % tau + tau) % tau;
                return rel <= beast.SectorSweepRad + angleMargin * 2f;
            }
            default: // Lane
            {
                return MathF.Abs(localX) <= beast.Spread + margin
                    && localZ >= beast.Reach * 0.08f - margin
                    && localZ <= beast.Reach * 1.08f + margin;
            }
        }
    }
}
