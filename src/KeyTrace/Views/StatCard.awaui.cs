using AwAUI.Svg;
using AwAUI.UI;

namespace KeyTrace.Views;

public partial class StatCard
{
    public string Index { get; set; } = "";

    public string Label { get; set; } = "";

    public string Value { get; set; } = "";

    public string? Delta { get; set; }

    public bool? DeltaPositive { get; set; }

    public string? Subtext { get; set; }

    public SvgDocument? Icon { get; set; }

    public Node? Footer { get; set; }

    bool ShowDelta => !string.IsNullOrEmpty(Delta);

    string DeltaClass() => DeltaPositive switch
    {
        true => "kt-delta kt-delta-up",
        false => "kt-delta kt-delta-down",
        _ => "kt-delta kt-delta-flat",
    };
}
