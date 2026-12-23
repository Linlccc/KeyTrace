using System.Globalization;
using AwAUI.Svg;
using AwAUI.UI;
using KeyTrace.Models;
using KeyTrace.Native;
using KeyTrace.Services;
using KeyTrace.Views.Components;
using SharpHook.Data;
using UIText = AwAUI.UI.Text;

namespace KeyTrace.Views;

public sealed record InsightItem(SvgDocument Icon, string Label, string Value);

public sealed record RankedKey(int Rank, KeyCount Item);

public sealed record KpiDelta(bool? Positive, string Text);

public partial class DashboardPage
{
    const int TopKeyCount = 7;

    enum DailyMetric
    {
        Keys,
        Clicks,
        Wheel,
        Move,
    }

    static readonly string[] s_hourLabels = BuildHourLabels();

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    IReadOnlyList<RankedKey> TopKeys
    {
        get
        {
            if (Snapshot is not { Keys.Count: > 0 } snap) return [];
            IReadOnlyList<KeyCount> keys = snap.Keys;
            int count = Math.Min(keys.Count, TopKeyCount);
            RankedKey[] top = new RankedKey[count];
            for (int i = 0; i < count; i++) top[i] = new RankedKey(i + 1, keys[i]);
            return top;
        }
    }

    static string[] BuildHourLabels()
    {
        string[] labels = new string[24];
        for (int i = 0; i < labels.Length; i++) labels[i] = i.ToString("00", CultureInfo.InvariantCulture);
        return labels;
    }

    internal static string RankBadgeClass(int rank) => rank switch
    {
        1 => "kt-rank kt-rank-1",
        2 => "kt-rank kt-rank-2",
        3 => "kt-rank kt-rank-3",
        _ => "kt-rank kt-rank-n",
    };

    internal static string WidthStyle(long part, long total)
    {
        if (part <= 0 || total <= 0) return "width:0%";
        return "width:" + ((double)part / total * 100).ToString("0.###", CultureInfo.InvariantCulture) + "%";
    }

    internal static string FormatCompact(double value) => Fmt.Compact((long)Math.Round(value));

    static double[] HourlyValues(StatsSnapshot snap, bool clicks)
    {
        int n = snap.Hourly.Count;
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
            values[i] = clicks ? snap.Hourly[i].Clicks : snap.Hourly[i].Keys;
        return values;
    }

    static double[] DailyValues(StatsSnapshot snap, DailyMetric metric)
    {
        int n = snap.Daily.Count;
        double[] values = new double[n];
        for (int i = 0; i < n; i++)
        {
            DailyBucket day = snap.Daily[i];
            values[i] = metric switch
            {
                DailyMetric.Wheel => day.WheelSteps,
                DailyMetric.Move => day.MoveDistancePx,
                DailyMetric.Clicks => day.Clicks,
                _ => day.Keys,
            };
        }
        return values;
    }

    static Node FooterNote(string text)
    {
        var children = new NodeList();
        children.Add(new UIText(text) { Class = "kt-foot-note" });
        return new Div { Class = "flex h-[32px] items-center", Children = children };
    }

    static Node Spark(IReadOnlyList<double> values, KtSeriesColor color)
    {
        double max = 0;
        for (int i = 0; i < values.Count; i++)
            if (values[i] > max) max = values[i];
        if (max <= 0) return FooterNote("暂无趋势数据");
        return new KtSparkline { Values = values, Height = 32, Color = color };
    }

    static Node KeySparkNode(StatsSnapshot snap) => snap.SpanDays > 1
        ? Spark(DailyValues(snap, DailyMetric.Keys), KtSeriesColor.Coral)
        : Spark(HourlyValues(snap, false), KtSeriesColor.Coral);

    static Node ClickSparkNode(StatsSnapshot snap) => snap.SpanDays > 1
        ? Spark(DailyValues(snap, DailyMetric.Clicks), KtSeriesColor.Gold)
        : Spark(HourlyValues(snap, true), KtSeriesColor.Gold);

    static Node WheelLegend(string dotClass, string text)
    {
        var children = new NodeList();
        children.Add(new Div { Class = "kt-swatch kt-swatch-sm " + dotClass });
        children.Add(new UIText(text) { Class = "kt-legend-text" });
        return new Div { Class = "flex items-center gap-2", Children = children };
    }

    static Node WheelSplit(StatsSnapshot snap)
    {
        var bar = new NodeList();
        bar.Add(new Div { Class = "kt-bar-fill", Style = WidthStyle(snap.WheelUp, snap.WheelSteps) });
        bar.Add(new Div { Class = "kt-bar-fill-alt", Style = WidthStyle(snap.WheelDown, snap.WheelSteps) });
        var legend = new NodeList();
        legend.Add(WheelLegend("kt-fill-coral", "向上 " + Fmt.Pct(snap.WheelUp, snap.WheelSteps)));
        legend.Add(WheelLegend("kt-fill-sea", "向下 " + Fmt.Pct(snap.WheelDown, snap.WheelSteps)));
        var children = new NodeList();
        children.Add(new Div { Class = "kt-bar-track w-full", Children = bar });
        children.Add(new Div { Class = "flex items-center justify-between", Children = legend });
        return new Div { Class = "flex h-[32px] flex-col justify-center gap-1", Children = children };
    }

    static Node WheelFootNode(StatsSnapshot snap)
    {
        if (snap.WheelSteps <= 0) return FooterNote("暂无滚轮记录");
        if (snap.SpanDays > 1)
            return Spark(DailyValues(snap, DailyMetric.Wheel), KtSeriesColor.Sea);
        return WheelSplit(snap);
    }

    static Node MoveFields(StatsSnapshot snap)
    {
        double fields = Fmt.PxToMeters(snap.MoveDistancePx) / 105.0;
        string headline = fields < 0.1 ? "≈ 不到 0.1 个足球场" : "≈ " + Fmt.FootballFields(snap.MoveDistancePx) + " 个足球场";
        var children = new NodeList();
        var col = new NodeList();
        col.Add(new UIText(headline) { Class = "kt-text-strong" });
        col.Add(new UIText("按轨迹累计距离折算") { Class = "kt-text-muted" });
        children.Add(new Div { Class = "flex min-w-0 flex-col gap-1", Children = col });
        return new Div { Class = "flex h-[32px] items-center gap-2", Children = children };
    }

    static Node MoveFootNode(StatsSnapshot snap)
    {
        if (snap.MoveDistancePx <= 0) return FooterNote("暂无移动记录");
        if (snap.SpanDays > 1)
            return Spark(DailyValues(snap, DailyMetric.Move), KtSeriesColor.Sea);
        return MoveFields(snap);
    }

    static string KeysValue(StatsSnapshot snap) => Fmt.Num(snap.KeyPresses) + " 次";

    static string ClicksValue(StatsSnapshot snap) => Fmt.Num(snap.MouseClicks) + " 次";

    static string WheelValue(StatsSnapshot snap) => Fmt.Num(snap.WheelSteps) + " 格";

    static string MoveValue(StatsSnapshot snap) => Fmt.DistanceText(snap.MoveDistancePx);

    string KeysFoot(StatsSnapshot snap)
        => snap.ActiveMinutes > 0 ? $"每活跃分钟 {Fmt.PerMinute(snap.KeyPresses, snap.ActiveMinutes)} 次" : "暂无活跃时长数据";

    string ClicksFoot(StatsSnapshot snap)
    {
        if (snap.MouseClicks <= 0) return "暂无点击记录";
        long left = snap.ButtonClicks(MouseButton.Button1);
        long right = snap.ButtonClicks(MouseButton.Button2);
        return $"左键 {Fmt.Pct(left, snap.MouseClicks)} · 右键 {Fmt.Pct(right, snap.MouseClicks)}";
    }

    string WheelFoot(StatsSnapshot snap)
    {
        if (snap.WheelSteps <= 0) return "暂无滚轮记录";
        long net = snap.WheelUp - snap.WheelDown;
        if (net == 0) return "上下滚动格数持平";
        return net > 0 ? $"净向上滚动 +{Fmt.Num(net)} 格" : $"净向下滚动 {Fmt.Num(-net)} 格";
    }

    string MoveFoot(StatsSnapshot snap)
        => snap.MoveDistancePx > 0 ? "按轨迹累计，非直线位移" : "暂无移动记录";

    static KpiDelta? Delta(double current, double previous, StatsSnapshot snap)
    {
        if (snap.Previous is null) return null;
        string prefix = string.IsNullOrEmpty(snap.PreviousLabel) ? "较上一周期" : "较" + snap.PreviousLabel;
        if (previous <= 0)
            return current <= 0
                ? new KpiDelta(null, prefix + " 持平")
                : new KpiDelta(true, prefix + " 新增");
        double pct = (current - previous) / previous * 100;
        if (Math.Abs(pct) < 0.05) return new KpiDelta(null, prefix + " 持平");
        string sign = pct > 0 ? "+" : "-";
        string text = $"{prefix} {sign}{Math.Abs(pct).ToString("0.0", CultureInfo.InvariantCulture)}%";
        return new KpiDelta(pct > 0, text);
    }

    static KpiDelta? KeyDelta(StatsSnapshot snap) => snap.Previous is { } p ? Delta(snap.KeyPresses, p.KeyPresses, snap) : null;

    static KpiDelta? ClickDelta(StatsSnapshot snap) => snap.Previous is { } p ? Delta(snap.MouseClicks, p.MouseClicks, snap) : null;

    static KpiDelta? WheelDelta(StatsSnapshot snap) => snap.Previous is { } p ? Delta(snap.WheelSteps, p.WheelSteps, snap) : null;

    static KpiDelta? MoveDelta(StatsSnapshot snap) => snap.Previous is { } p ? Delta(snap.MoveDistancePx, p.MoveDistancePx, snap) : null;

    static string LastEventText(DateTime? last)
    {
        if (last is not { } time) return "—";
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        DateOnly day = DateOnly.FromDateTime(time);
        string clock = time.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        if (day == today) return "今天 " + clock;
        if (day == today.AddDays(-1)) return "昨天 " + clock;
        return time.Year == today.Year ? $"{time.Month}月{time.Day}日 {clock}" : $"{time.Year}年{time.Month}月{time.Day}日 {clock}";
    }

    IReadOnlyList<InsightItem> Insights(StatsSnapshot snap)
    {
        List<InsightItem> items =
        [
            new(AppIcons.Clock, $"活跃时长（空闲阈值 {snap.IdleGapMinutes} 分钟）", snap.ActiveMinutes > 0 ? Fmt.Duration(snap.ActiveMinutes) : "—"),
            new(AppIcons.Flame, "高峰时段",
                snap.PeakHour is { } peak ? $"{Fmt.HourRange(peak.Hour)} · {Fmt.Compact(peak.Total)} 次" : "—"),
            new(AppIcons.Keyboard, "最常用按键",
                snap.TopKey is { } top ? $"{KeyCatalog.GetKeyName(top.Key)} · {Fmt.Compact(top.Count)} 次（{Fmt.Pct(top.Count, snap.KeyPresses)}）" : "—"),
        ];

        if (snap.SpanDays > 1)
        {
            items.Add(new(AppIcons.Trophy, "最活跃日期",
                snap.PeakDay is { } day ? $"{Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · {Fmt.Compact(day.Total)} 次" : "—"));
        }
        else
        {
            items.Add(new(AppIcons.Activity, "按键频率",
                snap.ActiveMinutes > 0 ? $"每活跃分钟 {Fmt.PerMinute(snap.KeyPresses, snap.ActiveMinutes)} 次" : "—"));
        }
        items.Add(new(AppIcons.Calendar, "连续活跃",
            snap.StreakDays > 0 ? $"连续 {snap.StreakDays} 天（截至今天）" : "—"));
        items.Add(new(AppIcons.Zap, "最近一次输入", LastEventText(snap.LastEventLocal)));
        return items;
    }

    internal static IReadOnlyList<string> HourLabels => s_hourLabels;

    static IReadOnlyList<KtBarSeries> HourSeries(StatsSnapshot snap)
    {
        int n = snap.Hourly.Count;
        double[] keys = new double[n];
        double[] clicks = new double[n];
        for (int i = 0; i < n; i++)
        {
            keys[i] = snap.Hourly[i].Keys;
            clicks[i] = snap.Hourly[i].Clicks;
        }
        return
        [
            new KtBarSeries("按键", keys, KtSeriesColor.Coral),
            new KtBarSeries("点击", clicks, KtSeriesColor.Sea),
        ];
    }

    static string PeakHourText(StatsSnapshot snap) => snap.PeakHour is { } peak ? Fmt.HourRange(peak.Hour) : "—";

    string HourFoot(StatsSnapshot snap)
    {
        long total = snap.KeyPresses + snap.MouseClicks;
        return snap.ActiveMinutes > 0
            ? $"累计 {Fmt.Num(total)} 次操作 · 活跃 {Fmt.Duration(snap.ActiveMinutes)}"
            : $"累计 {Fmt.Num(total)} 次操作";
    }

    internal static IReadOnlyList<string> DayLabels(StatsSnapshot snap)
    {
        string[] labels = new string[snap.Daily.Count];
        // 长周期柱状图的类目标签槽位很窄，月份/日期写法会被截断成省略号，改用“日”标签
        bool compact = labels.Length > 14;
        for (int i = 0; i < labels.Length; i++)
        {
            DateOnly date = snap.Daily[i].Date;
            labels[i] = compact
                ? date.Day.ToString(CultureInfo.InvariantCulture) + "日"
                : Fmt.DateSlash(date);
        }
        return labels;
    }

    static IReadOnlyList<KtBarSeries> DaySeries(StatsSnapshot snap)
    {
        int n = snap.Daily.Count;
        double[] keys = new double[n];
        double[] clicks = new double[n];
        for (int i = 0; i < n; i++)
        {
            keys[i] = snap.Daily[i].Keys;
            clicks[i] = snap.Daily[i].Clicks;
        }
        return
        [
            new KtBarSeries("按键", keys, KtSeriesColor.Coral),
            new KtBarSeries("点击", clicks, KtSeriesColor.Sea),
        ];
    }

    static string PeakDayText(StatsSnapshot snap)
        => snap.PeakDay is { } day
            ? $"峰值 {Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · {Fmt.Compact(day.Total)} 次"
            : "峰值 —";

    static long AvgPerDay(StatsSnapshot snap)
        => snap.SpanDays <= 0 ? 0 : (long)Math.Round((double)(snap.KeyPresses + snap.MouseClicks) / snap.SpanDays);

    static string AvgPerDayText(StatsSnapshot snap) => snap.SpanDays > 0 ? $"日均 {Fmt.Num(AvgPerDay(snap))} 次" : "日均 —";

    static IReadOnlyList<KtDonutDatum> MouseDonut(StatsSnapshot snap)
    {
        List<KtDonutDatum> data = [];
        long left = snap.ButtonClicks(MouseButton.Button1);
        long right = snap.ButtonClicks(MouseButton.Button2);
        long middle = snap.ButtonClicks(MouseButton.Button3);
        long side = snap.ButtonClicks(MouseButton.Button4) + snap.ButtonClicks(MouseButton.Button5);
        if (left > 0) data.Add(new("左键", left, KtSeriesColor.Coral));
        if (right > 0) data.Add(new("右键", right, KtSeriesColor.Sea));
        if (middle > 0) data.Add(new("中键", middle, KtSeriesColor.Gold));
        if (side > 0) data.Add(new("侧键", side, KtSeriesColor.Leaf));
        return data;
    }

    static string ClicksHintText(StatsSnapshot snap) => $"共 {Fmt.Num(snap.MouseClicks)} 次点击";

    static bool HasAnyData(StatsSnapshot snap)
        => snap.KeyPresses + snap.MouseClicks + snap.WheelEvents > 0;
}
