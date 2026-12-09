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

    [Fact]
    public void SouthAncientRoadAndQingxiFerryDock_CollisionsPiersAndGameplayWorkEndToEnd()
    {
        // Off-pier into southern Qingxi riverbay must be blocked cleanly at the stone embankment (Z <= 60.0)
        var (_, shoreZ) = WorldCollisions.ResolvePosition(10.0f, 62.0f);
        Assert.True(shoreZ <= 60.0f, $"Expected player stopped at southern riverbank, got Z={shoreZ}");

        // Main cargo pier (0, 63.0) & west fishing pier (-15.5, 62.5) must be walkable and hit their sites
        var (mpX, mpZ) = WorldCollisions.ResolvePosition(0.0f, 63.0f);
        Assert.Equal(0.0f, mpX, 2);
        Assert.Equal(63.0f, mpZ, 2);
        Assert.Equal("ferry", MortalRules.FindNearestSite(mpX, mpZ)?.Id);

        var (fpX, fpZ) = WorldCollisions.ResolvePosition(-15.5f, 62.5f);
        Assert.Equal(-15.5f, fpX, 2);
        Assert.Equal(62.5f, fpZ, 2);
        Assert.Equal("river_fishing", MortalRules.FindNearestSite(fpX, fpZ)?.Id);

        // Walking past end of main pier into deep water must be stopped before falling off
        var (_, pierEndZ) = WorldCollisions.ResolvePosition(0.0f, 67.5f);
        Assert.True(pierEndZ <= 65.7f, $"Expected main pier end to block water fall, got Z={pierEndZ}");

        // New south road & dock structures must block player footprints
        foreach (var (bx, bz) in new[]
        {
            (4.6f, 42.6f), (-16.2f, 49.0f), (-9.2f, 53.8f), (-24.8f, 55.6f), (15.8f, 50.0f),
        })
        {
            var (rx, rz) = WorldCollisions.ResolvePosition(bx, bz);
            var pushed = MathF.Sqrt((rx - bx) * (rx - bx) + (rz - bz) * (rz - bz));
            Assert.True(pushed > 0.7f, $"South dock structure at ({bx}, {bz}) should block players, pushed={pushed}");
        }

        // Smart camera occlusion must detect standing behind Qingxi Post Station (-16.2, 49.0)
        var baseYaw = MathF.Atan2(8f, 21f);
        Assert.True(WorldCollisions.IsCameraOccluded(-17.2f, 45.8f, baseYaw));
        var (clearYaw, extraH, found) = WorldCollisions.FindBestClearCameraYaw(-17.2f, 45.8f, baseYaw);
        Assert.True(found);
        Assert.False(WorldCollisions.IsCameraOccluded(-17.2f, 45.8f, clearYaw, extraH));

        // End-to-end gameplay: post cargo -> ferry delivery, river fishing, pavilion gaze, cross-realm drop trade
        var world = new WorldSimulation();
        var player = world.AddPlayer("江舟");
        player.Hp = 30;
        var startCoins = player.Mortal.Coins;

        // Post station rest & take cargo
        world.HandleMortalAction(player.Id, "post", "rest");
        Assert.Equal(player.MaxHp, player.Hp);
        var (c1, _) = world.HandleMortalAction(player.Id, "post", "take-cargo");
        Assert.True(c1!.HasDockCargo);

        // Deliver cargo at Qingxi Ferry Dock -> +14 coins & completes "ferry"
        var (c2, _) = world.HandleMortalAction(player.Id, "ferry", "deliver-cargo");
        Assert.False(c2!.HasDockCargo);
        Assert.Equal(startCoins + 14, c2.Coins);
        Assert.Contains("ferry", c2.CompletedTasks);

        // River fishing at west fishing pier -> cast -> wait -> reel (+2 fish & completes "river_fishing")
        var (rf1, _) = world.HandleMortalAction(player.Id, "river_fishing", "cast");
        Assert.True(rf1!.RiverLineInWater);
        for (int i = 0; i < 100; i++) world.Step(0.05f);
        var (rf2, _) = world.HandleMortalAction(player.Id, "river_fishing", "reel");
        Assert.False(rf2!.RiverLineInWater);
        Assert.Equal(2, rf2.Fish);
        Assert.Contains("river_fishing", rf2.CompletedTasks);

        // Export fish at ferry dock (+10 coins)
        var coinsBeforeExport = rf2.Coins;
        var (exp, _) = world.HandleMortalAction(player.Id, "ferry", "export-fish");
        Assert.Equal(1, exp!.Fish);
        Assert.Equal(coinsBeforeExport + 10, exp.Coins);

        // Cross-realm merchant trade: sell wilds beast drop for +25 coins
        player.BeastDrops["寒霜鹿角"] = 2;
        var coinsBeforeTrade = player.Mortal.Coins;
        var (tr, _) = world.HandleMortalAction(player.Id, "ferry", "trade-drop");
        Assert.Equal(coinsBeforeTrade + 25, tr!.Coins);
        Assert.Equal(1, player.BeastDrops["寒霜鹿角"]);

        // Ten-Li Pavilion gaze restores HP & returns lore
        player.Hp = 40;
        var (pav, _) = world.HandleMortalAction(player.Id, "pavilion", "gaze");
        Assert.Equal(player.MaxHp, player.Hp);
        Assert.NotEmpty(pav!.Message);

        // New residents chat
        var (rChat, _) = world.HandleMortalAction(player.Id, "resident_boatman", "chat");
        Assert.Contains("沈船老大", rChat!.Message);
    }
}
