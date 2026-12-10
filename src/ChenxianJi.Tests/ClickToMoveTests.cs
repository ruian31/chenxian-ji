using System.Numerics;
using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class ClickToMoveTests
{
    [Theory]
    [InlineData(8f, -14f, 8f, -23f, false, 15f)]
    [InlineData(9f, -12f, 9f, 1f, true, 26f)]
    public void MoveDestination_TakesShortRouteThroughGateOrOverBridge(
        float startX, float startZ, float goalX, float goalZ, bool crossesRiver, float maxLength)
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("阿尘");
        player.X = startX;
        player.Z = startZ;
        var goal = new Vector2(goalX, goalZ);
        var click = new ClientInputMessage { Destination = new MoveDestination(goalX, goalZ, player.Zone) };
        var (_, body) = WirePacket.Split(WirePacket.Encode(WirePacket.TypeInput, click));
        world.QueueInput(player.Id, WirePacket.Decode<ClientInputMessage>(body)!);

        var previous = new Vector2(startX, startZ);
        var distance = 0f;
        var usedCrossing = false;
        for (int tick = 0; tick < 300; tick++)
        {
            // Ordinary aim updates must leave the one-shot destination active.
            world.QueueInput(player.Id, new ClientInputMessage());
            world.Step(1f / 30f);
            var position = new Vector2(player.X, player.Z);
            distance += Vector2.Distance(previous, position);
            previous = position;

            if (crossesRiver && WorldTerrain.IsWaterSurface(position.X, position.Y))
            {
                Assert.True(WorldTerrain.IsOnBridge(position.X, position.Y));
                usedCrossing = true;
            }
            else if (!crossesRiver && MathF.Abs(position.Y + 18f) < 1.4f)
            {
                Assert.InRange(position.X, -3.79f, 3.79f);
                usedCrossing = true;
            }
        }

        Assert.True(usedCrossing);
        Assert.InRange(Vector2.Distance(previous, goal), 0f, 0.02f);
        Assert.InRange(distance, Vector2.Distance(new Vector2(startX, startZ), goal), maxLength);
        Assert.Equal(ActorStage.Idle, player.Stage);
    }

    [Fact]
    public void MoveDestination_RejectsWaterAndLetsNewClickOrKeyboardTakeOver()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("阿尘");
        var start = new Vector2(player.X, player.Z);
        void Click(float x, float z) => world.QueueInput(player.Id, new ClientInputMessage
        {
            Destination = new MoveDestination(x, z, player.Zone),
        });

        Click(6f, -12.8f);
        Click(0f, -5.5f);
        world.Step(1f / 30f);
        Assert.Equal(start, new Vector2(player.X, player.Z));

        Click(6f, -12.8f);
        world.Step(1f / 30f);
        Assert.True(player.X > start.X);
        Click(-5f, -12.8f);
        for (int i = 0; i < 15; i++) world.Step(1f / 30f);
        Assert.True(player.X < start.X);

        world.QueueInput(player.Id, new ClientInputMessage { MoveX = 1f });
        world.Step(1f / 30f);
        world.QueueInput(player.Id, new ClientInputMessage());
        var manualPosition = new Vector2(player.X, player.Z);
        for (int i = 0; i < 60; i++) world.Step(1f / 30f);
        Assert.Equal(manualPosition, new Vector2(player.X, player.Z));
    }

    [Fact]
    public void WildsPathfinder_RoutesAroundLivingObstacleAndKeepsExactGoal()
    {
        var pathfinder = new WorldPathfinder(ZoneId.Wilds);
        var start = new Vector2(-3.3f, 0f);
        var goal = new Vector2(3.15f, 0f);
        var obstacle = new CircleCollider2D(0f, 0f, 1f);
        Assert.Equal(goal, Assert.Single(pathfinder.FindPath(start, goal, [])!));

        var path = pathfinder.FindPath(start, goal, [obstacle]);
        Assert.NotNull(path);
        Assert.True(path.Count > 1);
        var position = start;
        foreach (var waypoint in path)
        {
            for (int i = 0; i <= 100; i++)
                Assert.True(Vector2.Lerp(position, waypoint, i / 100f).Length() >= 1.419f);
            position = waypoint;
        }
        Assert.Equal(goal, position);
    }
}
