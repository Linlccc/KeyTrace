using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Native;

namespace KeyTrace.Views.Components;

/// <summary>像素提示条：亮色底 + 2px 墨框 + 硬投影，可选关闭方块。</summary>
public sealed class KtAlert : Component
{
    public KtTone Tone { get; set; } = KtTone.Info;

    public string Title { get; set; } = "";

    public string? Description { get; set; }

    public string? ActionLabel { get; set; }

    public Action? OnAction { get; set; }

    public bool Dismissible { get; set; }

    public Action? OnDismiss { get; set; }

    protected override Node Build()
    {
        var box = new Div { Class = "kt-alert " + ToneClass(Tone) };
        SvgDocument icon = Tone switch
        {
            KtTone.Success => AppIcons.CircleCheck,
            KtTone.Warning or KtTone.Danger => AppIcons.Alert,
            _ => AppIcons.Info,
        };
        box.Children.Add(new Div { Class = "kt-alert-icon", Children = { new Icon(icon) { Size = "16px" } } });
        var body = new Div { Class = "kt-alert-body" };
        if (!string.IsNullOrEmpty(Title)) body.Children.Add(new Text(Title) { Class = "kt-alert-title" });
        if (!string.IsNullOrEmpty(Description)) body.Children.Add(new Text(Description) { Class = "kt-alert-desc" });
        box.Children.Add(body);
        if (ActionLabel is not null)
        {
            box.Children.Add(new Button
            {
                Class = "kt-btn kt-btn-secondary kt-btn-sm shrink-0",
                Children = [new Text(ActionLabel)],
                OnClick = _ => OnAction?.Invoke(),
            });
        }
        if (Dismissible)
        {
            box.Children.Add(new Button
            {
                Class = "kt-alert-close",
                AriaLabel = "关闭提示",
                Children = [new Icon(AppIcons.X) { Size = "16px" }],
                OnClick = _ => OnDismiss?.Invoke(),
            });
        }
        return box;
    }

    static string ToneClass(KtTone tone) => tone switch
    {
        KtTone.Success => "kt-alert-success",
        KtTone.Warning => "kt-alert-warning",
        KtTone.Danger => "kt-alert-danger",
        _ => "kt-alert-info",
    };

    protected override bool PropsEqual(Component other)
        => other is KtAlert o
            && Tone == o.Tone
            && string.Equals(Title, o.Title, StringComparison.Ordinal)
            && string.Equals(Description, o.Description, StringComparison.Ordinal)
            && string.Equals(ActionLabel, o.ActionLabel, StringComparison.Ordinal)
            && OnAction == o.OnAction
            && Dismissible == o.Dismissible
            && Equals(OnDismiss, o.OnDismiss);

    protected override void AdoptProps(Component other)
    {
        var o = (KtAlert)other;
        Tone = o.Tone;
        Title = o.Title;
        Description = o.Description;
        ActionLabel = o.ActionLabel;
        OnAction = o.OnAction;
        Dismissible = o.Dismissible;
        OnDismiss = o.OnDismiss;
    }
}

/// <summary>像素空态面板：32×32 图标砖 + 标题 / 说明 / 动作按钮。</summary>
public sealed class KtEmptyState : Component
{
    public SvgDocument? Icon { get; set; }

    public string Title { get; set; } = "";

    public string Description { get; set; } = "";

    public string? ActionLabel { get; set; }

    public Action? OnAction { get; set; }

    public bool Framed { get; set; } = true;

    protected override Node Build()
    {
        var box = new Div { Class = Framed ? "kt-empty kt-panel" : "kt-empty" };
        var tile = new Div { Class = "kt-tile kt-empty-tile" };
        tile.Children.Add(new Icon(Icon ?? AppIcons.Info) { Size = "32px" });
        box.Children.Add(tile);
        box.Children.Add(new Text(Title) { Class = "kt-empty-title" });
        if (!string.IsNullOrEmpty(Description)) box.Children.Add(new Text(Description) { Class = "kt-empty-desc" });
        if (!string.IsNullOrEmpty(ActionLabel))
        {
            box.Children.Add(new Button
            {
                Class = "kt-btn kt-btn-primary",
                Children = [new Text(ActionLabel)],
                OnClick = _ => OnAction?.Invoke(),
            });
        }
        return box;
    }

    protected override bool PropsEqual(Component other)
        => other is KtEmptyState o
            && ReferenceEquals(Icon, o.Icon)
            && string.Equals(Title, o.Title, StringComparison.Ordinal)
            && string.Equals(Description, o.Description, StringComparison.Ordinal)
            && string.Equals(ActionLabel, o.ActionLabel, StringComparison.Ordinal)
            && Equals(OnAction, o.OnAction)
            && Framed == o.Framed;

    protected override void AdoptProps(Component other)
    {
        var o = (KtEmptyState)other;
        Icon = o.Icon;
        Title = o.Title;
        Description = o.Description;
        ActionLabel = o.ActionLabel;
        OnAction = o.OnAction;
        Framed = o.Framed;
    }
}
