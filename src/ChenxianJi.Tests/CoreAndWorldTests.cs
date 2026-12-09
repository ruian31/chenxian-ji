using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class CoreAndWorldTests
{
    [Fact]
    public void ElementalReactions_TriggerExpectedCombos()
    {
        var (mark1, react1) = CombatRules.ApplyElement(ElementType.None, 0f, ElementType.Frost, 1f);
        Assert.Equal(ElementType.Frost, mark1);
        Assert.Null(react1);

        var (mark2, react2) = CombatRules.ApplyElement(mark1, 8f, ElementType.Fire, 2f);
        Assert.Equal(ElementType.None, mark2);
        Assert.NotNull(react2);
        Assert.Equal("雪烬爆破", react2!.Value.Name);

        var (_, react3) = CombatRules.ApplyElement(ElementType.Frost, 8f, ElementType.Thunder, 2f);
        Assert.Equal("寒雷碎甲", react3!.Value.Name);

        var (_, react4) = CombatRules.ApplyElement(ElementType.Fire, 8f, ElementType.Thunder, 2f);
        Assert.Equal("业火天劫", react4!.Value.Name);
    }

    [Fact]
    public void SnapshotPacket_StaysCompactWhileMoving()
    {
        var world = new WorldSimulation();
        var p1 = world.AddPlayer("青砚");
        world.QueueInput(p1.Id, new ClientInputMessage { MoveX = 0.713245f, MoveZ = -0.700912f });
        var snap = world.Step(1f / 30f);
        var bytes = WirePacket.Encode(WirePacket.TypeSnapshot, snap);

        // Must stay comfortably below LiteNetLib's 1023-byte single UDP MTU packet size
        Assert.True(bytes.Length < 600, $"Expected compact snapshot < 600 bytes, got {bytes.Length}");
    }

    [Fact]
    public void MortalLife_FullJourneyFromFarmToSpiritMirrorAndAwakening()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("阿尘");
        Assert.Equal(0, player.RealmRank);

        // Cannot awaken before checking Spirit Root at Mirror
        player.X = CombatRules.SpiritMirrorZone.X;
        player.Z = CombatRules.SpiritMirrorZone.Z;
        world.QueueInput(player.Id, new ClientInputMessage { Action = ActionKind.Interact });
        world.Step(0.05f);
        Assert.Equal(0, player.RealmRank);

        // Task 1: Farm (plant -> water -> grow -> harvest)
        var (v1, _) = world.HandleMortalAction(player.Id, "farm", "plant");
        Assert.Equal(PlotStage.Dry, v1!.Plot);
        world.HandleMortalAction(player.Id, "farm", "water");
        for (int i = 0; i < 220; i++) world.Step(0.05f); // advance 11 seconds
        var (v2, _) = world.HandleMortalAction(player.Id, "farm", "harvest");
        Assert.Equal(3, v2!.Rice);
        Assert.Contains("farm", v2.CompletedTasks);

        // Task 2: Market sell rice
        var (v3, _) = world.HandleMortalAction(player.Id, "market", "sell");
        Assert.Equal(2, v3!.Rice);
        Assert.True(v3.ReadyForMirror);

        // Task 3 & 4: Errands parcel -> Workshop delivery + craft
        world.HandleMortalAction(player.Id, "errands", "take-parcel");
        var (v4, _) = world.HandleMortalAction(player.Id, "workshop", "deliver-parcel");
        Assert.Contains("errands", v4!.CompletedTasks);

        // Task 5: Fishing cast -> wait -> reel
        world.HandleMortalAction(player.Id, "fishing", "cast");
        for (int i = 0; i < 100; i++) world.Step(0.05f); // advance 5 seconds
        var (v5, _) = world.HandleMortalAction(player.Id, "fishing", "reel");
        Assert.Equal(1, v5!.Fish);
        Assert.Contains("fishing", v5.CompletedTasks);

        // Read Spirit Root at Mirror
        var (v6, _) = world.HandleMortalAction(player.Id, "mirror", "read-root");
        Assert.True(v6!.HasInsight);
        Assert.NotEmpty(v6.SpiritRoot);
        Assert.NotEmpty(v6.MortalTalent);

        // Now awaken at north stele -> Qi Condensation
        player.InteractCooldown = 0f;
        player.X = CombatRules.SpiritMirrorZone.X;
        player.Z = CombatRules.SpiritMirrorZone.Z;
        world.QueueInput(player.Id, new ClientInputMessage { Action = ActionKind.Interact });
        world.Step(0.05f);
        Assert.Equal(1, player.RealmRank);
        Assert.True(player.MaxSpirit > 0);
    }

    [Fact]
    public void WorldCollisions_BlocksRiverAndPondButAllowsBridgeAndSiteInteraction()
    {
        // Off-bridge into river should be pushed back onto bank
        var (_, bankZ) = WorldCollisions.ResolvePosition(8.0f, 3.8f);
        Assert.True(bankZ >= 4.1f, $"Expected player stopped at south riverbank, got Z={bankZ}");

        // On-bridge center should pass cleanly across stream
        var (bx, bz) = WorldCollisions.ResolvePosition(0.0f, 2.2f);
        Assert.Equal(0.0f, bx, 2);
        Assert.Equal(2.2f, bz, 2);

        // Trying to walk into lotus pond pushes player onto the shore, still within fishing interact radius!
        var (px, pz) = WorldCollisions.ResolvePosition(-7.2f, 16.0f);
        var distToPond = MathF.Sqrt((px + 7.2f) * (px + 7.2f) + (pz - 18.0f) * (pz - 18.0f));
        Assert.True(distToPond >= 3.3f, $"Should not walk inside pond water, dist={distToPond}");
        var site = MortalRules.FindNearestSite(px, pz);
        Assert.NotNull(site);
        Assert.Equal("fishing", site!.Value.Id);
    }

    [Fact]
    public void ExpandedAncientMortalQuarter_BoundsArchwayAndNewSitesWorkEndToEnd()
    {
        // Expanded south & east-west mortal quarter bounds
        var (farX, farZ) = WorldCollisions.ResolvePosition(32.0f, 42.0f);
        Assert.True(farX > 30f && farZ > 40f, $"Expanded mortal bounds should allow (32, 42), got ({farX}, {farZ})");

        // River embankment still blocks across the newly expanded east/west banks
        var (_, eastBankZ) = WorldCollisions.ResolvePosition(28.0f, 3.8f);
        Assert.True(eastBankZ >= 4.1f, $"River must still block east bank at X=28, got Z={eastBankZ}");

        // Southern Paifang archway (0, 38.6): center gate is open, side pillars block
        var (gateX, gateZ) = WorldCollisions.ResolvePosition(0.0f, 38.6f);
        Assert.Equal(0.0f, gateX, 2);
        Assert.Equal(38.6f, gateZ, 2);
        var (pillarX, pillarZ) = WorldCollisions.ResolvePosition(3.35f, 38.6f);
        Assert.True(MathF.Abs(pillarX - 3.35f) > 0.2f || MathF.Abs(pillarZ - 38.6f) > 0.2f, "Paifang pillar should collide");

        // All new major ancient buildings must push players cleanly outside their footprints
        foreach (var (bx, bz) in new[]
        {
            (23.5f, 13.5f), (23.8f, 21.2f), (22.8f, 30.8f),
            (-24.2f, 23.2f), (-29.8f, 29.8f), (-20.8f, 33.0f),
            (-11.8f, 34.4f), (-3.8f, 26.8f), (-8.0f, 33.4f),
        })
        {
            var (rx, rz) = WorldCollisions.ResolvePosition(bx, bz);
            var pushed = MathF.Sqrt((rx - bx) * (rx - bx) + (rz - bz) * (rz - bz));
            Assert.True(pushed > 1.0f, $"Building at ({bx}, {bz}) should block players, pushed={pushed}");
        }

        // Verify all new ancient mortal sites & gameplay actions work
        var world = new WorldSimulation();
        var player = world.AddPlayer("青砚");
        player.Hp = 40;

        // Smithy: stoke -> forge
        var (s1, _) = world.HandleMortalAction(player.Id, "smithy", "stoke");
        Assert.True(s1!.ForgeHeated);
        var (s2, _) = world.HandleMortalAction(player.Id, "smithy", "forge");
        Assert.False(s2!.ForgeHeated);
        Assert.Contains("smithy", s2.CompletedTasks);

        // Apothecary: sort-herbs & brew (restores HP)
        var (a1, _) = world.HandleMortalAction(player.Id, "apothecary", "sort-herbs");
        Assert.Contains("apothecary", a1!.CompletedTasks);
        var (a2, _) = world.HandleMortalAction(player.Id, "apothecary", "brew");
        Assert.Equal(player.MaxHp, player.Hp);

        // Mill: dry-grain
        var (m1, _) = world.HandleMortalAction(player.Id, "mill", "dry-grain");
        Assert.Contains("mill", m1!.CompletedTasks);

        // Well: draw-water restores HP
        player.Hp = 35;
        world.HandleMortalAction(player.Id, "well", "draw-water");
        Assert.Equal(player.MaxHp, player.Hp);

        // Tavern: rumor + wine
        var (t1, _) = world.HandleMortalAction(player.Id, "tavern", "rumor");
        Assert.NotEmpty(t1!.Message);

        // Shrine: pray draws fortune sign
        var (sh1, _) = world.HandleMortalAction(player.Id, "shrine", "pray");
        Assert.NotEmpty(sh1!.FortuneSign);

        // New residents chat
        var (chat, _) = world.HandleMortalAction(player.Id, "resident_blacksmith", "chat");
        Assert.Contains("陈铁山", chat!.Message);
    }

    [Fact]
    public void SmartCameraOcclusion_DetectsHiddenPlayerAndFindsClearYaw()
    {
        var baseYaw = MathF.Atan2(8f, 21f);

        // Open village square should NOT be occluded at default camera yaw
        Assert.False(WorldCollisions.IsCameraOccluded(0.0f, 10.0f, baseYaw));

        // Standing directly behind the tall 2-story tavern (22.8, 30.8) along the north alley (21.5, 26.8)
        // MUST be detected as occluded from the default SE camera angle!
        Assert.True(WorldCollisions.IsCameraOccluded(21.5f, 26.8f, baseYaw));

        // Auto-orbit solver MUST find a clear unobscured camera angle
        var (clearYaw, extraHeight, found) = WorldCollisions.FindBestClearCameraYaw(21.5f, 26.8f, baseYaw);
        Assert.True(found, "Expected smart camera to find an unobstructed angle behind the tavern");
        Assert.False(WorldCollisions.IsCameraOccluded(21.5f, 26.8f, clearYaw, extraHeight));
        Assert.True(MathF.Abs(WorldCollisions.NormalizeAngle(clearYaw - baseYaw)) > 0.2f);
    }
}
