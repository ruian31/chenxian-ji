using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class ActorVisual : Node3D
{
    private static readonly Dictionary<string, PackedScene?> CharModelCache = [];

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
    private MeshInstance3D? _auraRing;
    private readonly Label3D _nameLabel = new();

    private Vector3 _targetPos;
    private float _targetYaw;
    private float _walkPhase;
    private float _idleTime;
    private int _lastRealmRank = -1;
    private bool _isLocal;
    private bool _isBot;
    private bool _isDummy;
    private bool _isDodging;
    private bool _isAttacking;

    private static Node3D? LoadCharacterScene(string stem)
    {
        if (!CharModelCache.TryGetValue(stem, out var packed))
        {
            packed = GD.Load<PackedScene>($"res://assets/models/{stem}.glb");
            CharModelCache[stem] = packed;
        }
        return packed?.Instantiate<Node3D>();
    }

    public static Node3D CreateSculptedResident(Color robeColor, Color trimColor, Color sashColor)
    {
        var inst = LoadCharacterScene("char_resident");
        if (inst is null) return new Node3D();
        TintMaterials(inst, robeColor, trimColor, sashColor, null);
        return inst;
    }

    public void Init(ActorSnapshot snap, bool isLocal, SystemFont font)
    {
        _isLocal = isLocal;
        _isBot = snap.IsBot;
        _isDummy = snap.Name.Contains("石傀");
        Position = new Vector3(snap.X, 0f, snap.Z);
        _targetPos = Position;

        WorldBuilder.AddShadowDisc(this, _isDummy ? 2.3f : 1.35f, 0.48f);
        AddChild(_modelRoot);

        if (_isDummy)
        {
            MountGolemRig();
        }

        _nameLabel.Position = new Vector3(0, _isDummy ? 3.15f : 2.36f, 0);
        _nameLabel.Font = font;
        _nameLabel.FontSize = 28;
        _nameLabel.OutlineSize = 7;
        _nameLabel.PixelSize = 0.0095f;
        _nameLabel.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
        AddChild(_nameLabel);

        ApplySnapshot(snap, snapImmediate: true);
    }

    private void MountGolemRig()
    {
        var golem = LoadCharacterScene("boss_golem");
        if (golem is null) return;
        _rigNode = golem;
        _modelRoot.AddChild(golem);
        BindJoints(golem);
    }

    private void BindJoints(Node3D rig)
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

        if (!_isDummy && _lastRealmRank != snap.RealmRank)
        {
            _lastRealmRank = snap.RealmRank;
            RebuildHumanRig(snap.RealmRank);
        }

        var markTag = snap.MarkedElement != ElementType.None
            ? $" [{CombatRules.ElementName(snap.MarkedElement)}印]"
            : "";
        var realmTag = _isDummy ? $"HP {snap.Hp}/{snap.MaxHp}" : Realms.Get(snap.RealmRank).Name;
        _nameLabel.Text = $"{snap.Name} · {realmTag}{markTag}";
        _nameLabel.Modulate = _isLocal
            ? new Color(1.0f, 0.94f, 0.72f)
            : _isDummy
                ? new Color(1.0f, 0.70f, 0.58f)
                : new Color(0.86f, 0.94f, 1.0f);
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
        var rig = LoadCharacterScene(stem);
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
        BindJoints(rig);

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
        var dt = (float)delta;
        _idleTime += dt;
        var prev = Position;
        Position = Position.Lerp(_targetPos, MathF.Min(1f, dt * 15f));
        var moveSpeed = Position.DistanceTo(prev) / MathF.Max(0.001f, dt);
        var moving = Math.Clamp(moveSpeed / 4.2f, 0f, 1f);

        var curYaw = _modelRoot.Rotation.Y;
        var nextYaw = Mathf.LerpAngle(curYaw, _targetYaw, MathF.Min(1f, dt * 16f));

        if (_isDummy)
        {
            _modelRoot.Rotation = new Vector3(0f, nextYaw, 0f);
            if (_torso is not null)
                _torso.Position = new Vector3(0f, MathF.Sin(_idleTime * 2.2f) * 0.045f, 0f);
            if (_leftArm is not null)
                _leftArm.Rotation = new Vector3(MathF.Sin(_idleTime * 2.2f) * 0.08f, 0f, 0f);
            if (_rightArm is not null)
                _rightArm.Rotation = new Vector3(-MathF.Sin(_idleTime * 2.2f) * 0.08f, 0f, 0f);
            return;
        }

        _walkPhase += dt * (3.6f + moving * 8.6f);
        var stride = MathF.Sin(_walkPhase) * moving;
        var breath = MathF.Sin(_idleTime * 2.4f) * 0.015f;

        if (_leftLeg is not null) _leftLeg.Rotation = new Vector3(stride * 0.56f, 0f, 0f);
        if (_rightLeg is not null) _rightLeg.Rotation = new Vector3(-stride * 0.56f, 0f, 0f);
        if (_leftArm is not null) _leftArm.Rotation = new Vector3(-stride * 0.44f, 0f, 0.08f);

        if (_rightArm is not null)
        {
            _rightArm.Rotation = _isAttacking
                ? new Vector3(-1.45f, -0.82f, -0.35f)
                : new Vector3(stride * 0.36f - 0.14f, 0f, -0.08f);
        }

        if (_torso is not null)
        {
            var twist = _isAttacking ? -0.38f : stride * 0.08f;
            var lean = _isDodging ? 0.28f : moving * 0.07f;
            _torso.Rotation = new Vector3(lean, twist, 0f);
        }

        if (_ponytail is not null)
        {
            _ponytail.Rotation = new Vector3(-(0.12f + moving * 0.34f + MathF.Sin(_idleTime * 2.8f) * 0.06f), 0f, 0f);
        }

        if (_cape is not null)
        {
            _cape.Rotation = new Vector3(-(moving * 0.24f + MathF.Sin(_idleTime * 2.2f) * 0.05f), 0f, 0f);
        }

        var bob = MathF.Abs(MathF.Sin(_walkPhase)) * 0.055f * moving + breath;
        _modelRoot.Position = new Vector3(0f, (_isDodging ? 0.22f : 0f) + bob, 0f);
        _modelRoot.Rotation = new Vector3(0f, nextYaw, 0f);
    }
}
