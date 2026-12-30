using System.Globalization;
using Microsoft.Data.Sqlite;

namespace KeyTrace.Services;

public sealed partial class StorageService
{
    const string ActiveMinuteFilter = "(keys > 0 OR clicks > 0 OR wheel_events > 0 OR wheel_hevents > 0 OR samples > 0 OR distance > 0)";

    static string IntList(IEnumerable<int> values) => string.Join(",", values.Select(v => v.ToString(CultureInfo.InvariantCulture)));

    #region 统计

    public Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default)
        => Task.Run(() => QueryCore(range, idleGapMinutes, DateTime.Now), ct);

    /// <summary>今日累计计数（只读汇总表，供实时计数器初始化）。</summary>
    public Task<TodayCounters> QueryTodayTotalsAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        RangeSelection today = RangeSelection.Create(RangeKind.Today, DateTime.Now);
        using SqliteConnection conn = Open();
        RangeTotals totals = ReadTotals(conn, TimeUtil.ToUnixMs(today.StartLocal), TimeUtil.ToUnixMs(today.EndLocalExclusive));
        return new TodayCounters(totals.Keys, totals.Clicks, totals.WheelUp + totals.WheelDown, totals.Distance);
    }, ct);

    public Task<CareerHistory> QueryCareerAsync(DateOnly today, CancellationToken ct = default) => Task.Run(() =>
    {
        long end = TimeUtil.ToUnixMs(today.ToDateTime(TimeOnly.MinValue));
        using SqliteConnection conn = Open();
        using SqliteTransaction tx = conn.BeginTransaction(deferred: true);
        return new CareerHistory(
            conn.Query($"""
                SELECT d, SUM(keys), SUM(clicks), SUM(wheel), SUM(distance) FROM (
                    SELECT date(minute / 1000, 'unixepoch', 'localtime') AS d, keys, clicks, wheel_up + wheel_down AS wheel, distance
                    FROM minute_stats WHERE minute < $1 AND {ActiveMinuteFilter}
                    UNION ALL
                    SELECT day, keys, clicks, wheel, distance FROM day_archive
                ) GROUP BY d ORDER BY d
                """,
                rd => new DayTotals(ParseDay(rd.GetString(0)), new TodayCounters(rd.GetInt64(1), rd.GetInt64(2), rd.GetInt64(3), rd.GetDouble(4))),
                end),
            conn.Query("SELECT DISTINCT key_code FROM key_minute UNION SELECT key_code FROM key_archive", rd => (KeyCode)rd.GetInt32(0)));
    }, ct);

    readonly record struct RangeTotals(
        long Keys, long Clicks, long WheelUp, long WheelDown, long WheelEvents,
        long WheelHSteps, long WheelHEvents, double Distance);

    static RangeTotals ReadTotals(SqliteConnection conn, long start, long end) => conn.Query("""
        SELECT COALESCE(SUM(keys), 0), COALESCE(SUM(clicks), 0),
               COALESCE(SUM(wheel_up), 0), COALESCE(SUM(wheel_down), 0), COALESCE(SUM(wheel_events), 0),
               COALESCE(SUM(wheel_hsteps), 0), COALESCE(SUM(wheel_hevents), 0), COALESCE(SUM(distance), 0)
        FROM minute_stats WHERE minute >= $1 AND minute < $2
        """,
        rd => new RangeTotals(rd.GetInt64(0), rd.GetInt64(1), rd.GetInt64(2), rd.GetInt64(3), rd.GetInt64(4), rd.GetInt64(5), rd.GetInt64(6), rd.GetDouble(7)),
        start, end)[0];

    static long ReadActiveMinutes(SqliteConnection conn, long start, long end, int idleGapMinutes) => ComputeActiveMinutes(
        conn.Query($"SELECT minute FROM minute_stats WHERE minute >= $1 AND minute < $2 AND {ActiveMinuteFilter} ORDER BY minute", rd => rd.GetInt64(0), start, end),
        idleGapMinutes);

    /// <summary>
    /// 按空闲阈值把“有活动的分钟”合并为活跃时段：相邻活动分钟的间隔不超过 <paramref name="idleGapMinutes"/> 分钟视为同一时段，
    /// 时段时长 = 首末活动分钟之间的分钟跨度（含首尾）。
    /// </summary>
    internal static long ComputeActiveMinutes(IReadOnlyList<long> sortedActiveMinutes, int idleGapMinutes)
    {
        if (sortedActiveMinutes.Count == 0) return 0;
        long gapMs = Math.Max(1, idleGapMinutes) * 60000L;
        long total = 0;
        long sessionStart = sortedActiveMinutes[0];
        long prev = sessionStart;
        foreach (long cur in sortedActiveMinutes)
        {
            if (cur - prev > gapMs)
            {
                total += (prev - sessionStart) / 60000 + 1;
                sessionStart = cur;
            }
            prev = cur;
        }
        return total + (prev - sessionStart) / 60000 + 1;
    }

    static int QueryStreakDays(SqliteConnection conn, DateOnly today)
    {
        HashSet<DateOnly> activeDays = [.. conn.Query(
            $"SELECT DISTINCT date(minute / 1000, 'unixepoch', 'localtime') FROM minute_stats WHERE {ActiveMinuteFilter} UNION SELECT day FROM day_archive",
            rd => ParseDay(rd.GetString(0)))];
        // 今天还没有输入时，从昨天开始计算，不会让连续天数在清晨归零
        DateOnly cursor = activeDays.Contains(today) ? today : today.AddDays(-1);
        int streak = 0;
        while (activeDays.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }

    static DateOnly ParseDay(string text) => DateOnly.ParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    internal StatsSnapshot QueryCore(RangeSelection range, int idleGapMinutes, DateTime nowLocal)
    {
        int gap = Math.Clamp(idleGapMinutes, 1, 120);
        long start = TimeUtil.ToUnixMs(range.StartLocal);
        long end = TimeUtil.ToUnixMs(range.EndLocalExclusive);
        long previousStart = TimeUtil.ToUnixMs(range.PreviousStartLocal);

        using SqliteConnection conn = Open();
        // 只读事务：保证同一快照内的各项指标来自同一时刻
        using SqliteTransaction tx = conn.BeginTransaction(deferred: true);

        RangeTotals totals = ReadTotals(conn, start, end);
        RangeTotals previous = ReadTotals(conn, previousStart, start);

        HourlyBucket[] hourly = [.. StatsSnapshot.CreateEmptyHours()];
        foreach (HourlyBucket bucket in conn.Query("""
            SELECT CAST(strftime('%H', minute / 1000, 'unixepoch', 'localtime') AS INTEGER) AS h, SUM(keys), SUM(clicks)
            FROM minute_stats WHERE minute >= $1 AND minute < $2 GROUP BY h
            """, rd => new HourlyBucket(rd.GetInt32(0), rd.GetInt64(1), rd.GetInt64(2)), start, end))
            hourly[bucket.Hour] = bucket;

        Dictionary<DateOnly, DailyBucket> dailyMap = conn.Query("""
            SELECT date(minute / 1000, 'unixepoch', 'localtime') AS d,
                   SUM(keys), SUM(clicks), SUM(wheel_up), SUM(wheel_down), SUM(wheel_hsteps), SUM(distance)
            FROM minute_stats WHERE minute >= $1 AND minute < $2 GROUP BY d
            """,
            rd => new DailyBucket(ParseDay(rd.GetString(0)), rd.GetInt64(1), rd.GetInt64(2), rd.GetInt64(3), rd.GetInt64(4), rd.GetInt64(5), rd.GetDouble(6)),
            start, end).ToDictionary(d => d.Date);
        DateOnly firstDay = DateOnly.FromDateTime(range.StartLocal);

        long lastTime = conn.ScalarLong("""
            SELECT MAX(t) FROM (
                SELECT MAX(time) AS t FROM key_events WHERE time >= $1 AND time < $2
                UNION ALL
                SELECT MAX(time) FROM mouse_events WHERE time >= $1 AND time < $2
            )
            """, start, end);

        return new StatsSnapshot
        {
            StartLocal = range.StartLocal,
            EndLocalExclusive = range.EndLocalExclusive,
            Label = range.Label,
            KeyPresses = totals.Keys,
            Keys = conn.Query("SELECT key_code, SUM(count) AS c FROM key_minute WHERE minute >= $1 AND minute < $2 GROUP BY key_code ORDER BY c DESC, key_code",
                rd => new KeyCount((KeyCode)rd.GetInt32(0), rd.GetInt64(1)), start, end),
            MouseClicks = totals.Clicks,
            Buttons = conn.Query("SELECT button, SUM(count) AS c FROM button_minute WHERE minute >= $1 AND minute < $2 GROUP BY button ORDER BY c DESC, button",
                rd => new ButtonCount((MouseButton)rd.GetInt32(0), rd.GetInt64(1)), start, end),
            WheelUp = totals.WheelUp,
            WheelDown = totals.WheelDown,
            WheelEvents = totals.WheelEvents,
            WheelHorizontalSteps = totals.WheelHSteps,
            WheelHorizontalEvents = totals.WheelHEvents,
            MoveDistancePx = totals.Distance,
            ActiveMinutes = ReadActiveMinutes(conn, start, end, gap),
            Hourly = hourly,
            Daily = [.. Enumerable.Range(0, range.Days).Select(firstDay.AddDays).Select(d => dailyMap.GetValueOrDefault(d) ?? new DailyBucket(d, 0, 0))],
            Combos = conn.Query("""
                SELECT key_code, mods, SUM(count) AS c FROM combo_minute
                WHERE minute >= $1 AND minute < $2 GROUP BY key_code, mods
                ORDER BY c DESC, key_code, mods LIMIT 8
                """, rd => new ComboCount((KeyCode)rd.GetInt32(0), rd.GetInt32(1), rd.GetInt64(2)), start, end),
            LastEventLocal = lastTime > 0 ? TimeUtil.FromUnixMs(lastTime) : null,
            Previous = new PeriodTotals(previous.Keys, previous.Clicks, previous.WheelUp + previous.WheelDown, previous.Distance,
                ReadActiveMinutes(conn, previousStart, start, gap)),
            PreviousLabel = range.PreviousLabel,
            StreakDays = QueryStreakDays(conn, DateOnly.FromDateTime(nowLocal)),
            IdleGapMinutes = gap,
        };
    }

    #endregion

    #region 事件明细

    public Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default)
        => Task.Run(() => QueryEventsCore(query), ct);

    /// <summary>按时间倒序逐条读取符合条件的事件（流式，不分页）。</summary>
    public IEnumerable<RecordedEvent> EnumerateEvents(EventQuery query)
    {
        if (BuildEventSql(query) is not { } events) yield break;
        using SqliteConnection conn = Open();
        using SqliteCommand cmd = conn.Command(events + EventOrder, EventArgs(query));
        using SqliteDataReader reader = cmd.ExecuteReader();
        while (reader.Read()) yield return ReadEvent(reader);
    }

    EventPage QueryEventsCore(EventQuery query)
    {
        int pageSize = Math.Clamp(query.PageSize, 1, 500);
        using SqliteConnection conn = Open();
        using SqliteTransaction tx = conn.BeginTransaction(deferred: true);

        // 分类计数忽略筛选条件，供筛选按钮显示各类总数
        RangeTotals totals = ReadTotals(conn, TimeUtil.ToUnixMs(query.StartLocal), TimeUtil.ToUnixMs(query.EndLocalExclusive));
        long wheelTotal = totals.WheelEvents + totals.WheelHEvents;
        if (BuildEventSql(query) is not { } events)
            return new EventPage([], 0, 0, pageSize, totals.Keys, totals.Clicks, wheelTotal);

        object[] args = EventArgs(query);
        int total = (int)Math.Min(conn.ScalarLong($"SELECT COUNT(*) FROM ({events})", args), int.MaxValue);
        int pageIndex = Math.Clamp(query.PageIndex, 0, Math.Max(0, (total - 1) / pageSize));
        List<RecordedEvent> items = conn.Query($"{events}{EventOrder} LIMIT $4 OFFSET $5", ReadEvent, [.. args, pageSize, (long)pageIndex * pageSize]);
        return new EventPage(items, total, pageIndex, pageSize, totals.Keys, totals.Clicks, wheelTotal);
    }

    const string EventOrder = " ORDER BY time DESC, src, id DESC";

    static object[] EventArgs(EventQuery query) =>
    [
        TimeUtil.ToUnixMs(query.StartLocal),
        TimeUtil.ToUnixMs(query.EndLocalExclusive),
        query.NotAfterLocal is { } anchor ? TimeUtil.ToUnixMs(anchor) : long.MaxValue,
    ];

    /// <summary>生成两张事件表的联合查询；筛选条件排除了所有类型时返回 null。</summary>
    static string? BuildEventSql(EventQuery query)
    {
        const string range = "time >= $1 AND time < $2 AND time <= $3";
        List<string> parts = [with(capacity: 2)];
        if (query.WantsKeys)
        {
            string keys = query.KeyCodes is { } codes ? $" AND key_code IN ({IntList(codes.Select(k => (int)k))})" : "";
            parts.Add($"SELECT 0 AS src, id, time, type, key_code AS code, mask AS data, 0 AS x, 0 AS y FROM key_events WHERE {range}{keys}");
        }

        List<string> mouse = [with(capacity: 2)];
        if (query.WantsButtons)
        {
            string buttons = query.Buttons is { } codes ? $" AND button IN ({IntList(codes.Select(b => (int)b))})" : "";
            mouse.Add($"(type IN (0, 1){buttons})");
        }
        if (query.WantsWheel) mouse.Add("type IN (2, 3)");
        if (mouse.Count > 0)
            parts.Add($"SELECT 1 AS src, id, time, type, button AS code, delta AS data, x, y FROM mouse_events WHERE {range} AND ({string.Join(" OR ", mouse)})");

        return parts.Count == 0 ? null : string.Join(" UNION ALL ", parts);
    }

    static RecordedEvent ReadEvent(SqliteDataReader rd)
    {
        bool isKey = rd.GetInt32(0) == 0;
        DateTime time = TimeUtil.FromUnixMs(rd.GetInt64(2));
        RecordType type = (RecordType)rd.GetInt32(3);
        int code = rd.GetInt32(4);
        int data = rd.GetInt32(5);
        if (isKey)
        {
            bool pressed = type == RecordType.Pressed;
            return new RecordedKey(time, (KeyCode)code, pressed, pressed ? KeyMods.FromMask((KeyCode)code, data) : 0);
        }
        int x = rd.GetInt32(6);
        int y = rd.GetInt32(7);
        return type is RecordType.Wheel or RecordType.HorizontalWheel
            ? new RecordedWheel(time, type == RecordType.HorizontalWheel, data, x, y)
            : new RecordedButton(time, (MouseButton)code, type == RecordType.Pressed, x, y);
    }

    #endregion

    public Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        long bytes = new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" }.Select(p => new FileInfo(p)).Sum(f => f.Exists ? f.Length : 0);
        using SqliteConnection conn = Open();
        long oldest = conn.ScalarLong("SELECT MIN(t) FROM (SELECT MIN(time) AS t FROM key_events UNION ALL SELECT MIN(time) FROM mouse_events)");
        return new StorageInfo(
            bytes,
            conn.ScalarLong("SELECT COUNT(*) FROM key_events"),
            conn.ScalarLong("SELECT COUNT(*) FROM mouse_events"),
            oldest > 0 ? TimeUtil.FromUnixMs(oldest) : null);
    }, ct);
}
