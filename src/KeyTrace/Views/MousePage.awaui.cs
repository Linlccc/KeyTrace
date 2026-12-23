using System.Globalization;
using AwA.Arc;
using AwAUI.UI;
using KeyTrace.Native;
using KeyTrace.Services;

namespace KeyTrace.Views;

public sealed record MouseButtonBar(string Name, long Count, string ColorClass);

public partial class MousePage
{
    static readonly IReadOnlyList<MouseButton> s_buttons =
    [
        MouseButton.Button1,
        MouseButton.Button2,
        MouseButton.Button3,
        MouseButton.Button4,
        MouseButton.Button5,
    ];

    readonly State<MouseButton?> _selected = new((MouseButton?)null);
    readonly State<int> _pressedRev = new(0);
    readonly HashSet<MouseButton> _pressed = [];

    public StatsSnapshot? Snapshot { get; set; }

    public bool Loading { get; set; }

    protected override void OnMount()
    {
        base.OnMount();
        AppServices.Live.MouseButtonChanged += OnMouseButtonChanged;
    }

    protected override void OnUnmount()
    {
        AppServices.Live.MouseButtonChanged -= OnMouseButtonChanged;
        base.OnUnmount();
    }

    void OnMouseButtonChanged(MouseButton button, bool pressed)
    {
        bool changed = pressed ? _pressed.Add(button) : _pressed.Remove(button);
        if (changed) _pressedRev.Value++;
    }

    void SelectButton(MouseButton button) => _selected.Value = button;

    static string ButtonName(MouseButton button) => button switch
    {
        MouseButton.Button1 => "左键",
        MouseButton.Button2 => "右键",
        MouseButton.Button3 => "中键",
        MouseButton.Button4 => "侧键 1",
        MouseButton.Button5 => "侧键 2",
        _ => "按键",
    };

    static string ButtonShort(MouseButton button) => button switch
    {
        MouseButton.Button1 => "左",
        MouseButton.Button2 => "右",
        MouseButton.Button3 => "中",
        MouseButton.Button4 => "侧1",
        MouseButton.Button5 => "侧2",
        _ => "键",
    };

    static long CountOf(StatsSnapshot snap, MouseButton button) => snap.ButtonClicks(button);

    static long MaxButtonCount(StatsSnapshot snap)
    {
        long max = 0;
        foreach (MouseButton button in s_buttons)
        {
            long count = snap.ButtonClicks(button);
            if (count > max) max = count;
        }
        return max;
    }

    static int RankOf(StatsSnapshot snap, MouseButton button)
    {
        long count = snap.ButtonClicks(button);
        if (count <= 0) return 0;
        int rank = 1;
        foreach (MouseButton other in s_buttons)
        {
            if (other == button) continue;
            long otherCount = snap.ButtonClicks(other);
            if (otherCount > count || (otherCount == count && other < button)) rank++;
        }
        return rank;
    }

    static int HeatLevel(StatsSnapshot snap, MouseButton button)
    {
        long max = MaxButtonCount(snap);
        long count = snap.ButtonClicks(button);
        if (max <= 0 || count <= 0) return 0;
        double ratio = (double)count / max;
        if (ratio < 0.05) return 1;
        if (ratio < 0.12) return 2;
        if (ratio < 0.25) return 3;
        if (ratio < 0.5) return 4;
        return 5;
    }

    MouseButton ActiveButton
    {
        get
        {
            if (_selected.Value is { } button) return button;
            if (Snapshot is { } snap)
            {
                MouseButton best = MouseButton.Button1;
                long bestCount = -1;
                foreach (MouseButton candidate in s_buttons)
                {
                    long count = snap.ButtonClicks(candidate);
                    if (count > bestCount)
                    {
                        bestCount = count;
                        best = candidate;
                    }
                }
                return best;
            }
            return MouseButton.Button1;
        }
    }

    string HitClass(string shape, StatsSnapshot snap, MouseButton button)
    {
        _ = _pressedRev.Value;
        string cls = "mouse-hit " + shape + " heat-" + HeatLevel(snap, button).ToString(CultureInfo.InvariantCulture);
        if (_pressed.Contains(button)) cls += " is-pressed";
        else if (button == ActiveButton) cls += " is-selected";
        return cls;
    }

    string ButtonClass(StatsSnapshot snap, MouseButton button)
    {
        string shape = button switch
        {
            MouseButton.Button1 => "mouse-btn mouse-btn-left",
            MouseButton.Button2 => "mouse-btn mouse-btn-right",
            MouseButton.Button3 => "mouse-wheel",
            MouseButton.Button4 => "mouse-side mouse-side-1",
            MouseButton.Button5 => "mouse-side mouse-side-2",
            _ => "mouse-btn",
        };
        return HitClass(shape, snap, button);
    }

    static string ButtonTip(StatsSnapshot snap, MouseButton button)
    {
        long count = snap.ButtonClicks(button);
        string name = ButtonName(button);
        return count <= 0
            ? name + " · 尚未点击"
            : $"{name} · {Fmt.Num(count)} 次（{Fmt.Pct(count, snap.MouseClicks)}）";
    }

    string PressedMetaText()
    {
        _ = _pressedRev.Value;
        return _pressed.Count > 0 ? $"当前按下 {_pressed.Count} 个按键" : "实时点击监听中";
    }

    long ActiveCount(StatsSnapshot snap) => CountOf(snap, ActiveButton);

    string ActiveSubtitle(StatsSnapshot snap)
    {
        long count = ActiveCount(snap);
        if (count <= 0) return "所选时间范围内尚未点击过这个按键";
        return $"占全部点击的 {Fmt.Pct(count, snap.MouseClicks)} · 平均每活跃分钟 {Fmt.PerMinute(count, snap.ActiveMinutes)} 次";
    }

    string ActiveBadgeText(StatsSnapshot snap)
    {
        if (ActiveCount(snap) <= 0) return "尚未使用";
        int rank = RankOf(snap, ActiveButton);
        return rank == 1 ? "最常用按键" : rank is >= 2 and <= 3 ? $"高频 Top {rank}" : "已使用";
    }

    BadgeVariant ActiveBadgeVariant(StatsSnapshot snap)
    {
        if (ActiveCount(snap) <= 0) return BadgeVariant.Default;
        int rank = RankOf(snap, ActiveButton);
        return rank == 1 ? BadgeVariant.Accent : rank <= 3 ? BadgeVariant.Success : BadgeVariant.Secondary;
    }

    string ActiveRankText(StatsSnapshot snap)
    {
        int rank = RankOf(snap, ActiveButton);
        return rank > 0 ? $"第 {rank} 名" : "—";
    }

    static string ClickDistFoot(StatsSnapshot snap)
    {
        if (snap.MouseClicks <= 0) return "";
        long main = snap.ButtonClicks(MouseButton.Button1) + snap.ButtonClicks(MouseButton.Button2);
        long side = snap.ButtonClicks(MouseButton.Button4) + snap.ButtonClicks(MouseButton.Button5);
        return $"主键（左 + 右）合计 {Fmt.Pct(main, snap.MouseClicks)} · 侧键合计 {Fmt.Pct(side, snap.MouseClicks)}";
    }

    static IReadOnlyList<MouseButtonBar> ButtonBars(StatsSnapshot snap) =>
    [
        new("左键", snap.ButtonClicks(MouseButton.Button1), "bg-accent"),
        new("右键", snap.ButtonClicks(MouseButton.Button2), "bg-series-1"),
        new("中键", snap.ButtonClicks(MouseButton.Button3), "bg-series-2"),
        new("侧键 1", snap.ButtonClicks(MouseButton.Button4), "bg-series-3"),
        new("侧键 2", snap.ButtonClicks(MouseButton.Button5), "bg-series-4"),
    ];

    static IReadOnlyList<MouseButtonBar> Segments(StatsSnapshot snap)
    {
        List<MouseButtonBar> segments = [];
        foreach (MouseButtonBar bar in ButtonBars(snap))
            if (bar.Count > 0) segments.Add(bar);
        return segments;
    }

    static string DotClass(MouseButtonBar bar) => "size-2.5 shrink-0 rounded-full " + bar.ColorClass;

    static string FillClass(MouseButtonBar bar) => "h-full rounded-full " + bar.ColorClass;

    static string SegClass(MouseButtonBar bar) => "h-full " + bar.ColorClass;

    static string ClicksValue(StatsSnapshot snap) => Fmt.Num(snap.MouseClicks) + " 次";

    static string WheelValue(StatsSnapshot snap) => Fmt.Num(snap.WheelSteps) + " 格";

    static string MoveValue(StatsSnapshot snap) => Fmt.DistanceText(snap.MoveDistancePx);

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

    static string LeftShareMetric(StatsSnapshot snap) => LeftShareValue(snap) + "%";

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

    static IReadOnlyList<BarSeries> ClickHourSeries(StatsSnapshot snap)
    {
        int n = snap.Hourly.Count;
        double[] clicks = new double[n];
        for (int i = 0; i < n; i++) clicks[i] = snap.Hourly[i].Clicks;
        return [new BarSeries("clicks", "点击", clicks, ChartPalette.Accent)];
    }

    static IReadOnlyList<BarSeries> WheelDaySeries(StatsSnapshot snap)
    {
        int n = snap.Daily.Count;
        double[] up = new double[n];
        double[] down = new double[n];
        for (int i = 0; i < n; i++)
        {
            up[i] = snap.Daily[i].WheelUp;
            down[i] = snap.Daily[i].WheelDown;
        }
        return
        [
            new BarSeries("up", "向上", up, ChartPalette.Accent),
            new BarSeries("down", "向下", down, ChartPalette.Muted),
        ];
    }

    static IReadOnlyList<LineSeries> MoveDaySeries(StatsSnapshot snap)
    {
        int n = snap.Daily.Count;
        double[] meters = new double[n];
        for (int i = 0; i < n; i++) meters[i] = Fmt.PxToMeters(snap.Daily[i].MoveDistancePx);
        return [new LineSeries("移动距离", meters)];
    }

    static string FormatMeterTick(double meters)
        => meters >= 1000
            ? (meters / 1000).ToString("0.#", CultureInfo.InvariantCulture) + "km"
            : Math.Round(meters).ToString("0", CultureInfo.InvariantCulture) + "m";

    static string FormatMeterValue(double meters) => Fmt.DistanceText(meters * Fmt.PixelsPerMeter);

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
