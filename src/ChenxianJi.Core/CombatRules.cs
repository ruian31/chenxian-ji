namespace ChenxianJi.Core;

public enum ElementType : byte
{
    None = 0,
    Frost = 1,
    Fire = 2,
    Thunder = 3,
}

public enum ZoneId : byte
{
    Sanctuary = 0,
    Wilds = 1,
}

public enum ActorStage : byte
{
    Idle = 0,
    Walk = 1,
    Windup = 2,
    Strike = 3,
    Recover = 4,
    Staggered = 5,
    Dead = 6,
}

public readonly record struct ElementReaction(
    string Id,
    string Name,
    int BonusDamage,
    int PoiseDamage,
    float Radius);

public static class CombatRules
{
    // Timing constants faithfully matching xuejin-wendao combat-rules.js
    public const float PerfectDodgeWindowSec = 0.27f;
    public const float CounterWindowSec = 1.60f;
    public const float PreciseBellWindowSec = 0.24f;
    public const float BellCooldownSec = 7.5f;
    public const float BellRearmCooldownSec = 1.1f;
    public const float BellRadius = 6.2f;
    public const float ExecutionWindowSec = 3.2f;
    public const float ExecutionRange = 6.25f;
    public const float ElementMarkDurationSec = 7.2f;
    public const float ComboResetSec = 0.95f;
    public const float SpellCooldownSec = 2.0f;
    public const int SpellSpiritCost = 22;
    public const float UltimateCooldownSec = 8.5f;
    public const int UltimateSpiritCost = 26;
    public const int SwordIntentThreshold = 6;
    public const float CounterMultiplier = 1.55f;

    // World bounds (Mortal Basin: North Walled City + West Lake & Harbor Peninsula + SE Farmland/Bamboo + Dual Waterfalls)
    public const float WorldHalfExtentX = 88f;
    public const float WorldMinZ = -82f;
    public const float WorldMaxZ = 76f;

    public const float WildsHalfExtentX = 16.2f;
    public const float WildsMinZ = -21.0f;
    public const float WildsMaxZ = 14.5f;

    // Key landmark zones (Awakening Stele in front of North Grand Pagoda; Wilds Portal behind Pagoda)
    public static readonly (float X, float Z, float Radius) SpiritMirrorZone = (0f, -52f, 3.6f);
    public static readonly (float X, float Z, float Radius) SanctuaryPortalZone = (0f, -70f, 3.6f);
    public static readonly (float X, float Z, float Radius) WildsPortalZone = (0f, 11.2f, 3.2f);

    public static string ZoneDisplayName(ZoneId zone) => zone switch
    {
        ZoneId.Wilds => "幽翠灵林 · 十七妖兽栖息地",
        _ => "尘仙山门 · 凡居坊与问剑台",
    };

    public static string ElementName(ElementType element) => element switch
    {
        ElementType.Frost => "寒霜",
        ElementType.Fire => "玄火",
        ElementType.Thunder => "惊雷",
        _ => "无",
    };

    public static string SpellName(ElementType element) => element switch
    {
        ElementType.Frost => "寒魄新星",
        ElementType.Fire => "离火龙卷",
        ElementType.Thunder => "惊雷剑气",
        _ => "灵诀",
    };

    public static int SwordComboDamage(int comboStep, bool isCounter)
    {
        if (isCounter) return 42;
        return comboStep switch
        {
            1 => 17,
            2 => 21,
            _ => 32,
        };
    }

    public static float SwordComboRange(int comboStep, bool isCounter)
    {
        if (isCounter) return 3.65f;
        return comboStep >= 3 ? 3.05f : 2.55f;
    }

    public static (ElementType RemainingMark, ElementReaction? Reaction) ApplyElement(
        ElementType existingMark,
        float existingUntil,
        ElementType incoming,
        float nowSec)
    {
        if (incoming == ElementType.None)
            return (existingUntil > nowSec ? existingMark : ElementType.None, null);

        var hasActive = existingMark != ElementType.None && existingUntil > nowSec;
        if (hasActive && existingMark != incoming)
        {
            var a = (byte)existingMark < (byte)incoming ? existingMark : incoming;
            var b = (byte)existingMark < (byte)incoming ? incoming : existingMark;
            var reaction = (a, b) switch
            {
                (ElementType.Frost, ElementType.Fire) => new ElementReaction("steam", "雪烬爆破", 39, 18, 5.1f),
                (ElementType.Frost, ElementType.Thunder) => new ElementReaction("shatter", "寒雷碎甲", 28, 56, 3.0f),
                (ElementType.Fire, ElementType.Thunder) => new ElementReaction("judgment", "业火天劫", 48, 24, 2.6f),
                _ => (ElementReaction?)null,
            };
            if (reaction is not null)
                return (ElementType.None, reaction);
        }

        return (incoming, null);
    }

    public static bool IsNear(float x1, float z1, float x2, float z2, float radius)
    {
        var dx = x1 - x2;
        var dz = z1 - z2;
        return dx * dx + dz * dz <= radius * radius;
    }
}
