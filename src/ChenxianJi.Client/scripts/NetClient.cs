using ChenxianJi.Core;
using LiteNetLib;

namespace ChenxianJi.Client;

public sealed class NetClient : IDisposable
{
    private readonly EventBasedNetListener _listener = new();
    private readonly NetManager _net;
    private NetPeer? _serverPeer;
    private bool _isConnecting;
    private string _pendingName = "无名凡人";

    public bool IsConnected => _serverPeer is { ConnectionState: ConnectionState.Connected };
    public bool IsConnecting => _isConnecting;
    public int LocalPlayerId { get; private set; } = -1;
    public string ZoneName { get; private set; } = CombatRules.ZoneDisplayName(ZoneId.Sanctuary);
    public ZoneId CurrentZone { get; private set; } = ZoneId.Sanctuary;
    public string StatusText { get; private set; } = "未连接";
    public string LatestNotice { get; private set; } = "请先运行 ./run-server.sh 启动本地服，再点击入世。";
    public WorldSnapshotMessage? LatestSnapshot { get; private set; }
    public MortalStateView LatestMortal { get; private set; } = new() { Coins = 12, Seeds = 2 };
    public PlayerCombatStateMessage LatestCombat { get; private set; } = new();
    public Queue<CombatEffectEvent> IncomingEvents { get; } = new();

    public event Action<MortalStateView>? MortalStateUpdated;
    public event Action<PlayerCombatStateMessage>? CombatStateUpdated;

    private int _lastSeenEventId;

    public NetClient()
    {
        _net = new NetManager(_listener)
        {
            AutoRecycle = true,
            UpdateTime = 15,
        };

        _listener.PeerConnectedEvent += peer =>
        {
            _isConnecting = false;
            _serverPeer = peer;
            StatusText = "已连接，正在入世...";
            var joinBytes = WirePacket.Encode(WirePacket.TypeJoin, new ClientJoinMessage { Name = _pendingName });
            peer.Send(joinBytes, DeliveryMethod.ReliableOrdered);
        };

        _listener.PeerDisconnectedEvent += (_, info) =>
        {
            _isConnecting = false;
            _serverPeer = null;
            LocalPlayerId = -1;
            StatusText = $"连接已断开 ({info.Reason})";
        };

        _listener.NetworkReceiveEvent += (_, reader, _, _) =>
        {
            var raw = reader.GetRemainingBytes();
            var (type, body) = WirePacket.Split(raw);

            if (type == WirePacket.TypeWelcome)
            {
                var welcome = WirePacket.Decode<ServerWelcomeMessage>(body);
                if (welcome is not null)
                {
                    LocalPlayerId = welcome.PlayerId;
                    ZoneName = welcome.ZoneName;
                    StatusText = "已接入本地服";
                }
            }
            else if (type == WirePacket.TypeNotice)
            {
                var notice = WirePacket.Decode<ServerNoticeMessage>(body);
                if (notice is not null && !string.IsNullOrEmpty(notice.Text))
                {
                    LatestNotice = notice.Text;
                }
            }
            else if (type == WirePacket.TypeMortalState)
            {
                var view = WirePacket.Decode<MortalStateView>(body);
                if (view is not null)
                {
                    LatestMortal = view;
                    MortalStateUpdated?.Invoke(view);
                }
            }
            else if (type == WirePacket.TypeCombatState)
            {
                var state = WirePacket.Decode<PlayerCombatStateMessage>(body);
                if (state is not null)
                {
                    LatestCombat = state;
                    CurrentZone = state.Zone;
                    ZoneName = string.IsNullOrEmpty(state.ZoneName) ? CombatRules.ZoneDisplayName(state.Zone) : state.ZoneName;
                    CombatStateUpdated?.Invoke(state);
                }
            }
            else if (type == WirePacket.TypeSnapshot)
            {
                var snap = WirePacket.Decode<WorldSnapshotMessage>(body);
                if (snap is null) return;
                LatestSnapshot = snap;
                CurrentZone = snap.Zone;
                ZoneName = CombatRules.ZoneDisplayName(snap.Zone);
                foreach (var ev in snap.Events)
                {
                    if (ev.EventId > _lastSeenEventId)
                    {
                        _lastSeenEventId = ev.EventId;
                        IncomingEvents.Enqueue(ev);
                    }
                }
            }
        };
    }

    public void Connect(string host, int port, string playerName)
    {
        Disconnect();
        _pendingName = string.IsNullOrWhiteSpace(playerName) ? "山门凡人" : playerName.Trim();
        _lastSeenEventId = 0;
        _isConnecting = true;
        StatusText = $"正在连接 {host}:{port} ...";
        _net.Start();
        _net.Connect(host, port, "chenxian-ji-v1");
    }

    public void Poll()
    {
        if (_net.IsRunning)
        {
            _net.PollEvents();
        }
    }

    public void SendInput(ClientInputMessage input)
    {
        if (_serverPeer is not { ConnectionState: ConnectionState.Connected }) return;
        var bytes = WirePacket.Encode(WirePacket.TypeInput, input);
        var reliable = input.Action != ActionKind.None || input.Destination is not null || input.StopMoving;
        var method = reliable ? DeliveryMethod.ReliableOrdered : DeliveryMethod.Unreliable;
        _serverPeer.Send(bytes, method);
    }

    public void SendMortalAction(string siteId, string action)
    {
        if (_serverPeer is not { ConnectionState: ConnectionState.Connected }) return;
        var bytes = WirePacket.Encode(WirePacket.TypeMortalAction, new ClientMortalActionMessage
        {
            SiteId = siteId,
            Action = action,
        });
        _serverPeer.Send(bytes, DeliveryMethod.ReliableOrdered);
    }

    public void Disconnect()
    {
        if (_net.IsRunning)
        {
            _net.Stop();
        }
        _isConnecting = false;
        _serverPeer = null;
        LocalPlayerId = -1;
        LatestSnapshot = null;
        IncomingEvents.Clear();
    }

    public void Dispose() => Disconnect();
}
