using System.Globalization;
using Microsoft.Data.Sqlite;

namespace KeyTrace.Services;

/// <summary>基于 SQLite 的输入记录存储（原始事件 + 分钟级汇总表）。查询部分见 StorageService.Queries.cs。</summary>
public sealed partial class StorageService : IStatsSource
{
    /// <summary>1：建立分钟级汇总表；2：滚轮数据由 libuiohook 原始旋转量改为整数格数。</summary>
    const int SchemaVersion = 2;

    /// <summary>旧版直接保存的滚轮旋转量中，一格对应的数值（macOS 为 30 点 × 10；Windows / Linux 为 120 × 3 行）。</summary>
    internal static int LegacyWheelUnit => OperatingSystem.IsMacOS() ? 300 : 360;

    static readonly string[] s_eventTables = ["key_events", "mouse_events"];
    static readonly string[] s_minuteTables = ["mouse_movement", "minute_stats", "key_minute", "button_minute", "combo_minute"];

    /// <summary>过期数据清理后仍保留的每日合计与用过的按键（只用于等级与成就）。</summary>
    static readonly string[] s_archiveTables = ["day_archive", "key_archive"];

    readonly string _dbPath;
    readonly string _connectionString;

    public StorageService(string dbPath)
    {
        _dbPath = Path.GetFullPath(dbPath);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            DefaultTimeout = 10,
            Pooling = true,
        }.ToString();
        using SqliteConnection conn = Open();
        InitializeSchema(conn);
    }

    public event Action? DataChanged;

    public event Action? HistoryChanged;

    SqliteConnection Open()
    {
        SqliteConnection conn = new(_connectionString);
        conn.Open();
        return conn;
    }

    #region 表结构与升级

    static void InitializeSchema(SqliteConnection conn)
    {
        conn.Execute("""
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            CREATE TABLE IF NOT EXISTS key_events (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                time INTEGER NOT NULL,
                type INTEGER NOT NULL,
                key_code INTEGER NOT NULL,
                mask INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS idx_key_events_time ON key_events(time);
            CREATE TABLE IF NOT EXISTS mouse_events (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                time INTEGER NOT NULL,
                type INTEGER NOT NULL,
                button INTEGER NOT NULL DEFAULT 0,
                x INTEGER NOT NULL DEFAULT 0,
                y INTEGER NOT NULL DEFAULT 0,
                delta INTEGER NOT NULL DEFAULT 0
            );
            CREATE INDEX IF NOT EXISTS idx_mouse_events_time ON mouse_events(time);
            CREATE TABLE IF NOT EXISTS mouse_movement (
                minute INTEGER PRIMARY KEY,
                distance REAL NOT NULL,
                samples INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS minute_stats (
                minute INTEGER PRIMARY KEY,
                keys INTEGER NOT NULL DEFAULT 0,
                clicks INTEGER NOT NULL DEFAULT 0,
                wheel_up INTEGER NOT NULL DEFAULT 0,
                wheel_down INTEGER NOT NULL DEFAULT 0,
                wheel_events INTEGER NOT NULL DEFAULT 0,
                wheel_hsteps INTEGER NOT NULL DEFAULT 0,
                wheel_hevents INTEGER NOT NULL DEFAULT 0,
                distance REAL NOT NULL DEFAULT 0,
                samples INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS key_minute (
                minute INTEGER NOT NULL,
                key_code INTEGER NOT NULL,
                count INTEGER NOT NULL,
                PRIMARY KEY (minute, key_code)
            ) WITHOUT ROWID;
            CREATE TABLE IF NOT EXISTS button_minute (
                minute INTEGER NOT NULL,
                button INTEGER NOT NULL,
                count INTEGER NOT NULL,
                PRIMARY KEY (minute, button)
            ) WITHOUT ROWID;
            CREATE TABLE IF NOT EXISTS combo_minute (
                minute INTEGER NOT NULL,
                key_code INTEGER NOT NULL,
                mods INTEGER NOT NULL,
                count INTEGER NOT NULL,
                PRIMARY KEY (minute, key_code, mods)
            ) WITHOUT ROWID;
            CREATE TABLE IF NOT EXISTS day_archive (
                day TEXT PRIMARY KEY,
                keys INTEGER NOT NULL,
                clicks INTEGER NOT NULL,
                wheel INTEGER NOT NULL,
                distance REAL NOT NULL
            );
            CREATE TABLE IF NOT EXISTS key_archive (
                key_code INTEGER PRIMARY KEY
            );
            CREATE TABLE IF NOT EXISTS meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            """);

        string? stored = conn.ScalarText("SELECT value FROM meta WHERE key = 'rollup_version'");
        _ = int.TryParse(stored, NumberStyles.None, CultureInfo.InvariantCulture, out int version);
        if (version >= SchemaVersion) return;

        using SqliteTransaction tx = conn.BeginTransaction();
        if (version < 1) BackfillRollups(conn);
        if (version < 2) ConvertWheelToSteps(conn);
        conn.Execute(
            "INSERT INTO meta (key, value) VALUES ('rollup_version', $1) ON CONFLICT(key) DO UPDATE SET value = excluded.value",
            SchemaVersion.ToString(CultureInfo.InvariantCulture));
        tx.Commit();
    }

    /// <summary>从原始事件表重建分钟级汇总表（旧版数据库升级或旧备份恢复后执行）。</summary>
    static void BackfillRollups(SqliteConnection conn)
    {
        string mods = string.Join(" | ", KeyMods.Map.Select(m => $"(CASE WHEN (mask & {(int)m.Mask}) <> 0 THEN {m.Mod} ELSE 0 END)"));
        conn.Execute($"""
            DELETE FROM minute_stats;
            DELETE FROM key_minute;
            DELETE FROM button_minute;
            DELETE FROM combo_minute;

            INSERT INTO minute_stats (minute, keys)
            SELECT (time / 60000) * 60000 AS m, COUNT(*) FROM key_events WHERE type = 0 GROUP BY m;

            INSERT INTO minute_stats (minute, clicks)
            SELECT m, c FROM (
                SELECT (time / 60000) * 60000 AS m, COUNT(*) AS c FROM mouse_events WHERE type = 0 GROUP BY 1
            ) WHERE 1
            ON CONFLICT(minute) DO UPDATE SET clicks = excluded.clicks;

            INSERT INTO minute_stats (minute, wheel_up, wheel_down, wheel_events, wheel_hsteps, wheel_hevents)
            SELECT m, wheel_up, wheel_down, wheel_events, wheel_hsteps, wheel_hevents FROM (
                SELECT (time / 60000) * 60000 AS m,
                    SUM(CASE WHEN type = 2 AND delta > 0 THEN delta ELSE 0 END) AS wheel_up,
                    SUM(CASE WHEN type = 2 AND delta < 0 THEN -delta ELSE 0 END) AS wheel_down,
                    SUM(CASE WHEN type = 2 THEN 1 ELSE 0 END) AS wheel_events,
                    SUM(CASE WHEN type = 3 THEN ABS(delta) ELSE 0 END) AS wheel_hsteps,
                    SUM(CASE WHEN type = 3 THEN 1 ELSE 0 END) AS wheel_hevents
                FROM mouse_events WHERE type IN (2, 3) GROUP BY 1
            ) WHERE 1
            ON CONFLICT(minute) DO UPDATE SET
                wheel_up = excluded.wheel_up, wheel_down = excluded.wheel_down, wheel_events = excluded.wheel_events,
                wheel_hsteps = excluded.wheel_hsteps, wheel_hevents = excluded.wheel_hevents;

            INSERT INTO minute_stats (minute, distance, samples)
            SELECT minute, distance, samples FROM mouse_movement WHERE 1
            ON CONFLICT(minute) DO UPDATE SET distance = excluded.distance, samples = excluded.samples;

            INSERT INTO key_minute (minute, key_code, count)
            SELECT (time / 60000) * 60000 AS m, key_code, COUNT(*) FROM key_events WHERE type = 0 GROUP BY m, key_code;

            INSERT INTO button_minute (minute, button, count)
            SELECT (time / 60000) * 60000 AS m, button, COUNT(*) FROM mouse_events WHERE type = 0 GROUP BY m, button;

            INSERT INTO combo_minute (minute, key_code, mods, count)
            SELECT minute, key_code, mods, COUNT(*) FROM (
                SELECT (time / 60000) * 60000 AS minute, key_code, {mods} AS mods
                FROM key_events
                WHERE type = 0 AND key_code NOT IN ({IntList(KeyMods.ModifierKeys.Select(k => (int)k))})
            ) WHERE mods <> 0
            GROUP BY minute, key_code, mods;
            """);
    }

    /// <summary>1.0.2 及更早版本把钩子的原始旋转量当作格数保存（滚一格记为数百格），升级时按平台单位换算。</summary>
    static void ConvertWheelToSteps(SqliteConnection conn)
    {
        conn.Execute("""
            UPDATE mouse_events SET delta = CASE
                WHEN delta > 0 THEN MAX(1, CAST(ROUND(delta * 1.0 / $1) AS INTEGER))
                WHEN delta < 0 THEN MIN(-1, CAST(ROUND(delta * 1.0 / $1) AS INTEGER))
                ELSE 0 END
            WHERE type IN (2, 3)
            """, LegacyWheelUnit);
        conn.Execute("""
            UPDATE minute_stats SET
                wheel_up = CAST(ROUND(wheel_up * 1.0 / $1) AS INTEGER),
                wheel_down = CAST(ROUND(wheel_down * 1.0 / $1) AS INTEGER),
                wheel_hsteps = CAST(ROUND(wheel_hsteps * 1.0 / $1) AS INTEGER)
            WHERE wheel_events > 0 OR wheel_hevents > 0
            """, LegacyWheelUnit);
    }

    #endregion

    #region 写入与清理

    sealed class MinuteAgg
    {
        public long Keys, Clicks, WheelUp, WheelDown, WheelEvents, WheelHSteps, WheelHEvents;
    }

    public Task SaveBatchAsync(IReadOnlyList<KeyEventRecord> keys, IReadOnlyList<MouseEventRecord> mouse, IReadOnlyList<MovementBucket> movement, CancellationToken ct = default)
    {
        if (keys.Count == 0 && mouse.Count == 0 && movement.Count == 0) return Task.CompletedTask;
        return Task.Run(() =>
        {
            SaveBatchCore(keys, mouse, movement);
            DataChanged?.Invoke();
        }, ct);
    }

    void SaveBatchCore(IReadOnlyList<KeyEventRecord> keys, IReadOnlyList<MouseEventRecord> mouse, IReadOnlyList<MovementBucket> movement)
    {
        // 先在内存中聚合到分钟，再与原始事件写入同一事务
        Dictionary<long, MinuteAgg> minutes = [];
        Dictionary<(long Minute, int Key), long> keyMinutes = [];
        Dictionary<(long Minute, int Button), long> buttonMinutes = [];
        Dictionary<(long Minute, int Key, int Mods), long> combos = [];

        MinuteAgg Agg(long minute)
        {
            if (!minutes.TryGetValue(minute, out MinuteAgg? agg)) minutes[minute] = agg = new MinuteAgg();
            return agg;
        }

        foreach (KeyEventRecord r in keys)
        {
            if (r.Type != RecordType.Pressed) continue;
            long m = TimeUtil.MinuteOf(r.TimeUtcMs);
            Agg(m).Keys++;
            Increment(keyMinutes, (m, (int)r.KeyCode));
            if (KeyMods.FromMask(r.KeyCode, r.Mask) is var mods and not 0) Increment(combos, (m, (int)r.KeyCode, mods));
        }

        foreach (MouseEventRecord r in mouse)
        {
            long m = TimeUtil.MinuteOf(r.TimeUtcMs);
            switch (r.Type)
            {
                case RecordType.Pressed:
                    Agg(m).Clicks++;
                    Increment(buttonMinutes, (m, (int)r.Button));
                    break;
                case RecordType.Wheel:
                    MinuteAgg vertical = Agg(m);
                    if (r.Delta > 0) vertical.WheelUp += r.Delta;
                    else vertical.WheelDown -= r.Delta;
                    vertical.WheelEvents++;
                    break;
                case RecordType.HorizontalWheel:
                    MinuteAgg horizontal = Agg(m);
                    horizontal.WheelHSteps += Math.Abs(r.Delta);
                    horizontal.WheelHEvents++;
                    break;
            }
        }

        using SqliteConnection conn = Open();
        using SqliteTransaction tx = conn.BeginTransaction();
        conn.ExecuteBatch("INSERT INTO key_events (time, type, key_code, mask) VALUES ($1, $2, $3, $4)",
            keys, r => [r.TimeUtcMs, (int)r.Type, (int)r.KeyCode, r.Mask]);
        conn.ExecuteBatch("INSERT INTO mouse_events (time, type, button, x, y, delta) VALUES ($1, $2, $3, $4, $5, $6)",
            mouse, r => [r.TimeUtcMs, (int)r.Type, (int)r.Button, r.X, r.Y, r.Delta]);
        conn.ExecuteBatch("""
            INSERT INTO minute_stats (minute, keys, clicks, wheel_up, wheel_down, wheel_events, wheel_hsteps, wheel_hevents)
            VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
            ON CONFLICT(minute) DO UPDATE SET
                keys = keys + excluded.keys,
                clicks = clicks + excluded.clicks,
                wheel_up = wheel_up + excluded.wheel_up,
                wheel_down = wheel_down + excluded.wheel_down,
                wheel_events = wheel_events + excluded.wheel_events,
                wheel_hsteps = wheel_hsteps + excluded.wheel_hsteps,
                wheel_hevents = wheel_hevents + excluded.wheel_hevents
            """,
            minutes, kv => [kv.Key, kv.Value.Keys, kv.Value.Clicks, kv.Value.WheelUp, kv.Value.WheelDown, kv.Value.WheelEvents, kv.Value.WheelHSteps, kv.Value.WheelHEvents]);
        foreach (string table in (ReadOnlySpan<string>)["minute_stats", "mouse_movement"])
        {
            conn.ExecuteBatch($"""
                INSERT INTO {table} (minute, distance, samples) VALUES ($1, $2, $3)
                ON CONFLICT(minute) DO UPDATE SET distance = distance + excluded.distance, samples = samples + excluded.samples
                """,
                movement, b => [TimeUtil.MinuteOf(b.MinuteUtcMs), b.DistancePx, b.Samples]);
        }
        conn.ExecuteBatch("""
            INSERT INTO key_minute (minute, key_code, count) VALUES ($1, $2, $3)
            ON CONFLICT(minute, key_code) DO UPDATE SET count = count + excluded.count
            """,
            keyMinutes, kv => [kv.Key.Minute, kv.Key.Key, kv.Value]);
        conn.ExecuteBatch("""
            INSERT INTO button_minute (minute, button, count) VALUES ($1, $2, $3)
            ON CONFLICT(minute, button) DO UPDATE SET count = count + excluded.count
            """,
            buttonMinutes, kv => [kv.Key.Minute, kv.Key.Button, kv.Value]);
        conn.ExecuteBatch("""
            INSERT INTO combo_minute (minute, key_code, mods, count) VALUES ($1, $2, $3, $4)
            ON CONFLICT(minute, key_code, mods) DO UPDATE SET count = count + excluded.count
            """,
            combos, kv => [kv.Key.Minute, kv.Key.Key, kv.Key.Mods, kv.Value]);
        tx.Commit();
    }

    static void Increment<TKey>(Dictionary<TKey, long> counts, TKey key) where TKey : notnull
        => counts[key] = counts.GetValueOrDefault(key) + 1;

    /// <summary>删除早于指定时间（Unix 毫秒 UTC）的记录并回收空间，返回删除的行数；每日合计会先归档，等级与成就不会倒退。</summary>
    public Task<int> DeleteOlderThanAsync(long cutoffUtcMs, CancellationToken ct = default) => Task.Run(() =>
    {
        using SqliteConnection conn = Open();
        int removed = 0;
        using (SqliteTransaction tx = conn.BeginTransaction())
        {
            conn.Execute($"""
                INSERT INTO day_archive (day, keys, clicks, wheel, distance)
                SELECT date(minute / 1000, 'unixepoch', 'localtime') AS d, SUM(keys), SUM(clicks), SUM(wheel_up + wheel_down), SUM(distance)
                FROM minute_stats WHERE minute < $1 AND {ActiveMinuteFilter} GROUP BY d
                ON CONFLICT(day) DO UPDATE SET
                    keys = keys + excluded.keys, clicks = clicks + excluded.clicks,
                    wheel = wheel + excluded.wheel, distance = distance + excluded.distance
                """, cutoffUtcMs);
            conn.Execute("INSERT OR IGNORE INTO key_archive (key_code) SELECT DISTINCT key_code FROM key_minute WHERE minute < $1", cutoffUtcMs);
            foreach (string table in s_eventTables) removed += conn.Execute($"DELETE FROM {table} WHERE time < $1", cutoffUtcMs);
            foreach (string table in s_minuteTables) removed += conn.Execute($"DELETE FROM {table} WHERE minute < $1", cutoffUtcMs);
            tx.Commit();
        }
        if (removed > 0)
        {
            Compact(conn);
            DataChanged?.Invoke();
        }
        return removed;
    }, ct);

    public Task ClearAllAsync(CancellationToken ct = default) => Task.Run(() =>
    {
        using (SqliteConnection conn = Open())
        {
            using (SqliteTransaction tx = conn.BeginTransaction())
            {
                foreach (string table in (IEnumerable<string>)[.. s_eventTables, .. s_minuteTables, .. s_archiveTables]) conn.Execute($"DELETE FROM {table}");
                tx.Commit();
            }
            Compact(conn);
        }
        HistoryChanged?.Invoke();
        DataChanged?.Invoke();
    }, ct);

    static void Compact(SqliteConnection conn)
    {
        conn.Execute("PRAGMA wal_checkpoint(TRUNCATE)");
        conn.Execute("VACUUM");
    }

    #endregion

    #region 备份与恢复

    /// <summary>路径是否指向正在使用的数据库（含 WAL 附属文件）；导出与备份不能写到这里。</summary>
    public bool IsDatabaseFile(string path)
    {
        string full = Path.GetFullPath(path);
        StringComparison comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        return full.Equals(_dbPath, comparison) || full.Equals(_dbPath + "-wal", comparison) || full.Equals(_dbPath + "-shm", comparison);
    }

    /// <summary>把当前数据库完整备份到指定文件（SQLite 在线备份，输出单文件、无 WAL 附属文件）。</summary>
    public Task BackupToAsync(string destPath, CancellationToken ct = default) => Task.Run(() =>
    {
        if (IsDatabaseFile(destPath)) throw new InvalidOperationException("不能把备份保存到正在使用的数据库文件，请换一个位置或文件名");
        string dest = Path.GetFullPath(destPath);
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

        // 先写临时文件，成功后再替换，避免中途失败时损坏已有的备份
        string temp = dest + ".partial";
        try
        {
            File.Delete(temp);
            using (SqliteConnection src = Open())
            using (SqliteConnection dst = new(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ToString()))
            {
                dst.Open();
                src.BackupDatabase(dst);
                dst.Execute("PRAGMA journal_mode = DELETE");
            }
            File.Move(temp, dest, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }, ct);

    /// <summary>用备份文件整体替换当前数据库；旧格式备份会自动升级。</summary>
    public Task RestoreFromAsync(string sourcePath, CancellationToken ct = default) => Task.Run(() =>
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("找不到备份文件", sourcePath);
        if (IsDatabaseFile(sourcePath)) throw new InvalidOperationException("所选文件就是当前正在使用的数据库，无需恢复");
        using (SqliteConnection src = new(new SqliteConnectionStringBuilder { DataSource = sourcePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        {
            src.Open();
            if (src.ScalarLong("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name IN ('key_events', 'mouse_events')") < 2)
                throw new InvalidDataException("备份文件格式不正确：缺少必要的数据表");

            SqliteConnection.ClearAllPools();
            using SqliteConnection dst = Open();
            src.BackupDatabase(dst);
        }
        SqliteConnection.ClearAllPools();
        using (SqliteConnection conn = Open()) InitializeSchema(conn);
        HistoryChanged?.Invoke();
        DataChanged?.Invoke();
    }, ct);

    #endregion
}
