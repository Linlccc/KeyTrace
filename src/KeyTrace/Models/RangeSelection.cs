namespace KeyTrace.Models;

public enum RangeKind
{
    Today,
    Yesterday,
    Last7Days,
    Last30Days,
    ThisMonth,
    Custom,
}

/// <summary>统计时间范围，半开区间 [StartLocal, EndLocalExclusive)。</summary>
public sealed record RangeSelection(DateTime StartLocal, DateTime EndLocalExclusive, RangeKind Kind, string Label)
{
    public int Days => Math.Max(1, (int)Math.Round((EndLocalExclusive - StartLocal).TotalDays));

    public bool IsSingleDay => Days <= 1;

    /// <summary>紧邻本范围之前、天数相同的对比周期起点（按日历天回退，不受夏令时影响）。</summary>
    public DateTime PreviousStartLocal => StartLocal.AddDays(-Days);

    /// <summary>对比周期的显示名称。</summary>
    public string PreviousLabel => Kind switch
    {
        RangeKind.Today => "昨日",
        RangeKind.Yesterday => "前日",
        _ => IsSingleDay ? "前一日" : $"前 {Days} 天",
    };

    public static string KindLabel(RangeKind kind) => kind switch
    {
        RangeKind.Today => "今天",
        RangeKind.Yesterday => "昨天",
        RangeKind.Last7Days => "近 7 天",
        RangeKind.Last30Days => "近 30 天",
        RangeKind.ThisMonth => "本月",
        RangeKind.Custom => "自定义",
        _ => "",
    };

    public static RangeSelection Create(RangeKind kind, DateTime now, DateTime? customStart = null, DateTime? customEnd = null)
    {
        DateTime today = now.Date;
        return kind switch
        {
            RangeKind.Today => new(today, today.AddDays(1), kind, "今天"),
            RangeKind.Yesterday => new(today.AddDays(-1), today, kind, "昨天"),
            RangeKind.Last7Days => new(today.AddDays(-6), today.AddDays(1), kind, "近 7 天"),
            RangeKind.Last30Days => new(today.AddDays(-29), today.AddDays(1), kind, "近 30 天"),
            RangeKind.ThisMonth => new(new DateTime(today.Year, today.Month, 1), new DateTime(today.Year, today.Month, 1).AddMonths(1), kind, "本月"),
            RangeKind.Custom => CreateCustom(customStart ?? today, customEnd ?? today),
            _ => new(today, today.AddDays(1), RangeKind.Today, "今天"),
        };
    }

    static RangeSelection CreateCustom(DateTime a, DateTime b)
    {
        DateTime start = a.Date;
        DateTime end = b.Date;
        if (end < start) (start, end) = (end, start);
        string label = start == end
            ? start.ToString(start.Year == DateTime.Today.Year ? "M月d日" : "yyyy年M月d日")
            : $"{start.ToString(start.Year == DateTime.Today.Year ? "M/d" : "yyyy/M/d")} – {end.ToString(end.Year == DateTime.Today.Year ? "M/d" : "yyyy/M/d")}";
        return new(start, end.AddDays(1), RangeKind.Custom, label);
    }
}

/// <summary>当前选中的时间范围；负责按当前时间重新计算相对范围。</summary>
public sealed class RangeController
{
    DateTime _customStart;
    DateTime _customEnd;

    public RangeController()
    {
        DateTime today = DateTime.Today;
        SelectedKind = RangeKind.Today;
        _customStart = today.AddDays(-6);
        _customEnd = today;
        Current = RangeSelection.Create(RangeKind.Today, DateTime.Now);
    }

    public RangeKind SelectedKind { get; private set; }

    public RangeSelection Current { get; private set; }

    public DateTime CustomStart => _customStart;

    public DateTime CustomEnd => _customEnd;

    /// <summary>范围变化。可能在任意线程触发；订阅方应自行封送到 UI 线程。</summary>
    public event Action? Changed;

    public void Select(RangeKind kind)
    {
        SelectedKind = kind;
        Current = RangeSelection.Create(kind, DateTime.Now, _customStart, _customEnd);
        Changed?.Invoke();
    }

    public void SelectCustom(DateTime start, DateTime end)
    {
        DateTime a = start.Date;
        DateTime b = end.Date;
        if (b < a) (a, b) = (b, a);
        _customStart = a;
        _customEnd = b;
        SelectedKind = RangeKind.Custom;
        Current = RangeSelection.Create(RangeKind.Custom, DateTime.Now, a, b);
        Changed?.Invoke();
    }

    /// <summary>重新计算相对范围（例如跨天之后）；范围确实变化时才触发 <see cref="Changed"/>。</summary>
    public bool Refresh(DateTime now)
    {
        RangeSelection next = RangeSelection.Create(SelectedKind, now, _customStart, _customEnd);
        if (next == Current) return false;
        Current = next;
        Changed?.Invoke();
        return true;
    }
}
