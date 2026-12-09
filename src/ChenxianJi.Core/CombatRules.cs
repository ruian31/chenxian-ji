namespace ChenxianJi.Core;

public enum ElementType : byte
{
    None = 0,
    Frost = 1,
    Fire = 2,
    Thunder = 3,
}

public readonly record struct ElementReaction(
    string Id,
    string Name,
    int BonusDamage,
    float Radius);

public static class CombatRules
{
    public const float PerfectDodgeWindowSec = 0.27f;
    public const float PreciseBellWindowSec = 0.24f;
    public const float ElementMarkDurationSec = 7.2f;
    public const float WorldHalfExtentX = 24f;
    public const float WorldMinZ = -22f;
    public const float WorldMaxZ = 25f;

    // North cultivator plaza awakening monument
    public static readonly (float X, float Z, float Radius) SpiritMirrorZone = (0f, -6.5f, 3.2f);

    public static string ElementName(ElementType element) => element switch
    {
        ElementType.Frost => "寒霜",
        ElementType.Fire => "玄火",
        ElementType.Thunder => "惊雷",
        _ => "无",
    };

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
                (ElementType.Frost, ElementType.Fire) => new ElementReaction("steam", "雪烬爆破", 39, 5.0f),
                (ElementType.Frost, ElementType.Thunder) => new ElementReaction("shatter", "寒雷碎甲", 28, 3.0f),
                (ElementType.Fire, ElementType.Thunder) => new ElementReaction("judgment", "业火天劫", 45, 2.6f),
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
