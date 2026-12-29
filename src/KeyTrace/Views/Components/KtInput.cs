using AwAUI.UI;
using KeyTrace.Native;

namespace KeyTrace.Views.Components;

/// <summary>像素风单行输入框，包装 AwAUI 原生 Input 节点。</summary>
public sealed class KtInput : Component
{
    public string Value { get; set; } = "";

    public string Placeholder { get; set; } = "";

    public Action<string>? ValueChanged { get; set; }

    public Action<string>? OnSubmit { get; set; }

    protected override Node Build()
    {
        var input = new Input
        {
            Class = "kt-input",
            Value = Value,
            Placeholder = Placeholder,
            OnInput = e => ValueChanged?.Invoke(e.Value),
            OnSubmit = e => OnSubmit?.Invoke(e.Value),
        };
        return new Div { Class = "kt-input-wrap", Children = { input } };
    }

    protected override bool PropsEqual(Component other)
        => other is KtInput o
            && string.Equals(Value, o.Value, StringComparison.Ordinal)
            && string.Equals(Placeholder, o.Placeholder, StringComparison.Ordinal)
            && Equals(ValueChanged, o.ValueChanged)
            && Equals(OnSubmit, o.OnSubmit);

    protected override void AdoptProps(Component other)
    {
        var o = (KtInput)other;
        Value = o.Value;
        Placeholder = o.Placeholder;
        ValueChanged = o.ValueChanged;
        OnSubmit = o.OnSubmit;
    }
}

/// <summary>带放大镜与清除方块的像素搜索输入框。</summary>
public sealed class KtSearchInput : Component
{
    public string Value { get; set; } = "";

    public string Placeholder { get; set; } = "";

    public Action<string>? ValueChanged { get; set; }

    protected override Node Build()
    {
        var wrap = new Div { Class = "kt-input-wrap kt-search" };
        wrap.Children.Add(new Div { Class = "kt-input-icon", Children = { new Icon(AppIcons.Search) { Size = "16px" } } });
        wrap.Children.Add(new Input
        {
            Class = "kt-input",
            Value = Value,
            Placeholder = Placeholder,
            OnInput = e => ValueChanged?.Invoke(e.Value),
        });
        if (!string.IsNullOrEmpty(Value))
        {
            wrap.Children.Add(new Button
            {
                Class = "kt-input-clear",
                AriaLabel = "清除搜索",
                Children = [new Icon(AppIcons.X) { Size = "16px" }],
                OnClick = _ => ValueChanged?.Invoke(""),
            });
        }
        return wrap;
    }

    protected override bool PropsEqual(Component other)
        => other is KtSearchInput o
            && string.Equals(Value, o.Value, StringComparison.Ordinal)
            && string.Equals(Placeholder, o.Placeholder, StringComparison.Ordinal)
            && Equals(ValueChanged, o.ValueChanged);

    protected override void AdoptProps(Component other)
    {
        var o = (KtSearchInput)other;
        Value = o.Value;
        Placeholder = o.Placeholder;
        ValueChanged = o.ValueChanged;
    }
}
