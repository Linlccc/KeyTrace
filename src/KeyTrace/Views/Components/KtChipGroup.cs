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
            var chip = new Div { Class = active ? "kt-chip is-active" : "kt-chip", TabIndex = 0 };
            chip.Children.Add(new Text(option.Label));
            chip.OnClick = _ => ValueChanged?.Invoke(value);
            row.Children.Add(chip);
        }
        return row;
    }
}
