namespace KeyTraceNext.Models;

public sealed record KeyCount(KeyCode Key, long Count);

public sealed record ButtonCount(MouseButton Button, long Count);

/// <summary>组合键统计（Mods 位掩码：1=Ctrl，2=Alt，4=Shift，8=Meta）。</summary>
public sealed record ComboCount(KeyCode Key, int Mods, long Count);

public sealed record HourlyBucket(int Hour, long Keys, long Clicks)
{
    public long Total => Keys + Clicks;
}

public sealed record DailyBucket(
    DateOnly Date,
    long Keys,
    long Clicks,
    long WheelUp = 0,
    long WheelDown = 0,
    long WheelHorizontalSteps = 0,
    double MoveDistancePx = 0)
{
    public long Total => Keys + Clicks;

    public long WheelSteps => WheelUp + WheelDown;
}

/// <summary>某一时间段的汇总指标（用于与上一周期对比）。</summary>
public sealed record PeriodTotals(long KeyPresses, long MouseClicks, long WheelSteps, double MoveDistancePx, long ActiveMinutes);

public enum InputEventKind
{
    Key,
    Mouse,
    Wheel,
}

public sealed record InputEventItem(DateTime LocalTime, InputEventKind Kind, string Title, string Detail);

/// <summary>指定时间范围内的统计快照。</summary>
public sealed class StatsSnapshot
{
    public required DateTime StartLocal { get; init; }
    /// <summary>结束时间（不含）。</summary>
    public required DateTime EndLocalExclusive { get; init; }
    /// <summary>范围显示名称（如“今天”“近 7 天”）。</summary>
    public string Label { get; init; } = "";
    public required long KeyPresses { get; init; }
    /// <summary>按键按下次数，按次数降序。</summary>
    public required IReadOnlyList<KeyCount> Keys { get; init; }
    public required long MouseClicks { get; init; }
    /// <summary>鼠标按键按下次数，按次数降序（仅包含出现过的按键）。</summary>
    public required IReadOnlyList<ButtonCount> Buttons { get; init; }
    public required long WheelUp { get; init; }
    public required long WheelDown { get; init; }
    /// <summary>垂直滚轮事件次数。</summary>
    public required long WheelEvents { get; init; }
    public required long WheelHorizontalSteps { get; init; }
    public required long WheelHorizontalEvents { get; init; }
    public required double MoveDistancePx { get; init; }
    public required long ActiveMinutes { get; init; }
    /// <summary>按小时（0–23）聚合，始终包含 24 项。</summary>
    public required IReadOnlyList<HourlyBucket> Hourly { get; init; }
    /// <summary>按天聚合，覆盖整个范围（包括没有记录的日期）。</summary>
    public required IReadOnlyList<DailyBucket> Daily { get; init; }
    /// <summary>组合键排行，按次数降序。</summary>
    public required IReadOnlyList<ComboCount> Combos { get; init; }
    /// <summary>范围内最近一次输入事件的本地时间。</summary>
    public DateTime? LastEventLocal { get; init; }
    /// <summary>紧邻本范围之前的等长周期汇总（用于环比）。</summary>
    public PeriodTotals? Previous { get; init; }
    public string? PreviousLabel { get; init; }
    /// <summary>截至今天的连续活跃天数。</summary>
    public int StreakDays { get; init; }
    /// <summary>计算活跃时长所用的空闲阈值（分钟）。</summary>
    public int IdleGapMinutes { get; init; } = 5;

    public long WheelSteps => WheelUp + WheelDown;

    public long WheelTotalEvents => WheelEvents + WheelHorizontalEvents;

    public int SpanDays => Math.Max(1, (int)Math.Round((EndLocalExclusive - StartLocal).TotalDays));

    public int UsedKeyCount => Keys.Count;

    public KeyCount? TopKey => Keys.Count > 0 ? Keys[0] : null;

    public long MaxHourlyTotal => Hourly.Count == 0 ? 0 : Hourly.Max(h => h.Total);

    public long MaxDailyTotal => Daily.Count == 0 ? 0 : Daily.Max(d => d.Total);

    public long MaxDailyWheelSteps => Daily.Count == 0 ? 0 : Daily.Max(d => d.WheelSteps);

    public double MaxDailyDistancePx => Daily.Count == 0 ? 0 : Daily.Max(d => d.MoveDistancePx);

    public long MaxKeyCount => Keys.Count == 0 ? 0 : Keys[0].Count;

    public long MaxComboCount => Combos.Count == 0 ? 0 : Combos[0].Count;

    public long ButtonClicks(MouseButton button)
    {
        IReadOnlyList<ButtonCount> buttons = Buttons;
        for (int i = 0; i < buttons.Count; i++)
            if (buttons[i].Button == button) return buttons[i].Count;
        return 0;
    }

    public HourlyBucket? PeakHour
    {
        get
        {
            HourlyBucket? best = null;
            foreach (HourlyBucket h in Hourly)
                if (h.Total > 0 && (best is null || h.Total > best.Total)) best = h;
            return best;
        }
    }

    public DailyBucket? PeakDay
    {
        get
        {
            DailyBucket? best = null;
            foreach (DailyBucket d in Daily)
                if (d.Total > 0 && (best is null || d.Total > best.Total)) best = d;
            return best;
        }
    }

    public DailyBucket? PeakWheelDay
    {
        get
        {
            DailyBucket? best = null;
            foreach (DailyBucket d in Daily)
                if (d.WheelSteps > 0 && (best is null || d.WheelSteps > best.WheelSteps)) best = d;
            return best;
        }
    }

    public DailyBucket? PeakMoveDay
    {
        get
        {
            DailyBucket? best = null;
            foreach (DailyBucket d in Daily)
                if (d.MoveDistancePx > 0 && (best is null || d.MoveDistancePx > best.MoveDistancePx)) best = d;
            return best;
        }
    }

    public static IReadOnlyList<HourlyBucket> CreateEmptyHours()
    {
        HourlyBucket[] hours = new HourlyBucket[24];
        for (int i = 0; i < hours.Length; i++) hours[i] = new HourlyBucket(i, 0, 0);
        return hours;
    }

    public static StatsSnapshot Empty(DateTime startLocal, DateTime endLocalExclusive, int idleGapMinutes = 5)
    {
        int days = Math.Max(1, (int)Math.Round((endLocalExclusive - startLocal).TotalDays));
        DailyBucket[] daily = new DailyBucket[days];
        DateOnly first = DateOnly.FromDateTime(startLocal);
        for (int i = 0; i < days; i++) daily[i] = new DailyBucket(first.AddDays(i), 0, 0);
        return new StatsSnapshot
        {
            StartLocal = startLocal,
            EndLocalExclusive = endLocalExclusive,
            KeyPresses = 0,
            Keys = [],
            MouseClicks = 0,
            Buttons = [],
            WheelUp = 0,
            WheelDown = 0,
            WheelEvents = 0,
            WheelHorizontalSteps = 0,
            WheelHorizontalEvents = 0,
            MoveDistancePx = 0,
            ActiveMinutes = 0,
            Hourly = CreateEmptyHours(),
            Daily = daily,
            Combos = [],
            IdleGapMinutes = idleGapMinutes,
        };
    }
}

/// <summary>数据库占用与规模信息。</summary>
public sealed record StorageInfo(long DatabaseBytes, long KeyEvents, long MouseEvents, DateTime? OldestLocal);

public enum EventFilterKind
{
    All,
    Key,
    Mouse,
    Wheel,
}

/// <summary>输入记录分页查询条件。</summary>
public sealed class EventQuery
{
    public required DateTime StartLocal { get; init; }
    public required DateTime EndLocalExclusive { get; init; }
    public EventFilterKind Kind { get; init; } = EventFilterKind.All;
    /// <summary>是否包含键盘事件。</summary>
    public bool IncludeKeys { get; init; } = true;
    /// <summary>限定按键集合；null 表示不限。</summary>
    public IReadOnlyCollection<KeyCode>? KeyCodes { get; init; }
    /// <summary>是否包含鼠标按键按下 / 释放事件。</summary>
    public bool IncludeButtons { get; init; } = true;
    /// <summary>限定鼠标按键集合；null 表示不限。</summary>
    public IReadOnlyCollection<MouseButton>? Buttons { get; init; }
    /// <summary>是否包含滚轮事件（垂直与横向）。</summary>
    public bool IncludeWheel { get; init; } = true;
    /// <summary>时间跳转锚点：仅返回不晚于该时间的事件。</summary>
    public DateTime? NotAfterLocal { get; init; }
    public int PageIndex { get; init; }
    public int PageSize { get; init; } = 100;
}

/// <summary>输入记录分页结果。</summary>
public sealed record EventPage(
    IReadOnlyList<InputEventItem> Items,
    int Total,
    int PageIndex,
    int PageSize,
    long KeyTotal,
    long MouseTotal,
    long WheelTotal)
{
    public int PageCount => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling((double)Total / PageSize));

    public int FirstIndex => Total == 0 ? 0 : Math.Min(Total, PageIndex * PageSize + 1);

    public int LastIndex => Math.Min(Total, (PageIndex + 1) * PageSize);

    public static EventPage Empty(long keyTotal = 0, long mouseTotal = 0, long wheelTotal = 0)
        => new([], 0, 0, 100, keyTotal, mouseTotal, wheelTotal);
}
