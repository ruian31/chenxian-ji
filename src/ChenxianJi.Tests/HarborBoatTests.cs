using System.Numerics;
using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class HarborBoatTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void HullStopsSwimmingAndRoutesClicksAroundTheBoat(byte boatId)
    {
        var boat = HarborBoats.All.Single(boat => boat.Id == boatId);
        var side = boat.Model.LengthAlongZ
            ? new Vector2(MathF.Cos(boat.Yaw), -MathF.Sin(boat.Yaw))
            : new Vector2(MathF.Sin(boat.Yaw), MathF.Cos(boat.Yaw));
        var start = boat.Center + side * 3f;
        var goal = boat.Center - side * 3f;
        var world = new WorldSimulation();
        var player = world.AddPlayer("阿尘");
        (player.X, player.Z) = (start.X, start.Y);
        var input = new ClientInputMessage { MoveX = -side.X, MoveZ = -side.Y };
        world.QueueInput(player.Id, input);
        for (int tick = 0; tick < 60; tick++) world.Step(1f / 30f);

        var position = new Vector2(player.X, player.Z);
        var hullClearance = boat.Model.HalfBeam * boat.Scale + WorldCollisions.PlayerRadius;
        Assert.InRange(Vector2.Dot(position - boat.Center, side), hullClearance - 0.01f, hullClearance + 0.01f);
        Assert.Equal(boat, HarborBoats.FindForBoarding(player.X, player.Z));

        var pathfinder = new WorldPathfinder(player.Zone);
        Assert.Null(pathfinder.FindPath(start, boat.Center, []));
        var path = pathfinder.FindPath(start, goal, []);
        Assert.NotNull(path);
        Assert.True(path.Count > 1);
        Assert.Equal(goal, path.Last());
    }

    [Fact]
    public void BoatInteractionBoardsFromPierAndReturnsToTheSameSpot()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("阿尘");
        void Interact()
        {
            world.QueueInput(player.Id, new ClientInputMessage { Action = ActionKind.InteractBoat });
            world.Step(1f / 30f);
        }

        Interact();
        Assert.Equal(0, player.ToSnapshot(0f).BoardedBoatId);

        var boardingSpot = new Vector2(-55.4f, -9.7f);
        Assert.True(WorldTerrain.IsOnPier(boardingSpot.X, boardingSpot.Y));
        (player.X, player.Z) = (boardingSpot.X, boardingSpot.Y);
        var boat = Assert.IsType<HarborBoat>(HarborBoats.FindForBoarding(player.X, player.Z));
        Assert.Equal("canopy_boat", boat.Model.Asset);
        Interact();

        var snapshot = world.BuildSnapshotForZone(player.Zone);
        var (_, body) = WirePacket.Split(WirePacket.Encode(WirePacket.TypeSnapshot, snapshot));
        var passenger = WirePacket.Decode<WorldSnapshotMessage>(body)!.Actors.Single(actor => actor.Id == player.Id);
        Assert.Equal(boat.Id, passenger.BoardedBoatId);
        Assert.Equal(boat.DeckPosition, new Vector2(player.X, player.Z));

        world.QueueInput(player.Id, new ClientInputMessage { MoveX = 1, Action = ActionKind.Dodge });
        world.Step(1f / 30f);
        world.QueueInput(player.Id, new ClientInputMessage { Destination = new(-55.4f, -7.8f, player.Zone) });
        for (int tick = 0; tick < 12; tick++) world.Step(1f / 30f);
        Assert.Equal(0f, player.DodgeTimer);
        Assert.Equal(boat.DeckPosition, new Vector2(player.X, player.Z));

        Interact();
        Assert.Equal(0, player.ToSnapshot(0f).BoardedBoatId);
        Assert.Equal(boardingSpot, new Vector2(player.X, player.Z));

        for (int tick = 0; tick < 12; tick++) world.Step(1f / 30f);
        Assert.Equal(boardingSpot, new Vector2(player.X, player.Z));
        Interact();
        Assert.Equal(boat.Id, player.ToSnapshot(0f).BoardedBoatId);
        world.SwitchPlayerZone(player);
        Assert.Equal(ZoneId.Wilds, player.Zone);
        Assert.Equal(0, player.ToSnapshot(0f).BoardedBoatId);
    }
}
