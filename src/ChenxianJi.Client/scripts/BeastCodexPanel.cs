using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class BeastCodexPanel
{
    private readonly SystemFont _font;
    private readonly VBoxContainer _listBox;
    private readonly Label _summaryLabel;
    private readonly Label _dropsLabel;

    public PanelContainer Root { get; }
    public bool Visible => Root.Visible;

    public BeastCodexPanel(SystemFont font)
    {
        _font = font;

        Root = new PanelContainer { Visible = false };
        Root.SetAnchorsPreset(Control.LayoutPreset.Center);
        Root.OffsetLeft = -380;
        Root.OffsetRight = 380;
        Root.OffsetTop = -270;
        Root.OffsetBottom = 270;

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.07f, 0.11f, 0.15f, 0.94f),
            BorderColor = new Color(0.78f, 0.68f, 0.44f, 0.88f),
            BorderWidthBottom = 1, BorderWidthLeft = 1, BorderWidthRight = 1, BorderWidthTop = 1,
            CornerRadiusBottomLeft = 6, CornerRadiusBottomRight = 6, CornerRadiusTopLeft = 6, CornerRadiusTopRight = 6,
            ContentMarginLeft = 18, ContentMarginRight = 18, ContentMarginTop = 14, ContentMarginBottom = 14,
        };
        Root.AddThemeStyleboxOverride("panel", style);

        var outer = new VBoxContainer();
        outer.AddThemeConstantOverride("separation", 8);
        Root.AddChild(outer);

        var header = new HBoxContainer();
        outer.AddChild(header);

        var title = CreateLabel("幽翠灵林 · 十七妖兽图鉴与材料行囊", 20, new Color(0.98f, 0.90f, 0.65f));
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);

        var closeBtn = new Button { Text = "关闭 [B]" };
        closeBtn.AddThemeFontOverride("font", _font);
        closeBtn.AddThemeFontSizeOverride("font_size", 13);
        closeBtn.Pressed += Close;
        header.AddChild(closeBtn);

        _summaryLabel = CreateLabel("全图鉴 17 种野生妖兽 · 克制规律：火克冰毒，冰克火，雷克水风", 13, new Color(0.78f, 0.90f, 0.92f));
        outer.AddChild(_summaryLabel);

        _dropsLabel = CreateLabel("储物袋妖兽材料：暂无（前往幽翠灵林斩杀妖兽即可掉落入袋）", 13, new Color(0.64f, 0.96f, 0.84f));
        _dropsLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        outer.AddChild(_dropsLabel);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        outer.AddChild(scroll);

        _listBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _listBox.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(_listBox);

        Refresh(new PlayerCombatStateMessage());
    }

    public void Toggle(PlayerCombatStateMessage state)
    {
        if (Root.Visible)
        {
            Close();
        }
        else
        {
            Refresh(state);
            Root.Visible = true;
        }
    }

    public void Close() => Root.Visible = false;

    public void Refresh(PlayerCombatStateMessage state)
    {
        var slainSpecies = state.SlainBeasts.Count(kv => kv.Value > 0);
        var totalKills = state.SlainBeasts.Values.Sum();
        _summaryLabel.Text = $"已斩杀种类 {slainSpecies}/17  ·  累计斩妖 {totalKills} 只  ·  克制：火克冰毒 / 冰克火 / 雷克水风";

        if (state.BeastDrops.Count == 0)
        {
            _dropsLabel.Text = "储物袋妖兽材料：暂无（进入「幽翠灵林」击败任意妖兽即可收集 32 种妖兽材料）";
        }
        else
        {
            var items = state.BeastDrops
                .Where(kv => kv.Value > 0)
                .Select(kv =>
                {
                    var name = BeastCatalog.Materials.TryGetValue(kv.Key, out var m) ? m.Name : kv.Key;
                    return $"{name}×{kv.Value}";
                });
            _dropsLabel.Text = "储物袋妖兽材料：" + string.Join("  ·  ", items);
        }

        foreach (Node child in _listBox.GetChildren())
            child.QueueFree();

        foreach (var beast in BeastCatalog.All)
        {
            var elInfo = BeastCatalog.GetElementInfo(beast.Element);
            var counterText = elInfo.CounterElement == ElementType.None
                ? "无属性弱点（可用镇魂铃破势）"
                : $"弱点：{CombatRules.ElementName(elInfo.CounterElement)}灵诀";
            var kills = state.SlainBeasts.GetValueOrDefault(beast.Id);
            var drops = string.Join(" / ", beast.Drops.Select(d => d.Name));

            var card = new PanelContainer();
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.16f, 0.21f, 0.85f),
                BorderColor = Color.FromHtml(beast.ColorHex) with { A = 0.55f },
                BorderWidthLeft = 3,
                ContentMarginLeft = 10, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6,
            };
            card.AddThemeStyleboxOverride("panel", cardStyle);

            var col = new VBoxContainer();
            col.AddThemeConstantOverride("separation", 2);
            card.AddChild(col);

            var top = CreateLabel(
                $"[{elInfo.Label}] {beast.Name}（HP {beast.MaxHp} · 招式：{beast.SkillName}）  —  {counterText}   |   已斩 {kills}",
                14,
                Color.FromHtml(beast.ColorHex).Lightened(0.22f));
            col.AddChild(top);

            var detail = CreateLabel(
                $"特征：{beast.ShapeSummary}   ·   掉落：{drops}\n预警：{beast.SkillCue}",
                12,
                new Color(0.84f, 0.89f, 0.92f));
            detail.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            col.AddChild(detail);

            _listBox.AddChild(card);
        }
    }

    private Label CreateLabel(string text, int size, Color color)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", _font);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
