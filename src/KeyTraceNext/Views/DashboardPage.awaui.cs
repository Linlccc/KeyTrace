using System.Globalization;
using AwAUI.Svg;
using KeyTraceNext.Models;
using KeyTraceNext.Native;
using KeyTraceNext.Services;
using SharpHook.Data;

namespace KeyTraceNext;

public sealed record InsightItem(SvgDocument Icon, string IconClass, string Label, string Value);

public sealed record MouseSlice(string DotClass, long Count);

public sealed record MouseDistItem(string Name, long Count, string DotClass);

public sealed record RankedKey(int Rank, KeyCount Item);

public sealed record KpiDelta(string Class, string Text);

public partial class DashboardPage
{
    const int PlotHeight = 138;
    const int TopKeyCount = 7;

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

    internal static string HeightStyle(long value, long max, int plotHeight)
    {
        if (value <= 0 || max <= 0) return "height:0px";
        int px = (int)Math.Round((double)value / max * plotHeight);
        int min = value >= max ? 5 : 3;
        if (px < min) px = min;
        return "height:" + px.ToString(CultureInfo.InvariantCulture) + "px";
    }

    internal static string WidthStyle(long part, long total)
    {
        if (part <= 0 || total <= 0) return "width:0%";
        return "width:" + ((double)part / total * 100).ToString("0.###", CultureInfo.InvariantCulture) + "%";
    }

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
        return $"向上 {Fmt.Pct(snap.WheelUp, snap.WheelSteps)} · 向下 {Fmt.Pct(snap.WheelDown, snap.WheelSteps)}";
    }

    string MoveFoot(StatsSnapshot snap)
    {
        if (snap.MoveDistancePx <= 0) return "暂无移动记录";
        double fields = Fmt.PxToMeters(snap.MoveDistancePx) / 105.0;
        return fields < 0.1 ? "≈ 不到 0.1 个足球场（按轨迹累计）" : $"≈ {Fmt.FootballFields(snap.MoveDistancePx)} 个足球场长度（按轨迹累计）";
    }

    static KpiDelta? Delta(double current, double previous, StatsSnapshot snap)
    {
        if (snap.Previous is null) return null;
        string prefix = string.IsNullOrEmpty(snap.PreviousLabel) ? "较上一周期" : "较" + snap.PreviousLabel;
        if (previous <= 0)
            return current <= 0
                ? new KpiDelta("kpi-delta is-flat", prefix + " 持平")
                : new KpiDelta("kpi-delta is-up", prefix + " 新增");
        double pct = (current - previous) / previous * 100;
        if (Math.Abs(pct) < 0.05) return new KpiDelta("kpi-delta is-flat", prefix + " 持平");
        string arrow = pct > 0 ? "▲" : "▼";
        string text = $"{prefix} {arrow}{Math.Abs(pct).ToString("0.0", CultureInfo.InvariantCulture)}%";
        return new KpiDelta(pct > 0 ? "kpi-delta is-up" : "kpi-delta is-down", text);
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
            new(AppIcons.Clock, "ico-indigo", $"活跃时长（空闲阈值 {snap.IdleGapMinutes} 分钟）", snap.ActiveMinutes > 0 ? Fmt.Duration(snap.ActiveMinutes) : "—"),
            new(AppIcons.Flame, "ico-amber", "高峰时段",
                snap.PeakHour is { } peak ? $"{Fmt.HourRange(peak.Hour)} · {Fmt.Compact(peak.Total)} 次" : "—"),
            new(AppIcons.Keyboard, "ico-emerald", "最常用按键",
                snap.TopKey is { } top ? $"{KeyCatalog.GetKeyName(top.Key)} · {Fmt.Compact(top.Count)} 次（{Fmt.Pct(top.Count, snap.KeyPresses)}）" : "—"),
        ];

        if (snap.SpanDays > 1)
        {
            items.Add(new(AppIcons.Trophy, "ico-rose", "最活跃日期",
                snap.PeakDay is { } day ? $"{Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · {Fmt.Compact(day.Total)} 次" : "—"));
        }
        else
        {
            items.Add(new(AppIcons.Activity, "ico-rose", "按键频率",
                snap.ActiveMinutes > 0 ? $"每活跃分钟 {Fmt.PerMinute(snap.KeyPresses, snap.ActiveMinutes)} 次" : "—"));
        }
        items.Add(new(AppIcons.Calendar, "ico-sky", "连续活跃",
            snap.StreakDays > 0 ? $"连续 {snap.StreakDays} 天（截至今天）" : "—"));
        items.Add(new(AppIcons.Zap, "ico-indigo", "最近一次输入", LastEventText(snap.LastEventLocal)));
        return items;
    }

    string HourTip(HourlyBucket bucket)
        => $"{bucket.Hour:00}:00 · 按键 {Fmt.Num(bucket.Keys)} · 点击 {Fmt.Num(bucket.Clicks)}";

    string HourTickClass(HourlyBucket bucket, StatsSnapshot snap)
        => snap.PeakHour is { } peak && peak.Hour == bucket.Hour ? "hour-tick is-peak" : "hour-tick";

    string HourFoot(StatsSnapshot snap)
    {
        long total = snap.KeyPresses + snap.MouseClicks;
        return snap.ActiveMinutes > 0
            ? $"累计 {Fmt.Num(total)} 次操作 · 活跃 {Fmt.Duration(snap.ActiveMinutes)}"
            : $"累计 {Fmt.Num(total)} 次操作";
    }

    string DayTip(DailyBucket day)
        => $"{Fmt.ShortDate(day.Date)} {Fmt.Weekday(day.Date)} · 按键 {Fmt.Num(day.Keys)} · 点击 {Fmt.Num(day.Clicks)}";

    static string DayTick(DailyBucket day, StatsSnapshot snap)
    {
        int days = snap.Daily.Count;
        int index = day.Date.DayNumber - snap.Daily[0].Date.DayNumber;
        int step = Math.Max(1, (int)Math.Ceiling(days / 6.0));
        bool show = index % step == 0 || (index == days - 1 && (index % step) >= step / 2);
        return show ? Fmt.DateSlash(day.Date) : "";
    }

    static string DayTickClass(DailyBucket day, StatsSnapshot snap)
        => snap.PeakDay is { } peak && peak.Date == day.Date ? "hour-tick is-peak" : "hour-tick";

    static long AvgPerDay(StatsSnapshot snap)
        => snap.SpanDays <= 0 ? 0 : (long)Math.Round((double)(snap.KeyPresses + snap.MouseClicks) / snap.SpanDays);

    static IReadOnlyList<MouseSlice> MouseSegments(StatsSnapshot snap)
    {
        List<MouseSlice> slices = [];
        long left = snap.ButtonClicks(MouseButton.Button1);
        long right = snap.ButtonClicks(MouseButton.Button2);
        long middle = snap.ButtonClicks(MouseButton.Button3);
        long side = snap.ButtonClicks(MouseButton.Button4) + snap.ButtonClicks(MouseButton.Button5);
        if (left > 0) slices.Add(new("dot-indigo", left));
        if (right > 0) slices.Add(new("dot-sky", right));
        if (middle > 0) slices.Add(new("dot-amber", middle));
        if (side > 0) slices.Add(new("dot-emerald", side));
        return slices;
    }

    static IReadOnlyList<MouseDistItem> MouseTiles(StatsSnapshot snap) =>
    [
        new("左键", snap.ButtonClicks(MouseButton.Button1), "dot-indigo"),
        new("右键", snap.ButtonClicks(MouseButton.Button2), "dot-sky"),
        new("中键", snap.ButtonClicks(MouseButton.Button3), "dot-amber"),
        new("侧键", snap.ButtonClicks(MouseButton.Button4) + snap.ButtonClicks(MouseButton.Button5), "dot-emerald"),
    ];

    static bool HasAnyData(StatsSnapshot snap)
        => snap.KeyPresses + snap.MouseClicks + snap.WheelEvents > 0;
}
