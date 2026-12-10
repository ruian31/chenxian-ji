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
    private readonly HFlowContainer _actionsRow;
    private readonly Label _tasksLabel;
    private readonly Label _feedbackLabel;
    private readonly Dictionary<string, Button> _actionButtons = [];
    private string _renderedSiteId = "";
    private bool _isWorking;
    private int _latestBeastDropCount;

    public MortalPanel(SystemFont font, Action<string, string> onAction)
    {
        _font = font;
        _onAction = onAction;

        Root = new PanelContainer { Visible = false };
        Root.SetAnchorsPreset(Control.LayoutPreset.CenterRight);
        Root.OffsetLeft = -490;
        Root.OffsetRight = -22;
        Root.OffsetTop = -315;
        Root.OffsetBottom = 315;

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

        _actionsRow = new HFlowContainer();
        _actionsRow.AddThemeConstantOverride("h_separation", 8);
        _actionsRow.AddThemeConstantOverride("v_separation", 8);
        box.AddChild(_actionsRow);

        _feedbackLabel = MakeLabel("", 13, new Color(0.68f, 0.94f, 0.84f));
        _feedbackLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_feedbackLabel);

        box.AddChild(new HSeparator());

        _tasksLabel = MakeLabel("", 13, new Color(0.82f, 0.86f, 0.90f));
        _tasksLabel.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        box.AddChild(_tasksLabel);
    }

    public void Open(string siteId, MortalStateView state, int beastDropCount = 0)
    {
        ActiveSiteId = siteId;
        _latestBeastDropCount = beastDropCount;
        _feedbackLabel.Text = "";
        Root.Visible = true;
        Refresh(state, beastDropCount);
    }

    public void Close()
    {
        ActiveSiteId = "";
        Root.Visible = false;
    }

    public void Refresh(MortalStateView state, int? beastDropCount = null)
    {
        if (beastDropCount is not null) _latestBeastDropCount = beastDropCount.Value;
        if (!Root.Visible || string.IsNullOrEmpty(ActiveSiteId)) return;

        var insightText = state.HasInsight ? $"  |  {state.SpiritRoot}·{state.MortalTalent}" : "";
        _statsLabel.Text = $"铜钱 {state.Coins}   稻种 {state.Seeds}   稻谷 {state.Rice}   鲜鱼 {state.Fish}{insightText}";

        _isWorking = state.Work != MortalWorkKind.None;
        if (_renderedSiteId != ActiveSiteId)
        {
            foreach (var button in _actionButtons.Values)
            {
                _actionsRow.RemoveChild(button);
                button.QueueFree();
            }
            _actionButtons.Clear();
            _renderedSiteId = ActiveSiteId;
        }

        // Check residents first
        var resident = MortalRules.Residents.FirstOrDefault(r => r.Id == ActiveSiteId);
        var venue = LinanVenues.Find(ActiveSiteId);
        if (!string.IsNullOrEmpty(resident.Id))
        {
            _titleLabel.Text = $"{resident.Name} · {resident.Role}";
            _descLabel.Text = string.IsNullOrEmpty(state.Message)
                ? $"点击下方按钮和{resident.Name}聊聊山门凡居的日常。"
                : state.Message;
            AddActionButton($"和{resident.Name}再聊几句", "chat", true);
        }
        else if (venue is not null)
        {
            _titleLabel.Text = venue.Site.Name;
            _descLabel.Text = LinanVenues.GetDescription(venue, state);
            _statsLabel.Text += $"\n青菜 {state.Vegetables}   鸡蛋 {state.Eggs}   木柴 {state.Firewood}   染布 {state.DyedCloth}";
            foreach (var (id, label) in venue.Actions)
                AddActionButton(label, id, LinanVenues.GetRequirementError(id, state) is null);
        }
        else
        {
            switch (ActiveSiteId)
            {
                case "farm":
                    _titleLabel.Text = "南畦稻田";
                    _descLabel.Text = state.Plot switch
                    {
                        PlotStage.Empty when state.FarmWorkProgress > 0 => $"已播下 {state.FarmWorkProgress}/{MortalWork.RiceClumpCount} 株稻苗。",
                        PlotStage.Empty => "田里还空着，备好稻种即可播种。",
                        PlotStage.Dry => "稻种已下田，请浇一遍水让稻苗抽芽。",
                        PlotStage.Growing => $"稻苗已饮水，约 {state.RipeRemainingSec} 秒后稻穗金黄成熟。",
                        PlotStage.Ripe when state.FarmWorkProgress > 0 => $"已收割 {state.FarmWorkProgress}/{MortalWork.RiceClumpCount} 株稻穗。",
                        PlotStage.Ripe => "稻穗沉甸甸的，可以收割入袋了！",
                        _ => "",
                    };
                    AddActionButton(state.Plot == PlotStage.Empty && state.FarmWorkProgress > 0 ? "继续播种" : "播种 (1稻种)",
                        "plant", state.Plot == PlotStage.Empty && state.Seeds > 0);
                    AddActionButton("浇水", "water", state.Plot == PlotStage.Dry);
                    AddActionButton(state.Plot == PlotStage.Ripe && state.FarmWorkProgress > 0 ? "继续收割" : "收割 (+3稻谷)",
                        "harvest", state.Plot == PlotStage.Ripe && state.Rice <= 96);
                    break;

                case "fishing":
                    _titleLabel.Text = "凡居荷塘";
                    _descLabel.Text = !state.LineInWater
                        ? "池中锦鲤穿梭，水边有空钓位，可以抛竿。"
                        : state.BiteRemainingSec > 0
                            ? $"浮漂在水面轻晃，约 {state.BiteRemainingSec} 秒后咬钩……"
                            : "浮漂猛地一沉！鱼咬钩了，快收线！";
                    AddActionButton("抛竿", "cast", !state.LineInWater && state.Fish < 99);
                    AddActionButton("收线 (+1鲜鱼)", "reel", state.LineInWater && state.BiteRemainingSec == 0 && state.Fish < 99);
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
                    AddActionButton("送达包裹 (+9铜钱)", "deliver-parcel", true, visible: state.HasParcel);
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

                case "smithy":
                    _titleLabel.Text = "打铁铺 · 铁匠坊";
                    _descLabel.Text = state.ForgeHeated
                        ? "砖炉炭火烧得通红，铁胚正合火候！上铁砧锻打淬火可得 11 铜钱。"
                        : "风箱旁堆着硬木炭。先鼓风添炭把炉火烧旺，再替坊邻锻打农具铁器。";
                    AddActionButton("鼓风添炭", "stoke", !state.ForgeHeated);
                    AddActionButton("锻打成器 (+11铜钱)", "forge", state.ForgeHeated);
                    break;

                case "apothecary":
                    _titleLabel.Text = "回春药铺 · 百草堂";
                    _descLabel.Text = "檐下草药飘香，百子柜整整齐齐。可帮苏大夫分拣草药挣工钱，或抓药煎一碗安神汤回满气血。";
                    AddActionButton("分拣草药 (+7铜钱)", "sort-herbs", true);
                    AddActionButton("抓药煎汤 (-5铜钱，满血)", "brew", state.Coins >= 5);
                    break;

                case "tavern":
                    _titleLabel.Text = "望山酒肆";
                    _descLabel.Text = "二层酒楼灯笼高挂，酒幌随风轻摆。温一壶三秋青梅酒回满气血，或向往来客商打听山野传闻。";
                    AddActionButton("打听山野传闻", "rumor", true);
                    AddActionButton("温壶青梅酒 (-6铜钱，满血)", "drink-wine", state.Coins >= 6);
                    break;

                case "well":
                    _titleLabel.Text = "辘轳古井";
                    _descLabel.Text = "青石井栏被井绳磨得圆润发亮。摇起辘轳汲一桶山泉清冽井水，洗尘解乏、气血回满。";
                    AddActionButton("摇辘轳打水 (回满气血)", "draw-water", true);
                    break;

                case "mill":
                    _titleLabel.Text = "石磨晒谷场";
                    _descLabel.Text = "竹匾里铺满金黄稻谷与红椒。可将稻谷推磨碾成精米卖得高价（11铜钱），或帮忙翻晒竹匾稻谷。";
                    AddActionButton("推磨碾米 (1稻谷→+11铜钱)", "grind", state.Rice > 0);
                    AddActionButton("翻晒竹匾 (+5铜钱)", "dry-grain", true);
                    break;

                case "shrine":
                    _titleLabel.Text = "土地祠 · 红绸古树";
                    _descLabel.Text = string.IsNullOrEmpty(state.FortuneSign)
                        ? "青石小祠前香烟袅袅，旁有百年老银杏垂满红绸。不妨上炷清香，求一支古坊竹签。"
                        : $"今日签文：{state.FortuneSign}\n古树红绸轻拂，可再上香祈福或诚心叩拜。";
                    AddActionButton("上香求签 (-2铜钱)", "pray", state.Coins >= 2);
                    AddActionButton("诚心叩拜 (免费求签)", "bow", true);
                    break;

                case "post":
                    _titleLabel.Text = "青溪驿站 · 古道官驿";
                    _descLabel.Text = state.HasDockCargo
                        ? "驿站加封货箱已在你手中！请沿青石古道南行至「青溪渡口」木栈桥装船，领 14 铜钱脚钱。"
                        : "出了『凡居古坊』牌坊便是官道驿站。可接一单发往南岸「青溪渡口」的货箱，或在廊下饮茶歇脚。";
                    AddActionButton("领渡口货箱", "take-cargo", !state.HasDockCargo);
                    AddActionButton("驿馆歇脚 (满血)", "rest", true);
                    break;

                case "pavilion":
                    _titleLabel.Text = "十里长亭 · 临江望远";
                    _descLabel.Text = "四柱飞檐小亭临江而立，青石圆桌上尚有余温。凭栏吹风看乌篷帆影，读一段古道碑记与旧诗。";
                    AddActionButton("凭栏读古道风物 (满血)", "gaze", true);
                    break;

                case "ferry":
                    _titleLabel.Text = "青溪渡口 · 商船栈桥";
                    _descLabel.Text = state.HasDockCargo
                        ? "青篷大商船正待启航！快把手中驿站货箱装船领 14 铜钱；也可高价批售稻谷鲜鱼或妖兽材料。"
                        : $"商船往来青州，收稻谷（9钱）与鲜鱼（10钱）皆高于坊内集市；奇货行商另以 25 铜钱收购幽翠灵林妖兽材料（当前 {_latestBeastDropCount} 件）。";
                    AddActionButton("货箱装船 (+14铜钱)", "deliver-cargo", true, visible: state.HasDockCargo);
                    AddActionButton("批售稻谷 (+9铜钱)", "export-rice", state.Rice > 0);
                    AddActionButton("批售鲜鱼 (+10铜钱)", "export-fish", state.Fish > 0);
                    AddActionButton($"售妖兽材料 (+25铜钱 · 存{_latestBeastDropCount})", "trade-drop", _latestBeastDropCount > 0);
                    break;

                case "river_fishing":
                    _titleLabel.Text = "江湾钓栈 · 深水垂钓";
                    _descLabel.Text = !state.RiverLineInWater
                        ? "临水木栈深入青溪江湾，水深鱼肥，一竿可收鲜鱼 ×2，偶遇青溪灵鲤另赏 6 铜钱。"
                        : state.RiverBiteRemainingSec > 0
                            ? $"江面浮漂随波起伏，约 {state.RiverBiteRemainingSec} 秒后大鱼咬钩……"
                            : "浮漂猛然沉水！大鱼咬钩了，快提竿收线！";
                    AddActionButton("深水抛竿", "cast", !state.RiverLineInWater && state.Fish < 98);
                    AddActionButton("提竿收线 (+2鲜鱼)", "reel", state.RiverLineInWater && state.RiverBiteRemainingSec == 0 && state.Fish < 99);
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

        if (_isWorking && MortalWork.GetAction(state.Work).SiteId == ActiveSiteId)
        {
            _feedbackLabel.Text = state.Work switch
            {
                MortalWorkKind.PlantRice => $"正在逐株播种  {state.FarmWorkProgress}/{MortalWork.RiceClumpCount}",
                MortalWorkKind.HarvestRice => $"正在逐株收割  {state.FarmWorkProgress}/{MortalWork.RiceClumpCount}",
                MortalWorkKind.WaterRice => "正在提桶浇水……",
                MortalWorkKind.DrawWater => "正在摇辘轳打水……",
                MortalWorkKind.CastPond or MortalWorkKind.CastRiver => "正在抛竿……",
                MortalWorkKind.ReelPond or MortalWorkKind.ReelRiver => "正在提竿收线……",
                _ => "",
            };
        }
        else if (!string.IsNullOrEmpty(state.Message))
        {
            _feedbackLabel.Text = string.IsNullOrEmpty(resident.Id) ? state.Message : "";
        }

        var lines = new List<string> { $"凡居生计进度（{state.CompletedTasks.Count} / {MortalRules.Tasks.Count}，完成任意 2 项可照灵测根）：" };
        foreach (var task in MortalRules.Tasks)
        {
            var done = state.CompletedTasks.Contains(task.Id);
            lines.Add($"{(done ? "✔" : "○")} {task.Name} — {task.Description}");
        }
        _tasksLabel.Text = string.Join("\n", lines);
    }

    private void AddActionButton(string text, string actionId, bool enabled, bool visible = true)
    {
        if (!_actionButtons.TryGetValue(actionId, out var button))
        {
            button = new Button { CustomMinimumSize = new Vector2(0, 36) };
            button.AddThemeFontOverride("font", _font);
            button.AddThemeFontSizeOverride("font_size", 14);
            button.Pressed += () =>
            {
                _feedbackLabel.Text = "";
                _onAction(ActiveSiteId, actionId);
            };
            _actionsRow.AddChild(button);
            _actionButtons.Add(actionId, button);
        }
        button.Text = text;
        button.Disabled = !enabled || _isWorking;
        button.Visible = visible;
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
