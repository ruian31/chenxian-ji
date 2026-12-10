using ChenxianJi.Core;
using ChenxianJi.Server;
using Xunit;

namespace ChenxianJi.Tests;

public sealed class MortalWorkTests
{
    [Theory]
    [InlineData(MortalWorkKind.PlantRice)]
    [InlineData(MortalWorkKind.HarvestRice)]
    public void FieldWorkChangesOneClumpPerStrokeAndResumesAfterMoving(MortalWorkKind kind)
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("禾生");
        player.X = MortalWork.Farm.X;
        player.Z = MortalWork.Farm.Z + 2.7f;
        bool harvesting = kind == MortalWorkKind.HarvestRice;
        if (harvesting)
        {
            player.Mortal.Planted = true;
            player.Mortal.RipeAtSec = 0.01;
            world.Step(0.05f);
        }
        var (site, action) = MortalWork.GetAction(kind);
        world.HandleMortalAction(player.Id, site, action);
        var firstPose = AdvanceToPose(world, player, kind);
        var (stand, _) = MortalWork.GetWorkPosition(kind, 0);
        Assert.InRange(MathF.Abs(stand.X - firstPose.X), 0f, 0.05f);
        Assert.InRange(MathF.Abs(stand.Y - firstPose.Z), 0f, 0.05f);
        Assert.Equal(0, player.Mortal.FarmWorkProgress);
        Assert.Equal(0, player.Mortal.Rice);

        // A duplicate button request during the stroke leaves it running.
        world.HandleMortalAction(player.Id, site, action);
        for (int tick = 0; tick < 45 && player.Mortal.FarmWorkProgress == 0; tick++)
            world.Step(1f / 30f);
        Assert.Equal(1, player.Mortal.FarmWorkProgress);
        Assert.Equal(0, player.Mortal.Rice);
        Assert.Equal(2, player.Mortal.Seeds);

        world.QueueInput(player.Id, new ClientInputMessage { MoveX = 1f });
        world.Step(1f / 30f);
        Assert.Equal(MortalWorkKind.None, world.GetMortalView(player.Id)!.Work);
        Assert.Equal(1, player.Mortal.FarmWorkProgress);
        world.QueueInput(player.Id, new ClientInputMessage());

        world.HandleMortalAction(player.Id, site, action);
        var resumedPose = AdvanceToPose(world, player, kind);
        (stand, _) = MortalWork.GetWorkPosition(kind, 1);
        Assert.InRange(MathF.Abs(stand.X - resumedPose.X), 0f, 0.05f);
        Assert.InRange(MathF.Abs(stand.Y - resumedPose.Z), 0f, 0.05f);
        for (int tick = 0; tick < 900 && world.GetMortalView(player.Id)!.Work != MortalWorkKind.None; tick++)
            world.Step(1f / 30f);
        var view = world.GetMortalView(player.Id)!;
        Assert.Equal(MortalWorkKind.None, view.Work);
        Assert.Equal(0, view.FarmWorkProgress);
        Assert.Equal(harvesting ? PlotStage.Empty : PlotStage.Dry, view.Plot);
        Assert.Equal(harvesting ? 3 : 0, view.Rice);
        Assert.Equal(harvesting ? 3 : 1, view.Seeds);
    }

    [Fact]
    public void WellRequiresProximityAndRestoresHealthOnlyAfterWork()
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("汲泉");
        player.Hp = 35;
        Assert.Equal(MortalWorkKind.None, world.HandleMortalAction(player.Id, "well", "draw-water").View!.Work);
        player.X = MortalWork.Well.X + 2.4f;
        player.Z = MortalWork.Well.Z;
        world.HandleMortalAction(player.Id, "well", "draw-water");
        AdvanceToPose(world, player, MortalWorkKind.DrawWater);
        Assert.Equal(35, player.Hp);

        world.QueueInput(player.Id, new ClientInputMessage { StopMoving = true });
        for (int i = 0; i < 90; i++) world.Step(1f / 30f);
        Assert.Equal(player.MaxHp, player.Hp);
        Assert.Equal(MortalWorkKind.None, world.GetMortalView(player.Id)!.Work);
    }

    [Theory]
    [InlineData("fishing", MortalWorkKind.CastPond, MortalWorkKind.ReelPond, MortalWorkKind.FishPond, 1)]
    [InlineData("river_fishing", MortalWorkKind.CastRiver, MortalWorkKind.ReelRiver, MortalWorkKind.FishRiver, 2)]
    public void FishingCastsWaitsAndCreditsCatchAfterReeling(
        string site, MortalWorkKind cast, MortalWorkKind reel, MortalWorkKind hold, int catchCount)
    {
        var world = new WorldSimulation();
        var player = world.AddPlayer("渔舟");
        var (stand, _) = MortalWork.GetWorkPosition(cast, 0);
        player.X = stand.X;
        player.Z = stand.Y;
        world.HandleMortalAction(player.Id, site, "cast");
        AdvanceToPose(world, player, cast);
        Assert.Equal(0d, player.Mortal.BiteAtSec + player.Mortal.RiverBiteAtSec);

        AdvanceToPose(world, player, hold);
        Assert.Equal(MortalWorkKind.None, world.HandleMortalAction(player.Id, site, "reel").View!.Work);
        for (int i = 0; i < 140; i++) world.Step(1f / 30f);
        world.HandleMortalAction(player.Id, site, "reel");
        AdvanceToPose(world, player, reel);
        Assert.Equal(0, player.Mortal.Fish);

        for (int i = 0; i < 46; i++) world.Step(1f / 30f);
        Assert.Equal(catchCount, player.Mortal.Fish);
        Assert.Equal(0d, player.Mortal.BiteAtSec + player.Mortal.RiverBiteAtSec);
    }

    private static ActorSnapshot AdvanceToPose(WorldSimulation world, ActorState player, MortalWorkKind kind)
    {
        for (int i = 0; i < 150; i++)
        {
            var actor = world.Step(1f / 30f).Actors.Single(actor => actor.Id == player.Id);
            if (actor.Work == kind) return actor;
        }
        throw new TimeoutException($"Player did not reach {kind} pose.");
    }
}
