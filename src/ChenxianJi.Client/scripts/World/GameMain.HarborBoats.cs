using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class GameMain
{
    private bool _nearbyBoatInteract;

    private void AnimateHarborBoats()
    {
        foreach (var (boat, node) in _sanctuary.FloatingBoats.Values)
        {
            var phase = boat.WavePhase;
            var bob = MathF.Sin(_animTime * 1.35f + phase) * 0.055f;
            var roll = MathF.Sin(_animTime * 1.05f + phase + 0.7f) * 0.024f;
            var pitch = MathF.Cos(_animTime * 0.85f + phase) * 0.015f;
            node.Position = new Vector3(boat.Center.X, HarborBoats.BaseY + bob, boat.Center.Y);
            node.Rotation = new Vector3(pitch, boat.Yaw, roll);
        }
    }

    private Vector3 GetActorPosition(ActorSnapshot actor)
    {
        if (_sanctuary.FloatingBoats.TryGetValue(actor.BoardedBoatId, out var visual))
        {
            var deck = visual.Boat.Model.DeckPoint;
            return visual.Node.ToGlobal(new Vector3(deck.X, deck.Y, deck.Z));
        }

        var height = WorldTerrain.GetActorHeight(actor.X, actor.Z, actor.Zone, actor.IsFlying);
        return new Vector3(actor.X, height, actor.Z);
    }

    private bool TryShowBoatPrompt(ActorSnapshot actor)
    {
        var boarded = _sanctuary.FloatingBoats.TryGetValue(actor.BoardedBoatId, out var visual);
        var boat = boarded
            ? visual.Boat
            : HarborBoats.FindForBoarding(actor.X, actor.Z);
        _nearbyBoatInteract = boat is not null;
        if (boat is null) return false;

        _nearbySiteId = "";
        _nearbyIsNorthAltar = false;
        _nearbyIsZonePortal = false;
        _promptLabel.Text = boarded ? $"[ 按 F ]  离开{boat.Model.Name}" : $"[ 按 F ]  登上{boat.Model.Name}";
        _promptLabel.Visible = true;
        if (_mortalPanel.Visible) _mortalPanel.Close();
        return true;
    }
}
