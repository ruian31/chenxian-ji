using System.Diagnostics;
using System.Runtime.InteropServices;
using ChenxianJi.Core;
using LiteNetLib;

namespace ChenxianJi.Server;

public static class Program
{
    public static void Main(string[] args)
    {
        var port = args.Length > 0 && int.TryParse(args[0], out var parsed) ? parsed : 7777;
        var world = new WorldSimulation();
        var peerToActor = new Dictionary<int, int>();
        var peerMap = new Dictionary<int, NetPeer>();

        var listener = new EventBasedNetListener();
        var server = new NetManager(listener)
        {
            AutoRecycle = true,
            UpdateTime = 15,
        };

        void SendMortalState(NetPeer peer, int actorId, string msg = "")
        {
            var view = world.GetMortalView(actorId, msg);
            if (view is null) return;
            peer.Send(WirePacket.Encode(WirePacket.TypeMortalState, view), DeliveryMethod.ReliableOrdered);
        }

        void SendCombatState(NetPeer peer, int actorId)
        {
            var state = world.GetCombatState(actorId);
            if (state is null) return;
            peer.Send(WirePacket.Encode(WirePacket.TypeCombatState, state), DeliveryMethod.ReliableOrdered);
        }

        static void SendPeerSnapshotSafe(NetPeer peer, byte[] payload)
        {
            var maxUnreliable = peer.GetMaxSinglePacketSize(DeliveryMethod.Unreliable);
            var method = payload.Length <= maxUnreliable
                ? DeliveryMethod.Unreliable
                : DeliveryMethod.ReliableOrdered;
            peer.Send(payload, method);
        }

        listener.ConnectionRequestEvent += request => request.AcceptIfKey("chenxian-ji-v1");

        listener.PeerConnectedEvent += peer =>
        {
            peerMap[peer.Id] = peer;
            Console.WriteLine($"[连接] 玩家端接入: {peer.Address}:{peer.Port} (PeerId={peer.Id})");
        };

        listener.NetworkReceiveEvent += (peer, reader, _, _) =>
        {
            var raw = reader.GetRemainingBytes();
            var (type, body) = WirePacket.Split(raw);

            if (type == WirePacket.TypeJoin)
            {
                var join = WirePacket.Decode<ClientJoinMessage>(body) ?? new ClientJoinMessage();
                if (!peerToActor.TryGetValue(peer.Id, out var actorId))
                {
                    var actor = world.AddPlayer(join.Name);
                    actorId = actor.Id;
                    peerToActor[peer.Id] = actorId;
                    Console.WriteLine($"[入世] {actor.Name} (ActorId={actorId}) 进入尘仙山门");
                }
                var actorState = world.GetActor(actorId);
                var zoneName = CombatRules.ZoneDisplayName(actorState?.Zone ?? ZoneId.Sanctuary);
                var welcome = WirePacket.Encode(WirePacket.TypeWelcome, new ServerWelcomeMessage
                {
                    PlayerId = actorId,
                    ZoneName = zoneName,
                });
                peer.Send(welcome, DeliveryMethod.ReliableOrdered);
                peer.Send(WirePacket.Encode(WirePacket.TypeNotice, new ServerNoticeMessage { Text = world.CurrentNotice }), DeliveryMethod.ReliableOrdered);
                SendMortalState(peer, actorId);
                SendCombatState(peer, actorId);
            }
            else if (type == WirePacket.TypeInput && peerToActor.TryGetValue(peer.Id, out var actorId))
            {
                var input = WirePacket.Decode<ClientInputMessage>(body);
                if (input is not null)
                {
                    world.QueueInput(actorId, input);
                }
            }
            else if (type == WirePacket.TypeMortalAction && peerToActor.TryGetValue(peer.Id, out var mActorId))
            {
                var req = WirePacket.Decode<ClientMortalActionMessage>(body);
                if (req is not null)
                {
                    var (view, msg) = world.HandleMortalAction(mActorId, req.SiteId, req.Action);
                    if (view is not null)
                    {
                        peer.Send(WirePacket.Encode(WirePacket.TypeMortalState, view), DeliveryMethod.ReliableOrdered);
                    }
                    if (!string.IsNullOrEmpty(msg))
                    {
                        peer.Send(WirePacket.Encode(WirePacket.TypeNotice, new ServerNoticeMessage { Text = msg }), DeliveryMethod.ReliableOrdered);
                    }
                }
            }
        };

        listener.PeerDisconnectedEvent += (peer, info) =>
        {
            peerMap.Remove(peer.Id);
            if (peerToActor.Remove(peer.Id, out var actorId))
            {
                world.RemovePlayer(actorId);
                Console.WriteLine($"[离开] PeerId={peer.Id} ActorId={actorId} ({info.Reason})");
            }
        };

        if (!server.Start(port))
        {
            Console.Error.WriteLine($"无法监听 UDP 端口 {port}，请检查端口是否被占用。");
            Environment.Exit(1);
        }

        Console.WriteLine("=========================================");
        Console.WriteLine("  《尘仙纪》本地联机权威服务端 已启动");
        Console.WriteLine($"  监听地址: 127.0.0.1:{port} (UDP 30Hz)");
        Console.WriteLine("  已载入：尘仙山门 + 幽翠灵林（17 种妖兽）");
        Console.WriteLine("  按 Ctrl+C 退出");
        Console.WriteLine("=========================================");

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };
        using var sigTerm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, ctx =>
        {
            ctx.Cancel = true;
            cts.Cancel();
        });

        const float tickDt = 1f / 30f;
        var sw = Stopwatch.StartNew();
        var nextTick = sw.Elapsed.TotalSeconds;
        var nextMortalRefresh = 0.0;
        var nextCombatRefresh = 0.0;

        while (!cts.IsCancellationRequested)
        {
            server.PollEvents();
            var now = sw.Elapsed.TotalSeconds;
            if (now >= nextTick)
            {
                nextTick = Math.Max(nextTick + tickDt, now);
                world.Step(tickDt);
                if (server.ConnectedPeersCount > 0)
                {
                    // Encode snapshots lazily per occupied zone
                    byte[]? sanctuaryBytes = null;
                    byte[]? wildsBytes = null;

                    foreach (var (peerId, actorId) in peerToActor)
                    {
                        if (!peerMap.TryGetValue(peerId, out var peer)) continue;
                        var actor = world.GetActor(actorId);
                        if (actor is null) continue;

                        if (actor.Zone == ZoneId.Wilds)
                        {
                            wildsBytes ??= WirePacket.Encode(WirePacket.TypeSnapshot, world.BuildSnapshotForZone(ZoneId.Wilds));
                            SendPeerSnapshotSafe(peer, wildsBytes);
                        }
                        else
                        {
                            sanctuaryBytes ??= WirePacket.Encode(WirePacket.TypeSnapshot, world.BuildSnapshotForZone(ZoneId.Sanctuary));
                            SendPeerSnapshotSafe(peer, sanctuaryBytes);
                        }

                        if (actor.CombatStateDirty)
                        {
                            actor.CombatStateDirty = false;
                            SendCombatState(peer, actorId);
                        }

                        if (actor.MortalUpdateMessage is { } workMessage)
                        {
                            actor.MortalUpdateMessage = null;
                            SendMortalState(peer, actorId, workMessage);
                            if (workMessage.Length > 0)
                                peer.Send(WirePacket.Encode(WirePacket.TypeNotice, new ServerNoticeMessage { Text = workMessage }),
                                    DeliveryMethod.ReliableOrdered);
                        }
                    }

                    var notice = world.ConsumePendingNotice();
                    if (notice is not null)
                    {
                        server.SendToAll(
                            WirePacket.Encode(WirePacket.TypeNotice, new ServerNoticeMessage { Text = notice }),
                            DeliveryMethod.ReliableOrdered);
                    }

                    // Sync live skill cooldowns at 5Hz so HUD countdowns feel smooth
                    if (now >= nextCombatRefresh)
                    {
                        nextCombatRefresh = now + 0.2;
                        foreach (var (peerId, actorId) in peerToActor)
                        {
                            if (!peerMap.TryGetValue(peerId, out var peer)) continue;
                            var actor = world.GetActor(actorId);
                            if (actor is not null && (actor.SpellCooldown > 0f || actor.BellCooldown > 0f || actor.DodgeCooldown > 0f || actor.UltimateCooldown > 0f || actor.CounterReadyTimer > 0f || actor.BurnTimer > 0f || actor.PoisonTimer > 0f || actor.WebbedTimer > 0f || actor.ChilledTimer > 0f))
                            {
                                SendCombatState(peer, actorId);
                            }
                        }
                    }

                    // Periodically sync crop, livestock, and fishing countdowns to active players.
                    if (now >= nextMortalRefresh)
                    {
                        nextMortalRefresh = now + 0.5;
                        foreach (var (peerId, actorId) in peerToActor)
                        {
                            if (!peerMap.TryGetValue(peerId, out var peer)) continue;
                            var actor = world.GetActor(actorId);
                            if (actor?.Mortal is { } mortal && (mortal.Planted || mortal.BiteAtSec > 0
                                || mortal.RiverBiteAtSec > 0 || mortal.VegetablesReadyAtSec.HasValue
                                || mortal.EggsReadyAtSec.HasValue))
                            {
                                SendMortalState(peer, actorId);
                            }
                        }
                    }
                }
            }
            else
            {
                Thread.Sleep(2);
            }
        }

        server.Stop();
        Console.WriteLine("服务端已安全停止。");
    }
}
