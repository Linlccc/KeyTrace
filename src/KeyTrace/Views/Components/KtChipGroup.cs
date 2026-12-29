using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素标签选项组：选中项以金色底 + 内凹 bevel 呈现。</summary>
public sealed class KtChipGroup : Component
{
    public IReadOnlyList<KtChipOption> Options { get; set; } = [];

    public string Value { get; set; } = "";

    public Action<string>? ValueChanged { get; set; }

    protected override Node Build()
    {
        var row = new Div { Class = "kt-chips" };
        foreach (KtChipOption option in Options)
        {
            bool active = string.Equals(option.Value, Value, StringComparison.Ordinal);
            string value = option.Value;
            var chip = new Button
            {
                Key = value,
                Class = active ? "kt-chip is-active" : "kt-chip",
                Role = Role.Radio,
                Children = [new Text(option.Label)],
                OnClick = _ => ValueChanged?.Invoke(value),
            };
            chip.Attributes["aria-checked"] = active ? "true" : "false";
            row.Children.Add(chip);
        }
        return row;
    }

    protected override bool PropsEqual(Component other)
        => other is KtChipGroup o
            && string.Equals(Value, o.Value, StringComparison.Ordinal)
            && KtProps.SameSequence(Options, o.Options)
            && Equals(ValueChanged, o.ValueChanged);

    protected override void AdoptProps(Component other)
    {
        var o = (KtChipGroup)other;
        Options = o.Options;
        Value = o.Value;
        ValueChanged = o.ValueChanged;
    }
}
