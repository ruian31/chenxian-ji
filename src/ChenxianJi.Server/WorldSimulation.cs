using System.Numerics;
using ChenxianJi.Core;

namespace ChenxianJi.Server;

public sealed partial class ActorState
{
    public int Id { get; init; }
    public string Name { get; set; } = "";
    public bool IsBot { get; init; }
    public bool IsDummy { get; init; }
    public string Species { get; init; } = "";
    public BeastDef? BeastDef { get; init; }
    public bool IsBeast => BeastDef is not null;
    public ZoneId Zone { get; set; } = ZoneId.Sanctuary;

    public int RealmRank { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public float Spirit { get; set; }
    public int MaxSpirit { get; set; }
    public float Poise { get; set; }
    public int MaxPoise { get; set; }
    public float PoiseRegenAfter { get; set; }
    public float PoiseBrokenUntil { get; set; }

    public float X { get; set; }
    public float Z { get; set; }
    public float HomeX { get; set; }
    public float HomeZ { get; set; }
    public float FacingX { get; set; }
    public float FacingZ { get; set; } = -1f;

    public ElementType Element { get; set; } = ElementType.Frost;
    public ElementType MarkedElement { get; set; } = ElementType.None;
    public float MarkedUntil { get; set; }

    public ActorStage Stage { get; set; } = ActorStage.Idle;
    public float StageTimer { get; set; }
    public float StageDuration { get; set; }
    public float StrikeOriginX { get; set; }
    public float StrikeOriginZ { get; set; }
    public float StrikeDirX { get; set; }
    public float StrikeDirZ { get; set; } = 1f;
    public bool StrikeHitApplied { get; set; }
    public bool Engaged { get; set; }

    // Timers & cooldowns
    public float DodgeTimer { get; set; }
    public float DodgeCooldown { get; set; }
    public float DashStartedAt { get; set; } = -100f;
    public float DashOriginX { get; set; }
    public float DashOriginZ { get; set; }
    public bool PerfectEvadeSpent { get; set; }
    public float InvulnTimer { get; set; }

    public float AttackTimer { get; set; }
    public float AttackCooldown { get; set; }
    public int ComboStep { get; set; }
    public float ComboResetTimer { get; set; }
    public int SwordIntent { get; set; }
    public float CounterReadyTimer { get; set; }

    public float SpellCooldown { get; set; }
    public float BellCooldown { get; set; }
    public float BellPressedAt { get; set; } = -100f;
    public float UltimateCooldown { get; set; }
    public float InteractCooldown { get; set; }
    public bool IsFlying { get; set; }

    // Debuffs & status
    public float StunTimer { get; set; }
    public float ChilledTimer { get; set; }
    public float WebbedTimer { get; set; }
    public float BurnTimer { get; set; }
    public float BurnTickTimer { get; set; }
    public float PoisonTimer { get; set; }
    public float PoisonTickTimer { get; set; }

    public float RespawnTimer { get; set; }
    public float PatrolAngle { get; set; }
    public float RoamTargetX { get; set; }
    public float RoamTargetZ { get; set; }
    public float RoamPauseTimer { get; set; }
    public bool HasRoamTarget { get; set; }

    public MortalState Mortal { get; } = new();
    public Dictionary<string, int> BeastDrops { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> SlainBeasts { get; } = new(StringComparer.Ordinal);
    public bool CombatStateDirty { get; set; } = true;

    public ClientInputMessage LastInput { get; set; } = new();
    public Queue<ActionKind> PendingActions { get; } = new();
    internal Vector2? PendingDestination { get; set; }
    internal Queue<Vector2>? MovePath { get; set; }
    internal float BlockedMoveTime { get; set; }

    private static float Round2(float v) => MathF.Round(v, 2);

    public float ComputeStageProgress()
    {
        if (StageDuration <= 0.001f) return 0f;
        return Math.Clamp(1f - StageTimer / StageDuration, 0f, 1f);
    }

    public string ActiveDebuffLabel()
    {
        if (WebbedTimer > 0f) return "蛛丝缠足";
        if (BurnTimer > 0f) return "烈焰灼身";
        if (PoisonTimer > 0f) return "蛇毒入体";
        if (ChilledTimer > 0f) return "寒霜侵体";
        return "";
    }

    public ActorSnapshot ToSnapshot(float nowSec) => new()
    {
        Id = Id,
        Name = Name,
        IsBot = IsBot,
        Species = Species,
        Zone = Zone,
        RealmRank = RealmRank,
        Hp = Hp,
        MaxHp = MaxHp,
        Spirit = (int)MathF.Floor(Spirit),
        MaxSpirit = MaxSpirit,
        Poise = (int)MathF.Ceiling(Poise),
        MaxPoise = MaxPoise,
        X = Round2(X),
        Z = Round2(Z),
        FacingX = Round2(FacingX),
        FacingZ = Round2(FacingZ),
        Element = Element,
        MarkedElement = MarkedUntil > nowSec ? MarkedElement : ElementType.None,
        Stage = Stage,
        StageProgress = Round2(ComputeStageProgress()),
        DodgeTimer = Round2(DodgeTimer),
        AttackTimer = Round2(AttackTimer),
        IsFlying = IsFlying,
        BoardedBoatId = BoardedBoatId,
        ComboStep = ComboStep,
        CounterReady = CounterReadyTimer > 0f,
        Work = GetMortalWorkPose(),
        WorkProgress = MortalWorkOrder?.PoseProgress(nowSec) ?? 0f,
    };

    public PlayerCombatStateMessage ToCombatState() => new()
    {
        Zone = Zone,
        ZoneName = CombatRules.ZoneDisplayName(Zone),
        SpellCooldown = Round2(SpellCooldown),
        BellCooldown = Round2(BellCooldown),
        DodgeCooldown = Round2(DodgeCooldown),
        UltimateCooldown = Round2(UltimateCooldown),
        CounterReadyTimer = Round2(CounterReadyTimer),
        SwordIntent = SwordIntent,
        ComboStep = ComboStep,
        IsFlying = IsFlying,
        ActiveDebuff = ActiveDebuffLabel(),
        BeastDrops = new Dictionary<string, int>(BeastDrops, StringComparer.Ordinal),
        SlainBeasts = new Dictionary<string, int>(SlainBeasts, StringComparer.Ordinal),
    };
}

public sealed partial class WorldSimulation
{
    private readonly Dictionary<int, ActorState> _actors = [];
    private readonly List<CombatEffectEvent> _frameEvents = [];
    private readonly WorldPathfinder _sanctuaryPathfinder = new(ZoneId.Sanctuary);
    private readonly WorldPathfinder _wildsPathfinder = new(ZoneId.Wilds);
    private readonly Random _rng = new();
    private int _nextActorId = 100;
    private int _nextEventId = 1;
    private long _tick;
    private double _nowSec;
    private string _latestNotice = "欢迎来到《尘仙纪》——南侧「凡居坊」可体验凡人生计，北侧「传送阵」或按 M/按钮 可直抵「幽翠灵林」狩猎 17 种妖兽！";
    private bool _noticeDirty = true;

    public double NowSec => _nowSec;

    public WorldSimulation()
    {
        // Sanctuary bots (Walled City patrol disciple & City central axis practice golem)
        SpawnBot("巡山弟子·沈渡", realmRank: 1, x: 2.5f, z: -31.0f, isDummy: false);
        SpawnBot("演武石傀", realmRank: 2, x: 0f, z: -45.5f, isDummy: true);

        // Spawn all 17 wild spirit beasts in 幽翠灵林
        foreach (var beast in BeastCatalog.All)
        {
            SpawnBeast(beast);
        }
    }

    private void SpawnBot(string name, int realmRank, float x, float z, bool isDummy)
    {
        var def = Realms.Get(realmRank);
        var id = _nextActorId++;
        _actors[id] = new ActorState
        {
            Id = id,
            Name = name,
            IsBot = true,
            IsDummy = isDummy,
            Zone = ZoneId.Sanctuary,
            RealmRank = realmRank,
            Hp = isDummy ? 260 : def.MaxHp,
            MaxHp = isDummy ? 260 : def.MaxHp,
            Poise = isDummy ? 100 : 0,
            MaxPoise = isDummy ? 100 : 0,
            Spirit = def.MaxSpirit,
            MaxSpirit = def.MaxSpirit,
            X = x,
            Z = z,
            HomeX = x,
            HomeZ = z,
            FacingX = 0f,
            FacingZ = 1f,
        };
    }

    private void SpawnBeast(BeastDef def)
    {
        var id = _nextActorId++;
        _actors[id] = new ActorState
        {
            Id = id,
            Name = def.Name,
            IsBot = true,
            Species = def.Id,
            BeastDef = def,
            Zone = ZoneId.Wilds,
            RealmRank = 1,
            Hp = def.MaxHp,
            MaxHp = def.MaxHp,
            Poise = def.PoiseMax,
            MaxPoise = def.PoiseMax,
            X = def.HomeX,
            Z = def.HomeZ,
            HomeX = def.HomeX,
            HomeZ = def.HomeZ,
            RoamTargetX = def.HomeX,
            RoamTargetZ = def.HomeZ,
            RoamPauseTimer = 1.2f + (id % 7) * 0.65f,
            FacingX = MathF.Sin(id * 1.1f),
            FacingZ = MathF.Cos(id * 1.1f),
            PatrolAngle = (id % 17) * 0.37f,
        };
    }

    public IEnumerable<ActorState> GetBeasts() => _actors.Values.Where(a => a.IsBeast);

    public ActorState AddPlayer(string name)
    {
        var clean = string.IsNullOrWhiteSpace(name) ? $"凡人{_nextActorId}" : name.Trim();
        if (clean.Length > 12) clean = clean[..12];

        var id = _nextActorId++;
        var mortal = Realms.Get(0);
        var offsetX = ((id % 5) - 2) * 1.4f;
        var actor = new ActorState
        {
            Id = id,
            Name = clean,
            IsBot = false,
            Zone = ZoneId.Sanctuary,
            RealmRank = 0,
            Hp = mortal.MaxHp,
            MaxHp = mortal.MaxHp,
            Spirit = mortal.MaxSpirit,
            MaxSpirit = mortal.MaxSpirit,
            X = offsetX,
            Z = -12.8f,
            FacingX = 0f,
            FacingZ = -1f,
        };
        _actors[id] = actor;
        SetNotice($"{clean} 踏入了尘仙山门（可体验凡居坊生计，或直奔北侧传送阵进入「幽翠灵林」狩猎 17 种妖兽）。");
        return actor;
    }

    public void RemovePlayer(int id)
    {
        if (_actors.Remove(id, out var actor))
        {
            SetNotice($"{actor.Name} 离开了山门。");
        }
    }

    public ActorState? GetActor(int id) => _actors.GetValueOrDefault(id);

    public MortalStateView? GetMortalView(int actorId, string message = "")
    {
        return _actors.TryGetValue(actorId, out var actor)
            ? actor.ToMortalView(_nowSec, message)
            : null;
    }

    public PlayerCombatStateMessage? GetCombatState(int actorId)
    {
        return _actors.TryGetValue(actorId, out var actor)
            ? actor.ToCombatState()
            : null;
    }

    public (MortalStateView? View, string Notice) HandleMortalAction(int actorId, string siteId, string action)
    {
        if (!_actors.TryGetValue(actorId, out var actor))
            return (null, "");

        if (actor.MortalWorkOrder is not null || actor.BoardedBoatId != 0)
            return (actor.ToMortalView(_nowSec, ""), "");

        if (LinanVenues.Find(siteId)?.Site is { } site
            && (actor.IsBot || actor.Hp <= 0 || actor.IsFlying || actor.DodgeTimer > 0f
                || actor.Zone != ZoneId.Sanctuary || !CombatRules.IsNear(actor.X, actor.Z, site.X, site.Z, site.Radius)))
        {
            var error = $"请在地面靠近{site.Name}后再互动。";
            return (actor.ToMortalView(_nowSec, error), error);
        }

        var workKind = MortalWork.GetKind(siteId, action);
        if (workKind != MortalWorkKind.None)
            return StartMortalWork(actor, workKind);

        var message = ResolveMortalAction(actor, siteId, action);
        return (actor.ToMortalView(_nowSec, message), message);
    }

    private string ResolveMortalAction(ActorState actor, string siteId, string action)
    {
        // Cross-realm merchant trade at Qingxi Ferry Dock: sell wilds beast drop for 25 coins!
        if (siteId == "ferry" && action == "trade-drop")
        {
            var dropEntry = actor.BeastDrops.FirstOrDefault(kv => kv.Value > 0);
            if (string.IsNullOrEmpty(dropEntry.Key))
                return "行囊里暂无妖兽掉落材料，可去北侧「幽翠灵林」狩猎后再来青溪渡口卖与奇货行商。";

            actor.BeastDrops[dropEntry.Key] = dropEntry.Value - 1;
            if (actor.BeastDrops[dropEntry.Key] <= 0)
                actor.BeastDrops.Remove(dropEntry.Key);
            actor.Mortal.Coins += 25;
            actor.CombatStateDirty = true;
            Emit(actor, ActionKind.Interact, ElementType.Thunder, actor.X, actor.Z, $"+25 铜钱 · 售{dropEntry.Key}");
            return $"南商顾青舟爱不释手地收下【{dropEntry.Key} ×1】，当场兑付 25 铜钱！";
        }

        var (ok, message, restoredHp) = MortalRules.Act(actor.Mortal, siteId, action, _nowSec, _rng);
        if (restoredHp)
        {
            actor.Hp = actor.MaxHp;
        }
        if (ok)
        {
            if (action is "harvest" or "deliver" or "deliver-parcel" or "sell" or "sell-fish" or "reel" or "read-root"
                or "forge" or "sort-herbs" or "brew" or "drink-wine" or "grind" or "dry-grain" or "pray" or "bow" or "draw-water"
                or "deliver-cargo" or "export-rice" or "export-fish" or "rest" or "gaze")
            {
                var tag = (siteId, action) switch
                {
                    (_, "harvest") => "+3 稻谷",
                    ("river_fishing", "reel") => "+2 江湾肥鱼",
                    (_, "reel") => "+1 鲜鱼",
                    (_, "sell") => "+7 铜钱",
                    (_, "sell-fish") => "+8 铜钱",
                    (_, "deliver") => "+10 铜钱",
                    (_, "deliver-parcel") => "+9 铜钱",
                    (_, "deliver-cargo") => "+14 铜钱 · 渡口装船",
                    (_, "export-rice") => "+9 铜钱 · 渡口外销",
                    (_, "export-fish") => "+10 铜钱 · 渡口鲜鱼",
                    (_, "rest") => "驿站歇脚 · 气血满盈",
                    (_, "gaze") => "长亭望江 · 气血满盈",
                    (_, "forge") => "+11 铜钱 · 淬火成器",
                    (_, "sort-herbs") => "+7 铜钱 · 百草分明",
                    (_, "brew") => "回春汤 · 气血满盈",
                    (_, "drink-wine") => "青梅酒 · 气血满盈",
                    (_, "grind") => $"+{MortalRules.MilledRicePrice} 铜钱 · 新米飘香",
                    (_, "dry-grain") => "+5 铜钱 · 晒谷盈匾",
                    (_, "draw-water") => "山泉清冽 · 气血满盈",
                    (_, "pray" or "bow") => "古祠求签",
                    (_, "read-root") => $"{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}",
                    _ => "",
                };
                if (!string.IsNullOrEmpty(tag))
                {
                    var el = action switch
                    {
                        "read-root" or "gaze" => ElementType.Frost,
                        "forge" => ElementType.Fire,
                        "pray" or "bow" or "deliver-cargo" => ElementType.Thunder,
                        _ => ElementType.None,
                    };
                    Emit(actor, ActionKind.Interact, el, actor.X, actor.Z, tag);
                }
            }
            if (action == "read-root")
            {
                SetNotice($"✦ {actor.Name} 于照灵镜测得「{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}」！可随时过北桥引气入仙途。");
            }
        }
        return message;
    }

    public void QueueInput(int actorId, ClientInputMessage input)
    {
        if (!_actors.TryGetValue(actorId, out var actor)) return;
        if (actor.MortalWorkOrder is not null)
        {
            if (input.MoveX != 0f || input.MoveZ != 0f || input.Destination is not null
                || input.Action != ActionKind.None)
                CancelMortalWork(actor, "作业已中断。");
            else
                input.StopMoving = false; // Opening a panel only stops manually requested travel.
        }
        actor.LastInput = input;
        if (input.StopMoving || input.MoveX != 0f || input.MoveZ != 0f)
        {
            CancelPlayerPath(actor);
        }
        else if (actor.BoardedBoatId == 0 && input.Destination is { } target && target.Zone == actor.Zone)
        {
            actor.PendingDestination = new Vector2(target.X, target.Z);
        }
        actor.Element = input.Element == ElementType.None ? ElementType.Frost : input.Element;
        if (input.Action != ActionKind.None && actor.PendingActions.Count < 6)
        {
            actor.PendingActions.Enqueue(input.Action);
        }
    }

    public string? ConsumePendingNotice()
    {
        if (!_noticeDirty) return null;
        _noticeDirty = false;
        return _latestNotice;
    }

    public string CurrentNotice => _latestNotice;

    public WorldSnapshotMessage Step(float dt)
    {
        _tick++;
        _nowSec += dt;
        _frameEvents.Clear();

        var nowF = (float)_nowSec;
        foreach (var actor in _actors.Values)
        {
            UpdateActor(actor, dt, nowF);
        }

        return BuildSnapshotForZone(ZoneId.Sanctuary);
    }

    public WorldSnapshotMessage BuildSnapshotForZone(ZoneId zone)
    {
        var nowF = (float)_nowSec;
        var online = 0;
        var snapshots = new List<ActorSnapshot>();
        foreach (var actor in _actors.Values)
        {
            if (!actor.IsBot) online++;
            if (actor.Zone == zone)
            {
                snapshots.Add(actor.ToSnapshot(nowF));
            }
        }

        var zoneEvents = new List<CombatEffectEvent>();
        foreach (var ev in _frameEvents)
        {
            if (ev.Zone == zone) zoneEvents.Add(ev);
        }

        return new WorldSnapshotMessage
        {
            Tick = _tick,
            Zone = zone,
            OnlinePlayers = online,
            Actors = snapshots,
            Events = zoneEvents,
        };
    }

    private void SetNotice(string text)
    {
        _latestNotice = text;
        _noticeDirty = true;
    }

    private void UpdateActor(ActorState actor, float dt, float nowF)
    {
        actor.DodgeTimer = MathF.Max(0f, actor.DodgeTimer - dt);
        actor.DodgeCooldown = MathF.Max(0f, actor.DodgeCooldown - dt);
        actor.InvulnTimer = MathF.Max(0f, actor.InvulnTimer - dt);
        actor.AttackTimer = MathF.Max(0f, actor.AttackTimer - dt);
        actor.AttackCooldown = MathF.Max(0f, actor.AttackCooldown - dt);
        actor.SpellCooldown = MathF.Max(0f, actor.SpellCooldown - dt);
        actor.BellCooldown = MathF.Max(0f, actor.BellCooldown - dt);
        actor.UltimateCooldown = MathF.Max(0f, actor.UltimateCooldown - dt);
        actor.InteractCooldown = MathF.Max(0f, actor.InteractCooldown - dt);
        actor.CounterReadyTimer = MathF.Max(0f, actor.CounterReadyTimer - dt);
        actor.StunTimer = MathF.Max(0f, actor.StunTimer - dt);
        actor.ChilledTimer = MathF.Max(0f, actor.ChilledTimer - dt);
        actor.WebbedTimer = MathF.Max(0f, actor.WebbedTimer - dt);

        if (actor.ComboResetTimer > 0f)
        {
            actor.ComboResetTimer = MathF.Max(0f, actor.ComboResetTimer - dt);
            if (actor.ComboResetTimer == 0f) actor.ComboStep = 0;
        }

        // Poise recovery & break expiry
        if (actor.MaxPoise > 0 && actor.Hp > 0)
        {
            if (actor.PoiseBrokenUntil > 0f && nowF >= actor.PoiseBrokenUntil)
            {
                actor.PoiseBrokenUntil = 0f;
                actor.Poise = actor.MaxPoise;
                if (actor.Stage == ActorStage.Staggered) actor.Stage = ActorStage.Idle;
            }
            else if (actor.PoiseBrokenUntil == 0f && nowF >= actor.PoiseRegenAfter && actor.Poise < actor.MaxPoise)
            {
                actor.Poise = MathF.Min(actor.MaxPoise, actor.Poise + 10f * dt);
            }
        }

        if (actor.MaxSpirit > 0)
        {
            var regen = actor.IsFlying ? 3.5f : 11.0f;
            actor.Spirit = MathF.Min(actor.MaxSpirit, actor.Spirit + regen * dt);
        }

        if (actor.IsDummy)
        {
            UpdateDummy(actor, dt);
            return;
        }

        if (actor.IsBeast)
        {
            UpdateBeast(actor, dt, nowF);
            return;
        }

        if (actor.IsBot)
        {
            UpdateSanctuaryPatrolBot(actor, dt);
            return;
        }

        UpdatePlayer(actor, dt, nowF);
    }

    private void UpdateDummy(ActorState actor, float dt)
    {
        if (actor.Hp <= 0)
        {
            actor.Stage = ActorStage.Dead;
            actor.RespawnTimer -= dt;
            if (actor.RespawnTimer <= 0f)
            {
                actor.Hp = actor.MaxHp;
                actor.Poise = actor.MaxPoise;
                actor.PoiseBrokenUntil = 0f;
                actor.Stage = ActorStage.Idle;
                actor.MarkedElement = ElementType.None;
                actor.MarkedUntil = 0f;
                Emit(actor, ActionKind.Interact, ElementType.None, actor.X, actor.Z, "石傀复原");
            }
        }
    }

    private void UpdateSanctuaryPatrolBot(ActorState actor, float dt)
    {
        actor.PatrolAngle += dt * 0.45f;
        var targetX = actor.HomeX + MathF.Cos(actor.PatrolAngle) * 2.4f;
        var targetZ = actor.HomeZ + MathF.Sin(actor.PatrolAngle) * 2.4f;
        var dx = targetX - actor.X;
        var dz = targetZ - actor.Z;
        var len = MathF.Sqrt(dx * dx + dz * dz);
        if (len > 0.05f)
        {
            actor.FacingX = dx / len;
            actor.FacingZ = dz / len;
            actor.X += actor.FacingX * 2.4f * dt;
            actor.Z += actor.FacingZ * 2.4f * dt;
            actor.Stage = ActorStage.Walk;
        }
    }

    private void UpdateBeast(ActorState beast, float dt, float nowF)
    {
        var def = beast.BeastDef!;

        if (beast.Hp <= 0)
        {
            beast.Stage = ActorStage.Dead;
            beast.StageTimer = MathF.Max(0f, beast.StageTimer - dt);
            beast.RespawnTimer -= dt;
            if (beast.RespawnTimer <= 0f)
            {
                beast.Hp = def.MaxHp;
                beast.Poise = def.PoiseMax;
                beast.PoiseBrokenUntil = 0f;
                beast.MarkedElement = ElementType.None;
                beast.MarkedUntil = 0f;
                beast.X = def.HomeX;
                beast.Z = def.HomeZ;
                beast.Stage = ActorStage.Idle;
                beast.Engaged = false;
                beast.HasRoamTarget = false;
                beast.RoamPauseTimer = 2.0f;
                beast.StageTimer = 0f;
                beast.StageDuration = 0f;
            }
            return;
        }

        if (beast.PoiseBrokenUntil > nowF)
        {
            beast.Stage = ActorStage.Staggered;
            return;
        }

        if (beast.StunTimer > 0f)
        {
            if (beast.Stage is ActorStage.Windup or ActorStage.Strike)
            {
                beast.Stage = ActorStage.Recover;
                beast.StageTimer = 0.35f;
                beast.StageDuration = 0.35f;
            }
            return;
        }

        // Find nearest living player in Wilds (ignore players resting inside the South Return Portal safe ward)
        ActorState? target = null;
        var bestDistSq = float.MaxValue;
        foreach (var p in _actors.Values)
        {
            if (p.IsBot || p.Zone != ZoneId.Wilds || p.Hp <= 0) continue;
            if (p.Z >= 7.0f && MathF.Abs(p.X) <= 4.2f) continue; // Safe teleport pad ward
            var dx = p.X - beast.X;
            var dz = p.Z - beast.Z;
            var d2 = dx * dx + dz * dz;
            if (d2 < bestDistSq)
            {
                bestDistSq = d2;
                target = p;
            }
        }

        var dist = target is not null ? MathF.Sqrt(bestDistSq) : 999f;
        var homeDist = target is not null
            ? MathF.Sqrt((target.X - beast.HomeX) * (target.X - beast.HomeX) + (target.Z - beast.HomeZ) * (target.Z - beast.HomeZ))
            : 999f;

        var engaged = beast.Engaged ? dist < 9.5f && homeDist < 11.5f : dist < 5.9f && homeDist < 9.0f;
        if (beast.Engaged && !engaged && beast.Stage is not (ActorStage.Windup or ActorStage.Strike))
        {
            beast.Stage = ActorStage.Idle;
            beast.StageTimer = 0f;
            beast.StageDuration = 0f;
        }
        beast.Engaged = engaged;

        // Active windup -> strike -> recover state machine
        if (beast.Stage == ActorStage.Windup)
        {
            beast.StageTimer = MathF.Max(0f, beast.StageTimer - dt);
            if (beast.StageTimer <= 0f)
            {
                beast.Stage = ActorStage.Strike;
                beast.StageTimer = def.StrikeSec;
                beast.StageDuration = def.StrikeSec;
                beast.StrikeHitApplied = false;
                var elemInfo = BeastCatalog.GetElementInfo(def.Element);
                var fxX = beast.StrikeOriginX + beast.StrikeDirX * MathF.Min(def.Reach * 0.55f, 1.5f);
                var fxZ = beast.StrikeOriginZ + beast.StrikeDirZ * MathF.Min(def.Reach * 0.55f, 1.5f);
                Emit(beast, ActionKind.CastSpell, ElementType.None, fxX, fxZ,
                    label: "", tag: $"beast:{def.Id}", radius: def.Reach, colorHex: def.ColorHex,
                    dirX: beast.StrikeDirX, dirZ: beast.StrikeDirZ);
                EvaluateBeastHitPlayers(beast, nowF);
            }
            return;
        }

        if (beast.Stage == ActorStage.Strike)
        {
            var prevProgress = beast.ComputeStageProgress();
            beast.StageTimer = MathF.Max(0f, beast.StageTimer - dt);
            var nextProgress = beast.ComputeStageProgress();

            if (def.TravelDistance > 0.05f)
            {
                var stepFrac = MathF.Min(1f, nextProgress / 0.78f) - MathF.Min(1f, prevProgress / 0.78f);
                if (stepFrac > 0f)
                {
                    var move = stepFrac * def.TravelDistance;
                    var nx = beast.X + beast.StrikeDirX * move;
                    var nz = beast.Z + beast.StrikeDirZ * move;
                    (beast.X, beast.Z) = WorldCollisions.ResolvePosition(nx, nz, ZoneId.Wilds, def.Radius);
                }
            }

            if (!beast.StrikeHitApplied)
            {
                EvaluateBeastHitPlayers(beast, nowF);
            }

            if (beast.StageTimer <= 0f)
            {
                beast.Stage = ActorStage.Recover;
                beast.StageTimer = def.RecoverSec;
                beast.StageDuration = def.RecoverSec;
            }
            return;
        }

        if (beast.Stage == ActorStage.Recover)
        {
            beast.StageTimer = MathF.Max(0f, beast.StageTimer - dt);
            if (beast.StageTimer <= 0f)
            {
                beast.Stage = ActorStage.Idle;
                beast.StageDuration = 0f;
            }
            return;
        }

        // Not engaged -> natural Idle-Rest <-> Waypoint-Stroll near home (no dizzy spinning in circles!)
        if (!beast.Engaged || target is null)
        {
            var distFromHome = MathF.Sqrt((beast.X - beast.HomeX) * (beast.X - beast.HomeX) + (beast.Z - beast.HomeZ) * (beast.Z - beast.HomeZ));
            if (!beast.HasRoamTarget && distFromHome > 3.2f)
            {
                beast.RoamTargetX = beast.HomeX;
                beast.RoamTargetZ = beast.HomeZ;
                beast.HasRoamTarget = true;
            }

            if (!beast.HasRoamTarget)
            {
                beast.Stage = ActorStage.Idle;
                beast.RoamPauseTimer -= dt;
                if (beast.RoamPauseTimer <= 0f)
                {
                    var ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
                    var rad = 0.9f + (float)_rng.NextDouble() * 1.9f;
                    var (tx, tz) = WorldCollisions.ResolvePosition(
                        beast.HomeX + MathF.Cos(ang) * rad,
                        beast.HomeZ + MathF.Sin(ang) * rad,
                        ZoneId.Wilds, def.Radius);
                    beast.RoamTargetX = tx;
                    beast.RoamTargetZ = tz;
                    beast.HasRoamTarget = true;
                }
                return;
            }

            var hx = beast.RoamTargetX - beast.X;
            var hz = beast.RoamTargetZ - beast.Z;
            var hLen = MathF.Sqrt(hx * hx + hz * hz);
            if (hLen <= 0.28f)
            {
                beast.HasRoamTarget = false;
                beast.RoamPauseTimer = 2.6f + (float)_rng.NextDouble() * 3.4f;
                beast.Stage = ActorStage.Idle;
                return;
            }

            var dirX = hx / hLen;
            var dirZ = hz / hLen;
            SmoothFace(beast, dirX, dirZ, dt * 6.5f);
            var walkSpd = def.MoveSpeed * 0.42f;
            var step = MathF.Min(hLen, walkSpd * dt);
            (beast.X, beast.Z) = WorldCollisions.ResolvePosition(
                beast.X + dirX * step,
                beast.Z + dirZ * step,
                ZoneId.Wilds, def.Radius);
            SeparateFromOtherBeasts(beast, def.Radius, dt);
            beast.Stage = ActorStage.Walk;
            return;
        }

        // Engaged with player
        beast.HasRoamTarget = false;
        var toX = (target.X - beast.X) / MathF.Max(0.001f, dist);
        var toZ = (target.Z - beast.Z) / MathF.Max(0.001f, dist);
        SmoothFace(beast, toX, toZ, dt * 11f);

        if (dist <= def.AttackRange && beast.AttackCooldown <= 0f)
        {
            // Begin telegraphed beast skill!
            beast.Stage = ActorStage.Windup;
            beast.StageTimer = def.WindupSec;
            beast.StageDuration = def.WindupSec;
            beast.AttackCooldown = def.WindupSec + def.StrikeSec + def.RecoverSec + 0.55f;
            beast.StrikeOriginX = beast.X;
            beast.StrikeOriginZ = beast.Z;
            beast.StrikeDirX = toX;
            beast.StrikeDirZ = toZ;
            beast.StrikeHitApplied = false;

            var elInfo = BeastCatalog.GetElementInfo(def.Element);
            var skillBanner = def.Element == BeastElement.None ? def.SkillName : $"{elInfo.Label} · {def.SkillName}";
            Emit(beast, ActionKind.Interact, ElementType.None, beast.X, beast.Z,
                label: skillBanner, tag: $"windup:{def.Id}", radius: def.Reach, colorHex: def.ColorHex,
                dirX: toX, dirZ: toZ);
            return;
        }

        if (dist > def.AttackRange * 0.72f)
        {
            var spd = def.MoveSpeed * (beast.ChilledTimer > 0f ? 0.58f : 1.0f);
            var nx = beast.X + toX * spd * dt;
            var nz = beast.Z + toZ * spd * dt;
            (beast.X, beast.Z) = WorldCollisions.ResolvePosition(nx, nz, ZoneId.Wilds, def.Radius);
            SeparateFromOtherBeasts(beast, def.Radius, dt);
            beast.Stage = ActorStage.Walk;
        }
        else
        {
            beast.Stage = ActorStage.Idle;
        }
    }

    private static void SmoothFace(ActorState actor, float targetX, float targetZ, float blend)
    {
        var t = Math.Clamp(blend, 0f, 1f);
        var fx = actor.FacingX + (targetX - actor.FacingX) * t;
        var fz = actor.FacingZ + (targetZ - actor.FacingZ) * t;
        var len = MathF.Sqrt(fx * fx + fz * fz);
        if (len > 0.001f)
        {
            actor.FacingX = fx / len;
            actor.FacingZ = fz / len;
        }
    }

    private void SeparateFromOtherBeasts(ActorState beast, float radius, float dt)
    {
        foreach (var other in _actors.Values)
        {
            if (other.Id == beast.Id || !other.IsBeast || other.Hp <= 0) continue;
            var dx = beast.X - other.X;
            var dz = beast.Z - other.Z;
            var minDist = radius + other.BeastDef!.Radius + 0.15f;
            var d2 = dx * dx + dz * dz;
            if (d2 < minDist * minDist && d2 > 0.0001f)
            {
                var d = MathF.Sqrt(d2);
                var push = (minDist - d) * MathF.Min(dt * 4.5f, 0.45f);
                (beast.X, beast.Z) = WorldCollisions.ResolvePosition(
                    beast.X + (dx / d) * push,
                    beast.Z + (dz / d) * push,
                    ZoneId.Wilds, radius);
            }
        }
    }

    private void EvaluateBeastHitPlayers(ActorState beast, float nowF)
    {
        var def = beast.BeastDef!;
        foreach (var player in _actors.Values)
        {
            if (player.IsBot || player.Zone != ZoneId.Wilds || player.Hp <= 0) continue;

            var touches = BeastCatalog.CheckSkillContact(
                def, beast.StrikeOriginX, beast.StrikeOriginZ,
                beast.StrikeDirX, beast.StrikeDirZ,
                player.X, player.Z);

            // Check Precise Bell Parry first!
            if (touches && nowF - player.BellPressedAt >= 0f && nowF - player.BellPressedAt <= CombatRules.PreciseBellWindowSec)
            {
                player.BellPressedAt = -100f;
                player.BellCooldown = CombatRules.BellRearmCooldownSec;
                player.InvulnTimer = MathF.Max(player.InvulnTimer, 0.38f);
                player.Spirit = MathF.Min(player.MaxSpirit, player.Spirit + 16f);
                player.CombatStateDirty = true;

                beast.StrikeHitApplied = true;
                beast.Stage = ActorStage.Recover;
                beast.StageTimer = def.RecoverSec;
                beast.StageDuration = def.RecoverSec;
                beast.StunTimer = 1.15f;

                Emit(player, ActionKind.RingBell, ElementType.None, player.X, player.Z,
                    label: "✦ 精准弹反！", tag: "parry", radius: 4.2f, colorHex: "#ffe8a3");
                DamageEnemy(player, beast, 36, ElementType.None, poiseDamage: 62, labelPrefix: "弹反", nowF);
                SetNotice($"✦ {player.Name} 精准摇响镇魂铃弹反了 {def.Name} 的「{def.SkillName}」！趁敌破势再按 Q 可处决！");
                return;
            }

            // Check Perfect Dodge -> Counter Ready + 雷影瞬步!
            var dashAge = nowF - player.DashStartedAt;
            var originTouched = !player.PerfectEvadeSpent
                && dashAge >= 0f && dashAge <= CombatRules.PerfectDodgeWindowSec
                && (touches || BeastCatalog.CheckSkillContact(
                    def, beast.StrikeOriginX, beast.StrikeOriginZ,
                    beast.StrikeDirX, beast.StrikeDirZ,
                    player.DashOriginX, player.DashOriginZ, margin: 0.42f));

            if (originTouched)
            {
                player.PerfectEvadeSpent = true;
                player.CounterReadyTimer = CombatRules.CounterWindowSec;
                player.Spirit = MathF.Min(player.MaxSpirit, player.Spirit + 14f);
                player.CombatStateDirty = true;
                beast.StrikeHitApplied = true;

                Emit(player, ActionKind.Dodge, ElementType.Thunder, player.DashOriginX, player.DashOriginZ,
                    label: "完美闪避 · 雷影瞬步！", tag: "shadow", radius: 3.1f, colorHex: "#b8cfff");
                // 雷影瞬步 damages beasts caught near dash origin!
                foreach (var foe in _actors.Values)
                {
                    if (!IsCombatTarget(player, foe)) continue;
                    if (CombatRules.IsNear(player.DashOriginX, player.DashOriginZ, foe.X, foe.Z, 3.2f))
                    {
                        DamageEnemy(player, foe, 24, ElementType.Thunder, poiseDamage: 14, labelPrefix: "雷影", nowF);
                    }
                }
                SetNotice($"✦ {player.Name} 触发「完美闪避 · 雷影瞬步」！下一记剑击化为金光反击！");
                return;
            }

            if (!touches || player.InvulnTimer > 0f) continue;

            // Player takes beast hit
            beast.StrikeHitApplied = true;
            ApplyBeastDebuff(player, def);
            DamagePlayer(player, def.Damage, def.Name, def.SkillName, nowF);
        }
    }

    private void ApplyBeastDebuff(ActorState player, BeastDef def)
    {
        if (def.Id == "spider")
        {
            player.WebbedTimer = MathF.Max(player.WebbedTimer, 1.55f);
            Emit(player, ActionKind.Interact, ElementType.None, player.X, player.Z, "蛛丝缠足", colorHex: "#e3adff");
        }
        else if (def.Element == BeastElement.Fire)
        {
            player.BurnTimer = MathF.Max(player.BurnTimer, 2.4f);
            player.BurnTickTimer = 0.85f;
        }
        else if (def.Element == BeastElement.Frost)
        {
            player.ChilledTimer = MathF.Max(player.ChilledTimer, 1.7f);
        }
        else if (def.Element == BeastElement.Thunder)
        {
            player.Spirit = MathF.Max(0f, player.Spirit - 10f);
        }
        else if (def.Element == BeastElement.Poison)
        {
            player.PoisonTimer = MathF.Max(player.PoisonTimer, 2.6f);
            player.PoisonTickTimer = 0.95f;
        }
        player.CombatStateDirty = true;
    }

    private void DamagePlayer(ActorState player, int damage, string attackerName, string skillName, float nowF)
    {
        player.InvulnTimer = 0.52f;
        player.Hp = Math.Max(0, player.Hp - damage);
        player.CombatStateDirty = true;
        Emit(player, ActionKind.Interact, ElementType.Fire, player.X, player.Z, $"-{damage}", colorHex: "#ff9a8a");

        if (player.Hp <= 0)
        {
            // Safe retreat to zone portal with half HP so testing/combat never dead-ends
            CancelPlayerPath(player);
            player.BoardedBoatId = 0;
            player.Hp = Math.Max(20, player.MaxHp / 2);
            player.Spirit = player.MaxSpirit;
            player.BurnTimer = 0f;
            player.PoisonTimer = 0f;
            player.WebbedTimer = 0f;
            player.ChilledTimer = 0f;
            if (player.Zone == ZoneId.Wilds)
            {
                player.X = 0f;
                player.Z = 9.2f;
            }
            else
            {
                player.X = 0f;
                player.Z = -12.8f;
            }
            Emit(player, ActionKind.Interact, ElementType.Frost, player.X, player.Z, "护体灵符 · 撤回阵口", colorHex: "#ffe69c");
            SetNotice($"⚠ {player.Name} 遭 {attackerName}「{skillName}」重创，护体灵符自动触发，已撤回阵口调息！");
        }
    }

    private void UpdatePlayer(ActorState actor, float dt, float nowF)
    {
        // Tick burn / poison DoT
        if (actor.BurnTimer > 0f)
        {
            actor.BurnTimer = MathF.Max(0f, actor.BurnTimer - dt);
            actor.BurnTickTimer -= dt;
            if (actor.BurnTickTimer <= 0f)
            {
                actor.BurnTickTimer = 0.9f;
                actor.Hp = Math.Max(1, actor.Hp - 4);
                Emit(actor, ActionKind.Interact, ElementType.Fire, actor.X, actor.Z, "灼伤 -4", colorHex: "#ff8c5a");
            }
        }
        if (actor.PoisonTimer > 0f)
        {
            actor.PoisonTimer = MathF.Max(0f, actor.PoisonTimer - dt);
            actor.PoisonTickTimer -= dt;
            if (actor.PoisonTickTimer <= 0f)
            {
                actor.PoisonTickTimer = 1.0f;
                actor.Hp = Math.Max(1, actor.Hp - 4);
                Emit(actor, ActionKind.Interact, ElementType.None, actor.X, actor.Z, "毒伤 -4", colorHex: "#c4e673");
            }
        }

        if (UpdateMortalWork(actor)) return;

        var input = actor.LastInput;
        var aimLen = MathF.Sqrt(input.AimX * input.AimX + input.AimZ * input.AimZ);
        if (aimLen > 0.01f)
        {
            actor.FacingX = input.AimX / aimLen;
            actor.FacingZ = input.AimZ / aimLen;
        }

        var def = Realms.Get(actor.RealmRank);
        if (actor.BoardedBoatId != 0)
        {
            ProcessPlayerActions(actor, def, nowF);
            return;
        }

        var moveX = input.MoveX;
        var moveZ = input.MoveZ;
        var moveLen = MathF.Sqrt(moveX * moveX + moveZ * moveZ);
        if (moveLen > 1f)
        {
            moveX /= moveLen;
            moveZ /= moveLen;
        }

        var speedMult = 1.0f;
        if (actor.IsFlying && actor.RealmRank >= 1) speedMult *= 1.48f;
        if (actor.WebbedTimer > 0f) speedMult *= 0.45f;
        else if (actor.ChilledTimer > 0f) speedMult *= 0.72f;

        var speed = actor.DodgeTimer > 0f ? def.MoveSpeed * 2.55f : def.MoveSpeed * speedMult;
        var dirX = actor.DodgeTimer > 0f ? (moveLen > 0.1f ? moveX : actor.FacingX) : moveX;
        var dirZ = actor.DodgeTimer > 0f ? (moveLen > 0.1f ? moveZ : actor.FacingZ) : moveZ;

        var position = new Vector2(actor.X, actor.Z);
        var nextPosition = position + new Vector2(dirX, dirZ) * speed * dt;
        var walking = moveLen > 0.05f;

        if (actor.DodgeTimer <= 0f && actor.PendingDestination is { } destination)
            StartPlayerPath(actor, destination);

        var path = actor.DodgeTimer <= 0f ? actor.MovePath : null;
        if (path is { Count: > 0 })
        {
            var waypoint = path.Peek();
            var delta = waypoint - position;
            var distance = delta.Length();
            nextPosition = distance <= speed * dt ? waypoint : position + delta * (speed * dt / distance);
            walking = distance > 0.01f;
            if (walking && actor.PendingActions.Count == 0)
            {
                actor.FacingX = delta.X / distance;
                actor.FacingZ = delta.Y / distance;
            }
        }

        (actor.X, actor.Z) = WorldCollisions.ResolvePosition(nextPosition.X, nextPosition.Y, actor.Zone);
        actor.Stage = walking ? ActorStage.Walk : ActorStage.Idle;

        // Keep players from clipping through living sparring dummy or living beasts
        foreach (var other in _actors.Values)
        {
            if (!BlocksPlayerMovement(other, actor.Zone)) continue;
            var otherRadius = MovementObstacleRadius(other);
            var dx = actor.X - other.X;
            var dz = actor.Z - other.Z;
            var minDist = WorldCollisions.PlayerRadius + otherRadius;
            var d2 = dx * dx + dz * dz;
            if (d2 < minDist * minDist && d2 > 0.0001f)
            {
                var d = MathF.Sqrt(d2);
                actor.X += (dx / d) * (minDist - d);
                actor.Z += (dz / d) * (minDist - d);
            }
        }

        if (path is { Count: > 0 })
        {
            (actor.X, actor.Z) = WorldCollisions.ResolvePosition(actor.X, actor.Z, actor.Zone);
            var actualPosition = new Vector2(actor.X, actor.Z);
            if (Vector2.DistanceSquared(actualPosition, path.Peek()) <= 0.0125f * 0.0125f)
            {
                path.Dequeue();
                actor.BlockedMoveTime = 0f;
                if (path.Count == 0) actor.MovePath = null;
            }
            else
            {
                // Replan after a sustained obstruction, such as a beast crossing a waypoint.
                actor.BlockedMoveTime = Vector2.DistanceSquared(actualPosition, nextPosition) > 0.0125f * 0.0125f
                    ? actor.BlockedMoveTime + dt
                    : 0f;
                if (actor.BlockedMoveTime >= 0.25f) StartPlayerPath(actor, path.Last());
            }
        }

        ProcessPlayerActions(actor, def, nowF);
    }

    private void ProcessPlayerActions(ActorState actor, RealmDef def, float nowF)
    {
        while (actor.PendingActions.TryDequeue(out var action))
            HandlePlayerAction(actor, action, def, nowF);
    }

    private static bool BlocksPlayerMovement(ActorState other, ZoneId zone) =>
        other.Zone == zone && other.Hp > 0 && (other.IsDummy || other.IsBeast);

    private static float MovementObstacleRadius(ActorState actor) => actor.BeastDef?.Radius ?? 0.85f;

    private static void CancelPlayerPath(ActorState actor)
    {
        actor.PendingDestination = null;
        actor.MovePath = null;
        actor.BlockedMoveTime = 0f;
    }

    private void StartPlayerPath(ActorState actor, Vector2 destination)
    {
        CancelPlayerPath(actor);
        var obstacles = _actors.Values
            .Where(other => BlocksPlayerMovement(other, actor.Zone))
            .Select(other => new CircleCollider2D(other.X, other.Z, MovementObstacleRadius(other)))
            .ToArray();
        var pathfinder = actor.Zone == ZoneId.Wilds ? _wildsPathfinder : _sanctuaryPathfinder;
        actor.MovePath = pathfinder.FindPath(new Vector2(actor.X, actor.Z), destination, obstacles);
    }

    private void HandlePlayerAction(ActorState actor, ActionKind action, RealmDef def, float nowF)
    {
        if (actor.BoardedBoatId != 0 && action is not (ActionKind.InteractBoat or ActionKind.SwitchZone)) return;

        switch (action)
        {
            case ActionKind.Dodge when actor.DodgeCooldown <= 0f:
                CancelPlayerPath(actor);
                actor.DodgeTimer = 0.25f;
                actor.InvulnTimer = 0.34f;
                actor.DodgeCooldown = 0.85f;
                actor.DashStartedAt = nowF;
                actor.DashOriginX = actor.X;
                actor.DashOriginZ = actor.Z;
                actor.PerfectEvadeSpent = false;
                actor.CombatStateDirty = true;
                Emit(actor, ActionKind.Dodge, actor.Element, actor.X, actor.Z, "身法闪避", tag: "dash");
                break;

            case ActionKind.SwordSlash when actor.AttackCooldown <= 0f:
                ExecuteSwordSlash(actor, def, nowF);
                break;

            case ActionKind.CastSpell when actor.SpellCooldown <= 0f:
                ExecuteElementalSpell(actor, def, nowF);
                break;

            case ActionKind.RingBell:
                ExecuteRingBell(actor, nowF);
                break;

            case ActionKind.MyriadSwords when actor.UltimateCooldown <= 0f:
                ExecuteMyriadSwords(actor, def, nowF, freeTrigger: false);
                break;

            case ActionKind.ToggleFlight:
                if (actor.RealmRank <= 0)
                {
                    SetNotice($"{actor.Name} 尚未引气：先过北桥引气入体或进入幽翠灵林解锁御剑疾行！");
                }
                else
                {
                    actor.IsFlying = !actor.IsFlying;
                    actor.CombatStateDirty = true;
                    Emit(actor, ActionKind.ToggleFlight, actor.Element, actor.X, actor.Z,
                        actor.IsFlying ? "御剑疾行！" : "收剑落地", tag: actor.IsFlying ? "flight_on" : "flight_off");
                }
                break;

            case ActionKind.SwitchZone when actor.InteractCooldown <= 0f:
                actor.InteractCooldown = 0.5f;
                SwitchPlayerZone(actor);
                break;

            case ActionKind.Interact when actor.InteractCooldown <= 0f:
                actor.InteractCooldown = 0.55f;
                HandleWorldInteract(actor);
                break;

            case ActionKind.InteractBoat when actor.InteractCooldown <= 0f:
                InteractWithHarborBoat(actor);
                break;
        }
    }

    private void ExecuteSwordSlash(ActorState actor, RealmDef def, float nowF)
    {
        var isCounter = actor.CounterReadyTimer > 0f;
        if (isCounter)
        {
            actor.CounterReadyTimer = 0f;
            actor.ComboStep = 3;
        }
        else
        {
            actor.ComboStep = actor.ComboResetTimer > 0f ? (actor.ComboStep % 3) + 1 : 1;
        }
        actor.ComboResetTimer = CombatRules.ComboResetSec;
        actor.AttackTimer = actor.ComboStep == 3 ? 0.30f : 0.22f;
        actor.AttackCooldown = actor.ComboStep == 3 ? 0.42f : 0.30f;
        actor.CombatStateDirty = true;

        var range = CombatRules.SwordComboRange(actor.ComboStep, isCounter);
        var baseDmg = (int)MathF.Round(CombatRules.SwordComboDamage(actor.ComboStep, isCounter) * def.DamageScale);
        var hitX = actor.X + actor.FacingX * (range * 0.62f);
        var hitZ = actor.Z + actor.FacingZ * (range * 0.62f);

        var slashTag = isCounter ? "slash:counter" : $"slash:{actor.ComboStep}";
        var slashLabel = isCounter ? "金光反击！" : actor.ComboStep == 3 ? "三段剑气！" : "";
        Emit(actor, ActionKind.SwordSlash, actor.RealmRank > 0 ? actor.Element : ElementType.None,
            hitX, hitZ, slashLabel, tag: slashTag, radius: range,
            colorHex: isCounter ? "#ffecad" : "");

        var contacts = 0;
        foreach (var target in _actors.Values)
        {
            if (!IsCombatTarget(actor, target)) continue;
            var dx = target.X - actor.X;
            var dz = target.Z - actor.Z;
            var targetRadius = target.IsBeast ? target.BeastDef!.Radius : 0.85f;
            var dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist > range + targetRadius) continue;

            var dot = dist > 0.05f ? (dx * actor.FacingX + dz * actor.FacingZ) / dist : 1f;
            if (dot < (actor.ComboStep == 3 ? -0.10f : 0.14f)) continue;

            contacts++;
            var poiseDmg = isCounter ? 20 : actor.ComboStep == 3 ? 12 : 4;
            DamageEnemy(actor, target, baseDmg, ElementType.None, poiseDmg,
                isCounter ? "反击" : actor.ComboStep == 3 ? "重斩" : "", nowF);

            // Knockback slightly on 3rd hit or counter
            if ((actor.ComboStep == 3 || isCounter) && dist > 0.05f)
            {
                var push = isCounter ? 0.65f : 0.38f;
                (target.X, target.Z) = WorldCollisions.ResolvePosition(
                    target.X + (dx / dist) * push,
                    target.Z + (dz / dist) * push,
                    target.Zone, targetRadius);
            }
        }

        if (contacts > 0)
        {
            if (isCounter) actor.DodgeCooldown = MathF.Max(0f, actor.DodgeCooldown - 0.37f);
            actor.Spirit = MathF.Min(actor.MaxSpirit, actor.Spirit + 4f * contacts);
            actor.SwordIntent += contacts;
            if (actor.RealmRank >= 1 && actor.SwordIntent >= CombatRules.SwordIntentThreshold)
            {
                actor.SwordIntent -= CombatRules.SwordIntentThreshold;
                ExecuteMyriadSwords(actor, def, nowF, freeTrigger: true);
            }
        }
    }

    private void ExecuteElementalSpell(ActorState actor, RealmDef def, float nowF)
    {
        if (actor.RealmRank <= 0)
        {
            SetNotice($"{actor.Name} 仍是凡人之躯：先在凡居坊完成 2 项生计去照灵镜测灵根，或前往北侧传送阵进入幽翠灵林借灵引气！");
            return;
        }
        if (actor.Spirit < CombatRules.SpellSpiritCost)
        {
            SetNotice($"灵力不足（施放「{CombatRules.SpellName(actor.Element)}」需要 {CombatRules.SpellSpiritCost} 点灵力）");
            return;
        }

        actor.Spirit -= CombatRules.SpellSpiritCost;
        actor.SpellCooldown = CombatRules.SpellCooldownSec;
        actor.CombatStateDirty = true;

        var reach = actor.Element == ElementType.Thunder ? 4.8f : 3.9f;
        var spellX = actor.X + actor.FacingX * reach;
        var spellZ = actor.Z + actor.FacingZ * reach;
        var radius = actor.Element switch
        {
            ElementType.Frost => 3.5f,
            ElementType.Fire => 3.1f,
            _ => 2.9f,
        };
        var spellName = CombatRules.SpellName(actor.Element);
        Emit(actor, ActionKind.CastSpell, actor.Element, spellX, spellZ, spellName,
            tag: $"spell:{actor.Element.ToString().ToLowerInvariant()}", radius: radius);

        var reacted = false;
        foreach (var target in _actors.Values)
        {
            if (!IsCombatTarget(actor, target)) continue;
            var targetRadius = target.IsBeast ? target.BeastDef!.Radius : 0.9f;
            if (!CombatRules.IsNear(spellX, spellZ, target.X, target.Z, radius + targetRadius)) continue;

            // Elemental weakness counter check (from xuejin-wendao beastElements)
            var isCounter = target.IsBeast && BeastCatalog.IsCounteredBy(target.BeastDef!.Element, actor.Element);
            var rawDmg = (int)MathF.Round((isCounter ? 54 : 34) * def.DamageScale);
            var poiseDmg = actor.Element == ElementType.Thunder ? 18 : isCounter ? 14 : 8;

            if (actor.Element == ElementType.Frost) target.ChilledTimer = MathF.Max(target.ChilledTimer, 2.4f);
            if (actor.Element == ElementType.Thunder) target.StunTimer = MathF.Max(target.StunTimer, 0.55f);

            var (remaining, reaction) = CombatRules.ApplyElement(target.MarkedElement, target.MarkedUntil, actor.Element, nowF);
            target.MarkedElement = remaining;
            target.MarkedUntil = remaining != ElementType.None ? nowF + CombatRules.ElementMarkDurationSec : 0f;

            var prefix = isCounter ? "克制" : CombatRules.ElementName(actor.Element);
            DamageEnemy(actor, target, rawDmg, actor.Element, poiseDmg, prefix, nowF);

            if (reaction is not null && !reacted)
            {
                reacted = true;
                TriggerElementReaction(actor, target, reaction.Value, nowF);
            }
        }
    }

    private void TriggerElementReaction(ActorState source, ActorState centerTarget, ElementReaction reaction, float nowF)
    {
        Emit(source, ActionKind.CastSpell, source.Element, centerTarget.X, centerTarget.Z,
            label: $"✦ {reaction.Name}！", tag: $"reaction:{reaction.Id}", radius: reaction.Radius);
        SetNotice($"✦ {source.Name} 在 {centerTarget.Name} 身上触发元素反应「{reaction.Name}」！造成范围破势爆发！");

        foreach (var foe in _actors.Values)
        {
            if (!IsCombatTarget(source, foe)) continue;
            if (!CombatRules.IsNear(centerTarget.X, centerTarget.Z, foe.X, foe.Z, reaction.Radius)) continue;
            DamageEnemy(source, foe, reaction.BonusDamage, source.Element, reaction.PoiseDamage, reaction.Name, nowF);
        }
    }

    private void ExecuteRingBell(ActorState actor, float nowF)
    {
        if (actor.RealmRank <= 0)
        {
            SetNotice($"{actor.Name} 尚未引气，无法催动镇魂铃。");
            return;
        }

        // First check if any nearby enemy is poise-broken -> EXECUTION!
        ActorState? execTarget = null;
        var bestDist = CombatRules.ExecutionRange * CombatRules.ExecutionRange;
        foreach (var foe in _actors.Values)
        {
            if (!IsCombatTarget(actor, foe) || foe.PoiseBrokenUntil <= nowF) continue;
            var dx = foe.X - actor.X;
            var dz = foe.Z - actor.Z;
            var d2 = dx * dx + dz * dz;
            if (d2 <= bestDist)
            {
                bestDist = d2;
                execTarget = foe;
            }
        }

        if (execTarget is not null)
        {
            execTarget.PoiseBrokenUntil = 0f;
            execTarget.Poise = execTarget.MaxPoise;
            execTarget.StunTimer = 0.9f;
            actor.InvulnTimer = MathF.Max(actor.InvulnTimer, 0.5f);
            actor.BellCooldown = MathF.Min(actor.BellCooldown, 2.0f);
            actor.CombatStateDirty = true;

            var execDmg = 74 + (int)MathF.Round(execTarget.MaxHp * 0.14f);
            Emit(actor, ActionKind.RingBell, ElementType.None, execTarget.X, execTarget.Z,
                label: "✦ 镇魂处决！", tag: "execution", radius: 4.5f, colorHex: "#ffde9e");
            DamageEnemy(actor, execTarget, execDmg, ElementType.None, poiseDamage: 0, labelPrefix: "处决", nowF);
            SetNotice($"✦ {actor.Name} 趁破势对 {execTarget.Name} 施展「镇魂处决」，造成 {execDmg} 点重创！");
            return;
        }

        if (actor.BellCooldown > 0f) return;

        actor.BellPressedAt = nowF;
        actor.BellCooldown = CombatRules.BellCooldownSec;
        actor.CombatStateDirty = true;

        Emit(actor, ActionKind.RingBell, ElementType.None, actor.X, actor.Z,
            label: "镇魂铃 · 震波", tag: "bell", radius: CombatRules.BellRadius, colorHex: "#ffd798");

        var interruptedCount = 0;
        foreach (var foe in _actors.Values)
        {
            if (!IsCombatTarget(actor, foe)) continue;
            if (!CombatRules.IsNear(actor.X, actor.Z, foe.X, foe.Z, CombatRules.BellRadius)) continue;

            var wasWinding = foe.Stage is ActorStage.Windup or ActorStage.Strike;
            foe.Stage = ActorStage.Recover;
            foe.StageTimer = 0.65f;
            foe.StageDuration = 0.65f;
            foe.StunTimer = MathF.Max(foe.StunTimer, wasWinding ? 1.35f : 0.75f);

            var dmg = wasWinding ? 36 : 22;
            var poise = wasWinding ? 34 : 16;
            DamageEnemy(actor, foe, dmg, ElementType.None, poise, wasWinding ? "破势打断" : "镇魂", nowF);
            if (wasWinding) interruptedCount++;
        }

        if (interruptedCount > 0)
        {
            SetNotice($"✦ {actor.Name} 摇响镇魂铃，成功打断 {interruptedCount} 只妖兽的蓄势招式！");
        }
    }

    private void ExecuteMyriadSwords(ActorState actor, RealmDef def, float nowF, bool freeTrigger)
    {
        if (actor.RealmRank <= 0)
        {
            SetNotice($"{actor.Name} 尚未引气，无法催动「万剑归宗」。");
            return;
        }
        if (!freeTrigger)
        {
            if (actor.Spirit < CombatRules.UltimateSpiritCost)
            {
                SetNotice($"灵力不足（「万剑归宗」需要 {CombatRules.UltimateSpiritCost} 点灵力）");
                return;
            }
            actor.Spirit -= CombatRules.UltimateSpiritCost;
            actor.UltimateCooldown = CombatRules.UltimateCooldownSec;
        }
        actor.CombatStateDirty = true;

        var nearbyTargets = _actors.Values
            .Where(t => IsCombatTarget(actor, t) && CombatRules.IsNear(actor.X, actor.Z, t.X, t.Z, 10.5f))
            .OrderBy(t => (t.X - actor.X) * (t.X - actor.X) + (t.Z - actor.Z) * (t.Z - actor.Z))
            .ToList();

        Emit(actor, ActionKind.MyriadSwords, actor.Element, actor.X, actor.Z,
            label: freeTrigger ? "✦ 剑意满盈 · 万剑归宗！" : "✦ 万剑归宗！",
            tag: "swords", radius: 4.2f, colorHex: "#f6dea7");

        if (nearbyTargets.Count == 0)
        {
            var fx = actor.X + actor.FacingX * 4.5f;
            var fz = actor.Z + actor.FacingZ * 4.5f;
            Emit(actor, ActionKind.MyriadSwords, actor.Element, fx, fz, "", tag: "sword_rain", radius: 2.8f, colorHex: "#f6dea7");
            return;
        }

        var strikeCount = 4;
        var dmgPerSword = (int)MathF.Round(24 * def.DamageScale);
        for (int i = 0; i < strikeCount; i++)
        {
            var foe = nearbyTargets[i % nearbyTargets.Count];
            if (foe.Hp <= 0) continue;
            Emit(actor, ActionKind.MyriadSwords, actor.Element, foe.X, foe.Z,
                label: "", tag: "sword_rain", radius: 2.2f, colorHex: "#f6dea7");
            DamageEnemy(actor, foe, dmgPerSword, ElementType.None, poiseDamage: 9, labelPrefix: "万剑", nowF);
        }
    }

    private void HandleWorldInteract(ActorState actor)
    {
        if (actor.Zone == ZoneId.Wilds)
        {
            var portal = CombatRules.WildsPortalZone;
            if (CombatRules.IsNear(actor.X, actor.Z, portal.X, portal.Z, portal.Radius))
            {
                SwitchPlayerZone(actor);
            }
            return;
        }

        // In Sanctuary: check North Teleport Array -> 幽翠灵林!
        var northPortal = CombatRules.SanctuaryPortalZone;
        if (CombatRules.IsNear(actor.X, actor.Z, northPortal.X, northPortal.Z, northPortal.Radius))
        {
            SwitchPlayerZone(actor);
            return;
        }

        // Check North Awakening Stele
        var altar = CombatRules.SpiritMirrorZone;
        if (!CombatRules.IsNear(actor.X, actor.Z, altar.X, altar.Z, altar.Radius))
            return;

        if (actor.RealmRank == 0)
        {
            if (string.IsNullOrEmpty(actor.Mortal.SpiritRoot))
            {
                SetNotice($"{actor.Name} 尚未测灵根：请先回南侧「山门凡居坊」完成任意 2 项生计，到「照灵镜」验出灵根后再来引气！");
                return;
            }
            PromoteRealm(actor, 1, $"✦ {actor.Name}（{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}）在问心坛引气入体，踏入「炼气一层」！已解锁三系灵诀、镇魂铃与万剑归宗。");
        }
        else if (actor.RealmRank < Realms.All.Count - 1)
        {
            var nextRank = actor.RealmRank + 1;
            var nextName = Realms.Get(nextRank).Name;
            PromoteRealm(actor, nextRank, $"✦ {actor.Name} 道心通明，破境晋升「{nextName}」！");
        }
        else
        {
            SetNotice($"{actor.Name} 已达当前测试最高境界「{Realms.Get(actor.RealmRank).Name}」。");
        }
    }

    private void PromoteRealm(ActorState actor, int rank, string notice)
    {
        actor.RealmRank = rank;
        var next = Realms.Get(rank);
        actor.MaxHp = next.MaxHp;
        actor.Hp = next.MaxHp;
        actor.MaxSpirit = next.MaxSpirit;
        actor.Spirit = next.MaxSpirit;
        actor.CombatStateDirty = true;
        SetNotice(notice);
        Emit(actor, ActionKind.Interact, ElementType.Thunder, actor.X, actor.Z, $"破境 · {next.Name}！");
    }

    public void SwitchPlayerZone(ActorState actor)
    {
        CancelPlayerPath(actor);
        actor.BoardedBoatId = 0;
        if (actor.Zone == ZoneId.Sanctuary)
        {
            actor.Zone = ZoneId.Wilds;
            actor.X = 0f;
            actor.Z = 7.5f;
            actor.FacingX = 0f;
            actor.FacingZ = -1f;
            actor.Hp = actor.MaxHp;
            if (actor.RealmRank == 0)
            {
                // Grant Mountain Gate Spirit Loan so players can immediately test all combat skills on the 17 beasts!
                PromoteRealm(actor, 1, $"✦ {actor.Name} 踏入「幽翠灵林」！山门借灵阵助你引气入体（炼气一层），解锁霜火雷灵诀、镇魂铃与万剑归宗！");
            }
            else
            {
                actor.Spirit = actor.MaxSpirit;
                SetNotice($"✦ {actor.Name} 御剑传送至「幽翠灵林」——林中栖息着全部 17 种野生妖兽，小心应对各自招式！");
            }
            actor.CombatStateDirty = true;
            Emit(actor, ActionKind.SwitchZone, ElementType.Frost, actor.X, actor.Z, "抵达幽翠灵林", tag: "portal");
        }
        else
        {
            actor.Zone = ZoneId.Sanctuary;
            actor.X = 0f;
            actor.Z = -67.8f;
            actor.FacingX = 0f;
            actor.FacingZ = 1f;
            actor.Hp = actor.MaxHp;
            actor.Spirit = actor.MaxSpirit;
            actor.BurnTimer = 0f;
            actor.PoisonTimer = 0f;
            actor.WebbedTimer = 0f;
            actor.ChilledTimer = 0f;
            actor.CombatStateDirty = true;
            SetNotice($"✦ {actor.Name} 经传送阵返回「尘仙山门」。");
            Emit(actor, ActionKind.SwitchZone, ElementType.Frost, actor.X, actor.Z, "返回尘仙山门", tag: "portal");
        }
    }

    private static bool IsCombatTarget(ActorState source, ActorState target)
    {
        if (target.Id == source.Id || target.Zone != source.Zone || target.Hp <= 0) return false;
        return target.IsDummy || target.IsBeast;
    }

    private void DamageEnemy(
        ActorState source,
        ActorState target,
        int damage,
        ElementType element,
        int poiseDamage,
        string labelPrefix,
        float nowF)
    {
        if (target.Hp <= 0) return;
        target.Hp = Math.Max(0, target.Hp - damage);
        if (target.IsBeast) target.Engaged = true;

        var label = string.IsNullOrEmpty(labelPrefix) ? $"-{damage}" : $"{labelPrefix} -{damage}";
        Emit(source, ActionKind.CastSpell, element, target.X, target.Z, label, tag: "hit");

        // Poise break check
        if (target.MaxPoise > 0 && poiseDamage > 0 && target.Hp > 0 && target.PoiseBrokenUntil <= nowF)
        {
            target.Poise = MathF.Max(0f, target.Poise - poiseDamage);
            target.PoiseRegenAfter = nowF + 6.0f;
            if (target.Poise <= 0f)
            {
                target.PoiseBrokenUntil = nowF + CombatRules.ExecutionWindowSec;
                target.Stage = ActorStage.Staggered;
                target.StunTimer = MathF.Max(target.StunTimer, CombatRules.ExecutionWindowSec);
                Emit(source, ActionKind.RingBell, ElementType.None, target.X, target.Z,
                    label: "✦ 破势！按 Q 处决", tag: "poise_break", radius: 2.8f, colorHex: "#ffe8a3");
                SetNotice($"✦ {target.Name} 已被破势！近身再按 Q 摇响镇魂铃可发动「镇魂处决」！ ");
            }
        }

        if (target.Hp > 0) return;

        target.Stage = ActorStage.Dead;
        target.PoiseBrokenUntil = 0f;
        if (target.IsDummy)
        {
            target.RespawnTimer = 4.0f;
            SetNotice($"演武石傀被 {source.Name} 击碎，4 秒后自动复原！");
            return;
        }

        if (target.IsBeast && target.BeastDef is { } beast)
        {
            target.StageTimer = 1.25f;
            target.StageDuration = 1.25f;
            target.RespawnTimer = 12.0f;
            var drop = beast.Drops[_rng.Next(beast.Drops.Count)];
            source.BeastDrops[drop.Id] = source.BeastDrops.GetValueOrDefault(drop.Id) + 1;
            source.SlainBeasts[beast.Id] = source.SlainBeasts.GetValueOrDefault(beast.Id) + 1;
            source.CombatStateDirty = true;

            Emit(source, ActionKind.Interact, ElementType.None, target.X, target.Z,
                label: $"获得 {drop.Name} ×1", tag: "drop", radius: 1.8f, colorHex: "#9ef5dc");
            SetNotice($"✦ {source.Name} 斩杀「{beast.Name}」，获得「{drop.Name}」×1（已存入储物袋，按 B 查看妖兽图鉴）！");
        }
    }

    private void Emit(
        ActorState source,
        ActionKind kind,
        ElementType element,
        float x,
        float z,
        string label,
        string tag = "",
        float radius = 0f,
        string colorHex = "",
        float? dirX = null,
        float? dirZ = null)
    {
        _frameEvents.Add(new CombatEffectEvent
        {
            EventId = _nextEventId++,
            SourceActorId = source.Id,
            Zone = source.Zone,
            Kind = kind,
            Element = element,
            X = MathF.Round(x, 2),
            Z = MathF.Round(z, 2),
            DirX = MathF.Round(dirX ?? source.FacingX, 2),
            DirZ = MathF.Round(dirZ ?? source.FacingZ, 2),
            Radius = MathF.Round(radius, 2),
            Tag = tag,
            ColorHex = colorHex,
            Label = label,
        });
    }
}
