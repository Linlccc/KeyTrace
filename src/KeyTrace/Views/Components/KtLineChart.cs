using System.Globalization;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素阶梯趋势图：以 4px 步进的色块列连成阶梯折线（无平滑曲线）。</summary>
public sealed class KtLineChart : Component
{
    const int StepPx = 4;

    public IReadOnlyList<string> Labels { get; set; } = [];

    public IReadOnlyList<KtLineSeries> Series { get; set; } = [];

    public int Height { get; set; } = 190;

    public bool ShowFrame { get; set; }

    public bool ShowLegend { get; set; }

    public bool ShowArea { get; set; } = true;

    public bool ShowDots { get; set; } = true;

    public Func<double, string>? TickFormatter { get; set; }

    public Func<double, string>? FormatValue { get; set; }

    protected override Node Build()
    {
        int plotHeight = Math.Max(32, Height / StepPx * StepPx);
        int maxSteps = Math.Max(1, plotHeight / StepPx);
        int count = Labels.Count;
        KtSeriesColor color = Series.Count > 0 ? Series[0].Color : KtSeriesColor.Sea;
        double[] values = new double[count];
        double max = 0;
        for (int s = 0; s < Series.Count; s++)
        {
            int n = Math.Min(count, Series[s].Values.Count);
            for (int i = 0; i < n; i++)
            {
                double v = Series[s].Values[i] > 0 ? Series[s].Values[i] : 0;
                if (s == 0) values[i] = v;
                if (v > max) max = v;
            }
        }

        var root = new Div { Class = "kt-chart" };
        if (ShowLegend && Series.Count > 0)
        {
            var legend = new Div { Class = "kt-chart-legend" };
            var item = new Div { Class = "kt-legend-item" };
            item.Children.Add(new Div { Class = KtStyles.Swatch(color) });
            item.Children.Add(new Text(Series[0].Name) { Class = "kt-legend-name" });
            legend.Children.Add(item);
            legend.Children.Add(new Div { Class = "kt-legend-spacer" });
            legend.Children.Add(new Text(max > 0 ? "峰值 " + Format(max) : "暂无数据") { Class = "kt-legend-max" });
            root.Children.Add(legend);
        }

        var plot = new Div { Class = "kt-line-plot", Style = $"height: {plotHeight}px;" };
        if (max <= 0 || count == 0)
        {
            plot.Children.Add(new Text("所选范围内暂无数据") { Class = "kt-chart-empty" });
            root.Children.Add(plot);
            return root;
        }

        for (int i = 0; i < count; i++)
        {
            var col = new Div { Class = "kt-line-col" };
            col.Attributes["title"] = (i < Labels.Count ? Labels[i] : "") + " · " + Format(values[i]);
            int steps = values[i] > 0 ? Math.Max(1, (int)Math.Round(values[i] / max * maxSteps)) : 0;
            if (steps > 0)
            {
                col.Children.Add(new Div
                {
                    Class = "kt-line-step " + KtStyles.Fill(color),
                    Style = $"height: {steps * StepPx}px;",
                });
            }
            plot.Children.Add(col);
        }
        root.Children.Add(plot);

        var xrow = new Div { Class = "kt-chart-x" };
        int stride = count <= 8 ? 1 : (int)Math.Ceiling(count / 8.0);
        for (int i = 0; i < count; i++)
            xrow.Children.Add(new Text(i % stride == 0 ? Labels[i] : "") { Class = "kt-chart-xtick" });
        root.Children.Add(xrow);
        return root;
    }

    string Format(double value)
    {
        if (FormatValue is { } fn) return fn(value);
        if (TickFormatter is { } tick) return tick(value);
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    protected override bool PropsEqual(Component other)
        => other is KtLineChart o
            && KtProps.SameSequence(Labels, o.Labels)
            && KtProps.SameLineSeries(Series, o.Series)
            && Height == o.Height
            && ShowFrame == o.ShowFrame
            && ShowLegend == o.ShowLegend
            && ShowArea == o.ShowArea
            && ShowDots == o.ShowDots
            && Equals(TickFormatter, o.TickFormatter)
            && Equals(FormatValue, o.FormatValue);

    protected override void AdoptProps(Component other)
    {
        var o = (KtLineChart)other;
        Labels = o.Labels;
        Series = o.Series;
        Height = o.Height;
        ShowFrame = o.ShowFrame;
        ShowLegend = o.ShowLegend;
        ShowArea = o.ShowArea;
        ShowDots = o.ShowDots;
        TickFormatter = o.TickFormatter;
        FormatValue = o.FormatValue;
    }
}
