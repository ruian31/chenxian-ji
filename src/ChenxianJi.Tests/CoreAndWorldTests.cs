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
        var v1 = FinishMortalWork(world, player, MortalWorkKind.PlantRice);
        Assert.Equal(PlotStage.Dry, v1.Plot);
        FinishMortalWork(world, player, MortalWorkKind.WaterRice);
        for (int i = 0; i < 220; i++) world.Step(0.05f); // advance 11 seconds
        var v2 = FinishMortalWork(world, player, MortalWorkKind.HarvestRice);
        Assert.Equal(3, v2.Rice);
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
        FinishMortalWork(world, player, MortalWorkKind.CastPond);
        for (int i = 0; i < 100; i++) world.Step(0.05f); // advance 5 seconds
        var v5 = FinishMortalWork(world, player, MortalWorkKind.ReelPond);
        Assert.Equal(1, v5.Fish);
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

    [Theory]
    [InlineData(4f, -5.5f)]
    [InlineData(12.2f, 53.5f)]
    [InlineData(-59.2f, -1f)]
    [InlineData(-44.5f, 24f)]
    public void WorldCollisions_AllowsWaterAndActorHeightFollowsTheBed(float x, float z)
    {
        Assert.True(WorldTerrain.IsWaterSurface(x, z));
        Assert.Equal((x, z), WorldCollisions.ResolvePosition(x, z));
        var bedHeight = WorldTerrain.GetTerrainMeshHeight(x, z);
        Assert.True(bedHeight < WorldTerrain.WaterLevel);
        Assert.Equal(bedHeight, WorldTerrain.GetActorHeight(x, z, ZoneId.Sanctuary));
        Assert.Equal(WorldTerrain.WaterLevel, WorldTerrain.GetActorHeight(x, z, ZoneId.Sanctuary, isFlying: true));
    }

    [Fact]
    public void WorldTerrain_KeepsFourBridgeDecksAboveContinuousWater()
    {
        // Bridge ① (City-Harbor Arch Bridge at X=-16, Z=-11.3) passes cleanly OVER live flowing water!
        Assert.True(WorldTerrain.IsWaterSurface(-16.0f, -11.3f), "Water must flow continuously underneath Bridge ①!");
        Assert.True(WorldTerrain.GetTerrainMeshHeight(-16.0f, -11.3f) < WorldTerrain.WaterLevel, "Terrain riverbed under Bridge ① must stay submerged!");
        var (b1x, b1z) = WorldCollisions.ResolvePosition(-16.0f, -11.3f);
        Assert.Equal(-16.0f, b1x, 2);
        Assert.Equal(-11.3f, b1z, 2);
        Assert.Equal(WorldTerrain.GetGroundHeight(b1x, b1z), WorldTerrain.GetActorHeight(b1x, b1z, ZoneId.Sanctuary));

        // Bridge ② (South Harbor Long Bridge at X=-24, Z=22) passes cleanly OVER live water!
        Assert.True(WorldTerrain.IsWaterSurface(-24.0f, 22.0f), "Water must flow continuously underneath Bridge ②!");
        Assert.True(WorldTerrain.GetTerrainMeshHeight(-24.0f, 22.0f) < WorldTerrain.WaterLevel, "Terrain riverbed under Bridge ② must stay submerged!");
        var (b2x, b2z) = WorldCollisions.ResolvePosition(-24.0f, 22.0f);
        Assert.Equal(-24.0f, b2x, 2);
        Assert.Equal(22.0f, b2z, 2);

        // Bridge ③ (East Plaza Stream Bridge at X=18, Z=-6) passes cleanly OVER live Main River!
        Assert.True(WorldTerrain.IsWaterSurface(18.0f, -6.0f), "Water must flow continuously underneath Bridge ③!");
        Assert.True(WorldTerrain.GetTerrainMeshHeight(18.0f, -6.0f) < WorldTerrain.WaterLevel, "Terrain riverbed under Bridge ③ must stay submerged!");
        var (b3x, b3z) = WorldCollisions.ResolvePosition(18.0f, -6.0f);
        Assert.Equal(18.0f, b3x, 2);
        Assert.Equal(-6.0f, b3z, 2);

        // Bridge ④ (South Field Arch Bridge at X=36, Z=37) passes cleanly OVER Meandering Farmland Creek!
        Assert.True(WorldTerrain.IsWaterSurface(36.0f, 37.0f), "Water must flow continuously underneath Bridge ④!");
        Assert.True(WorldTerrain.GetTerrainMeshHeight(36.0f, 37.0f) < WorldTerrain.WaterLevel, "Terrain riverbed under Bridge ④ must stay submerged!");
        var (b4x, b4z) = WorldCollisions.ResolvePosition(36.0f, 37.0f);
        Assert.Equal(36.0f, b4x, 2);
        Assert.Equal(37.0f, b4z, 2);

        // Verify hydrological continuity: NE Plunge Pool -> Bridge ③ -> Main River -> West Lake has zero dry gaps!
        for (float tx = 54f; tx >= -20f; tx -= 2f)
        {
            // Sample along the continuous river curve from NE Plunge Pool to Inner Harbor Bay
            float tz = tx > 20f ? -15.5f + (58f - tx) * 0.25f : -5.8f;
            if (tx < -10f) tz = -8.5f;
            Assert.True(WorldTerrain.IsWaterSurface(tx, tz), $"River must stay hydrologically continuous at ({tx}, {tz})");
        }
    }

    [Fact]
    public void MortalBasinWalledCity_WallsGateFourQuartersAndTerrainHeightsWorkEndToEnd()
    {
        // Expanded basin bounds allow visiting SE bamboo grove & SW mountain stairs
        var (bamX, bamZ) = WorldCollisions.ResolvePosition(54.0f, 52.0f);
        Assert.True(bamX > 50f && bamZ > 48f, $"Expected SE bamboo grove walkable, got ({bamX}, {bamZ})");

        // Grand South Gate (0, -18) is open, while adjacent South City Wall (-12, -18) & (12, -18) blocks
        var (gateX, gateZ) = WorldCollisions.ResolvePosition(0.0f, -18.0f);
        Assert.Equal(0.0f, gateX, 2);
        Assert.Equal(-18.0f, gateZ, 2);

        var (_, wallZ) = WorldCollisions.ResolvePosition(12.0f, -18.0f);
        Assert.True(MathF.Abs(wallZ - (-18.0f)) > 1.2f, $"South city wall must block at (12,-18), got Z={wallZ}");

        // Terrain heightfield rises smoothly on City Plateau, Bridge ① arch, and SW Mountain Stairs
        Assert.True(WorldTerrain.GetGroundHeight(0f, -36f) >= 1.15f);
        Assert.True(WorldTerrain.GetGroundHeight(-16f, -11.3f) > WorldTerrain.GetGroundHeight(-22f, -11.3f) + 0.8f);
        Assert.True(WorldTerrain.GetGroundHeight(-72f, 64f) > WorldTerrain.GetGroundHeight(-24f, 50f) + 5.0f);

        // All major city & farmland buildings must push players cleanly outside their footprints
        foreach (var (bx, bz) in new[]
        {
            (0.0f, -62.0f), (13.0f, -25.5f), (26.0f, -26.0f), (13.0f, -52.0f),
            (-25.0f, -52.0f), (26.0f, -52.0f), (19.5f, -31.5f), (10.5f, -14.2f),
            (39.2f, 16.0f), (15.5f, 20.5f), (60.0f, 48.0f),
        })
        {
            var (rx, rz) = WorldCollisions.ResolvePosition(bx, bz);
            var pushed = MathF.Sqrt((rx - bx) * (rx - bx) + (rz - bz) * (rz - bz));
            Assert.True(pushed > 1.0f, $"Building at ({bx}, {bz}) should block players, pushed={pushed}");
        }

        // Verify all ancient mortal sites & gameplay actions work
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
        FinishMortalWork(world, player, MortalWorkKind.DrawWater);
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

        // Open South Gate plaza should NOT be occluded at default camera yaw
        Assert.False(WorldCollisions.IsCameraOccluded(0.0f, -10.5f, baseYaw));

        // Standing directly north behind the tall 2-story tavern (13.0, -52.0) at (11.5, -56.0)
        // MUST be detected as occluded from the default SE camera angle!
        Assert.True(WorldCollisions.IsCameraOccluded(11.5f, -56.0f, baseYaw));

        // Auto-orbit solver MUST find a clear unobscured camera angle
        var (clearYaw, extraHeight, found) = WorldCollisions.FindBestClearCameraYaw(11.5f, -56.0f, baseYaw);
        Assert.True(found, "Expected smart camera to find an unobstructed angle behind the tavern");
        Assert.False(WorldCollisions.IsCameraOccluded(11.5f, -56.0f, clearYaw, extraHeight));
        Assert.True(MathF.Abs(WorldCollisions.NormalizeAngle(clearYaw - baseYaw)) > 0.2f);
    }

    [Fact]
    public void MountainTrail_TreadsSeatAboveTerrainAndRemainWalkable()
    {
        for (float along = 0f; along < WorldTerrain.MountainTrailLength; along += 0.25f)
        {
            float x = WorldTerrain.MountainTrailStartX - along;
            float z = WorldTerrain.MountainTrailZ(along);
            var (walkX, walkZ) = WorldCollisions.ResolvePosition(x, z);
            Assert.Equal(x, walkX, 3);
            Assert.Equal(z, walkZ, 3);

            foreach (float offset in new[] { -1.3f, 0f, 1.3f })
            {
                float terrain = WorldTerrain.GetTerrainMeshHeight(x, z + offset);
                float feet = WorldTerrain.GetGroundHeight(x, z + offset);
                if (WorldTerrain.MountainTrailFlights.Any(flight => along >= flight.Start && along < flight.End))
                {
                    Assert.Equal(WorldTerrain.MountainTreadHeight((int)along), feet);
                    Assert.InRange(feet - terrain, 0.01f, 0.30f);
                }
                else
                {
                    Assert.Equal(terrain, feet);
                }
            }
        }
    }

    [Fact]
    public void HarborPierDecks_ConnectToQuayAndCoverOnlyTheirFootprints()
    {
        foreach (var pier in WorldTerrain.HarborPiers)
        {
            // Cross the shoreline at ordinary walking increments, then check the deck edge and the water below.
            for (float along = -0.5f; along < pier.Length - WorldCollisions.PlayerRadius; along += 0.125f)
            {
                var (x, z) = pier.At(along, -1.1f); // Leave space for the fishing resident at the shore.
                var (walkX, walkZ) = WorldCollisions.ResolvePosition(x, z);
                Assert.True(MathF.Abs(walkX - x) + MathF.Abs(walkZ - z) < 0.001f,
                    $"Pier at ({pier.ShoreX}, {pier.ShoreZ}) blocked at {along}m: ({x}, {z}) moved to ({walkX}, {walkZ}).");
                if (along >= 0f) Assert.Equal(WorldTerrain.PierDeckY, WorldTerrain.GetGroundHeight(x, z));
            }

            var (deckX, deckZ) = pier.At(pier.Length - 1f);
            Assert.True(WorldTerrain.IsWaterSurface(deckX, deckZ));
            Assert.Equal(WorldTerrain.PierDeckY, WorldTerrain.GetActorHeight(deckX, deckZ, ZoneId.Sanctuary));
            var (waterX, waterZ) = pier.At(pier.Length - 1f, pier.Width * 0.5f + 0.2f);
            Assert.False(WorldTerrain.IsOnPier(waterX, waterZ));
        }
    }

    [Fact]
    public void HarborPeninsulaAndPiers_CollisionsPiersAndGameplayWorkEndToEnd()
    {
        // Main cargo pier (-54.5, -1.0) & south fishing pier (-44.5, 19.5) must be walkable and hit their sites
        var (mpX, mpZ) = WorldCollisions.ResolvePosition(-54.5f, -1.0f);
        Assert.Equal(-54.5f, mpX, 2);
        Assert.Equal(-1.0f, mpZ, 2);
        Assert.Equal("ferry", MortalRules.FindNearestSite(mpX, mpZ)?.Id);

        var (fpX, fpZ) = WorldCollisions.ResolvePosition(-44.5f, 19.5f);
        Assert.Equal(-44.5f, fpX, 2);
        Assert.Equal(19.5f, fpZ, 2);
        Assert.Equal("river_fishing", MortalRules.FindNearestSite(fpX, fpZ)?.Id);

        // Harbor peninsula structures must block player footprints
        foreach (var (bx, bz) in new[]
        {
            (-31.0f, -7.5f), (-42.0f, -7.5f), (-38.0f, 9.5f), (-28.0f, 9.5f),
        })
        {
            var (rx, rz) = WorldCollisions.ResolvePosition(bx, bz);
            var pushed = MathF.Sqrt((rx - bx) * (rx - bx) + (rz - bz) * (rz - bz));
            Assert.True(pushed > 1.0f, $"Harbor structure at ({bx}, {bz}) should block players, pushed={pushed}");
        }

        // Smart camera occlusion must detect standing behind Qingxi Post Station (-31.0, -7.5)
        var baseYaw = MathF.Atan2(8f, 21f);
        Assert.True(WorldCollisions.IsCameraOccluded(-32.2f, -11.0f, baseYaw));
        var (clearYaw, extraH, found) = WorldCollisions.FindBestClearCameraYaw(-32.2f, -11.0f, baseYaw);
        Assert.True(found);
        Assert.False(WorldCollisions.IsCameraOccluded(-32.2f, -11.0f, clearYaw, extraH));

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

        // River fishing at south fishing pier -> cast -> wait -> reel (+2 fish & completes "river_fishing")
        var rf1 = FinishMortalWork(world, player, MortalWorkKind.CastRiver);
        Assert.True(rf1.RiverLineInWater);
        for (int i = 0; i < 100; i++) world.Step(0.05f);
        var rf2 = FinishMortalWork(world, player, MortalWorkKind.ReelRiver);
        Assert.False(rf2.RiverLineInWater);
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

    private static MortalStateView FinishMortalWork(WorldSimulation world, ActorState player, MortalWorkKind kind)
    {
        var site = MortalWork.GetSite(kind);
        var (x, z) = WorldCollisions.ResolvePosition(site.X, site.Z);
        player.X = x;
        player.Z = z;
        var (siteId, action) = MortalWork.GetAction(kind);
        var (view, error) = world.HandleMortalAction(player.Id, siteId, action);
        Assert.True(view?.Work == kind, error);
        for (var i = 0; i < 600; i++)
        {
            world.Step(0.05f);
            view = world.GetMortalView(player.Id)!;
            if (view.Work == MortalWorkKind.None) return view;
        }
        throw new TimeoutException($"{kind} did not finish.");
    }
}
