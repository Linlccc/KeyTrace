using System.Globalization;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素堆叠柱状图：整数 4px 步进的纯色柱段 + 2px 间隙，悬停显示该列读数，设置 OnSelect 后可点击。</summary>
public sealed class KtBarChart : Component
{
    const int StepPx = 4;

    public IReadOnlyList<string> Labels { get; set; } = [];

    public IReadOnlyList<KtBarSeries> Series { get; set; } = [];

    public int Height { get; set; } = 190;

    public bool ShowLegend { get; set; } = true;

    public Func<double, string>? FormatValue { get; set; }

    /// <summary>点击某一列（参数为列序号）。</summary>
    public Action<int>? OnSelect { get; set; }

    readonly State<int> _hover = new(-1);

    protected override Node Build()
    {
        int plotHeight = Math.Max(32, Height / StepPx * StepPx);
        int maxSteps = Math.Max(1, plotHeight / StepPx);
        int count = Labels.Count;
        double[] totals = new double[count];
        double maxTotal = 0;
        foreach (KtBarSeries series in Series)
        {
            int n = Math.Min(count, series.Values.Count);
            for (int i = 0; i < n; i++)
            {
                double v = series.Values[i] > 0 ? series.Values[i] : 0;
                totals[i] += v;
                if (totals[i] > maxTotal) maxTotal = totals[i];
            }
        }

        int hover = _hover.Value < count ? _hover.Value : -1;
        var root = new Div { Class = "kt-chart" };
        if (ShowLegend)
        {
            var legend = new Div { Class = "kt-chart-legend" };
            foreach (KtBarSeries series in Series)
            {
                var item = new Div { Class = "kt-legend-item" };
                item.Children.Add(new Div { Class = KtStyles.Swatch(series.Color) });
                item.Children.Add(new Text(series.Name) { Class = "kt-legend-name" });
                legend.Children.Add(item);
            }
            legend.Children.Add(new Div { Class = "kt-legend-spacer" });
            legend.Children.Add(new Text(hover >= 0 ? Tooltip(hover) : maxTotal > 0 ? "峰值 " + Format(maxTotal) : "暂无数据") { Class = hover >= 0 ? "kt-legend-max is-reading" : "kt-legend-max" });
            root.Children.Add(legend);
        }

        var plot = new Div { Class = "kt-chart-plot", Style = $"height: {plotHeight}px;" };
        foreach (int pct in new[] { 25, 50, 75 })
            plot.Children.Add(new Div { Class = "kt-chart-grid", Style = $"top: {pct}%;" });

        if (maxTotal <= 0 || count == 0)
        {
            plot.Children.Add(new Text("所选范围内暂无数据") { Class = "kt-chart-empty" });
            root.Children.Add(plot);
            return root;
        }

        for (int i = 0; i < count; i++)
        {
            int index = i;
            ElementNode col = OnSelect is null
                ? new Div { Class = "kt-col" }
                : new Button { Class = "kt-col is-link", OnClick = _ => OnSelect?.Invoke(index) };
            col.OnPointerEnter = _ => _hover.Value = index;
            col.OnPointerLeave = _ => { if (_hover.Peek() == index) _hover.Value = -1; };
            col.Attributes["title"] = Tooltip(i);
            if (totals[i] > 0)
            {
                int totalSteps = Math.Max(1, (int)Math.Round(totals[i] / maxTotal * maxSteps));
                double[] values = new double[Series.Count];
                for (int s = 0; s < Series.Count; s++)
                    values[s] = i < Series[s].Values.Count && Series[s].Values[i] > 0 ? Series[s].Values[i] : 0;
                int[] steps = Allocate(values, totalSteps);
                for (int s = Series.Count - 1; s >= 0; s--)
                {
                    if (steps[s] <= 0) continue;
                    col.Children.Add(new Div
                    {
                        Class = "kt-bar-seg " + KtStyles.Fill(Series[s].Color),
                        Style = $"height: {steps[s] * StepPx}px;",
                    });
                }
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

    string Tooltip(int index)
    {
        string text = index < Labels.Count ? Labels[index] : "";
        foreach (KtBarSeries series in Series)
        {
            double v = index < series.Values.Count ? series.Values[index] : 0;
            text += " · " + series.Name + " " + Format(v);
        }
        return text;
    }

    string Format(double value) => FormatValue is { } fn ? fn(value) : value.ToString("N0", CultureInfo.InvariantCulture);

    static int[] Allocate(IReadOnlyList<double> values, int totalSteps)
    {
        int n = values.Count;
        int[] steps = new int[n];
        double[] frac = new double[n];
        double sum = 0;
        int nonZero = 0;
        foreach (double v in values)
        {
            if (v > 0) { sum += v; nonZero++; }
        }
        if (nonZero == 0) return steps;
        totalSteps = Math.Max(totalSteps, nonZero);
        int used = 0;
        for (int i = 0; i < n; i++)
        {
            if (values[i] <= 0) continue;
            double exact = values[i] / sum * totalSteps;
            int s = Math.Max(1, (int)Math.Floor(exact));
            steps[i] = s;
            frac[i] = exact - s;
            used += s;
        }
        while (used < totalSteps)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
                if (steps[i] > 0 && (best < 0 || frac[i] > frac[best])) best = i;
            if (best < 0) break;
            steps[best]++;
            frac[best] = -1;
            used++;
        }
        while (used > totalSteps)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
                if (steps[i] > 1 && (best < 0 || steps[i] > steps[best])) best = i;
            if (best < 0) break;
            steps[best]--;
            used--;
        }
        return steps;
    }

    protected override bool PropsEqual(Component other)
        => other is KtBarChart o
            && KtProps.SameSequence(Labels, o.Labels)
            && KtProps.SameBarSeries(Series, o.Series)
            && Height == o.Height
            && ShowLegend == o.ShowLegend
            && Equals(FormatValue, o.FormatValue)
            && Equals(OnSelect, o.OnSelect);

    protected override void AdoptProps(Component other)
    {
        var o = (KtBarChart)other;
        Labels = o.Labels;
        Series = o.Series;
        Height = o.Height;
        ShowLegend = o.ShowLegend;
        FormatValue = o.FormatValue;
        OnSelect = o.OnSelect;
    }
}
