namespace ChenxianJi.Core;

public readonly record struct RealmDef(
    int Rank,
    string Name,
    int MaxHp,
    int MaxSpirit,
    float MoveSpeed,
    float DamageScale,
    string Summary);

public static class Realms
{
    public static readonly IReadOnlyList<RealmDef> All =
    [
        new(0, "凡人", 85, 0, 5.2f, 0.85f, "肉身凡胎，可耕渔生计、持轻剑自保；于照灵碑引气后踏入仙途。"),
        new(1, "炼气", 110, 80, 5.8f, 1.00f, "引气入体，开启灵力与霜火雷基础剑诀、闪避反击。"),
        new(2, "筑基", 145, 115, 6.3f, 1.22f, "道基初成，可御剑穿行、执本命法宝与控火炼丹。"),
        new(3, "金丹", 190, 155, 6.7f, 1.48f, "三系灵诀大成，元素反应威力大增，可开宗立派。"),
        new(4, "元婴", 245, 200, 7.1f, 1.80f, "元婴出窍天生双命，纵横太虚秘境。"),
    ];

    public static RealmDef Get(int rank)
    {
        var clamped = Math.Clamp(rank, 0, All.Count - 1);
        return All[clamped];
    }

    public static string FormatLabel(int rank, int layer = 1)
    {
        var def = Get(rank);
        if (rank <= 0) return def.Name;
        var nums = new[] { "", "一", "二", "三", "四", "五", "六", "七", "八", "九", "十" };
        var l = Math.Clamp(layer, 1, 10);
        return $"{def.Name}{nums[l]}层";
    }
}
