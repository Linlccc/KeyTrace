using System.Globalization;
using AwAUI.Svg;
using KeyTraceNext.Native;
using KeyTraceNext.Services;

namespace KeyTraceNext;

public sealed record MouseButtonBar(string Name, long Count, string DotClass, string FillClass);

public partial class MousePage
{
    const int PlotHeight = 138;

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    static IReadOnlyList<MouseButtonBar> ButtonBars(StatsSnapshot snap) =>
    [
        new("左键", snap.ButtonClicks(MouseButton.Button1), "dot-indigo", ""),
        new("右键", snap.ButtonClicks(MouseButton.Button2), "dot-sky", "fill-sky"),
        new("中键", snap.ButtonClicks(MouseButton.Button3), "dot-amber", "fill-amber"),
        new("侧键 1", snap.ButtonClicks(MouseButton.Button4), "dot-emerald", "fill-emerald"),
        new("侧键 2", snap.ButtonClicks(MouseButton.Button5), "dot-rose", "fill-rose"),
    ];

    static IReadOnlyList<MouseButtonBar> Segments(StatsSnapshot snap)
    {
        List<MouseButtonBar> segments = [];
        foreach (MouseButtonBar bar in ButtonBars(snap))
            if (bar.Count > 0) segments.Add(bar);
        return segments;
    }

    static string BarFillClass(MouseButtonBar bar)
        => bar.FillClass.Length == 0 ? "rank-bar-fill" : "rank-bar-fill " + bar.FillClass;

    static string ClicksFoot(StatsSnapshot snap)
    {
        if (snap.MouseClicks <= 0) return "暂无点击记录";
        return snap.ActiveMinutes > 0
            ? $"每活跃分钟 {Fmt.PerMinute(snap.MouseClicks, snap.ActiveMinutes)} 次点击"
            : "暂无活跃时长数据";
    }

    static string WheelFoot(StatsSnapshot snap)
    {
        if (snap.WheelSteps <= 0) return "暂无滚轮记录";
        return $"向上 {Fmt.Pct(snap.WheelUp, snap.WheelSteps)} · 向下 {Fmt.Pct(snap.WheelDown, snap.WheelSteps)}";
    }

    static string MoveFoot(StatsSnapshot snap)
    {
        if (snap.MoveDistancePx <= 0) return "暂无移动记录";
        double fields = Fmt.PxToMeters(snap.MoveDistancePx) / 105.0;
        return fields < 0.1 ? "≈ 不到 0.1 个足球场" : $"≈ {Fmt.FootballFields(snap.MoveDistancePx)} 个足球场长度";
    }

    static string LeftShareValue(StatsSnapshot snap)
    {
        if (snap.MouseClicks <= 0) return "0";
        double pct = (double)snap.ButtonClicks(MouseButton.Button1) / snap.MouseClicks * 100;
        return pct.ToString("0.#", CultureInfo.InvariantCulture);
    }

    static string LeftShareFoot(StatsSnapshot snap)
    {
        if (snap.MouseClicks <= 0) return "暂无点击记录";
        return $"左键 {Fmt.Compact(snap.ButtonClicks(MouseButton.Button1))} 次 · 右键 {Fmt.Compact(snap.ButtonClicks(MouseButton.Button2))} 次";
    }

    static string WheelSummary(StatsSnapshot snap)
    {
        long net = snap.WheelUp - snap.WheelDown;
        if (net == 0) return snap.WheelSteps == 0 ? "暂无滚轮滚动记录" : "上下滚动格数持平";
        return net > 0
            ? $"净向上滚动 {Fmt.Signed(net)} 格 · 向上更频繁"
            : $"净向下滚动 {Fmt.Num(-net)} 格 · 向下更频繁";
    }

    static long MaxHourlyClicks(StatsSnapshot snap)
    {
        long max = 0;
        for (int i = 0; i < snap.Hourly.Count; i++)
            if (snap.Hourly[i].Clicks > max) max = snap.Hourly[i].Clicks;
        return max;
    }

    static HourlyBucket? PeakClickHour(StatsSnapshot snap)
    {
        HourlyBucket? best = null;
        foreach (HourlyBucket hour in snap.Hourly)
            if (hour.Clicks > 0 && (best is null || hour.Clicks > best.Clicks)) best = hour;
        return best;
    }

    static string ClickHourTip(HourlyBucket hour) => $"{hour.Hour:00}:00 · 点击 {Fmt.Num(hour.Clicks)} 次";

    static string ClickHourClass(HourlyBucket hour, StatsSnapshot snap)
        => PeakClickHour(snap) is { } peak && peak.Hour == hour.Hour ? "hour-tick is-peak" : "hour-tick";

    static string PeakClickRange(StatsSnapshot snap)
        => PeakClickHour(snap) is { } peak ? $"{Fmt.HourRange(peak.Hour)} · {Fmt.Compact(peak.Clicks)} 次" : "—";

    static long AvgClicksPerDay(StatsSnapshot snap)
        => snap.SpanDays <= 0 ? 0 : (long)Math.Round((double)snap.MouseClicks / snap.SpanDays);

    static string ClickHourFoot(StatsSnapshot snap)
        => $"全天累计 {Fmt.Num(snap.MouseClicks)} 次点击 · 日均 {Fmt.Num(AvgClicksPerDay(snap))} 次";

    static string HorizontalWheelText(StatsSnapshot snap)
        => snap.WheelHorizontalSteps > 0
            ? $"横向滚轮：{Fmt.Num(snap.WheelHorizontalSteps)} 格 · {Fmt.Num(snap.WheelHorizontalEvents)} 次事件"
            : "横向滚轮：未检测到左右轻推操作";

    static string MoveHeightStyle(double value, double max, int plotHeight)
    {
        if (value <= 0 || max <= 0) return "height:0px";
        int px = (int)Math.Round(value / max * plotHeight);
        int min = value >= max ? 5 : 3;
        if (px < min) px = min;
        return "height:" + px.ToString(CultureInfo.InvariantCulture) + "px";
    }

    static string TrendTick(DailyBucket day, StatsSnapshot snap)
    {
        int days = snap.Daily.Count;
        int index = day.Date.DayNumber - snap.Daily[0].Date.DayNumber;
        int step = Math.Max(1, (int)Math.Ceiling(days / 6.0));
        bool show = index % step == 0 || (index == days - 1 && (index % step) >= step / 2);
        return show ? Fmt.DateSlash(day.Date) : "";
    }

    static string WheelTickClass(DailyBucket day, StatsSnapshot snap)
        => snap.PeakWheelDay is { } peak && peak.Date == day.Date ? "hour-tick is-peak" : "hour-tick";

    static string MoveTickClass(DailyBucket day, StatsSnapshot snap)
        => snap.PeakMoveDay is { } peak && peak.Date == day.Date ? "hour-tick is-peak" : "hour-tick";

    static string WheelDayTip(DailyBucket day)
        => $"{Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · 向上 {Fmt.Num(day.WheelUp)} 格 · 向下 {Fmt.Num(day.WheelDown)} 格 · 共 {Fmt.Num(day.WheelSteps)} 格";

    static string MoveDayTip(DailyBucket day)
        => $"{Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · 移动 {Fmt.DistanceText(day.MoveDistancePx)}";

    static string WheelTrendPeak(StatsSnapshot snap)
        => snap.PeakWheelDay is { } peak ? $"峰值 {Fmt.ShortDate(peak.Date)} {Fmt.Weekday(peak.Date)} · {Fmt.Compact(peak.WheelSteps)} 格" : "—";

    static string WheelTrendAvg(StatsSnapshot snap)
    {
        long avg = snap.SpanDays > 0 ? (long)Math.Round((double)snap.WheelSteps / snap.SpanDays) : 0;
        return $"日均 {Fmt.Num(avg)} 格";
    }

    static string MoveTrendPeak(StatsSnapshot snap)
        => snap.PeakMoveDay is { } peak ? $"峰值 {Fmt.ShortDate(peak.Date)} {Fmt.Weekday(peak.Date)} · {Fmt.DistanceText(peak.MoveDistancePx)}" : "—";

    static string MoveTrendAvg(StatsSnapshot snap)
        => $"日均 {Fmt.DistanceText(snap.SpanDays > 0 ? snap.MoveDistancePx / snap.SpanDays : 0)}";
}
