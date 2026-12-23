using System;
using System.Globalization;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;

namespace KeyTrace.Views.Components;

/// <summary>像素环图：DrawingSurface 逐 8px 方块绘制环形分段，中心数值与图例为普通节点。</summary>
public sealed class KtDonutChart : Component
{
    const int Cell = 8;

    public IReadOnlyList<KtDonutDatum> Data { get; set; } = [];

    public int Size { get; set; } = 160;

    public int Thickness { get; set; } = 24;

    public string CenterLabel { get; set; } = "";

    public string Unit { get; set; } = "";

    public string TotalLabel { get; set; } = "";

    public Func<double, string>? ValueFormatter { get; set; }

    protected override Node Build()
    {
        int size = Math.Max(80, Size / Cell * Cell);
        int grid = size / Cell;
        double outer = grid / 2.0;
        double inner = Math.Max(2.0, outer - Math.Max(1, Thickness / Cell));
        double total = 0;
        foreach (KtDonutDatum datum in Data)
            if (datum.Value > 0) total += datum.Value;

        var root = new Div { Class = "kt-donut" };
        var wrap = new Div { Class = "kt-donut-wrap", Style = $"width: {size}px; height: {size}px;" };

        if (total > 0)
        {
            var surface = new DrawingSurface(ctx =>
            {
                var box = ctx.ContentBox;
                var dc = ctx.DrawingContext;
                for (int gy = 0; gy < grid; gy++)
                {
                    for (int gx = 0; gx < grid; gx++)
                    {
                        double dx = gx + 0.5 - grid / 2.0;
                        double dy = gy + 0.5 - grid / 2.0;
                        double dist = Math.Sqrt(dx * dx + dy * dy);
                        if (dist < inner || dist >= outer - 0.25) continue;
                        double angle = Math.Atan2(dx, -dy);
                        if (angle < 0) angle += Math.PI * 2;
                        double pos = angle / (Math.PI * 2) * total;
                        double acc = 0;
                        foreach (KtDonutDatum datum in Data)
                        {
                            if (datum.Value <= 0) continue;
                            if (pos >= acc && pos < acc + datum.Value)
                            {
                                dc.FillRect(new Rect(box.X + gx * Cell, box.Y + gy * Cell, Cell, Cell), ChartPalette.For(datum.Color));
                                break;
                            }
                            acc += datum.Value;
                        }
                    }
                }
            }) { Style = $"width: {size}px; height: {size}px;" };
            wrap.Children.Add(surface);
        }
        else
        {
            wrap.Children.Add(new Text("暂无数据") { Class = "kt-chart-empty" });
        }

        var center = new Div { Class = "kt-donut-center" };
        var valueRow = new Div { Class = "kt-donut-value-row" };
        valueRow.Children.Add(new Text(Format(total)) { Class = "kt-donut-value" });
        if (!string.IsNullOrEmpty(Unit)) valueRow.Children.Add(new Text(Unit) { Class = "kt-donut-unit" });
        center.Children.Add(valueRow);
        string caption = !string.IsNullOrEmpty(TotalLabel) ? TotalLabel : CenterLabel;
        if (!string.IsNullOrEmpty(caption)) center.Children.Add(new Text(caption) { Class = "kt-donut-caption" });
        wrap.Children.Add(center);
        root.Children.Add(wrap);

        var legend = new Div { Class = "kt-donut-legend" };
        foreach (KtDonutDatum datum in Data)
        {
            var row = new Div { Class = "kt-donut-row" };
            row.Children.Add(new Div { Class = "kt-swatch kt-swatch-sm " + KtStyles.Fill(datum.Color) });
            row.Children.Add(new Text(datum.Label) { Class = "kt-donut-row-label" });
            row.Children.Add(new Div { Class = "kt-legend-spacer" });
            row.Children.Add(new Text(Format(datum.Value)) { Class = "kt-donut-row-value" });
            row.Children.Add(new Text(Percent(datum.Value, total)) { Class = "kt-donut-row-pct" });
            legend.Children.Add(row);
        }
        root.Children.Add(legend);
        return root;
    }

    string Format(double value) => ValueFormatter is { } fn ? fn(value) : value.ToString("N0", CultureInfo.InvariantCulture);

    static string Percent(double value, double total)
    {
        if (total <= 0) return "0%";
        double pct = value / total * 100;
        return pct.ToString(pct >= 10 ? "0" : "0.0", CultureInfo.InvariantCulture) + "%";
    }

    protected override bool PropsEqual(Component other)
        => other is KtDonutChart o
            && KtProps.SameSequence(Data, o.Data)
            && Size == o.Size
            && Thickness == o.Thickness
            && string.Equals(CenterLabel, o.CenterLabel, StringComparison.Ordinal)
            && string.Equals(Unit, o.Unit, StringComparison.Ordinal)
            && string.Equals(TotalLabel, o.TotalLabel, StringComparison.Ordinal)
            && Equals(ValueFormatter, o.ValueFormatter);

    protected override void AdoptProps(Component other)
    {
        var o = (KtDonutChart)other;
        Data = o.Data;
        Size = o.Size;
        Thickness = o.Thickness;
        CenterLabel = o.CenterLabel;
        Unit = o.Unit;
        TotalLabel = o.TotalLabel;
        ValueFormatter = o.ValueFormatter;
    }
}
