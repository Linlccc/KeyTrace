namespace KeyTraceNext.Services;

/// <summary>预览 / 演示用的确定性数据源（不访问数据库）。</summary>
public sealed class DemoStatsSource : IStatsSource
{
    static readonly double[] HourlyWeights = [0.18, 0.08, 0.04, 0.03, 0.03, 0.06, 0.22, 0.55, 1.05, 1.85, 2.25, 2.05, 1.15, 1.55, 2.0, 2.2, 2.05, 1.85, 1.25, 1.0, 1.25, 1.45, 1.05, 0.5];

    static readonly (KeyCode Key, double Weight)[] KeyWeights =
    [
        (KeyCode.VcSpace, 16.0), (KeyCode.VcE, 8.6), (KeyCode.VcBackspace, 6.2), (KeyCode.VcEnter, 5.6),
        (KeyCode.VcT, 5.3), (KeyCode.VcA, 5.0), (KeyCode.VcO, 4.8), (KeyCode.VcI, 4.6), (KeyCode.VcN, 4.4),
        (KeyCode.VcS, 4.3), (KeyCode.VcR, 4.2), (KeyCode.VcH, 4.0), (KeyCode.VcL, 3.4), (KeyCode.VcD, 3.2),
        (KeyCode.VcC, 2.9), (KeyCode.VcU, 2.6), (KeyCode.VcM, 2.5), (KeyCode.VcF, 2.3), (KeyCode.VcP, 2.1),
        (KeyCode.VcG, 2.0), (KeyCode.VcLeftShift, 2.0), (KeyCode.VcW, 1.9), (KeyCode.VcY, 1.9), (KeyCode.VcB, 1.7),
        (KeyCode.VcLeftControl, 1.6), (KeyCode.VcV, 1.5), (KeyCode.VcK, 1.3), (KeyCode.VcPeriod, 1.4), (KeyCode.VcComma, 1.2),
        (KeyCode.VcRightShift, 1.1), (KeyCode.VcLeftAlt, 1.0), (KeyCode.VcTab, 1.0), (KeyCode.VcX, 0.9), (KeyCode.VcLeftMeta, 0.8),
        (KeyCode.VcUp, 0.8), (KeyCode.VcDown, 0.8), (KeyCode.VcEscape, 0.8), (KeyCode.VcLeft, 0.7), (KeyCode.VcRight, 0.7),
        (KeyCode.VcJ, 0.7), (KeyCode.VcDelete, 0.6), (KeyCode.VcSemicolon, 0.6), (KeyCode.VcQuote, 0.5), (KeyCode.VcQ, 0.6),
        (KeyCode.VcZ, 0.6), (KeyCode.VcSlash, 0.5), (KeyCode.VcMinus, 0.5), (KeyCode.VcHome, 0.4), (KeyCode.VcEnd, 0.3),
        (KeyCode.VcF5, 0.3), (KeyCode.VcF12, 0.25), (KeyCode.Vc1, 0.7), (KeyCode.Vc2, 0.6), (KeyCode.Vc3, 0.5),
        (KeyCode.Vc4, 0.35), (KeyCode.Vc5, 0.35), (KeyCode.Vc6, 0.3), (KeyCode.Vc7, 0.3), (KeyCode.Vc0, 0.3),
        (KeyCode.VcBackQuote, 0.25), (KeyCode.VcPageUp, 0.3), (KeyCode.VcPageDown, 0.3), (KeyCode.VcContextMenu, 0.1),
    ];

    static readonly (MouseButton Button, double Weight)[] ButtonWeights =
    [
        (MouseButton.Button1, 72.0), (MouseButton.Button2, 20.5), (MouseButton.Button3, 4.8), (MouseButton.Button4, 1.5), (MouseButton.Button5, 1.2),
    ];

    static readonly (KeyCode Key, int Mods, double Weight)[] ComboWeights =
    [
        (KeyCode.VcC, StorageService.ModCtrl, 22.0),
        (KeyCode.VcV, StorageService.ModCtrl, 18.0),
        (KeyCode.VcZ, StorageService.ModCtrl, 9.0),
        (KeyCode.VcA, StorageService.ModCtrl, 8.0),
        (KeyCode.VcS, StorageService.ModCtrl, 6.0),
        (KeyCode.VcX, StorageService.ModCtrl, 5.5),
        (KeyCode.VcF, StorageService.ModCtrl, 5.0),
        (KeyCode.VcTab, StorageService.ModAlt, 4.5),
        (KeyCode.VcZ, StorageService.ModCtrl | StorageService.ModShift, 2.0),
    ];

    public event Action? DataChanged;

    public void RaiseDataChanged() => DataChanged?.Invoke();

    public Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default)
        => Task.FromResult(Build(range, Math.Clamp(idleGapMinutes, 1, 120)));

    public Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default)
        => Task.FromResult(new StorageInfo(1_936_384, 142_861, 63_402, DateTime.Today.AddDays(-41)));

    public Task ClearAllAsync(CancellationToken ct = default)
    {
        DataChanged?.Invoke();
        return Task.CompletedTask;
    }

    public Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default)
    {
        StatsSnapshot snap = Build(query.StartLocal, query.EndLocalExclusive, RangeKind.Custom, query.StartLocal.ToString("yyyy-MM-dd"), 5);
        bool includeKeys = query.IncludeKeys && query.Kind is EventFilterKind.All or EventFilterKind.Key;
        bool includeButtons = query.IncludeButtons && query.Kind is EventFilterKind.All or EventFilterKind.Mouse;
        bool includeWheel = query.IncludeWheel && query.Kind is EventFilterKind.All or EventFilterKind.Wheel;
        if (includeKeys && query.KeyCodes is { Count: 0 }) includeKeys = false;
        if (includeButtons && query.Buttons is { Count: 0 }) includeButtons = false;

        int pageSize = Math.Clamp(query.PageSize, 1, 500);
        int pageIndex = Math.Max(0, query.PageIndex);
        long keyTotal = snap.KeyPresses;
        long mouseTotal = snap.MouseClicks;
        long wheelTotal = snap.WheelEvents + snap.WheelHorizontalEvents;
        if (!includeKeys && !includeButtons && !includeWheel)
            return Task.FromResult(new EventPage([], 0, pageIndex, pageSize, keyTotal, mouseTotal, wheelTotal));

        DateTime now = DateTime.Now;
        DateTime cursor = query.EndLocalExclusive < now ? query.EndLocalExclusive.AddSeconds(-1) : now;
        if (cursor < query.StartLocal) cursor = query.StartLocal;
        DateTime anchor = query.NotAfterLocal is { } na ? TimeUtil.FromUnixMs(TimeUtil.ToUnixMs(na) / 1000 * 1000) : cursor;

        Random rng = new(20250607);
        List<InputEventItem> matched = [];
        DateTime stamp = cursor;
        int attempts = 0;
        while (stamp >= query.StartLocal && attempts < 1600)
        {
            attempts++;
            double r = rng.NextDouble();
            if (r < 0.6)
            {
                KeyCode key = PickWeighted(KeyWeights, rng, w => w.Weight).Key;
                double m = rng.NextDouble();
                string detail = m switch
                {
                    < 0.54 => "按下",
                    < 0.72 => "按下 · Ctrl",
                    < 0.84 => "按下 · Shift",
                    < 0.9 => "按下 · Ctrl + Shift",
                    < 0.95 => "按下 · Alt",
                    _ => "释放",
                };
                if (includeKeys && (query.KeyCodes is null || query.KeyCodes.Contains(key)) && stamp <= anchor)
                    matched.Add(new InputEventItem(stamp, InputEventKind.Key, KeyCatalogName(key), detail));
            }
            else if (r < 0.89)
            {
                MouseButton button = PickWeighted(ButtonWeights, rng, w => w.Weight).Button;
                int x = 240 + rng.Next(1500);
                int y = 120 + rng.Next(820);
                string action = rng.NextDouble() < 0.5 ? "按下" : "释放";
                if (includeButtons && (query.Buttons is null || query.Buttons.Contains(button)) && stamp <= anchor)
                    matched.Add(new InputEventItem(stamp, InputEventKind.Mouse, ButtonTitle(button), $"{action} · ({x}, {y})"));
            }
            else
            {
                double u = rng.NextDouble();
                int steps = u < 0.55 ? 1 : u < 0.8 ? 2 : u < 0.92 ? 3 : rng.Next(4, 7);
                int x = 240 + rng.Next(1500);
                int y = 120 + rng.Next(820);
                bool horizontal = rng.NextDouble() < 0.07;
                if (includeWheel && stamp <= anchor)
                {
                    if (horizontal)
                    {
                        bool right = rng.NextDouble() < 0.5;
                        matched.Add(new InputEventItem(stamp, InputEventKind.Wheel, "横向滚轮", $"{(right ? "向右" : "向左")}滚动 {steps} 格 · ({x}, {y})"));
                    }
                    else
                    {
                        bool up = rng.NextDouble() < 0.56;
                        matched.Add(new InputEventItem(stamp, InputEventKind.Wheel, "滚轮", $"{(up ? "向上" : "向下")}滚动 {steps} 格 · ({x}, {y})"));
                    }
                }
            }
            stamp = stamp.AddSeconds(-(2.5 + rng.NextDouble() * 26));
        }

        int total = matched.Count;
        int pageCount = Math.Max(1, (int)Math.Ceiling((double)total / pageSize));
        if (pageIndex >= pageCount) pageIndex = pageCount - 1;
        if (pageIndex < 0) pageIndex = 0;
        List<InputEventItem> items = pageIndex * pageSize >= total
            ? []
            : matched.GetRange(pageIndex * pageSize, Math.Min(pageSize, total - pageIndex * pageSize));
        return Task.FromResult(new EventPage(items, total, pageIndex, pageSize, keyTotal, mouseTotal, wheelTotal));
    }

    static StatsSnapshot Build(RangeSelection range, int idleGapMinutes) => Build(range.StartLocal, range.EndLocalExclusive, range.Kind, range.Label, idleGapMinutes);

    static StatsSnapshot Build(DateTime startLocal, DateTime endLocalExclusive, RangeKind kind, string label, int idleGapMinutes)
    {
        RangeSelection range = new(startLocal, endLocalExclusive, kind, label);
        DateTime now = DateTime.Now;
        int days = range.Days;
        DateOnly first = DateOnly.FromDateTime(range.StartLocal);
        DateOnly today = DateOnly.FromDateTime(now);

        double[] dayKeyValues = new double[days];
        double[] dayClickValues = new double[days];
        double activeSum = 0;

        for (int i = 0; i < days; i++)
        {
            DateOnly d = first.AddDays(i);
            if (d > today) continue;
            double factor = d.DayOfWeek switch
            {
                DayOfWeek.Saturday => 0.68,
                DayOfWeek.Sunday => 0.5,
                DayOfWeek.Monday => 0.92,
                DayOfWeek.Friday => 0.94,
                _ => 1.0,
            };
            factor *= 0.94 + 0.12 * Jitter(d.DayNumber, 1);
            double frac = 1.0;
            if (d == today)
            {
                double elapsed = (now - now.Date).TotalMinutes / 1440.0;
                frac = Math.Max(0.58, elapsed);
            }
            dayKeyValues[i] = 7450 * factor * (0.92 + 0.16 * Jitter(d.DayNumber, 2)) * frac;
            dayClickValues[i] = 3350 * factor * (0.9 + 0.2 * Jitter(d.DayNumber, 3)) * frac;
            activeSum += 448 * factor * frac;
        }

        double keySum = dayKeyValues.Sum();
        double clickSum = dayClickValues.Sum();
        long keyPresses = (long)Math.Round(keySum);
        long mouseClicks = (long)Math.Round(clickSum);

        // 按键分布
        double[] rawKeys = new double[KeyWeights.Length];
        double rawKeySum = 0;
        for (int i = 0; i < KeyWeights.Length; i++)
        {
            rawKeys[i] = KeyWeights[i].Weight * (0.86 + 0.28 * Jitter(i + 11, 5));
            rawKeySum += rawKeys[i];
        }
        List<KeyCount> keys = new(KeyWeights.Length);
        long allocated = 0;
        for (int i = 0; i < KeyWeights.Length; i++)
        {
            long count = (long)Math.Round(keyPresses * rawKeys[i] / rawKeySum);
            allocated += count;
            keys.Add(new KeyCount(KeyWeights[i].Key, count));
        }
        if (keys.Count > 0) keys[0] = keys[0] with { Count = keys[0].Count + (keyPresses - allocated) };
        keys = keys.Where(k => k.Count > 0).OrderByDescending(k => k.Count).ToList();

        // 组合键排行
        double comboWeightSum = 0;
        for (int i = 0; i < ComboWeights.Length; i++) comboWeightSum += ComboWeights[i].Weight;
        List<ComboCount> combos = [];
        for (int i = 0; i < ComboWeights.Length; i++)
        {
            double jitter = 0.85 + 0.3 * Jitter(i + 71, 17);
            long count = (long)Math.Round(keyPresses * 0.05 * ComboWeights[i].Weight * jitter / comboWeightSum);
            if (count > 0) combos.Add(new ComboCount(ComboWeights[i].Key, ComboWeights[i].Mods, count));
        }
        combos = combos.OrderByDescending(c => c.Count).ThenBy(c => c.Key).Take(8).ToList();

        // 鼠标按键分布
        List<ButtonCount> buttons = [];
        long clickAllocated = 0;
        for (int i = 0; i < ButtonWeights.Length; i++)
        {
            long count = (long)Math.Round(mouseClicks * ButtonWeights[i].Weight / 100.0);
            clickAllocated += count;
            buttons.Add(new ButtonCount(ButtonWeights[i].Button, count));
        }
        buttons[0] = buttons[0] with { Count = buttons[0].Count + (mouseClicks - clickAllocated) };
        buttons = buttons.Where(b => b.Count > 0).OrderByDescending(b => b.Count).ToList();

        // 小时分布
        double[] hourJitter = new double[24];
        double hourWeightSum = 0;
        for (int h = 0; h < 24; h++)
        {
            hourJitter[h] = HourlyWeights[h] * (0.82 + 0.36 * Jitter(h + 31, 9));
            hourWeightSum += hourJitter[h];
        }
        HourlyBucket[] hourly = new HourlyBucket[24];
        for (int h = 0; h < 24; h++)
        {
            double share = hourJitter[h] / hourWeightSum;
            hourly[h] = new HourlyBucket(h, (long)Math.Round(keyPresses * share), (long)Math.Round(mouseClicks * share * 0.97));
        }

        long wheelSteps = (long)Math.Round(mouseClicks * 0.165);
        long wheelUp = (long)Math.Round(wheelSteps * 0.56);
        long wheelDown = wheelSteps - wheelUp;
        long wheelEvents = (long)Math.Round(wheelSteps * 0.84);
        long wheelHSteps = (long)Math.Round(wheelSteps * 0.055);
        long wheelHEvents = (long)Math.Round(wheelHSteps * 0.72);
        double movePx = mouseClicks * 1352.0 * (0.9 + 0.2 * Jitter(first.DayNumber + 3, 12));

        // 每日（含滚轮与移动距离）
        List<DailyBucket> daily = new(days);
        double clickSumSafe = clickSum > 0 ? clickSum : 1;
        double keySumSafe = keySum > 0 ? keySum : 1;
        for (int i = 0; i < days; i++)
        {
            DateOnly d = first.AddDays(i);
            double dayShare = dayClickValues[i] / clickSumSafe;
            double keyShare = dayKeyValues[i] / keySumSafe;
            long dayUp = (long)Math.Round(wheelUp * dayShare);
            long dayDown = (long)Math.Round(wheelDown * dayShare);
            daily.Add(new DailyBucket(d,
                (long)Math.Round(dayKeyValues[i]),
                (long)Math.Round(dayClickValues[i]),
                dayUp,
                dayDown,
                (long)Math.Round(wheelHSteps * dayShare),
                movePx * (0.6 * dayShare + 0.4 * keyShare)));
        }

        // 最近事件时间
        DateTime lastCursor = endLocalExclusive < now ? endLocalExclusive.AddSeconds(-1) : now;
        if (lastCursor < startLocal) lastCursor = startLocal;
        DateTime? lastEvent = null;
        if (keyPresses > 0)
        {
            DateTime t = lastCursor.AddSeconds(-Jitter(first.DayNumber, 23) * 40);
            lastEvent = t < startLocal ? startLocal : t;
        }

        // 上一周期（确定性近似）
        double prevFactor = 0.9 + 0.16 * Jitter(first.DayNumber - days, 41);
        long prevKeys = (long)Math.Round(keyPresses * prevFactor);
        long prevClicks = (long)Math.Round(mouseClicks * prevFactor * (0.95 + 0.1 * Jitter(first.DayNumber - days, 42)));
        long prevWheel = (long)Math.Round(prevClicks * 0.165);
        double prevMove = prevClicks * 1352.0 * (0.9 + 0.2 * Jitter(first.DayNumber - days + 3, 43));
        long prevActive = (long)Math.Round(activeSum * prevFactor);
        string prevLabel = kind switch
        {
            RangeKind.Today => "昨日",
            RangeKind.Yesterday => "前日",
            RangeKind.Last7Days => "前 7 天",
            RangeKind.Last30Days => "前 30 天",
            RangeKind.ThisMonth => $"前 {range.Days} 天",
            _ => range.IsSingleDay ? "前一日" : $"前 {range.Days} 天",
        };

        return new StatsSnapshot
        {
            StartLocal = range.StartLocal,
            EndLocalExclusive = range.EndLocalExclusive,
            Label = label,
            KeyPresses = keyPresses,
            Keys = keys,
            MouseClicks = mouseClicks,
            Buttons = buttons,
            WheelUp = wheelUp,
            WheelDown = wheelDown,
            WheelEvents = wheelEvents,
            WheelHorizontalSteps = wheelHSteps,
            WheelHorizontalEvents = wheelHEvents,
            MoveDistancePx = movePx,
            ActiveMinutes = (long)Math.Round(activeSum),
            Hourly = hourly,
            Daily = daily,
            Combos = combos,
            LastEventLocal = lastEvent,
            Previous = new PeriodTotals(prevKeys, prevClicks, prevWheel, prevMove, prevActive),
            PreviousLabel = prevLabel,
            StreakDays = 11,
            IdleGapMinutes = idleGapMinutes,
        };
    }

    static string ButtonTitle(MouseButton button) => button switch
    {
        MouseButton.Button1 => "鼠标左键",
        MouseButton.Button2 => "鼠标右键",
        MouseButton.Button3 => "鼠标中键",
        MouseButton.Button4 => "鼠标侧键 1",
        MouseButton.Button5 => "鼠标侧键 2",
        _ => "鼠标",
    };

    static string KeyCatalogName(KeyCode key) => Native.KeyCatalog.GetKeyName(key);

    static double Jitter(int a, int b)
    {
        uint h = unchecked((uint)(a * 374761393 + b * 668265263));
        h = unchecked((h ^ (h >> 13)) * 1274126177u);
        h ^= h >> 16;
        return (h % 1000) / 1000.0;
    }

    static T PickWeighted<T>(T[] items, Random rng, Func<T, double> weight)
    {
        double total = 0;
        for (int i = 0; i < items.Length; i++) total += weight(items[i]);
        double r = rng.NextDouble() * total;
        double acc = 0;
        for (int i = 0; i < items.Length; i++)
        {
            acc += weight(items[i]);
            if (r <= acc) return items[i];
        }
        return items[^1];
    }
}
