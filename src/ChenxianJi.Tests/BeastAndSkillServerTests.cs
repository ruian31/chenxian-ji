using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class BeastAndSkillServerTests
{
    [Fact]
    public void WorldSimulation_SpawnsAll17BeastsInWildsAndIsolatesZoneSnapshots()
    {
        var world = new WorldSimulation();
        var beasts = world.GetBeasts().ToList();
        Assert.Equal(17, beasts.Count);
        Assert.All(beasts, b => Assert.Equal(ZoneId.Wilds, b.Zone));

        var player = world.AddPlayer("林晚照");
        Assert.Equal(ZoneId.Sanctuary, player.Zone);

        var sanctuarySnap = world.BuildSnapshotForZone(ZoneId.Sanctuary);
        Assert.DoesNotContain(sanctuarySnap.Actors, a => !string.IsNullOrEmpty(a.Species));

        // Switch player into 幽翠灵林
        world.QueueInput(player.Id, new ClientInputMessage { Action = ActionKind.SwitchZone });
        world.Step(1f / 30f);
        Assert.Equal(ZoneId.Wilds, player.Zone);
        Assert.True(player.RealmRank >= 1);

        var wildsSnap = world.BuildSnapshotForZone(ZoneId.Wilds);
        Assert.Equal(18, wildsSnap.Actors.Count); // 17 beasts + 1 player
        Assert.Equal(17, wildsSnap.Actors.Count(a => !string.IsNullOrEmpty(a.Species)));
    }

    [Fact]
    public void CombatSkills_ThreeHitComboElementalCounterReactionBellAndMyriadSwordsWork()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("沈听霜");
        world.SwitchPlayerZone(player);

        // Locate 赤焰雄狮 (fire element -> countered by Frost!)
        var lion = world.GetBeasts().First(b => b.Species == "lion");
        var startHp = lion.Hp;

        // Place player facing lion
        player.X = lion.X;
        player.Z = lion.Z + 2.0f;
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Element = ElementType.Frost, Action = ActionKind.SwordSlash });
        world.Step(0.05f);
        Assert.Equal(1, player.ComboStep);
        Assert.True(lion.Hp < startHp);

        // Advance past attack cooldown for combo hit 2 & 3
        for (int i = 0; i < 8; i++) world.Step(0.05f);
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Element = ElementType.Frost, Action = ActionKind.SwordSlash });
        world.Step(0.05f);
        Assert.Equal(2, player.ComboStep);

        for (int i = 0; i < 8; i++) world.Step(0.05f);
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Element = ElementType.Frost, Action = ActionKind.SwordSlash });
        world.Step(0.05f);
        Assert.Equal(3, player.ComboStep);

        // Cast Frost spell (elemental counter on fire lion + applies Frost mark)
        lion.Hp = lion.MaxHp;
        var hpBeforeFrost = lion.Hp;
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Element = ElementType.Frost, Action = ActionKind.CastSpell });
        world.Step(0.05f);
        Assert.True(hpBeforeFrost - lion.Hp >= 50, $"Expected frost counter hit >= 50, dealt {hpBeforeFrost - lion.Hp}");
        Assert.Equal(ElementType.Frost, lion.MarkedElement);

        // Wait for spell cooldown, cast Thunder -> triggers 寒雷碎甲 reaction + poise break!
        for (int i = 0; i < 45; i++) world.Step(0.05f);
        lion.Hp = lion.MaxHp; // keep alive to verify poise break & execution
        lion.Poise = 50;
        player.Spirit = player.MaxSpirit;
        player.X = lion.X;
        player.Z = lion.Z + 3.0f;
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Element = ElementType.Thunder, Action = ActionKind.CastSpell });
        world.Step(0.05f);
        Assert.Equal(ActorStage.Staggered, lion.Stage);
        Assert.True(lion.PoiseBrokenUntil > world.NowSec);

        // Press Q (RingBell) near staggered lion -> triggers 镇魂处决!
        var hpBeforeExec = lion.Hp;
        world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Action = ActionKind.RingBell });
        world.Step(0.05f);
        Assert.True(hpBeforeExec - lion.Hp >= 70 || lion.Hp == 0, "Expected massive execution damage");

        // Ensure lion defeated -> drops authentic lion material & records slain count
        if (lion.Hp > 0)
        {
            player.Spirit = player.MaxSpirit;
            player.UltimateCooldown = 0f;
            world.QueueInput(player.Id, new ClientInputMessage { AimX = 0f, AimZ = -1f, Action = ActionKind.MyriadSwords });
            world.Step(0.05f);
        }
        Assert.Equal(0, lion.Hp);
        Assert.Equal(ActorStage.Dead, lion.Stage);
        Assert.Equal(1, player.SlainBeasts.GetValueOrDefault("lion"));
        Assert.True(player.BeastDrops.ContainsKey("lion-mane") || player.BeastDrops.ContainsKey("lion-fang"));

        // Respawn after 12 seconds
        for (int i = 0; i < 250; i++) world.Step(0.05f);
        Assert.Equal(lion.MaxHp, lion.Hp);
        Assert.NotEqual(ActorStage.Dead, lion.Stage);
    }

    [Fact]
    public void BeastAI_WindsUpSkillAndCanBeInterruptedBySoulCalmingBell()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("陆尘舟");
        world.SwitchPlayerZone(player);

        var boar = world.GetBeasts().First(b => b.Species == "boar");
        player.X = boar.X;
        player.Z = boar.Z + 1.9f;

        // Step until boar enters Windup
        for (int i = 0; i < 25 && boar.Stage != ActorStage.Windup; i++)
        {
            world.Step(0.05f);
        }
        Assert.Equal(ActorStage.Windup, boar.Stage);

        // Ring Soul-Calming Bell -> interrupts windup!
        world.QueueInput(player.Id, new ClientInputMessage { Action = ActionKind.RingBell });
        world.Step(0.05f);
        Assert.Equal(ActorStage.Recover, boar.Stage);
        Assert.True(boar.StunTimer > 0.5f);
    }

    [Fact]
    public void ToggleFlight_IncreasesMovementSpeedForCultivator()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("青砚");
        world.SwitchPlayerZone(player);

        var startZ = player.Z;
        world.QueueInput(player.Id, new ClientInputMessage { MoveZ = -1f });
        for (int i = 0; i < 10; i++) world.Step(0.05f);
        var walkDist = startZ - player.Z;

        player.Z = startZ;
        world.QueueInput(player.Id, new ClientInputMessage { MoveZ = -1f, Action = ActionKind.ToggleFlight });
        world.Step(0.05f);
        Assert.True(player.IsFlying);

        player.Z = startZ;
        for (int i = 0; i < 10; i++) world.Step(0.05f);
        var flyDist = startZ - player.Z;

        Assert.True(flyDist > walkDist * 1.35f, $"Expected flying ({flyDist:F2}) faster than walking ({walkDist:F2})");
    }
}
