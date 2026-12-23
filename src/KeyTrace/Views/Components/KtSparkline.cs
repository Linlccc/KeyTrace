using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素迷你柱图：整数 4px 高的纯色方块柱，供指标卡页脚使用。</summary>
public sealed class KtSparkline : Component
{
    const int StepPx = 4;

    public IReadOnlyList<double> Values { get; set; } = [];

    public KtSeriesColor Color { get; set; } = KtSeriesColor.Coral;

    public int Height { get; set; } = 24;

    protected override Node Build()
    {
        int h = Math.Max(StepPx, Height / StepPx * StepPx);
        int maxSteps = h / StepPx;
        double max = 0;
        foreach (double v in Values)
            if (v > max) max = v;
        var row = new Div { Class = "kt-spark", Style = $"height: {h}px;" };
        foreach (double v in Values)
        {
            int steps = max > 0 && v > 0 ? Math.Max(1, (int)Math.Round(v / max * maxSteps)) : 0;
            row.Children.Add(new Div
            {
                Class = steps > 0 ? "kt-spark-bar " + KtStyles.Fill(Color) : "kt-spark-bar kt-spark-zero",
                Style = $"height: {Math.Max(StepPx, steps * StepPx)}px;",
            });
        }
        return row;
    }

    protected override bool PropsEqual(Component other)
        => other is KtSparkline o
            && KtProps.SameNumbers(Values, o.Values)
            && Color == o.Color
            && Height == o.Height;

    protected override void AdoptProps(Component other)
    {
        var o = (KtSparkline)other;
        Values = o.Values;
        Color = o.Color;
        Height = o.Height;
    }
}
