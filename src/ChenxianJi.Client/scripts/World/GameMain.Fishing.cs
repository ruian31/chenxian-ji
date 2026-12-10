using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class GameMain
{
    private void UpdateFishingVisuals(ActorSnapshot? player)
    {
        var state = _net.LatestMortal;
        bool liftingPondLine = player is { Work: MortalWorkKind.ReelPond, WorkProgress: > 0.27f };
        bool liftingRiverLine = player is { Work: MortalWorkKind.ReelRiver, WorkProgress: > 0.27f };
        AnimateFloat(_sanctuary.FishingFloat, _sanctuary.FishingRipple, _sanctuary.FloatRestPos,
            state.LineInWater && !liftingPondLine, state.BiteRemainingSec);
        AnimateFloat(_sanctuary.RiverFishingFloat, _sanctuary.RiverFishingRipple, _sanctuary.RiverFloatRestPos,
            state.RiverLineInWater && !liftingRiverLine, state.RiverBiteRemainingSec);
    }

    private void AnimateFloat(Node3D bobber, MeshInstance3D ripple, Vector3 rest, bool visible, int biteRemaining)
    {
        bobber.Visible = ripple.Visible = visible;
        if (!visible) return;

        bool hooked = biteRemaining == 0;
        float wave = Mathf.Sin(_animTime * (hooked ? 10f : 3.3f));
        float dip = hooked ? -0.10f * (0.5f + wave * 0.5f) : 0.04f * wave;
        bobber.Position = rest + Vector3.Up * dip;
        ripple.Scale = Vector3.One * (0.55f + (_animTime * (hooked ? 1.25f : 0.52f) % 1f) * 1.45f);
    }
}
