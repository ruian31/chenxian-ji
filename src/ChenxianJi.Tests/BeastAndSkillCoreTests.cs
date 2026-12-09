using ChenxianJi.Core;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class BeastAndSkillCoreTests
{
    [Fact]
    public void BeastCatalog_ContainsAll17SpeciesWithUniqueIdsAndDrops()
    {
        Assert.Equal(17, BeastCatalog.All.Count);
        Assert.Equal(17, BeastCatalog.ById.Count);

        var expectedIds = new[]
        {
            "crab", "boar", "elephant", "crocodile", "pangolin",
            "deer", "crane", "python", "spider", "bat",
            "bear", "dragon", "lizard", "tiger", "wolf",
            "ox", "lion",
        };

        foreach (var id in expectedIds)
        {
            var def = BeastCatalog.Get(id);
            Assert.NotNull(def);
            Assert.NotEmpty(def!.Name);
            Assert.NotEmpty(def.SkillName);
            Assert.NotEmpty(def.Drops);
            Assert.True(def.MaxHp > 0);
            Assert.True(def.PoiseMax > 0);
        }

        // All 32 drops from xuejin-wendao beast-catalog.js
        Assert.Equal(32, BeastCatalog.Materials.Count);
    }

    [Fact]
    public void BeastCatalog_ElementCountersMatchXuejinWendao()
    {
        Assert.True(BeastCatalog.IsCounteredBy(BeastElement.Fire, ElementType.Frost));
        Assert.True(BeastCatalog.IsCounteredBy(BeastElement.Frost, ElementType.Fire));
        Assert.True(BeastCatalog.IsCounteredBy(BeastElement.Water, ElementType.Thunder));
        Assert.True(BeastCatalog.IsCounteredBy(BeastElement.Wind, ElementType.Thunder));
        Assert.True(BeastCatalog.IsCounteredBy(BeastElement.Poison, ElementType.Fire));

        Assert.False(BeastCatalog.IsCounteredBy(BeastElement.Earth, ElementType.Frost));
        Assert.False(BeastCatalog.IsCounteredBy(BeastElement.Thunder, ElementType.Fire));
        Assert.False(BeastCatalog.IsCounteredBy(BeastElement.None, ElementType.Thunder));
    }

    [Fact]
    public void BeastSkillContact_WorksForLaneCircleAndSectorShapes()
    {
        // Lane (boar charging forward along +Z)
        var boar = BeastCatalog.Get("boar")!;
        Assert.True(BeastCatalog.CheckSkillContact(boar, 0f, 0f, 0f, 1f, 0f, 1.8f));
        Assert.False(BeastCatalog.CheckSkillContact(boar, 0f, 0f, 0f, 1f, 3.0f, 1.8f));

        // Circle (elephant quake)
        var elephant = BeastCatalog.Get("elephant")!;
        Assert.True(BeastCatalog.CheckSkillContact(elephant, 0f, 0f, 0f, 1f, 0.4f, 1.0f));
        Assert.False(BeastCatalog.CheckSkillContact(elephant, 0f, 0f, 0f, 1f, 4.5f, 4.5f));

        // Sector (deer frost sweep in front)
        var deer = BeastCatalog.Get("deer")!;
        Assert.True(BeastCatalog.CheckSkillContact(deer, 0f, 0f, 0f, 1f, 0.5f, 1.5f));
        Assert.False(BeastCatalog.CheckSkillContact(deer, 0f, 0f, 0f, 1f, 0f, -1.8f));
    }

    [Fact]
    public void WildsCollisions_ClampsBoundsAndPushesOutOfEmeraldPines()
    {
        var (cx, cz) = WorldCollisions.ResolvePosition(99f, -99f, ZoneId.Wilds);
        Assert.True(cx <= CombatRules.WildsHalfExtentX);
        Assert.True(cz >= CombatRules.WildsMinZ);

        // Standing directly inside pine at (-6.2, 6.2) should be pushed out
        var (px, pz) = WorldCollisions.ResolvePosition(-6.2f, 6.2f, ZoneId.Wilds);
        var dist = MathF.Sqrt((px + 6.2f) * (px + 6.2f) + (pz - 6.2f) * (pz - 6.2f));
        Assert.True(dist >= 0.72f + WorldCollisions.PlayerRadius - 0.02f);
    }
}
