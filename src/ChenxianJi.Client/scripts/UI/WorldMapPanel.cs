using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

internal sealed class WorldMapPanel
{
    private static readonly Color Gold = new("#ffe29a");
    private static readonly Color Ink = new("#162624");
    private static readonly Color Paper = new("#eee8d1");
    private static readonly Color Muted = new("#aabbaf");
    private static readonly Color Frame = new("#716a50");
    private static readonly Color Roof = new("#9a8f73");
    private static readonly Color Canopy = new("#3d6b5a");

    private readonly record struct Landmark(string Name, Vector2 Position, bool LabelOnLeft = false, float LabelOffsetY = 0f);

    private readonly SystemFont _font;
    private readonly Control _map;
    private readonly Label _hint;
    private readonly Button _sanctuaryTab;
    private readonly Button _wildsTab;
    private readonly Action<MoveDestination> _move;
    private readonly Vector2 _wildsAltar;
    private readonly Landmark[] _sanctuaryLandmarks;
    private readonly Landmark[] _wildsLandmarks;
    private readonly Dictionary<ZoneId, Texture2D> _textures = [];
    private ZoneId _currentZone;
    private ZoneId _viewedZone;
    private Vector2? _playerPosition;
    private Vector2 _playerFacing;

    public ColorRect Root { get; }
    public Button Minimap { get; }
    public bool Visible => Root.Visible;

    public WorldMapPanel(SystemFont font, Vector3 wildsAltarPosition, Action toggle, Action<MoveDestination> move)
    {
        _font = font;
        _move = move;
        _wildsAltar = new Vector2(wildsAltarPosition.X, wildsAltarPosition.Z);
        _sanctuaryLandmarks =
        [
            new("灵林传送阵", new(CombatRules.SanctuaryPortalZone.X, CombatRules.SanctuaryPortalZone.Z)),
            new("问心石碑", new(CombatRules.SpiritMirrorZone.X, CombatRules.SpiritMirrorZone.Z), true),
            SiteLandmark("mirror"),
            SiteLandmark("market", labelOnLeft: true),
            SiteLandmark("ferry", labelOnLeft: true),
            SiteLandmark("farm", labelOnLeft: true),
            SiteLandmark("tea", labelOnLeft: true),
            SiteLandmark("fishing"),
            SiteLandmark("pavilion"),
            SiteLandmark(LinanVenues.Garden.Site, labelOnLeft: true),
            SiteLandmark(LinanVenues.Pasture.Site, labelOnLeft: true),
            SiteLandmark(LinanVenues.Woodlot.Site, labelOnLeft: true),
            SiteLandmark(LinanVenues.GeneralStore.Site, labelOnLeft: true),
            SiteLandmark(LinanVenues.NoodleStall.Site, labelOnLeft: true),
            SiteLandmark(LinanVenues.Inn.Site, labelOnLeft: true, labelOffsetY: 4f),
            SiteLandmark(LinanVenues.DyeWorks.Site),
            SiteLandmark(LinanVenues.Watermill.Site),
            SiteLandmark(LinanVenues.Academy.Site, labelOnLeft: true, labelOffsetY: 6f),
            SiteLandmark(LinanVenues.AncestralHall.Site),
        ];
        _wildsLandmarks =
        [
            new("妖王古坛", _wildsAltar),
            new("归宗传送阵", new(CombatRules.WildsPortalZone.X, CombatRules.WildsPortalZone.Z)),
        ];

        Minimap = new Button
        {
            Name = "Minimap",
            CustomMinimumSize = new Vector2(166, 166),
            Visible = false,
            ClipContents = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseForcePassScrollEvents = false,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = "打开地图 [G]",
        };
        var transparent = new StyleBoxEmpty();
        Minimap.AddThemeStyleboxOverride("normal", transparent);
        Minimap.AddThemeStyleboxOverride("hover", transparent);
        Minimap.AddThemeStyleboxOverride("pressed", transparent);
        Minimap.Draw += DrawMinimap;
        Minimap.Pressed += toggle;

        Root = new ColorRect
        {
            Color = new Color(0.025f, 0.045f, 0.06f, 0.76f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        Root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        Root.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        var panel = new PanelContainer();
        var panelStyle = MakeStyle(new Color("#14201f"), Frame);
        panelStyle.ContentMarginLeft = panelStyle.ContentMarginRight = 20;
        panelStyle.ContentMarginTop = panelStyle.ContentMarginBottom = 15;
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        center.AddChild(panel);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 12);
        panel.AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 8);
        column.AddChild(header);

        var title = MakeLabel("地图", 26, Paper);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);

        _sanctuaryTab = AddButton(header, "临安州 · 尘仙山门", () => ShowZone(ZoneId.Sanctuary));
        _wildsTab = AddButton(header, "幽翠灵林", () => ShowZone(ZoneId.Wilds));
        var tabs = new ButtonGroup();
        _sanctuaryTab.ToggleMode = _wildsTab.ToggleMode = true;
        _sanctuaryTab.ButtonGroup = _wildsTab.ButtonGroup = tabs;
        AddButton(header, "关闭 [Esc]", Close);

        _map = new Control
        {
            CustomMinimumSize = new Vector2(570, 480),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _map.Draw += () =>
        {
            _map.DrawRect(new Rect2(Vector2.Zero, _map.Size), new Color("#0d1718"));
            DrawMap(_map, _viewedZone, GetMapRect(), WorldMapTerrain.GetBounds(_viewedZone));
        };
        _map.GuiInput += OnMapInput;
        _map.Resized += _map.QueueRedraw;
        column.AddChild(_map);

        var footer = new HBoxContainer();
        column.AddChild(footer);
        var legend = MakeLabel("金色箭头 · 当前位置", 13, Gold);
        legend.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        footer.AddChild(legend);
        _hint = MakeLabel("", 13, Muted);
        footer.AddChild(_hint);
    }

    public void Open()
    {
        ShowZone(_currentZone);
        Root.Show();
    }

    public void Close() => Root.Hide();

    public void UpdatePlayer(ZoneId zone, ActorSnapshot? player)
    {
        Vector2? position = player is null ? null : new Vector2(player.X, player.Z);
        var facing = player is null ? Vector2.Zero : new Vector2(player.FacingX, player.FacingZ);
        var zoneChanged = _currentZone != zone;
        if (!zoneChanged && _playerPosition == position && _playerFacing == facing) return;

        _currentZone = zone;
        _playerPosition = position;
        _playerFacing = facing;
        Minimap.Visible = position.HasValue;
        if (position.HasValue)
        {
            PrepareTexture(zone);
            Minimap.QueueRedraw();
        }
        if (!Visible) return;
        if (zoneChanged) ShowZone(zone);
        else _map.QueueRedraw();
    }

    private void PrepareTexture(ZoneId zone)
    {
        if (!_textures.ContainsKey(zone))
            _textures[zone] = WorldMapTerrain.CreateTexture(zone, _wildsAltar);
    }

    private void ShowZone(ZoneId zone)
    {
        PrepareTexture(zone);
        _viewedZone = zone;
        _sanctuaryTab.SetPressedNoSignal(zone == ZoneId.Sanctuary);
        _wildsTab.SetPressedNoSignal(zone == ZoneId.Wilds);
        var isCurrent = zone == _currentZone;
        _hint.Text = isCurrent ? "左键点击地图 · 自动寻路" : "异地地图 · 仅供查看";
        _map.MouseDefaultCursorShape = isCurrent ? Control.CursorShape.Cross : Control.CursorShape.Arrow;
        _map.QueueRedraw();
    }

    private Rect2 GetMapRect()
    {
        const float padding = 6f;
        var bounds = WorldMapTerrain.GetBounds(_viewedZone);
        var available = _map.Size - Vector2.One * (2f * padding);
        var scale = MathF.Min(available.X / bounds.Size.X, available.Y / bounds.Size.Y);
        var mapSize = bounds.Size * scale;
        return new Rect2((_map.Size - mapSize) * 0.5f, mapSize);
    }

    private void OnMapInput(InputEvent input)
    {
        if (_viewedZone != _currentZone || _playerPosition is null
            || input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } click)
            return;

        var rect = GetMapRect();
        if (!rect.HasPoint(click.Position)) return;
        var bounds = WorldMapTerrain.GetBounds(_viewedZone);
        var point = bounds.Position + (click.Position - rect.Position) / rect.Size * bounds.Size;
        if (_viewedZone == ZoneId.Sanctuary)
        {
            // The new venue pins sit at their walkable entrances. Snap near misses to the pin.
            var closestDistance = 6f * 6f;
            foreach (var venue in LinanVenues.All)
            {
                var entrance = new Vector2(venue.Site.X, venue.Site.Z);
                var screenPoint = rect.Position + (entrance - bounds.Position) / bounds.Size * rect.Size;
                var distance = click.Position.DistanceSquaredTo(screenPoint);
                if (distance >= closestDistance) continue;
                closestDistance = distance;
                point = entrance;
            }
        }
        _map.AcceptEvent();
        Close();
        _move(new MoveDestination(point.X, point.Y, _currentZone));
    }

    private void DrawMinimap()
    {
        if (_playerPosition is not { } player) return;
        var bounds = WorldMapTerrain.GetBounds(_currentZone);
        var halfSize = Vector2.One * (_currentZone == ZoneId.Wilds ? 11f : 26f);
        var center = player.Clamp(bounds.Position + halfSize, bounds.End - halfSize);
        DrawMap(Minimap, _currentZone, new Rect2(Vector2.Zero, Minimap.Size), new Rect2(center - halfSize, halfSize * 2f));
    }

    private void DrawMap(Control canvas, ZoneId zone, Rect2 rect, Rect2 view)
    {
        if (!_textures.TryGetValue(zone, out var texture)) return;

        var minimap = canvas == Minimap;
        var bounds = WorldMapTerrain.GetBounds(zone);
        var texels = texture.GetSize() / bounds.Size;
        var source = new Rect2((view.Position - bounds.Position) * texels, view.Size * texels);
        var scale = rect.Size.X / view.Size.X;
        Vector2 Project(Vector2 point) => rect.Position + (point - view.Position) * scale;

        canvas.DrawTextureRectRegion(texture, rect, source);
        var gridColor = new Color(0.91f, 0.93f, 0.79f, 0.09f);
        var gridStep = zone == ZoneId.Wilds ? 5f : minimap ? 10f : 20f;
        for (float x = MathF.Ceiling(view.Position.X / gridStep) * gridStep; x < view.End.X; x += gridStep)
            canvas.DrawLine(Project(new(x, view.Position.Y)), Project(new(x, view.End.Y)), gridColor);
        for (float z = MathF.Ceiling(view.Position.Y / gridStep) * gridStep; z < view.End.Y; z += gridStep)
            canvas.DrawLine(Project(new(view.Position.X, z)), Project(new(view.End.X, z)), gridColor);

        if (zone == ZoneId.Sanctuary)
        {
            foreach (var building in WorldCollisions.SanctuaryOccluders)
            {
                var size = new Vector2(building.HalfX, building.HalfZ);
                var center = new Vector2(building.CenterX, building.CenterZ);
                var footprint = new Rect2(Project(center - size), size * (2f * scale)).Intersection(rect);
                if (!footprint.HasArea()) continue;
                canvas.DrawRect(footprint, Roof);
                canvas.DrawRect(footprint, Ink, false);
            }
        }
        else
        {
            foreach (var tree in WorldCollisions.WildsCircles)
            {
                var center = Project(new(tree.X, tree.Z));
                canvas.DrawCircle(center, tree.Radius * scale, Canopy);
                canvas.DrawCircle(center, tree.Radius * scale, Ink, false, 1f, true);
            }
        }

        var landmarks = zone == ZoneId.Wilds ? _wildsLandmarks : _sanctuaryLandmarks;
        foreach (var landmark in landmarks)
        {
            if (view.HasPoint(landmark.Position))
                DrawLandmark(canvas, Project(landmark.Position), landmark, rect, showLabel: !minimap);
        }

        var compassOffset = minimap ? new Vector2(-15, 24) : new Vector2(-24, 35);
        DrawCompass(canvas, rect.Position + new Vector2(rect.Size.X, 0) + compassOffset);
        if (zone == _currentZone && _playerPosition is { } player)
            DrawPlayer(canvas, Project(player));

        canvas.DrawRect(rect, Frame, false);
    }

    private void DrawLandmark(Control canvas, Vector2 point, Landmark landmark, Rect2 rect, bool showLabel)
    {
        const int fontSize = 13;
        canvas.DrawCircle(point, 4.5f, Ink, true, -1f, true);
        canvas.DrawCircle(point, 2.5f, Paper, true, -1f, true);
        if (!showLabel) return;

        var width = _font.GetStringSize(landmark.Name, fontSize: fontSize).X;
        var textX = landmark.LabelOnLeft ? point.X - width - 8f : point.X + 8f;
        textX = Math.Clamp(textX, rect.Position.X + 5f, rect.End.X - width - 5f);
        DrawText(canvas, new Vector2(textX, point.Y + 4f + landmark.LabelOffsetY), landmark.Name, fontSize, Paper);
    }

    private void DrawCompass(Control canvas, Vector2 point)
    {
        DrawText(canvas, point + new Vector2(-6f, -12f), "北", 12, Paper);
        canvas.DrawColoredPolygon(
            [point + new Vector2(0, -6), point + new Vector2(-6, 10), point, point + new Vector2(6, 10)],
            Paper);
    }

    private void DrawPlayer(Control canvas, Vector2 point)
    {
        var direction = _playerFacing == Vector2.Zero ? Vector2.Up : _playerFacing.Normalized();
        var side = direction.Orthogonal();
        canvas.DrawCircle(point, 11f, Ink, true, -1f, true);
        canvas.DrawColoredPolygon(
            [point + direction * 9f, point - direction * 5f + side * 5.5f,
                point - direction * 2f, point - direction * 5f - side * 5.5f], Gold);
    }

    private void DrawText(Control canvas, Vector2 position, string text, int size, Color color)
    {
        canvas.DrawStringOutline(_font, position, text, fontSize: size, size: 4, modulate: Ink);
        canvas.DrawString(_font, position, text, fontSize: size, modulate: color);
    }

    private static Landmark SiteLandmark(string id, bool labelOnLeft = false) =>
        SiteLandmark(MortalRules.Sites.First(site => site.Id == id), labelOnLeft);

    private static Landmark SiteLandmark(MortalSiteDef site, bool labelOnLeft = false, float labelOffsetY = 0f) =>
        new(site.Name, new Vector2(site.X, site.Z), labelOnLeft, labelOffsetY);

    private static StyleBoxFlat MakeStyle(Color background, Color border) => new()
    {
        BgColor = background,
        BorderColor = border,
        BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1, BorderWidthBottom = 1,
        CornerRadiusTopLeft = 5, CornerRadiusTopRight = 5, CornerRadiusBottomLeft = 5, CornerRadiusBottomRight = 5,
    };

    private Button AddButton(HBoxContainer parent, string text, Action pressed)
    {
        var button = new Button
        {
            Text = text,
            CustomMinimumSize = new Vector2(100, 32),
            FocusMode = Control.FocusModeEnum.None,
        };
        button.AddThemeFontOverride("font", _font);
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeColorOverride("font_color", Paper);
        button.AddThemeColorOverride("font_pressed_color", Gold);
        button.AddThemeStyleboxOverride("normal", MakeStyle(Ink, Frame));
        button.AddThemeStyleboxOverride("hover", MakeStyle(new Color("#2b413a"), Frame));
        button.AddThemeStyleboxOverride("pressed", MakeStyle(new Color("#394336"), new Color("#b5a273")));
        button.Pressed += pressed;
        parent.AddChild(button);
        return button;
    }

    private Label MakeLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
