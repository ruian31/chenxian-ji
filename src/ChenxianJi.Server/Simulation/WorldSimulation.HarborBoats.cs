using System.Numerics;
using ChenxianJi.Core;

namespace ChenxianJi.Server;

public sealed partial class ActorState
{
    internal byte BoardedBoatId { get; set; }
    internal Vector2 BoatBoardingPosition { get; set; }
}

public sealed partial class WorldSimulation
{
    private static void InteractWithHarborBoat(ActorState actor)
    {
        if (actor.Zone != ZoneId.Sanctuary || actor.Hp <= 0) return;

        if (actor.BoardedBoatId != 0)
        {
            var returnPoint = actor.BoatBoardingPosition;
            (actor.X, actor.Z) = WorldCollisions.ResolvePosition(returnPoint.X, returnPoint.Y, actor.Zone);
            actor.BoardedBoatId = 0;
        }
        else
        {
            var boat = HarborBoats.FindForBoarding(actor.X, actor.Z);
            if (boat is null) return;

            actor.BoardedBoatId = boat.Id;
            actor.BoatBoardingPosition = new Vector2(actor.X, actor.Z);
            var deck = boat.DeckPosition;
            (actor.X, actor.Z) = (deck.X, deck.Y);
            actor.AttackTimer = 0f;
            actor.DodgeTimer = 0f;
            if (actor.IsFlying)
            {
                actor.IsFlying = false;
                actor.CombatStateDirty = true;
            }
        }

        actor.Stage = ActorStage.Idle;
        actor.InteractCooldown = 0.3f;
        CancelPlayerPath(actor);
    }
}
