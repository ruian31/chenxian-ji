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
    private Camera3D _camera = null!;
    private Node3D _actorsRoot = null!;
    private MeshInstance3D _aimReticle = null!;
    private MortalPanel _mortalPanel = null!;

    // Minimal, uncluttered Xianxia HUD modeled on xuejin-wendao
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

    // Exact orthographic isometric offset from xuejin-wendao/src/app/scene-host.js
    private static readonly Vector3 CameraOffset = new(8f, 17f, 21f);

    private ElementType _selectedElement = ElementType.Frost;
    private ActionKind _queuedAction = ActionKind.None;
    private float _inputSendAccum;
    private float _animTime;
    private float _orthoSize = 18.6f;
    private Vector3 _camFocus = new(0f, 0f, 7.0f);
    private Vector2 _lastAim = new(0f, 1f);
    private string _nearbySiteId = "";
    private bool _nearbyIsNorthAltar;
    private string? _screenshotPath;
    private int _screenshotDelayFrames;
    private Vector3? _camOverride;

    public override void _Ready()
    {
        _sanctuary = WorldBuilder.BuildSanctuary(_font);
        AddChild(_sanctuary.Root);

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
            Far = 160f,
            Current = true,
            Position = _camFocus + CameraOffset,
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
            _mortalPanel.Refresh(state);
            UpdateMortalWorldVisuals(state);
        };

        var cmdArgs = OS.GetCmdlineUserArgs();
        for (int i = 0; i < cmdArgs.Length; i++)
        {
            if (cmdArgs[i] == "--screenshot" && i + 1 < cmdArgs.Length)
            {
                _screenshotPath = cmdArgs[i + 1];
                _screenshotDelayFrames = 45;
            }
            else if (cmdArgs[i] == "--cam" && i + 1 < cmdArgs.Length)
            {
                var p = cmdArgs[i + 1].Split(',');
                if (p.Length >= 2 && float.TryParse(p[0], out var cx) && float.TryParse(p[1], out var cz))
                {
                    _camOverride = new Vector3(cx, 0f, cz);
                    _camFocus = _camOverride.Value;
                    if (p.Length >= 3 && float.TryParse(p[2], out var sz))
                    {
                        _orthoSize = sz;
                        _camera.Size = sz;
                    }
                }
            }
        }
        if (cmdArgs.Contains("--autoconnect"))
        {
            StartConnect();
        }
    }

    public override void _ExitTree() => _net.Dispose();

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_net.IsConnected || _loginPanel.Visible) return;

        if (@event is InputEventKey key && key.Pressed && !key.Echo)
        {
            if (key.Keycode == Key.Escape && _mortalPanel.Visible)
            {
                _mortalPanel.Close();
                return;
            }

            switch (key.Keycode)
            {
                case Key.Key1: _selectedElement = ElementType.Frost; break;
                case Key.Key2: _selectedElement = ElementType.Fire; break;
                case Key.Key3: _selectedElement = ElementType.Thunder; break;
                case Key.J when !_mortalPanel.Visible: _queuedAction = ActionKind.SwordSlash; break;
                case Key.E when !_mortalPanel.Visible: _queuedAction = ActionKind.CastSpell; break;
                case Key.Space when !_mortalPanel.Visible: _queuedAction = ActionKind.Dodge; break;
                case Key.F: HandleInteractKey(); break;
            }
        }
        else if (@event is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp)
                _orthoSize = Math.Clamp(_orthoSize - 1.2f, 13.5f, 24.5f);
            else if (mb.ButtonIndex == MouseButton.WheelDown)
                _orthoSize = Math.Clamp(_orthoSize + 1.2f, 13.5f, 24.5f);
            else if (mb.ButtonIndex == MouseButton.Left && !_mortalPanel.Visible)
                _queuedAction = ActionKind.SwordSlash;
        }
    }

    private void HandleInteractKey()
    {
        if (!string.IsNullOrEmpty(_nearbySiteId))
        {
            if (_mortalPanel.Visible && _mortalPanel.ActiveSiteId == _nearbySiteId)
            {
                _mortalPanel.Close();
            }
            else
            {
                _mortalPanel.Open(_nearbySiteId, _net.LatestMortal);
                if (_nearbySiteId.StartsWith("resident_"))
                {
                    _net.SendMortalAction(_nearbySiteId, "chat");
                }
            }
            return;
        }

        if (_nearbyIsNorthAltar)
        {
            _queuedAction = ActionKind.Interact;
        }
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        _animTime += dt;
        _net.Poll();
        AnimateWorld(dt);

        if (_loginPanel.Visible)
        {
            _loginStatus.Text = _net.StatusText;
            if (_net.IsConnected && _net.LocalPlayerId > 0)
            {
                _loginPanel.Visible = false;
                _aimReticle.Visible = true;
            }
        }
        else if (!_net.IsConnected)
        {
            _loginPanel.Visible = true;
            _aimReticle.Visible = false;
            _mortalPanel.Close();
            _loginStatus.Text = _net.StatusText;
        }

        SyncWorldFromSnapshot(dt);
        UpdateMouseAim();

        _inputSendAccum += dt;
        if (_net.IsConnected && _net.LocalPlayerId > 0 && (_inputSendAccum >= 1f / 30f || _queuedAction != ActionKind.None))
        {
            _inputSendAccum = 0f;
            SendCurrentInput();
        }

        _camera.Size = Mathf.Lerp(_camera.Size, _orthoSize, MathF.Min(1f, dt * 8f));
        var desiredCamPos = _camFocus + CameraOffset;
        _camera.Position = _camera.Position.Lerp(desiredCamPos, MathF.Min(1f, dt * 6f));
        _camera.LookAt(_camFocus + new Vector3(0f, 0.5f, 0f), Vector3.Up);

        if (_screenshotPath is not null && !_loginPanel.Visible && --_screenshotDelayFrames <= 0)
        {
            var img = GetViewport().GetTexture().GetImage();
            img.SavePng(_screenshotPath);
            _screenshotPath = null;
            GetTree().Quit();
        }
    }

    private void AnimateWorld(float dt)
    {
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

        if (_sanctuary.FishingFloat.Visible)
        {
            _sanctuary.FishingFloat.Position = _sanctuary.FloatRestPos + new Vector3(0f, MathF.Sin(_animTime * 3.4f) * 0.04f, 0f);
            var phase = (_animTime * 0.55f) % 1f;
            _sanctuary.FishingRipple.Scale = Vector3.One * (0.5f + phase * 1.4f);
        }

        for (int i = 0; i < _sanctuary.TeaSteamPuffs.Count; i++)
        {
            var puff = _sanctuary.TeaSteamPuffs[i];
            var rise = (_animTime * 0.42f + i * 0.25f) % 1f;
            puff.Position = _sanctuary.TeaPotPos + new Vector3(MathF.Sin(_animTime * 2f + i) * 0.07f, 0.16f + rise * 0.72f, 0f);
            puff.Scale = Vector3.One * (0.6f + rise * 0.9f);
        }
    }

    private void UpdateMortalWorldVisuals(MortalStateView state)
    {
        _sanctuary.RiceSprouts.Visible = state.Plot is PlotStage.Dry or PlotStage.Growing;
        _sanctuary.RiceMature.Visible = state.Plot == PlotStage.Ripe;
        _sanctuary.FishingFloat.Visible = state.LineInWater;
        _sanctuary.FishingRipple.Visible = state.LineInWater;
    }

    private void UpdateMouseAim()
    {
        if (!_aimReticle.Visible) return;
        var mousePos = GetViewport().GetMousePosition();
        var rayOrigin = _camera.ProjectRayOrigin(mousePos);
        var rayDir = _camera.ProjectRayNormal(mousePos);
        if (MathF.Abs(rayDir.Y) < 0.001f) return;

        var t = -rayOrigin.Y / rayDir.Y;
        if (t <= 0f) return;

        var hit = rayOrigin + rayDir * t;
        _aimReticle.Position = new Vector3(hit.X, 0.05f, hit.Z);

        if (_visuals.TryGetValue(_net.LocalPlayerId, out var localVisual))
        {
            var dx = hit.X - localVisual.Position.X;
            var dz = hit.Z - localVisual.Position.Z;
            var len = MathF.Sqrt(dx * dx + dz * dz);
            if (len > 0.1f) _lastAim = new Vector2(dx / len, dz / len);
        }
    }

    private void SendCurrentInput()
    {
        var rawX = 0f;
        var rawY = 0f;
        if (!_mortalPanel.Visible)
        {
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) rawX -= 1f;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) rawX += 1f;
            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) rawY += 1f;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) rawY -= 1f;
        }

        var camFwd = -_camera.GlobalTransform.Basis.Z;
        camFwd.Y = 0f;
        camFwd = camFwd.Normalized();
        var camRight = _camera.GlobalTransform.Basis.X;
        camRight.Y = 0f;
        camRight = camRight.Normalized();
        var worldMove = camRight * rawX + camFwd * rawY;

        var action = _queuedAction;
        _queuedAction = ActionKind.None;

        _net.SendInput(new ClientInputMessage
        {
            MoveX = MathF.Round(worldMove.X, 2),
            MoveZ = MathF.Round(worldMove.Z, 2),
            AimX = MathF.Round(_lastAim.X, 2),
            AimZ = MathF.Round(_lastAim.Y, 2),
            Element = _selectedElement,
            Action = action,
        });
    }

    private void SyncWorldFromSnapshot(float dt)
    {
        var snap = _net.LatestSnapshot;
        if (snap is null) return;

        var seenIds = new HashSet<int>();
        ActorSnapshot? localActor = null;

        foreach (var actor in snap.Actors)
        {
            seenIds.Add(actor.Id);
            var isLocal = actor.Id == _net.LocalPlayerId;
            if (isLocal) localActor = actor;

            if (!_visuals.TryGetValue(actor.Id, out var visual))
            {
                visual = new ActorVisual { Name = $"Actor_{actor.Id}" };
                _actorsRoot.AddChild(visual);
                visual.Init(actor, isLocal, _font);
                _visuals[actor.Id] = visual;
            }
            else
            {
                visual.ApplySnapshot(actor);
            }
        }

        var stale = _visuals.Keys.Where(id => !seenIds.Contains(id)).ToList();
        foreach (var id in stale)
        {
            _visuals[id].QueueFree();
            _visuals.Remove(id);
        }

        while (_net.IncomingEvents.Count > 0)
            _vfx.Spawn(_net.IncomingEvents.Dequeue());

        if (localActor is not null)
        {
            if (_camOverride is null)
                _camFocus = _camFocus.Lerp(new Vector3(localActor.X, 0f, localActor.Z - 1.2f), MathF.Min(1f, dt * 6f));
            var realmName = Realms.Get(localActor.RealmRank).Name;
            var mortal = _net.LatestMortal;
            var rootTag = mortal.HasInsight ? $" · {mortal.SpiritRoot}" : "";
            _realmLabel.Text = $"{localActor.Name} · {realmName}{rootTag}";
            _hpBar.MaxValue = Math.Max(1, localActor.MaxHp);
            _hpBar.Value = localActor.Hp;
            _hpText.Text = $"{localActor.Hp}/{localActor.MaxHp}";
            _spiritBar.MaxValue = Math.Max(1, localActor.MaxSpirit);
            _spiritBar.Value = localActor.Spirit;
            _spiritText.Text = localActor.MaxSpirit > 0 ? $"{localActor.Spirit}/{localActor.MaxSpirit}" : "未引气";
            _coinsLabel.Text = $"铜钱 {mortal.Coins}   稻谷 {mortal.Rice}   鲜鱼 {mortal.Fish}   生计 {mortal.CompletedTasks.Count}/5";

            UpdateNearbyPrompt(localActor.X, localActor.Z);
        }

        _subtitleLabel.Text = $"{_net.ZoneName}  ·  在线 {snap.OnlinePlayers} 人";
        _noticeLabel.Text = _net.LatestNotice;
        _elementLabel.Text = $"[{(_selectedElement == ElementType.Frost ? "●" : " ")}1 寒霜] [{(_selectedElement == ElementType.Fire ? "●" : " ")}2 玄火] [{(_selectedElement == ElementType.Thunder ? "●" : " ")}3 惊雷]";
    }

    private void UpdateNearbyPrompt(float x, float z)
    {
        var site = MortalRules.FindNearestSite(x, z);
        if (site is not null)
        {
            _nearbySiteId = site.Value.Id;
            _nearbyIsNorthAltar = false;
            _promptLabel.Text = $"[ 按 F ]  {site.Value.Name} · {site.Value.Subtitle}";
            _promptLabel.Visible = true;
            return;
        }

        var resident = MortalRules.FindNearestResident(x, z);
        if (resident is not null)
        {
            _nearbySiteId = resident.Value.Id;
            _nearbyIsNorthAltar = false;
            _promptLabel.Text = $"[ 按 F ]  和 {resident.Value.Name}（{resident.Value.Role}）闲聊";
            _promptLabel.Visible = true;
            return;
        }

        var altar = CombatRules.SpiritMirrorZone;
        if (CombatRules.IsNear(x, z, altar.X, altar.Z, altar.Radius))
        {
            _nearbySiteId = "";
            _nearbyIsNorthAltar = true;
            _promptLabel.Text = "[ 按 F ]  问心石碑 · 引气入体 / 破境";
            _promptLabel.Visible = true;
            if (_mortalPanel.Visible) _mortalPanel.Close();
            return;
        }

        _nearbySiteId = "";
        _nearbyIsNorthAltar = false;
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

        // Top-left: Unboxed refined Xianxia title + compact status card (matches sect-lobby-production.png!)
        var headerBox = new VBoxContainer { Position = new Vector2(28, 22) };
        headerBox.AddThemeConstantOverride("separation", 3);
        layer.AddChild(headerBox);

        var title = CreateLabel("尘仙纪", 32, new Color(0.98f, 0.92f, 0.74f));
        title.AddThemeConstantOverride("outline_size", 5);
        title.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.11f, 0.16f, 0.85f));
        headerBox.AddChild(title);

        _subtitleLabel = CreateLabel("尘仙山门 · 凡居坊与问剑台", 13, new Color(0.86f, 0.91f, 0.95f));
        _subtitleLabel.AddThemeConstantOverride("outline_size", 4);
        _subtitleLabel.AddThemeColorOverride("font_outline_color", new Color(0.08f, 0.11f, 0.16f, 0.80f));
        headerBox.AddChild(_subtitleLabel);

        var goalCard = CreateSubtleCard();
        goalCard.Position = new Vector2(28, 86);
        goalCard.CustomMinimumSize = new Vector2(310, 0);
        layer.AddChild(goalCard);

        var goalBox = new VBoxContainer();
        goalBox.AddThemeConstantOverride("separation", 4);
        goalCard.AddChild(goalBox);

        _realmLabel = CreateLabel("尚未入世 · 凡人", 14, new Color(0.98f, 0.90f, 0.68f));
        goalBox.AddChild(_realmLabel);

        _coinsLabel = CreateLabel("铜钱 12   稻谷 0   鲜鱼 0   生计 0/5", 13, new Color(0.88f, 0.91f, 0.94f));
        goalBox.AddChild(_coinsLabel);

        // Subtle floating top-center toast
        _noticeLabel = CreateLabel("", 14, new Color(0.96f, 0.95f, 0.88f));
        _noticeLabel.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        _noticeLabel.OffsetLeft = 360;
        _noticeLabel.OffsetRight = -30;
        _noticeLabel.OffsetTop = 26;
        _noticeLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _noticeLabel.AddThemeConstantOverride("outline_size", 5);
        _noticeLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        layer.AddChild(_noticeLabel);

        // Bottom-left: Sleek thin HP & Spirit bars (exact xuejin-wendao bottom-left composition!)
        var vitalsBox = new VBoxContainer();
        vitalsBox.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        vitalsBox.OffsetLeft = 28;
        vitalsBox.OffsetTop = -66;
        vitalsBox.OffsetRight = 320;
        vitalsBox.OffsetBottom = -18;
        vitalsBox.AddThemeConstantOverride("separation", 6);
        layer.AddChild(vitalsBox);

        (_hpBar, _hpText) = AddVitalRow(vitalsBox, "气血", new Color(0.76f, 0.34f, 0.34f));
        (_spiritBar, _spiritText) = AddVitalRow(vitalsBox, "灵力", new Color(0.45f, 0.72f, 0.88f));

        // Bottom-right: Compact key hints + element status
        var rightHints = new VBoxContainer();
        rightHints.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        rightHints.OffsetLeft = -460;
        rightHints.OffsetRight = -24;
        rightHints.OffsetTop = -64;
        rightHints.OffsetBottom = -18;
        rightHints.AddThemeConstantOverride("separation", 4);
        layer.AddChild(rightHints);

        _elementLabel = CreateLabel("[●1 寒霜] [ 2 玄火] [ 3 惊雷]", 13, new Color(0.84f, 0.94f, 1.0f));
        _elementLabel.HorizontalAlignment = HorizontalAlignment.Right;
        _elementLabel.AddThemeConstantOverride("outline_size", 4);
        _elementLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        rightHints.AddChild(_elementLabel);

        var keyHint = CreateLabel("WASD 移动  |  F 交互  |  左键 剑击  |  E 灵诀  |  滚轮 缩放", 13, new Color(0.90f, 0.92f, 0.95f));
        keyHint.HorizontalAlignment = HorizontalAlignment.Right;
        keyHint.AddThemeConstantOverride("outline_size", 4);
        keyHint.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.85f));
        rightHints.AddChild(keyHint);

        // Contextual interact prompt at bottom-center
        _promptLabel = CreateLabel("", 16, new Color(1.0f, 0.92f, 0.60f));
        _promptLabel.SetAnchorsPreset(Control.LayoutPreset.BottomWide);
        _promptLabel.OffsetTop = -60;
        _promptLabel.OffsetBottom = -28;
        _promptLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _promptLabel.AddThemeConstantOverride("outline_size", 6);
        _promptLabel.AddThemeColorOverride("font_outline_color", new Color(0.06f, 0.09f, 0.14f, 0.90f));
        _promptLabel.Visible = false;
        layer.AddChild(_promptLabel);

        // Interactive Mortal Life panel (right side)
        _mortalPanel = new MortalPanel(_font, (siteId, action) => _net.SendMortalAction(siteId, action));
        layer.AddChild(_mortalPanel.Root);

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

        var sub = CreateLabel("山门凡居坊 · 从凡尘烟火步入九境仙途", 13, new Color(0.78f, 0.86f, 0.94f));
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

        _loginStatus = CreateLabel("提示：先在终端运行 ./run-server.sh，再开 1~2 个窗口点击入世", 12, new Color(0.86f, 0.82f, 0.68f));
        _loginStatus.HorizontalAlignment = HorizontalAlignment.Center;
        _loginStatus.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        loginBox.AddChild(_loginStatus);
    }

    private (ProgressBar Bar, Label ValueLabel) AddVitalRow(VBoxContainer parent, string name, Color fill)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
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
        valLbl.CustomMinimumSize = new Vector2(56, 0);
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
