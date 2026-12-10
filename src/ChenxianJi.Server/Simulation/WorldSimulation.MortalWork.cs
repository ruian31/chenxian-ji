using System.Numerics;
using ChenxianJi.Core;

namespace ChenxianJi.Server;

internal sealed class MortalWorkOrder(MortalWorkKind kind, int step)
{
    public MortalWorkKind Kind { get; } = kind;
    public int Step { get; set; } = step;
    public double? PoseStartedAt { get; set; }

    public float PoseProgress(double nowSec) => PoseStartedAt is { } start
        ? Math.Clamp((float)(nowSec - start) / MortalWork.PoseSeconds(Kind), 0f, 1f)
        : 0f;
}

public sealed partial class ActorState
{
    internal MortalWorkOrder? MortalWorkOrder { get; set; }
    internal string? MortalUpdateMessage { get; set; }

    internal MortalStateView ToMortalView(double nowSec, string message)
    {
        var view = Mortal.ToView(nowSec, message);
        view.Work = MortalWorkOrder?.Kind ?? MortalWorkKind.None;
        return view;
    }

    private MortalWorkKind GetMortalWorkPose()
    {
        if (MortalWorkOrder is { } work) return work.PoseStartedAt is null ? MortalWorkKind.None : work.Kind;
        if (Zone != ZoneId.Sanctuary || Hp <= 0 || Stage != ActorStage.Idle || IsFlying || DodgeTimer > 0f || AttackTimer > 0f)
            return MortalWorkKind.None;
        if (Mortal.BiteAtSec > 0 && IsAtFishingSpot(MortalWorkKind.FishPond)) return MortalWorkKind.FishPond;
        if (Mortal.RiverBiteAtSec > 0 && IsAtFishingSpot(MortalWorkKind.FishRiver)) return MortalWorkKind.FishRiver;
        return MortalWorkKind.None;
    }

    private bool IsAtFishingSpot(MortalWorkKind kind)
    {
        var (stand, _) = MortalWork.GetWorkPosition(kind, 0);
        return Vector2.DistanceSquared(stand, new Vector2(X, Z)) <= 0.10f * 0.10f;
    }
}

public sealed partial class WorldSimulation
{
    private (MortalStateView View, string Notice) StartMortalWork(ActorState actor, MortalWorkKind kind)
    {
        var site = MortalWork.GetSite(kind);
        string? error;
        if (actor.IsBot || actor.Hp <= 0 || actor.IsFlying || actor.DodgeTimer > 0f
            || actor.Zone != ZoneId.Sanctuary || !CombatRules.IsNear(actor.X, actor.Z, site.X, site.Z, site.Radius))
        {
            error = $"请在地面靠近{site.Name}后再动手。";
        }
        else if (kind == MortalWorkKind.DrawWater && _actors.Values.Any(other => other.MortalWorkOrder?.Kind == kind))
        {
            error = "有人正在打水，请稍等片刻。";
        }
        else
        {
            error = MortalWork.GetRequirementError(actor.Mortal, kind, _nowSec);
        }

        if (error is not null) return (actor.ToMortalView(_nowSec, error), error);

        // A new request takes over any ongoing click-to-move route.
        var step = MortalWork.IsPerClump(kind) ? actor.Mortal.FarmWorkProgress : 0;
        var order = new MortalWorkOrder(kind, step);
        if (!WalkToMortalWorkPosition(actor, order))
        {
            const string blocked = "走不到作业位置，请换个方向再试。";
            return (actor.ToMortalView(_nowSec, blocked), blocked);
        }

        actor.MortalUpdateMessage = null;
        actor.MortalWorkOrder = order;
        return (actor.ToMortalView(_nowSec, ""), "");
    }

    private bool WalkToMortalWorkPosition(ActorState actor, MortalWorkOrder order)
    {
        var (stand, _) = MortalWork.GetWorkPosition(order.Kind, order.Step);
        StartPlayerPath(actor, stand);
        return actor.MovePath is { Count: > 0 };
    }

    private bool UpdateMortalWork(ActorState actor)
    {
        if (actor.MortalWorkOrder is not { } order) return false;
        if (actor.Hp <= 0 || actor.Zone != ZoneId.Sanctuary || actor.IsFlying || actor.DodgeTimer > 0f
            || actor.PendingActions.Count > 0)
        {
            CancelMortalWork(actor, "作业已中断。");
            return false;
        }

        var (stand, face) = MortalWork.GetWorkPosition(order.Kind, order.Step);
        var position = new Vector2(actor.X, actor.Z);
        if (Vector2.DistanceSquared(position, stand) > 0.04f * 0.04f)
        {
            if (actor.MovePath is null) CancelMortalWork(actor, "走不到作业位置，请换个方向再试。");
            return false;
        }

        var facing = Vector2.Normalize(face - position);
        actor.FacingX = facing.X;
        actor.FacingZ = facing.Y;
        actor.Stage = ActorStage.Idle;
        CancelPlayerPath(actor);
        order.PoseStartedAt ??= _nowSec;
        if (order.PoseProgress(_nowSec) < 1f) return true;

        order.Step++;
        if (MortalWork.IsPerClump(order.Kind) && order.Step < MortalWork.RiceClumpCount)
        {
            // Each completed stroke persists, so moving away leaves a resumable plot.
            actor.Mortal.FarmWorkProgress = order.Step;
            actor.MortalUpdateMessage = "";
            order.PoseStartedAt = null;
            if (!WalkToMortalWorkPosition(actor, order))
                CancelMortalWork(actor, "走不到下一株，请换个方向再试。");
        }
        else
        {
            actor.MortalWorkOrder = null;
            var (siteId, action) = MortalWork.GetAction(order.Kind);
            actor.MortalUpdateMessage = ResolveMortalAction(actor, siteId, action);
        }

        return true;
    }

    private static void CancelMortalWork(ActorState actor, string message)
    {
        actor.MortalWorkOrder = null;
        actor.MortalUpdateMessage = message;
        CancelPlayerPath(actor);
    }
}
