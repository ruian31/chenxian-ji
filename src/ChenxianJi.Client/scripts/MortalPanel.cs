using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed class MortalPanel
{
    public PanelContainer Root { get; }
    public string ActiveSiteId { get; private set; } = "";
    public bool Visible => Root.Visible;

    private readonly SystemFont _font;
    private readonly Action<string, string> _onAction;
    private readonly Label _titleLabel;
    private readonly Label _statsLabel;
    private readonly Label _descLabel;
    private readonly HBoxContainer _actionsRow;
    private readonly Label _tasksLabel;
    private readonly Label _feedbackLabel;

    public MortalPanel(SystemFont font, Action<string, string> onAction)
    {
        _font = font;
        _onAction = onAction;

        Root = new PanelContainer { Visible = false };
        Root.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        Root.OffsetLeft = -450;
        Root.OffsetRight = -22;
        Root.OffsetTop = -240;
        Root.OffsetBottom = 240;

        var style = new StyleBoxFlat
        {
            BgColor = new Color(0.08f, 0.11f, 0.15f, 0.93f),
            BorderColor = new Color(0.84f, 0.69f, 0.42f, 0.90f),
            BorderWidthBottom = 1,
            BorderWidthLeft = 1,
            BorderWidthRight = 1,
            BorderWidthTop = 1,
            CornerRadiusBottomLeft = 8,
            CornerRadiusBottomRight = 8,
            CornerRadiusTopLeft = 8,
            CornerRadiusTopRight = 8,
            ContentMarginLeft = 18,
            ContentMarginRight = 18,
            ContentMarginTop = 14,
            ContentMarginBottom = 14,
        };
        Root.AddThemeStyleboxOverride("panel", style);

        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        Root.AddChild(box);

        var headRow = new HBoxContainer();
        box.AddChild(headRow);

        _titleLabel = MakeLabel("凡居生计", 20, new Color(0.98f, 0.89f, 0.65f));
        _titleLabel.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        headRow.AddChild(_titleLabel);

        var closeBtn = new Button { Text = "关闭 (Esc)" };
        closeBtn.AddThemeFontOverride("font", _font);
        closeBtn.AddThemeFontSizeOverride("font_size", 13);
        closeBtn.Pressed += Close;
        headRow.AddChild(closeBtn);

        _statsLabel = MakeLabel("", 14, new Color(0.94f, 0.86f, 0.62f));
        box.AddChild(_statsLabel);

        _descLabel = MakeLabel("", 14, new Color(0.90f, 0.93f, 0.96f));
        _descLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_descLabel);

        _actionsRow = new HBoxContainer();
        _actionsRow.AddThemeConstantOverride("separation", 8);
        box.AddChild(_actionsRow);

        _feedbackLabel = MakeLabel("", 13, new Color(0.68f, 0.94f, 0.84f));
        _feedbackLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_feedbackLabel);

        box.AddChild(new HSeparator());

        _tasksLabel = MakeLabel("", 13, new Color(0.82f, 0.86f, 0.90f));
        _tasksLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_tasksLabel);
    }

    public void Open(string siteId, MortalStateView state)
    {
        ActiveSiteId = siteId;
        Root.Visible = true;
        Refresh(state);
    }

    public void Close()
    {
        ActiveSiteId = "";
        Root.Visible = false;
    }

    public void Refresh(MortalStateView state)
    {
        if (!Root.Visible || string.IsNullOrEmpty(ActiveSiteId)) return;

        var insightText = state.HasInsight ? $"  |  {state.SpiritRoot}·{state.MortalTalent}" : "";
        _statsLabel.Text = $"铜钱 {state.Coins}   稻种 {state.Seeds}   稻谷 {state.Rice}   鲜鱼 {state.Fish}{insightText}";

        foreach (Node child in _actionsRow.GetChildren())
        {
            child.QueueFree();
        }

        // Check residents first
        var resident = MortalRules.Residents.FirstOrDefault(r => r.Id == ActiveSiteId);
        if (!string.IsNullOrEmpty(resident.Id))
        {
            _titleLabel.Text = $"{resident.Name} · {resident.Role}";
            _descLabel.Text = string.IsNullOrEmpty(state.Message)
                ? $"点击下方按钮和{resident.Name}聊聊山门凡居的日常。"
                : state.Message;
            AddActionButton($"和{resident.Name}再聊几句", "chat", true);
        }
        else
        {
            switch (ActiveSiteId)
            {
                case "farm":
                    _titleLabel.Text = "南畦稻田";
                    _descLabel.Text = state.Plot switch
                    {
                        PlotStage.Empty => "田里还空着，备好稻种即可播种。",
                        PlotStage.Dry => "稻种已下田，请浇一遍水让稻苗抽芽。",
                        PlotStage.Growing => $"稻苗已饮水，约 {state.RipeRemainingSec} 秒后稻穗金黄成熟。",
                        PlotStage.Ripe => "稻穗沉甸甸的，可以收割入袋了！",
                        _ => "",
                    };
                    AddActionButton("播种 (1稻种)", "plant", state.Plot == PlotStage.Empty && state.Seeds > 0);
                    AddActionButton("浇水", "water", state.Plot == PlotStage.Dry);
                    AddActionButton("收割 (+3稻谷)", "harvest", state.Plot == PlotStage.Ripe);
                    break;

                case "fishing":
                    _titleLabel.Text = "凡居荷塘";
                    _descLabel.Text = !state.LineInWater
                        ? "池中锦鲤穿梭，水边有空钓位，可以抛竿。"
                        : state.BiteRemainingSec > 0
                            ? $"浮漂在水面轻晃，约 {state.BiteRemainingSec} 秒后咬钩……"
                            : "浮漂猛地一沉！鱼咬钩了，快收线！";
                    AddActionButton("抛竿", "cast", !state.LineInWater && state.Fish < 99);
                    AddActionButton("收线 (+1鲜鱼)", "reel", state.LineInWater && state.BiteRemainingSec == 0);
                    break;

                case "market":
                    _titleLabel.Text = "凡居集市";
                    _descLabel.Text = "摊贩收购稻谷与鲜鱼，也常备下季的稻种。";
                    AddActionButton("卖稻谷 (+7铜钱)", "sell", state.Rice > 0);
                    AddActionButton("卖鲜鱼 (+8铜钱)", "sell-fish", state.Fish > 0);
                    AddActionButton("买稻种 (-4铜钱)", "buy", state.Coins >= 4 && state.Seeds < 99);
                    break;

                case "workshop":
                    _titleLabel.Text = "木作工棚";
                    _descLabel.Text = state.WorkshopPrepared
                        ? "这批木件已备好，交给掌柜即可领工钱。"
                        : "照工单备料打磨木件，交货可得 10 铜钱。";
                    AddActionButton("照单备料", "prepare", !state.WorkshopPrepared);
                    AddActionButton("交货 (+10铜钱)", "deliver", state.WorkshopPrepared);
                    if (state.HasParcel)
                    {
                        AddActionButton("送达包裹 (+9铜钱)", "deliver-parcel", true);
                    }
                    break;

                case "errands":
                    _titleLabel.Text = "山门驿牌";
                    _descLabel.Text = state.HasParcel
                        ? "木作包裹已在你手中，请送到东南面的「木作工棚」领 9 铜钱。"
                        : "木作工棚托人领一份包裹，送到工棚可领 9 铜钱跑腿费。";
                    AddActionButton("领取送货包裹", "take-parcel", !state.HasParcel);
                    break;

                case "tea":
                    _titleLabel.Text = "山风茶棚";
                    _descLabel.Text = "茶壶正冒着白烟。坐下喝碗山泉热茶，歇歇脚、回满气血。";
                    AddActionButton("喝一碗热茶 (回满气血)", "drink-tea", true);
                    break;

                case "mirror":
                    _titleLabel.Text = "照灵镜";
                    if (state.HasInsight)
                    {
                        _descLabel.Text = $"镜面映出你的资质：【{state.SpiritRoot}】 · 天赋【{state.MortalTalent}】。\n现在可以过北桥去「问心石碑」按 F 引气入炼气，也可以继续留在凡居坊慢慢营生。";
                    }
                    else
                    {
                        _descLabel.Text = state.ReadyForMirror
                            ? "凡尘历练已足！可以照镜查验灵根与天赋，由你决定何时踏入仙门。"
                            : $"请先完成任意 {MortalRules.RequiredTasksForMirror} 项凡居生计任务（当前 {state.CompletedTasks.Count}/{MortalRules.RequiredTasksForMirror}），再来照灵。";
                    }
                    AddActionButton(state.HasInsight ? "再观镜中资质" : "查验灵根与天赋", "read-root", state.ReadyForMirror || state.HasInsight);
                    break;
            }
        }

        _feedbackLabel.Text = string.IsNullOrEmpty(resident.Id) ? state.Message : "";

        var lines = new List<string> { $"凡居生计进度（{state.CompletedTasks.Count} / {MortalRules.Tasks.Count}，完成任意 2 项可照灵测根）：" };
        foreach (var task in MortalRules.Tasks)
        {
            var done = state.CompletedTasks.Contains(task.Id);
            lines.Add($"{(done ? "✔" : "○")} {task.Name} — {task.Description}");
        }
        _tasksLabel.Text = string.Join("\n", lines);
    }

    private void AddActionButton(string text, string actionId, bool enabled)
    {
        var btn = new Button
        {
            Text = text,
            Disabled = !enabled,
            CustomMinimumSize = new Vector2(0, 36),
        };
        btn.AddThemeFontOverride("font", _font);
        btn.AddThemeFontSizeOverride("font_size", 14);
        btn.Pressed += () => _onAction(ActiveSiteId, actionId);
        _actionsRow.AddChild(btn);
    }

    private Label MakeLabel(string text, int size, Color color)
    {
        var l = new Label { Text = text };
        l.AddThemeFontOverride("font", _font);
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", color);
        return l;
    }
}
