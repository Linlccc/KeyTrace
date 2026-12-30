namespace KeyTrace.Services;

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
        (KeyCode.VcC, KeyMods.Ctrl, 22.0),
        (KeyCode.VcV, KeyMods.Ctrl, 18.0),
        (KeyCode.VcZ, KeyMods.Ctrl, 9.0),
        (KeyCode.VcA, KeyMods.Ctrl, 8.0),
        (KeyCode.VcS, KeyMods.Ctrl, 6.0),
        (KeyCode.VcX, KeyMods.Ctrl, 5.5),
        (KeyCode.VcF, KeyMods.Ctrl, 5.0),
        (KeyCode.VcTab, KeyMods.Alt, 4.5),
        (KeyCode.VcZ, KeyMods.Ctrl | KeyMods.Shift, 2.0),
    ];

    public event Action? DataChanged;

    public event Action? HistoryChanged;

    public void RaiseDataChanged() => DataChanged?.Invoke();

    public Task<StatsSnapshot> QueryAsync(RangeSelection range, int idleGapMinutes = 5, CancellationToken ct = default)
        => Task.FromResult(Build(range, Math.Clamp(idleGapMinutes, 1, 120)));

    public Task<StorageInfo> GetStorageInfoAsync(CancellationToken ct = default)
        => Task.FromResult(new StorageInfo(1_936_384, 142_861, 63_402, DateTime.Today.AddDays(-41)));

    public Task ClearAllAsync(CancellationToken ct = default)
    {
        HistoryChanged?.Invoke();
        DataChanged?.Invoke();
        return Task.CompletedTask;
    }

    public Task<CareerHistory> QueryCareerAsync(DateOnly today, CancellationToken ct = default)
    {
        DateTime end = today.ToDateTime(TimeOnly.MinValue);
        StatsSnapshot snap = Build(new RangeSelection(end.AddDays(-41), end, RangeKind.Custom, ""), 5);
        return Task.FromResult(new CareerHistory(
            [.. snap.Daily.Select(d => new DayTotals(d.Date, new TodayCounters(d.Keys, d.Clicks, d.WheelSteps, d.MoveDistancePx)))],
            [.. snap.Keys.Select(k => k.Key)]));
    }

    public Task<EventPage> QueryEventsAsync(EventQuery query, CancellationToken ct = default)
    {
        StatsSnapshot snap = Build(query.StartLocal, query.EndLocalExclusive, RangeKind.Custom, query.StartLocal.ToString("yyyy-MM-dd"), 5);
        int pageSize = Math.Clamp(query.PageSize, 1, 500);
        int pageIndex = Math.Max(0, query.PageIndex);
        long keyTotal = snap.KeyPresses;
        long mouseTotal = snap.MouseClicks;
        long wheelTotal = snap.WheelEvents + snap.WheelHorizontalEvents;
        if (!query.WantsKeys && !query.WantsButtons && !query.WantsWheel)
            return Task.FromResult(new EventPage([], 0, pageIndex, pageSize, keyTotal, mouseTotal, wheelTotal));

        DateTime now = DateTime.Now;
        DateTime cursor = query.EndLocalExclusive < now ? query.EndLocalExclusive.AddSeconds(-1) : now;
        if (cursor < query.StartLocal) cursor = query.StartLocal;
        DateTime anchor = query.NotAfterLocal is { } na ? TimeUtil.FromUnixMs(TimeUtil.ToUnixMs(na) / 1000 * 1000) : cursor;

        Random rng = new(20250607);
        List<RecordedEvent> matched = [];
        DateTime stamp = cursor;
        int attempts = 0;
        while (stamp >= query.StartLocal && attempts < 1600)
        {
            attempts++;
            double r = rng.NextDouble();
            RecordedEvent item;
            bool wanted;
            if (r < 0.6)
            {
                KeyCode key = PickWeighted(KeyWeights, rng, w => w.Weight).Key;
                double m = rng.NextDouble();
                int mods = m switch
                {
                    < 0.54 => 0,
                    < 0.72 => KeyMods.Ctrl,
                    < 0.84 => KeyMods.Shift,
                    < 0.9 => KeyMods.Ctrl | KeyMods.Shift,
                    < 0.95 => KeyMods.Alt,
                    _ => 0,
                };
                item = new RecordedKey(stamp, key, Pressed: m < 0.95, KeyMods.IsModifierKey(key) ? 0 : mods);
                wanted = query.WantsKeys && (query.KeyCodes is null || query.KeyCodes.Contains(key));
            }
            else if (r < 0.89)
            {
                MouseButton button = PickWeighted(ButtonWeights, rng, w => w.Weight).Button;
                item = new RecordedButton(stamp, button, rng.NextDouble() < 0.5, 240 + rng.Next(1500), 120 + rng.Next(820));
                wanted = query.WantsButtons && (query.Buttons is null || query.Buttons.Contains(button));
            }
            else
            {
                double u = rng.NextDouble();
                int steps = u < 0.55 ? 1 : u < 0.8 ? 2 : u < 0.92 ? 3 : rng.Next(4, 7);
                if (rng.NextDouble() < 0.44) steps = -steps;
                item = new RecordedWheel(stamp, rng.NextDouble() < 0.07, steps, 240 + rng.Next(1500), 120 + rng.Next(820));
                wanted = query.WantsWheel;
            }
            if (wanted && stamp <= anchor) matched.Add(item);
            stamp = stamp.AddSeconds(-(2.5 + rng.NextDouble() * 26));
        }

        int total = matched.Count;
        pageIndex = Math.Clamp(pageIndex, 0, Math.Max(0, (total - 1) / pageSize));
        List<RecordedEvent> items = [.. matched.Skip(pageIndex * pageSize).Take(pageSize)];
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
            PreviousLabel = range.PreviousLabel,
            StreakDays = 42,
            IdleGapMinutes = idleGapMinutes,
        };
    }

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
