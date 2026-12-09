using ChenxianJi.Core;

namespace ChenxianJi.Server;

public sealed class ActorState
{
    public int Id { get; init; }
    public string Name { get; set; } = "";
    public bool IsBot { get; init; }
    public bool IsDummy { get; init; }
    public int RealmRank { get; set; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public float Spirit { get; set; }
    public int MaxSpirit { get; set; }
    public float X { get; set; }
    public float Z { get; set; }
    public float FacingX { get; set; }
    public float FacingZ { get; set; } = -1f;
    public ElementType Element { get; set; } = ElementType.Frost;
    public ElementType MarkedElement { get; set; } = ElementType.None;
    public float MarkedUntil { get; set; }
    public float DodgeTimer { get; set; }
    public float DodgeCooldown { get; set; }
    public float AttackTimer { get; set; }
    public float AttackCooldown { get; set; }
    public float SpellCooldown { get; set; }
    public float InteractCooldown { get; set; }
    public float RespawnTimer { get; set; }
    public float PatrolAngle { get; set; }
    public MortalState Mortal { get; } = new();

    public ClientInputMessage LastInput { get; set; } = new();
    public Queue<ActionKind> PendingActions { get; } = new();

    private static float Round2(float v) => MathF.Round(v, 2);

    public ActorSnapshot ToSnapshot(float nowSec) => new()
    {
        Id = Id,
        Name = Name,
        IsBot = IsBot,
        RealmRank = RealmRank,
        Hp = Hp,
        MaxHp = MaxHp,
        Spirit = (int)MathF.Floor(Spirit),
        MaxSpirit = MaxSpirit,
        X = Round2(X),
        Z = Round2(Z),
        FacingX = Round2(FacingX),
        FacingZ = Round2(FacingZ),
        Element = Element,
        MarkedElement = MarkedUntil > nowSec ? MarkedElement : ElementType.None,
        DodgeTimer = Round2(DodgeTimer),
        AttackTimer = Round2(AttackTimer),
    };
}

public sealed class WorldSimulation
{
    private readonly Dictionary<int, ActorState> _actors = [];
    private readonly List<CombatEffectEvent> _frameEvents = [];
    private readonly Random _rng = new();
    private int _nextActorId = 100;
    private int _nextEventId = 1;
    private long _tick;
    private double _nowSec;
    private string _latestNotice = "欢迎来到《尘仙纪》——南侧「山门凡居坊」可种稻、垂钓、赶集、做木工、跑腿送货，完成两项后去「照灵镜」测灵根！";
    private bool _noticeDirty = true;

    public double NowSec => _nowSec;

    public WorldSimulation()
    {
        SpawnBot("巡山弟子·沈渡", realmRank: 1, x: 5.5f, z: -2.0f, isDummy: false);
        SpawnBot("演武石傀", realmRank: 2, x: 0f, z: -13.5f, isDummy: true);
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
            RealmRank = realmRank,
            Hp = isDummy ? 260 : def.MaxHp,
            MaxHp = isDummy ? 260 : def.MaxHp,
            Spirit = def.MaxSpirit,
            MaxSpirit = def.MaxSpirit,
            X = x,
            Z = z,
            FacingX = 0f,
            FacingZ = 1f,
        };
    }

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
            RealmRank = 0,
            Hp = mortal.MaxHp,
            MaxHp = mortal.MaxHp,
            Spirit = mortal.MaxSpirit,
            MaxSpirit = mortal.MaxSpirit,
            X = offsetX,
            Z = 8.2f,
            FacingX = 0f,
            FacingZ = 1f,
        };
        _actors[id] = actor;
        SetNotice($"{clean} 踏入了尘仙山门（当前身份：凡人）。");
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
            ? actor.Mortal.ToView(_nowSec, message)
            : null;
    }

    public (MortalStateView? View, string Notice) HandleMortalAction(int actorId, string siteId, string action)
    {
        if (!_actors.TryGetValue(actorId, out var actor))
            return (null, "");

        var (ok, message, restoredHp) = MortalRules.Act(actor.Mortal, siteId, action, _nowSec, _rng);
        if (restoredHp)
        {
            actor.Hp = actor.MaxHp;
        }
        if (ok)
        {
            if (action is "harvest" or "deliver" or "deliver-parcel" or "sell" or "sell-fish" or "reel" or "read-root")
            {
                var tag = action switch
                {
                    "harvest" => "+3 稻谷",
                    "reel" => "+1 鲜鱼",
                    "sell" => "+7 铜钱",
                    "sell-fish" => "+8 铜钱",
                    "deliver" => "+10 铜钱",
                    "deliver-parcel" => "+9 铜钱",
                    "read-root" => $"{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}",
                    _ => "",
                };
                if (!string.IsNullOrEmpty(tag))
                {
                    Emit(actor, ActionKind.Interact, action == "read-root" ? ElementType.Frost : ElementType.None, actor.X, actor.Z, tag);
                }
            }
            if (action == "read-root")
            {
                SetNotice($"✦ {actor.Name} 于照灵镜测得「{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}」！可随时过北桥引气入仙途。");
            }
        }
        return (actor.Mortal.ToView(_nowSec, message), message);
    }

    public void QueueInput(int actorId, ClientInputMessage input)
    {
        if (!_actors.TryGetValue(actorId, out var actor)) return;
        actor.LastInput = input;
        actor.Element = input.Element == ElementType.None ? ElementType.Frost : input.Element;
        if (input.Action != ActionKind.None && actor.PendingActions.Count < 4)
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

        var online = 0;
        var snapshots = new List<ActorSnapshot>(_actors.Count);
        foreach (var actor in _actors.Values)
        {
            if (!actor.IsBot) online++;
            snapshots.Add(actor.ToSnapshot(nowF));
        }

        return new WorldSnapshotMessage
        {
            Tick = _tick,
            OnlinePlayers = online,
            Actors = snapshots,
            Events = [.. _frameEvents],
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
        actor.AttackTimer = MathF.Max(0f, actor.AttackTimer - dt);
        actor.AttackCooldown = MathF.Max(0f, actor.AttackCooldown - dt);
        actor.SpellCooldown = MathF.Max(0f, actor.SpellCooldown - dt);
        actor.InteractCooldown = MathF.Max(0f, actor.InteractCooldown - dt);

        if (actor.MaxSpirit > 0)
        {
            actor.Spirit = MathF.Min(actor.MaxSpirit, actor.Spirit + 9.5f * dt);
        }

        if (actor.IsDummy)
        {
            if (actor.Hp <= 0)
            {
                actor.RespawnTimer -= dt;
                if (actor.RespawnTimer <= 0f)
                {
                    actor.Hp = actor.MaxHp;
                    actor.MarkedElement = ElementType.None;
                    actor.MarkedUntil = 0f;
                    Emit(actor, ActionKind.Interact, ElementType.None, actor.X, actor.Z, "石傀复原");
                }
            }
            return;
        }

        if (actor.IsBot)
        {
            actor.PatrolAngle += dt * 0.45f;
            var targetX = 5.4f + MathF.Cos(actor.PatrolAngle) * 2.1f;
            var targetZ = -4.2f + MathF.Sin(actor.PatrolAngle) * 2.1f;
            var dx = targetX - actor.X;
            var dz = targetZ - actor.Z;
            var len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > 0.05f)
            {
                actor.FacingX = dx / len;
                actor.FacingZ = dz / len;
                actor.X += actor.FacingX * 2.4f * dt;
                actor.Z += actor.FacingZ * 2.4f * dt;
            }
            return;
        }

        var input = actor.LastInput;
        var aimLen = MathF.Sqrt(input.AimX * input.AimX + input.AimZ * input.AimZ);
        if (aimLen > 0.01f)
        {
            actor.FacingX = input.AimX / aimLen;
            actor.FacingZ = input.AimZ / aimLen;
        }

        var def = Realms.Get(actor.RealmRank);
        var moveX = input.MoveX;
        var moveZ = input.MoveZ;
        var moveLen = MathF.Sqrt(moveX * moveX + moveZ * moveZ);
        if (moveLen > 1f)
        {
            moveX /= moveLen;
            moveZ /= moveLen;
        }

        var speed = actor.DodgeTimer > 0f ? def.MoveSpeed * 2.45f : def.MoveSpeed;
        var dirX = actor.DodgeTimer > 0f ? (moveLen > 0.1f ? moveX : actor.FacingX) : moveX;
        var dirZ = actor.DodgeTimer > 0f ? (moveLen > 0.1f ? moveZ : actor.FacingZ) : moveZ;

        var nextX = actor.X + dirX * speed * dt;
        var nextZ = actor.Z + dirZ * speed * dt;
        (actor.X, actor.Z) = WorldCollisions.ResolvePosition(nextX, nextZ);

        // Also keep players from clipping through the living sparring stone puppet
        foreach (var other in _actors.Values)
        {
            if (!other.IsDummy || other.Hp <= 0) continue;
            var dx = actor.X - other.X;
            var dz = actor.Z - other.Z;
            const float minDist = WorldCollisions.PlayerRadius + 0.85f;
            var d2 = dx * dx + dz * dz;
            if (d2 < minDist * minDist && d2 > 0.0001f)
            {
                var d = MathF.Sqrt(d2);
                actor.X += (dx / d) * (minDist - d);
                actor.Z += (dz / d) * (minDist - d);
            }
        }

        while (actor.PendingActions.Count > 0)
        {
            var action = actor.PendingActions.Dequeue();
            HandlePlayerAction(actor, action, def, nowF);
        }
    }

    private void HandlePlayerAction(ActorState actor, ActionKind action, RealmDef def, float nowF)
    {
        switch (action)
        {
            case ActionKind.Dodge when actor.DodgeCooldown <= 0f:
                actor.DodgeTimer = 0.24f;
                actor.DodgeCooldown = 0.95f;
                Emit(actor, ActionKind.Dodge, actor.Element, actor.X, actor.Z, "身法闪避");
                break;

            case ActionKind.SwordSlash when actor.AttackCooldown <= 0f:
                actor.AttackTimer = 0.22f;
                actor.AttackCooldown = 0.34f;
                var hitX = actor.X + actor.FacingX * 2.1f;
                var hitZ = actor.Z + actor.FacingZ * 2.1f;
                Emit(actor, ActionKind.SwordSlash, actor.RealmRank > 0 ? actor.Element : ElementType.None, hitX, hitZ, "");
                ApplyDamageArea(actor, hitX, hitZ, radius: 2.3f, baseDamage: (int)(18 * def.DamageScale), ElementType.None, nowF);
                break;

            case ActionKind.CastSpell when actor.SpellCooldown <= 0f:
                if (actor.RealmRank <= 0)
                {
                    SetNotice($"{actor.Name} 仍是凡人之躯：先在凡居坊完成 2 项生计去照灵镜测灵根，再过北桥引气入体！");
                    break;
                }
                if (actor.Spirit < 22f) break;
                actor.Spirit -= 22f;
                actor.SpellCooldown = 1.4f;
                var spellX = actor.X + actor.FacingX * 3.8f;
                var spellZ = actor.Z + actor.FacingZ * 3.8f;
                var spellName = actor.Element switch
                {
                    ElementType.Frost => "寒魄新星",
                    ElementType.Fire => "离火龙卷",
                    ElementType.Thunder => "惊雷剑气",
                    _ => "灵诀",
                };
                Emit(actor, ActionKind.CastSpell, actor.Element, spellX, spellZ, spellName);
                ApplyDamageArea(actor, spellX, spellZ, radius: 3.1f, baseDamage: (int)(28 * def.DamageScale), actor.Element, nowF);
                break;

            case ActionKind.Interact when actor.InteractCooldown <= 0f:
                actor.InteractCooldown = 0.6f;
                HandleNorthMonumentInteract(actor);
                break;
        }
    }

    private void HandleNorthMonumentInteract(ActorState actor)
    {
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
            actor.RealmRank = 1;
            var next = Realms.Get(1);
            actor.MaxHp = next.MaxHp;
            actor.Hp = next.MaxHp;
            actor.MaxSpirit = next.MaxSpirit;
            actor.Spirit = next.MaxSpirit;
            SetNotice($"✦ {actor.Name}（{actor.Mortal.SpiritRoot} · {actor.Mortal.MortalTalent}）在问心坛引气入体，踏入「炼气一层」！已解锁霜/火/雷灵诀。");
            Emit(actor, ActionKind.Interact, ElementType.Thunder, actor.X, actor.Z, "引气入体 · 炼气！");
        }
        else if (actor.RealmRank < Realms.All.Count - 1)
        {
            actor.RealmRank++;
            var next = Realms.Get(actor.RealmRank);
            actor.MaxHp = next.MaxHp;
            actor.Hp = next.MaxHp;
            actor.MaxSpirit = next.MaxSpirit;
            actor.Spirit = next.MaxSpirit;
            SetNotice($"✦ {actor.Name} 道心通明，破境晋升「{next.Name}」！");
            Emit(actor, ActionKind.Interact, ElementType.Fire, actor.X, actor.Z, $"破境 · {next.Name}！");
        }
        else
        {
            SetNotice($"{actor.Name} 已达当前测试最高境界「{Realms.Get(actor.RealmRank).Name}」。");
        }
    }

    private void ApplyDamageArea(ActorState source, float cx, float cz, float radius, int baseDamage, ElementType element, float nowF)
    {
        foreach (var target in _actors.Values)
        {
            if (target.Id == source.Id || !target.IsDummy || target.Hp <= 0) continue;
            if (!CombatRules.IsNear(cx, cz, target.X, target.Z, radius)) continue;

            var totalDamage = baseDamage;
            var label = $"-{totalDamage}";
            if (element != ElementType.None)
            {
                var (remaining, reaction) = CombatRules.ApplyElement(target.MarkedElement, target.MarkedUntil, element, nowF);
                target.MarkedElement = remaining;
                target.MarkedUntil = remaining != ElementType.None ? nowF + CombatRules.ElementMarkDurationSec : 0f;
                if (reaction is not null)
                {
                    totalDamage += reaction.Value.BonusDamage;
                    label = $"{reaction.Value.Name} -{totalDamage}";
                    SetNotice($"✦ {source.Name} 在演武石傀上触发了「{reaction.Value.Name}」造成 {totalDamage} 伤害！");
                }
                else
                {
                    label = $"{CombatRules.ElementName(element)} -{totalDamage}";
                }
            }

            target.Hp = Math.Max(0, target.Hp - totalDamage);
            Emit(source, ActionKind.CastSpell, element, target.X, target.Z, label);
            if (target.Hp == 0)
            {
                target.RespawnTimer = 4.0f;
                SetNotice($"演武石傀被 {source.Name} 击碎，4 秒后自动复原！");
            }
        }
    }

    private void Emit(ActorState source, ActionKind kind, ElementType element, float x, float z, string label)
    {
        _frameEvents.Add(new CombatEffectEvent
        {
            EventId = _nextEventId++,
            SourceActorId = source.Id,
            Kind = kind,
            Element = element,
            X = MathF.Round(x, 2),
            Z = MathF.Round(z, 2),
            DirX = MathF.Round(source.FacingX, 2),
            DirZ = MathF.Round(source.FacingZ, 2),
            Label = label,
        });
    }
}
