using KeyTrace.Models;
using KeyTrace.Native;
using KeyTrace.Services;
using Microsoft.Data.Sqlite;
using SharpHook.Data;
using Xunit;

namespace KeyTrace.Tests;

public sealed class StorageServiceTests : IDisposable
{
    readonly string _dir;
    readonly string _dbPath;
    readonly DateTime _day = DateTime.Today;

    public StorageServiceTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "KeyTraceTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        _dbPath = Path.Combine(_dir, "stats.db");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    long At(int hour, int minute, int second = 0) => TimeUtil.ToUnixMs(_day.AddHours(hour).AddMinutes(minute).AddSeconds(second));

    RangeSelection TodayRange() => RangeSelection.Create(RangeKind.Today, DateTime.Now);

    EventQuery TodayQuery(int pageSize = 50, int pageIndex = 0) => new()
    {
        StartLocal = _day,
        EndLocalExclusive = _day.AddDays(1),
        PageSize = pageSize,
        PageIndex = pageIndex,
    };

    static KeyEventRecord Key(long timeMs, RecordType type, KeyCode code, EventMask mask = 0)
        => new(timeMs, type, code, (int)mask);

    static MouseEventRecord Mouse(long timeMs, RecordType type, MouseButton button, int x, int y, int delta = 0)
        => new(timeMs, type, button, x, y, delta);

    async Task<StorageService> SeedSampleAsync()
    {
        StorageService storage = new(_dbPath);
        List<KeyEventRecord> keys =
        [
            Key(At(10, 0, 10), RecordType.Pressed, KeyCode.VcA, EventMask.LeftShift),
            Key(At(10, 0, 20), RecordType.Pressed, KeyCode.VcA),
            Key(At(10, 0, 25), RecordType.Released, KeyCode.VcA),
            Key(At(10, 1, 0), RecordType.Pressed, KeyCode.VcB, EventMask.LeftCtrl | EventMask.LeftAlt),
            Key(At(10, 1, 5), RecordType.Pressed, KeyCode.VcLeftShift, EventMask.LeftShift),
            Key(At(10, 1, 6), RecordType.Released, KeyCode.VcLeftShift),
            Key(At(10, 20, 0), RecordType.Pressed, KeyCode.VcC),
        ];
        List<MouseEventRecord> mouse =
        [
            Mouse(At(10, 0, 30), RecordType.Pressed, MouseButton.Button1, 100, 200),
            Mouse(At(10, 0, 31), RecordType.Released, MouseButton.Button1, 100, 200),
            Mouse(At(10, 2, 0), RecordType.Pressed, MouseButton.Button2, 300, 400),
            Mouse(At(10, 2, 5), RecordType.Wheel, MouseButton.Button1, 120, 220, 3),
            Mouse(At(10, 2, 6), RecordType.Wheel, MouseButton.Button1, 120, 220, -2),
            Mouse(At(10, 2, 7), RecordType.HorizontalWheel, MouseButton.Button1, 130, 230, -1),
            Mouse(At(10, 2, 8), RecordType.HorizontalWheel, MouseButton.Button1, 130, 230, 2),
        ];
        List<MovementBucket> movement =
        [
            new(At(10, 3, 0), 150.5, 10),
            new(At(10, 20, 30), 49.5, 5),
        ];
        await storage.SaveBatchAsync(keys, mouse, movement);
        return storage;
    }

    // ---------- 聚合与快照 ----------

    [Fact]
    public async Task QueryAsync_AggregatesAllMetrics()
    {
        StorageService storage = await SeedSampleAsync();
        StatsSnapshot snap = await storage.QueryAsync(TodayRange());

        Assert.Equal(5, snap.KeyPresses);
        Assert.Equal(4, snap.Keys.Count);
        Assert.Equal(2, snap.Keys.Single(k => k.Key == KeyCode.VcA).Count);
        Assert.Equal(1, snap.Keys.Single(k => k.Key == KeyCode.VcB).Count);
        Assert.Equal(1, snap.Keys.Single(k => k.Key == KeyCode.VcLeftShift).Count);
        Assert.Equal(1, snap.Keys.Single(k => k.Key == KeyCode.VcC).Count);
        Assert.Equal(KeyCode.VcA, snap.TopKey!.Key);

        Assert.Equal(2, snap.MouseClicks);
        Assert.Equal(1, snap.ButtonClicks(MouseButton.Button1));
        Assert.Equal(1, snap.ButtonClicks(MouseButton.Button2));
        Assert.Equal(0, snap.ButtonClicks(MouseButton.Button3));

        Assert.Equal(3, snap.WheelUp);
        Assert.Equal(2, snap.WheelDown);
        Assert.Equal(5, snap.WheelSteps);
        Assert.Equal(2, snap.WheelEvents);
        Assert.Equal(3, snap.WheelHorizontalSteps);
        Assert.Equal(2, snap.WheelHorizontalEvents);
        Assert.Equal(200.0, snap.MoveDistancePx, 6);
        Assert.Equal(5, snap.ActiveMinutes);

        Assert.Equal(5, snap.Hourly[10].Keys);
        Assert.Equal(2, snap.Hourly[10].Clicks);
        Assert.Equal(0, snap.Hourly[9].Total);

        Assert.Single(snap.Daily);
        DailyBucket day = snap.Daily[0];
        Assert.Equal(DateOnly.FromDateTime(_day), day.Date);
        Assert.Equal(5, day.Keys);
        Assert.Equal(2, day.Clicks);
        Assert.Equal(3, day.WheelUp);
        Assert.Equal(2, day.WheelDown);
        Assert.Equal(5, day.WheelSteps);
        Assert.Equal(3, day.WheelHorizontalSteps);
        Assert.Equal(200.0, day.MoveDistancePx, 6);

        Assert.Equal(2, snap.Combos.Count);
        Assert.Equal(1, snap.Combos.Single(c => c.Key == KeyCode.VcA && c.Mods == KeyMods.Shift).Count);
        Assert.Equal(1, snap.Combos.Single(c => c.Key == KeyCode.VcB && c.Mods == (KeyMods.Ctrl | KeyMods.Alt)).Count);
        Assert.DoesNotContain(snap.Combos, c => c.Key == KeyCode.VcLeftShift);

        Assert.Equal(_day.AddHours(10).AddMinutes(20), snap.LastEventLocal);
        Assert.NotNull(snap.Previous);
        Assert.Equal(0, snap.Previous!.KeyPresses);
        Assert.Equal("昨日", snap.PreviousLabel);
        Assert.Equal(1, snap.StreakDays);
        Assert.Equal(5, snap.IdleGapMinutes);
        Assert.Equal("今天", snap.Label);
    }

    [Fact]
    public async Task QueryAsync_IdleThresholdChangesActiveMinutes()
    {
        StorageService storage = await SeedSampleAsync();
        StatsSnapshot wide = await storage.QueryAsync(TodayRange(), idleGapMinutes: 30);
        Assert.Equal(21, wide.ActiveMinutes);
        Assert.Equal(30, wide.IdleGapMinutes);
    }

    [Fact]
    public async Task QueryAsync_ComparesPreviousPeriodAndComputesStreak()
    {
        StorageService storage = new(_dbPath);
        long yesterday = TimeUtil.ToUnixMs(_day.AddDays(-1).AddHours(9));
        long today = TimeUtil.ToUnixMs(_day.AddHours(10));
        await storage.SaveBatchAsync(
            [Key(yesterday, RecordType.Pressed, KeyCode.VcD), Key(today, RecordType.Pressed, KeyCode.VcE)],
            [], []);

        StatsSnapshot snap = await storage.QueryAsync(TodayRange());
        Assert.Equal(1, snap.KeyPresses);
        Assert.NotNull(snap.Previous);
        Assert.Equal(1, snap.Previous!.KeyPresses);
        Assert.Equal(0, snap.Previous.MouseClicks);
        Assert.Equal(1, snap.Previous.ActiveMinutes);
        Assert.Equal(2, snap.StreakDays);
    }

    [Fact]
    public async Task QueryAsync_EmptyRange_ReturnsZeroSnapshot()
    {
        StorageService storage = new(_dbPath);
        RangeSelection range = RangeSelection.Create(RangeKind.Last7Days, DateTime.Now);
        StatsSnapshot snap = await storage.QueryAsync(range);
        Assert.Equal(0, snap.KeyPresses);
        Assert.Equal(0, snap.MouseClicks);
        Assert.Equal(0, snap.ActiveMinutes);
        Assert.Equal(7, snap.Daily.Count);
        Assert.Equal(24, snap.Hourly.Count);
        Assert.Empty(snap.Keys);
        Assert.Null(snap.LastEventLocal);
        Assert.Equal(0, snap.StreakDays);
        Assert.NotNull(snap.Previous);
    }

    [Fact]
    public async Task Constructor_BackfillsRollupsFromLegacyRawEvents()
    {
        StorageService storage = await SeedSampleAsync();
        StatsSnapshot before = await storage.QueryAsync(TodayRange());

        SqliteConnection.ClearAllPools();
        MakeLegacy(_dbPath);

        StorageService upgraded = new(_dbPath);
        StatsSnapshot after = await upgraded.QueryAsync(TodayRange());
        Assert.Equal(before.KeyPresses, after.KeyPresses);
        Assert.Equal(before.MouseClicks, after.MouseClicks);
        Assert.Equal(before.WheelUp, after.WheelUp);
        Assert.Equal(before.WheelDown, after.WheelDown);
        Assert.Equal(before.WheelHorizontalSteps, after.WheelHorizontalSteps);
        Assert.Equal(before.WheelHorizontalEvents, after.WheelHorizontalEvents);
        Assert.Equal(before.MoveDistancePx, after.MoveDistancePx, 6);
        Assert.Equal(before.Combos.Count, after.Combos.Count);
    }

    // ---------- 活跃时长 ----------

    [Fact]
    public void ComputeActiveMinutes_HandlesSessionsAndGaps()
    {
        const long m = 60000;
        Assert.Equal(0, StorageService.ComputeActiveMinutes([], 5));
        Assert.Equal(1, StorageService.ComputeActiveMinutes([0], 5));
        Assert.Equal(3, StorageService.ComputeActiveMinutes([0, m, 2 * m], 5));
        // 间隔恰好等于阈值视为同一时段，包含首尾分钟
        Assert.Equal(6, StorageService.ComputeActiveMinutes([0, 5 * m], 5));
        // 超过阈值则拆分为两段，各自计 1 分钟
        Assert.Equal(2, StorageService.ComputeActiveMinutes([0, 6 * m], 5));
        // 三段独立会话
        Assert.Equal(6, StorageService.ComputeActiveMinutes([0, m, 10 * m, 12 * m, 30 * m], 5));
        // 阈值小于 1 时按 1 分钟处理
        Assert.Equal(2, StorageService.ComputeActiveMinutes([0, m], 0));
        Assert.Equal(2, StorageService.ComputeActiveMinutes([0, 2 * m], 0));
    }

    // ---------- 清理与空间回收 ----------

    [Fact]
    public async Task DeleteOlderThanAsync_RemovesRowsAndReturnsTotalCount()
    {
        StorageService storage = new(_dbPath);
        DateTime oldDay = _day.AddDays(-10);
        long oldMs = TimeUtil.ToUnixMs(oldDay.AddHours(10));
        long recentMs = TimeUtil.ToUnixMs(_day.AddHours(9));
        await storage.SaveBatchAsync(
            [Key(oldMs, RecordType.Pressed, KeyCode.VcA), Key(recentMs, RecordType.Pressed, KeyCode.VcA)],
            [Mouse(oldMs, RecordType.Pressed, MouseButton.Button1, 1, 2), Mouse(recentMs, RecordType.Pressed, MouseButton.Button1, 1, 2)],
            [new(oldMs, 100, 3), new(recentMs, 50, 2)]);

        int changed = 0;
        storage.DataChanged += () => changed++;

        long cutoff = TimeUtil.ToUnixMs(_day.AddDays(-5));
        // 旧数据分布在 7 张表中：key_events/mouse_events/mouse_movement/minute_stats/key_minute/button_minute
        int removed = await storage.DeleteOlderThanAsync(cutoff);
        Assert.Equal(6, removed);
        Assert.Equal(1, changed);

        StatsSnapshot today = await storage.QueryAsync(TodayRange());
        Assert.Equal(1, today.KeyPresses);
        Assert.Equal(1, today.MouseClicks);
        Assert.Equal(50.0, today.MoveDistancePx, 6);

        StatsSnapshot old = await storage.QueryAsync(RangeSelection.Create(RangeKind.Custom, DateTime.Now, oldDay, oldDay));
        Assert.Equal(0, old.KeyPresses);
        Assert.Equal(0, old.MouseClicks);

        StorageInfo info = await storage.GetStorageInfoAsync();
        Assert.Equal(1, info.KeyEvents);
        Assert.Equal(1, info.MouseEvents);

        int removedAgain = await storage.DeleteOlderThanAsync(cutoff);
        Assert.Equal(0, removedAgain);
        Assert.Equal(1, changed);

        SqliteConnection.ClearAllPools();
        using SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = _dbPath, Pooling = false }.ToString());
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA freelist_count;";
        Assert.Equal(0L, Convert.ToInt64(cmd.ExecuteScalar()));
    }

    [Fact]
    public async Task DeleteOlderThanAsync_VacuumsFreedPages()
    {
        StorageService storage = new(_dbPath);
        long oldMs = TimeUtil.ToUnixMs(_day.AddDays(-30).AddHours(10));
        List<KeyEventRecord> oldKeys = [];
        for (int i = 0; i < 600; i++)
            oldKeys.Add(Key(oldMs + i * 1000, RecordType.Pressed, KeyCode.VcA));
        await storage.SaveBatchAsync(oldKeys, [], []);

        int removed = await storage.DeleteOlderThanAsync(TimeUtil.ToUnixMs(_day.AddDays(-1)));
        Assert.True(removed > 600);

        SqliteConnection.ClearAllPools();
        using SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = _dbPath, Pooling = false }.ToString());
        conn.Open();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA freelist_count;";
        Assert.Equal(0L, Convert.ToInt64(cmd.ExecuteScalar()));
    }

    [Fact]
    public async Task ClearAllAsync_RemovesEverythingAndRaisesDataChanged()
    {
        StorageService storage = await SeedSampleAsync();
        int changed = 0;
        storage.DataChanged += () => changed++;
        await storage.ClearAllAsync();

        Assert.Equal(1, changed);
        StorageInfo info = await storage.GetStorageInfoAsync();
        Assert.Equal(0, info.KeyEvents);
        Assert.Equal(0, info.MouseEvents);
        Assert.Null(info.OldestLocal);

        StatsSnapshot snap = await storage.QueryAsync(TodayRange());
        Assert.Equal(0, snap.KeyPresses);
        Assert.Equal(0, snap.MouseClicks);
        Assert.Equal(0, snap.WheelSteps);
        Assert.Equal(0, snap.ActiveMinutes);
        Assert.Empty(snap.Combos);
        Assert.Null(snap.LastEventLocal);
    }

    // ---------- 备份与恢复 ----------

    [Fact]
    public async Task BackupAndRestore_RoundTripsAllData()
    {
        StorageService storage = await SeedSampleAsync();
        StatsSnapshot before = await storage.QueryAsync(TodayRange());
        StorageInfo infoBefore = await storage.GetStorageInfoAsync();
        EventPage eventsBefore = await storage.QueryEventsAsync(TodayQuery());

        string backupPath = Path.Combine(_dir, "backup", "snapshot.db");
        await storage.BackupToAsync(backupPath);
        Assert.True(File.Exists(backupPath));
        Assert.False(File.Exists(backupPath + "-wal"));
        Assert.False(File.Exists(backupPath + "-shm"));

        await storage.ClearAllAsync();
        Assert.Equal(0, (await storage.QueryAsync(TodayRange())).KeyPresses);

        int changed = 0;
        storage.DataChanged += () => changed++;
        await storage.RestoreFromAsync(backupPath);
        Assert.Equal(1, changed);

        StatsSnapshot after = await storage.QueryAsync(TodayRange());
        Assert.Equal(before.KeyPresses, after.KeyPresses);
        Assert.Equal(before.MouseClicks, after.MouseClicks);
        Assert.Equal(before.WheelUp, after.WheelUp);
        Assert.Equal(before.WheelDown, after.WheelDown);
        Assert.Equal(before.WheelHorizontalSteps, after.WheelHorizontalSteps);
        Assert.Equal(before.WheelHorizontalEvents, after.WheelHorizontalEvents);
        Assert.Equal(before.MoveDistancePx, after.MoveDistancePx, 6);
        Assert.Equal(before.Combos.Count, after.Combos.Count);

        StorageInfo infoAfter = await storage.GetStorageInfoAsync();
        Assert.Equal(infoBefore.KeyEvents, infoAfter.KeyEvents);
        Assert.Equal(infoBefore.MouseEvents, infoAfter.MouseEvents);

        EventPage eventsAfter = await storage.QueryEventsAsync(TodayQuery());
        Assert.Equal(eventsBefore.Total, eventsAfter.Total);

        // 再次备份到同一路径会覆盖旧备份
        await storage.SaveBatchAsync([Key(At(11, 0), RecordType.Pressed, KeyCode.VcD)], [], []);
        await storage.BackupToAsync(backupPath);
        await storage.ClearAllAsync();
        await storage.RestoreFromAsync(backupPath);
        Assert.Equal(before.KeyPresses + 1, (await storage.QueryAsync(TodayRange())).KeyPresses);
    }

    [Fact]
    public async Task Backup_NoData_CanStillBeRestored()
    {
        StorageService storage = new(_dbPath);
        string backupPath = Path.Combine(_dir, "empty-backup.db");
        await storage.BackupToAsync(backupPath);
        await storage.SaveBatchAsync([Key(At(10, 0), RecordType.Pressed, KeyCode.VcA)], [], []);
        await storage.RestoreFromAsync(backupPath);
        Assert.Equal(0, (await storage.QueryAsync(TodayRange())).KeyPresses);
    }

    [Fact]
    public async Task RestoreFromAsync_MissingFile_Throws()
    {
        StorageService storage = new(_dbPath);
        await Assert.ThrowsAsync<FileNotFoundException>(() => storage.RestoreFromAsync(Path.Combine(_dir, "missing.db")));
    }

    [Fact]
    public async Task RestoreFromAsync_InvalidFormat_ThrowsAndKeepsCurrentData()
    {
        StorageService storage = new(_dbPath);
        await storage.SaveBatchAsync([Key(At(10, 0), RecordType.Pressed, KeyCode.VcA)], [], []);

        string invalidPath = Path.Combine(_dir, "other.db");
        using (SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = invalidPath, Pooling = false }.ToString()))
        {
            conn.Open();
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE foo (x INTEGER);";
            cmd.ExecuteNonQuery();
        }

        InvalidDataException ex = await Assert.ThrowsAsync<InvalidDataException>(() => storage.RestoreFromAsync(invalidPath));
        Assert.Contains("备份文件格式不正确", ex.Message);
        Assert.Equal(1, (await storage.QueryAsync(TodayRange())).KeyPresses);
    }

    [Fact]
    public async Task RestoreFromAsync_LegacyBackup_RebuildsRollups()
    {
        StorageService storage = new(_dbPath);
        await storage.SaveBatchAsync([Key(At(8, 0), RecordType.Pressed, KeyCode.VcZ)], [], []);

        long keyTime = At(10, 0);
        long mouseTime = At(10, 0, 30);
        string legacyPath = Path.Combine(_dir, "legacy.db");
        using (SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = legacyPath, Pooling = false }.ToString()))
        {
            conn.Open();
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE key_events (id INTEGER PRIMARY KEY AUTOINCREMENT, time INTEGER NOT NULL, type INTEGER NOT NULL, key_code INTEGER NOT NULL, mask INTEGER NOT NULL DEFAULT 0);
                CREATE TABLE mouse_events (id INTEGER PRIMARY KEY AUTOINCREMENT, time INTEGER NOT NULL, type INTEGER NOT NULL, button INTEGER NOT NULL DEFAULT 0, x INTEGER NOT NULL DEFAULT 0, y INTEGER NOT NULL DEFAULT 0, delta INTEGER NOT NULL DEFAULT 0);
                """;
            cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT INTO key_events (time, type, key_code, mask) VALUES ($t, 0, $k, 0)";
            cmd.Parameters.AddWithValue("$t", keyTime);
            cmd.Parameters.AddWithValue("$k", (int)KeyCode.VcA);
            cmd.ExecuteNonQuery();
            cmd.CommandText = "INSERT INTO mouse_events (time, type, button, x, y, delta) VALUES ($t, 0, $b, 10, 20, 0)";
            cmd.Parameters.Clear();
            cmd.Parameters.AddWithValue("$t", mouseTime);
            cmd.Parameters.AddWithValue("$b", (int)MouseButton.Button1);
            cmd.ExecuteNonQuery();
        }

        await storage.RestoreFromAsync(legacyPath);

        StatsSnapshot snap = await storage.QueryAsync(TodayRange());
        Assert.Equal(1, snap.KeyPresses);
        Assert.Equal(1, snap.MouseClicks);
        Assert.Equal(KeyCode.VcA, snap.TopKey!.Key);
        Assert.Equal(1, snap.ButtonClicks(MouseButton.Button1));
        Assert.Equal(1, snap.ActiveMinutes);

        EventPage events = await storage.QueryEventsAsync(TodayQuery());
        Assert.Equal(2, events.Total);
    }

    // ---------- 事件分页与筛选 ----------

    [Fact]
    public async Task QueryEvents_AllKinds_OrdersAndPages()
    {
        StorageService storage = await SeedSampleAsync();

        EventPage first = await storage.QueryEventsAsync(TodayQuery(pageSize: 5));
        Assert.Equal(14, first.Total);
        Assert.Equal(3, first.PageCount);
        Assert.Equal(1, first.FirstIndex);
        Assert.Equal(5, first.LastIndex);
        Assert.Equal(0, first.PageIndex);
        Assert.Equal(5, first.Items.Count);
        Assert.Equal(5, first.KeyTotal);
        Assert.Equal(2, first.MouseTotal);
        Assert.Equal(4, first.WheelTotal);

        Assert.IsType<RecordedKey>(first.Items[0]);
        Assert.Equal(KeyCatalog.GetKeyName(KeyCode.VcC), first.Items[0].Title);
        Assert.Equal("按下", first.Items[0].Action);
        Assert.Equal(_day.AddHours(10).AddMinutes(20), first.Items[0].LocalTime);

        Assert.IsType<RecordedWheel>(first.Items[1]);
        Assert.Equal("横向滚轮", first.Items[1].Title);
        Assert.Equal("向右滚动 2 格", first.Items[1].Action);
        Assert.Equal((130, 230), first.Items[1].Position);

        Assert.Equal("横向滚轮", first.Items[2].Title);
        Assert.Equal("向左滚动 1 格", first.Items[2].Action);
        Assert.Equal((130, 230), first.Items[2].Position);

        Assert.Equal("滚轮", first.Items[3].Title);
        Assert.Equal("向下滚动 2 格", first.Items[3].Action);
        Assert.Equal((120, 220), first.Items[3].Position);

        Assert.Equal("滚轮", first.Items[4].Title);
        Assert.Equal("向上滚动 3 格", first.Items[4].Action);
        Assert.Equal((120, 220), first.Items[4].Position);
    }

    [Fact]
    public async Task QueryEvents_PagingClampsOutOfRangeIndexes()
    {
        StorageService storage = await SeedSampleAsync();

        EventPage last = await storage.QueryEventsAsync(TodayQuery(pageSize: 5, pageIndex: 2));
        Assert.Equal(2, last.PageIndex);
        Assert.Equal(4, last.Items.Count);
        Assert.Equal(11, last.FirstIndex);
        Assert.Equal(14, last.LastIndex);
        Assert.Equal(_day.AddHours(10).AddMinutes(0).AddSeconds(30), last.Items[0].LocalTime);
        Assert.IsType<RecordedButton>(last.Items[0]);
        Assert.Equal("鼠标左键", last.Items[0].Title);
        Assert.Equal("按下", last.Items[0].Action);
        Assert.Equal((100, 200), last.Items[0].Position);
        Assert.Equal(_day.AddHours(10).AddMinutes(0).AddSeconds(10), last.Items[3].LocalTime);

        EventPage clampedHigh = await storage.QueryEventsAsync(TodayQuery(pageSize: 5, pageIndex: 99));
        Assert.Equal(2, clampedHigh.PageIndex);
        Assert.Equal(4, clampedHigh.Items.Count);

        EventPage clampedLow = await storage.QueryEventsAsync(TodayQuery(pageSize: 5, pageIndex: -3));
        Assert.Equal(0, clampedLow.PageIndex);
        Assert.Equal(5, clampedLow.Items.Count);
    }

    [Fact]
    public async Task QueryEvents_KindFilters()
    {
        StorageService storage = await SeedSampleAsync();

        EventPage keys = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            Kind = EventFilterKind.Key,
            PageSize = 50,
        });
        Assert.Equal(7, keys.Total);
        Assert.All(keys.Items, item => Assert.IsType<RecordedKey>(item));

        EventPage mouse = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            Kind = EventFilterKind.Mouse,
            PageSize = 50,
        });
        Assert.Equal(3, mouse.Total);
        Assert.All(mouse.Items, item => Assert.IsType<RecordedButton>(item));
        Assert.Equal("鼠标右键", mouse.Items[0].Title);
        Assert.Equal("按下", mouse.Items[0].Action);
        Assert.Equal((300, 400), mouse.Items[0].Position);
        Assert.Equal("释放", mouse.Items[1].Action);
        Assert.Equal((100, 200), mouse.Items[1].Position);

        EventPage wheel = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            Kind = EventFilterKind.Wheel,
            PageSize = 50,
        });
        Assert.Equal(4, wheel.Total);
        Assert.All(wheel.Items, item => Assert.IsType<RecordedWheel>(item));
        Assert.Equal(5, wheel.KeyTotal);
        Assert.Equal(2, wheel.MouseTotal);
        Assert.Equal(4, wheel.WheelTotal);
    }

    [Fact]
    public async Task QueryEvents_KeyCodeAndButtonFilters()
    {
        StorageService storage = await SeedSampleAsync();

        EventPage keyA = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            IncludeKeys = true,
            KeyCodes = [KeyCode.VcA],
            IncludeButtons = false,
            IncludeWheel = false,
            PageSize = 50,
        });
        Assert.Equal(3, keyA.Total);
        Assert.Equal("释放", keyA.Items[0].Action);
        Assert.Equal("按下", keyA.Items[1].Action);
        Assert.Equal("按下 · Shift", keyA.Items[2].Action);

        EventPage emptyKeyCodes = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            KeyCodes = [],
            PageSize = 50,
        });
        Assert.Equal(7, emptyKeyCodes.Total);

        EventPage rightButton = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            IncludeKeys = false,
            Buttons = [MouseButton.Button2],
            IncludeWheel = false,
            PageSize = 50,
        });
        Assert.Equal(1, rightButton.Total);
        Assert.Equal("鼠标右键", rightButton.Items[0].Title);
        Assert.Equal("按下", rightButton.Items[0].Action);
        Assert.Equal((300, 400), rightButton.Items[0].Position);

        EventPage emptyButtons = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            Buttons = [],
            IncludeKeys = false,
            IncludeWheel = false,
            PageSize = 50,
        });
        Assert.Equal(0, emptyButtons.Total);
        Assert.Equal(5, emptyButtons.KeyTotal);

        EventPage none = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            IncludeKeys = false,
            IncludeButtons = false,
            IncludeWheel = false,
            PageSize = 50,
        });
        Assert.Equal(0, none.Total);
        Assert.Empty(none.Items);
        Assert.Equal(5, none.KeyTotal);
        Assert.Equal(2, none.MouseTotal);
        Assert.Equal(4, none.WheelTotal);
    }

    [Fact]
    public async Task QueryEvents_Anchor_LimitsToOlderEventsAndKeepsChipTotals()
    {
        StorageService storage = await SeedSampleAsync();
        EventPage page = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day,
            EndLocalExclusive = _day.AddDays(1),
            NotAfterLocal = _day.AddHours(10).AddMinutes(1).AddSeconds(5),
            PageSize = 50,
        });

        Assert.Equal(7, page.Total);
        Assert.Equal(_day.AddHours(10).AddMinutes(1).AddSeconds(5), page.Items[0].LocalTime);
        Assert.Equal(KeyCatalog.GetKeyName(KeyCode.VcLeftShift), page.Items[0].Title);
        Assert.Equal("按下", page.Items[0].Action);
        Assert.All(page.Items, item => Assert.True(item.LocalTime <= _day.AddHours(10).AddMinutes(1).AddSeconds(5)));
        Assert.Equal(5, page.KeyTotal);
        Assert.Equal(2, page.MouseTotal);
        Assert.Equal(4, page.WheelTotal);
    }

    [Fact]
    public async Task QueryEvents_EmptyRange_ReturnsEmptyPage()
    {
        StorageService storage = await SeedSampleAsync();
        EventPage page = await storage.QueryEventsAsync(new EventQuery
        {
            StartLocal = _day.AddDays(-1),
            EndLocalExclusive = _day,
            PageSize = 50,
        });
        Assert.Equal(0, page.Total);
        Assert.Empty(page.Items);
        Assert.Equal(0, page.PageIndex);
        Assert.Equal(1, page.PageCount);
        Assert.Equal(0, page.FirstIndex);
        Assert.Equal(0, page.LastIndex);
        Assert.Equal(0, page.KeyTotal);
        Assert.Equal(0, page.MouseTotal);
        Assert.Equal(0, page.WheelTotal);
    }

    [Fact]
    public async Task GetStorageInfo_ReportsCountsAndOldest()
    {
        StorageService storage = await SeedSampleAsync();
        StorageInfo info = await storage.GetStorageInfoAsync();
        Assert.Equal(7, info.KeyEvents);
        Assert.Equal(7, info.MouseEvents);
        Assert.True(info.DatabaseBytes > 0);
        Assert.Equal(_day.AddHours(10).AddMinutes(0).AddSeconds(10), info.OldestLocal);
    }

    // ---------- 数据迁移与一致性 ----------

    static SqliteConnection OpenRaw(string path)
    {
        SqliteConnection conn = new(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        conn.Open();
        return conn;
    }

    [Fact]
    public async Task Constructor_ConvertsLegacyWheelUnitsOnlyOnce()
    {
        StorageService storage = await SeedSampleAsync();
        StatsSnapshot before = await storage.QueryAsync(TodayRange());
        SqliteConnection.ClearAllPools();
        MakeLegacy(_dbPath);

        // 打开两次：第二次不应再次换算
        _ = new StorageService(_dbPath);
        StatsSnapshot after = await new StorageService(_dbPath).QueryAsync(TodayRange());
        Assert.Equal(before.WheelUp, after.WheelUp);
        Assert.Equal(before.WheelDown, after.WheelDown);
        Assert.Equal(before.WheelHorizontalSteps, after.WheelHorizontalSteps);
        Assert.Equal(before.Daily[0].WheelSteps, after.Daily[0].WheelSteps);
        EventPage wheel = await storage.QueryEventsAsync(new EventQuery { StartLocal = _day, EndLocalExclusive = _day.AddDays(1), Kind = EventFilterKind.Wheel });
        Assert.Equal([2, -1, -2, 3], wheel.Items.Cast<RecordedWheel>().Select(item => item.Steps));
    }

    /// <summary>把数据库改写成旧版本格式：滚轮保存原始增量，且没有新的版本号。</summary>
    static void MakeLegacy(string path)
    {
        using SqliteConnection conn = OpenRaw(path);
        using SqliteCommand cmd = conn.CreateCommand();
        int unit = StorageService.LegacyWheelUnit;
        cmd.CommandText = $"""
            DELETE FROM meta;
            DELETE FROM minute_stats;
            DELETE FROM key_minute;
            DELETE FROM button_minute;
            DELETE FROM combo_minute;
            UPDATE mouse_events SET delta = delta * {unit};
            """;
        cmd.ExecuteNonQuery();
    }

    [Fact]
    public async Task QueryAsync_StreakIsCountedToTodayForPastRanges()
    {
        StorageService storage = new(_dbPath);
        List<KeyEventRecord> keys = [];
        for (int i = 0; i < 4; i++) keys.Add(Key(TimeUtil.ToUnixMs(_day.AddDays(-i).AddHours(1)), RecordType.Pressed, KeyCode.VcA));
        await storage.SaveBatchAsync(keys, [], []);
        StatsSnapshot yesterday = await storage.QueryAsync(RangeSelection.Create(RangeKind.Yesterday, DateTime.Now));
        Assert.Equal(1, yesterday.KeyPresses);
        Assert.Equal(4, yesterday.StreakDays);
    }

    [Fact]
    public async Task BackupAndRestore_RejectTheLiveDatabaseFile()
    {
        StorageService storage = await SeedSampleAsync();
        Assert.True(storage.IsDatabaseFile(_dbPath));
        Assert.True(storage.IsDatabaseFile(Path.Combine(_dir, ".", "stats.db")));
        Assert.False(storage.IsDatabaseFile(Path.Combine(_dir, "other.db")));
        await Assert.ThrowsAnyAsync<Exception>(() => storage.BackupToAsync(_dbPath));
        await Assert.ThrowsAnyAsync<Exception>(() => storage.RestoreFromAsync(_dbPath));
        Assert.Equal(5, (await storage.QueryAsync(TodayRange())).KeyPresses);
    }

    // ---------- 事件文案 ----------

    [Fact]
    public void RecordedKey_DescribesPressReleaseAndModifiers()
    {
        static string Action(bool pressed, KeyCode key, EventMask mask)
            => new RecordedKey(default, key, pressed, KeyMods.FromMask(key, (int)mask)).Action;

        Assert.Equal("按下", Action(true, KeyCode.VcA, 0));
        Assert.Equal("释放", Action(false, KeyCode.VcA, EventMask.LeftCtrl));
        Assert.Equal($"按下 · Ctrl + {Hotkeys.AltModifierLabel}", Action(true, KeyCode.VcA, EventMask.LeftCtrl | EventMask.LeftAlt));
        Assert.Equal($"按下 · Ctrl + Shift + {Hotkeys.MetaModifierLabel}", Action(true, KeyCode.VcA, EventMask.RightCtrl | EventMask.LeftShift | EventMask.LeftMeta));
        Assert.Equal("按下", Action(true, KeyCode.VcLeftShift, EventMask.LeftShift));
        Assert.Null(new RecordedKey(default, KeyCode.VcA, true, 0).Position);
    }

    [Fact]
    public void KeyMods_MapsModifierMaskAndIgnoresModifierKeys()
    {
        Assert.Equal(KeyMods.Ctrl, KeyMods.FromMask(KeyCode.VcA, (int)EventMask.LeftCtrl));
        Assert.Equal(KeyMods.Alt, KeyMods.FromMask(KeyCode.VcA, (int)EventMask.RightAlt));
        Assert.Equal(KeyMods.Shift, KeyMods.FromMask(KeyCode.VcA, (int)EventMask.LeftShift));
        Assert.Equal(KeyMods.Meta, KeyMods.FromMask(KeyCode.VcA, (int)EventMask.RightMeta));
        Assert.Equal(0, KeyMods.FromMask(KeyCode.VcA, 0));
        Assert.Equal(0, KeyMods.FromMask(KeyCode.VcLeftShift, (int)EventMask.LeftCtrl));
    }

    [Theory]
    [InlineData(KeyCode.VcLeftShift, true)]
    [InlineData(KeyCode.VcRightShift, true)]
    [InlineData(KeyCode.VcLeftControl, true)]
    [InlineData(KeyCode.VcRightControl, true)]
    [InlineData(KeyCode.VcLeftAlt, true)]
    [InlineData(KeyCode.VcRightAlt, true)]
    [InlineData(KeyCode.VcLeftMeta, true)]
    [InlineData(KeyCode.VcRightMeta, true)]
    [InlineData(KeyCode.VcA, false)]
    [InlineData(KeyCode.VcSpace, false)]
    public void IsModifierKey_DetectsModifiers(KeyCode key, bool expected) => Assert.Equal(expected, KeyMods.IsModifierKey(key));

    [Fact]
    public void RecordedMouseEvents_DescribeDirectionAndButton()
    {
        static string Wheel(bool horizontal, int steps) => new RecordedWheel(default, horizontal, steps, 5, 6).Action;
        Assert.Equal("向下滚动 3 格", Wheel(false, -3));
        Assert.Equal("向上滚动 2 格", Wheel(false, 2));
        Assert.Equal("向左滚动 1 格", Wheel(true, -1));
        Assert.Equal("向右滚动 3 格", Wheel(true, 3));
        Assert.Equal("横向滚轮", new RecordedWheel(default, true, 1, 5, 6).Title);

        RecordedButton release = new(default, MouseButton.Button5, false, 33, 44);
        Assert.Equal(("鼠标侧键 2", "释放", (33, 44)), (release.Title, release.Action, release.Position!.Value));
    }

    [Fact]
    public async Task Career_SurvivesRetentionCleanupAndResetsOnClear()
    {
        StorageService storage = new(_dbPath);
        long Past(int days, int hour) => TimeUtil.ToUnixMs(_day.AddDays(-days).AddHours(hour));
        await storage.SaveBatchAsync(
        [
            Key(Past(3, 9), RecordType.Pressed, KeyCode.VcA),
            Key(Past(3, 15), RecordType.Pressed, KeyCode.VcB),
            Key(Past(2, 9), RecordType.Pressed, KeyCode.VcA),
            Key(Past(1, 9), RecordType.Pressed, KeyCode.VcC),
            Key(At(0, 0, 1), RecordType.Pressed, KeyCode.VcD),
        ], [Mouse(Past(3, 9), RecordType.Pressed, MouseButton.Button1, 1, 1)], []);
        DateOnly today = DateOnly.FromDateTime(_day);
        CareerHistory before = await storage.QueryCareerAsync(today);
        Assert.Equal([2L, 1L, 1L], before.Days.Select(d => d.Totals.Keys));
        Assert.Equal(1, before.Days[0].Totals.Clicks);

        // 分两次清理：第一次只清掉最早一天的上午
        await storage.DeleteOlderThanAsync(Past(3, 12));
        await storage.DeleteOlderThanAsync(Past(1, 0));
        CareerHistory after = await storage.QueryCareerAsync(today);
        Assert.Equal(before.Days, after.Days);
        Assert.Equal(before.UsedKeys.Order(), after.UsedKeys.Order());
        Assert.Equal(4, (await storage.QueryAsync(TodayRange(), 5)).StreakDays);

        await storage.ClearAllAsync();
        CareerHistory cleared = await storage.QueryCareerAsync(today);
        Assert.Empty(cleared.Days);
        Assert.Empty(cleared.UsedKeys);
    }
}
