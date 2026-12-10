using System.Numerics;
using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class LinanVenueTests
{
    [Fact]
    public void VenueEntrances_AreDryReachableAndSelectTheIntendedSite()
    {
        var pathfinder = new WorldPathfinder(ZoneId.Sanctuary);
        foreach (var venue in LinanVenues.All)
        {
            var site = venue.Site;
            Assert.False(WorldTerrain.IsWaterSurface(site.X, site.Z), site.Name);
            Assert.Equal((site.X, site.Z), WorldCollisions.ResolvePosition(site.X, site.Z));
            Assert.Equal(site.Id, MortalRules.FindNearestSite(site.X, site.Z)?.Id);
            var path = pathfinder.FindPath(new Vector2(0f, -12.8f), new Vector2(site.X, site.Z), []);
            Assert.True(path is { Count: > 0 }, site.Name);
            Assert.Equal(new Vector2(site.X, site.Z), path!.Last());
        }
    }

    [Fact]
    public void GardenAndPasture_WaitForProduceAndAllowOneCollectionPerCycle()
    {
        var random = new Random(1);
        var state = new MortalState { Rice = 1 };
        var garden = LinanVenues.Garden.Site.Id;
        var pasture = LinanVenues.Pasture.Site.Id;

        Assert.True(MortalRules.Act(state, garden, "sow-vegetables", 0, random).Ok);
        Assert.False(MortalRules.Act(state, garden, "sow-vegetables", 1, random).Ok);
        Assert.False(MortalRules.Act(state, garden, "harvest-vegetables", 11.9, random).Ok);
        Assert.Equal(0, state.ToView(12).VegetablesReadyInSec);
        Assert.True(MortalRules.Act(state, garden, "harvest-vegetables", 12, random).Ok);
        Assert.False(MortalRules.Act(state, garden, "harvest-vegetables", 12, random).Ok);
        Assert.Equal(2, state.Vegetables);
        Assert.Null(state.ToView(12).VegetablesReadyInSec);

        Assert.True(MortalRules.Act(state, pasture, "feed", 0, random).Ok);
        Assert.Equal(0, state.Rice);
        Assert.False(MortalRules.Act(state, pasture, "feed", 1, random).Ok);
        Assert.False(MortalRules.Act(state, pasture, "collect-eggs", 7.9, random).Ok);
        var ready = state.ToView(8);
        var packet = WirePacket.Encode(WirePacket.TypeMortalState, ready);
        var (_, body) = WirePacket.Split(packet);
        Assert.Equal(0, WirePacket.Decode<MortalStateView>(body)!.EggsReadyInSec);
        Assert.True(MortalRules.Act(state, pasture, "collect-eggs", 8, random).Ok);
        Assert.False(MortalRules.Act(state, pasture, "collect-eggs", 8, random).Ok);
        Assert.Equal(1, state.Eggs);
        Assert.False(MortalRules.Act(state, pasture, "feed", 8, random).Ok);
    }

    [Fact]
    public void GeneralStore_TradesGoodsFromOtherVenues()
    {
        var random = new Random(2);
        var state = new MortalState { Coins = 2, Vegetables = 2, Eggs = 1 };
        var store = LinanVenues.GeneralStore.Site.Id;

        Assert.True(MortalRules.Act(state, LinanVenues.Woodlot.Site.Id, "split-firewood", 0, random).Ok);
        Assert.True(MortalRules.Act(state, LinanVenues.DyeWorks.Site.Id, "weave-and-dye", 0, random).Ok);
        Assert.False(MortalRules.Act(state, LinanVenues.Academy.Site.Id, "sell-cloth", 0, random).Ok);
        foreach (string goods in new[] { "vegetables", "eggs", "firewood", "cloth" })
            Assert.True(MortalRules.Act(state, store, $"sell-{goods}", 0, random).Ok);
        Assert.False(MortalRules.Act(state, store, "sell-firewood", 0, random).Ok);
        Assert.Equal(16, state.Coins);
        Assert.Equal(1, state.Vegetables);
        Assert.Equal(0, state.Eggs);
        Assert.Equal(0, state.Firewood);
        Assert.Equal(0, state.DyedCloth);
        Assert.True(MortalRules.Act(state, store, "buy", 0, random).Ok);
        Assert.Equal(3, state.Seeds);
        Assert.Equal(12, state.Coins);
    }

    [Fact]
    public void Server_VenuesRequireAnAliveGroundedPlayerAtTheEntrance()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("青禾");
        var inn = LinanVenues.Inn.Site;
        var coins = player.Mortal.Coins;
        player.Hp = 1;
        Assert.Contains("靠近", world.HandleMortalAction(player.Id, inn.Id, "stay").Notice);

        player.X = inn.X;
        player.Z = inn.Z;
        player.Zone = ZoneId.Wilds;
        Assert.Contains("靠近", world.HandleMortalAction(player.Id, inn.Id, "stay").Notice);
        player.Zone = ZoneId.Sanctuary;
        player.IsFlying = true;
        Assert.Contains("靠近", world.HandleMortalAction(player.Id, inn.Id, "stay").Notice);
        Assert.Equal(1f, player.Hp);
        Assert.Equal(coins, player.Mortal.Coins);

        player.IsFlying = false;
        Assert.Contains("气血已回满", world.HandleMortalAction(player.Id, inn.Id, "stay").Notice);
        Assert.Equal(player.MaxHp, player.Hp);
        Assert.Equal(coins - 5, player.Mortal.Coins);
    }

    [Fact]
    public void Watermill_CountsForTheExistingMillingTask()
    {
        var state = new MortalState { Rice = 1 };
        var coins = state.Coins;
        var result = MortalRules.Act(state, LinanVenues.Watermill.Site.Id, "grind", 0, new Random(3));
        Assert.True(result.Ok);
        Assert.Equal(0, state.Rice);
        Assert.Equal(coins + MortalRules.MilledRicePrice, state.Coins);
        Assert.Contains("mill", state.CompletedTasks);
    }
}
