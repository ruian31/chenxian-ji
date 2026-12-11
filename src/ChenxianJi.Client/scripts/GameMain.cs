using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class GameMain : Node3D
{
    private readonly NetClient _net = new();
    private readonly Dictionary<int, ActorVisual> _visuals = [];
    private readonly VfxManager _vfx = new();
    private readonly SystemFont _font = WorldBuilder.CreateCjkFont();

    private SanctuaryVisualRefs _sanctuary = null!;
    private WildsVisualRefs _wilds = null!;
    private Camera3D _camera = null!;
    private Node3D _actorsRoot = null!;
    private MeshInstance3D _aimReticle = null!;
    private MortalPanel _mortalPanel = null!;
    private BeastCodexPanel _codexPanel = null!;
    private WorldMapPanel _worldMap = null!;

    // Minimal, refined Xianxia HUD
    private PanelContainer _loginPanel = null!;
    private LineEdit _hostEdit = null!;
    private LineEdit _nameEdit = null!;
    private Label _loginStatus = null!;
    private Label _subtitleLabel = null!;
    private Label _realmLabel = null!;
    private Label _coinsLabel = null!;
    private Label _noticeLabel = null!;
    private Label _promptLabel = null!;
    private Label _elementLabel = null!;
    private Label _hpText = null!;
    private Label _spiritText = null!;
    private ProgressBar _hpBar = null!;
    private ProgressBar _spiritBar = null!;
    private Button _zoneToggleBtn = null!;
    private Button _codexBtn = null!;

    // Skill bar slot labels
    private Label _slotSlashLbl = null!;
    private Label _slotSpellLbl = null!;
    private Label _slotBellLbl = null!;
    private Label _slotDodgeLbl = null!;
    private Label _slotUltLbl = null!;
    private Label _slotFlyLbl = null!;

    // Default orthographic isometric offset (8, 17, 21) expressed in polar form for 360° orbit + auto-unocclude
    private static readonly float BaseCamYaw = MathF.Atan2(8f, 21f);
    private const float CamHorizontalDist = WorldCollisions.DefaultCamHorizontalDist;
    private const float CamBaseHeight = WorldCollisions.DefaultCamHeight;

    private ZoneId _activeZone = ZoneId.Sanctuary;
    private ElementType _selectedElement = ElementType.Frost;
    private ActionKind _queuedAction = ActionKind.None;
    private MoveDestination? _queuedDestination;
    private bool _wasModalOpen;
    private float _inputSendAccum;
    private float _animTime;
    private float _orthoSize = 22.0f;
    private Vector3 _camFocus = new(0f, WorldTerrain.PlazaGroundY, -12.8f);
    private float _camYaw = BaseCamYaw;
    private float _manualBaseYaw = BaseCamYaw;
    private float _targetCamYaw = BaseCamYaw;
    private float _camExtraHeight;
    private float _targetCamExtraHeight;
    private float _moveBasisYaw = BaseCamYaw;
    private Vector2 _lastRawMove;
    private bool _isDraggingCamera;
    private bool _isAutoOrbitActive;
    private float _occludedTimer;
    private float _clearTimer;
    private float _manualHoldTimer;
    private Vector3 _localPlayerPos = new(0f, WorldTerrain.PlazaGroundY, -12.8f);
    private bool _hasLocalPlayer;
    private Vector2 _lastAim = new(0f, 1f);
    private string _nearbySiteId = "";
    private bool _nearbyIsNorthAltar;
    private bool _nearbyIsZonePortal;

    // CLI automation flags for isolated verification & screenshots
    private string? _screenshotPath;
    private int _screenshotDelayFrames;
    private Vector3? _camOverride;
    private bool _autoSwitchWilds;
    private bool _autoOpenCodex;
    private bool _autoDemoSkill;
    private bool _autoShowcaseVfx;
    private bool _autoConnect;
    private bool _showTripoPreview;
    private float _reconnectCooldown;
    private bool _didAutoSwitch;
    private bool _didDemoSkill;

    public override void _Ready()
    {
        var initArgs = OS.GetCmdlineUserArgs();
        _showTripoPreview = ActorVisual.HasTripoPreviewAsset && !initArgs.Contains("--no-tripo-preview");
        _sanctuary = WorldBuilder.BuildSanctuary(_font);
        AddChild(_sanctuary.LightingRoot);
        AddChild(_sanctuary.Root);

        _wilds = WildsBuilder.BuildWilds(_font);
        AddChild(_wilds.Root);

        _actorsRoot = new Node3D { Name = "Actors" };
        AddChild(_actorsRoot);

        _vfx.Name = "Vfx";
        _vfx.SetFont(_font);
        AddChild(_vfx);

        _camera = new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal,
            Size = _orthoSize,
            Near = 0.2f,
            Far = 460f,
            Current = true,
            Position = _camFocus + ComputeCameraOffset(_camYaw, 0f),
        };
        AddChild(_camera);
        _camera.LookAt(_camFocus, Vector3.Up);

        _aimReticle = new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(1.05f, 1.05f) },
            MaterialOverride = ArtKit.CreateRuneRingMat(new Color(0.96f, 0.85f, 0.48f, 0.78f), speed: 1.1f),
            Visible = false,
        };
        AddChild(_aimReticle);

        BuildHud();

        _net.MortalStateUpdated += state =>
        {
            _mortalPanel.Refresh(state, _net.LatestCombat.BeastDrops.Values.Sum());
            UpdateMortalWorldVisuals(state);
        };
        _net.CombatStateUpdated += state =>
        {
            if (_codexPanel.Visible) _codexPanel.Refresh(state);
            if (_mortalPanel.Visible) _mortalPanel.Refresh(_net.LatestMortal, state.BeastDrops.Values.Sum());
            RefreshSkillBar(state);
        };

        var cmdArgs = OS.GetCmdlineUserArgs();
        for (int i = 0; i < cmdArgs.Length; i++)
        {
            if (cmdArgs[i] == "--host" && i + 1 < cmdArgs.Length)
            {
                _hostEdit.Text = cmdArgs[i + 1];
            }
            else if (cmdArgs[i] == "--screenshot" && i + 1 < cmdArgs.Length)
            {
                _screenshotPath = cmdArgs[i + 1];
                _screenshotDelayFrames = 18;
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            }
            else if (cmdArgs[i] == "--zone" && i + 1 < cmdArgs.Length && cmdArgs[i + 1] == "wilds")
            {
                _autoSwitchWilds = true;
            }
            else if (cmdArgs[i] == "--open-codex")
            {
                _autoOpenCodex = true;
            }
            else if (cmdArgs[i] == "--demo-skill")
            {
                _autoDemoSkill = true;
            }
            else if (cmdArgs[i] == "--showcase-vfx")
            {
                _autoShowcaseVfx = true;
            }
            else if (cmdArgs[i] == "--cam" && i + 1 < cmdArgs.Length)
            {
                var p = cmdArgs[i + 1].Split(',');
                if (p.Length >= 2 && float.TryParse(p[0], out var cx) && float.TryParse(p[1], out var cz))
                {
                    _camOverride = new Vector3(cx, WorldTerrain.GetGroundHeight(cx, cz, ZoneId.Sanctuary), cz);
                    _camFocus = _camOverride.Value;
                    if (p.Length >= 3 && float.TryParse(p[2], out var sz))
                    {
                        _orthoSize = sz;
                        _camera.Size = sz;
                    }
                    if (p.Length >= 4 && float.TryParse(p[3], out var yawDeg))
                    {
                        _camYaw = yawDeg * (MathF.PI / 180f);
                        _manualBaseYaw = _camYaw;
                        _targetCamYaw = _camYaw;
                    }
                }
            }
        }
        if (cmdArgs.Contains("--autoconnect"))
        {
            _autoConnect = true;
            _reconnectCooldown = 1.0f;
            StartConnect();
        }
    }

    public override void _ExitTree() => _net.Dispose();

    private bool IsAnyModalOpen() => _mortalPanel.Visible || _codexPanel.Visible || _worldMap.Visible;

    private void ToggleWorldMap()
    {
        if (!_net.IsConnected || _loginPanel.Visible || !_hasLocalPlayer) return;
        if (_worldMap.Visible)
        {
            _worldMap.Close();
            return;
        }

        _mortalPanel.Close();
        _codexPanel.Close();
        _worldMap.Open();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_net.IsConnected || _loginPanel.Visible) return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape)
            {
                if (_worldMap.Visible) { _worldMap.Close(); return; }
                if (_codexPanel.Visible) { _codexPanel.Close(); return; }
                if (_mortalPanel.Visible) { _mortalPanel.Close(); return; }
            }

            if (key.Keycode == Key.G)
            {
                ToggleWorldMap();
                return;
            }

            if (_worldMap.Visible) return;

            if (key.Keycode == Key.B)
            {
                _mortalPanel.Close();
                _codexPanel.Toggle(_net.LatestCombat);
                return;
            }

            if (key.Keycode == Key.M && !IsAnyModalOpen())
            {
                _queuedAction = ActionKind.SwitchZone;
                return;
            }

            switch (key.Keycode)
            {
                case Key.Key1: _selectedElement = ElementType.Frost; break;
                case Key.Key2: _selectedElement = ElementType.Fire; break;
                case Key.Key3: _selectedElement = ElementType.Thunder; break;
                case Key.J when !IsAnyModalOpen(): _queuedAction = ActionKind.SwordSlash; break;
                case Key.E when !IsAnyModalOpen(): _queuedAction = ActionKind.CastSpell; break;
                case Key.Q when !IsAnyModalOpen(): _queuedAction = ActionKind.RingBell; break;
                case Key.R when !IsAnyModalOpen(): _queuedAction = ActionKind.MyriadSwords; break;
                case Key.Shift when !IsAnyModalOpen(): _queuedAction = ActionKind.ToggleFlight; break;
                case Key.Space when !IsAnyModalOpen(): _queuedAction = ActionKind.Dodge; break;
                case Key.C when !IsAnyModalOpen(): ResetCameraOrbit(); break;
                case Key.F8 when !IsAnyModalOpen() && _visuals.TryGetValue(_net.LocalPlayerId, out var localVisual):
                    if (localVisual.SetTripoPreview(!_showTripoPreview))
                        _showTripoPreview = !_showTripoPreview;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.F9 when _showTripoPreview && !IsAnyModalOpen() && _visuals.TryGetValue(_net.LocalPlayerId, out var castVisual):
                    castVisual.PlayTripoCast(fastCombat: false);
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.F: HandleInteractKey(); break;
            }
        }
        else if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right)
            {
                _isDraggingCamera = mb.Pressed && !IsAnyModalOpen();
            }
            else if (mb.Pressed)
            {
                if (mb.ButtonIndex == MouseButton.Middle && _hasLocalPlayer && !IsAnyModalOpen())
                {
                    if (TryPickMoveDestination(mb.Position, out var destination))
                        _queuedDestination = destination;
                    GetViewport().SetInputAsHandled();
                }
                else if (mb.ButtonIndex == MouseButton.WheelUp)
                    _orthoSize = Math.Clamp(_orthoSize - 2.0f, 13.5f, 96.0f);
                else if (mb.ButtonIndex == MouseButton.WheelDown)
                    _orthoSize = Math.Clamp(_orthoSize + 2.0f, 13.5f, 96.0f);
                else if (mb.ButtonIndex == MouseButton.Left && !IsAnyModalOpen())
                    _queuedAction = ActionKind.SwordSlash;
            }
        }
        else if (@event is InputEventMouseMotion mm && _isDraggingCamera && !IsAnyModalOpen())
        {
            _manualBaseYaw = WorldCollisions.NormalizeAngle(_manualBaseYaw - mm.Relative.X * 0.0068f);
            _targetCamYaw = _manualBaseYaw;
            _targetCamExtraHeight = 0f;
            _isAutoOrbitActive = false;
            _occludedTimer = 0f;
            _clearTimer = 0f;
            _manualHoldTimer = 1.6f;
        }
    }

    private void ResetCameraOrbit()
    {
        _manualBaseYaw = BaseCamYaw;
        _targetCamYaw = BaseCamYaw;
        _targetCamExtraHeight = 0f;
        _isAutoOrbitActive = false;
        _occludedTimer = 0f;
        _clearTimer = 0f;
        _manualHoldTimer = 0.8f;
    }

    private Vector3 ComputeCameraOffset(float yaw, float extraHeight)
    {
        var scale = MathF.Max(1f, _orthoSize / 24f);
        return new(
            MathF.Sin(yaw) * CamHorizontalDist * scale,
            (CamBaseHeight + extraHeight) * scale,
            MathF.Cos(yaw) * CamHorizontalDist * scale);
    }

    private void HandleInteractKey()
    {
        if (_hasLocalPlayer && _nearbyBoatInteract && !IsAnyModalOpen())
        {
            _queuedAction = ActionKind.InteractBoat;
            return;
        }

        if (_activeZone == ZoneId.Sanctuary && !string.IsNullOrEmpty(_nearbySiteId))
        {
            if (_mortalPanel.Visible && _mortalPanel.ActiveSiteId == _nearbySiteId)
            {
                _mortalPanel.Close();
            }
            else
            {
                _codexPanel.Close();
                _mortalPanel.Open(_nearbySiteId, _net.LatestMortal, _net.LatestCombat.BeastDrops.Values.Sum());
                if (_nearbySiteId.StartsWith("resident_"))
                {
                    _net.SendMortalAction(_nearbySiteId, "chat");
                }
            }
            return;
        }

        if (_nearbyIsNorthAltar || _nearbyIsZonePortal)
        {
            _queuedAction = ActionKind.Interact;
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animTime += dt;
        _net.Poll();
        _isDraggingCamera &= Input.IsMouseButtonPressed(MouseButton.Right) && !IsAnyModalOpen();
        AnimateWorld(dt);

        if (_loginPanel.Visible)
        {
            _loginStatus.Text = _net.StatusText;
            if (_net.IsConnected && _net.LocalPlayerId > 0)
            {
                _loginPanel.Visible = false;
                _aimReticle.Visible = true;
            }
            else if (_autoConnect && !_net.IsConnected)
            {
                if (_net.IsConnecting)
                {
                    _reconnectCooldown = 0.8f;
                }
                else
                {
                    _reconnectCooldown -= dt;
                    if (_reconnectCooldown <= 0f)
                    {
                        _reconnectCooldown = 1.0f;
                        StartConnect();
                    }
                }
            }
        }
        else if (!_net.IsConnected)
        {
            _loginPanel.Visible = true;
            _aimReticle.Visible = false;
            _hasLocalPlayer = false;
            _queuedDestination = null;
            _wasModalOpen = false;
            _mortalPanel.Close();
            _codexPanel.Close();
            _worldMap.Close();
            _loginStatus.Text = _net.StatusText;
            _reconnectCooldown = 0.6f;
        }

        if (_autoSwitchWilds && !_didAutoSwitch && _net.IsConnected && _net.LocalPlayerId > 0)
        {
            _didAutoSwitch = true;
            _queuedAction = ActionKind.SwitchZone;
        }

        SyncWorldFromSnapshot(dt);
        UpdateMouseAim();

        _inputSendAccum += dt;
        if (_net.IsConnected && _net.LocalPlayerId > 0
            && (_inputSendAccum >= 1f / 30f || _queuedAction != ActionKind.None || _queuedDestination is not null))
        {
            _inputSendAccum = 0f;
            SendCurrentInput();
        }

        UpdateSmartCamera(dt);

        _camera.Size = Mathf.Lerp(_camera.Size, _orthoSize, MathF.Min(1f, dt * 8f));
        var yawLerpSpeed = _isDraggingCamera ? 18f : 5.2f;
        _camYaw = Mathf.LerpAngle(_camYaw, _targetCamYaw, MathF.Min(1f, dt * yawLerpSpeed));
        _camExtraHeight = Mathf.Lerp(_camExtraHeight, _targetCamExtraHeight, MathF.Min(1f, dt * 4.6f));
        var desiredCamPos = _camFocus + ComputeCameraOffset(_camYaw, _camExtraHeight);
        _camera.Position = _camera.Position.Lerp(desiredCamPos, MathF.Min(1f, dt * (_isDraggingCamera ? 16f : 7.5f)));
        _camera.LookAt(_camFocus + new Vector3(0f, 0.5f, 0f), Vector3.Up);

        if (_screenshotPath is not null && !_loginPanel.Visible && (!_autoSwitchWilds || _activeZone == ZoneId.Wilds))
        {
            if (_autoDemoSkill && !_didDemoSkill && _screenshotDelayFrames == 24)
            {
                _didDemoSkill = true;
                _selectedElement = ElementType.Fire;
                _queuedAction = ActionKind.MyriadSwords;
            }
            if (_autoShowcaseVfx && !_didDemoSkill && _screenshotDelayFrames == 18)
            {
                _didDemoSkill = true;
                _vfx.SpawnSkillShowcase(_camOverride ?? new Vector3(0f, 0f, 4.5f));
            }
            if (_autoOpenCodex && !_codexPanel.Visible && _screenshotDelayFrames == 18)
            {
                _codexPanel.Toggle(_net.LatestCombat);
            }
            if (--_screenshotDelayFrames <= 0)
            {
                var img = GetViewport().GetTexture().GetImage();
                img.SavePng(_screenshotPath);
                _screenshotPath = null;
                GetTree().Quit();
            }
        }
    }

    private void ApplyActiveZoneVisuals(ZoneId zone)
    {
        if (_activeZone == zone) return;
        _activeZone = zone;
        _queuedDestination = null;
        var inWilds = zone == ZoneId.Wilds;
        _sanctuary.Root.Visible = !inWilds;
        _wilds.Root.Visible = inWilds;
        _sanctuary.WorldEnv.Environment = inWilds ? _wilds.WildsEnv : _sanctuary.SanctuaryEnv;
        _sanctuary.SunLight.LightColor = inWilds ? new Color(0.84f, 0.96f, 0.90f) : new Color(1.0f, 0.94f, 0.84f);
        _sanctuary.SunLight.LightEnergy = inWilds ? 1.05f : 0.98f;
        _zoneToggleBtn.Text = inWilds ? "返回尘仙山门 [M]" : "前往幽翠灵林 · 17妖兽 [M]";
        if (inWilds) _mortalPanel.Close();
    }

    private void AnimateWorld(float dt)
    {
        if (_activeZone == ZoneId.Wilds)
        {
            _wilds.ReturnPortalRune.RotateY(dt * 0.40f);
            _wilds.AltarSealRune.RotateY(-dt * 0.25f);
            for (int i = 0; i < _wilds.FloatingCrystals.Count; i++)
            {
                var c = _wilds.FloatingCrystals[i];
                c.Position = new Vector3(c.Position.X, 0.56f + MathF.Sin(_animTime * 2.4f + i) * 0.07f, c.Position.Z);
            }
            return;
        }

        _sanctuary.TeleportRune.RotateY(dt * 0.30f);

        for (int i = 0; i < _sanctuary.KoiFish.Count; i++)
        {
            var fish = _sanctuary.KoiFish[i];
            var orbit = _animTime * (0.48f + i * 0.04f) + i * 1.35f;
            var rx = 1.65f + (i % 2) * 0.25f;
            var rz = 1.25f + ((i + 1) % 2) * 0.22f;
            fish.Position = new Vector3(MathF.Cos(orbit) * rx, 0f, MathF.Sin(orbit) * rz);
            fish.Rotation = new Vector3(0f, MathF.Atan2(-MathF.Sin(orbit) * rx, MathF.Cos(orbit) * rz), 0f);
        }

        for (int i = 0; i < _sanctuary.TeaSteamPuffs.Count; i++)
        {
            var puff = _sanctuary.TeaSteamPuffs[i];
            var rise = (_animTime * 0.42f + i * 0.25f) % 1f;
            puff.Position = _sanctuary.TeaPotPos + new Vector3(MathF.Sin(_animTime * 2f + i) * 0.07f, 0.16f + rise * 0.72f, 0f);
            puff.Scale = Vector3.One * (0.6f + rise * 0.9f);
        }

        // Expanded ancient town life animations
        _sanctuary.WaterwheelRotor.RotateX(dt * 0.72f);

        for (int i = 0; i < _sanctuary.IncensePuffs.Count; i++)
        {
            var puff = _sanctuary.IncensePuffs[i];
            var rise = (_animTime * 0.28f + i * 0.20f) % 1f;
            puff.Position = _sanctuary.ShrineIncensePos + new Vector3(MathF.Sin(_animTime * 1.4f + i * 1.1f) * 0.10f, 0.14f + rise * 1.25f, MathF.Cos(_animTime * 1.2f + i) * 0.05f);
            puff.Scale = Vector3.One * (0.5f + rise * 1.15f);
        }

        _sanctuary.ForgeFireLight.LightEnergy = 1.80f + MathF.Sin(_animTime * 9.5f) * 0.24f + MathF.Sin(_animTime * 17.3f) * 0.12f;

        for (int i = 0; i < _sanctuary.SwayingClothRacks.Count; i++)
        {
            var rack = _sanctuary.SwayingClothRacks[i];
            rack.Rotation = new Vector3(0f, rack.Rotation.Y, MathF.Sin(_animTime * 1.6f + i * 1.4f) * 0.028f);
        }

        AnimateHarborBoats();
    }

    private void UpdateMortalWorldVisuals(MortalStateView state)
    {
        _sanctuary.RiceField.Apply(state);
    }

    private bool TryPickMoveDestination(Vector2 screenPosition, out MoveDestination destination)
    {
        destination = default;
        var origin = _camera.ProjectRayOrigin(screenPosition);
        var direction = _camera.ProjectRayNormal(screenPosition);
        if (direction.Y >= -0.001f) return false;

        if (_activeZone == ZoneId.Wilds)
        {
            var groundDistance = -origin.Y / direction.Y;
            if (groundDistance < 0f || groundDistance > _camera.Far) return false;
            var ground = origin + direction * groundDistance;
            destination = new MoveDestination(ground.X, ground.Z, _activeZone);
            return true;
        }

        // Find the first surface along the ray, then refine the hit on slopes and bridge decks.
        var limit = MathF.Min(_camera.Far, (origin.Y - WorldTerrain.WaterLevel) / -direction.Y);
        var previous = 0f;
        for (var distance = MathF.Min(0.5f, limit); distance > previous; distance = MathF.Min(distance + 0.5f, limit))
        {
            if (IsBelowMoveSurface(origin + direction * distance))
            {
                var low = previous;
                var high = distance;
                for (int i = 0; i < 9; i++)
                {
                    var midpoint = (low + high) * 0.5f;
                    if (IsBelowMoveSurface(origin + direction * midpoint)) high = midpoint;
                    else low = midpoint;
                }
                var hit = origin + direction * high;
                destination = new MoveDestination(hit.X, hit.Z, _activeZone);
                return true;
            }
            previous = distance;
        }
        return false;
    }

    private static bool IsBelowMoveSurface(Vector3 point) =>
        point.Y <= GetMoveSurfaceHeight(point.X, point.Z, ZoneId.Sanctuary) + 0.001f; // Ray-to-water rounding.

    private static float GetMoveSurfaceHeight(float x, float z, ZoneId zone)
    {
        if (zone != ZoneId.Sanctuary || WorldTerrain.IsOnBridge(x, z) || WorldTerrain.IsOnPier(x, z))
            return WorldTerrain.GetGroundHeight(x, z, zone);

        var height = MathF.Max(WorldTerrain.WaterLevel, WorldTerrain.GetTerrainMeshHeight(x, z));
        if (x <= WorldTerrain.MountainTrailStartX && z >= 44f && height > WorldTerrain.WaterLevel)
            height = MathF.Max(height, WorldTerrain.GetGroundHeight(x, z));
        return height;
    }

    private void UpdateMouseAim()
    {
        if (!_aimReticle.Visible || _worldMap.Visible) return;
        var mousePos = GetViewport().GetMousePosition();
        var rayOrigin = _camera.ProjectRayOrigin(mousePos);
        var rayDir = _camera.ProjectRayNormal(mousePos);
        if (MathF.Abs(rayDir.Y) < 0.001f) return;

        var planeY = _hasLocalPlayer ? MathF.Max(_localPlayerPos.Y, WorldTerrain.WaterLevel) : 0f;
        var t = (planeY - rayOrigin.Y) / rayDir.Y;
        if (t <= 0f) return;

        var hit = rayOrigin + rayDir * t;
        var hitGroundY = GetMoveSurfaceHeight(hit.X, hit.Z, _activeZone);
        _aimReticle.Position = new Vector3(hit.X, hitGroundY + 0.06f, hit.Z);

        if (_visuals.TryGetValue(_net.LocalPlayerId, out var localVisual))
        {
            var dx = hit.X - localVisual.Position.X;
            var dz = hit.Z - localVisual.Position.Z;
            var len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > 0.1f) _lastAim = new Vector2(dx / len, dz / len);
        }
    }

    private void UpdateSmartCamera(float dt)
    {
        if (!_hasLocalPlayer || _camOverride is not null) return;

        if (_manualHoldTimer > 0f)
            _manualHoldTimer = MathF.Max(0f, _manualHoldTimer - dt);

        if (_isDraggingCamera)
        {
            _occludedTimer = 0f;
            _clearTimer = 0f;
            return;
        }

        var blocked = WorldCollisions.IsCameraOccluded(
            _localPlayerPos.X,
            _localPlayerPos.Z,
            _targetCamYaw,
            _targetCamExtraHeight,
            _activeZone,
            margin: 0.25f);

        if (blocked && _manualHoldTimer <= 0f)
        {
            _clearTimer = 0f;
            _occludedTimer += dt;
            if (_occludedTimer >= 0.14f)
            {
                var (bestYaw, bestHeight, _) = WorldCollisions.FindBestClearCameraYaw(
                    _localPlayerPos.X,
                    _localPlayerPos.Z,
                    _targetCamYaw,
                    _activeZone);
                _targetCamYaw = bestYaw;
                _targetCamExtraHeight = bestHeight;
                _isAutoOrbitActive = true;
                _occludedTimer = 0f;
            }
            return;
        }

        _occludedTimer = 0f;
        var yawDiffFromBase = MathF.Abs(WorldCollisions.NormalizeAngle(_targetCamYaw - _manualBaseYaw));
        if (_isAutoOrbitActive && (yawDiffFromBase > 0.04f || _targetCamExtraHeight > 0.05f))
        {
            // Only return to the user's base yaw when it is comfortably clear (hysteresis prevents ping-ponging)
            var baseBlocked = WorldCollisions.IsCameraOccluded(
                _localPlayerPos.X,
                _localPlayerPos.Z,
                _manualBaseYaw,
                0f,
                _activeZone,
                margin: 0.72f);

            if (!baseBlocked)
            {
                _clearTimer += dt;
                if (_clearTimer >= 0.65f)
                {
                    _targetCamYaw = _manualBaseYaw;
                    _targetCamExtraHeight = 0f;
                    _isAutoOrbitActive = false;
                    _clearTimer = 0f;
                }
            }
            else
            {
                _clearTimer = 0f;
            }
        }
    }

    private void SendCurrentInput()
    {
        var rawX = 0f;
        var rawY = 0f;
        var modalOpen = IsAnyModalOpen();
        if (!modalOpen)
        {
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) rawX -= 1f;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) rawX += 1f;
            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) rawY += 1f;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) rawY -= 1f;
        }

        // Keep WASD direction stable mid-stride while camera is auto-orbiting around a building;
        // resync immediately on manual drag, key release, or directional input change.
        var rawVec = new Vector2(rawX, rawY);
        var autoOrbitingNow = MathF.Abs(WorldCollisions.NormalizeAngle(_camYaw - _targetCamYaw)) > 0.04f && !_isDraggingCamera;
        if (_isDraggingCamera || rawVec.LengthSquared() < 0.01f || (rawVec - _lastRawMove).LengthSquared() > 0.01f || !autoOrbitingNow)
        {
            _moveBasisYaw = _camYaw;
        }
        _lastRawMove = rawVec;

        var camFwd = new Vector3(-MathF.Sin(_moveBasisYaw), 0f, -MathF.Cos(_moveBasisYaw));
        var camRight = new Vector3(MathF.Cos(_moveBasisYaw), 0f, -MathF.Sin(_moveBasisYaw));
        var worldMove = camRight * rawX + camFwd * rawY;

        var action = _queuedAction;
        _queuedAction = ActionKind.None;
        var destination = modalOpen ? null : _queuedDestination;
        _queuedDestination = null;
        var stopMoving = modalOpen && !_wasModalOpen;
        _wasModalOpen = modalOpen;

        _net.SendInput(new ClientInputMessage
        {
            MoveX = MathF.Round(worldMove.X, 2),
            MoveZ = MathF.Round(worldMove.Z, 2),
            AimX = MathF.Round(_lastAim.X, 2),
            AimZ = MathF.Round(_lastAim.Y, 2),
            Element = _selectedElement,
            Action = action,
            Destination = destination,
            StopMoving = stopMoving,
        });
    }

    private void SyncWorldFromSnapshot(float dt)
    {
        var snap = _net.LatestSnapshot;
        if (snap is null) return;

        ApplyActiveZoneVisuals(snap.Zone);
        if (snap.Zone == ZoneId.Sanctuary)
            _sanctuary.Well.Apply(snap.Actors.FirstOrDefault(actor => actor.Work == MortalWorkKind.DrawWater)?.WorkProgress ?? 0f);

        var seenIds = new HashSet<int>();
        ActorSnapshot? localActor = null;

        foreach (var actor in snap.Actors)
        {
            seenIds.Add(actor.Id);
            var isLocal = actor.Id == _net.LocalPlayerId;
            var position = GetActorPosition(actor);
            if (isLocal)
            {
                localActor = actor;
                _localPlayerPos = position;
            }

            if (!_visuals.TryGetValue(actor.Id, out var visual))
            {
                visual = new ActorVisual { Name = $"Actor_{actor.Id}" };
                _actorsRoot.AddChild(visual);
                visual.Init(actor, position, isLocal, _font);
                if (isLocal && _showTripoPreview)
                    _showTripoPreview = visual.SetTripoPreview(true);
                _visuals[actor.Id] = visual;
            }
            else
            {
                visual.ApplySnapshot(actor, position);
            }
        }

        var stale = _visuals.Keys.Where(id => !seenIds.Contains(id)).ToList();
        foreach (var id in stale)
        {
            _visuals[id].QueueFree();
            _visuals.Remove(id);
        }

        while (_net.IncomingEvents.Count > 0)
        {
            var evt = _net.IncomingEvents.Dequeue();
            _vfx.Spawn(evt);
            if (_showTripoPreview
                && evt.SourceActorId == _net.LocalPlayerId
                && evt.Kind is ActionKind.CastSpell or ActionKind.RingBell or ActionKind.MyriadSwords
                && _visuals.TryGetValue(_net.LocalPlayerId, out var castingVisual))
            {
                castingVisual.PlayTripoCast(fastCombat: true);
            }
        }

        _hasLocalPlayer = localActor is not null;
        if (snap.Zone == ZoneId.Sanctuary) UpdateFishingVisuals(localActor);
        _worldMap.UpdatePlayer(snap.Zone, localActor);
        if (localActor is not null)
        {
            if (_camOverride is null)
            {
                var lead = new Vector3(-MathF.Sin(_camYaw), 0f, -MathF.Cos(_camYaw)) * 0.9f;
                _camFocus = _camFocus.Lerp(_localPlayerPos + lead, MathF.Min(1f, dt * 6f));
            }
            var realmName = Realms.Get(localActor.RealmRank).Name;
            var mortal = _net.LatestMortal;
            var combat = _net.LatestCombat;
            var rootTag = mortal.HasInsight ? $" · {mortal.SpiritRoot}" : "";
            var debuffTag = string.IsNullOrEmpty(combat.ActiveDebuff) ? "" : $" · ⚠{combat.ActiveDebuff}";
            _realmLabel.Text = $"{localActor.Name} · {realmName}{rootTag}{debuffTag}";
            _hpBar.MaxValue = Math.Max(1, localActor.MaxHp);
            _hpBar.Value = localActor.Hp;
            _hpText.Text = $"{localActor.Hp}/{localActor.MaxHp}";
            _spiritBar.MaxValue = Math.Max(1, localActor.MaxSpirit);
            _spiritBar.Value = localActor.Spirit;
            _spiritText.Text = localActor.MaxSpirit > 0 ? $"{localActor.Spirit}/{localActor.MaxSpirit}" : "未引气";

            if (_activeZone == ZoneId.Wilds)
            {
                var slainTypes = combat.SlainBeasts.Count(kv => kv.Value > 0);
                var dropTotal = combat.BeastDrops.Values.Sum();
                _coinsLabel.Text = $"幽翠灵林妖兽 17 种  ·  已斩 {slainTypes}/17  ·  妖兽材料 {dropTotal} 件";
            }
            else
            {
                _coinsLabel.Text = $"铜钱 {mortal.Coins}   稻谷 {mortal.Rice}   鲜鱼 {mortal.Fish}   生计 {mortal.CompletedTasks.Count}/{MortalRules.Tasks.Count}";
            }

            UpdateNearbyPrompt(localActor);
            RefreshSkillBar(combat);
        }

        _subtitleLabel.Text = $"{_net.ZoneName}  ·  在线 {snap.OnlinePlayers} 人";
        _noticeLabel.Text = _net.LatestNotice;
        _elementLabel.Text = $"[{(_selectedElement == ElementType.Frost ? "●" : " ")}1 寒霜] [{(_selectedElement == ElementType.Fire ? "●" : " ")}2 玄火] [{(_selectedElement == ElementType.Thunder ? "●" : " ")}3 惊雷]";
    }

    private void RefreshSkillBar(PlayerCombatStateMessage combat)
    {
        static string CdText(float cd, string readyText) => cd > 0.05f ? $"{cd:F1}s" : readyText;

        var counterTag = combat.CounterReadyTimer > 0f ? "★反击就绪" : $"连招{combat.ComboStep}/3";
        _slotSlashLbl.Text = $"[左/J] 剑击\n{counterTag} · 意{combat.SwordIntent}/6";
        _slotSpellLbl.Text = $"[E] {CombatRules.SpellName(_selectedElement)}\n{CdText(combat.SpellCooldown, "就绪 (22灵)")}";
        _slotBellLbl.Text = $"[Q] 镇魂铃\n{CdText(combat.BellCooldown, "打断/弹反/处决")}";
        _slotDodgeLbl.Text = $"[Space] 身法\n{CdText(combat.DodgeCooldown, "完美闪避·雷影")}";
        _slotUltLbl.Text = $"[R] 万剑归宗\n{CdText(combat.UltimateCooldown, "就绪 (26灵)")}";
        _slotFlyLbl.Text = $"[Shift] 御剑\n{(combat.IsFlying ? "★疾行中" : "御剑疾行")}";
    }

    private void UpdateNearbyPrompt(ActorSnapshot actor)
    {
        var (x, z) = (actor.X, actor.Z);
        _nearbyBoatInteract = false;
        if (_activeZone == ZoneId.Wilds)
        {
            var portal = CombatRules.WildsPortalZone;
            if (CombatRules.IsNear(x, z, portal.X, portal.Z, portal.Radius))
            {
                _nearbySiteId = "";
                _nearbyIsNorthAltar = false;
                _nearbyIsZonePortal = true;
                _promptLabel.Text = "[ 按 F ]  归宗传送阵 · 返回尘仙山门";
                _promptLabel.Visible = true;
                return;
            }
            _nearbySiteId = "";
            _nearbyIsNorthAltar = false;
            _nearbyIsZonePortal = false;
            _promptLabel.Visible = false;
            return;
        }

        var northPortal = CombatRules.SanctuaryPortalZone;
        if (CombatRules.IsNear(x, z, northPortal.X, northPortal.Z, northPortal.Radius))
        {
            _nearbySiteId = "";
            _nearbyIsNorthAltar = false;
            _nearbyIsZonePortal = true;
            _promptLabel.Text = "[ 按 F ]  六芒传送阵 · 前往幽翠灵林（17 种妖兽栖息地）";
            _promptLabel.Visible = true;
            if (_mortalPanel.Visible) _mortalPanel.Close();
            return;
        }

        if (TryShowBoatPrompt(actor)) return;

        var site = MortalRules.FindNearestSite(x, z);
        if (site is not null)
        {
            _nearbySiteId = site.Value.Id;
            _nearbyIsNorthAltar = false;
            _nearbyIsZonePortal = false;
            _promptLabel.Text = $"[ 按 F ]  {site.Value.Name} · {site.Value.Subtitle}";
            _promptLabel.Visible = true;
            return;
        }

        var resident = MortalRules.FindNearestResident(x, z);
        if (resident is not null)
        {
            _nearbySiteId = resident.Value.Id;
            _nearbyIsNorthAltar = false;
            _nearbyIsZonePortal = false;
            _promptLabel.Text = $"[ 按 F ]  和 {resident.Value.Name}（{resident.Value.Role}）闲聊";
            _promptLabel.Visible = true;
            return;
        }

        var altar = CombatRules.SpiritMirrorZone;
        if (CombatRules.IsNear(x, z, altar.X, altar.Z, altar.Radius))
        {
            _nearbySiteId = "";
            _nearbyIsNorthAltar = true;
            _nearbyIsZonePortal = false;
            _promptLabel.Text = "[ 按 F ]  问心石碑 · 引气入体 / 破境";
            _promptLabel.Visible = true;
            if (_mortalPanel.Visible) _mortalPanel.Close();
            return;
        }

        _nearbySiteId = "";
        _nearbyIsNorthAltar = false;
        _nearbyIsZonePortal = false;
        _promptLabel.Visible = false;
        if (_mortalPanel.Visible) _mortalPanel.Close();
    }

    private void StartConnect()
    {
        var rawHost = _hostEdit.Text.Trim();
        var host = string.IsNullOrEmpty(rawHost) ? "127.0.0.1" : rawHost;
        var port = 7777;
        if (host.Contains(':'))
        {
            var parts = host.Split(':', 2);
            host = parts[0];
            if (int.TryParse(parts[1], out var p)) port = p;
        }
        _net.Connect(host, port, _nameEdit.Text);
    }

    private void BuildHud()
    {
        var layer = new CanvasLayer();
        AddChild(layer);

        // Top-left: Title + status card
        var headerBox = new VBoxContainer { Position = new Vector2(28, 20) };
        headerBox.AddThemeConstantOverride("separation", 3);
        layer.AddChild(headerBox);

        var title = CreateLabel("尘仙纪", 30, new Color(0.98f, 0.92f, 0.74f));
        title.AddThemeConstantOverride("outline_size", 5);
        title.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.11f, 0.16f, 0.85f));
        headerBox.AddChild(title);

        _subtitleLabel = CreateLabel("尘仙山门 · 凡居坊与问剑台", 13, new Color(0.86f, 0.91f, 0.95f));
        _subtitleLabel.AddThemeConstantOverride("outline_size", 4);
        _subtitleLabel.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.11f, 0.16f, 0.80f));
        headerBox.AddChild(_subtitleLabel);

        var goalCard = CreateSubtleCard();
        goalCard.Position = new Vector2(28, 82);
        goalCard.CustomMinimumSize = new Vector2(335, 0);
        layer.AddChild(goalCard);

        var goalBox = new VBoxContainer();
        goalBox.AddThemeConstantOverride("separation", 4);
        goalCard.AddChild(goalBox);

        _realmLabel = CreateLabel("尚未入世 · 凡人", 14, new Color(0.98f, 0.90f, 0.68f));
        goalBox.AddChild(_realmLabel);

        _coinsLabel = CreateLabel($"铜钱 12   稻谷 0   鲜鱼 0   生计 0/{MortalRules.Tasks.Count}", 13, new Color(0.88f, 0.91f, 0.94f));
        goalBox.AddChild(_coinsLabel);

        // Top-right quick buttons
        var topRight = new HBoxContainer();
        topRight.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        topRight.OffsetLeft = -410;
        topRight.OffsetRight = -24;
        topRight.OffsetTop = 22;
        topRight.OffsetBottom = 56;
        topRight.Alignment = BoxContainer.AlignmentMode.End;
        topRight.AddThemeConstantOverride("separation", 8);
        layer.AddChild(topRight);

        _zoneToggleBtn = CreateHudButton("前往幽翠灵林 · 17妖兽 [M]");
        _zoneToggleBtn.Pressed += () => { if (_net.IsConnected) _queuedAction = ActionKind.SwitchZone; };
        topRight.AddChild(_zoneToggleBtn);

        _codexBtn = CreateHudButton("妖兽图鉴 [B]");
        _codexBtn.Pressed += () =>
        {
            if (!_net.IsConnected) return;
            _mortalPanel.Close();
            _codexPanel.Toggle(_net.LatestCombat);
        };
        topRight.AddChild(_codexBtn);

        var mapButton = CreateHudButton("地图 [G]");
        mapButton.FocusMode = Control.FocusModeEnum.None;
        mapButton.Pressed += ToggleWorldMap;
        topRight.AddChild(mapButton);

        _worldMap = new WorldMapPanel(_font, _wilds.AltarSealRune.Position, ToggleWorldMap,
            destination => _queuedDestination = destination);
        var minimap = _worldMap.Minimap;
        layer.AddChild(minimap);
        minimap.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        minimap.OffsetLeft = -190;
        minimap.OffsetRight = -24;
        minimap.OffsetTop = 66;
        minimap.OffsetBottom = 232;

        // Top-center floating toast
        _noticeLabel = CreateLabel("", 14, new Color(0.96f, 0.95f, 0.88f));
        _noticeLabel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _noticeLabel.OffsetLeft = 360;
        _noticeLabel.OffsetRight = -420;
        _noticeLabel.OffsetTop = 24;
        _noticeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _noticeLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _noticeLabel.AddThemeConstantOverride("outline_size", 5);
        _noticeLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        layer.AddChild(_noticeLabel);

        // Bottom-left: HP & Spirit bars
        var vitalsBox = new VBoxContainer();
        vitalsBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        vitalsBox.OffsetLeft = 24;
        vitalsBox.OffsetTop = -64;
        vitalsBox.OffsetRight = 270;
        vitalsBox.OffsetBottom = -16;
        vitalsBox.AddThemeConstantOverride("separation", 6);
        layer.AddChild(vitalsBox);

        (_hpBar, _hpText) = AddVitalRow(vitalsBox, "气血", new Color(0.76f, 0.34f, 0.34f));
        (_spiritBar, _spiritText) = AddVitalRow(vitalsBox, "灵力", new Color(0.45f, 0.72f, 0.88f));

        // Bottom-center: Complete 6-slot Combat Skill Bar
        var skillBar = new HBoxContainer();
        skillBar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
        skillBar.OffsetLeft = -330;
        skillBar.OffsetRight = 330;
        skillBar.OffsetTop = -64;
        skillBar.OffsetBottom = -14;
        skillBar.Alignment = BoxContainer.AlignmentMode.Center;
        skillBar.AddThemeConstantOverride("separation", 6);
        layer.AddChild(skillBar);

        _slotSlashLbl = AddSkillSlot(skillBar, "[左/J] 剑击\n连招0/3 · 意0/6", new Color(0.95f, 0.90f, 0.74f));
        _slotSpellLbl = AddSkillSlot(skillBar, "[E] 寒魄新星\n就绪", new Color(0.62f, 0.90f, 1.0f));
        _slotBellLbl = AddSkillSlot(skillBar, "[Q] 镇魂铃\n打断/弹反/处决", new Color(1.0f, 0.86f, 0.52f));
        _slotDodgeLbl = AddSkillSlot(skillBar, "[Space] 身法\n完美闪避·雷影", new Color(0.74f, 0.86f, 1.0f));
        _slotUltLbl = AddSkillSlot(skillBar, "[R] 万剑归宗\n就绪", new Color(1.0f, 0.92f, 0.64f));
        _slotFlyLbl = AddSkillSlot(skillBar, "[Shift] 御剑\n御剑疾行", new Color(0.60f, 0.96f, 0.82f));

        // Bottom-right: Element selector indicator
        var rightHints = new VBoxContainer();
        rightHints.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        rightHints.OffsetLeft = -345;
        rightHints.OffsetRight = -22;
        rightHints.OffsetTop = -60;
        rightHints.OffsetBottom = -16;
        rightHints.AddThemeConstantOverride("separation", 4);
        layer.AddChild(rightHints);

        _elementLabel = CreateLabel("[●1 寒霜] [ 2 玄火] [ 3 惊雷]", 13, new Color(0.84f, 0.94f, 1.0f));
        _elementLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _elementLabel.AddThemeConstantOverride("outline_size", 4);
        _elementLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        rightHints.AddChild(_elementLabel);

        var controls = "中键寻路 · WASD 移动 · 右键拖动镜头 · F 交互";
        if (ActorVisual.HasTripoPreviewAsset) controls += "\nF8 切换角色外观 · F9 施法预览";
        var keyHint = CreateLabel(controls, 12, new Color(0.88f, 0.90f, 0.94f));
        keyHint.HorizontalAlignment = HorizontalAlignment.Right;
        keyHint.AddThemeConstantOverride("outline_size", 4);
        keyHint.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        rightHints.AddChild(keyHint);

        // Contextual interact prompt above skill bar
        _promptLabel = CreateLabel("", 16, new Color(1.0f, 0.92f, 0.60f));
        _promptLabel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        _promptLabel.OffsetTop = -98;
        _promptLabel.OffsetBottom = -68;
        _promptLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _promptLabel.AddThemeConstantOverride("outline_size", 6);
        _promptLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.90f));
        _promptLabel.Visible = false;
        layer.AddChild(_promptLabel);

        // Interactive Mortal Life panel & 17-Beast Codex panel
        _mortalPanel = new MortalPanel(_font, (siteId, action) => _net.SendMortalAction(siteId, action));
        layer.AddChild(_mortalPanel.Root);

        _codexPanel = new BeastCodexPanel(_font);
        layer.AddChild(_codexPanel.Root);

        layer.AddChild(_worldMap.Root);

        // Center Login Overlay
        _loginPanel = CreateInkPanel();
        _loginPanel.SetAnchorsPreset(Control.LayoutPreset.Center);
        _loginPanel.OffsetLeft = -210;
        _loginPanel.OffsetRight = 210;
        _loginPanel.OffsetTop = -150;
        _loginPanel.OffsetBottom = 150;
        layer.AddChild(_loginPanel);

        var loginBox = new VBoxContainer();
        loginBox.AddThemeConstantOverride("separation", 12);
        _loginPanel.AddChild(loginBox);

        var hero = CreateLabel("尘 仙 纪", 32, new Color(0.98f, 0.89f, 0.64f));
        hero.HorizontalAlignment = HorizontalAlignment.Center;
        loginBox.AddChild(hero);

        var sub = CreateLabel("山门凡居坊 · 幽翠灵林十七妖兽 · 九境仙途", 13, new Color(0.78f, 0.86f, 0.94f));
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        loginBox.AddChild(sub);

        var sampleNames = new[] { "阿尘", "青砚", "林晚照", "沈听霜", "陆尘舟" };
        var pickName = sampleNames[Random.Shared.Next(sampleNames.Length)];

        _nameEdit = new LineEdit { Text = pickName, PlaceholderText = "输入你的名号" };
        _nameEdit.AddThemeFontOverride("font", _font);
        _nameEdit.AddThemeFontSizeOverride("font_size", 16);
        loginBox.AddChild(_nameEdit);

        _hostEdit = new LineEdit { Text = "127.0.0.1:7777", PlaceholderText = "本地服地址，例如 127.0.0.1:7777" };
        _hostEdit.AddThemeFontOverride("font", _font);
        _hostEdit.AddThemeFontSizeOverride("font_size", 15);
        loginBox.AddChild(_hostEdit);

        var joinBtn = new Button { Text = "踏入尘仙山门（连接本地服）", CustomMinimumSize = new Vector2(0, 44) };
        joinBtn.AddThemeFontOverride("font", _font);
        joinBtn.AddThemeFontSizeOverride("font_size", 16);
        joinBtn.Pressed += StartConnect;
        loginBox.AddChild(joinBtn);

        _loginStatus = CreateLabel("提示：先在终端运行 ./run-server.sh，再点击入世", 12, new Color(0.86f, 0.82f, 0.68f));
        _loginStatus.HorizontalAlignment = HorizontalAlignment.Center;
        _loginStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        loginBox.AddChild(_loginStatus);
    }

    private Button CreateHudButton(string text)
    {
        var btn = new Button { Text = text, CustomMinimumSize = new Vector2(0, 32) };
        btn.AddThemeFontOverride("font", _font);
        btn.AddThemeFontSizeOverride("font_size", 13);
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.10f, 0.16f, 0.22f, 0.84f),
            BorderColor = new Color(0.76f, 0.66f, 0.45f, 0.65f),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
            ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 4, ContentMarginBottom = 4,
        };
        btn.AddThemeStyleboxOverride("normal", style);
        return btn;
    }

    private Label AddSkillSlot(HBoxContainer parent, string text, Color color)
    {
        var card = new PanelContainer { CustomMinimumSize = new Vector2(104, 46) };
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.12f, 0.18f, 0.84f),
            BorderColor = new Color(color.R, color.G, color.B, 0.55f),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
            ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 4, ContentMarginBottom = 4,
        };
        card.AddThemeStyleboxOverride("panel", style);
        parent.AddChild(card);

        var lbl = CreateLabel(text, 11, color);
        lbl.HorizontalAlignment = HorizontalAlignment.Center;
        lbl.VerticalAlignment = VerticalAlignment.Center;
        card.AddChild(lbl);
        return lbl;
    }

    private (ProgressBar Bar, Label ValueLabel) AddVitalRow(VBoxContainer parent, string name, Color fill)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);

        var nameLbl = CreateLabel(name, 13, new Color(0.92f, 0.94f, 0.96f));
        nameLbl.AddThemeConstantOverride("outline_size", 4);
        nameLbl.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        row.AddChild(nameLbl);

        var bar = CreateBar(fill);
        bar.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(bar);

        var valLbl = CreateLabel("100/100", 12, new Color(0.88f, 0.91f, 0.94f));
        valLbl.CustomMinimumSize = new Vector2(54, 0);
        valLbl.AddThemeConstantOverride("outline_size", 4);
        valLbl.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        row.AddChild(valLbl);
        return (bar, valLbl);
    }

    private PanelContainer CreateSubtleCard()
    {
        var panel = new PanelContainer();
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.11f, 0.15f, 0.21f, 0.72f),
            BorderColor = new Color(0.76f, 0.66f, 0.45f, 0.45f),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4,
            ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 8, ContentMarginBottom = 8,
        };
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    private PanelContainer CreateInkPanel()
    {
        var panel = new PanelContainer();
        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.11f, 0.16f, 0.90f),
            BorderColor = new Color(0.76f, 0.64f, 0.40f, 0.85f),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
            ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12,
        };
        panel.AddThemeStyleboxOverride("panel", style);
        return panel;
    }

    private Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }

    private static ProgressBar CreateBar(Color fill)
    {
        var bar = new ProgressBar
        {
            MinValue = 0, MaxValue = 100, Value = 100,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 8),
        };
        var bg = new StyleBoxFlat { BgColor = new Color(0.10f, 0.14f, 0.20f, 0.78f), CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2 };
        var fg = new StyleBoxFlat { BgColor = fill, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2 };
        bar.AddThemeStyleboxOverride("background", bg);
        bar.AddThemeStyleboxOverride("fill", fg);
        return bar;
    }
}
