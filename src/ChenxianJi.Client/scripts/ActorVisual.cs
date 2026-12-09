using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual : Node3D
{
    private static readonly Dictionary<string, PackedScene?> ModelCache = [];

    private readonly Node3D _modelRoot = new();
    private Node3D? _rigNode;
    private Node3D? _torso;
    private Node3D? _head;
    private Node3D? _ponytail;
    private Node3D? _cape;
    private Node3D? _leftLeg;
    private Node3D? _rightLeg;
    private Node3D? _leftArm;
    private Node3D? _rightArm;

    // Beast-specific articulated joints & live telegraph
    private Node3D? _beastBody;
    private Node3D? _beastNeck;
    private Node3D? _beastHead;
    private Node3D? _beastJaw;
    private Node3D? _beastActL;
    private Node3D? _beastActR;
    private Node3D? _beastTail;
    private Node3D? _beastLegFL;
    private Node3D? _beastLegFR;
    private Node3D? _beastLegBL;
    private Node3D? _beastLegBR;
    private MeshInstance3D? _telegraphMesh;
    private StandardMaterial3D? _telegraphMat;
    private BeastDef? _beastDef;

    // Human extras (aura ring, flying sword, counter ring)
    private MeshInstance3D? _auraRing;
    private Node3D? _flyingSword;
    private MeshInstance3D? _counterHalo;

    private readonly Label3D _nameLabel = new();
    private Label3D? _statusLabel;

    private Vector3 _targetPos;
    private float _targetYaw;
    private float _walkPhase;
    private float _idleTime;
    private int _lastRealmRank = -1;
    private bool _isLocal;
    private bool _isBot;
    private bool _isDummy;
    private bool _isBeast;
    private bool _isDodging;
    private bool _isAttacking;
    private bool _isFlying;
    private bool _counterReady;
    private int _comboStep;
    private ActorStage _stage = ActorStage.Idle;
    private float _stageProgress;
    private bool _isDead;

    private static Node3D? LoadModelScene(string stem)
    {
        if (!ModelCache.TryGetValue(stem, out var packed))
        {
            packed = GD.Load<PackedScene>($"res://assets/models/{stem}.glb");
            ModelCache[stem] = packed;
        }
        return packed?.Instantiate<Node3D>();
    }

    public static Node3D CreateSculptedResident(Color robeColor, Color trimColor, Color sashColor)
    {
        var inst = LoadModelScene("char_resident");
        if (inst is null) return new Node3D();
        TintMaterials(inst, robeColor, trimColor, sashColor, null);
        return inst;
    }

    public void Init(ActorSnapshot snap, bool isLocal, SystemFont font)
    {
        _isLocal = isLocal;
        _isBot = snap.IsBot;
        _isDummy = snap.Name.Contains("石傀");
        _beastDef = BeastCatalog.Get(snap.Species);
        _isBeast = _beastDef is not null;

        Position = new Vector3(snap.X, 0f, snap.Z);
        _targetPos = Position;

        var shadowSize = _isDummy ? 2.3f : _isBeast ? MathF.Max(1.35f, _beastDef!.Radius * 2.5f) : 1.35f;
        WorldBuilder.AddShadowDisc(this, shadowSize, 0.48f);
        AddChild(_modelRoot);

        if (_isDummy)
        {
            MountGolemRig();
        }
        else if (_isBeast)
        {
            MountBeastRig(_beastDef!);
        }

        var labelY = _isDummy ? 3.15f : _isBeast ? BeastLabelHeight(_beastDef!.Id) : 2.36f;
        _nameLabel.Position = new Vector3(0, labelY, 0);
        _nameLabel.Font = font;
        _nameLabel.FontSize = _isBeast ? 26 : 28;
        _nameLabel.OutlineSize = 7;
        _nameLabel.PixelSize = 0.0092f;
        _nameLabel.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        AddChild(_nameLabel);

        if (_isBeast || _isDummy)
        {
            _statusLabel = new Label3D
            {
                Position = new Vector3(0, labelY + 0.34f, 0),
                Font = font,
                FontSize = 24,
                OutlineSize = 6,
                PixelSize = 0.009f,
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                Visible = false,
            };
            AddChild(_statusLabel);
        }

        ApplySnapshot(snap, snapImmediate: true);
    }

    private static float BeastLabelHeight(string id) => id switch
    {
        "elephant" => 2.65f,
        "dragon" => 2.55f,
        "crane" or "deer" or "bear" or "ox" or "lion" => 2.15f,
        "bat" => 2.10f,
        _ => 1.75f,
    };

    private void MountGolemRig()
    {
        var golem = LoadModelScene("boss_golem");
        if (golem is null) return;
        _rigNode = golem;
        _modelRoot.AddChild(golem);
        BindHumanJoints(golem);
    }

    private void MountBeastRig(BeastDef def)
    {
        var rig = LoadModelScene($"beast_{def.Id}");
        if (rig is null) return;
        _rigNode = rig;
        _modelRoot.AddChild(rig);
        _beastBody = rig.FindChild("Body", recursive: true, owned: false) as Node3D;
        _beastNeck = rig.FindChild("Neck", recursive: true, owned: false) as Node3D;
        _beastHead = rig.FindChild("Head", recursive: true, owned: false) as Node3D;
        _beastJaw = rig.FindChild("Jaw", recursive: true, owned: false) as Node3D;
        _beastActL = rig.FindChild("ActionL", recursive: true, owned: false) as Node3D;
        _beastActR = rig.FindChild("ActionR", recursive: true, owned: false) as Node3D;
        _beastTail = rig.FindChild("Tail", recursive: true, owned: false) as Node3D;
        _beastLegFL = rig.FindChild("LegFL", recursive: true, owned: false) as Node3D;
        _beastLegFR = rig.FindChild("LegFR", recursive: true, owned: false) as Node3D;
        _beastLegBL = rig.FindChild("LegBL", recursive: true, owned: false) as Node3D;
        _beastLegBR = rig.FindChild("LegBR", recursive: true, owned: false) as Node3D;

        // Ground attack telegraph matching BeastAreaShape (Lane / Circle / Sector)
        var teleColor = Color.FromHtml(def.ColorHex);
        _telegraphMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(teleColor.R, teleColor.G, teleColor.B, 0.32f),
            EmissionEnabled = true,
            Emission = teleColor,
            EmissionEnergyMultiplier = 1.6f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };

        Mesh shapeMesh;
        Vector3 offset;
        if (def.AreaShape == BeastAreaShape.Circle)
        {
            shapeMesh = new CylinderMesh { TopRadius = def.Reach, BottomRadius = def.Reach, Height = 0.03f, RadialSegments = 24 };
            offset = new Vector3(def.AreaOffsetX, 0.05f, def.AreaOffsetZ);
        }
        else if (def.AreaShape == BeastAreaShape.Sector)
        {
            shapeMesh = BuildSectorMesh(def.Reach, def.SectorStartRad, def.SectorSweepRad);
            offset = new Vector3(def.AreaOffsetX, 0.05f, def.AreaOffsetZ);
        }
        else
        {
            shapeMesh = new PlaneMesh { Size = new Vector2(def.Spread * 2f, def.Reach) };
            offset = new Vector3(0f, 0.05f, def.Reach * 0.56f);
        }

        _telegraphMesh = new MeshInstance3D
        {
            Position = offset,
            Mesh = shapeMesh,
            MaterialOverride = _telegraphMat,
            Visible = false,
        };
        _modelRoot.AddChild(_telegraphMesh);
    }

    private static ArrayMesh BuildSectorMesh(float radius, float startRad, float sweepRad)
    {
        const int segs = 20;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < segs; i++)
        {
            var a0 = startRad + sweepRad * (i / (float)segs);
            var a1 = startRad + sweepRad * ((i + 1) / (float)segs);
            st.AddVertex(Vector3.Zero);
            st.AddVertex(new Vector3(MathF.Sin(a0) * radius, 0f, MathF.Cos(a0) * radius));
            st.AddVertex(new Vector3(MathF.Sin(a1) * radius, 0f, MathF.Cos(a1) * radius));
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private void BindHumanJoints(Node3D rig)
    {
        _torso = rig.FindChild("Torso", recursive: true, owned: false) as Node3D;
        _head = rig.FindChild("Head", recursive: true, owned: false) as Node3D;
        _ponytail = rig.FindChild("Ponytail", recursive: true, owned: false) as Node3D;
        _cape = rig.FindChild("CapeScarf", recursive: true, owned: false) as Node3D;
        _leftLeg = rig.FindChild("LegL", recursive: true, owned: false) as Node3D;
        _rightLeg = rig.FindChild("LegR", recursive: true, owned: false) as Node3D;
        _leftArm = rig.FindChild("ArmL", recursive: true, owned: false) as Node3D;
        _rightArm = rig.FindChild("ArmR", recursive: true, owned: false) as Node3D;
    }

    public void ApplySnapshot(ActorSnapshot snap, bool snapImmediate = false)
    {
        _targetPos = new Vector3(snap.X, 0f, snap.Z);
        if (snapImmediate)
        {
            Position = _targetPos;
        }

        if (MathF.Abs(snap.FacingX) + MathF.Abs(snap.FacingZ) > 0.01f)
        {
            _targetYaw = MathF.Atan2(snap.FacingX, snap.FacingZ);
        }

        _isDodging = snap.DodgeTimer > 0f;
        _isAttacking = snap.AttackTimer > 0f;
        _isFlying = snap.IsFlying;
        _counterReady = snap.CounterReady;
        _comboStep = snap.ComboStep;
        _stage = snap.Stage;
        _stageProgress = snap.StageProgress;
        _isDead = snap.Hp <= 0 || snap.Stage == ActorStage.Dead;

        Visible = !_isDead;

        if (!_isDummy && !_isBeast && _lastRealmRank != snap.RealmRank)
        {
            _lastRealmRank = snap.RealmRank;
            RebuildHumanRig(snap.RealmRank);
        }

        if (_flyingSword is not null) _flyingSword.Visible = _isFlying && !_isDead;
        if (_counterHalo is not null) _counterHalo.Visible = _counterReady && !_isDead;

        var markTag = snap.MarkedElement != ElementType.None
            ? $" [{CombatRules.ElementName(snap.MarkedElement)}印]"
            : "";

        if (_isBeast && _beastDef is { } bd)
        {
            var elInfo = BeastCatalog.GetElementInfo(bd.Element);
            var elPrefix = bd.Element == BeastElement.None ? "" : $"[{elInfo.Label}] ";
            var poiseTag = snap.MaxPoise > 0 ? $" 势{snap.Poise}/{snap.MaxPoise}" : "";
            _nameLabel.Text = $"{elPrefix}{bd.Name} · {snap.Hp}/{snap.MaxHp}{poiseTag}{markTag}";
            _nameLabel.Modulate = Color.FromHtml(bd.ColorHex).Lightened(0.18f);

            if (_statusLabel is not null)
            {
                if (_stage == ActorStage.Staggered)
                {
                    _statusLabel.Text = "★ 破势！按 Q 镇魂处决";
                    _statusLabel.Modulate = new Color(1.0f, 0.90f, 0.45f);
                    _statusLabel.Visible = true;
                }
                else if (_stage == ActorStage.Windup)
                {
                    _statusLabel.Text = $"⚠ 蓄势 · {bd.SkillName}（Q 弹反/打断）";
                    _statusLabel.Modulate = new Color(1.0f, 0.72f, 0.42f);
                    _statusLabel.Visible = true;
                }
                else
                {
                    _statusLabel.Visible = false;
                }
            }
        }
        else if (_isDummy)
        {
            var poiseTag = snap.MaxPoise > 0 ? $" 势{snap.Poise}/{snap.MaxPoise}" : "";
            _nameLabel.Text = $"{snap.Name} · HP {snap.Hp}/{snap.MaxHp}{poiseTag}{markTag}";
            _nameLabel.Modulate = new Color(1.0f, 0.70f, 0.58f);
            if (_statusLabel is not null)
            {
                _statusLabel.Visible = _stage == ActorStage.Staggered;
                _statusLabel.Text = "★ 破势！按 Q 镇魂处决";
                _statusLabel.Modulate = new Color(1.0f, 0.90f, 0.45f);
            }
        }
        else
        {
            var realmTag = Realms.Get(snap.RealmRank).Name;
            var flyTag = _isFlying ? " [御剑]" : "";
            _nameLabel.Text = $"{snap.Name} · {realmTag}{flyTag}{markTag}";
            _nameLabel.Modulate = _isLocal
                ? new Color(1.0f, 0.94f, 0.72f)
                : new Color(0.86f, 0.94f, 1.0f);
        }
    }

    private void RebuildHumanRig(int realmRank)
    {
        if (_rigNode is not null)
        {
            _rigNode.QueueFree();
            _rigNode = null;
        }

        var isMortal = realmRank <= 0;
        var stem = isMortal ? "char_mortal" : "char_cultivator";
        var rig = LoadModelScene(stem);
        if (rig is null) return;

        var bladeColor = realmRank switch
        {
            1 => new Color(0.54f, 0.92f, 1.0f),
            2 => new Color(0.46f, 0.96f, 0.78f),
            3 => new Color(1.0f, 0.80f, 0.40f),
            _ => new Color(0.84f, 0.64f, 1.0f),
        };

        if (isMortal)
        {
            var robe = _isLocal ? new Color(0.68f, 0.58f, 0.45f) : new Color(0.58f, 0.50f, 0.40f);
            TintMaterials(rig, robe, new Color(0.46f, 0.39f, 0.31f), new Color(0.32f, 0.25f, 0.19f), null);
        }
        else
        {
            var robe = _isLocal
                ? new Color(0.90f, 0.88f, 0.82f)
                : _isBot
                    ? new Color(0.56f, 0.72f, 0.82f)
                    : new Color(0.80f, 0.87f, 0.92f);
            var trim = _isBot ? new Color(0.28f, 0.48f, 0.62f) : new Color(0.44f, 0.68f, 0.78f);
            var sash = new Color(0.14f, 0.24f, 0.34f);
            TintMaterials(rig, robe, trim, sash, bladeColor);
        }

        _rigNode = rig;
        _modelRoot.AddChild(rig);
        BindHumanJoints(rig);

        if (_auraRing is null)
        {
            _auraRing = new MeshInstance3D
            {
                Position = new Vector3(0, 0.045f, 0),
                Mesh = new PlaneMesh { Size = new Vector2(1.75f, 1.75f) },
                Visible = false,
            };
            AddChild(_auraRing);
        }

        _auraRing.Visible = !isMortal;
        if (!isMortal)
        {
            _auraRing.MaterialOverride = ArtKit.CreateRuneRingMat(new Color(bladeColor.R, bladeColor.G, bladeColor.B, 0.85f), speed: 0.75f);
        }

        // Floating spirit sword beneath feet for 御剑疾行
        if (_flyingSword is null && !isMortal)
        {
            _flyingSword = new Node3D { Position = new Vector3(0, 0.16f, 0), Visible = _isFlying };
            var bladeMat = WorldBuilder.MakeMat(bladeColor, 0.15f, metallic: 0.5f, emission: bladeColor, emissionEnergy: 2.2f);
            var hiltMat = WorldBuilder.MakeMat(new Color(0.86f, 0.72f, 0.38f), 0.32f, metallic: 0.7f);
            _flyingSword.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(0.22f, 0.05f, 1.95f) },
                MaterialOverride = bladeMat,
            });
            _flyingSword.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 0, -0.78f),
                Mesh = new BoxMesh { Size = new Vector3(0.56f, 0.08f, 0.10f) },
                MaterialOverride = hiltMat,
            });
            _modelRoot.AddChild(_flyingSword);
        }

        // Golden halo for 完美闪避反击就绪
        if (_counterHalo is null && _isLocal)
        {
            _counterHalo = new MeshInstance3D
            {
                Position = new Vector3(0, 0.08f, 0),
                Mesh = new PlaneMesh { Size = new Vector2(2.3f, 2.3f) },
                MaterialOverride = ArtKit.CreateRuneRingMat(new Color(1.0f, 0.90f, 0.45f, 0.95f), speed: 2.4f),
                Visible = _counterReady,
            };
            AddChild(_counterHalo);
        }
    }

    private static void TintMaterials(Node node, Color robe, Color trim, Color sash, Color? bladeGlow)
    {
        if (node is MeshInstance3D mi && mi.Mesh is not null)
        {
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var mat = mi.GetActiveMaterial(s);
                if (mat is not StandardMaterial3D std) continue;
                var mname = std.ResourceName;
                if (mname is "Char_RobeMain" or "Char_RobeTrim" or "Char_Sash" or "Char_BladeGlow")
                {
                    var dup = (StandardMaterial3D)std.Duplicate();
                    if (mname == "Char_RobeMain") dup.AlbedoColor = robe;
                    else if (mname == "Char_RobeTrim") dup.AlbedoColor = trim;
                    else if (mname == "Char_Sash") dup.AlbedoColor = sash;
                    else if (mname == "Char_BladeGlow" && bladeGlow is not null)
                    {
                        dup.AlbedoColor = bladeGlow.Value;
                        dup.EmissionEnabled = true;
                        dup.Emission = bladeGlow.Value;
                        dup.EmissionEnergyMultiplier = 1.85f;
                    }
                    mi.SetSurfaceOverrideMaterial(s, dup);
                }
            }
        }
        foreach (Node child in node.GetChildren())
        {
            TintMaterials(child, robe, trim, sash, bladeGlow);
        }
    }

    public override void _Process(double delta)
    {
        if (_isDead) return;
        var dt = (float)delta;
        _idleTime += dt;
        var prev = Position;
        Position = Position.Lerp(_targetPos, MathF.Min(1f, dt * 15f));
        var moveSpeed = Position.DistanceTo(prev) / MathF.Max(0.001f, dt);
        var moving = Math.Clamp(moveSpeed / 4.0f, 0f, 1f);

        var curYaw = _modelRoot.Rotation.Y;
        var nextYaw = Mathf.LerpAngle(curYaw, _targetYaw, MathF.Min(1f, dt * 16f));

        if (_isBeast)
        {
            AnimateBeast(dt, moving, nextYaw);
            return;
        }

        if (_isDummy)
        {
            _modelRoot.Rotation = new Vector3(0f, nextYaw, 0f);
            var wobble = _stage == ActorStage.Staggered ? MathF.Sin(_idleTime * 16f) * 0.14f : 0f;
            if (_torso is not null)
            {
                _torso.Position = new Vector3(0f, MathF.Sin(_idleTime * 2.2f) * 0.045f, 0f);
                _torso.Rotation = new Vector3(wobble, 0f, wobble * 0.8f);
            }
            if (_leftArm is not null)
                _leftArm.Rotation = new Vector3(MathF.Sin(_idleTime * 2.2f) * 0.08f, 0f, 0f);
            if (_rightArm is not null)
                _rightArm.Rotation = new Vector3(-MathF.Sin(_idleTime * 2.2f) * 0.08f, 0f, 0f);
            return;
        }

        _walkPhase += dt * (3.6f + moving * 8.6f);
        var stride = _isFlying ? 0f : MathF.Sin(_walkPhase) * moving;
        var breath = MathF.Sin(_idleTime * 2.4f) * 0.015f;

        if (_leftLeg is not null) _leftLeg.Rotation = new Vector3(stride * 0.56f, 0f, 0f);
        if (_rightLeg is not null) _rightLeg.Rotation = new Vector3(-stride * 0.56f, 0f, 0f);
        if (_leftArm is not null) _leftArm.Rotation = new Vector3(-stride * 0.44f, 0f, _isFlying ? 0.25f : 0.08f);

        if (_rightArm is not null)
        {
            if (_isAttacking)
            {
                var swingY = _comboStep == 2 ? 0.92f : _comboStep == 3 ? -1.25f : -0.82f;
                _rightArm.Rotation = new Vector3(-1.45f, swingY, -0.35f);
            }
            else
            {
                _rightArm.Rotation = new Vector3(stride * 0.36f - 0.14f, 0f, _isFlying ? -0.25f : -0.08f);
            }
        }

        if (_torso is not null)
        {
            var twist = _isAttacking ? (_comboStep == 2 ? 0.42f : -0.42f) : stride * 0.08f;
            var lean = _isDodging ? 0.28f : _isFlying ? 0.18f : moving * 0.07f;
            _torso.Rotation = new Vector3(lean, twist, 0f);
        }

        if (_ponytail is not null)
        {
            var wind = _isFlying ? 0.58f : moving * 0.34f;
            _ponytail.Rotation = new Vector3(-(0.12f + wind + MathF.Sin(_idleTime * 2.8f) * 0.06f), 0f, 0f);
        }

        if (_cape is not null)
        {
            var wind = _isFlying ? 0.44f : moving * 0.24f;
            _cape.Rotation = new Vector3(-(wind + MathF.Sin(_idleTime * 2.2f) * 0.05f), 0f, 0f);
        }

        var bob = _isFlying
            ? 0.32f + MathF.Sin(_idleTime * 3.8f) * 0.06f
            : MathF.Abs(MathF.Sin(_walkPhase)) * 0.055f * moving + breath;
        _modelRoot.Position = new Vector3(0f, (_isDodging ? 0.22f : 0f) + bob, 0f);
        _modelRoot.Rotation = new Vector3(0f, nextYaw, 0f);
    }

    private void AnimateBeast(float dt, float moving, float nextYaw)
    {
        var isHover = _beastDef?.Id is "dragon" or "bat";
        var gaitPhase = _idleTime * (4.2f + moving * 6.5f);
        var bob = isHover
            ? MathF.Sin(_idleTime * 2.8f) * 0.12f
            : MathF.Abs(MathF.Sin(gaitPhase)) * (0.025f + moving * 0.065f);

        var pitch = 0f;
        var roll = 0f;
        var shakeX = 0f;
        var forwardLunge = 0f;

        if (_stage == ActorStage.Windup)
        {
            pitch = -0.22f * _stageProgress;
            shakeX = MathF.Sin(_idleTime * 42f) * 0.045f * _stageProgress;
            bob += _stageProgress * (isHover ? 0.22f : 0.06f);
        }
        else if (_stage == ActorStage.Strike)
        {
            pitch = 0.28f * (1f - _stageProgress);
            forwardLunge = MathF.Sin(_stageProgress * MathF.PI) * 0.36f;
        }
        else if (_stage == ActorStage.Staggered)
        {
            roll = MathF.Sin(_idleTime * 15f) * 0.20f;
            pitch = 0.12f;
        }

        _modelRoot.Position = new Vector3(shakeX, bob, 0f);
        _modelRoot.Rotation = new Vector3(0f, nextYaw, 0f);

        if (_beastBody is not null)
        {
            _beastBody.Rotation = new Vector3(pitch, 0f, roll);
            _beastBody.Position = new Vector3(0f, 0f, forwardLunge);
        }

        // Authentic 4-leg stride gait
        var stride = MathF.Sin(gaitPhase) * (0.10f + moving * 0.48f);
        if (_beastLegFL is not null) _beastLegFL.Rotation = new Vector3(stride, 0f, 0f);
        if (_beastLegBR is not null) _beastLegBR.Rotation = new Vector3(stride, 0f, 0f);
        if (_beastLegFR is not null) _beastLegFR.Rotation = new Vector3(-stride, 0f, 0f);
        if (_beastLegBL is not null) _beastLegBL.Rotation = new Vector3(-stride, 0f, 0f);

        if (_beastNeck is not null)
        {
            var neckPitch = _stage == ActorStage.Windup ? -0.35f * _stageProgress : _stage == ActorStage.Strike ? 0.42f * (1f - _stageProgress) : MathF.Sin(_idleTime * 2.2f) * 0.05f;
            _beastNeck.Rotation = new Vector3(neckPitch, MathF.Sin(_idleTime * 2.0f) * 0.08f, 0f);
        }

        if (_beastHead is not null)
        {
            _beastHead.Rotation = new Vector3(pitch * 0.5f, MathF.Sin(_idleTime * 2.3f) * 0.08f, 0f);
        }

        if (_beastJaw is not null)
        {
            var roar = _stage == ActorStage.Windup ? 0.40f * _stageProgress : _stage == ActorStage.Strike ? 0.62f * (1f - _stageProgress) : 0.05f;
            _beastJaw.Rotation = new Vector3(roar, 0f, 0f);
        }

        if (_beastTail is not null)
        {
            var wag = _stage == ActorStage.Strike ? MathF.Sin(_stageProgress * MathF.Tau) * 0.9f : MathF.Sin(_idleTime * 3.1f) * (0.18f + moving * 0.22f);
            _beastTail.Rotation = new Vector3(0f, wag, 0f);
        }

        if (_beastActL is not null || _beastActR is not null)
        {
            var flap = isHover || _beastDef?.Id == "crane"
                ? MathF.Sin(_idleTime * (_stage == ActorStage.Windup ? 12f : 6.5f)) * 0.42f
                : _stage == ActorStage.Windup
                    ? -0.55f * _stageProgress
                    : _stage == ActorStage.Strike
                        ? 0.48f
                        : MathF.Sin(_idleTime * 2.6f) * 0.10f;
            if (_beastActL is not null) _beastActL.Rotation = new Vector3(0f, 0f, flap);
            if (_beastActR is not null) _beastActR.Rotation = new Vector3(0f, 0f, -flap);
        }

        // Update live ground telegraph during Windup
        if (_telegraphMesh is not null && _telegraphMat is not null && _beastDef is not null)
        {
            var showTele = _stage == ActorStage.Windup;
            _telegraphMesh.Visible = showTele;
            if (showTele)
            {
                var baseCol = Color.FromHtml(_beastDef.ColorHex);
                var pulse = 0.22f + _stageProgress * 0.46f + MathF.Sin(_idleTime * 26f) * 0.08f;
                _telegraphMat.AlbedoColor = new Color(baseCol.R, baseCol.G, baseCol.B, Math.Clamp(pulse, 0.15f, 0.78f));
                _telegraphMat.EmissionEnergyMultiplier = 1.2f + _stageProgress * 2.0f;
            }
        }
    }
}
