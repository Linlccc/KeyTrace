using AwAUI.Svg;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>指标卡；设置 <see cref="OnClick"/> 后整张卡片可点击，并在右上角显示箭头。</summary>
public sealed class StatCard : Component
{
    public string Label { get; set; } = "";

    public string Value { get; set; } = "";

    public string? Delta { get; set; }

    public bool? DeltaPositive { get; set; }

    public string? Subtext { get; set; }

    public SvgDocument? Icon { get; set; }

    public Node? Footer { get; set; }

    public string? Tip { get; set; }

    public Action? OnClick { get; set; }

    protected override Node Build()
    {
        NodeList children =
        [
            new Div
            {
                Class = "flex items-center gap-2",
                Children =
                [
                    Icon is null ? null : new Div { Class = "kt-tile", Children = [new Icon(Icon) { Size = "16px" }] },
                    new Text(Label) { Class = "kt-stat-label truncate" },
                    OnClick is null ? null : new Div { Class = "kt-stat-go", Children = [new Icon(Native.AppIcons.ChevronRight) { Size = "16px" }] },
                ],
            },
            new Text(Value) { Class = "kt-stat-value truncate" },
            string.IsNullOrEmpty(Delta) ? null : new Div { Class = "flex", Children = [new Div { Class = DeltaClass, Children = [new Text(Delta)] }] },
            string.IsNullOrEmpty(Subtext) ? null : new Text(Subtext) { Class = "kt-stat-sub" },
            Footer is null ? null : new Div { Class = "kt-stat-foot", Children = [Footer] },
        ];
        if (OnClick is null) return new Div { Class = "kt-stat", Children = children };
        Button button = new() { Class = "kt-stat is-link", Children = children, OnClick = _ => OnClick?.Invoke() };
        if (Tip is not null) button.Attributes["title"] = Tip;
        return button;
    }

    string DeltaClass => DeltaPositive switch
    {
        true => "kt-delta kt-delta-up",
        false => "kt-delta kt-delta-down",
        _ => "kt-delta kt-delta-flat",
    };

    // 页脚是每次重新生成的节点，无法比较，始终按已变化处理
    protected override bool PropsEqual(Component other) => false;

    protected override void AdoptProps(Component other)
    {
        var o = (StatCard)other;
        Label = o.Label;
        Value = o.Value;
        Delta = o.Delta;
        DeltaPositive = o.DeltaPositive;
        Subtext = o.Subtext;
        Icon = o.Icon;
        Footer = o.Footer;
        Tip = o.Tip;
        OnClick = o.OnClick;
    }
}
